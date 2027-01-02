using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Mochila Médica / Tática de Cura:
    /// Nível 1 = 20 itens de cura | Nível 2 = 50 itens de cura | Nível 3 = 150 itens de cura.
    /// </summary>
    [Serializable]
    public class MedicalBackpackState
    {
        public string EquippedBackpackItemId = "eq_backpack_t1";
        public int Tier = 1;
        public List<ItemStack> StoredItems = new List<ItemStack>();

        public int Capacity
        {
            get
            {
                var def = ItemCatalog.Get(EquippedBackpackItemId);
                if (def != null && def.BackpackCapacity > 0) return def.BackpackCapacity;
                switch (Tier)
                {
                    case 3: return 150;
                    case 2: return 50;
                    default: return 20;
                }
            }
        }

        public int UsedCount
        {
            get
            {
                int total = 0;
                foreach (var s in StoredItems) total += s.Quantity;
                return total;
            }
        }

        public int RemainingCapacity => Math.Max(0, Capacity - UsedCount);

        public int GetItemCount(string itemId)
        {
            int total = 0;
            foreach (var s in StoredItems)
            {
                if (s.ItemId == itemId) total += s.Quantity;
            }
            return total;
        }

        public bool TryEquipBackpack(string backpackItemId, InventorySystem inv, out string reason)
        {
            var def = ItemCatalog.Get(backpackItemId);
            if (def == null || def.EquipSlot != EquipmentSlot.Backpack || def.BackpackTier <= 0)
            {
                reason = "Este item não é uma Mochila de Cura válida.";
                return false;
            }
            if (inv == null || inv.GetCount(backpackItemId) <= 0)
            {
                reason = $"Você não possui {def.Name} no inventário.";
                return false;
            }
            if (UsedCount > def.BackpackCapacity)
            {
                reason = $"Não é possível equipar {def.Name} ({def.BackpackCapacity} espaços): você carrega {UsedCount} itens de cura nela.";
                return false;
            }

            string previousId = EquippedBackpackItemId;
            if (!inv.RemoveItem(backpackItemId, 1))
            {
                reason = "Falha ao remover mochila do inventário.";
                return false;
            }

            if (!string.IsNullOrEmpty(previousId) && ItemCatalog.Get(previousId) != null)
            {
                inv.AddItem(previousId, 1);
            }

            EquippedBackpackItemId = backpackItemId;
            Tier = def.BackpackTier;
            reason = $"{def.Name} equipada! Capacidade da Mochila de Cura: {Capacity} itens.";
            return true;
        }

        public bool TryStoreItem(string itemId, int quantity, InventorySystem sourceInv, out string reason)
        {
            if (quantity <= 0)
            {
                reason = "Quantidade inválida.";
                return false;
            }

            var def = ItemCatalog.Get(itemId);
            if (def == null || !def.IsMedicalSupply)
            {
                reason = "A Mochila de Cura aceita apenas poções e itens médicos (HP / Mana / CT).";
                return false;
            }

            if (sourceInv == null || sourceInv.GetCount(itemId) < quantity)
            {
                reason = $"Estoque insuficiente de {def.Name} no inventário.";
                return false;
            }

            if (UsedCount + quantity > Capacity)
            {
                reason = $"Mochila Nível {Tier} cheia ({UsedCount}/{Capacity})! Evolua para Mochila 2 (50) ou Mochila 3 (150).";
                return false;
            }

            if (!sourceInv.RemoveItem(itemId, quantity))
            {
                reason = "Não foi possível mover o item do inventário.";
                return false;
            }

            AddInternal(itemId, quantity);
            reason = $"Guardado {quantity}x {def.Name} na Mochila Médica ({UsedCount}/{Capacity}).";
            return true;
        }

        public bool TryConsumeOne(string itemId)
        {
            for (int i = StoredItems.Count - 1; i >= 0; i--)
            {
                if (StoredItems[i].ItemId != itemId) continue;
                StoredItems[i].Quantity -= 1;
                if (StoredItems[i].Quantity <= 0) StoredItems.RemoveAt(i);
                return true;
            }
            return false;
        }

        private void AddInternal(string itemId, int qty)
        {
            foreach (var s in StoredItems)
            {
                if (s.ItemId == itemId)
                {
                    s.Quantity += qty;
                    return;
                }
            }
            StoredItems.Add(new ItemStack { ItemId = itemId, Quality = ItemQuality.Normal, Quantity = qty });
        }
    }

    /// <summary>
    /// Família de arma de 1 mão usada para validar empunhadura dupla (Mão Direita + Mão Esquerda):
    /// duas armas só podem ser equipadas simultaneamente quando pertencem à mesma família
    /// (ex.: 2 Adagas, 2 Espadas 1M, 2 Pistolas, 2 Machadinhas, 2 Maças 1M, 2 Grimórios, 2 Orbes).
    /// Escudos de 1 mão são sempre compatíveis com qualquer arma de 1 mão (incluindo Pistola + Escudo).
    /// </summary>
    public enum DualWieldWeaponFamily
    {
        None = 0,
        OneHandSword = 1,
        Dagger = 2,
        OneHandAxe = 3,
        OneHandMace = 4,
        Pistol = 5,
        Spellbook = 6,
        OrbWand = 7,
        Chakram = 8,
        Whip = 9,
        WarFans = 10,
        Rapier = 11
    }

    public static class EquipmentManager
    {
        /// <summary>Levantado quando um item foi equipado com sucesso (o SFX de equipar assina; Core não conhece a Presentation).</summary>
        public static event Action ItemEquipped;

        /// <summary>Levantado em qualquer troca de equipamento (equipar ou desequipar), permitindo sincronização 3D limpa entre Core e Presentation.</summary>
        public static event Action<CombatUnitState, EquipmentSlot> EquipmentChanged;

        public static readonly EquipmentSlot[] CharacterArmorAndAccessorySlots =
        {
            EquipmentSlot.Weapon,
            EquipmentSlot.Shield,
            EquipmentSlot.Armor,
            EquipmentSlot.Forearm,
            EquipmentSlot.Arm,
            EquipmentSlot.Gloves,
            EquipmentSlot.LegShinKnee,
            EquipmentSlot.Feet,
            EquipmentSlot.Headpiece,
            EquipmentSlot.Necklace,
            EquipmentSlot.Ring,
            EquipmentSlot.Ring2,
            EquipmentSlot.HiddenWeapon,
            EquipmentSlot.Pet
        };

        /// <summary>Retorna verdadeiro se o item ocupa ambas as mãos (arma 2M ou escudo colossal 2M).</summary>
        public static bool IsTwoHandedItem(ItemDefinition def)
        {
            if (def == null) return false;
            return def.IsTwoHanded
                || def.WeaponCategory == WeaponCombatCategory.TwoHandMelee
                || def.WeaponCategory == WeaponCombatCategory.TwoHandRanged
                || def.WeaponCategory == WeaponCombatCategory.TwoHandShield;
        }

        /// <summary>
        /// Retorna verdadeiro se o item ocupa ambas as mãos — seja por ser 2 Mãos ou um par duplo indivisível
        /// (<see cref="ItemDefinition.AttachToBothSides"/>, ex.: Pistolas Quânticas Gêmeas).
        /// </summary>
        public static bool OccupiesBothHands(ItemDefinition def)
        {
            if (def == null) return false;
            return IsTwoHandedItem(def) || def.AttachToBothSides;
        }

        /// <summary>Retorna verdadeiro se o item é um Escudo (1M ou 2M).</summary>
        public static bool IsShieldItem(ItemDefinition def)
        {
            return def != null && def.Category == ItemCategory.Equipment && def.EquipSlot == EquipmentSlot.Shield;
        }

        /// <summary>Retorna verdadeiro se o item é uma Arma de 1 Mão elegível para empunhadura simples ou dupla.</summary>
        public static bool IsOneHandWeapon(ItemDefinition def)
        {
            if (def == null || def.Category != ItemCategory.Equipment || def.EquipSlot != EquipmentSlot.Weapon)
                return false;
            if (OccupiesBothHands(def))
                return false;

            if (def.WeaponCategory == WeaponCombatCategory.OneHandMelee
                || def.WeaponCategory == WeaponCombatCategory.OneHandRanged)
                return true;

            if (def.WeaponCategory != WeaponCombatCategory.None)
                return false;

            // Armas legadas do ItemCatalog sem WeaponCategory explícito
            switch (def.WeaponKind)
            {
                case WeaponKind.Sword:
                case WeaponKind.DualPistols:
                case WeaponKind.Spellbook:
                case WeaponKind.AntimatterOrb:
                case WeaponKind.Chakram:
                case WeaponKind.Whip:
                case WeaponKind.WarFans:
                case WeaponKind.Rapier:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Classifica qualquer Arma de 1 Mão em sua família exata de empunhadura dupla
        /// (distingue Adaga de Espada 1M, Machadinha, Maça 1M, Pistola, Grimório, Orbe/Cetro etc.).
        /// </summary>
        public static DualWieldWeaponFamily GetDualWieldWeaponFamily(ItemDefinition def)
        {
            if (!IsOneHandWeapon(def))
                return DualWieldWeaponFamily.None;

            string probe = $"{def.Id} {def.Name}".ToLowerInvariant();

            if (def.WeaponKind == WeaponKind.DualPistols || probe.Contains("pistola") || probe.Contains("pistol"))
                return DualWieldWeaponFamily.Pistol;
            if (def.WeaponKind == WeaponKind.Spellbook || probe.Contains("grimorio") || probe.Contains("grimório") || probe.Contains("spellbook"))
                return DualWieldWeaponFamily.Spellbook;
            if (def.WeaponKind == WeaponKind.AntimatterOrb || probe.Contains("orbe") || probe.Contains("varinha") || probe.Contains("cetro"))
                return DualWieldWeaponFamily.OrbWand;
            if (def.WeaponKind == WeaponKind.Chakram)
                return DualWieldWeaponFamily.Chakram;
            if (def.WeaponKind == WeaponKind.Whip)
                return DualWieldWeaponFamily.Whip;
            if (def.WeaponKind == WeaponKind.WarFans)
                return DualWieldWeaponFamily.WarFans;
            if (def.WeaponKind == WeaponKind.Rapier || probe.Contains("rapieira") || probe.Contains("rapier"))
                return DualWieldWeaponFamily.Rapier;

            if (probe.Contains("adaga") || probe.Contains("dagger") || probe.Contains("punhal"))
                return DualWieldWeaponFamily.Dagger;
            if (def.WeaponKind == WeaponKind.Axe || probe.Contains("machadinha") || probe.Contains("machado") || probe.Contains("hatchet"))
                return DualWieldWeaponFamily.OneHandAxe;
            if (probe.Contains("maca_") || probe.Contains("maça") || probe.Contains("mace") || probe.Contains("martelo") || probe.Contains("clava"))
                return DualWieldWeaponFamily.OneHandMace;
            if (def.WeaponKind == WeaponKind.Sword || probe.Contains("espada") || probe.Contains("lamina") || probe.Contains("lâmina") || probe.Contains("sabre") || probe.Contains("katana"))
                return DualWieldWeaponFamily.OneHandSword;

            return DualWieldWeaponFamily.OneHandSword;
        }

        public static string GetDualWieldFamilyDisplayName(DualWieldWeaponFamily family)
        {
            switch (family)
            {
                case DualWieldWeaponFamily.OneHandSword: return "Espada de 1 Mão";
                case DualWieldWeaponFamily.Dagger: return "Adaga";
                case DualWieldWeaponFamily.OneHandAxe: return "Machadinha";
                case DualWieldWeaponFamily.OneHandMace: return "Maça de 1 Mão";
                case DualWieldWeaponFamily.Pistol: return "Pistola";
                case DualWieldWeaponFamily.Spellbook: return "Grimório";
                case DualWieldWeaponFamily.OrbWand: return "Orbe / Cetro";
                case DualWieldWeaponFamily.Chakram: return "Meia-Lua";
                case DualWieldWeaponFamily.Whip: return "Chicote";
                case DualWieldWeaponFamily.WarFans: return "Leques";
                case DualWieldWeaponFamily.Rapier: return "Rapieira";
                default: return "Arma de 1 Mão";
            }
        }

        private static bool IsMeleeDualWieldFamily(DualWieldWeaponFamily family)
        {
            return family == DualWieldWeaponFamily.OneHandSword
                || family == DualWieldWeaponFamily.Dagger
                || family == DualWieldWeaponFamily.OneHandAxe
                || family == DualWieldWeaponFamily.OneHandMace
                || family == DualWieldWeaponFamily.Rapier;
        }

        private static bool IsArcaneDualWieldFamily(DualWieldWeaponFamily family)
        {
            return family == DualWieldWeaponFamily.Spellbook
                || family == DualWieldWeaponFamily.OrbWand;
        }

        /// <summary>
        /// Verifica se duas armas de 1 mão podem ser empunhadas juntas (Mão Direita + Mão Esquerda):
        /// - Toda arma de 1 mão pode ser equipada em ambas as mãos (2 cópias iguais ou armas do mesmo estilo de combate):
        ///   • Qualquer Arma 1M Corpo a Corpo + Qualquer Arma 1M Corpo a Corpo (Espadas 1M, Adagas, Machadinhas, Maças 1M, Rapieiras).
        ///   • Pistola + Pistola.
        ///   • Grimório / Orbe / Cetro + Grimório / Orbe / Cetro.
        ///   • Meia-Lua + Meia-Lua · Chicote + Chicote · Leques + Leques.
        /// - Continua bloqueando misturas incoerentes de alcance (ex.: Adaga/Espada + Pistola ou Arma Corpo a Corpo + Grimório).
        /// </summary>
        public static bool AreDualWieldCompatible(ItemDefinition mainDef, ItemDefinition offDef)
        {
            if (!IsOneHandWeapon(mainDef) || !IsOneHandWeapon(offDef))
                return false;

            var mainFam = GetDualWieldWeaponFamily(mainDef);
            var offFam = GetDualWieldWeaponFamily(offDef);
            if (mainFam == DualWieldWeaponFamily.None || offFam == DualWieldWeaponFamily.None)
                return false;
            if (mainFam == offFam)
                return true;
            if (IsMeleeDualWieldFamily(mainFam) && IsMeleeDualWieldFamily(offFam))
                return true;
            if (IsArcaneDualWieldFamily(mainFam) && IsArcaneDualWieldFamily(offFam))
                return true;
            return false;
        }

        public static string GetDualWieldGroupDisplayName(ItemDefinition mainDef)
        {
            var fam = GetDualWieldWeaponFamily(mainDef);
            if (IsMeleeDualWieldFamily(fam)) return "Arma Corpo a Corpo de 1 Mão";
            if (IsArcaneDualWieldFamily(fam)) return "Grimório / Orbe / Cetro de 1 Mão";
            return GetDualWieldFamilyDisplayName(fam);
        }

        /// <summary>
        /// Resolve o espaço-alvo ideal ao dar duplo-clique (2×) em um equipamento na mochila:
        /// - Armas de 1 mão: se a Mão Direita JÁ estiver equipada com uma arma de 1 mão compatível,
        ///   envia automaticamente para a Mão Esquerda (<see cref="EquipmentSlot.Shield"/>) para empunhadura dupla instantânea!
        /// - Anéis: se o Anel 1 estiver ocupado e o Anel 2 vazio, envia para o Anel 2.
        /// - Demais itens (ou se a Mão Direita estiver vazia / com arma 2M / incompatível): usa o espaço padrão do item.
        /// </summary>
        public static EquipmentSlot ResolveQuickEquipTargetSlot(CombatUnitState unit, ItemDefinition def)
        {
            if (def == null || def.Category != ItemCategory.Equipment || def.EquipSlot == EquipmentSlot.None)
                return EquipmentSlot.None;

            EquipmentSlot baseSlot = def.EquipSlot == EquipmentSlot.Accessory ? EquipmentSlot.Ring : def.EquipSlot;
            if (unit == null)
                return baseSlot;

            if (baseSlot == EquipmentSlot.Ring
                && !string.IsNullOrEmpty(unit.EquippedRingId)
                && string.IsNullOrEmpty(unit.EquippedRing2Id))
            {
                return EquipmentSlot.Ring2;
            }

            if (baseSlot == EquipmentSlot.Weapon
                && IsOneHandWeapon(def)
                && !string.IsNullOrEmpty(unit.EquippedWeaponId))
            {
                var mainDef = ItemCatalog.Get(unit.EquippedWeaponId);
                if (IsOneHandWeapon(mainDef) && AreDualWieldCompatible(mainDef, def))
                {
                    return EquipmentSlot.Shield;
                }
            }

            return baseSlot;
        }

        /// <summary>
        /// Valida se <paramref name="candidate"/> pode ser equipado no <paramref name="targetSlot"/> da unidade:
        /// - Em <see cref="EquipmentSlot.Shield"/> (Mão Esquerda): aceita qualquer Escudo OU qualquer Arma de 1 Mão
        ///   compatível com a arma equipada na Mão Direita (ou qualquer Arma 1M se a Mão Direita estiver vazia/2M).
        /// - Bloqueia combinações de estilos incompatíveis (ex.: Adaga + Pistola) e armas de 2 mãos na Mão Esquerda.
        /// </summary>
        public static bool CanEquipInSlot(CombatUnitState unit, ItemDefinition candidate, EquipmentSlot targetSlot, out string reason)
        {
            reason = string.Empty;
            if (candidate == null || candidate.Category != ItemCategory.Equipment || candidate.EquipSlot == EquipmentSlot.None)
            {
                reason = "Este item não é equipável.";
                return false;
            }
            if (candidate.EquipSlot == EquipmentSlot.Backpack)
            {
                reason = "Mochilas devem ser equipadas no slot de Mochila do Esquadrão.";
                return false;
            }

            if (targetSlot == EquipmentSlot.Shield)
            {
                if (IsShieldItem(candidate))
                    return true;

                if (candidate.EquipSlot == EquipmentSlot.Weapon)
                {
                    if (!IsOneHandWeapon(candidate))
                    {
                        reason = "Armas de 2 mãos (ou pares duplos) não podem ser equipadas na Mão Esquerda.";
                        return false;
                    }

                    if (unit != null && !string.IsNullOrEmpty(unit.EquippedWeaponId))
                    {
                        var mainDef = ItemCatalog.Get(unit.EquippedWeaponId);
                        if (IsOneHandWeapon(mainDef) && !AreDualWieldCompatible(mainDef, candidate))
                        {
                            reason = $"Na Mão Esquerda, só é possível combinar Escudo ou outra {GetDualWieldGroupDisplayName(mainDef)} (não combina Corpo a Corpo com Pistola/Arcano).";
                            return false;
                        }
                    }
                    return true;
                }

                reason = "A Mão Esquerda aceita apenas Escudo ou Arma de 1 Mão compatível.";
                return false;
            }

            if (targetSlot == EquipmentSlot.Ring || targetSlot == EquipmentSlot.Ring2)
            {
                bool isRing = candidate.EquipSlot == EquipmentSlot.Ring
                    || candidate.EquipSlot == EquipmentSlot.Ring2
                    || candidate.EquipSlot == EquipmentSlot.Accessory;
                if (!isRing)
                {
                    reason = "Este espaço aceita apenas Anéis.";
                    return false;
                }
                return true;
            }

            if (candidate.EquipSlot != targetSlot)
            {
                reason = $"Este item pertence ao espaço [{GetSlotDisplayName(candidate.EquipSlot)}].";
                return false;
            }
            return true;
        }

        public static string GetSlotDisplayName(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Weapon: return "Arma Principal";
                case EquipmentSlot.Shield: return "Escudo / Mão Sec.";
                case EquipmentSlot.Armor: return "Armadura (Corpo)";
                case EquipmentSlot.Forearm: return "Armadura (Antebraço)";
                case EquipmentSlot.Arm: return "Armadura (Braço)";
                case EquipmentSlot.LegShinKnee: return "Armadura (Perna/Caneleira/Joelho)";
                case EquipmentSlot.Feet: return "Armadura (Pés)";
                case EquipmentSlot.Headpiece: return "Acessório (Cabeça)";
                case EquipmentSlot.Necklace: return "Acessório (Colar 1)";
                case EquipmentSlot.Ring: return "Acessório (Anel 1)";
                case EquipmentSlot.Ring2: return "Acessório (Anel 2)";
                case EquipmentSlot.Gloves: return "Armadura (Luvas / Manoplas)";
                case EquipmentSlot.HiddenWeapon: return "Acessório (Arma Oculta)";
                case EquipmentSlot.Pet: return "Pet Companheiro";
                case EquipmentSlot.Backpack: return "Mochila de Cura";
                default: return slot.ToString();
            }
        }

        public static string GetEquippedItemId(CombatUnitState unit, EquipmentSlot slot)
        {
            if (unit == null) return null;
            switch (slot)
            {
                case EquipmentSlot.Weapon: return unit.EquippedWeaponId;
                case EquipmentSlot.Shield: return unit.EquippedShieldOrOffhandId;
                case EquipmentSlot.Armor: return unit.EquippedArmorId;
                case EquipmentSlot.Forearm: return unit.EquippedForearmId;
                case EquipmentSlot.Arm: return unit.EquippedArmId;
                case EquipmentSlot.LegShinKnee: return unit.EquippedLegShinKneeId;
                case EquipmentSlot.Feet: return unit.EquippedFeetId;
                case EquipmentSlot.Headpiece: return unit.EquippedHeadpieceId;
                case EquipmentSlot.Necklace: return unit.EquippedNecklaceId;
                case EquipmentSlot.Ring:
                case EquipmentSlot.Accessory:
                    return unit.EquippedRingId;
                case EquipmentSlot.Ring2: return unit.EquippedRing2Id;
                case EquipmentSlot.Gloves: return unit.EquippedGlovesId;
                case EquipmentSlot.HiddenWeapon: return unit.EquippedHiddenWeaponId;
                case EquipmentSlot.Pet: return unit.EquippedPetId;
                default: return null;
            }
        }

        public static void SetEquippedItemId(CombatUnitState unit, EquipmentSlot slot, string itemId)
        {
            if (unit == null) return;
            switch (slot)
            {
                case EquipmentSlot.Weapon: unit.EquippedWeaponId = itemId; break;
                case EquipmentSlot.Shield: unit.EquippedShieldOrOffhandId = itemId; break;
                case EquipmentSlot.Armor: unit.EquippedArmorId = itemId; break;
                case EquipmentSlot.Forearm: unit.EquippedForearmId = itemId; break;
                case EquipmentSlot.Arm: unit.EquippedArmId = itemId; break;
                case EquipmentSlot.LegShinKnee: unit.EquippedLegShinKneeId = itemId; break;
                case EquipmentSlot.Feet: unit.EquippedFeetId = itemId; break;
                case EquipmentSlot.Headpiece: unit.EquippedHeadpieceId = itemId; break;
                case EquipmentSlot.Necklace: unit.EquippedNecklaceId = itemId; break;
                case EquipmentSlot.Ring:
                case EquipmentSlot.Accessory:
                    unit.EquippedRingId = itemId;
                    break;
                case EquipmentSlot.Ring2: unit.EquippedRing2Id = itemId; break;
                case EquipmentSlot.Gloves: unit.EquippedGlovesId = itemId; break;
                case EquipmentSlot.HiddenWeapon: unit.EquippedHiddenWeaponId = itemId; break;
                case EquipmentSlot.Pet: unit.EquippedPetId = itemId; break;
            }
        }

        public static bool EquipItem(CombatUnitState unit, string itemId, InventorySystem inv, out string reason)
        {
            return EquipItemInSlot(unit, itemId, EquipmentSlot.None, inv, out reason);
        }

        /// <summary>
        /// Equipa um item em <paramref name="preferredSlot"/> (ou no espaço padrão do item quando <see cref="EquipmentSlot.None"/>).
        /// Suporta empunhadura dupla na Mão Esquerda (<see cref="EquipmentSlot.Shield"/>) com 2 armas de 1 mão do mesmo tipo,
        /// mantendo compatibilidade total com Arma 1M + Escudo 1M (incluindo Pistola + Escudo) e exclusão mútua de 2 Mãos.
        /// </summary>
        private static ItemDefinition ResolveItemDef(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            string clean = itemId.Trim();
            return ItemCatalog.Get(clean) ?? ItemCatalog.Get(clean.ToLowerInvariant());
        }

        public static bool EquipItemInSlot(
            CombatUnitState unit,
            string itemId,
            EquipmentSlot preferredSlot,
            InventorySystem inv,
            out string reason)
        {
            if (unit == null)
            {
                reason = "Unidade inválida.";
                return false;
            }

            string cleanId = string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim();
            var def = ResolveItemDef(cleanId);
            if (def == null || def.Category != ItemCategory.Equipment || def.EquipSlot == EquipmentSlot.None)
            {
                reason = "Este item não é equipável.";
                return false;
            }

            if (def.EquipSlot == EquipmentSlot.Backpack)
            {
                reason = "Mochilas devem ser equipadas no slot de Mochila do Esquadrão.";
                return false;
            }

            string resolvedItemId = !string.IsNullOrEmpty(def.Id) ? def.Id : cleanId;
            if (inv == null || inv.GetCount(resolvedItemId) <= 0)
            {
                reason = $"Você não possui {def.Name} no inventário.";
                return false;
            }

            EquipmentSlot targetSlot;
            if (preferredSlot != EquipmentSlot.None)
            {
                targetSlot = preferredSlot == EquipmentSlot.Accessory ? EquipmentSlot.Ring : preferredSlot;
                if (!CanEquipInSlot(unit, def, targetSlot, out reason))
                    return false;
            }
            else
            {
                targetSlot = def.EquipSlot == EquipmentSlot.Accessory ? EquipmentSlot.Ring : def.EquipSlot;
                // Se equipar um Anel e o Anel 1 já estiver ocupado (com Anel 2 vazio), preenche automaticamente o Anel 2!
                if (targetSlot == EquipmentSlot.Ring && !string.IsNullOrEmpty(unit.EquippedRingId) && string.IsNullOrEmpty(unit.EquippedRing2Id))
                {
                    targetSlot = EquipmentSlot.Ring2;
                }
            }

            string oldItemId = GetEquippedItemId(unit, targetSlot);

            if (!inv.RemoveItem(resolvedItemId, 1))
            {
                reason = "Falha ao remover item do inventário.";
                return false;
            }

            // Regras de Mãos (2 Mãos + Empunhadura Dupla do Mesmo Tipo + Arma 1M & Escudo 1M):
            // 1) Ao equipar na Mão Direita: guarda a Mão Esquerda se a nova arma ocupar 2 mãos, se a Mão Esquerda for Escudo 2M,
            //    ou se a Mão Esquerda contiver uma Arma 1M de família diferente (evita Adaga + Pistola etc.).
            //    Escudo 1M é preservado com qualquer Arma 1M (incl. Pistola + Escudo)!
            // 2) Ao equipar na Mão Esquerda: guarda a Mão Direita se o item da Mão Esquerda ocupar 2 mãos (Escudo 2M)
            //    ou se a Mão Direita estiver com arma de 2 mãos / par duplo.
            string extraUnequippedMsg = "";
            string removedShieldId = null;
            string removedTwoHandId = null;
            if (targetSlot == EquipmentSlot.Weapon && !string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId))
            {
                var offDef = ResolveItemDef(unit.EquippedShieldOrOffhandId);
                bool newOccupiesBoth = OccupiesBothHands(def);
                bool offIsTwoHanded = OccupiesBothHands(offDef);
                bool incompatibleOffhandWeapon = IsOneHandWeapon(offDef)
                    && (!IsOneHandWeapon(def) || !AreDualWieldCompatible(def, offDef));

                if (newOccupiesBoth || offIsTwoHanded || incompatibleOffhandWeapon)
                {
                    removedShieldId = unit.EquippedShieldOrOffhandId;
                    if (!inv.AddItem(removedShieldId, 1))
                    {
                        inv.AddItem(resolvedItemId, 1);
                        reason = $"Inventário cheio/pesado para guardar {offDef?.Name ?? "o item da mão esquerda"}.";
                        return false;
                    }
                    unit.EquippedShieldOrOffhandId = null;
                    if (offIsTwoHanded)
                        extraUnequippedMsg = $" ({offDef?.Name ?? "Escudo de 2 Mãos"} guardado para empunhar arma)";
                    else if (newOccupiesBoth)
                        extraUnequippedMsg = $" ({offDef?.Name ?? "Mão Esquerda"} guardado por usar arma de 2 mãos)";
                    else
                        extraUnequippedMsg = $" ({offDef?.Name ?? "Arma secundária"} guardada por ser de outro tipo)";
                }
            }
            else if (targetSlot == EquipmentSlot.Shield && !string.IsNullOrEmpty(unit.EquippedWeaponId))
            {
                var mainDef = ResolveItemDef(unit.EquippedWeaponId);
                bool offIsTwoHanded = OccupiesBothHands(def);
                if (offIsTwoHanded || OccupiesBothHands(mainDef))
                {
                    removedTwoHandId = mainDef != null && !string.IsNullOrEmpty(mainDef.Id)
                        ? mainDef.Id
                        : unit.EquippedWeaponId;
                    string mainName = mainDef != null && !string.IsNullOrEmpty(mainDef.Name) ? mainDef.Name : removedTwoHandId;
                    if (!inv.AddItem(removedTwoHandId, 1))
                    {
                        inv.AddItem(resolvedItemId, 1);
                        reason = $"Inventário cheio/pesado para guardar {mainName}.";
                        return false;
                    }
                    unit.EquippedWeaponId = null;
                    extraUnequippedMsg = offIsTwoHanded
                        ? $" ({mainName} guardada para empunhar Escudo de 2 Mãos)"
                        : (IsOneHandWeapon(def)
                            ? $" ({mainName} guardada para equipar arma na Mão Esquerda)"
                            : $" ({mainName} guardada para empunhar Escudo)");
                }
            }

            // Regra do Engaste: substituir/guardar um item devolve TODAS as gemas dele à bolsa (transacional).
            var gemSlotsToReturn = new List<EquipmentSlot>(3);
            if (!string.IsNullOrEmpty(oldItemId)) gemSlotsToReturn.Add(targetSlot);
            if (!string.IsNullOrEmpty(removedShieldId)) gemSlotsToReturn.Add(EquipmentSlot.Shield);
            if (!string.IsNullOrEmpty(removedTwoHandId)) gemSlotsToReturn.Add(EquipmentSlot.Weapon);
            List<EquippedGemSocketEntry> returnedGems = null;
            if (gemSlotsToReturn.Count > 0 && !GemSocketRules.TryReturnAllGemsFromSlots(unit, inv, gemSlotsToReturn, out returnedGems))
            {
                if (!string.IsNullOrEmpty(removedShieldId))
                {
                    inv.RemoveItem(removedShieldId, 1);
                    unit.EquippedShieldOrOffhandId = removedShieldId;
                }
                if (!string.IsNullOrEmpty(removedTwoHandId))
                {
                    inv.RemoveItem(removedTwoHandId, 1);
                    unit.EquippedWeaponId = removedTwoHandId;
                }
                inv.AddItem(resolvedItemId, 1);
                reason = "Bolsa cheia/pesada para devolver as gemas engastadas do item trocado.";
                return false;
            }
            int returnedGemCount = returnedGems?.Count ?? 0;

            if (!string.IsNullOrEmpty(oldItemId) && !inv.AddItem(oldItemId, 1))
            {
                GemSocketRules.RestoreReturnedGems(unit, inv, returnedGems);
                if (!string.IsNullOrEmpty(removedShieldId))
                {
                    inv.RemoveItem(removedShieldId, 1);
                    unit.EquippedShieldOrOffhandId = removedShieldId;
                }
                if (!string.IsNullOrEmpty(removedTwoHandId))
                {
                    inv.RemoveItem(removedTwoHandId, 1);
                    unit.EquippedWeaponId = removedTwoHandId;
                }
                inv.AddItem(resolvedItemId, 1);
                reason = "Inventário cheio/pesado para trocar equipamento.";
                return false;
            }

            SetEquippedItemId(unit, targetSlot, resolvedItemId);
            if (targetSlot == EquipmentSlot.Weapon) unit.WeaponManuallyUnequipped = false;
            else if (targetSlot == EquipmentSlot.Shield) unit.OffhandManuallyUnequipped = false;
            else if (targetSlot == EquipmentSlot.Ring) unit.RingManuallyUnequipped = false;
            if (!string.IsNullOrEmpty(removedTwoHandId)) unit.WeaponManuallyUnequipped = true;
            if (!string.IsNullOrEmpty(removedShieldId)) unit.OffhandManuallyUnequipped = true;
            unit.CurrentHp = Math.Min(unit.CurrentHp, unit.MaxHp);
            unit.CurrentMp = Math.Min(unit.CurrentMp, unit.MaxMp);

            string gemReturnMsg = returnedGemCount > 0 ? $" (+{returnedGemCount} gema(s) devolvida(s) à bolsa)" : "";
            reason = $"{unit.DisplayNameWithStars} equipou {def.Name} em [{GetSlotDisplayName(targetSlot)}]{extraUnequippedMsg}{gemReturnMsg}!";
            ItemEquipped?.Invoke();
            EquipmentChanged?.Invoke(unit, targetSlot);
            return true;
        }

        private static readonly EquipmentSlot[] AutoEquipHeroSlots =
        {
            EquipmentSlot.Weapon,
            EquipmentSlot.Shield,
            EquipmentSlot.Armor,
            EquipmentSlot.Headpiece,
            EquipmentSlot.Forearm,
            EquipmentSlot.Arm,
            EquipmentSlot.Gloves,
            EquipmentSlot.LegShinKnee,
            EquipmentSlot.Feet,
            EquipmentSlot.Necklace,
            EquipmentSlot.Ring,
            EquipmentSlot.Ring2,
            EquipmentSlot.HiddenWeapon,
            EquipmentSlot.Pet
        };

        /// <summary>
        /// Pontuação determinística de um equipamento segundo o destino de Auto Evolução do herói.
        /// </summary>
        public static float ScoreItemForDestiny(ItemDefinition def, AutoLevelUpDestinyMode destiny, bool prefersMagic)
        {
            return ScoreItemForDestiny(def, destiny, prefersMagic, UniqueWeaponScalingSystem.MaxCharacterLevel);
        }

        /// <summary>
        /// Pontuação determinística de um equipamento segundo o destino de Auto Evolução do herói,
        /// aplicando escalonamento dinâmico de Armas Únicas (Tier 6) conforme o nível do portador.
        /// </summary>
        public static float ScoreItemForDestiny(ItemDefinition def, AutoLevelUpDestinyMode destiny, bool prefersMagic, int holderLevel)
        {
            if (def == null) return 0f;
            int atk = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusAtk, holderLevel);
            int mag = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMag, holderLevel);
            int bonusDef = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusDef, holderLevel);
            int mDef = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMDef, holderLevel);
            int maxHp = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMaxHp, holderLevel);
            int maxMp = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMaxMp, holderLevel);
            int speed = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusSpeed, holderLevel);
            int str = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusStr, holderLevel);
            int intel = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusInt, holderLevel);
            int dex = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusDex, holderLevel);
            int sta = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusSta, holderLevel);
            float crit = UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusCritChance, holderLevel);
            float hit = UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusHitChance, holderLevel);
            float atkSpd = UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusAttackSpeedPercent, holderLevel);
            float elemRes = UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusElementalResistPercent, holderLevel);
            float debuffRes = UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusDebuffResistPercent, holderLevel);
            float baseScore;
            switch (destiny)
            {
                case AutoLevelUpDestinyMode.Aggressive:
                    baseScore = atk * (prefersMagic ? 1.2f : 3.2f)
                         + mag * (prefersMagic ? 3.2f : 1.2f)
                         + bonusDef * 1.0f
                         + mDef * 0.8f
                         + maxHp * 0.25f
                         + maxMp * 0.35f
                         + speed * 2.4f
                         + str * (prefersMagic ? 0.6f : 2.2f)
                         + intel * (prefersMagic ? 2.2f : 0.6f)
                         + dex * 2.0f
                         + sta * 0.7f
                         + crit * 100f * 2.8f
                         + hit * 100f * 1.6f
                         + def.BonusRange * 6.0f
                         + atkSpd * 100f * 2.4f
                         + elemRes * 100f * 0.8f
                         + debuffRes * 100f * 0.7f
                         + def.BoostedSkillPowerBonusPercent * 100f * 2.2f;
                    break;
                case AutoLevelUpDestinyMode.Defensive:
                    baseScore = atk * 1.0f
                         + mag * 1.0f
                         + bonusDef * 3.0f
                         + mDef * 2.6f
                         + maxHp * 0.75f
                         + maxMp * 0.65f
                         + speed * 1.6f
                         + str * 0.6f
                         + intel * 0.8f
                         + dex * 0.9f
                         + sta * 2.6f
                         + crit * 100f * 0.8f
                         + hit * 100f * 0.9f
                         + def.BonusRange * 3.0f
                         + atkSpd * 100f * 0.9f
                         + elemRes * 100f * 2.4f
                         + debuffRes * 100f * 2.2f
                         + def.BoostedSkillPowerBonusPercent * 100f * 1.2f;
                    break;
                default:
                    baseScore = atk * 2.2f
                         + mag * 2.2f
                         + bonusDef * 1.8f
                         + mDef * 1.6f
                         + maxHp * 0.4f
                         + maxMp * 0.5f
                         + speed * 2.5f
                         + str * 1.5f
                         + intel * 1.5f
                         + dex * 1.5f
                         + sta * 1.5f
                         + crit * 100f * 1.8f
                         + hit * 100f * 1.3f
                         + def.BonusRange * 5.0f
                         + atkSpd * 100f * 1.8f
                         + elemRes * 100f * 1.4f
                         + debuffRes * 100f * 1.2f
                         + def.BoostedSkillPowerBonusPercent * 100f * 1.6f;
                    break;
            }

            if (def.EquipSlot == EquipmentSlot.Pet && !string.IsNullOrEmpty(def.Id))
                baseScore += ScorePetPassiveForDestiny(def.Id, destiny, prefersMagic);

            return baseScore;
        }

        private static float ScorePetPassiveForDestiny(string petId, AutoLevelUpDestinyMode destiny, bool prefersMagic)
        {
            var p = PetPassiveEffectsSystem.GetForPet(petId);
            if (p == null) return 0f;

            switch (destiny)
            {
                case AutoLevelUpDestinyMode.Aggressive:
                    return p.PhysicalDamageBonusPercent * 100f * (prefersMagic ? 1.0f : 2.6f)
                         + p.MagicalDamageBonusPercent * 100f * (prefersMagic ? 2.6f : 1.0f)
                         + p.CritDamageBonusPercent * 100f * 1.8f
                         + p.BackFlankDamageBonusPercent * 100f * 1.4f
                         + p.ExecuteBelow50HpBonusPercent * 100f * 1.5f
                         + p.DefPenetrationPercent * 100f * (prefersMagic ? 0.8f : 2.0f)
                         + p.MDefPenetrationPercent * 100f * (prefersMagic ? 2.0f : 0.8f)
                         + p.FireDamageBonusPercent * 100f * 1.6f
                         + p.BonusAttackSpeedPercent * 100f * 2.2f
                         + p.DoubleActionEchoChance * 100f * 3.0f
                         + p.CooldownReductionPercent * 100f * 2.0f
                         + p.MpCostDiscountPercent * 100f * (prefersMagic ? 1.6f : 0.8f)
                         + p.PhysicalDamageTakenReduction * 100f * 0.9f
                         + p.AllDamageTakenReduction * 100f * 1.2f
                         + p.AllElementalResistPercent * 100f * 0.8f
                         + p.DebuffResistPercent * 100f * 0.7f
                         + p.HealingBonusPercent * 100f * 0.7f
                         + p.ReflectMeleePercent * 100f * 0.8f
                         + p.ReflectAllPercent * 100f * 1.1f
                         + p.PercentHpRegenPerRound * 100f * 1.0f
                         + p.PercentMpRegenPerRound * 100f * 1.0f
                         + p.BonusMoveSpeedPercent * 100f * 1.4f
                         + p.BonusDropRatePercent * 100f * 0.9f
                         + p.BonusXpPercent * 100f * 0.9f
                         + p.BonusGoldPercent * 100f * 0.8f
                         + (p.StartsWithHaste ? 18f : 0f)
                         + (p.StartsWithShield ? 12f : 0f)
                         + (p.StartsWithProtect ? 12f : 0f)
                         + (p.StartsWithShell ? 12f : 0f)
                         + (p.StartsWithReraise ? 14f : 0f)
                         + (p.ImmuneKnockback ? 8f : 0f)
                         + (p.ImmunePetrifyOrDoom ? 8f : 0f)
                         + (p.ImmuneSlowOrStop ? 10f : 0f);
                case AutoLevelUpDestinyMode.Defensive:
                    return p.PhysicalDamageBonusPercent * 100f * 1.4f
                         + p.MagicalDamageBonusPercent * 100f * 1.4f
                         + p.CritDamageBonusPercent * 100f * 1.1f
                         + p.BackFlankDamageBonusPercent * 100f * 1.0f
                         + p.ExecuteBelow50HpBonusPercent * 100f * 1.0f
                         + p.DefPenetrationPercent * 100f * 1.0f
                         + p.MDefPenetrationPercent * 100f * 1.0f
                         + p.FireDamageBonusPercent * 100f * 1.0f
                         + p.BonusAttackSpeedPercent * 100f * 1.1f
                         + p.DoubleActionEchoChance * 100f * 1.8f
                         + p.CooldownReductionPercent * 100f * 1.4f
                         + p.MpCostDiscountPercent * 100f * 1.1f
                         + p.PhysicalDamageTakenReduction * 100f * 1.8f
                         + p.AllDamageTakenReduction * 100f * 2.2f
                         + p.AllElementalResistPercent * 100f * 1.6f
                         + p.DebuffResistPercent * 100f * 1.5f
                         + p.HealingBonusPercent * 100f * 1.6f
                         + p.ReflectMeleePercent * 100f * 1.2f
                         + p.ReflectAllPercent * 100f * 1.6f
                         + p.PercentHpRegenPerRound * 100f * 1.8f
                         + p.PercentMpRegenPerRound * 100f * 1.4f
                         + p.BonusMoveSpeedPercent * 100f * 1.0f
                         + p.BonusDropRatePercent * 100f * 0.9f
                         + p.BonusXpPercent * 100f * 0.9f
                         + p.BonusGoldPercent * 100f * 0.8f
                         + (p.StartsWithHaste ? 9f : 0f)
                         + (p.StartsWithShield ? 10f : 0f)
                         + (p.StartsWithProtect ? 10f : 0f)
                         + (p.StartsWithShell ? 10f : 0f)
                         + (p.StartsWithReraise ? 14f : 0f)
                         + (p.ImmuneKnockback ? 8f : 0f)
                         + (p.ImmunePetrifyOrDoom ? 9f : 0f)
                         + (p.ImmuneSlowOrStop ? 8f : 0f);
                default:
                    return p.PhysicalDamageBonusPercent * 100f * 1.8f
                         + p.MagicalDamageBonusPercent * 100f * 1.8f
                         + p.CritDamageBonusPercent * 100f * 1.2f
                         + p.BackFlankDamageBonusPercent * 100f * 1.0f
                         + p.ExecuteBelow50HpBonusPercent * 100f * 1.0f
                         + p.DefPenetrationPercent * 100f * 1.4f
                         + p.MDefPenetrationPercent * 100f * 1.4f
                         + p.FireDamageBonusPercent * 100f * 1.1f
                         + p.BonusAttackSpeedPercent * 100f * 1.6f
                         + p.DoubleActionEchoChance * 100f * 2.5f
                         + p.CooldownReductionPercent * 100f * 1.8f
                         + p.MpCostDiscountPercent * 100f * 1.2f
                         + p.PhysicalDamageTakenReduction * 100f * 1.6f
                         + p.AllDamageTakenReduction * 100f * 2.2f
                         + p.AllElementalResistPercent * 100f * 1.4f
                         + p.DebuffResistPercent * 100f * 1.2f
                         + p.HealingBonusPercent * 100f * 1.4f
                         + p.ReflectMeleePercent * 100f * 1.1f
                         + p.ReflectAllPercent * 100f * 1.6f
                         + p.PercentHpRegenPerRound * 100f * 1.8f
                         + p.PercentMpRegenPerRound * 100f * 1.4f
                         + p.BonusMoveSpeedPercent * 100f * 1.3f
                         + p.BonusDropRatePercent * 100f * 0.9f
                         + p.BonusXpPercent * 100f * 0.9f
                         + p.BonusGoldPercent * 100f * 0.8f
                         + (p.StartsWithHaste ? 15f : 0f)
                         + (p.StartsWithShield ? 16f : 0f)
                         + (p.StartsWithProtect ? 16f : 0f)
                         + (p.StartsWithShell ? 16f : 0f)
                         + (p.StartsWithReraise ? 20f : 0f)
                         + (p.ImmuneKnockback ? 11f : 0f)
                         + (p.ImmunePetrifyOrDoom ? 12f : 0f)
                         + (p.ImmuneSlowOrStop ? 12f : 0f);
            }
        }

        /// <summary>
        /// Equipa automaticamente os melhores equipamentos disponíveis na bolsa compartilhada para cada slot do herói,
        /// respeitando o pilar de destino (Agressivo / Equilibrado / Defensivo), limite de peso/espaço e proteção 2M vs 1M+Escudo.
        /// Nunca remove equipamentos de outros aliados nem substitui um item por outro equivalente/inferior.
        /// </summary>
        public static int AutoEquipBestFromInventory(
            CombatUnitState unit,
            InventorySystem inv,
            AutoLevelUpDestinyMode destiny,
            out List<string> equippedNames)
        {
            equippedNames = new List<string>();
            if (unit == null || inv == null)
                return 0;

            bool hasBagStacks = inv.Stacks != null && inv.Stacks.Count > 0;
            bool hasHistoricalStacks = inv.HistoricalStacks != null && inv.HistoricalStacks.Count > 0;
            bool hasOwnedPets = inv.OwnedPetIds != null && inv.OwnedPetIds.Count > 0;
            if (!hasBagStacks && !hasHistoricalStacks && !hasOwnedPets)
                return 0;

            bool prefersMagic = unit.BaseMag > unit.BaseAtk;
            var candidateIds = new List<string>();
            for (int s = 0; s < AutoEquipHeroSlots.Length; s++)
            {
                EquipmentSlot slot = AutoEquipHeroSlots[s];

                // Não troca uma arma de 2 mãos por apenas um escudo/arma secundária
                if (slot == EquipmentSlot.Shield && !string.IsNullOrEmpty(unit.EquippedWeaponId))
                {
                    var mainDef = ResolveItemDef(unit.EquippedWeaponId);
                    if (OccupiesBothHands(mainDef)) continue;
                }

                string curId = GetEquippedItemId(unit, slot);
                ItemDefinition curDef = ResolveItemDef(curId);
                float curScore = curDef != null ? ScoreItemForDestiny(curDef, destiny, prefersMagic, unit.Level) : 0f;

                float offhandScoreIfTwoHandSwap = 0f;
                if (slot == EquipmentSlot.Weapon && !string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId))
                {
                    var offDef = ResolveItemDef(unit.EquippedShieldOrOffhandId);
                    if (offDef != null)
                        offhandScoreIfTwoHandSwap = ScoreItemForDestiny(offDef, destiny, prefersMagic, unit.Level);
                }

                candidateIds.Clear();
                CollectAutoEquipCandidates(inv.Stacks, unit, slot, curDef, curScore, offhandScoreIfTwoHandSwap, destiny, prefersMagic, candidateIds);
                CollectAutoEquipCandidates(inv.HistoricalStacks, unit, slot, curDef, curScore, offhandScoreIfTwoHandSwap, destiny, prefersMagic, candidateIds);
                if (slot == EquipmentSlot.Pet)
                    CollectAutoEquipPetCandidates(inv.OwnedPetIds, unit, curDef, curScore, destiny, prefersMagic, candidateIds);

                if (candidateIds.Count == 0) continue;

                candidateIds.Sort((a, b) =>
                {
                    float sa = ScoreItemForDestiny(ResolveItemDef(a), destiny, prefersMagic, unit.Level);
                    float sb = ScoreItemForDestiny(ResolveItemDef(b), destiny, prefersMagic, unit.Level);
                    return sb.CompareTo(sa);
                });

                for (int c = 0; c < candidateIds.Count; c++)
                {
                    string pickId = candidateIds[c];
                    var pickDef = ResolveItemDef(pickId);
                    if (EquipItemInSlot(unit, pickId, slot, inv, out _))
                    {
                        equippedNames.Add(pickDef != null && !string.IsNullOrEmpty(pickDef.Name) ? pickDef.Name : pickId);
                        break;
                    }
                }
            }

            return equippedNames.Count;
        }

        private static void CollectAutoEquipCandidates(
            IList<ItemStack> stacks,
            CombatUnitState unit,
            EquipmentSlot slot,
            ItemDefinition curDef,
            float curScore,
            float offhandScoreIfTwoHandSwap,
            AutoLevelUpDestinyMode destiny,
            bool prefersMagic,
            List<string> candidateIds)
        {
            if (stacks == null || stacks.Count == 0) return;
            for (int i = 0; i < stacks.Count; i++)
            {
                var st = stacks[i];
                if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                var candDef = ResolveItemDef(st.ItemId);
                if (candDef == null || candDef.Category != ItemCategory.Equipment) continue;
                if (!CanEquipInSlot(unit, candDef, slot, out _)) continue;

                float candScore = ScoreItemForDestiny(candDef, destiny, prefersMagic, unit.Level);
                if (candScore <= 0.5f) continue;

                float baseline = curScore;
                if (slot == EquipmentSlot.Weapon && OccupiesBothHands(candDef))
                    baseline = curScore + offhandScoreIfTwoHandSwap;

                if (curDef != null && string.Equals(candDef.Id, curDef.Id, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (candScore <= baseline + 0.5f)
                    continue;

                string candId = !string.IsNullOrEmpty(candDef.Id) ? candDef.Id : st.ItemId.Trim();
                AddDistinctCandidate(candidateIds, candId);
            }
        }

        private static void CollectAutoEquipPetCandidates(
            IList<string> ownedPetIds,
            CombatUnitState unit,
            ItemDefinition curDef,
            float curScore,
            AutoLevelUpDestinyMode destiny,
            bool prefersMagic,
            List<string> candidateIds)
        {
            if (ownedPetIds == null || ownedPetIds.Count == 0) return;
            for (int i = 0; i < ownedPetIds.Count; i++)
            {
                string rawPetId = ownedPetIds[i];
                if (string.IsNullOrWhiteSpace(rawPetId)) continue;
                var candDef = ResolveItemDef(rawPetId);
                if (candDef == null || candDef.Category != ItemCategory.Equipment || !HistoricalItemRules.IsPet(candDef)) continue;
                if (!CanEquipInSlot(unit, candDef, EquipmentSlot.Pet, out _)) continue;

                if (curDef != null && string.Equals(candDef.Id, curDef.Id, StringComparison.OrdinalIgnoreCase))
                    continue;

                float candScore = ScoreItemForDestiny(candDef, destiny, prefersMagic, unit.Level);
                if (candScore <= 0.5f) continue;
                if (candScore <= curScore + 0.5f) continue;

                string candId = !string.IsNullOrEmpty(candDef.Id) ? candDef.Id : rawPetId.Trim();
                AddDistinctCandidate(candidateIds, candId);
            }
        }

        private static void AddDistinctCandidate(List<string> candidateIds, string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            for (int k = 0; k < candidateIds.Count; k++)
            {
                if (string.Equals(candidateIds[k], itemId, StringComparison.OrdinalIgnoreCase))
                    return;
            }
            candidateIds.Add(itemId);
        }

        public static bool UnequipSlot(CombatUnitState unit, EquipmentSlot slot, InventorySystem inv, out string reason)
        {
            if (unit == null)
            {
                reason = "Unidade inválida.";
                return false;
            }

            string oldItemId = GetEquippedItemId(unit, slot);
            if (string.IsNullOrEmpty(oldItemId))
            {
                reason = "Este slot já está vazio.";
                return false;
            }

            // Gemas primeiro (transacional): se não couberem na bolsa, nada muda.
            List<EquippedGemSocketEntry> returnedEntries = null;
            if (inv != null && !GemSocketRules.TryReturnAllGemsFromSlots(unit, inv, new[] { slot }, out returnedEntries))
            {
                reason = "Bolsa cheia/pesada para devolver as gemas engastadas.";
                return false;
            }

            if (inv != null && !inv.TryAddItemWithReason(oldItemId, 1, out InventoryRejectReason rejectReason))
            {
                GemSocketRules.RestoreReturnedGems(unit, inv, returnedEntries);
                reason = rejectReason == InventoryRejectReason.WeightExceeded
                    ? "Mochila acima do peso máximo para guardar o equipamento."
                    : (rejectReason == InventoryRejectReason.GridFull
                        ? "Mochila sem espaço livre na grade para guardar o equipamento."
                        : "Inventário cheio para guardar o equipamento.");
                return false;
            }

            SetEquippedItemId(unit, slot, null);
            if (slot == EquipmentSlot.Weapon) unit.WeaponManuallyUnequipped = true;
            else if (slot == EquipmentSlot.Shield) unit.OffhandManuallyUnequipped = true;
            else if (slot == EquipmentSlot.Ring) unit.RingManuallyUnequipped = true;
            int returnedGems = returnedEntries?.Count ?? 0;
            unit.CurrentHp = Math.Min(unit.CurrentHp, unit.MaxHp);
            unit.CurrentMp = Math.Min(unit.CurrentMp, unit.MaxMp);
            var def = ResolveItemDef(oldItemId);
            string gemSuffix = returnedGems > 0 ? $" (+{returnedGems} gema(s) devolvida(s) à bolsa)" : "";
            reason = $"{unit.DisplayNameWithStars} desequipou {def?.Name ?? oldItemId}{gemSuffix}.";
            EquipmentChanged?.Invoke(unit, slot);
            return true;
        }
    }

    /// <summary>
    /// Instantâneo de HP/MP de um membro, gravado no momento do save do checkpoint.
    /// </summary>
    [Serializable]
    public class PartyVitalSnapshot
    {
        public string UnitId;
        public int CurrentHp;
        public int CurrentMp;
    }

    public static class ConsumableAndFoodRules
    {
        internal static bool TryConsumeSingleFromInventory(
            InventorySystem inv,
            string itemId,
            string preferredPlacementId)
        {
            if (inv == null || string.IsNullOrEmpty(itemId))
                return false;

            if (!string.IsNullOrWhiteSpace(preferredPlacementId))
            {
                inv.EnsureGridSynchronized();
                if (inv.GridPlacements == null)
                    return false;

                for (int i = 0; i < inv.GridPlacements.Count; i++)
                {
                    var p = inv.GridPlacements[i];
                    if (p == null || p.Quantity <= 0)
                        continue;
                    if (!string.Equals(p.PlacementId, preferredPlacementId, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!string.Equals(p.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                        return false;

                    return inv.RemovePlacement(p.PlacementId, 1);
                }

                return false;
            }

            return inv.RemoveItem(itemId, 1);
        }

        /// <summary>
        /// Aplica poções de HP ou a extremamente rara Poção de Mana (e Elixir de CT).
        /// Prioriza consumo da Mochila de Cura; fora de expedição restrita pode usar fallback do inventário.
        /// </summary>
        public static bool UseMedicalItem(
            string itemId,
            CombatUnitState target,
            MedicalBackpackState backpack,
            InventorySystem fallbackInv,
            bool requireBackpackOnly,
            out string reason)
        {
            return UseMedicalItem(
                itemId,
                target,
                backpack,
                fallbackInv,
                requireBackpackOnly,
                out reason,
                preferMainInventoryOverBackpack: false,
                preferredPlacementId: null);
        }

        /// <summary>
        /// Sobrecarga que permite priorizar o inventário principal (e opcionalmente um PlacementId exato)
        /// antes da Mochila de Cura quando <paramref name="requireBackpackOnly"/> for falso.
        /// </summary>
        public static bool UseMedicalItem(
            string itemId,
            CombatUnitState target,
            MedicalBackpackState backpack,
            InventorySystem fallbackInv,
            bool requireBackpackOnly,
            out string reason,
            bool preferMainInventoryOverBackpack,
            string preferredPlacementId = null)
        {
            if (target == null)
            {
                reason = "Alvo inválido.";
                return false;
            }

            var def = ItemCatalog.Get(itemId);
            if (def == null || !def.IsMedicalSupply)
            {
                reason = "Item não é uma poção ou suprimento médico válido.";
                return false;
            }

            if (string.Equals(def.Id, "pot_oblivion", StringComparison.OrdinalIgnoreCase))
            {
                bool resetOk = ExperienceSystem.UsePotionOfOblivion(
                    target, backpack, fallbackInv, LocalizationCatalog.ActiveLanguage, out _, out reason);
                if (resetOk)
                    MedicalItemUsed?.Invoke(target, def.Id, def.Name);
                return resetOk;
            }

            if (!target.IsAlive && !(target.CanBeRevived && def.HealHp > 0))
            {
                reason = "Unidade não pode receber itens neste estado.";
                return false;
            }

            var tieredHealSpec = CombatEarlyGameBalanceSystem.GetHealingPotionSpec(itemId);
            var tieredManaSpec = CombatEarlyGameBalanceSystem.GetManaPotionSpec(itemId);

            // Regra estrita (prioridade máxima): se já estiver sob efeito de qualquer poção de cura contínua (VitalityRegen),
            // bloqueia outro uso do mesmo tipo sem consumir — mesmo que o HP tenha acabado de encostar no máximo!
            if (tieredHealSpec != null && target.IsAlive && !target.CanBeRevived && target.ActivePotionBuffs != null)
            {
                var existingHeal = target.ActivePotionBuffs.Find(b => b != null && b.Category == PotionBuffCategory.VitalityRegen && b.RemainingSeconds > 0f);
                if (existingHeal != null)
                {
                    int secs = Math.Max(1, (int)Math.Ceiling(existingHeal.RemainingSeconds));
                    reason = LocalizationCatalog.T(
                        $"{target.DisplayNameWithStars} já está sob efeito de uma poção de cura ({existingHeal.Name} · {secs}s restantes).",
                        $"{target.DisplayNameWithStars} is already under a healing potion effect ({existingHeal.Name} · {secs}s left).");
                    return false;
                }
            }

            // Regra estrita paralela para Poções de Mana (ManaRegen): empilha livremente com Poção de Vida,
            // mas bloqueia duplicata de Mana sem consumir — mesmo que o MP tenha atingido 100% durante o efeito!
            if (tieredManaSpec != null && target.IsAlive && !target.CanBeRevived && target.ActivePotionBuffs != null)
            {
                var existingMana = target.ActivePotionBuffs.Find(b => b != null && b.Category == PotionBuffCategory.ManaRegen && b.RemainingSeconds > 0f);
                if (existingMana != null)
                {
                    int secs = Math.Max(1, (int)Math.Ceiling(existingMana.RemainingSeconds));
                    reason = LocalizationCatalog.T(
                        $"{target.DisplayNameWithStars} já está sob efeito de uma poção de mana ({existingMana.Name} · {secs}s restantes).",
                        $"{target.DisplayNameWithStars} is already under a mana potion effect ({existingMana.Name} · {secs}s left).");
                    return false;
                }
            }

            bool needHp = def.HealHp > 0 && target.CurrentHp < target.MaxHp;
            bool needMp = (def.RestoreMp > 0 || tieredManaSpec != null || (tieredHealSpec != null && tieredHealSpec.ManaPercentPerSecond > 0f)) && target.CurrentMp < target.MaxMp;
            bool needCt = def.CtBoost > 0f && target.ChargeTime < 100f;
            if (!needHp && !needMp && !needCt && !target.CanBeRevived)
            {
                reason = $"{target.DisplayNameWithStars} já está com HP/MP/CT no máximo.";
                return false;
            }

            bool consumedFromBackpack = false;
            bool consumed;
            if (preferMainInventoryOverBackpack && !requireBackpackOnly)
            {
                consumed = TryConsumeSingleFromInventory(fallbackInv, itemId, preferredPlacementId);
                if (!consumed && string.IsNullOrWhiteSpace(preferredPlacementId))
                {
                    consumedFromBackpack = backpack != null && backpack.TryConsumeOne(itemId);
                    consumed = consumedFromBackpack;
                }
            }
            else
            {
                consumedFromBackpack = backpack != null && backpack.TryConsumeOne(itemId);
                consumed = consumedFromBackpack;
                if (!consumed && !requireBackpackOnly)
                    consumed = TryConsumeSingleFromInventory(fallbackInv, itemId, preferredPlacementId);
            }

            if (!consumed)
            {
                reason = (!requireBackpackOnly && preferMainInventoryOverBackpack)
                    ? (string.IsNullOrWhiteSpace(preferredPlacementId)
                        ? $"Sem {def.Name} disponível no Inventário ou na Mochila de Cura."
                        : $"Sem {def.Name} disponível no slot selecionado do Inventário.")
                    : $"Sem {def.Name} disponível na Mochila de Cura.";
                return false;
            }

            int hpBefore = target.CurrentHp;
            int mpBefore = target.CurrentMp;

            if (def.HealHp > 0)
            {
                if (target.CanBeRevived)
                {
                    target.IsDowned = false;
                    target.DownedRoundsRemaining = 0;
                    target.CurrentHp = Math.Min(target.MaxHp, Math.Max(def.HealHp, target.MaxHp / 3));
                }
                else if (tieredHealSpec != null)
                {
                    // Poção de Vida: recupera apenas % HP Máx/s ao longo da duração (sem recuperar Mana)
                    int firstHpTick = Math.Max(1, (int)Math.Round(target.MaxHp * tieredHealSpec.HealPercentPerSecond));
                    target.CurrentHp = Math.Min(target.MaxHp, target.CurrentHp + firstHpTick);

                    float mpCarry = 0f;
                    if (tieredHealSpec.ManaPercentPerSecond > 0f && target.MaxMp > 0)
                    {
                        float firstMpExact = target.MaxMp * tieredHealSpec.ManaPercentPerSecond;
                        int firstMpInt = (int)Math.Floor(firstMpExact + 1e-4f);
                        mpCarry = Math.Max(0f, firstMpExact - firstMpInt);
                        if (firstMpInt > 0 && target.CurrentMp < target.MaxMp)
                            target.CurrentMp = Math.Min(target.MaxMp, target.CurrentMp + firstMpInt);
                    }

                    float hpRem = Math.Max(0f, tieredHealSpec.DurationSeconds - 1f);
                    float mpRem = tieredHealSpec.ManaPercentPerSecond > 0f
                        ? Math.Max(0f, tieredHealSpec.ManaDurationSeconds - 1f)
                        : 0f;
                    float totalDur = Math.Max(tieredHealSpec.DurationSeconds, tieredHealSpec.ManaDurationSeconds);
                    float maxRem = Math.Max(1f, Math.Max(hpRem, mpRem));

                    if (target.ActivePotionBuffs == null)
                        target.ActivePotionBuffs = new List<ActivePotionBuff>();
                    target.ActivePotionBuffs.RemoveAll(b => b.Category == PotionBuffCategory.VitalityRegen && b.Tier <= tieredHealSpec.Tier);
                    target.ActivePotionBuffs.Add(new ActivePotionBuff
                    {
                        PotionId = tieredHealSpec.ItemId,
                        Name = tieredHealSpec.DisplayName,
                        Category = PotionBuffCategory.VitalityRegen,
                        Tier = tieredHealSpec.Tier,
                        RemainingSeconds = maxRem,
                        TotalSeconds = totalDur,
                        RegenHpPercentPerSecond = tieredHealSpec.HealPercentPerSecond,
                        RegenMpPercentPerSecond = tieredHealSpec.ManaPercentPerSecond,
                        RegenMpCarryBuffer = mpCarry,
                        UsesSplitRegenTimers = true,
                        HpRegenRemainingSeconds = hpRem,
                        MpRegenRemainingSeconds = mpRem
                    });
                }
                else
                {
                    target.CurrentHp = Math.Min(target.MaxHp, target.CurrentHp + def.HealHp);
                }
            }

            if (tieredManaSpec != null)
            {
                // Poção de Mana: recupera % MP Máx/s ao longo da duração (igual à Poção de Vida!)
                float firstMpExact = target.MaxMp * tieredManaSpec.ManaPercentPerSecond;
                int firstMpTick = Math.Max(1, (int)Math.Round(firstMpExact));
                float mpCarry = Math.Max(0f, firstMpExact - firstMpTick);
                target.CurrentMp = Math.Min(target.MaxMp, target.CurrentMp + firstMpTick);

                float mpRem = Math.Max(1f, tieredManaSpec.DurationSeconds - 1f);
                if (target.ActivePotionBuffs == null)
                    target.ActivePotionBuffs = new List<ActivePotionBuff>();
                target.ActivePotionBuffs.RemoveAll(b => b.Category == PotionBuffCategory.ManaRegen && b.Tier <= tieredManaSpec.Tier);
                target.ActivePotionBuffs.Add(new ActivePotionBuff
                {
                    PotionId = tieredManaSpec.ItemId,
                    Name = tieredManaSpec.DisplayName,
                    Category = PotionBuffCategory.ManaRegen,
                    Tier = tieredManaSpec.Tier,
                    RemainingSeconds = mpRem,
                    TotalSeconds = tieredManaSpec.DurationSeconds,
                    RegenHpPercentPerSecond = 0f,
                    RegenMpPercentPerSecond = tieredManaSpec.ManaPercentPerSecond,
                    RegenMpCarryBuffer = mpCarry,
                    UsesSplitRegenTimers = true,
                    HpRegenRemainingSeconds = 0f,
                    MpRegenRemainingSeconds = mpRem
                });
            }
            else if (def.RestoreMp > 0)
            {
                target.CurrentMp = Math.Min(target.MaxMp, target.CurrentMp + def.RestoreMp);
            }

            if (def.CtBoost > 0f)
                target.ChargeTime = Math.Min(100f, target.ChargeTime + def.CtBoost);

            int hpGained = target.CurrentHp - hpBefore;
            int mpGained = target.CurrentMp - mpBefore;
            SurvivalNeedsSystem.ApplyConsumption(target, def, out float potHunger, out float potThirst);
            string needsSuffix = SurvivalNeedsSystem.FormatNeedsDeltaSuffix(potHunger, potThirst);
            string sourceTag = consumedFromBackpack ? "Mochila" : "Inventário";
            reason = $"{target.DisplayNameWithStars} usou {def.Name} ({sourceTag}): " +
                     (hpGained > 0 ? $"+{hpGained} HP " : "") +
                     (mpGained > 0 ? $"+{mpGained} MP " : "") +
                     (def.CtBoost > 0f ? $"+{def.CtBoost:0}% CT" : "") +
                     needsSuffix;
            MedicalItemUsed?.Invoke(target, def.Id, def.Name);
            return true;
        }

        /// <summary>Disparado quando qualquer poção/item médico é consumido (permite ao HUD exibir o efeito mesmo em poções instantâneas como MP/CT).</summary>
        public static event Action<CombatUnitState, string, string> MedicalItemUsed;

        /// <summary>
        /// Consome comida de Buff, Comida Especial, Bebida Artesanal ou Provisão/Bebida de Sobrevivência (Fome &amp; Sede).
        /// - Bebidas (IsDrink) coexistem livremente com comidas sólidas e banquetes, ativam Escudo de Hidratação,
        ///   concedem impulso de CT (estimulantes) e purificam debuffs negativos conforme seu perfil;
        /// - Nunca restaura Mana gasta (Mana só volta ao dormir no acampamento ou na nave, ou com Poção de Mana).
        /// </summary>
        /// <summary>Comidas e bebidas (ItemCategory.Food) elegíveis para consumo imediato no duplo-clique (2×).</summary>
        public static bool IsDirectDoubleClickFoodOrDrink(ItemDefinition def)
        {
            return def != null && def.Category == ItemCategory.Food;
        }

        /// <summary>
        /// Consumíveis elegíveis para uso imediato no duplo-clique (2×) do inventário:
        /// poções (exceto Poção do Esquecimento para evitar reset acidental), suprimentos médicos,
        /// comidas e bebidas.
        /// </summary>
        public static bool IsDirectDoubleClickConsumable(ItemDefinition def)
        {
            if (def == null) return false;
            if (def.Category == ItemCategory.Food) return true;
            if (string.Equals(def.Id, "pot_oblivion", StringComparison.OrdinalIgnoreCase)) return false;
            return PotionBuffSystem.IsBuffPotion(def.Id) || def.IsMedicalSupply;
        }

        /// <summary>
        /// Verifica se a unidade já possui um buff ativo da mesma família culinária/bebida (ou especial do mesmo canal).
        /// </summary>
        public static bool TryGetActiveSameFamilyFoodBuff(CombatUnitState unit, string foodItemId, out ActiveFoodBuff existing)
        {
            existing = null;
            if (unit == null || string.IsNullOrEmpty(foodItemId) || unit.ActiveFoodBuffs == null) return false;
            var def = ItemCatalog.Get(foodItemId);
            if (def == null || def.Category != ItemCategory.Food) return false;

            string familyId = ItemCatalog.GetBaseFoodFamilyId(foodItemId);
            existing = unit.ActiveFoodBuffs.Find(b =>
                b != null && b.RemainingSeconds > 0f &&
                (string.Equals(ItemCatalog.GetBaseFoodFamilyId(b.FoodId), familyId, StringComparison.OrdinalIgnoreCase)
                 || (def.IsSpecialFood && b.IsSpecialFood && b.IsDrink == def.IsDrink)));
            return existing != null;
        }

        private static bool IsFoodBuffSuperior(ActiveFoodBuff buff, ItemDefinition catalogDef)
        {
            if (buff == null) return false;
            if (catalogDef != null && catalogDef.IsSuperiorQuality) return true;
            return ItemCatalog.IsSuperiorFoodId(buff.FoodId);
        }

        internal static float ComputeFoodBuffMagnitude(
            int atk, int mag, int def, int spd, int maxHp, int maxMp, float critChance, float hitChance)
        {
            return atk * 12f
                   + mag * 12f
                   + def * 10f
                   + spd * 16f
                   + maxHp * 1.2f
                   + maxMp * 1.5f
                   + critChance * 400f
                   + hitChance * 200f;
        }

        private static int CompareFoodBuffStrength(
            bool aSuperior, int aRarity, float aMag,
            bool bSuperior, int bRarity, float bMag)
        {
            if (aSuperior != bSuperior) return aSuperior ? 1 : -1;
            if (aRarity != bRarity) return aRarity > bRarity ? 1 : -1;
            if (aMag > bMag + 0.01f) return 1;
            if (bMag > aMag + 0.01f) return -1;
            return 0;
        }

        private static bool TryGetConflictingActiveFoodBuff(
            CombatUnitState unit,
            ItemDefinition foodDef,
            string targetFamily,
            out ActiveFoodBuff existing)
        {
            existing = null;
            if (unit?.ActiveFoodBuffs == null || foodDef == null)
                return false;

            for (int i = 0; i < unit.ActiveFoodBuffs.Count; i++)
            {
                var b = unit.ActiveFoodBuffs[i];
                if (b == null || b.RemainingSeconds <= 0f) continue;

                bool sameFamily = string.Equals(
                    ItemCatalog.GetBaseFoodFamilyId(b.FoodId),
                    targetFamily,
                    StringComparison.OrdinalIgnoreCase);
                bool specialConflict = foodDef.IsSpecialFood && b.IsSpecialFood && b.IsDrink == foodDef.IsDrink;
                if (!sameFamily && !specialConflict)
                    continue;

                // Alinhado com KitchenCookingSystem.HasConflictingActiveFoodBuff:
                // só permite sobrepor buff normal quando é a versão Superior ★ da MESMA família.
                bool isExistingSuperior = IsFoodBuffSuperior(b, ItemCatalog.Get(b.FoodId));
                if (foodDef.IsSuperiorQuality && sameFamily && !isExistingSuperior)
                    continue;

                existing = b;
                return true;
            }
            return false;
        }

        private static ActiveFoodBuff FindStrongerConflictingFoodBuff(
            CombatUnitState unit,
            ItemDefinition incomingDef,
            string targetFamily)
        {
            if (unit?.ActiveFoodBuffs == null || incomingDef == null)
                return null;

            bool incomingSuperior = incomingDef.IsSuperiorQuality || ItemCatalog.IsSuperiorFoodId(incomingDef.Id);
            int incomingRarity = (int)incomingDef.RarityTier;
            float incomingMag = ComputeFoodBuffMagnitude(
                incomingDef.BuffAtk, incomingDef.BuffMag, incomingDef.BuffDef, incomingDef.BuffSpeed,
                incomingDef.BuffMaxHp, incomingDef.BuffMaxMp, incomingDef.BuffCritChance, incomingDef.BuffHitChance);

            ActiveFoodBuff strongest = null;
            bool strongestSuperior = false;
            int strongestRarity = -1;
            float strongestMag = -1f;

            for (int i = 0; i < unit.ActiveFoodBuffs.Count; i++)
            {
                var b = unit.ActiveFoodBuffs[i];
                if (b == null || b.RemainingSeconds <= 0f) continue;

                bool sameFamily = string.Equals(
                    ItemCatalog.GetBaseFoodFamilyId(b.FoodId),
                    targetFamily,
                    StringComparison.OrdinalIgnoreCase);
                bool specialConflict = incomingDef.IsSpecialFood && b.IsSpecialFood && b.IsDrink == incomingDef.IsDrink;
                if (!sameFamily && !specialConflict)
                    continue;

                var existingDef = ItemCatalog.Get(b.FoodId);
                bool existingSuperior = IsFoodBuffSuperior(b, existingDef);
                int existingRarity = existingDef != null
                    ? (int)existingDef.RarityTier
                    : (existingSuperior
                        ? (b.IsSpecialFood ? (int)EquipmentRarityTier.Legendary : (int)EquipmentRarityTier.Rare)
                        : (b.IsSpecialFood ? (int)EquipmentRarityTier.Epic : (int)EquipmentRarityTier.Normal));
                float existingMag = ComputeFoodBuffMagnitude(
                    b.BuffAtk, b.BuffMag, b.BuffDef, b.BuffSpeed,
                    b.BuffMaxHp, b.BuffMaxMp, b.BuffCritChance, b.BuffHitChance);

                if (CompareFoodBuffStrength(existingSuperior, existingRarity, existingMag, incomingSuperior, incomingRarity, incomingMag) > 0)
                {
                    if (strongest == null
                        || CompareFoodBuffStrength(existingSuperior, existingRarity, existingMag, strongestSuperior, strongestRarity, strongestMag) > 0)
                    {
                        strongest = b;
                        strongestSuperior = existingSuperior;
                        strongestRarity = existingRarity;
                        strongestMag = existingMag;
                    }
                }
            }

            return strongest;
        }

        public static bool EatBuffFood(CombatUnitState unit, string foodItemId, InventorySystem inv, out string reason)
        {
            return EatBuffFood(unit, foodItemId, inv, out reason, preferredPlacementId: null);
        }

        /// <summary>
        /// Sobrecarga que permite consumir exatamente o slot/PlacementId selecionado no inventário
        /// (preservando a qualidade do stack escolhido).
        /// </summary>
        public static bool EatBuffFood(CombatUnitState unit, string foodItemId, InventorySystem inv, out string reason, string preferredPlacementId)
        {
            if (unit == null || !unit.IsAlive)
            {
                reason = "Unidade indisponível para se alimentar ou hidratar.";
                return false;
            }

            var def = ItemCatalog.Get(foodItemId);
            if (def == null || def.Category != ItemCategory.Food)
            {
                reason = "Este item não é uma comida ou bebida.";
                return false;
            }

            SurvivalNeedsSystem.EnsureInitialized(unit);
            SurvivalNeedsSystem.ResolveNutritionValues(def, out float willHunger, out float willThirst);
            bool grantsCombatBuff = def.BuffAtk != 0 || def.BuffMag != 0 || def.BuffDef != 0 || def.BuffSpeed != 0
                                    || def.BuffMaxHp != 0 || def.BuffMaxMp != 0
                                    || def.BuffCritChance > 0f || def.BuffHitChance > 0f;
            bool needsSurvivalRefill = (willHunger > 0f && unit.Hunger < 95f)
                                       || (willThirst > 0f && unit.Thirst < 95f);
            bool needsHeal = def.HealHp > 0 && unit.CurrentHp < unit.MaxHp;
            bool needsCt = def.IsDrink && def.CtBoost > 0f && unit.ChargeTime < 99.5f;
            bool canCleanse = def.IsDrink && DrinkAndHydrationSystem.HasCleanseableStatus(unit, def.DrinkCleanse);
            bool improvesHydrationShield = false;
            if (def.IsDrink)
            {
                DrinkAndHydrationSystem.ResolveHydrationShield(def, out float sRed, out float sHrs);
                improvesHydrationShield = sRed > unit.HydrationDrainReduction + 0.001f
                                          || sHrs > unit.HydrationShieldHours + 0.5f;
            }

            // Anti-desperdício para água/provisões puras quando já está 100% hidratado/satisfeito e protegido
            if (!grantsCombatBuff && !needsSurvivalRefill && !needsHeal && !needsCt && !canCleanse && !improvesHydrationShield)
            {
                reason = def.IsDrink
                    ? LocalizationCatalog.T(
                        $"{unit.DisplayNameWithStars} já está 100% hidratado e com Escudo de Hidratação ativo.",
                        $"{unit.DisplayNameWithStars} is already fully hydrated with an active Hydration Shield.")
                    : LocalizationCatalog.T(
                        $"{unit.DisplayNameWithStars} já está completamente satisfeito.",
                        $"{unit.DisplayNameWithStars} is already completely full.");
                return false;
            }

            string familyId = ItemCatalog.GetBaseFoodFamilyId(foodItemId);
            if (grantsCombatBuff && !needsSurvivalRefill && !canCleanse && !needsCt
                && TryGetConflictingActiveFoodBuff(unit, def, familyId, out var existingFood))
            {
                reason = def.IsDrink
                    ? LocalizationCatalog.T(
                        $"{unit.DisplayNameWithStars} já está sob efeito desta bebida ({existingFood.Name}) e já está hidratado.",
                        $"{unit.DisplayNameWithStars} is already under this beverage buff ({existingFood.Name}) and is already hydrated.")
                    : LocalizationCatalog.T(
                        $"{unit.DisplayNameWithStars} já está sob efeito deste tipo de alimento ({existingFood.Name}) e já está satisfeito.",
                        $"{unit.DisplayNameWithStars} is already under this food buff ({existingFood.Name}) and is already full.");
                return false;
            }

            if (!TryConsumeSingleFromInventory(inv, foodItemId, preferredPlacementId))
            {
                reason = string.IsNullOrWhiteSpace(preferredPlacementId)
                    ? $"Você não possui {def.Name} no inventário."
                    : $"Você não possui {def.Name} no slot selecionado do inventário.";
                return false;
            }

            ActiveFoodBuff preservedStrongerBuff = null;
            if (grantsCombatBuff)
            {
                if (unit.ActiveFoodBuffs == null)
                    unit.ActiveFoodBuffs = new List<ActiveFoodBuff>();

                // Evita downgrade silencioso quando Fome/Sede/CT/Purificação permitem consumir comida/bebida inferior:
                // preserva o buff mais forte ativo na mesma família/canal enquanto aplica os demais efeitos.
                preservedStrongerBuff = FindStrongerConflictingFoodBuff(unit, def, familyId);
                if (preservedStrongerBuff == null)
                {
                    // Substitui buff anterior da mesma família (incluindo Normal → Superior) ou de outro especial do MESMO canal (Comida vs Bebida)
                    unit.ActiveFoodBuffs.RemoveAll(b =>
                        b != null && (string.Equals(ItemCatalog.GetBaseFoodFamilyId(b.FoodId), familyId, StringComparison.OrdinalIgnoreCase)
                                      || (def.IsSpecialFood && b.IsSpecialFood && b.IsDrink == def.IsDrink)));

                    float durationSeconds = def.BuffDurationSeconds > 0f
                        ? def.BuffDurationSeconds
                        : (def.IsSpecialFood ? 1200f : 600f);

                    unit.ActiveFoodBuffs.Add(new ActiveFoodBuff
                    {
                        FoodId = def.Id,
                        Name = def.Name,
                        IsSpecialFood = def.IsSpecialFood,
                        IsDrink = def.IsDrink,
                        RemainingSeconds = durationSeconds,
                        TotalSeconds = durationSeconds,
                        BuffAtk = def.BuffAtk,
                        BuffMag = def.BuffMag,
                        BuffDef = def.BuffDef,
                        BuffSpeed = def.BuffSpeed,
                        BuffMaxHp = def.BuffMaxHp,
                        BuffMaxMp = def.BuffMaxMp,
                        BuffCritChance = def.BuffCritChance,
                        BuffHitChance = def.BuffHitChance
                    });
                }
            }

            if (def.HealHp > 0)
                unit.CurrentHp = Math.Min(unit.MaxHp, unit.CurrentHp + def.HealHp);

            float ctGained = 0f;
            if (def.IsDrink && def.CtBoost > 0f)
            {
                float beforeCt = unit.ChargeTime;
                unit.ChargeTime = Math.Min(100f, unit.ChargeTime + def.CtBoost);
                ctGained = Math.Max(0f, unit.ChargeTime - beforeCt);
            }

            int cleansedCount = 0;
            if (def.IsDrink && def.DrinkCleanse != DrinkCleanseMode.None)
                cleansedCount = DrinkAndHydrationSystem.ApplyDrinkCleanse(unit, def.DrinkCleanse).Count;

            float shieldRed = 0f;
            float shieldHrs = 0f;
            if (def.IsDrink)
                DrinkAndHydrationSystem.ApplyHydrationShield(unit, def, out shieldRed, out shieldHrs);

            SurvivalNeedsSystem.ApplyConsumption(unit, def, out float hAdded, out float tAdded);
            string deltaTxt = SurvivalNeedsSystem.FormatNeedsDeltaSuffix(hAdded, tAdded);
            string verb = def.IsDrink ? "bebeu" : "comeu";

            var extras = new List<string>(4);
            if (ctGained >= 0.5f) extras.Add($"+{ctGained:0}% CT");
            if (cleansedCount > 0) extras.Add($"purificou {cleansedCount} debuff(s)");
            if (def.IsDrink && shieldRed > 0.001f && shieldHrs > 0.1f)
                extras.Add($"Escudo Hidratação -{(int)Math.Round(shieldRed * 100f)}%/{shieldHrs:0}h");
            if (preservedStrongerBuff != null)
            {
                extras.Add(LocalizationCatalog.T(
                    $"buff mais forte mantido: {preservedStrongerBuff.Name}",
                    $"stronger buff kept: {preservedStrongerBuff.Name}"));
            }
            string extrasTxt = extras.Count > 0 ? $" [{string.Join(" · ", extras)}]" : "";

            // Não altera CurrentMp (Mana só recupera ao dormir no acampamento/nave ou com Poção de Mana).
            reason = $"{unit.DisplayNameWithStars} {verb} {def.Name}{deltaTxt}{extrasTxt}!";
            FoodEaten?.Invoke(unit, def.Id, def.Name);
            if (def.IsDrink)
                BeverageDrunk?.Invoke(unit, def.Id, def.Name);
            return true;
        }

        /// <summary>Atalho semântico para consumo explícito de bebidas (valida <see cref="ItemDefinition.IsDrink"/>).</summary>
        public static bool DrinkBeverage(CombatUnitState unit, string drinkItemId, InventorySystem inv, out string reason)
        {
            var def = ItemCatalog.Get(drinkItemId);
            if (def == null || !def.IsDrink)
            {
                reason = "Este item não é uma bebida válida.";
                return false;
            }
            return EatBuffFood(unit, drinkItemId, inv, out reason);
        }

        /// <summary>Disparado quando qualquer comida ou bebida é consumida (para VFX/aura e áudio).</summary>
        public static event Action<CombatUnitState, string, string> FoodEaten;

        /// <summary>Disparado especificamente quando uma bebida é consumida (para SFX/VFX de hidratação).</summary>
        public static event Action<CombatUnitState, string, string> BeverageDrunk;

        /// <summary>
        /// Atualiza em tempo real (deltaSeconds) a duração de todos os buffs de comida e bebida,
        /// removendo automaticamente qualquer efeito cujo tempo restante chegue a zero.
        /// </summary>
        public static void TickFoodBuffs(IEnumerable<CombatUnitState> units, float deltaSeconds, List<string> expiredLogs = null)
        {
            if (units == null || deltaSeconds <= 0f) return;
            foreach (var u in units)
            {
                if (u?.ActiveFoodBuffs == null || u.ActiveFoodBuffs.Count == 0) continue;
                for (int i = u.ActiveFoodBuffs.Count - 1; i >= 0; i--)
                {
                    var b = u.ActiveFoodBuffs[i];
                    if (b == null)
                    {
                        u.ActiveFoodBuffs.RemoveAt(i);
                        continue;
                    }
                    b.RemainingSeconds -= deltaSeconds;
                    if (b.RemainingSeconds <= 0f)
                    {
                        string kindLabel = b.IsDrink ? "da bebida" : "da refeição";
                        expiredLogs?.Add($"Efeito {kindLabel} {b.Name} expirou em {u.DisplayNameWithStars}.");
                        u.ActiveFoodBuffs.RemoveAt(i);
                    }
                }
                u.CurrentHp = Math.Min(u.CurrentHp, u.MaxHp);
                u.CurrentMp = Math.Min(u.CurrentMp, u.MaxMp);
            }
        }

        /// <summary>
        /// Compatibilidade sem efeito: a duração de comidas, bebidas e poções é 100% controlada por tempo real
        /// (segundos/minutos via <see cref="TickFoodBuffs"/> e <see cref="PotionBuffSystem.TickPotionBuffs"/>),
        /// sem decaimento por número de combates.
        /// </summary>
        public static void AdvanceCombatBuffs(IEnumerable<CombatUnitState> units)
        {
            // Intencionalmente sem efeito: nenhum buff decai ao encerrar combates.
        }

        /// <summary>
        /// Compatibilidade sem efeito: a duração de buffs culinários é 100% controlada por tempo real,
        /// sem decaimento por contagem de dias.
        /// </summary>
        public static void AdvanceDayBuffs(IEnumerable<CombatUnitState> units)
        {
            // Intencionalmente sem efeito: nenhum buff culinário decai por virada de dia.
        }

        /// <summary>
        /// Checkpoint/acampamento: quem está caído (ou com HP 0) levanta. Num checkpoint comum volta com 1 HP e o MP
        /// que tinha (checkpoint não cura); se o ponto é acampamento/nave, volta cheio. Quem está de pé não muda.
        /// Retorna quantos levantaram.
        /// </summary>
        public static int ReviveDownedAtRestPoint(IEnumerable<CombatUnitState> squad, bool isCampOrShip)
        {
            int revived = 0;
            if (squad == null) return 0;
            foreach (var u in squad)
            {
                if (u == null || u.IsPermanentlyDead) continue;
                if (!u.IsDowned && u.CurrentHp > 0) continue;
                u.IsDowned = false;
                u.DownedRoundsRemaining = 0;
                u.Statuses?.Clear();
                if (isCampOrShip) { u.CurrentHp = u.MaxHp; u.CurrentMp = u.MaxMp; }
                else u.CurrentHp = 1;
                revived++;
            }
            return revived;
        }

        /// <summary>
        /// Fim de combate tático vencido: ninguém recupera HP (sem o antigo 1/3). Quem terminou com HP 0 fica caído até
        /// um checkpoint/acampamento ou cura. Exceção anti-softlock: o líder controlado nunca sai com 0 HP (fica com 1).
        /// </summary>
        public static void SettleVitalsAfterTacticalVictory(CombatUnitState u, bool isLeader)
        {
            if (u == null) return;
            u.IsPermanentlyDead = false;
            u.DownedRoundsRemaining = 0;
            if (u.CurrentHp <= 0)
            {
                if (isLeader) { u.CurrentHp = 1; u.IsDowned = false; }
                else { u.CurrentHp = 0; u.IsDowned = true; }
            }
            else u.IsDowned = false;
        }

        /// <summary>Após o rewind, o líder nunca volta com menos de 25% do HP máximo (anti-loop de morte).</summary>
        public const float RewindLeaderMinHpFraction = 0.25f;

        public static void EnsureLeaderMinHpAfterRewind(IList<CombatUnitState> squad)
        {
            if (squad == null || squad.Count == 0) return;
            var leader = squad[0];
            if (leader == null || leader.IsPermanentlyDead || leader.MaxHp <= 0) return;
            int floor = Math.Max(1, (int)Math.Ceiling(leader.MaxHp * (double)RewindLeaderMinHpFraction));
            if (leader.CurrentHp < floor) leader.CurrentHp = Math.Min(leader.MaxHp, floor);
        }

        public static List<PartyVitalSnapshot> CapturePartyVitals(IEnumerable<CombatUnitState> squad)
        {
            var list = new List<PartyVitalSnapshot>();
            if (squad == null) return list;
            foreach (var u in squad)
            {
                if (u == null) continue;
                list.Add(new PartyVitalSnapshot
                {
                    UnitId = u.UnitId ?? "",
                    CurrentHp = u.CurrentHp,
                    CurrentMp = u.CurrentMp
                });
            }
            return list;
        }

        /// <summary>
        /// Após recarregar o snapshot do checkpoint (morte): cada membro volta com o HP/MP gravados.
        /// Caído ou com 0 HP levanta com pelo menos 1 HP. Sem snapshot, recua para o comportamento antigo (HP/MP cheios).
        /// </summary>
        public static void ApplyRewoundPartyVitals(
            IEnumerable<CombatUnitState> squad,
            IList<PartyVitalSnapshot> snapshots,
            bool hasCheckpointSnapshot)
        {
            if (squad == null) return;
            foreach (var u in squad)
            {
                if (u == null || u.IsPermanentlyDead) continue;
                u.IsDowned = false;
                u.IsPermanentlyDead = false;
                u.DownedRoundsRemaining = 0;
                u.Statuses?.Clear();
                u.ChargeTime = 0f;

                if (!hasCheckpointSnapshot)
                {
                    u.CurrentHp = Math.Max(1, u.MaxHp);
                    u.CurrentMp = Math.Max(0, u.MaxMp);
                    continue;
                }

                PartyVitalSnapshot snap = null;
                if (snapshots != null && !string.IsNullOrEmpty(u.UnitId))
                {
                    for (int i = 0; i < snapshots.Count; i++)
                    {
                        if (snapshots[i] != null && string.Equals(snapshots[i].UnitId, u.UnitId, StringComparison.OrdinalIgnoreCase))
                        {
                            snap = snapshots[i];
                            break;
                        }
                    }
                }

                int hp = snap != null ? snap.CurrentHp : u.CurrentHp;
                int mp = snap != null ? snap.CurrentMp : u.CurrentMp;
                u.CurrentHp = Math.Max(1, Math.Min(u.MaxHp, hp));
                u.CurrentMp = Math.Max(0, Math.Min(u.MaxMp, mp));
            }
        }

        private static bool IsPositiveStatusBackedByActivePotion(CombatUnitState unit, ActiveStatusEffect status)
        {
            if (unit == null || status == null || status.RemainingSeconds <= 0f)
                return false;
            if (!ClassSkillBarAndCooldownSystem.IsPositiveStatus(status.Type)
                || EnemyCombatBarRules.IsDebuffStatus(status.Type))
                return false;
            if (unit.ActivePotionBuffs == null || unit.ActivePotionBuffs.Count == 0)
                return false;

            for (int i = 0; i < unit.ActivePotionBuffs.Count; i++)
            {
                var active = unit.ActivePotionBuffs[i];
                if (active == null || active.RemainingSeconds <= 0f || string.IsNullOrEmpty(active.PotionId))
                    continue;
                var def = PotionBuffSystem.Get(active.PotionId);
                if (def?.InflictedBuffStatuses != null && def.InflictedBuffStatuses.Contains(status.Type))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Recupera HP e MP ao dormir no acampamento ou na nave (ou na Base Principal).
        /// O grupo nunca regenera HP/MP sozinho: esta rotina só deve ser chamada quando o jogador dorme.
        /// Remove debuffs e status temporários, preservando buffs positivos vinculados a ActivePotionBuffs ainda ativos.
        /// </summary>
        public static void ApplySleepRecovery(
            IEnumerable<CombatUnitState> squad,
            string currentPlanetId,
            out bool manaRecovered,
            out string logMessage)
        {
            manaRecovered = true;

            if (squad != null)
            {
                foreach (var u in squad)
                {
                    if (u == null || u.IsPermanentlyDead) continue;
                    u.IsDowned = false;
                    u.DownedRoundsRemaining = 0;
                    if (u.Statuses != null && u.Statuses.Count > 0)
                        u.Statuses.RemoveAll(s => !IsPositiveStatusBackedByActivePotion(u, s));
                    u.ChargeTime = 0f;
                    u.CurrentHp = u.MaxHp;
                    u.CurrentMp = u.MaxMp;
                }
            }

            bool atMainBase = currentPlanetId == BarracksAndFleetSystem.MainBasePlanetId;
            bool atShip = !string.IsNullOrEmpty(currentPlanetId) &&
                          (currentPlanetId.IndexOf("nave", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           currentPlanetId.IndexOf("ship", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           currentPlanetId.IndexOf("mothership", StringComparison.OrdinalIgnoreCase) >= 0);
            if (atMainBase)
                logMessage = "Descanso na Base Principal (Terra Nova): HP e Mana (MP) 100% restaurados!";
            else if (atShip)
                logMessage = "Descanso na nave: HP e Mana (MP) 100% restaurados!";
            else
                logMessage = "Descanso no acampamento: HP e Mana (MP) 100% restaurados!";
        }
    }

    public enum CharacterBoneAnchor
    {
        Root = 0,
        Hips = 1,
        SpineChest = 2,
        SpineBackpack = 3,
        Neck = 4,
        Head = 5,
        LeftUpperArm = 8,
        RightUpperArm = 9,
        LeftForearm = 10,
        RightForearm = 11,
        LeftHand = 12,
        RightHand = 13,
        LeftLowerLeg = 14,
        RightLowerLeg = 15,
        LeftFoot = 16,
        RightFoot = 17
    }

    public class EquipmentVisualBinding
    {
        public string BindingKey;
        public EquipmentSlot Slot;
        public CharacterBoneAnchor Anchor;
        public string ItemId;
        public string VisualAssetId;
        public WeaponKind WeaponKind;
        public int BackpackTier;
        public bool IsMirroredLeftSide;
    }

    /// <summary>
    /// Resolve os pontos exatos de acoplamento 3D (Bone Sockets) para cada item equipado no personagem.
    /// Funciona sem dependência do UnityEngine e guia o CharacterVisualEquipmentController no 3D!
    /// </summary>
    public static class EquipmentVisualResolver
    {
        public static List<EquipmentVisualBinding> ResolveBindings(CombatUnitState unit, MedicalBackpackState backpack = null)
        {
            var list = new List<EquipmentVisualBinding>();
            if (unit == null) return list;

            foreach (var slot in EquipmentManager.CharacterArmorAndAccessorySlots)
            {
                string itemId = EquipmentManager.GetEquippedItemId(unit, slot);
                if (string.IsNullOrEmpty(itemId)) continue;
                var def = ItemCatalog.Get(itemId);
                if (def == null) continue;

                AddBindingsForItem(list, slot, def);
            }

            if (backpack != null && !string.IsNullOrEmpty(backpack.EquippedBackpackItemId))
            {
                var bpDef = ItemCatalog.Get(backpack.EquippedBackpackItemId);
                if (bpDef != null)
                {
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Backpack_{bpDef.Id}",
                        Slot = EquipmentSlot.Backpack,
                        Anchor = CharacterBoneAnchor.SpineBackpack,
                        ItemId = bpDef.Id,
                        VisualAssetId = bpDef.GetVisualAssetId(),
                        BackpackTier = bpDef.BackpackTier
                    });
                }
            }

            return list;
        }

        public static string ComputeVisualSignature(CombatUnitState unit, MedicalBackpackState backpack = null)
        {
            if (unit == null) return "";
            var parts = new List<string>(14);
            foreach (var slot in EquipmentManager.CharacterArmorAndAccessorySlots)
            {
                parts.Add(EquipmentManager.GetEquippedItemId(unit, slot) ?? "");
            }
            parts.Add(backpack?.EquippedBackpackItemId ?? "");
            return string.Join("|", parts);
        }

        private static void AddBindingsForItem(List<EquipmentVisualBinding> list, EquipmentSlot slot, ItemDefinition def)
        {
            string visId = def.GetVisualAssetId();
            switch (slot)
            {
                case EquipmentSlot.Weapon:
                {
                    // Arco em RPG fica na mão esquerda (mão de apoio), demais armas na mão direita!
                    var primaryAnchor = def.WeaponKind == WeaponKind.Bow ? CharacterBoneAnchor.LeftHand : CharacterBoneAnchor.RightHand;
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Weapon_Primary_{def.Id}",
                        Slot = slot,
                        Anchor = primaryAnchor,
                        ItemId = def.Id,
                        VisualAssetId = visId,
                        WeaponKind = def.WeaponKind
                    });
                    if (def.AttachToBothSides)
                    {
                        list.Add(new EquipmentVisualBinding
                        {
                            BindingKey = $"Weapon_Off_{def.Id}",
                            Slot = slot,
                            Anchor = CharacterBoneAnchor.LeftHand,
                            ItemId = def.Id,
                            VisualAssetId = visId,
                            WeaponKind = def.WeaponKind,
                            IsMirroredLeftSide = true
                        });
                    }
                    break;
                }
                case EquipmentSlot.Shield:
                {
                    bool isOffhandWeapon = EquipmentManager.IsOneHandWeapon(def);
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = isOffhandWeapon ? $"Weapon_Off_{def.Id}" : $"Shield_{def.Id}",
                        Slot = slot,
                        Anchor = CharacterBoneAnchor.LeftHand,
                        ItemId = def.Id,
                        VisualAssetId = visId,
                        WeaponKind = isOffhandWeapon && def.WeaponKind != WeaponKind.None ? def.WeaponKind : WeaponKind.Shield,
                        IsMirroredLeftSide = true
                    });
                    break;
                }
                case EquipmentSlot.Armor:
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Armor_{def.Id}",
                        Slot = slot,
                        Anchor = CharacterBoneAnchor.SpineChest,
                        ItemId = def.Id,
                        VisualAssetId = visId
                    });
                    break;
                case EquipmentSlot.Arm:
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Arm_L_{def.Id}",
                        Slot = slot,
                        Anchor = CharacterBoneAnchor.LeftUpperArm,
                        ItemId = def.Id,
                        VisualAssetId = visId,
                        IsMirroredLeftSide = true
                    });
                    if (def.AttachToBothSides)
                    {
                        list.Add(new EquipmentVisualBinding
                        {
                            BindingKey = $"Arm_R_{def.Id}",
                            Slot = slot,
                            Anchor = CharacterBoneAnchor.RightUpperArm,
                            ItemId = def.Id,
                            VisualAssetId = visId
                        });
                    }
                    break;
                case EquipmentSlot.Forearm:
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Forearm_L_{def.Id}",
                        Slot = slot,
                        Anchor = CharacterBoneAnchor.LeftForearm,
                        ItemId = def.Id,
                        VisualAssetId = visId,
                        IsMirroredLeftSide = true
                    });
                    if (def.AttachToBothSides)
                    {
                        list.Add(new EquipmentVisualBinding
                        {
                            BindingKey = $"Forearm_R_{def.Id}",
                            Slot = slot,
                            Anchor = CharacterBoneAnchor.RightForearm,
                            ItemId = def.Id,
                            VisualAssetId = visId
                        });
                    }
                    break;
                case EquipmentSlot.LegShinKnee:
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Leg_L_{def.Id}",
                        Slot = slot,
                        Anchor = CharacterBoneAnchor.LeftLowerLeg,
                        ItemId = def.Id,
                        VisualAssetId = visId,
                        IsMirroredLeftSide = true
                    });
                    if (def.AttachToBothSides)
                    {
                        list.Add(new EquipmentVisualBinding
                        {
                            BindingKey = $"Leg_R_{def.Id}",
                            Slot = slot,
                            Anchor = CharacterBoneAnchor.RightLowerLeg,
                            ItemId = def.Id,
                            VisualAssetId = visId
                        });
                    }
                    break;
                case EquipmentSlot.Feet:
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Feet_L_{def.Id}",
                        Slot = slot,
                        Anchor = CharacterBoneAnchor.LeftFoot,
                        ItemId = def.Id,
                        VisualAssetId = visId,
                        IsMirroredLeftSide = true
                    });
                    if (def.AttachToBothSides)
                    {
                        list.Add(new EquipmentVisualBinding
                        {
                            BindingKey = $"Feet_R_{def.Id}",
                            Slot = slot,
                            Anchor = CharacterBoneAnchor.RightFoot,
                            ItemId = def.Id,
                            VisualAssetId = visId
                        });
                    }
                    break;
                case EquipmentSlot.Headpiece:
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Head_{def.Id}",
                        Slot = slot,
                        Anchor = CharacterBoneAnchor.Head,
                        ItemId = def.Id,
                        VisualAssetId = visId
                    });
                    break;
                case EquipmentSlot.Necklace:
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Neck_{def.Id}",
                        Slot = slot,
                        Anchor = CharacterBoneAnchor.Neck,
                        ItemId = def.Id,
                        VisualAssetId = visId
                    });
                    break;
                case EquipmentSlot.Gloves:
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Glove_R_{def.Id}",
                        Slot = slot,
                        Anchor = CharacterBoneAnchor.RightHand,
                        ItemId = def.Id,
                        VisualAssetId = visId
                    });
                    if (def.AttachToBothSides)
                    {
                        list.Add(new EquipmentVisualBinding
                        {
                            BindingKey = $"Glove_L_{def.Id}",
                            Slot = slot,
                            Anchor = CharacterBoneAnchor.LeftHand,
                            ItemId = def.Id,
                            VisualAssetId = visId,
                            IsMirroredLeftSide = true
                        });
                    }
                    break;
                case EquipmentSlot.Ring:
                case EquipmentSlot.Accessory:
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Ring_{def.Id}",
                        Slot = EquipmentSlot.Ring,
                        Anchor = CharacterBoneAnchor.RightHand,
                        ItemId = def.Id,
                        VisualAssetId = visId
                    });
                    break;
                case EquipmentSlot.Ring2:
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Ring2_{def.Id}",
                        Slot = EquipmentSlot.Ring2,
                        Anchor = CharacterBoneAnchor.LeftHand,
                        ItemId = def.Id,
                        VisualAssetId = visId,
                        IsMirroredLeftSide = true
                    });
                    break;
                case EquipmentSlot.HiddenWeapon:
                    list.Add(new EquipmentVisualBinding
                    {
                        BindingKey = $"Hidden_{def.Id}",
                        Slot = slot,
                        Anchor = CharacterBoneAnchor.LeftForearm,
                        ItemId = def.Id,
                        VisualAssetId = visId,
                        WeaponKind = WeaponKind.HiddenBlade,
                        IsMirroredLeftSide = true
                    });
                    break;
            }
        }
    }
}
