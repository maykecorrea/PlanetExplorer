using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    [Serializable]
    public sealed class WeaponEnchantLevelRule
    {
        public int TargetLevel;            // 1..17
        public int BaseT1XpRequired;       // XP exigido (350 -> +150% -> +300% -> +450% ... até +17)
        public int WeaponsNeededSameTier;  // Referência aproximada
        public int UnlocksRuneSlotIndex;   // 0 = nenhum; 1..6 nos marcos +2, +4, +6, +8, +10, +11
        public float SuccessChance;        // 1.00 .. 0.03
        public float RegressionChance;     // 0.00 .. 0.015 (em falha crítica na forja)
        public int RegressionFallbackLevel;// Para onde volta se cair na regressão (ex: +11 -> +9)
        public float AttackMagicBonusPct;  // +0.06 (+6%) .. +2.20 (+220% no +17)
        public float CostLevelMultiplier;  // 1.0x (+1) .. 9.5x (+17)
    }

    [Serializable]
    public sealed class WeaponEnchantRecord
    {
        public string WeaponItemId;
        public int EnhanceLevel;          // 0..17
        public int CurrentXp;             // XP acumulado por combate (Maestria passiva)
        public int PendingMobXpRemainder; // Resto 0..9 para taxa exata de 10 XP de mob = 1 XP de arma
        public int TotalAttempts;
        public int TotalSuccesses;
        public int TotalRegressions;
        public int ConsecutiveFails;      // Fervor da Bigorna: cada falha soma +10% de chance na próxima tentativa (até 100%)
    }

    /// <summary>
    /// Maestria compartilhada por TIPO DE ARMA (Espadas, Machados, Cajados, Arcos, Rifles, etc.):
    /// - Vale 100% na arma em uso (somada ao nível +0..+17 da própria arma) e também transfere bônus
    ///   de Maestria para TODAS as outras armas do mesmo tipo.
    /// - Sobe conforme você abate monstros (10 XP de mob = 1 XP) e acompanha a curva 350 -> +150% -> +300%... até +17.
    /// </summary>
    [Serializable]
    public sealed class WeaponTypeMasteryRecord
    {
        public WeaponKind WeaponKind;
        public int MasteryLevel;          // 0..17
        public int CurrentXp;             // XP acumulado rumo ao próximo nível de maestria
        public int PendingMobXpRemainder; // Resto 0..9 para taxa exata de 10 XP de mob = 1 XP
        public long TotalMasteryXp;
        public int TotalKills;
    }

    public sealed class WeaponKillXpResult
    {
        public string WeaponItemId;
        public string WeaponName;
        public WeaponKind WeaponKind;
        public int WeaponXpGained;
        public int PreviousWeaponLevel;
        public int NewWeaponLevel;
        public int WeaponCurrentXp;
        public int WeaponNextXp;
        public int PreviousMasteryLevel;
        public int NewMasteryLevel;
        public int MasteryCurrentXp;
        public int MasteryNextXp;
        public bool WeaponLeveledUp => NewWeaponLevel > PreviousWeaponLevel;
        public bool MasteryLeveledUp => NewMasteryLevel > PreviousMasteryLevel;
        public bool ReachedCombatAutoEnhanceCap =>
            NewWeaponLevel >= BlacksmithEnchantAndDismantleSystem.MaxCombatAutoEnhanceLevel
            && NewWeaponLevel < BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel;
        public bool ReadyForBlacksmithForge =>
            ReachedCombatAutoEnhanceCap && WeaponNextXp > 0 && WeaponCurrentXp >= WeaponNextXp;
    }

    public struct WeaponMasterySnapshot
    {
        public string WeaponItemId;
        public WeaponKind WeaponKind;
        public string WeaponKindDisplayName;
        public string WeaponKindPluralName;
        public int WeaponLevel;                // 0..17 (nível desta arma)
        public int WeaponCurrentXp;
        public int WeaponRequiredXp;
        public int TypeMasteryLevel;           // 0..17 (maestria compartilhada deste tipo de arma)
        public int TypeMasteryCurrentXp;
        public int TypeMasteryRequiredXp;
        public int TypeTotalKills;
        public float OwnDamageBonusPct;        // +0% .. +220% (100% desta arma)
        public float SharedTypeDamageBonusPct; // +0% .. +42.5% (vale para todas as armas deste tipo)
        public float SharedTypeCritBonus;      // +0% .. +8.5%
        public float SharedTypeHitBonus;       // +0% .. +8.5%
        public float TotalDamageMultiplier => 1.0f + OwnDamageBonusPct + SharedTypeDamageBonusPct;
        public float WeaponProgress01 => WeaponLevel >= BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel
            ? 1f
            : (WeaponRequiredXp > 0 ? Math.Max(0f, Math.Min(1f, (float)WeaponCurrentXp / WeaponRequiredXp)) : 0f);
        public float TypeMasteryProgress01 => TypeMasteryLevel >= BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel
            ? 1f
            : (TypeMasteryRequiredXp > 0 ? Math.Max(0f, Math.Min(1f, (float)TypeMasteryCurrentXp / TypeMasteryRequiredXp)) : 0f);
    }

    [Serializable]
    public sealed class WeaponEnchantProgressState
    {
        public List<WeaponEnchantRecord> Weapons = new List<WeaponEnchantRecord>();
        public List<WeaponTypeMasteryRecord> TypeMasteries = new List<WeaponTypeMasteryRecord>();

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

        public WeaponTypeMasteryRecord GetOrCreateTypeMastery(WeaponKind kind)
        {
            if (kind == WeaponKind.None) return null;
            if (TypeMasteries == null) TypeMasteries = new List<WeaponTypeMasteryRecord>();
            for (int i = 0; i < TypeMasteries.Count; i++)
            {
                if (TypeMasteries[i] != null && TypeMasteries[i].WeaponKind == kind)
                    return TypeMasteries[i];
            }
            var rec = new WeaponTypeMasteryRecord { WeaponKind = kind, MasteryLevel = 0, CurrentXp = 0 };
            TypeMasteries.Add(rec);
            return rec;
        }

        public WeaponTypeMasteryRecord FindTypeMastery(WeaponKind kind)
        {
            if (kind == WeaponKind.None || TypeMasteries == null) return null;
            for (int i = 0; i < TypeMasteries.Count; i++)
            {
                if (TypeMasteries[i] != null && TypeMasteries[i].WeaponKind == kind)
                    return TypeMasteries[i];
            }
            return null;
        }

        public int GetTypeMasteryLevel(WeaponKind kind)
        {
            var rec = FindTypeMastery(kind);
            return rec != null ? rec.MasteryLevel : 0;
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
        public int CrystalDustCost;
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
        FedXpOnly = 1,       // Alimentou XP com Pó de Estrela ou arma(s) da mesma Tier
        SuccessLevelUp = 2,  // Subiu de nível (+1 .. +17)!
        FailedNoDrop = 3,    // Falhou a tentativa (consumiu materiais/Soberanos/Pó de Estrela/XP, manteve o nível)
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
        public int UnlockedRuneSlotIndex;
        public string UnlockedAuraLabel;
        public float PreviousDamageBonusPct;
        public float NewDamageBonusPct;
        public int PreviousEffectiveAtk;
        public int NewEffectiveAtk;
        public int PreviousEffectiveMag;
        public int NewEffectiveMag;
        public int PreviousTypeMasteryLevel;
        public int NewTypeMasteryLevel;
        public float AppliedSuccessChance;
        public float NextFervorBonusPct;
        public int SovereignsSpent;
        public int MetalsSpent;
        public int MineralsSpent;
        public int CrystalDustSpent;
        public string Message;
    }

    /// <summary>
    /// Motor Oficial de Maestria, Evolução por Pó de Estrela &amp; Forja de Armas (+0 → +17):
    /// 1) Combate &amp; Maestria por Tipo de Arma (`WeaponKind`):
    ///    - Abater monstros concede 1 XP de arma para cada 10 XP do mob (10:1).
    ///    - Curva de XP: 350 XP para o 1º nível (+0→+1 / Nv. 2), depois +150% (875), +300% (1.400), +450% (1.925)... até +17 (8.750).
    ///    - A Maestria do tipo (ex: Espadas) vale integralmente na arma equipada e também compartilha bônus com TODAS as outras armas do mesmo tipo.
    /// 2) Pó de Estrela (Evolução de Nível das Armas):
    ///    - Serve diretamente para evoluir/subir o nível das armas (+0 → +17) e infundir XP de Maestria, além de ser catalisador na Forja.
    /// 3) Forja do Anão:
    ///    - Consome Pó de Estrela + Soberanos + Metais + Minerais para forjar o próximo nível quando a barra de XP estiver cheia.
    ///    - Sacrificar armas secundárias da mesma Tier dá apenas XP simbólico bem baixo (o foco real é Pó de Estrela e combater monstros).
    ///    - Libera 6 Runas nos marcos: +2, +4, +6, +8, +10, +11, e evolui até +17 (+220% ATK/MAG).
    /// 4) Desmontagem de Equipamentos: taxa crescente em Soberanos (3x/Tier) -> retorna Metais + Minerais.
    /// </summary>
    public static class BlacksmithEnchantAndDismantleSystem
    {
        public const int MaxEnhanceLevel = 17;
        /// <summary>
        /// Nível máximo que o combate gratuito evolui automaticamente (+0 → +3).
        /// De +3 em diante, o combate continua enchendo CurrentXp até 100% do próximo degrau e
        /// evoluindo a Maestria compartilhada do tipo (WeaponKind) até Nv. 17; elevar a arma para +4..+17
        /// exige a Forja do Anão (ou evolução com Pó de Estrela).
        /// </summary>
        public const int MaxCombatAutoEnhanceLevel = 3;
        public const double ForgeSovereignTierScaleBase = 2.05;
        public const int MaxRuneSlotsFromEnhance = 6;
        public const int BaseLevel1XpRequired = 350;
        public const double LevelXpStepPercentIncrease = 1.50; // +150%, +300%, +450%, ...
        public const int MobXpPerWeaponXp = 10;               // 10 XP de mob = 1 XP de arma
        public const int WeaponXpPerCrystalDust = 10;         // 1 Pó de Estrela = 10 XP de arma na Tier 1 (escala por Tier)

        // Tabela oficial +1 .. +17 (XP: 350 -> +150% -> +300% -> +450% ... -> +2400%)
        private static readonly WeaponEnchantLevelRule[] Rules =
        {
            new WeaponEnchantLevelRule { TargetLevel = 1,  BaseT1XpRequired = 350,  WeaponsNeededSameTier = 30,  UnlocksRuneSlotIndex = 0, SuccessChance = 1.00f, RegressionChance = 0.000f, RegressionFallbackLevel = 0,  AttackMagicBonusPct = 0.06f, CostLevelMultiplier = 1.00f },
            new WeaponEnchantLevelRule { TargetLevel = 2,  BaseT1XpRequired = 875,  WeaponsNeededSameTier = 73,  UnlocksRuneSlotIndex = 1, SuccessChance = 1.00f, RegressionChance = 0.000f, RegressionFallbackLevel = 0,  AttackMagicBonusPct = 0.12f, CostLevelMultiplier = 1.45f },
            new WeaponEnchantLevelRule { TargetLevel = 3,  BaseT1XpRequired = 1400, WeaponsNeededSameTier = 117, UnlocksRuneSlotIndex = 0, SuccessChance = 1.00f, RegressionChance = 0.000f, RegressionFallbackLevel = 0,  AttackMagicBonusPct = 0.19f, CostLevelMultiplier = 1.90f },
            new WeaponEnchantLevelRule { TargetLevel = 4,  BaseT1XpRequired = 1925, WeaponsNeededSameTier = 161, UnlocksRuneSlotIndex = 2, SuccessChance = 1.00f, RegressionChance = 0.000f, RegressionFallbackLevel = 0,  AttackMagicBonusPct = 0.27f, CostLevelMultiplier = 2.35f },
            new WeaponEnchantLevelRule { TargetLevel = 5,  BaseT1XpRequired = 2450, WeaponsNeededSameTier = 205, UnlocksRuneSlotIndex = 0, SuccessChance = 0.92f, RegressionChance = 0.000f, RegressionFallbackLevel = 0,  AttackMagicBonusPct = 0.36f, CostLevelMultiplier = 2.80f },
            new WeaponEnchantLevelRule { TargetLevel = 6,  BaseT1XpRequired = 2975, WeaponsNeededSameTier = 248, UnlocksRuneSlotIndex = 3, SuccessChance = 0.85f, RegressionChance = 0.000f, RegressionFallbackLevel = 0,  AttackMagicBonusPct = 0.46f, CostLevelMultiplier = 3.25f },
            new WeaponEnchantLevelRule { TargetLevel = 7,  BaseT1XpRequired = 3500, WeaponsNeededSameTier = 292, UnlocksRuneSlotIndex = 0, SuccessChance = 0.70f, RegressionChance = 0.002f, RegressionFallbackLevel = 6,  AttackMagicBonusPct = 0.58f, CostLevelMultiplier = 3.70f },
            new WeaponEnchantLevelRule { TargetLevel = 8,  BaseT1XpRequired = 4025, WeaponsNeededSameTier = 336, UnlocksRuneSlotIndex = 4, SuccessChance = 0.50f, RegressionChance = 0.005f, RegressionFallbackLevel = 6,  AttackMagicBonusPct = 0.72f, CostLevelMultiplier = 4.15f },
            new WeaponEnchantLevelRule { TargetLevel = 9,  BaseT1XpRequired = 4550, WeaponsNeededSameTier = 380, UnlocksRuneSlotIndex = 0, SuccessChance = 0.35f, RegressionChance = 0.0065f,RegressionFallbackLevel = 7,  AttackMagicBonusPct = 0.88f, CostLevelMultiplier = 4.60f },
            new WeaponEnchantLevelRule { TargetLevel = 10, BaseT1XpRequired = 5075, WeaponsNeededSameTier = 423, UnlocksRuneSlotIndex = 5, SuccessChance = 0.25f, RegressionChance = 0.008f, RegressionFallbackLevel = 8,  AttackMagicBonusPct = 1.08f, CostLevelMultiplier = 5.05f },
            new WeaponEnchantLevelRule { TargetLevel = 11, BaseT1XpRequired = 5600, WeaponsNeededSameTier = 467, UnlocksRuneSlotIndex = 6, SuccessChance = 0.05f, RegressionChance = 0.010f, RegressionFallbackLevel = 9,  AttackMagicBonusPct = 1.40f, CostLevelMultiplier = 6.00f },
            new WeaponEnchantLevelRule { TargetLevel = 12, BaseT1XpRequired = 6125, WeaponsNeededSameTier = 511, UnlocksRuneSlotIndex = 0, SuccessChance = 0.05f, RegressionChance = 0.010f, RegressionFallbackLevel = 10, AttackMagicBonusPct = 1.52f, CostLevelMultiplier = 6.50f },
            new WeaponEnchantLevelRule { TargetLevel = 13, BaseT1XpRequired = 6650, WeaponsNeededSameTier = 555, UnlocksRuneSlotIndex = 0, SuccessChance = 0.05f, RegressionChance = 0.010f, RegressionFallbackLevel = 11, AttackMagicBonusPct = 1.65f, CostLevelMultiplier = 7.00f },
            new WeaponEnchantLevelRule { TargetLevel = 14, BaseT1XpRequired = 7175, WeaponsNeededSameTier = 598, UnlocksRuneSlotIndex = 0, SuccessChance = 0.04f, RegressionChance = 0.012f, RegressionFallbackLevel = 12, AttackMagicBonusPct = 1.78f, CostLevelMultiplier = 7.50f },
            new WeaponEnchantLevelRule { TargetLevel = 15, BaseT1XpRequired = 7700, WeaponsNeededSameTier = 642, UnlocksRuneSlotIndex = 0, SuccessChance = 0.04f, RegressionChance = 0.012f, RegressionFallbackLevel = 13, AttackMagicBonusPct = 1.92f, CostLevelMultiplier = 8.10f },
            new WeaponEnchantLevelRule { TargetLevel = 16, BaseT1XpRequired = 8225, WeaponsNeededSameTier = 686, UnlocksRuneSlotIndex = 0, SuccessChance = 0.03f, RegressionChance = 0.015f, RegressionFallbackLevel = 14, AttackMagicBonusPct = 2.06f, CostLevelMultiplier = 8.75f },
            new WeaponEnchantLevelRule { TargetLevel = 17, BaseT1XpRequired = 8750, WeaponsNeededSameTier = 730, UnlocksRuneSlotIndex = 0, SuccessChance = 0.03f, RegressionChance = 0.015f, RegressionFallbackLevel = 15, AttackMagicBonusPct = 2.20f, CostLevelMultiplier = 9.50f }
        };

        public static IReadOnlyList<WeaponEnchantLevelRule> AllRules => Rules;

        public static WeaponEnchantLevelRule GetRuleForTargetLevel(int targetLevel)
        {
            if (targetLevel < 1 || targetLevel > MaxEnhanceLevel) return null;
            return Rules[targetLevel - 1];
        }

        /// <summary>
        /// XP necessário para alcançar o nível alvo (1..17):
        /// Nv. 1 (+0→+1) = 350; depois +150% (875), +300% (1.400), +450% (1.925), ..., +2400% (8.750 no +17).
        /// </summary>
        public static int GetRequiredXpForTargetLevel(int targetLevel)
        {
            if (targetLevel < 1 || targetLevel > MaxEnhanceLevel) return 0;
            return (int)Math.Round(BaseLevel1XpRequired * (1.0 + LevelXpStepPercentIncrease * (targetLevel - 1)));
        }

        /// <summary>
        /// XP concedido por 1 arma secundária sacrificada da Tier informada (1..6).
        /// Propositalmente BEM baixo: o progresso real de maestria vem do combate contra monstros (10 XP mob = 1 XP arma).
        /// </summary>
        public static int GetSacrificeXpForTier(int tier)
        {
            switch (Math.Max(1, Math.Min(6, tier)))
            {
                case 1: return 12;
                case 2: return 20;
                case 3: return 32;
                case 4: return 48;
                case 5: return 68;
                case 6: return 95;
                default: return 12;
            }
        }

        /// <summary>Retorna 1 (a curva de XP 350 → +150% → +300% ... é universal para todas as armas).</summary>
        public static int GetTierXpScale(int tier) => 1;

        public static bool IsWeaponOrShield(ItemDefinition def)
        {
            if (def == null || def.Category != ItemCategory.Equipment) return false;
            return def.EquipSlot == EquipmentSlot.Weapon
                || def.EquipSlot == EquipmentSlot.Shield
                || def.EquipSlot == EquipmentSlot.HiddenWeapon;
        }

        /// <summary>Resolve o tipo oficial de maestria (`WeaponKind`) de qualquer arma/escudo do catálogo.</summary>
        public static WeaponKind ResolveWeaponKind(ItemDefinition def)
        {
            if (def == null || !IsWeaponOrShield(def)) return WeaponKind.None;
            if (def.WeaponKind != WeaponKind.None) return def.WeaponKind;
            if (def.EquipSlot == EquipmentSlot.Shield) return WeaponKind.Shield;
            if (def.EquipSlot == EquipmentSlot.HiddenWeapon) return WeaponKind.HiddenBlade;

            string id = (def.Id ?? "").ToLowerInvariant();
            string nm = (def.Name ?? "").ToLowerInvariant();
            if (id.Contains("machado") || id.Contains("axe") || nm.Contains("machado")) return WeaponKind.Axe;
            if (id.Contains("cajado") || id.Contains("staff") || nm.Contains("cajado")) return WeaponKind.Staff;
            if (id.Contains("arco") || id.Contains("bow") || nm.Contains("arco")) return WeaponKind.Bow;
            if (id.Contains("rifle") || id.Contains("canhao") || nm.Contains("rifle") || nm.Contains("canhão")) return WeaponKind.Rifle;
            if (id.Contains("pistol") || nm.Contains("pistola")) return WeaponKind.DualPistols;
            if (id.Contains("livro") || id.Contains("grimo") || id.Contains("spellbook") || nm.Contains("grimório")) return WeaponKind.Spellbook;
            if (id.Contains("orbe") || id.Contains("orb") || nm.Contains("orbe") || nm.Contains("astrolábio")) return WeaponKind.AntimatterOrb;
            if (id.Contains("foice") || id.Contains("scythe") || nm.Contains("foice")) return WeaponKind.Scythe;
            if (id.Contains("chicot") || id.Contains("whip") || nm.Contains("chicote")) return WeaponKind.Whip;
            if (id.Contains("trident") || nm.Contains("tridente")
                || id.Contains("lanca") || id.Contains("alabarda") || id.Contains("paladina_solar")
                || nm.Contains("lança") || nm.Contains("lanca") || nm.Contains("alabarda"))
                return WeaponKind.Trident;
            if (id.Contains("leque") || id.Contains("fan") || nm.Contains("leque")) return WeaponKind.WarFans;
            if (id.Contains("chakram") || nm.Contains("chakram") || nm.Contains("meia-lua")) return WeaponKind.Chakram;
            if (id.Contains("rapieir") || id.Contains("rapier") || nm.Contains("rapieira")) return WeaponKind.Rapier;
            if (id.Contains("ancor") || id.Contains("anchor") || nm.Contains("âncora")) return WeaponKind.AnchorBlade;
            return WeaponKind.Sword;
        }

        public static WeaponKind ResolveWeaponKind(string weaponItemId)
            => string.IsNullOrWhiteSpace(weaponItemId) ? WeaponKind.None : ResolveWeaponKind(ItemCatalog.Get(weaponItemId));

        /// <summary>
        /// Pistola de 1 mão ("Arma orgânica de 1 mão"...): o tipo de maestria é WeaponKind.DualPistols (compartilhado por
        /// todas as pistolas), mas o rótulo não deve dizer "Pistolas Duplas". Par = AttachToBothSides ou nome/id plural
        /// ("pistolas", "duplas", "dual", "gêmeas").
        /// </summary>
        public static bool IsSinglePistol(ItemDefinition def)
        {
            if (def == null || ResolveWeaponKind(def) != WeaponKind.DualPistols) return false;
            if (def.AttachToBothSides) return false;
            string id = (def.Id ?? "").ToLowerInvariant();
            string nm = (def.Name ?? "").ToLowerInvariant();
            string s = id + " " + nm;
            if (s.Contains("pistolas") || s.Contains("dupla") || s.Contains("dual") || s.Contains("gemeas") || s.Contains("gêmeas"))
                return false;
            return s.Contains("pistola") || s.Contains("pistol");
        }

        /// <summary>Identifica lanças/alabardas de 2 mãos (ex.: Lança Solar de Solis de Aurelia) para exibir rótulo "Lança" em vez de "Tridente".</summary>
        public static bool IsLance(ItemDefinition def)
        {
            if (def == null) return false;
            string s = $"{def.Id} {def.Name} {def.ResourceModelPath}".ToLowerInvariant();
            return s.Contains("lança") || s.Contains("lanca") || s.Contains("alabarda") || s.Contains("paladina_solar");
        }

        public static string GetWeaponKindDisplayName(WeaponKind kind, ItemDefinition def)
        {
            if (kind == WeaponKind.DualPistols && IsSinglePistol(def)) return "Pistola";
            if ((kind == WeaponKind.Trident || kind == WeaponKind.Axe) && IsLance(def)) return "Lança";
            return GetWeaponKindDisplayName(kind);
        }

        public static string GetWeaponKindPluralName(WeaponKind kind, ItemDefinition def)
        {
            if (kind == WeaponKind.DualPistols && IsSinglePistol(def)) return "Pistolas";
            if ((kind == WeaponKind.Trident || kind == WeaponKind.Axe) && IsLance(def)) return "Lanças";
            return GetWeaponKindPluralName(kind);
        }

        public static string GetWeaponKindDisplayName(WeaponKind kind)
        {
            switch (kind)
            {
                case WeaponKind.Sword: return "Espada";
                case WeaponKind.Axe: return "Machado";
                case WeaponKind.Shield: return "Escudo";
                case WeaponKind.Staff: return "Cajado";
                case WeaponKind.Bow: return "Arco";
                case WeaponKind.Rifle: return "Rifle / Canhão";
                case WeaponKind.DualPistols: return "Pistolas Duplas";
                case WeaponKind.Spellbook: return "Grimório";
                case WeaponKind.AntimatterOrb: return "Orbe Cósmico";
                case WeaponKind.HiddenBlade: return "Lâmina Oculta";
                case WeaponKind.Scythe: return "Foice";
                case WeaponKind.Whip: return "Chicote";
                case WeaponKind.Trident: return "Tridente";
                case WeaponKind.WarFans: return "Leques de Combate";
                case WeaponKind.Chakram: return "Chakram";
                case WeaponKind.Rapier: return "Rapieira";
                case WeaponKind.AnchorBlade: return "Âncora Dimensional";
                default: return "Arma";
            }
        }

        public static string GetWeaponKindPluralName(WeaponKind kind)
        {
            switch (kind)
            {
                case WeaponKind.Sword: return "Espadas";
                case WeaponKind.Axe: return "Machados";
                case WeaponKind.Shield: return "Escudos";
                case WeaponKind.Staff: return "Cajados";
                case WeaponKind.Bow: return "Arcos";
                case WeaponKind.Rifle: return "Rifles";
                case WeaponKind.DualPistols: return "Pistolas Duplas";
                case WeaponKind.Spellbook: return "Grimórios";
                case WeaponKind.AntimatterOrb: return "Orbes";
                case WeaponKind.HiddenBlade: return "Lâminas Ocultas";
                case WeaponKind.Scythe: return "Foices";
                case WeaponKind.Whip: return "Chicotes";
                case WeaponKind.Trident: return "Tridentes";
                case WeaponKind.WarFans: return "Leques";
                case WeaponKind.Chakram: return "Chakrams";
                case WeaponKind.Rapier: return "Rapieiras";
                case WeaponKind.AnchorBlade: return "Âncoras";
                default: return "Armas";
            }
        }

        /// <summary>Bônus de dano compartilhado por TODAS as armas do mesmo tipo (+2,5% ATK/MAG por nível de Maestria, até +42,5% no Nv. 17).</summary>
        public static float GetSharedTypeMasteryDamageBonusPct(int masteryLevel)
            => Math.Max(0, Math.Min(MaxEnhanceLevel, masteryLevel)) * 0.025f;

        /// <summary>Bônus de chance crítica compartilhado por TODAS as armas do mesmo tipo (+0,5% por nível, até +8,5% no Nv. 17).</summary>
        public static float GetSharedTypeMasteryCritBonus(int masteryLevel)
            => Math.Max(0, Math.Min(MaxEnhanceLevel, masteryLevel)) * 0.005f;

        /// <summary>Bônus de precisão compartilhado por TODAS as armas do mesmo tipo (+0,5% por nível, até +8,5% no Nv. 17).</summary>
        public static float GetSharedTypeMasteryHitBonus(int masteryLevel)
            => Math.Max(0, Math.Min(MaxEnhanceLevel, masteryLevel)) * 0.005f;

        /// <summary>Resumo completo de nível +0..+17 da arma e Maestria do tipo (para combate e UI em todos os modais).</summary>
        public static WeaponMasterySnapshot ComputeWeaponMasterySnapshot(WeaponEnchantProgressState state, string weaponItemId)
        {
            var def = !string.IsNullOrWhiteSpace(weaponItemId) ? ItemCatalog.Get(weaponItemId) : null;
            WeaponKind kind = ResolveWeaponKind(def);

            int wpnLv = 0;
            int wpnXp = 0;
            if (state != null && !string.IsNullOrWhiteSpace(weaponItemId) && state.Weapons != null)
            {
                for (int i = 0; i < state.Weapons.Count; i++)
                {
                    var w = state.Weapons[i];
                    if (w != null && string.Equals(w.WeaponItemId, weaponItemId, StringComparison.OrdinalIgnoreCase))
                    {
                        wpnLv = Math.Max(0, Math.Min(MaxEnhanceLevel, w.EnhanceLevel));
                        wpnXp = Math.Max(0, w.CurrentXp);
                        break;
                    }
                }
            }

            var typeRec = state != null ? state.FindTypeMastery(kind) : null;
            int typeLv = typeRec != null ? Math.Max(0, Math.Min(MaxEnhanceLevel, typeRec.MasteryLevel)) : 0;
            if (wpnLv > typeLv) typeLv = wpnLv; // Invariante: subir o nível da arma sempre eleva a Maestria do tipo
            int typeXp = typeRec != null ? Math.Max(0, typeRec.CurrentXp) : 0;
            int typeKills = typeRec != null ? Math.Max(0, typeRec.TotalKills) : 0;

            int wpnReq = wpnLv < MaxEnhanceLevel ? GetRequiredXpForTargetLevel(wpnLv + 1) : 0;
            int typeReq = typeLv < MaxEnhanceLevel ? GetRequiredXpForTargetLevel(typeLv + 1) : 0;
            float ownBonus = GetDamageBonusMultiplier(wpnLv) - 1.0f;

            return new WeaponMasterySnapshot
            {
                WeaponItemId = weaponItemId ?? "",
                WeaponKind = kind,
                WeaponKindDisplayName = GetWeaponKindDisplayName(kind, def),
                WeaponKindPluralName = GetWeaponKindPluralName(kind, def),
                WeaponLevel = wpnLv,
                WeaponCurrentXp = wpnXp,
                WeaponRequiredXp = wpnReq,
                TypeMasteryLevel = typeLv,
                TypeMasteryCurrentXp = typeXp,
                TypeMasteryRequiredXp = typeReq,
                TypeTotalKills = typeKills,
                OwnDamageBonusPct = ownBonus,
                SharedTypeDamageBonusPct = GetSharedTypeMasteryDamageBonusPct(typeLv),
                SharedTypeCritBonus = GetSharedTypeMasteryCritBonus(typeLv),
                SharedTypeHitBonus = GetSharedTypeMasteryHitBonus(typeLv)
            };
        }

        /// <summary>Retorna o nivel de encantamento (+0..+17) de uma arma/escudo, ou 0 quando invalido.</summary>
        public static int ResolveWeaponEnhanceLevel(WeaponEnchantProgressState state, ItemDefinition def)
        {
            if (state == null || def == null || !IsWeaponOrShield(def)) return 0;
            return Math.Max(0, Math.Min(MaxEnhanceLevel, state.GetEnhanceLevel(def.Id)));
        }

        /// <summary>Formata o nome da arma com sufixo +N apenas quando o nivel de encantamento e maior que zero.</summary>
        public static string FormatWeaponNameWithEnhance(string baseName, int enhanceLevel)
        {
            string safeName = baseName ?? string.Empty;
            int clamped = Math.Max(0, Math.Min(MaxEnhanceLevel, enhanceLevel));
            return clamped > 0 ? $"{safeName} +{clamped}" : safeName;
        }

        /// <summary>Formata o nome da arma com sufixo +N resolvido a partir do estado de encantamento.</summary>
        public static string FormatWeaponNameWithEnhance(string baseName, WeaponEnchantProgressState state, ItemDefinition def)
        {
            return FormatWeaponNameWithEnhance(baseName, ResolveWeaponEnhanceLevel(state, def));
        }

        /// <summary>
        /// Concede XP de Maestria &amp; Evolução de Arma ao abater um monstro em combate:
        /// - Taxa exata: 10 XP de mob = 1 XP de arma (com resto acumulado para zero perda).
        /// - Auto-encantamento gratuito em combate evolui automaticamente +0 → +1 → +2 → +3 (<see cref="MaxCombatAutoEnhanceLevel"/>).
        /// - A partir de +3, a arma continua acumulando <c>CurrentXp</c> até 100% do próximo degrau sem subir
        ///   automaticamente de nível (exigindo a Forja do Anão para +4..+17), enquanto a Maestria compartilhada
        ///   do tipo (<c>WeaponKind</c>) segue evoluindo continuamente de 0 até Nv. 17!
        /// </summary>
        public static WeaponKillXpResult AwardMonsterKillWeaponXp(
            WeaponEnchantProgressState state,
            string equippedWeaponId,
            int mobXp)
        {
            if (state == null || string.IsNullOrWhiteSpace(equippedWeaponId) || mobXp <= 0)
                return null;

            var def = ItemCatalog.Get(equippedWeaponId);
            if (!IsWeaponOrShield(def))
                return null;

            WeaponKind kind = ResolveWeaponKind(def);
            var wpnRec = state.GetOrCreate(equippedWeaponId);
            var typeRec = state.GetOrCreateTypeMastery(kind);

            int prevWpnLv = wpnRec.EnhanceLevel;
            int prevMasteryLv = typeRec != null ? typeRec.MasteryLevel : 0;

            // Taxa exata 10:1 (se mob dá 10 XP, arma ganha 1 XP; resto 0..9 preservado) — cálculo em long evita overflow de Int32
            int safeWpnRem = Math.Max(0, wpnRec.PendingMobXpRemainder);
            long wpnNum = (long)safeWpnRem + mobXp;
            long wpnGainLong = wpnNum / MobXpPerWeaponXp;
            wpnRec.PendingMobXpRemainder = (int)(wpnNum % MobXpPerWeaponXp);
            int wpnGain = wpnGainLong > int.MaxValue ? int.MaxValue : (int)wpnGainLong;

            if (wpnGainLong > 0 && wpnRec.EnhanceLevel < MaxEnhanceLevel)
            {
                long wpnCurXp = Math.Max(0L, (long)wpnRec.CurrentXp) + wpnGainLong;
                while (wpnRec.EnhanceLevel < MaxCombatAutoEnhanceLevel)
                {
                    int req = GetRequiredXpForTargetLevel(wpnRec.EnhanceLevel + 1);
                    if (req <= 0 || wpnCurXp < req) break;
                    wpnCurXp -= req;
                    wpnRec.EnhanceLevel++;
                    wpnRec.TotalSuccesses++;
                }

                if (wpnRec.EnhanceLevel >= MaxEnhanceLevel)
                {
                    wpnRec.CurrentXp = 0;
                }
                else if (wpnRec.EnhanceLevel >= MaxCombatAutoEnhanceLevel)
                {
                    int nextReq = GetRequiredXpForTargetLevel(wpnRec.EnhanceLevel + 1);
                    wpnRec.CurrentXp = nextReq > 0
                        ? (int)Math.Min((long)nextReq, wpnCurXp)
                        : (int)Math.Min((long)int.MaxValue, wpnCurXp);
                }
                else
                {
                    wpnRec.CurrentXp = (int)Math.Min((long)int.MaxValue, wpnCurXp);
                }
            }

            if (typeRec != null)
            {
                if (typeRec.TotalKills < int.MaxValue)
                    typeRec.TotalKills++;
                int safeTypeRem = Math.Max(0, typeRec.PendingMobXpRemainder);
                long typeNum = (long)safeTypeRem + mobXp;
                long typeGainLong = typeNum / MobXpPerWeaponXp;
                typeRec.PendingMobXpRemainder = (int)(typeNum % MobXpPerWeaponXp);
                long safeTotalMastery = Math.Max(0L, typeRec.TotalMasteryXp);
                typeRec.TotalMasteryXp = typeGainLong > long.MaxValue - safeTotalMastery
                    ? long.MaxValue
                    : safeTotalMastery + typeGainLong;

                if (typeGainLong > 0 && typeRec.MasteryLevel < MaxEnhanceLevel)
                {
                    long typeCurXp = Math.Max(0L, (long)typeRec.CurrentXp) + typeGainLong;
                    while (typeRec.MasteryLevel < MaxEnhanceLevel)
                    {
                        int req = GetRequiredXpForTargetLevel(typeRec.MasteryLevel + 1);
                        if (req <= 0 || typeCurXp < req) break;
                        typeCurXp -= req;
                        typeRec.MasteryLevel++;
                    }
                    typeRec.CurrentXp = typeRec.MasteryLevel >= MaxEnhanceLevel
                        ? 0
                        : (int)Math.Min((long)int.MaxValue, typeCurXp);
                }

                // Garante que subir o nível da arma sempre eleva a Maestria daquele tipo de arma
                if (typeRec.MasteryLevel < wpnRec.EnhanceLevel)
                {
                    typeRec.MasteryLevel = wpnRec.EnhanceLevel;
                    if (typeRec.MasteryLevel >= MaxEnhanceLevel)
                        typeRec.CurrentXp = 0;
                }
            }

            return new WeaponKillXpResult
            {
                WeaponItemId = equippedWeaponId,
                WeaponName = def.Name ?? equippedWeaponId,
                WeaponKind = kind,
                WeaponXpGained = wpnGain,
                PreviousWeaponLevel = prevWpnLv,
                NewWeaponLevel = wpnRec.EnhanceLevel,
                WeaponCurrentXp = wpnRec.CurrentXp,
                WeaponNextXp = wpnRec.EnhanceLevel < MaxEnhanceLevel ? GetRequiredXpForTargetLevel(wpnRec.EnhanceLevel + 1) : 0,
                PreviousMasteryLevel = prevMasteryLv,
                NewMasteryLevel = typeRec != null ? typeRec.MasteryLevel : wpnRec.EnhanceLevel,
                MasteryCurrentXp = typeRec != null ? typeRec.CurrentXp : 0,
                MasteryNextXp = (typeRec != null && typeRec.MasteryLevel < MaxEnhanceLevel)
                    ? GetRequiredXpForTargetLevel(typeRec.MasteryLevel + 1)
                    : 0
            };
        }

        private static void AddSymbolicTypeMasteryXp(WeaponEnchantProgressState state, WeaponKind kind, long xpGain, int minLevelFloor)
        {
            if (state == null || kind == WeaponKind.None) return;
            var typeRec = state.GetOrCreateTypeMastery(kind);
            if (typeRec == null) return;
            if (xpGain > 0)
            {
                long safeTotal = Math.Max(0L, typeRec.TotalMasteryXp);
                typeRec.TotalMasteryXp = xpGain > long.MaxValue - safeTotal
                    ? long.MaxValue
                    : safeTotal + xpGain;
                if (typeRec.MasteryLevel < MaxEnhanceLevel)
                {
                    long typeCurXp = Math.Max(0L, (long)typeRec.CurrentXp) + xpGain;
                    while (typeRec.MasteryLevel < MaxEnhanceLevel)
                    {
                        int req = GetRequiredXpForTargetLevel(typeRec.MasteryLevel + 1);
                        if (req <= 0 || typeCurXp < req) break;
                        typeCurXp -= req;
                        typeRec.MasteryLevel++;
                    }
                    typeRec.CurrentXp = typeRec.MasteryLevel >= MaxEnhanceLevel
                        ? 0
                        : (int)Math.Min((long)int.MaxValue, typeCurXp);
                }
            }
            if (typeRec.MasteryLevel < minLevelFloor)
                typeRec.MasteryLevel = Math.Min(MaxEnhanceLevel, minLevelFloor);
            if (typeRec.MasteryLevel >= MaxEnhanceLevel)
                typeRec.CurrentXp = 0;
        }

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

        /// <summary>Bônus percentual de ATK/MAG (+0% .. +220%) concedido pelo nível +0..+17 da arma.</summary>
        public static float GetDamageBonusMultiplier(int enhanceLevel)
        {
            if (enhanceLevel <= 0) return 1.0f;
            var rule = GetRuleForTargetLevel(Math.Min(MaxEnhanceLevel, enhanceLevel));
            return rule != null ? (1.0f + rule.AttackMagicBonusPct) : 1.0f;
        }

        /// <summary>
        /// Multiplicador oficial de custo em Pó de Estrela por Tier de arma (T1..T6):
        /// re-curvado para economia sustentável do early ao endgame (T1=1.0x, T2=1.3x, T3=1.7x, T4=2.2x, T5=2.8x, T6=3.5x).
        /// </summary>
        public static double GetCrystalDustTierMultiplier(int tier)
        {
            switch (Math.Max(1, Math.Min(6, tier)))
            {
                case 1: return 1.0;
                case 2: return 1.3;
                case 3: return 1.7;
                case 4: return 2.2;
                case 5: return 2.8;
                case 6: return 3.5;
                default: return 1.0;
            }
        }

        /// <summary>Calcula custo completo (Pó de Estrela + Soberanos 2,05x/Tier + Metais 3x/Tier + Minerais 3x/Tier) e XP da curva 350→+150%→+300%...</summary>
        public static BlacksmithUpgradeCost GetUpgradeCost(string weaponItemId, int currentEnhanceLevel)
        {
            var def = ItemCatalog.Get(weaponItemId);
            int tier = def != null ? Math.Max(1, Math.Min(6, (int)def.RarityTier)) : 1;
            int targetLevel = currentEnhanceLevel + 1;
            var rule = GetRuleForTargetLevel(targetLevel);
            if (rule == null) return null;

            double sovTierScale = Math.Pow(ForgeSovereignTierScaleBase, tier - 1);
            int matTierScale = (int)Math.Round(Math.Pow(3.0, tier - 1));
            double dustTierScale = GetCrystalDustTierMultiplier(tier);

            int xpReq = GetRequiredXpForTargetLevel(targetLevel);
            int sovCost = (int)Math.Round(150.0 * sovTierScale * rule.CostLevelMultiplier);
            int metalCost = (int)Math.Round(4.0 * matTierScale * rule.CostLevelMultiplier);
            int mineralCost = (int)Math.Round(3.0 * matTierScale * rule.CostLevelMultiplier);
            int crystalDustCost = (int)Math.Round(25.0 * dustTierScale * rule.CostLevelMultiplier);

            return new BlacksmithUpgradeCost
            {
                Tier = tier,
                TargetLevel = targetLevel,
                XpRequired = xpReq,
                SovereignCost = Math.Max(1, sovCost),
                MetalCost = Math.Max(1, metalCost),
                MineralCost = Math.Max(1, mineralCost),
                CrystalDustCost = Math.Max(1, crystalDustCost),
                SuccessChance = rule.SuccessChance,
                RegressionChance = rule.RegressionChance,
                RegressionTargetLevel = rule.RegressionFallbackLevel,
                UnlocksRuneSlotIndex = rule.UnlocksRuneSlotIndex
            };
        }

        /// <summary>
        /// Calcula o custo em Pó de Estrela para subir diretamente o próximo nível (+1..+17) da arma,
        /// aproveitando todo o XP já acumulado pela arma (quanto mais XP de combate, menos Pó de Estrela exige).
        /// </summary>
        public static int GetCrystalDustCostToLevelUpWeapon(WeaponEnchantProgressState state, string weaponItemId)
        {
            var def = ItemCatalog.Get(weaponItemId);
            if (!IsWeaponOrShield(def)) return 0;

            int curLv = 0;
            int curXp = 0;
            if (state != null && state.Weapons != null)
            {
                for (int i = 0; i < state.Weapons.Count; i++)
                {
                    var w = state.Weapons[i];
                    if (w != null && string.Equals(w.WeaponItemId, weaponItemId, StringComparison.OrdinalIgnoreCase))
                    {
                        curLv = Math.Max(0, Math.Min(MaxEnhanceLevel, w.EnhanceLevel));
                        curXp = Math.Max(0, w.CurrentXp);
                        break;
                    }
                }
            }
            if (curLv >= MaxEnhanceLevel) return 0;

            var cost = GetUpgradeCost(weaponItemId, curLv);
            if (cost == null) return 0;

            int remainingXp = Math.Max(0, cost.XpRequired - curXp);
            int floorDust = Math.Max(1, cost.CrystalDustCost);
            if (remainingXp == 0)
                return floorDust;

            double tierMult = GetCrystalDustTierMultiplier(cost.Tier);
            int dustForRemainingXp = (int)Math.Ceiling((remainingXp / (double)WeaponXpPerCrystalDust) * tierMult);
            return Math.Max(floorDust, dustForRemainingXp);
        }

        public const float FervorBonusPerFail = 0.10f; // +10% de chance acumulada a cada falha consecutiva (até 100% garantido)

        /// <summary>Bônus acumulado de Fervor da Bigorna (+10% por falha consecutiva, teto 100%).</summary>
        public static float GetFervorBonusChance(int consecutiveFails)
            => Math.Min(1.0f, Math.Max(0, consecutiveFails) * FervorBonusPerFail);

        /// <summary>Probabilidade real de sucesso somando a taxa base da forja + bônus de Fervor acumulado (teto 100%).</summary>
        public static float GetEffectiveSuccessChance(float baseSuccessChance, int consecutiveFails)
            => Math.Min(1.0f, Math.Max(0f, baseSuccessChance) + GetFervorBonusChance(consecutiveFails));

        /// <summary>Calcula o valor efetivo de ATQ ou MAG de uma arma em um nível de encantamento (+0..+17).</summary>
        public static int ComputeEffectiveWeaponStat(int baseStat, int enhanceLevel)
        {
            if (baseStat <= 0) return 0;
            return (int)Math.Round(baseStat * GetDamageBonusMultiplier(enhanceLevel));
        }

        /// <summary>Desbloqueio visual/épico de Aura 3D liberado exatamente no marco informado (+2, +5, +8, +11).</summary>
        public static string GetAuraMilestoneUnlockedAtLevel(int enhanceLevel)
        {
            switch (enhanceLevel)
            {
                case 2: return "Aura Desperta 3D (Brilho Ciano na Lâmina)";
                case 5: return "Aura Vibrante 3D (Brilho Violeta + Faíscas)";
                case 8: return "Aura Transcendental 3D (Ouro + Anel Rúnico + Partículas)";
                case 11: return "Ascensão Mítica (+11 · Potência Máxima das 6 Runas)";
                default: return "";
            }
        }

        /// <summary>Rótulo curto e transparente de risco para exibir no Altar de Encantamento.</summary>
        public static string GetRiskSummaryLabel(BlacksmithUpgradeCost cost, int consecutiveFails, bool portuguese = true)
        {
            if (cost == null) return portuguese ? "NÍVEL MÁXIMO" : "MAX LEVEL";
            float effective = GetEffectiveSuccessChance(cost.SuccessChance, consecutiveFails);
            if (effective >= 0.9999f)
                return portuguese ? "100% GARANTIDO · SEM RISCO" : "100% GUARANTEED · NO RISK";
            if (cost.RegressionChance <= 0.0001f)
                return portuguese ? "NÍVEL PROTEGIDO · NÃO REGRIDE" : "LEVEL PROTECTED · NO DROP";
            return portuguese
                ? $"RISCO DE QUEDA: {cost.RegressionChance * 100f:0.#}% (→ +{cost.RegressionTargetLevel})"
                : $"DROP RISK: {cost.RegressionChance * 100f:0.#}% (→ +{cost.RegressionTargetLevel})";
        }

        /// <summary>
        /// Usa Pó de Estrela diretamente para subir 1 nível (+0 → +17) de qualquer arma/escudo,
        /// liberando Runas nos marcos (+2/+4/+6/+8/+10/+11) e elevando a Maestria compartilhada do tipo (`WeaponKind`).
        /// </summary>
        public static BlacksmithUpgradeResult LevelUpWeaponWithCrystalDust(
            WeaponEnchantProgressState state,
            ref int playerCrystalDust,
            string targetWeaponId)
        {
            return LevelUpWeaponWithCrystalDust(
                state, ref playerCrystalDust, targetWeaponId, UniqueWeaponScalingSystem.MaxCharacterLevel);
        }

        /// <summary>
        /// Usa Pó de Estrela diretamente para subir 1 nível (+0 → +17) de qualquer arma/escudo,
        /// escalando ATQ/MAG de Armas Únicas (Tier 6) conforme o nível atual do portador.
        /// </summary>
        public static BlacksmithUpgradeResult LevelUpWeaponWithCrystalDust(
            WeaponEnchantProgressState state,
            ref int playerCrystalDust,
            string targetWeaponId,
            int holderLevel)
        {
            if (state == null || string.IsNullOrWhiteSpace(targetWeaponId))
                return Fail("Selecione uma arma válida para evoluir com Pó de Estrela.");

            var targetDef = ItemCatalog.Get(targetWeaponId);
            if (!IsWeaponOrShield(targetDef))
                return Fail("Somente armas e escudos podem subir de nível com Pó de Estrela.");

            var rec = state.GetOrCreate(targetWeaponId);
            if (rec.EnhanceLevel >= MaxEnhanceLevel)
                return Fail($"{targetDef.Name} já atingiu o nível máximo (+{MaxEnhanceLevel})!");

            var cost = GetUpgradeCost(targetWeaponId, rec.EnhanceLevel);
            int dustCost = GetCrystalDustCostToLevelUpWeapon(state, targetWeaponId);
            if (dustCost <= 0 || cost == null)
                return Fail($"{targetDef.Name} já está no nível máximo (+{MaxEnhanceLevel})!");

            if (playerCrystalDust < dustCost)
                return Fail($"Pó de Estrela insuficiente ({playerCrystalDust:N0}/{dustCost:N0} Pó de Estrela) para evoluir {targetDef.Name} para +{cost.TargetLevel}.");

            WeaponKind kind = ResolveWeaponKind(targetDef);
            int prevMasteryLv = state.GetTypeMasteryLevel(kind);
            int xpAwarded = Math.Max(0, cost.XpRequired - rec.CurrentXp);
            int prevLv = rec.EnhanceLevel;

            playerCrystalDust -= dustCost;
            rec.EnhanceLevel = cost.TargetLevel;
            rec.CurrentXp = 0;
            rec.ConsecutiveFails = 0;
            rec.TotalAttempts++;
            rec.TotalSuccesses++;

            AddSymbolicTypeMasteryXp(state, kind, Math.Max(1, xpAwarded), rec.EnhanceLevel);
            int newMasteryLv = state.GetTypeMasteryLevel(kind);

            int baseAtk = UniqueWeaponScalingSystem.ScaleIntBonus(targetDef, targetDef.BonusAtk, holderLevel);
            int baseMag = UniqueWeaponScalingSystem.ScaleIntBonus(targetDef, targetDef.BonusMag, holderLevel);
            int runes = GetUnlockedRuneSlotsForEnhanceLevel(rec.EnhanceLevel);
            string auraLabel = GetAuraMilestoneUnlockedAtLevel(rec.EnhanceLevel);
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
                UnlockedRuneSlotIndex = cost.UnlocksRuneSlotIndex,
                UnlockedAuraLabel = auraLabel,
                PreviousDamageBonusPct = GetDamageBonusMultiplier(prevLv) - 1.0f,
                NewDamageBonusPct = GetDamageBonusMultiplier(rec.EnhanceLevel) - 1.0f,
                PreviousEffectiveAtk = ComputeEffectiveWeaponStat(baseAtk, prevLv),
                NewEffectiveAtk = ComputeEffectiveWeaponStat(baseAtk, rec.EnhanceLevel),
                PreviousEffectiveMag = ComputeEffectiveWeaponStat(baseMag, prevLv),
                NewEffectiveMag = ComputeEffectiveWeaponStat(baseMag, rec.EnhanceLevel),
                PreviousTypeMasteryLevel = prevMasteryLv,
                NewTypeMasteryLevel = newMasteryLv,
                AppliedSuccessChance = 1.0f,
                NextFervorBonusPct = 0f,
                CrystalDustSpent = dustCost,
                Message = $"✦ EVOLUÇÃO COM PÓ DE ESTRELA! {targetDef.Name} subiu para +{rec.EnhanceLevel} (-{dustCost:N0} Pó de Estrela)!{runeTag}"
            };
        }

        /// <summary>
        /// Infunde uma quantidade específica de Pó de Estrela como XP na arma:
        /// - De +0 até +3 (<see cref="MaxCombatAutoEnhanceLevel"/>), encher a barra promove automaticamente a arma;
        /// - A partir de +3 (+4..+17), apenas preenche <c>CurrentXp</c> até 100% do próximo degrau (exigindo a
        ///   Forja do Anão ou a evolução direta completa em <see cref="LevelUpWeaponWithCrystalDust"/>) e sincroniza
        ///   a Maestria compartilhada do tipo (`WeaponKind`).
        /// </summary>
        public static BlacksmithUpgradeResult InfuseCrystalDustWeaponXp(
            WeaponEnchantProgressState state,
            ref int playerCrystalDust,
            string targetWeaponId,
            int dustAmount)
        {
            if (state == null || string.IsNullOrWhiteSpace(targetWeaponId) || dustAmount <= 0)
                return Fail("Quantidade inválida de Pó de Estrela para infusão.");

            var targetDef = ItemCatalog.Get(targetWeaponId);
            if (!IsWeaponOrShield(targetDef))
                return Fail("Somente armas e escudos podem receber Pó de Estrela.");

            var rec = state.GetOrCreate(targetWeaponId);
            if (rec.EnhanceLevel >= MaxEnhanceLevel)
                return Fail($"{targetDef.Name} já atingiu o nível máximo (+{MaxEnhanceLevel})!");

            if (rec.EnhanceLevel >= MaxCombatAutoEnhanceLevel)
            {
                int capReq = GetRequiredXpForTargetLevel(rec.EnhanceLevel + 1);
                if (capReq > 0 && rec.CurrentXp >= capReq)
                {
                    return Fail(
                        $"{targetDef.Name} (+{rec.EnhanceLevel}) já está com XP em 100% ({capReq:N0}/{capReq:N0}). " +
                        $"Para evoluir de +{rec.EnhanceLevel} para +{rec.EnhanceLevel + 1} (+4..+{MaxEnhanceLevel}), use a Forja do Anão ou a evolução direta com Pó de Estrela.");
                }
            }

            if (playerCrystalDust < dustAmount)
                return Fail($"Pó de Estrela insuficiente ({playerCrystalDust:N0}/{dustAmount:N0} Pó de Estrela).");

            int tier = Math.Max(1, Math.Min(6, (int)targetDef.RarityTier));
            double tierMult = GetCrystalDustTierMultiplier(tier);
            double xpGainRaw = Math.Round(((double)dustAmount * WeaponXpPerCrystalDust) / tierMult);
            long xpGainLong = xpGainRaw < 1.0 ? 1L : (xpGainRaw >= int.MaxValue ? (long)int.MaxValue : (long)xpGainRaw);
            int xpGain = (int)xpGainLong;

            int prevLv = rec.EnhanceLevel;
            playerCrystalDust -= dustAmount;
            long curXp = Math.Max(0L, (long)rec.CurrentXp) + xpGainLong;
            rec.TotalAttempts++;

            while (rec.EnhanceLevel < MaxCombatAutoEnhanceLevel)
            {
                int req = GetRequiredXpForTargetLevel(rec.EnhanceLevel + 1);
                if (req <= 0 || curXp < req) break;
                curXp -= req;
                rec.EnhanceLevel++;
                rec.TotalSuccesses++;
            }

            if (rec.EnhanceLevel >= MaxEnhanceLevel)
            {
                rec.CurrentXp = 0;
            }
            else if (rec.EnhanceLevel >= MaxCombatAutoEnhanceLevel)
            {
                int capReq = GetRequiredXpForTargetLevel(rec.EnhanceLevel + 1);
                rec.CurrentXp = capReq > 0
                    ? (int)Math.Min((long)capReq, curXp)
                    : (int)Math.Min((long)int.MaxValue, curXp);
            }
            else
            {
                rec.CurrentXp = (int)Math.Min((long)int.MaxValue, curXp);
            }

            AddSymbolicTypeMasteryXp(state, ResolveWeaponKind(targetDef), xpGainLong, rec.EnhanceLevel);

            bool leveledUp = rec.EnhanceLevel > prevLv;
            int nextReq = rec.EnhanceLevel < MaxEnhanceLevel ? GetRequiredXpForTargetLevel(rec.EnhanceLevel + 1) : 0;
            int runes = GetUnlockedRuneSlotsForEnhanceLevel(rec.EnhanceLevel);

            return new BlacksmithUpgradeResult
            {
                Ok = true,
                Outcome = leveledUp ? BlacksmithUpgradeOutcomeKind.SuccessLevelUp : BlacksmithUpgradeOutcomeKind.FedXpOnly,
                PreviousLevel = prevLv,
                NewLevel = rec.EnhanceLevel,
                CurrentXp = rec.CurrentXp,
                XpRequiredForNext = nextReq,
                UnlockedRuneSlots = runes,
                CrystalDustSpent = dustAmount,
                Message = leveledUp
                    ? $"✦ PÓ DE ESTRELA ABSORVIDO! {targetDef.Name} subiu de +{prevLv} para +{rec.EnhanceLevel} (+{xpGain:N0} XP · -{dustAmount:N0} Pó de Estrela)!"
                    : $"+{xpGain:N0} XP infundido em {targetDef.Name} (-{dustAmount:N0} Pó de Estrela · {rec.CurrentXp:N0}/{nextReq:N0} XP)."
            };
        }

        /// <summary>
        /// Alimenta XP simbólico (bem reduzido) na arma sacrificando arma(s) secundária(s) da MESMA TIER (da bolsa).
        /// Mantido para compatibilidade de testes/API; a forja principal agora exige apenas os itens necessários e probabilidade.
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
            if (!IsWeaponOrShield(targetDef))
                return Fail("Selecione uma arma ou escudo válido para evoluir.");

            if (!IsWeaponOrShield(sacDef))
                return Fail("Somente armas/escudos secundários podem ser sacrificados como XP.");

            if (HistoricalItemRules.IsProtected(sacDef)
                || HistoricalItemRules.IsProtected(sacrificeWeaponId)
                || sacDef.IsStoryBound
                || sacDef.IsSellProtected
                || sacDef.IsBossUnique
                || BossUniqueItemRules.IsBossExclusive(sacDef)
                || BossUniqueItemRules.IsBossExclusive(sacrificeWeaponId)
                || UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(sacDef))
                return Fail("Este item histórico/único não pode ser sacrificado.");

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

            long xpGainedLong = (long)GetSacrificeXpForTier(targetTier) * quantity;
            int xpGained = xpGainedLong > int.MaxValue ? int.MaxValue : (int)xpGainedLong;
            long newCurXp = Math.Max(0L, (long)rec.CurrentXp) + xpGainedLong;
            rec.CurrentXp = (int)Math.Min((long)cost.XpRequired, newCurXp);
            AddSymbolicTypeMasteryXp(state, ResolveWeaponKind(targetDef), xpGainedLong, rec.EnhanceLevel);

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
                    ? $"+{xpGained:N0} XP (Sacrifício leve)! Barra cheia ({rec.CurrentXp:N0}/{cost.XpRequired:N0}) — pronta para forjar +{cost.TargetLevel}!"
                    : $"+{xpGained:N0} XP (Sacrifício leve) absorvido ({rec.CurrentXp:N0}/{cost.XpRequired:N0})."
            };
        }

        /// <summary>
        /// Sobrecarga legada sem saldo explícito de Pó de Estrela (mantida para compatibilidade de testes antigos).
        /// Prefira a sobrecarga com <c>ref int playerCrystalDust</c> para consumir Pó de Estrela real.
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
            int fallbackDust = int.MaxValue;
            return AttemptEnhanceLevelUp(
                state, inventory, ref playerMetals, ref playerMinerals, ref fallbackDust,
                targetWeaponId, rng, forcedSuccessRoll, forcedRegressionRoll);
        }

        /// <summary>
        /// Encantamento AAA simplificado (+0 → +17):
        /// - Exige APENAS os 4 itens necessários (Pó de Estrela, SOB, Metais e Minerais) — ZERO bloqueio de XP!
        /// - Aplica a Probabilidade de Sucesso + Bônus de Fervor da Bigorna (+10% por falha consecutiva até 100% garantido).
        /// - Ao ter sucesso, devolve todos os ganhos exatos (ATQ, MAG, % de Dano, Runa liberada, Aura 3D e Maestria).
        /// </summary>
        public static BlacksmithUpgradeResult AttemptEnhanceLevelUp(
            WeaponEnchantProgressState state,
            InventorySystem inventory,
            ref int playerMetals,
            ref int playerMinerals,
            ref int playerCrystalDust,
            string targetWeaponId,
            Random rng,
            double? forcedSuccessRoll = null,
            double? forcedRegressionRoll = null)
        {
            return AttemptEnhanceLevelUp(
                state, inventory, ref playerMetals, ref playerMinerals, ref playerCrystalDust,
                targetWeaponId, rng, forcedSuccessRoll, forcedRegressionRoll,
                UniqueWeaponScalingSystem.MaxCharacterLevel);
        }

        /// <summary>
        /// Encantamento AAA simplificado (+0 → +17), escalando ATQ/MAG de Armas Únicas (Tier 6)
        /// conforme o nível atual do portador (<paramref name="holderLevel"/>).
        /// </summary>
        public static BlacksmithUpgradeResult AttemptEnhanceLevelUp(
            WeaponEnchantProgressState state,
            InventorySystem inventory,
            ref int playerMetals,
            ref int playerMinerals,
            ref int playerCrystalDust,
            string targetWeaponId,
            Random rng,
            double? forcedSuccessRoll,
            double? forcedRegressionRoll,
            int holderLevel)
        {
            if (state == null || inventory == null)
                return Fail("Estado do Ferreiro ou inventário inválido.");

            var targetDef = ItemCatalog.Get(targetWeaponId);
            if (!IsWeaponOrShield(targetDef))
                return Fail("Somente armas e escudos podem ser encantados na Forja.");

            var rec = state.GetOrCreate(targetWeaponId);
            if (rec.EnhanceLevel >= MaxEnhanceLevel)
                return Fail($"{targetDef.Name} já está no nível máximo (+{MaxEnhanceLevel})!");

            var cost = GetUpgradeCost(targetWeaponId, rec.EnhanceLevel);
            if (cost == null)
                return Fail($"{targetDef.Name} já está no nível máximo (+{MaxEnhanceLevel})!");

            int baseAtk = UniqueWeaponScalingSystem.ScaleIntBonus(targetDef, targetDef.BonusAtk, holderLevel);
            int baseMag = UniqueWeaponScalingSystem.ScaleIntBonus(targetDef, targetDef.BonusMag, holderLevel);

            if (playerCrystalDust < cost.CrystalDustCost)
                return Fail($"Pó de Estrela insuficiente ({playerCrystalDust:N0}/{cost.CrystalDustCost:N0} necessários para +{cost.TargetLevel}).");
            if (inventory.Gold < cost.SovereignCost)
                return Fail($"SOB insuficientes ({inventory.Gold:N0}/{cost.SovereignCost:N0} necessários para +{cost.TargetLevel}).");
            if (playerMetals < cost.MetalCost)
                return Fail($"Metais insuficientes ({playerMetals:N0}/{cost.MetalCost:N0} necessários). Desmonte equipamentos ou minere!");
            if (playerMinerals < cost.MineralCost)
                return Fail($"Minerais insuficientes ({playerMinerals:N0}/{cost.MineralCost:N0} necessários). Desmonte equipamentos ou minere!");

            // Consome apenas os 4 itens necessários (preserva qualquer XP de Maestria em combate!)
            playerCrystalDust -= cost.CrystalDustCost;
            inventory.Gold -= cost.SovereignCost;
            playerMetals -= cost.MetalCost;
            playerMinerals -= cost.MineralCost;
            rec.TotalAttempts++;

            WeaponKind kind = ResolveWeaponKind(targetDef);
            int prevMasteryLv = state.GetTypeMasteryLevel(kind);
            int prevLv = rec.EnhanceLevel;
            float effectiveChance = GetEffectiveSuccessChance(cost.SuccessChance, rec.ConsecutiveFails);

            var safeRng = rng ?? new Random();
            double rollSuccess = forcedSuccessRoll ?? safeRng.NextDouble();

            if (rollSuccess < effectiveChance)
            {
                rec.EnhanceLevel = cost.TargetLevel;
                rec.CurrentXp = 0;
                rec.ConsecutiveFails = 0;
                rec.TotalSuccesses++;
                AddSymbolicTypeMasteryXp(state, kind, 0, rec.EnhanceLevel);
                int newMasteryLv = state.GetTypeMasteryLevel(kind);

                int runes = GetUnlockedRuneSlotsForEnhanceLevel(rec.EnhanceLevel);
                string auraLabel = GetAuraMilestoneUnlockedAtLevel(rec.EnhanceLevel);
                string runeTag = cost.UnlocksRuneSlotIndex > 0 ? $" ★ {cost.UnlocksRuneSlotIndex}ª RUNA LIBERADA!" : "";

                return new BlacksmithUpgradeResult
                {
                    Ok = true,
                    Outcome = BlacksmithUpgradeOutcomeKind.SuccessLevelUp,
                    PreviousLevel = prevLv,
                    NewLevel = rec.EnhanceLevel,
                    CurrentXp = rec.CurrentXp,
                    XpRequiredForNext = GetUpgradeCost(targetWeaponId, rec.EnhanceLevel)?.XpRequired ?? 0,
                    UnlockedRuneSlots = runes,
                    UnlockedRuneSlotIndex = cost.UnlocksRuneSlotIndex,
                    UnlockedAuraLabel = auraLabel,
                    PreviousDamageBonusPct = GetDamageBonusMultiplier(prevLv) - 1.0f,
                    NewDamageBonusPct = GetDamageBonusMultiplier(rec.EnhanceLevel) - 1.0f,
                    PreviousEffectiveAtk = ComputeEffectiveWeaponStat(baseAtk, prevLv),
                    NewEffectiveAtk = ComputeEffectiveWeaponStat(baseAtk, rec.EnhanceLevel),
                    PreviousEffectiveMag = ComputeEffectiveWeaponStat(baseMag, prevLv),
                    NewEffectiveMag = ComputeEffectiveWeaponStat(baseMag, rec.EnhanceLevel),
                    PreviousTypeMasteryLevel = prevMasteryLv,
                    NewTypeMasteryLevel = newMasteryLv,
                    AppliedSuccessChance = effectiveChance,
                    NextFervorBonusPct = 0f,
                    SovereignsSpent = cost.SovereignCost,
                    MetalsSpent = cost.MetalCost,
                    MineralsSpent = cost.MineralCost,
                    CrystalDustSpent = cost.CrystalDustCost,
                    Message = $"✦ SUCESSO! {targetDef.Name} encantada para +{rec.EnhanceLevel}!{runeTag}"
                };
            }

            // Falhou na rolagem -> acumula +10% de Fervor da Bigorna para a próxima tentativa!
            rec.ConsecutiveFails++;
            float nextFervor = GetFervorBonusChance(rec.ConsecutiveFails);
            float nextChancePct = GetEffectiveSuccessChance(cost.SuccessChance, rec.ConsecutiveFails) * 100f;

            // Verifica chance de regressão somente nos níveis avançados (+7..+17)
            double rollReg = forcedRegressionRoll ?? safeRng.NextDouble();
            if (cost.RegressionChance > 0f && rollReg < cost.RegressionChance)
            {
                rec.EnhanceLevel = Math.Max(0, cost.RegressionTargetLevel);
                int regNextReq = GetRequiredXpForTargetLevel(rec.EnhanceLevel + 1);
                if (regNextReq > 0 && rec.CurrentXp > regNextReq)
                    rec.CurrentXp = regNextReq;
                rec.TotalRegressions++;
                return new BlacksmithUpgradeResult
                {
                    Ok = false,
                    Outcome = BlacksmithUpgradeOutcomeKind.FailedRegressed,
                    PreviousLevel = prevLv,
                    NewLevel = rec.EnhanceLevel,
                    CurrentXp = rec.CurrentXp,
                    XpRequiredForNext = GetUpgradeCost(targetWeaponId, rec.EnhanceLevel)?.XpRequired ?? 0,
                    UnlockedRuneSlots = GetUnlockedRuneSlotsForEnhanceLevel(rec.EnhanceLevel),
                    PreviousDamageBonusPct = GetDamageBonusMultiplier(prevLv) - 1.0f,
                    NewDamageBonusPct = GetDamageBonusMultiplier(rec.EnhanceLevel) - 1.0f,
                    PreviousEffectiveAtk = ComputeEffectiveWeaponStat(baseAtk, prevLv),
                    NewEffectiveAtk = ComputeEffectiveWeaponStat(baseAtk, rec.EnhanceLevel),
                    PreviousEffectiveMag = ComputeEffectiveWeaponStat(baseMag, prevLv),
                    NewEffectiveMag = ComputeEffectiveWeaponStat(baseMag, rec.EnhanceLevel),
                    PreviousTypeMasteryLevel = prevMasteryLv,
                    NewTypeMasteryLevel = prevMasteryLv,
                    AppliedSuccessChance = effectiveChance,
                    NextFervorBonusPct = nextFervor,
                    SovereignsSpent = cost.SovereignCost,
                    MetalsSpent = cost.MetalCost,
                    MineralsSpent = cost.MineralCost,
                    CrystalDustSpent = cost.CrystalDustCost,
                    Message = $"Falha crítica! {targetDef.Name} recuou de +{prevLv} para +{rec.EnhanceLevel}. Fervor acumulado: +{nextFervor * 100f:0}% de chance na próxima tentativa!"
                };
            }

            return new BlacksmithUpgradeResult
            {
                Ok = false,
                Outcome = BlacksmithUpgradeOutcomeKind.FailedNoDrop,
                PreviousLevel = prevLv,
                NewLevel = rec.EnhanceLevel,
                CurrentXp = rec.CurrentXp,
                XpRequiredForNext = cost.XpRequired,
                UnlockedRuneSlots = GetUnlockedRuneSlotsForEnhanceLevel(rec.EnhanceLevel),
                PreviousDamageBonusPct = GetDamageBonusMultiplier(prevLv) - 1.0f,
                NewDamageBonusPct = GetDamageBonusMultiplier(rec.EnhanceLevel) - 1.0f,
                PreviousEffectiveAtk = ComputeEffectiveWeaponStat(baseAtk, prevLv),
                NewEffectiveAtk = ComputeEffectiveWeaponStat(baseAtk, rec.EnhanceLevel),
                PreviousEffectiveMag = ComputeEffectiveWeaponStat(baseMag, prevLv),
                NewEffectiveMag = ComputeEffectiveWeaponStat(baseMag, rec.EnhanceLevel),
                PreviousTypeMasteryLevel = prevMasteryLv,
                NewTypeMasteryLevel = prevMasteryLv,
                AppliedSuccessChance = effectiveChance,
                NextFervorBonusPct = nextFervor,
                SovereignsSpent = cost.SovereignCost,
                MetalsSpent = cost.MetalCost,
                MineralsSpent = cost.MineralCost,
                CrystalDustSpent = cost.CrystalDustCost,
                Message = $"A forja de +{cost.TargetLevel} falhou ({effectiveChance * 100f:0.#}%), mas {targetDef.Name} manteve +{rec.EnhanceLevel}. Bônus de Fervor ativado: próxima tentativa com {nextChancePct:0.#}% de chance!"
            };
        }

        private static bool IsDismantleBlocked(string itemId, ItemDefinition def, out string reason)
        {
            if (def == null || def.Category != ItemCategory.Equipment)
            {
                reason = "Este item não pode ser desmontado no Ferreiro.";
                return true;
            }
            if (def.EquipSlot == EquipmentSlot.Backpack)
            {
                reason = "Mochilas não podem ser desmontadas no Ferreiro.";
                return true;
            }
            string name = def.Name ?? itemId ?? def.Id;
            if (HistoricalItemRules.IsPet(def))
            {
                reason = $"{name} é um Pet companheiro e não pode ser desmontado.";
                return true;
            }
            if (def.IsStoryBound || HistoricalItemRules.IsHistorical(def))
            {
                reason = $"{name} é um item histórico e não pode ser desmontado.";
                return true;
            }
            if (UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(def))
            {
                reason = $"{name} é uma Arma Única de Herói e não pode ser desmontada.";
                return true;
            }
            if (def.IsSellProtected || HistoricalItemRules.IsProtected(def) || HistoricalItemRules.IsProtected(itemId))
            {
                reason = $"{name} é um item protegido e não pode ser desmontado.";
                return true;
            }
            if (def.IsBossUnique || BossUniqueItemRules.IsBossExclusive(def) || BossUniqueItemRules.IsBossExclusive(itemId))
            {
                reason = $"{name} é um item Único de Chefe e não pode ser desmontado.";
                return true;
            }
            reason = null;
            return false;
        }

        /// <summary>Calcula taxa em Soberanos (3x/Tier) e retorno em Metais + Minerais para desmontar 1 equipamento.</summary>
        public static BlacksmithDismantlePreview GetDismantlePreview(string itemId)
        {
            var def = ItemCatalog.Get(itemId);
            if (IsDismantleBlocked(itemId, def, out _))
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
            if (inventory == null)
            {
                result = null;
                message = "Este item não pode ser desmontado no Ferreiro.";
                return false;
            }
            var def = ItemCatalog.Get(itemId);
            if (IsDismantleBlocked(itemId, def, out string blockReason))
            {
                result = null;
                message = blockReason;
                return false;
            }
            result = GetDismantlePreview(itemId);
            if (result == null)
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
                message = $"SOB insuficientes para desmontagem ({result.SovereignFee:N0} SOB necessários).";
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
            message = $"Desmontou {def.Name ?? itemId} (T{result.Tier}) por {result.SovereignFee:N0} SOB → +{result.MetalsYield:N0} Metais e +{result.MineralsYield:N0} Minerais!";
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
