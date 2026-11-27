using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    [Serializable]
    public sealed class WeaponEnchantLevelRule
    {
        public int TargetLevel;            // 1..11
        public int BaseT1XpRequired;       // XP base na Tier 1 (escala por multiplicador da Tier)
        public int WeaponsNeededSameTier;  // Equivalente em armas secundárias da mesma Tier
        public int UnlocksRuneSlotIndex;   // 0 = nenhum; 1..6 nos marcos +2, +4, +6, +8, +10, +11
        public float SuccessChance;        // 1.00 .. 0.05
        public float RegressionChance;     // 0.00 .. 0.01 (em falha crítica)
        public int RegressionFallbackLevel;// Para onde volta se cair na regressão (ex: +11 -> +9!)
        public float AttackMagicBonusPct;  // +0.06 (+6%) .. +1.40 (+140%)
        public float CostLevelMultiplier;  // 1.0x (+1) .. 6.0x (+11)
    }

    [Serializable]
    public sealed class WeaponEnchantRecord
    {
        public string WeaponItemId;
        public int EnhanceLevel;    // 0..11
        public int CurrentXp;       // XP acumulado rumo ao próximo nível
        public int TotalAttempts;
        public int TotalSuccesses;
        public int TotalRegressions;
    }

    [Serializable]
    public sealed class WeaponEnchantProgressState
    {
        public List<WeaponEnchantRecord> Weapons = new List<WeaponEnchantRecord>();

        public WeaponEnchantRecord GetOrCreate(string weaponItemId)
        {
            if (string.IsNullOrWhiteSpace(weaponItemId)) return null;
            if (Weapons == null) Weapons = new List<WeaponEnchantRecord>();
            for (int i = 0; i < Weapons.Count; i++)
            {
                if (Weapons[i] != null && string.Equals(Weapons[i].WeaponItemId, weaponItemId, StringComparison.OrdinalIgnoreCase))
                    return Weapons[i];
            }
            var rec = new WeaponEnchantRecord { WeaponItemId = weaponItemId, EnhanceLevel = 0, CurrentXp = 0 };
            Weapons.Add(rec);
            return rec;
        }

        public int GetEnhanceLevel(string weaponItemId)
        {
            if (string.IsNullOrWhiteSpace(weaponItemId) || Weapons == null) return 0;
            for (int i = 0; i < Weapons.Count; i++)
            {
                if (Weapons[i] != null && string.Equals(Weapons[i].WeaponItemId, weaponItemId, StringComparison.OrdinalIgnoreCase))
                    return Weapons[i].EnhanceLevel;
            }
            return 0;
        }
    }

    public sealed class BlacksmithUpgradeCost
    {
        public int Tier;
        public int TargetLevel;
        public int XpRequired;
        public int SovereignCost;
        public int MetalCost;
        public int MineralCost;
        public float SuccessChance;
        public float RegressionChance;
        public int RegressionTargetLevel;
        public int UnlocksRuneSlotIndex;
    }

    public sealed class BlacksmithDismantlePreview
    {
        public string ItemId;
        public int Tier;
        public int SovereignFee;
        public int MetalsYield;
        public int MineralsYield;
    }

    public enum BlacksmithUpgradeOutcomeKind
    {
        Invalid = 0,
        FedXpOnly = 1,       // Alimentou XP com arma(s) da mesma Tier, ainda enchendo a barra
        SuccessLevelUp = 2,  // Subiu de nível (+1 .. +11)!
        FailedNoDrop = 3,    // Falhou a tentativa (consumiu materiais/Soberanos/XP, manteve o nível)
        FailedRegressed = 4  // Falha crítica de regressão (ex: +11 voltou pro +9!)
    }

    public sealed class BlacksmithUpgradeResult
    {
        public bool Ok;
        public BlacksmithUpgradeOutcomeKind Outcome;
        public int PreviousLevel;
        public int NewLevel;
        public int CurrentXp;
        public int XpRequiredForNext;
        public int UnlockedRuneSlots;
        public int SovereignsSpent;
        public int MetalsSpent;
        public int MineralsSpent;
        public string Message;
    }

    /// <summary>
    /// Motor Oficial do Ferreiro da Nave (O Anão na Sala de Máquinas):
    /// 1) Encantamento / Evolução de Armas (+0 -> +11) sacrificando armas secundárias da MESMA TIER:
    ///    - T1=100 XP | T2=300 XP | T3=900 XP | T4=2.700 XP | T5=8.100 XP | T6=24.300 XP
    ///    - Libera 6 Runas nos marcos: +2 (1ª 100%), +4 (2ª 100%), +6 (3ª 85%), +8 (4ª 50% / 0,5% reg.),
    ///      +10 (5ª 25% / 0,8% reg.), +11 (6ª ★ 5% / 1,0% volta pro +9!).
    ///    - Custos em Soberanos (3,2x/Tier) + Metais (3x/Tier) + Minerais (3x/Tier).
    /// 2) Desmontagem de Equipamentos: taxa crescente em Soberanos (3x/Tier) -> retorna Metais + Minerais.
    /// 3) SEM crafting de equipamentos do zero (equipamentos vêm apenas de drop/baú/loja).
    /// </summary>
    public static class BlacksmithEnchantAndDismantleSystem
    {
        public const int MaxEnhanceLevel = 11;
        public const int MaxRuneSlotsFromEnhance = 6;

        // Tabela oficial +1 .. +11 aprovada pelo diretor (2026-11-24)
        private static readonly WeaponEnchantLevelRule[] Rules =
        {
            new WeaponEnchantLevelRule { TargetLevel = 1,  BaseT1XpRequired = 200,   WeaponsNeededSameTier = 2,   UnlocksRuneSlotIndex = 0, SuccessChance = 1.00f, RegressionChance = 0.000f, RegressionFallbackLevel = 0,  AttackMagicBonusPct = 0.06f, CostLevelMultiplier = 1.00f },
            new WeaponEnchantLevelRule { TargetLevel = 2,  BaseT1XpRequired = 400,   WeaponsNeededSameTier = 4,   UnlocksRuneSlotIndex = 1, SuccessChance = 1.00f, RegressionChance = 0.000f, RegressionFallbackLevel = 0,  AttackMagicBonusPct = 0.12f, CostLevelMultiplier = 1.45f },
            new WeaponEnchantLevelRule { TargetLevel = 3,  BaseT1XpRequired = 700,   WeaponsNeededSameTier = 7,   UnlocksRuneSlotIndex = 0, SuccessChance = 1.00f, RegressionChance = 0.000f, RegressionFallbackLevel = 0,  AttackMagicBonusPct = 0.19f, CostLevelMultiplier = 1.90f },
            new WeaponEnchantLevelRule { TargetLevel = 4,  BaseT1XpRequired = 1100,  WeaponsNeededSameTier = 11,  UnlocksRuneSlotIndex = 2, SuccessChance = 1.00f, RegressionChance = 0.000f, RegressionFallbackLevel = 0,  AttackMagicBonusPct = 0.27f, CostLevelMultiplier = 2.35f },
            new WeaponEnchantLevelRule { TargetLevel = 5,  BaseT1XpRequired = 1700,  WeaponsNeededSameTier = 17,  UnlocksRuneSlotIndex = 0, SuccessChance = 0.92f, RegressionChance = 0.000f, RegressionFallbackLevel = 0,  AttackMagicBonusPct = 0.36f, CostLevelMultiplier = 2.80f },
            new WeaponEnchantLevelRule { TargetLevel = 6,  BaseT1XpRequired = 2600,  WeaponsNeededSameTier = 26,  UnlocksRuneSlotIndex = 3, SuccessChance = 0.85f, RegressionChance = 0.000f, RegressionFallbackLevel = 0,  AttackMagicBonusPct = 0.46f, CostLevelMultiplier = 3.25f },
            new WeaponEnchantLevelRule { TargetLevel = 7,  BaseT1XpRequired = 4000,  WeaponsNeededSameTier = 40,  UnlocksRuneSlotIndex = 0, SuccessChance = 0.70f, RegressionChance = 0.002f, RegressionFallbackLevel = 6,  AttackMagicBonusPct = 0.58f, CostLevelMultiplier = 3.70f },
            new WeaponEnchantLevelRule { TargetLevel = 8,  BaseT1XpRequired = 6500,  WeaponsNeededSameTier = 65,  UnlocksRuneSlotIndex = 4, SuccessChance = 0.50f, RegressionChance = 0.005f, RegressionFallbackLevel = 6,  AttackMagicBonusPct = 0.72f, CostLevelMultiplier = 4.15f },
            new WeaponEnchantLevelRule { TargetLevel = 9,  BaseT1XpRequired = 10500, WeaponsNeededSameTier = 105, UnlocksRuneSlotIndex = 0, SuccessChance = 0.35f, RegressionChance = 0.0065f,RegressionFallbackLevel = 7,  AttackMagicBonusPct = 0.88f, CostLevelMultiplier = 4.60f },
            new WeaponEnchantLevelRule { TargetLevel = 10, BaseT1XpRequired = 18000, WeaponsNeededSameTier = 180, UnlocksRuneSlotIndex = 5, SuccessChance = 0.25f, RegressionChance = 0.008f, RegressionFallbackLevel = 8,  AttackMagicBonusPct = 1.08f, CostLevelMultiplier = 5.05f },
            new WeaponEnchantLevelRule { TargetLevel = 11, BaseT1XpRequired = 35000, WeaponsNeededSameTier = 350, UnlocksRuneSlotIndex = 6, SuccessChance = 0.05f, RegressionChance = 0.010f, RegressionFallbackLevel = 9,  AttackMagicBonusPct = 1.40f, CostLevelMultiplier = 6.00f }
        };

        public static IReadOnlyList<WeaponEnchantLevelRule> AllRules => Rules;

        public static WeaponEnchantLevelRule GetRuleForTargetLevel(int targetLevel)
        {
            if (targetLevel < 1 || targetLevel > MaxEnhanceLevel) return null;
            return Rules[targetLevel - 1];
        }

        /// <summary>XP concedido por 1 arma secundária sacrificada da Tier informada (1..6).</summary>
        public static int GetSacrificeXpForTier(int tier)
        {
            switch (Math.Max(1, Math.Min(6, tier)))
            {
                case 1: return 100;
                case 2: return 300;
                case 3: return 900;
                case 4: return 2700;
                case 5: return 8100;
                case 6: return 24300;
                default: return 100;
            }
        }

        /// <summary>Multiplicador da barra de XP por Tier (mantém o nº de armas da mesma Tier desafiador em toda Tier).</summary>
        public static int GetTierXpScale(int tier) => GetSacrificeXpForTier(tier) / 100;

        /// <summary>Quantos slots de Runa (0..6) a arma liberou no nível de encantamento atual.</summary>
        public static int GetUnlockedRuneSlotsForEnhanceLevel(int enhanceLevel)
        {
            if (enhanceLevel >= 11) return 6;
            if (enhanceLevel >= 10) return 5;
            if (enhanceLevel >= 8) return 4;
            if (enhanceLevel >= 6) return 3;
            if (enhanceLevel >= 4) return 2;
            if (enhanceLevel >= 2) return 1;
            return 0;
        }

        /// <summary>Bônus percentual de ATK/MAG (+0% .. +140%) concedido pelo nível +0..+11 da arma.</summary>
        public static float GetDamageBonusMultiplier(int enhanceLevel)
        {
            if (enhanceLevel <= 0) return 1.0f;
            var rule = GetRuleForTargetLevel(Math.Min(MaxEnhanceLevel, enhanceLevel));
            return rule != null ? (1.0f + rule.AttackMagicBonusPct) : 1.0f;
        }

        /// <summary>Calcula custo completo (Soberanos 3,2x/Tier + Metais 3x/Tier + Minerais 3x/Tier) e chances para o próximo nível.</summary>
        public static BlacksmithUpgradeCost GetUpgradeCost(string weaponItemId, int currentEnhanceLevel)
        {
            var def = ItemCatalog.Get(weaponItemId);
            int tier = def != null ? Math.Max(1, Math.Min(6, (int)def.RarityTier)) : 1;
            int targetLevel = currentEnhanceLevel + 1;
            var rule = GetRuleForTargetLevel(targetLevel);
            if (rule == null) return null;

            double sovTierScale = Math.Pow(3.2, tier - 1);
            int matTierScale = (int)Math.Round(Math.Pow(3.0, tier - 1));

            int xpReq = rule.BaseT1XpRequired * GetTierXpScale(tier);
            int sovCost = (int)Math.Round(150.0 * sovTierScale * rule.CostLevelMultiplier);
            int metalCost = (int)Math.Round(4.0 * matTierScale * rule.CostLevelMultiplier);
            int mineralCost = (int)Math.Round(3.0 * matTierScale * rule.CostLevelMultiplier);

            return new BlacksmithUpgradeCost
            {
                Tier = tier,
                TargetLevel = targetLevel,
                XpRequired = xpReq,
                SovereignCost = Math.Max(1, sovCost),
                MetalCost = Math.Max(1, metalCost),
                MineralCost = Math.Max(1, mineralCost),
                SuccessChance = rule.SuccessChance,
                RegressionChance = rule.RegressionChance,
                RegressionTargetLevel = rule.RegressionFallbackLevel,
                UnlocksRuneSlotIndex = rule.UnlocksRuneSlotIndex
            };
        }

        /// <summary>
        /// Alimenta XP na arma principal sacrificando arma(s) secundária(s) da MESMA TIER (da bolsa).
        /// </summary>
        public static BlacksmithUpgradeResult FeedSacrificeWeaponXp(
            WeaponEnchantProgressState state,
            InventorySystem inventory,
            string targetWeaponId,
            string sacrificeWeaponId,
            int quantity = 1)
        {
            if (state == null || inventory == null || quantity <= 0)
                return Fail("Parâmetros inválidos para infusão de arma.");

            var targetDef = ItemCatalog.Get(targetWeaponId);
            var sacDef = ItemCatalog.Get(sacrificeWeaponId);
            if (targetDef == null || targetDef.Category != ItemCategory.Equipment ||
                (targetDef.EquipSlot != EquipmentSlot.Weapon && targetDef.EquipSlot != EquipmentSlot.Shield))
                return Fail("Selecione uma arma ou escudo válido para evoluir.");

            if (sacDef == null || sacDef.Category != ItemCategory.Equipment ||
                (sacDef.EquipSlot != EquipmentSlot.Weapon && sacDef.EquipSlot != EquipmentSlot.Shield))
                return Fail("Somente armas/escudos secundários podem ser sacrificados como XP.");

            int targetTier = Math.Max(1, Math.Min(6, (int)targetDef.RarityTier));
            int sacTier = Math.Max(1, Math.Min(6, (int)sacDef.RarityTier));
            if (sacTier != targetTier)
                return Fail($"A arma sacrificada precisa ser da MESMA Tier (T{targetTier}) que {targetDef.Name}!");

            var rec = state.GetOrCreate(targetWeaponId);
            if (rec.EnhanceLevel >= MaxEnhanceLevel)
                return Fail($"{targetDef.Name} já atingiu o nível máximo (+{MaxEnhanceLevel})!");

            if (inventory.GetCount(sacrificeWeaponId) < quantity)
                return Fail($"Você não possui {quantity}× {sacDef.Name} na bolsa para sacrificar.");

            var cost = GetUpgradeCost(targetWeaponId, rec.EnhanceLevel);
            if (!inventory.RemoveItem(sacrificeWeaponId, quantity))
                return Fail("Falha ao remover arma sacrificada do inventário.");

            int xpGained = GetSacrificeXpForTier(targetTier) * quantity;
            rec.CurrentXp = Math.Min(cost.XpRequired, rec.CurrentXp + xpGained);

            bool ready = rec.CurrentXp >= cost.XpRequired;
            return new BlacksmithUpgradeResult
            {
                Ok = true,
                Outcome = BlacksmithUpgradeOutcomeKind.FedXpOnly,
                PreviousLevel = rec.EnhanceLevel,
                NewLevel = rec.EnhanceLevel,
                CurrentXp = rec.CurrentXp,
                XpRequiredForNext = cost.XpRequired,
                UnlockedRuneSlots = GetUnlockedRuneSlotsForEnhanceLevel(rec.EnhanceLevel),
                Message = ready
                    ? $"+{xpGained:N0} XP de arma! Barra cheia ({rec.CurrentXp:N0}/{cost.XpRequired:N0}) — pronta para forjar +{cost.TargetLevel}!"
                    : $"+{xpGained:N0} XP de arma absorvido ({rec.CurrentXp:N0}/{cost.XpRequired:N0})."
            };
        }

        /// <summary>
        /// Tenta forjar o próximo nível (+1 .. +11) da arma quando a barra de XP estiver cheia,
        /// consumindo Soberanos + Metais + Minerais e aplicando a chance real de sucesso e regressão (+11 -> +9).
        /// </summary>
        public static BlacksmithUpgradeResult AttemptEnhanceLevelUp(
            WeaponEnchantProgressState state,
            InventorySystem inventory,
            ref int playerMetals,
            ref int playerMinerals,
            string targetWeaponId,
            Random rng,
            double? forcedSuccessRoll = null,
            double? forcedRegressionRoll = null)
        {
            if (state == null || inventory == null)
                return Fail("Estado do Ferreiro ou inventário inválido.");

            var targetDef = ItemCatalog.Get(targetWeaponId);
            if (targetDef == null || targetDef.Category != ItemCategory.Equipment)
                return Fail("Equipamento inválido para aprimoramento.");

            var rec = state.GetOrCreate(targetWeaponId);
            if (rec.EnhanceLevel >= MaxEnhanceLevel)
                return Fail($"{targetDef.Name} já está no nível máximo (+{MaxEnhanceLevel})!");

            var cost = GetUpgradeCost(targetWeaponId, rec.EnhanceLevel);
            if (rec.CurrentXp < cost.XpRequired)
                return Fail($"XP insuficiente na arma ({rec.CurrentXp:N0}/{cost.XpRequired:N0}). Sacrifique armas T{cost.Tier} primeiro!");

            if (inventory.Gold < cost.SovereignCost)
                return Fail($"Soberanos insuficientes ({inventory.Gold:N0}/{cost.SovereignCost:N0} Soberanos).");
            if (playerMetals < cost.MetalCost)
                return Fail($"Metais insuficientes ({playerMetals:N0}/{cost.MetalCost:N0} Metais). Desmonte equipamentos!");
            if (playerMinerals < cost.MineralCost)
                return Fail($"Minerais insuficientes ({playerMinerals:N0}/{cost.MineralCost:N0} Minerais). Desmonte equipamentos!");

            // Consome custos + barra de XP da tentativa
            inventory.Gold -= cost.SovereignCost;
            playerMetals -= cost.MetalCost;
            playerMinerals -= cost.MineralCost;
            rec.CurrentXp = 0;
            rec.TotalAttempts++;

            var safeRng = rng ?? new Random();
            double rollSuccess = forcedSuccessRoll ?? safeRng.NextDouble();
            int prevLv = rec.EnhanceLevel;

            if (rollSuccess < cost.SuccessChance)
            {
                rec.EnhanceLevel = cost.TargetLevel;
                rec.TotalSuccesses++;
                int runes = GetUnlockedRuneSlotsForEnhanceLevel(rec.EnhanceLevel);
                string runeTag = cost.UnlocksRuneSlotIndex > 0 ? $" ★ {cost.UnlocksRuneSlotIndex}ª RUNA LIBERADA!" : "";
                return new BlacksmithUpgradeResult
                {
                    Ok = true,
                    Outcome = BlacksmithUpgradeOutcomeKind.SuccessLevelUp,
                    PreviousLevel = prevLv,
                    NewLevel = rec.EnhanceLevel,
                    CurrentXp = 0,
                    XpRequiredForNext = GetUpgradeCost(targetWeaponId, rec.EnhanceLevel)?.XpRequired ?? 0,
                    UnlockedRuneSlots = runes,
                    SovereignsSpent = cost.SovereignCost,
                    MetalsSpent = cost.MetalCost,
                    MineralsSpent = cost.MineralCost,
                    Message = $"✦ SUCESSO NA FORJA! {targetDef.Name} evoluiu para +{rec.EnhanceLevel}!{runeTag}"
                };
            }

            // Falhou! Verifica se disparou a chance crítica de regressão (ex: +11 -> volta pro +9!)
            double rollReg = forcedRegressionRoll ?? safeRng.NextDouble();
            if (cost.RegressionChance > 0f && rollReg < cost.RegressionChance)
            {
                rec.EnhanceLevel = Math.Max(0, cost.RegressionTargetLevel);
                rec.TotalRegressions++;
                return new BlacksmithUpgradeResult
                {
                    Ok = false,
                    Outcome = BlacksmithUpgradeOutcomeKind.FailedRegressed,
                    PreviousLevel = prevLv,
                    NewLevel = rec.EnhanceLevel,
                    CurrentXp = 0,
                    XpRequiredForNext = GetUpgradeCost(targetWeaponId, rec.EnhanceLevel)?.XpRequired ?? 0,
                    UnlockedRuneSlots = GetUnlockedRuneSlotsForEnhanceLevel(rec.EnhanceLevel),
                    SovereignsSpent = cost.SovereignCost,
                    MetalsSpent = cost.MetalCost,
                    MineralsSpent = cost.MineralCost,
                    Message = $"💥 FALHA CRÍTICA NA FORJA! {targetDef.Name} regrediu de +{prevLv} para +{rec.EnhanceLevel}!"
                };
            }

            return new BlacksmithUpgradeResult
            {
                Ok = false,
                Outcome = BlacksmithUpgradeOutcomeKind.FailedNoDrop,
                PreviousLevel = prevLv,
                NewLevel = rec.EnhanceLevel,
                CurrentXp = 0,
                XpRequiredForNext = cost.XpRequired,
                UnlockedRuneSlots = GetUnlockedRuneSlotsForEnhanceLevel(rec.EnhanceLevel),
                SovereignsSpent = cost.SovereignCost,
                MetalsSpent = cost.MetalCost,
                MineralsSpent = cost.MineralCost,
                Message = $"⚠ A forja de +{cost.TargetLevel} falhou ({cost.SuccessChance * 100f:0.#}% chance). Materiais e XP consumidos, mas {targetDef.Name} permaneceu em +{rec.EnhanceLevel}."
            };
        }

        /// <summary>Calcula taxa em Soberanos (3x/Tier) e retorno em Metais + Minerais para desmontar 1 equipamento.</summary>
        public static BlacksmithDismantlePreview GetDismantlePreview(string itemId)
        {
            var def = ItemCatalog.Get(itemId);
            if (def == null || def.Category != ItemCategory.Equipment || def.EquipSlot == EquipmentSlot.Pet || def.EquipSlot == EquipmentSlot.Backpack)
                return null;

            int tier = Math.Max(1, Math.Min(6, (int)def.RarityTier));
            int scale = (int)Math.Round(Math.Pow(3.0, tier - 1));
            return new BlacksmithDismantlePreview
            {
                ItemId = def.Id,
                Tier = tier,
                SovereignFee = 60 * scale,
                MetalsYield = 3 * scale,
                MineralsYield = 2 * scale
            };
        }

        /// <summary>Desmonta um equipamento da bolsa pagando taxa crescente em Soberanos em troca de Metais + Minerais.</summary>
        public static bool TryDismantleEquipment(
            InventorySystem inventory,
            ref int playerMetals,
            ref int playerMinerals,
            string itemId,
            out BlacksmithDismantlePreview result,
            out string message)
        {
            result = GetDismantlePreview(itemId);
            if (inventory == null || result == null)
            {
                message = "Este item não pode ser desmontado no Ferreiro.";
                return false;
            }
            if (inventory.GetCount(itemId) < 1)
            {
                message = "Você não possui este equipamento na bolsa para desmontar.";
                return false;
            }
            if (inventory.Gold < result.SovereignFee)
            {
                message = $"Soberanos insuficientes para desmontagem ({result.SovereignFee:N0} Soberanos necessários).";
                return false;
            }
            if (!inventory.RemoveItem(itemId, 1))
            {
                message = "Falha ao remover item da bolsa.";
                return false;
            }

            inventory.Gold -= result.SovereignFee;
            playerMetals += result.MetalsYield;
            playerMinerals += result.MineralsYield;
            var def = ItemCatalog.Get(itemId);
            message = $"Desmontou {def?.Name ?? itemId} (T{result.Tier}) por {result.SovereignFee:N0} Soberanos → +{result.MetalsYield:N0} Metais e +{result.MineralsYield:N0} Minerais!";
            return true;
        }

        private static BlacksmithUpgradeResult Fail(string msg) => new BlacksmithUpgradeResult
        {
            Ok = false,
            Outcome = BlacksmithUpgradeOutcomeKind.Invalid,
            Message = msg
        };
    }
}
