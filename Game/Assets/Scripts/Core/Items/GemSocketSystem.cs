using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// 6 Famílias Oficiais de Gemas de Planet Discover (6 famílias × 6 Tiers = 36 Gemas).
    /// </summary>
    public enum GemFamily
    {
        Rubi = 0,       // ATK, STR, Crit%
        Safira = 1,     // MAG, INT, MaxMP
        Esmeralda = 2,  // SPD, DEX, AttackSpeed%, Hit%
        Diamante = 3,   // DEF, MDEF, MaxHP, STA
        Ametista = 4,   // Resistência Elemental%, Resistência a Debuff%, MAG, MDEF
        Opala = 5       // Híbrida Cósmica (ATK, MAG, DEF, MaxHP, Crit%, Resistência Elemental%)
    }

    /// <summary>
    /// Registro serializável de uma Gema engastada em um slot de equipamento de um herói.
    /// Compatível 100% com JsonUtility dentro de CombatUnitState.SocketedGems.
    /// </summary>
    [Serializable]
    public sealed class EquippedGemSocketEntry
    {
        public EquipmentSlot Slot;
        public int SocketIndex; // 0..4
        public string GemItemId;
    }

    /// <summary>
    /// Catálogo Oficial das 36 Gemas (6 famílias × Tiers T1..T6).
    /// </summary>
    public static class GemSocketCatalog
    {
        public const int FamilyCount = 6;
        public const int TierCount = 6;
        public const int TotalGemCount = FamilyCount * TierCount; // 36

        private static readonly string[] TierSuffixNames =
        {
            "Bruta",          // T1 (Normal)
            "Lapidada",       // T2 (Raro)
            "Radiante",       // T3 (Épico)
            "Solar",          // T4 (Lendário)
            "Estelar",        // T5 (Ultra Lendário)
            "Cósmica de ANU"  // T6 (Única)
        };

        private static readonly int[] TierBasePrices = { 120, 360, 1100, 3200, 9000, 24000 };

        public static string GetFamilySlug(GemFamily family)
        {
            switch (family)
            {
                case GemFamily.Rubi: return "rubi";
                case GemFamily.Safira: return "safira";
                case GemFamily.Esmeralda: return "esmeralda";
                case GemFamily.Diamante: return "diamante";
                case GemFamily.Ametista: return "ametista";
                case GemFamily.Opala: return "opala";
                default: return "rubi";
            }
        }

        public static string GetFamilyDisplayName(GemFamily family)
        {
            switch (family)
            {
                case GemFamily.Rubi: return "Rubi";
                case GemFamily.Safira: return "Safira";
                case GemFamily.Esmeralda: return "Esmeralda";
                case GemFamily.Diamante: return "Diamante";
                case GemFamily.Ametista: return "Ametista";
                case GemFamily.Opala: return "Opala";
                default: return family.ToString();
            }
        }

        public static string BuildGemId(GemFamily family, int tier)
        {
            int t = Math.Max(1, Math.Min(TierCount, tier));
            return $"gem_{GetFamilySlug(family)}_t{t}";
        }

        public static IReadOnlyList<string> GetAllGemIdsForTier(int tier)
        {
            int t = Math.Max(1, Math.Min(TierCount, tier));
            return new[]
            {
                BuildGemId(GemFamily.Rubi, t),
                BuildGemId(GemFamily.Safira, t),
                BuildGemId(GemFamily.Esmeralda, t),
                BuildGemId(GemFamily.Diamante, t),
                BuildGemId(GemFamily.Ametista, t),
                BuildGemId(GemFamily.Opala, t)
            };
        }

        public static void RegisterAll36Gems(Action<ItemDefinition> add)
        {
            if (add == null) return;

            for (int f = 0; f < FamilyCount; f++)
            {
                var family = (GemFamily)f;
                for (int t = 1; t <= TierCount; t++)
                {
                    add(CreateGemDefinition(family, t));
                }
            }
        }

        private static ItemDefinition CreateGemDefinition(GemFamily family, int tier)
        {
            int idx = Math.Max(0, Math.Min(TierCount - 1, tier - 1));
            string id = BuildGemId(family, tier);
            string name = $"Gema {GetFamilyDisplayName(family)} {TierSuffixNames[idx]} (T{tier})";

            // Escala progressiva equilibrada T1..T6
            int[] atkScale = { 4, 8, 14, 22, 34, 52 };
            int[] magScale = { 4, 8, 14, 22, 34, 52 };
            int[] defScale = { 4, 8, 14, 22, 34, 50 };
            int[] statScale = { 2, 4, 7, 11, 16, 24 };
            int[] hpScale = { 25, 55, 100, 170, 270, 420 };
            int[] mpScale = { 12, 24, 42, 70, 110, 170 };
            int[] spdScale = { 1, 2, 3, 5, 7, 10 };
            float[] critScale = { 0.02f, 0.03f, 0.05f, 0.07f, 0.10f, 0.14f };
            float[] hitScale = { 0.02f, 0.04f, 0.06f, 0.08f, 0.11f, 0.15f };
            float[] aspdScale = { 0.03f, 0.05f, 0.08f, 0.12f, 0.17f, 0.24f };
            float[] elemResScale = { 0.04f, 0.07f, 0.11f, 0.16f, 0.22f, 0.30f };
            float[] debuffResScale = { 0.05f, 0.09f, 0.14f, 0.20f, 0.28f, 0.38f };

            var def = new ItemDefinition
            {
                Id = id,
                Name = name,
                Category = ItemCategory.Ore,
                EquipSlot = EquipmentSlot.None,
                RarityTier = (EquipmentRarityTier)tier,
                BasePrice = TierBasePrices[idx],
                MaxStack = 99,
                Weight = 0.08f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 1,
                ThumbnailResourcePath = "Textures/UI/Items/" + id
            };

            switch (family)
            {
                case GemFamily.Rubi:
                    def.BonusAtk = atkScale[idx];
                    def.BonusStr = statScale[idx];
                    def.BonusCritChance = critScale[idx];
                    def.Description = $"Gema Rubi T{tier}: engastável em slots de equipamento. +{def.BonusAtk} ATK, +{def.BonusStr} STR, +{Math.Round(def.BonusCritChance * 100f)}% Crítico.";
                    break;

                case GemFamily.Safira:
                    def.BonusMag = magScale[idx];
                    def.BonusInt = statScale[idx];
                    def.BonusMaxMp = mpScale[idx];
                    def.Description = $"Gema Safira T{tier}: engastável em slots de equipamento. +{def.BonusMag} MAG, +{def.BonusInt} INT, +{def.BonusMaxMp} MP.";
                    break;

                case GemFamily.Esmeralda:
                    def.BonusSpeed = spdScale[idx];
                    def.BonusDex = statScale[idx];
                    def.BonusAttackSpeedPercent = aspdScale[idx];
                    def.BonusHitChance = hitScale[idx];
                    def.Description = $"Gema Esmeralda T{tier}: engastável em slots de equipamento. +{def.BonusSpeed} SPD, +{def.BonusDex} DEX, +{Math.Round(def.BonusAttackSpeedPercent * 100f)}% Vel. Ataque, +{Math.Round(def.BonusHitChance * 100f)}% Precisão.";
                    break;

                case GemFamily.Diamante:
                    def.BonusDef = defScale[idx];
                    def.BonusMDef = defScale[idx];
                    def.BonusMaxHp = hpScale[idx];
                    def.BonusSta = statScale[idx];
                    def.Description = $"Gema Diamante T{tier}: engastável em slots de equipamento. +{def.BonusDef} DEF, +{def.BonusMDef} MDEF, +{def.BonusMaxHp} HP, +{def.BonusSta} STA.";
                    break;

                case GemFamily.Ametista:
                    def.BonusElementalResistPercent = elemResScale[idx];
                    def.BonusDebuffResistPercent = debuffResScale[idx];
                    def.BonusMag = Math.Max(2, magScale[idx] / 2);
                    def.BonusMDef = Math.Max(2, defScale[idx] / 2);
                    def.Description = $"Gema Ametista T{tier}: engastável em slots de equipamento. +{Math.Round(def.BonusElementalResistPercent * 100f)}% Res. Elemental, +{Math.Round(def.BonusDebuffResistPercent * 100f)}% Res. Debuff, +{def.BonusMag} MAG, +{def.BonusMDef} MDEF.";
                    break;

                case GemFamily.Opala:
                    def.BonusAtk = Math.Max(2, (int)Math.Round(atkScale[idx] * 0.60f));
                    def.BonusMag = Math.Max(2, (int)Math.Round(magScale[idx] * 0.60f));
                    def.BonusDef = Math.Max(2, (int)Math.Round(defScale[idx] * 0.50f));
                    def.BonusMaxHp = Math.Max(15, (int)Math.Round(hpScale[idx] * 0.55f));
                    def.BonusCritChance = (float)Math.Round(critScale[idx] * 0.60f, 3);
                    def.BonusElementalResistPercent = (float)Math.Round(elemResScale[idx] * 0.50f, 3);
                    def.Description = $"Gema Opala T{tier}: harmonia cósmica engastável. +{def.BonusAtk} ATK, +{def.BonusMag} MAG, +{def.BonusDef} DEF, +{def.BonusMaxHp} HP, +{Math.Round(def.BonusCritChance * 100f)}% Crít, +{Math.Round(def.BonusElementalResistPercent * 100f)}% Res. Elem.";
                    break;
            }

            return def;
        }
    }

    /// <summary>
    /// Motor Oficial de Slots de Gema (0→5), Engaste, Remoção e Fusão 3→1.
    /// - Armas Únicas T6 despertam slots progressivamente pelo nível do herói:
    public enum GemFusionOutcome
    {
        Invalid = 0,
        Succeeded = 1,
        Failed = 2
    }

    /// <summary>
    /// Motor Oficial de Slots de Gema/Runa (0→5), Engaste, Remoção e Combinação/Fusão 2→1 com Probabilidade Real:
    /// - Armas Únicas T6 despertam slots progressivamente pelo nível do herói:
    ///     Lv.1–14 = 0 | Lv.15–29 = 1 | Lv.30–49 = 2 | Lv.50–69 = 3 | Lv.70–84 = 4 | Lv.85–100 = 5.
    /// - Demais equipamentos respeitam def.GemSlots.
    /// - Combinação 2→1: 2× Runa/Gema T(n) + custo em Soberanos (ou Pó de Cristal) -> chance real de 1× T(n+1):
    ///     T1→T2: 75% | T2→T3: 60% | T3→T4: 45% | T4→T5: 20% | T5→T6: 10%.
    ///   Se falhar: perde apenas 1 gema/runa (mantém 1) e perde o recurso investido!
    /// - Todas as gemas engastadas somam status automaticamente via CombatUnitState.EnumerateEquippedItemIds().
    /// </summary>
    public static class GemSocketManager
    {
        public const int MaxSocketsPerItem = 5;
        public const int FusionRequiredCount = 2;

        private static readonly int[] FusionSovereignCosts = { 150, 450, 1200, 3500, 9000 }; // T1->T2 .. T5->T6
        private static readonly int[] FusionDustCosts = { 10, 25, 60, 140, 320 };            // Alternativa c/ Pó de Cristal
        private static readonly float[] FusionSuccessChances = { 0.75f, 0.60f, 0.45f, 0.20f, 0.10f }; // T1->T2..T5->T6
        private static readonly Random DefaultFusionRng = new Random();

        public static bool IsGem(string itemId)
        {
            return TryParseGemId(itemId, out _, out _);
        }

        public static bool IsGem(ItemDefinition def)
        {
            return def != null && IsGem(def.Id);
        }

        public static bool TryParseGemId(string itemId, out GemFamily family, out int tier)
        {
            family = GemFamily.Rubi;
            tier = 0;
            if (string.IsNullOrWhiteSpace(itemId)) return false;

            string low = itemId.Trim().ToLowerInvariant();
            if (!low.StartsWith("gem_", StringComparison.Ordinal)) return false;

            int tIdx = low.LastIndexOf("_t", StringComparison.Ordinal);
            if (tIdx <= 4 || tIdx + 2 >= low.Length) return false;

            string famSlug = low.Substring(4, tIdx - 4);
            string tierStr = low.Substring(tIdx + 2);
            if (!int.TryParse(tierStr, out int parsedTier) || parsedTier < 1 || parsedTier > GemSocketCatalog.TierCount)
                return false;

            switch (famSlug)
            {
                case "rubi": family = GemFamily.Rubi; break;
                case "safira": family = GemFamily.Safira; break;
                case "esmeralda": family = GemFamily.Esmeralda; break;
                case "diamante": family = GemFamily.Diamante; break;
                case "ametista": family = GemFamily.Ametista; break;
                case "opala": family = GemFamily.Opala; break;
                default: return false;
            }

            tier = parsedTier;
            return true;
        }

        public static int GetNextUnlockLevelForUniqueWeaponSocket(int socketIndex)
        {
            switch (socketIndex)
            {
                case 0: return 15;
                case 1: return 30;
                case 2: return 50;
                case 3: return 70;
                case 4: return 85;
                default: return 100;
            }
        }

        public static int GetUnlockedSlotCount(CombatUnitState unit, EquipmentSlot slot)
        {
            if (unit == null || slot == EquipmentSlot.None) return 0;
            string equippedId = EquipmentManager.GetEquippedItemId(unit, slot);
            if (string.IsNullOrEmpty(equippedId)) return 0;
            var def = ItemCatalog.Get(equippedId);
            if (def == null) return 0;
            int unlocked = UniqueWeaponScalingSystem.GetUnlockedGemSlots(def, unit.Level);
            return Math.Max(0, Math.Min(MaxSocketsPerItem, unlocked));
        }

        public static int GetMaxPossibleSlotCount(CombatUnitState unit, EquipmentSlot slot)
        {
            if (unit == null || slot == EquipmentSlot.None) return 0;
            string equippedId = EquipmentManager.GetEquippedItemId(unit, slot);
            if (string.IsNullOrEmpty(equippedId)) return 0;
            var def = ItemCatalog.Get(equippedId);
            if (def == null) return 0;
            if (UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(def))
                return MaxSocketsPerItem;
            return Math.Max(0, Math.Min(MaxSocketsPerItem, def.GemSlots));
        }

        public static string GetSocketedGemId(CombatUnitState unit, EquipmentSlot slot, int socketIndex)
        {
            if (unit == null || unit.SocketedGems == null || socketIndex < 0) return null;
            for (int i = 0; i < unit.SocketedGems.Count; i++)
            {
                var entry = unit.SocketedGems[i];
                if (entry != null && entry.Slot == slot && entry.SocketIndex == socketIndex && !string.IsNullOrEmpty(entry.GemItemId))
                    return entry.GemItemId;
            }
            return null;
        }

        public static int CountSocketedGems(CombatUnitState unit, EquipmentSlot slot)
        {
            if (unit == null || unit.SocketedGems == null) return 0;
            int unlocked = GetUnlockedSlotCount(unit, slot);
            int count = 0;
            for (int i = 0; i < unit.SocketedGems.Count; i++)
            {
                var e = unit.SocketedGems[i];
                if (e != null && e.Slot == slot && e.SocketIndex >= 0 && e.SocketIndex < unlocked && !string.IsNullOrEmpty(e.GemItemId))
                    count++;
            }
            return count;
        }

        /// <summary>
        /// Engasta uma gema do inventário em um slot aberto do equipamento equipado.
        /// Se já houver outra gema naquele socket, realiza troca segura devolvendo a gema anterior ao inventário.
        /// </summary>
        public static bool SocketGem(
            CombatUnitState unit,
            EquipmentSlot slot,
            int socketIndex,
            string gemItemId,
            InventorySystem inv,
            out string message)
        {
            if (unit == null)
            {
                message = "Herói inválido.";
                return false;
            }
            if (inv == null)
            {
                message = "Inventário indisponível.";
                return false;
            }
            if (!IsGem(gemItemId))
            {
                message = "O item selecionado não é uma Gema engastável.";
                return false;
            }
            var gemDef = ItemCatalog.Get(gemItemId);
            if (gemDef == null)
            {
                message = "Gema não encontrada no catálogo.";
                return false;
            }

            string equippedId = EquipmentManager.GetEquippedItemId(unit, slot);
            if (string.IsNullOrEmpty(equippedId))
            {
                message = $"Nenhum equipamento equipado em {EquipmentManager.GetSlotDisplayName(slot)}.";
                return false;
            }

            int unlocked = GetUnlockedSlotCount(unit, slot);
            if (socketIndex < 0 || socketIndex >= unlocked)
            {
                var eqDef = ItemCatalog.Get(equippedId);
                if (UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(eqDef) && socketIndex >= 0 && socketIndex < MaxSocketsPerItem)
                {
                    int reqLv = GetNextUnlockLevelForUniqueWeaponSocket(socketIndex);
                    message = $"Slot de Gema #{socketIndex + 1} da Arma Única desperta no Nível {reqLv} (atual: Nv.{unit.Level}).";
                }
                else
                {
                    message = unlocked <= 0
                        ? "Este equipamento não possui slots de gema abertos."
                        : $"Índice de slot inválido (abertos: {unlocked}).";
                }
                return false;
            }

            if (inv.GetCount(gemItemId) <= 0)
            {
                message = $"Você não possui {gemDef.Name} no inventário.";
                return false;
            }

            if (unit.SocketedGems == null)
                unit.SocketedGems = new List<EquippedGemSocketEntry>();

            var existing = unit.SocketedGems.Find(e => e != null && e.Slot == slot && e.SocketIndex == socketIndex);
            string previousGemId = existing != null ? existing.GemItemId : null;

            if (string.Equals(previousGemId, gemItemId, StringComparison.OrdinalIgnoreCase))
            {
                message = $"{gemDef.Name} já está engastada no Slot #{socketIndex + 1}.";
                return false;
            }

            if (!inv.RemoveItem(gemItemId, 1))
            {
                message = "Falha ao retirar a gema do inventário.";
                return false;
            }

            if (!string.IsNullOrEmpty(previousGemId))
            {
                if (!inv.AddItem(previousGemId, 1))
                {
                    inv.AddItem(gemItemId, 1); // rollback
                    message = "Mochila cheia para receber a gema anterior de volta.";
                    return false;
                }
            }

            if (existing != null)
            {
                existing.GemItemId = gemItemId;
            }
            else
            {
                unit.SocketedGems.Add(new EquippedGemSocketEntry
                {
                    Slot = slot,
                    SocketIndex = socketIndex,
                    GemItemId = gemItemId
                });
            }

            ClampUnitVitals(unit);

            string eqName = ItemCatalog.Get(equippedId)?.Name ?? equippedId;
            message = string.IsNullOrEmpty(previousGemId)
                ? $"✦ {gemDef.Name} engastada em {eqName} (Slot #{socketIndex + 1})!"
                : $"✦ {gemDef.Name} substituiu a gema anterior em {eqName} (Slot #{socketIndex + 1})!";
            return true;
        }

        /// <summary>
        /// Remove uma gema engastada de um slot e a devolve intacta ao inventário do jogador.
        /// </summary>
        public static bool UnsocketGem(
            CombatUnitState unit,
            EquipmentSlot slot,
            int socketIndex,
            InventorySystem inv,
            out string message)
        {
            if (unit == null || unit.SocketedGems == null)
            {
                message = "Nenhuma gema engastada.";
                return false;
            }
            if (inv == null)
            {
                message = "Inventário indisponível.";
                return false;
            }

            int idx = unit.SocketedGems.FindIndex(e => e != null && e.Slot == slot && e.SocketIndex == socketIndex && !string.IsNullOrEmpty(e.GemItemId));
            if (idx < 0)
            {
                message = $"Slot #{socketIndex + 1} já está vazio.";
                return false;
            }

            string gemId = unit.SocketedGems[idx].GemItemId;
            if (!inv.AddItem(gemId, 1))
            {
                message = "Mochila cheia/pesada para guardar a gema removida.";
                return false;
            }

            unit.SocketedGems.RemoveAt(idx);
            ClampUnitVitals(unit);

            string gemName = ItemCatalog.Get(gemId)?.Name ?? gemId;
            message = $"{gemName} removida do Slot #{socketIndex + 1} e devolvida à bolsa.";
            return true;
        }

        /// <summary>
        /// Remove todas as gemas engastadas em um slot de equipamento, devolvendo-as à bolsa.
        /// </summary>
        public static int UnsocketAllFromSlot(CombatUnitState unit, EquipmentSlot slot, InventorySystem inv)
        {
            if (unit == null || unit.SocketedGems == null || inv == null) return 0;
            int removed = 0;
            for (int i = unit.SocketedGems.Count - 1; i >= 0; i--)
            {
                var entry = unit.SocketedGems[i];
                if (entry == null || entry.Slot != slot || string.IsNullOrEmpty(entry.GemItemId)) continue;
                if (inv.AddItem(entry.GemItemId, 1))
                {
                    unit.SocketedGems.RemoveAt(i);
                    removed++;
                }
            }
            if (removed > 0) ClampUnitVitals(unit);
            return removed;
        }

        public static int GetFusionSovereignCost(int currentTier)
        {
            if (currentTier < 1 || currentTier >= GemSocketCatalog.TierCount) return 0;
            return FusionSovereignCosts[currentTier - 1];
        }

        public static int GetFusionGoldCost(int currentTier) => GetFusionSovereignCost(currentTier);

        public static int GetFusionDustCost(int currentTier)
        {
            if (currentTier < 1 || currentTier >= GemSocketCatalog.TierCount) return 0;
            return FusionDustCosts[currentTier - 1];
        }

        public static float GetFusionSuccessChance(int currentTier)
        {
            if (currentTier < 1 || currentTier >= GemSocketCatalog.TierCount) return 0f;
            return FusionSuccessChances[currentTier - 1];
        }

        public static int GetFusionSuccessChancePercent(int currentTier) =>
            (int)Math.Round(GetFusionSuccessChance(currentTier) * 100f);

        /// <summary>
        /// Combinação/Fusão 2→1 usando Soberanos com probabilidade real de sucesso:
        /// - T1→T2: 75% | T2→T3: 60% | T3→T4: 45% | T4→T5: 20% | T5→T6: 10%.
        /// - Sucesso: consome 2× T(n) + Soberanos e gera 1× T(n+1).
        /// - Falha: perde apenas 1× T(n) (mantém 1× T(n)) e perde os Soberanos investidos.
        /// </summary>
        public static GemFusionOutcome TryFuseTwoGems(
            string sourceGemId,
            InventorySystem inv,
            out string upgradedGemId,
            out string message,
            Random rng = null,
            double? forcedRoll = null)
        {
            upgradedGemId = null;
            if (inv == null)
            {
                message = "Inventário indisponível.";
                return GemFusionOutcome.Invalid;
            }
            if (!TryParseGemId(sourceGemId, out var family, out int tier))
            {
                message = "Item inválido para combinação de gemas/runas.";
                return GemFusionOutcome.Invalid;
            }
            if (tier >= GemSocketCatalog.TierCount)
            {
                message = "Gemas Tier 6 (Cósmica de ANU) já estão no ápice máximo!";
                return GemFusionOutcome.Invalid;
            }

            string sourceName = ItemCatalog.Get(sourceGemId)?.Name ?? sourceGemId;
            int owned = inv.GetCount(sourceGemId);
            if (owned < FusionRequiredCount)
            {
                message = $"Necessário {FusionRequiredCount}× {sourceName} para combinar (você tem {owned}).";
                return GemFusionOutcome.Invalid;
            }

            int sovereignCost = GetFusionSovereignCost(tier);
            if (inv.Gold < sovereignCost)
            {
                message = $"Soberanos insuficientes para fusão T{tier}→T{tier + 1} (necessário: {sovereignCost} Soberanos, atual: {inv.Gold}).";
                return GemFusionOutcome.Invalid;
            }

            float chance = GetFusionSuccessChance(tier);
            int pct = GetFusionSuccessChancePercent(tier);
            double roll = forcedRoll ?? (rng ?? DefaultFusionRng).NextDouble();
            bool succeeded = roll < chance;

            if (!succeeded)
            {
                // Regra oficial: na falha perde 1 gema/runa (mantém 1) e perde o recurso investido!
                if (!inv.RemoveItem(sourceGemId, 1))
                {
                    message = "Falha ao atualizar inventário na combinação.";
                    return GemFusionOutcome.Invalid;
                }
                inv.Gold -= sovereignCost;
                message = $"✖ Combinação T{tier}→T{tier + 1} falhou ({pct}% de chance)! Você perdeu 1× {sourceName} e {sovereignCost} Soberanos (1× preservada).";
                return GemFusionOutcome.Failed;
            }

            string targetId = GemSocketCatalog.BuildGemId(family, tier + 1);
            if (!inv.RemoveItem(sourceGemId, FusionRequiredCount))
            {
                message = "Falha ao consumir as 2 gemas base.";
                return GemFusionOutcome.Invalid;
            }

            if (!inv.AddItem(targetId, 1))
            {
                inv.AddItem(sourceGemId, FusionRequiredCount); // rollback seguro
                message = "Mochila sem espaço para a gema combinada.";
                return GemFusionOutcome.Invalid;
            }

            inv.Gold -= sovereignCost;
            upgradedGemId = targetId;
            string targetName = ItemCatalog.Get(targetId)?.Name ?? targetId;
            message = $"✦ Combinação bem-sucedida ({pct}%)! 2× T{tier} + {sovereignCost} Soberanos → {targetName}!";
            return GemFusionOutcome.Succeeded;
        }

        /// <summary>
        /// Combinação/Fusão 2→1 alternativa usando Pó de Cristal (mesmas probabilidades e regra de falha).
        /// </summary>
        public static GemFusionOutcome TryFuseTwoGemsWithDust(
            string sourceGemId,
            InventorySystem inv,
            ref int crystalDust,
            out string upgradedGemId,
            out string message,
            Random rng = null,
            double? forcedRoll = null)
        {
            upgradedGemId = null;
            if (inv == null)
            {
                message = "Inventário indisponível.";
                return GemFusionOutcome.Invalid;
            }
            if (!TryParseGemId(sourceGemId, out var family, out int tier))
            {
                message = "Item inválido para combinação de gemas/runas.";
                return GemFusionOutcome.Invalid;
            }
            if (tier >= GemSocketCatalog.TierCount)
            {
                message = "Gemas Tier 6 já estão no nível máximo!";
                return GemFusionOutcome.Invalid;
            }

            string sourceName = ItemCatalog.Get(sourceGemId)?.Name ?? sourceGemId;
            int owned = inv.GetCount(sourceGemId);
            if (owned < FusionRequiredCount)
            {
                message = $"Necessário {FusionRequiredCount}× {sourceName} para combinar (atual: {owned}).";
                return GemFusionOutcome.Invalid;
            }

            int dustCost = GetFusionDustCost(tier);
            if (crystalDust < dustCost)
            {
                message = $"Pó de Cristal insuficiente (necessário: {dustCost}, atual: {crystalDust}).";
                return GemFusionOutcome.Invalid;
            }

            float chance = GetFusionSuccessChance(tier);
            int pct = GetFusionSuccessChancePercent(tier);
            double roll = forcedRoll ?? (rng ?? DefaultFusionRng).NextDouble();
            bool succeeded = roll < chance;

            if (!succeeded)
            {
                if (!inv.RemoveItem(sourceGemId, 1))
                {
                    message = "Falha ao atualizar inventário na combinação.";
                    return GemFusionOutcome.Invalid;
                }
                crystalDust -= dustCost;
                message = $"✖ Combinação T{tier}→T{tier + 1} falhou ({pct}% de chance)! Você perdeu 1× {sourceName} e {dustCost} Pó de Cristal (1× preservada).";
                return GemFusionOutcome.Failed;
            }

            string targetId = GemSocketCatalog.BuildGemId(family, tier + 1);
            if (!inv.RemoveItem(sourceGemId, FusionRequiredCount))
            {
                message = "Falha ao consumir as 2 gemas base.";
                return GemFusionOutcome.Invalid;
            }
            if (!inv.AddItem(targetId, 1))
            {
                inv.AddItem(sourceGemId, FusionRequiredCount);
                message = "Mochila sem espaço para a gema combinada.";
                return GemFusionOutcome.Invalid;
            }

            crystalDust -= dustCost;
            upgradedGemId = targetId;
            string targetName = ItemCatalog.Get(targetId)?.Name ?? targetId;
            message = $"✦ Combinação bem-sucedida ({pct}%)! 2× T{tier} + {dustCost} Pó de Cristal → {targetName}!";
            return GemFusionOutcome.Succeeded;
        }

        public static string BuildGemShortBonusText(ItemDefinition def)
        {
            if (def == null) return "";
            var sb = new StringBuilder();
            if (def.BonusAtk > 0) sb.Append($"+{def.BonusAtk} ATK ");
            if (def.BonusMag > 0) sb.Append($"+{def.BonusMag} MAG ");
            if (def.BonusDef > 0) sb.Append($"+{def.BonusDef} DEF ");
            if (def.BonusMDef > 0) sb.Append($"+{def.BonusMDef} MDEF ");
            if (def.BonusStr > 0) sb.Append($"+{def.BonusStr} STR ");
            if (def.BonusInt > 0) sb.Append($"+{def.BonusInt} INT ");
            if (def.BonusDex > 0) sb.Append($"+{def.BonusDex} DEX ");
            if (def.BonusSta > 0) sb.Append($"+{def.BonusSta} STA ");
            if (def.BonusSpeed > 0) sb.Append($"+{def.BonusSpeed} SPD ");
            if (def.BonusMaxHp > 0) sb.Append($"+{def.BonusMaxHp} HP ");
            if (def.BonusMaxMp > 0) sb.Append($"+{def.BonusMaxMp} MP ");
            if (def.BonusCritChance > 0f) sb.Append($"+{(int)Math.Round(def.BonusCritChance * 100f)}% Crít ");
            if (def.BonusHitChance > 0f) sb.Append($"+{(int)Math.Round(def.BonusHitChance * 100f)}% Prec ");
            if (def.BonusAttackSpeedPercent > 0f) sb.Append($"+{(int)Math.Round(def.BonusAttackSpeedPercent * 100f)}% ASPD ");
            if (def.BonusElementalResistPercent > 0f) sb.Append($"+{(int)Math.Round(def.BonusElementalResistPercent * 100f)}% ResElem ");
            if (def.BonusDebuffResistPercent > 0f) sb.Append($"+{(int)Math.Round(def.BonusDebuffResistPercent * 100f)}% ResDebuff ");
            return sb.ToString().Trim();
        }

        private static void ClampUnitVitals(CombatUnitState unit)
        {
            if (unit == null) return;
            if (unit.CurrentHp > unit.MaxHp) unit.CurrentHp = unit.MaxHp;
            if (unit.CurrentMp > unit.MaxMp) unit.CurrentMp = unit.MaxMp;
        }
    }
}
