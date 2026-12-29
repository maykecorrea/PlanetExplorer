using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Receita oficial da Forja Espacial para fabricar um módulo exclusivo da Nave-Mãe
    /// usando Metais (<c>res_metals</c>), Minerais (<c>res_minerals</c>)
    /// e Soberanos (<c>InventorySystem.Gold</c>).
    /// Módulos Raros, Épicos e Lendários exigem desbloqueio permanente via Blueprint (<c>bp_ship_*</c>).
    /// </summary>
    [Serializable]
    public sealed class ShipForgeRecipe
    {
        public string ItemId;
        public MothershipSlotType Slot;
        public EquipmentRarityTier Rarity;
        public int Tier; // 1..4
        public int MetalsCost;
        public int MineralsCost;
        public int OrganicCost;
        public int SovereignsCost;
        public bool RequiresBlueprint;
        public string BlueprintItemId;
        public string DropSourcePt;
        public string DropSourceEn;
        public int RecycleMetals;
        public int RecycleMinerals;
        public int RecycleOrganic;
        public int RecycleSovereigns;
    }

    public struct ShipForgeMaterialSnapshot
    {
        public int HaveMetals;
        public int HaveMinerals;
        public int HaveOrganic;
        public int HaveSovereigns;
    }

    public struct ShipForgeActionResult
    {
        public bool Ok;
        public string Message;
        public string CraftedItemId;
        public string UnlockedBlueprintId;
        public bool AutoEquipped;
        public int RecycledMetals;
        public int RecycledMinerals;
        public int RecycledOrganic;
        public int RecycledSovereigns;
        public int RecycledCount;
    }

    public struct ShipForgeMaterialShortfall
    {
        public int MissingMetals;
        public int MissingMinerals;
        public int MissingOrganic;
        public int MissingSovereigns;

        public bool HasAll => MissingMetals <= 0 && MissingMinerals <= 0 && MissingSovereigns <= 0;

        public string FormatMissingSummary(bool english)
        {
            if (HasAll) return "";
            var parts = new List<string>(3);
            if (MissingMetals > 0) parts.Add(english ? $"{MissingMetals:N0} Metals" : $"{MissingMetals:N0} Metais");
            if (MissingMinerals > 0) parts.Add(english ? $"{MissingMinerals:N0} Minerals" : $"{MissingMinerals:N0} Minerais");
            if (MissingSovereigns > 0) parts.Add($"{MissingSovereigns:N0} SOB");
            return string.Join(" · ", parts);
        }
    }

    public struct ShipForgeSmeltYield
    {
        public bool Valid;
        public int Metals;
        public int Minerals;
        public int Organic;
        public int Sovereigns;
    }

    public struct ShipForgeUpgradeDelta
    {
        public bool Valid;
        public MothershipSlotType Slot;
        public string EquippedItemId;
        public bool IsSlotEmpty;
        public bool IsSameAsEquipped;
        public int CurrentCombatPower;
        public int ProjectedCombatPower;
        public int CombatPowerDelta;
        public float AttackDelta;
        public float DefenseDelta;
        public float MaxHullDelta;
        public float MaxShieldDelta;
        public float CruiseSpeedDelta;
        public float HullRegenDelta;
        public float EnergyRegenDelta;
        public float MaxEnergyDelta;
        public float CritPercentDelta;

        public bool IsUpgrade => Valid && !IsSameAsEquipped && CombatPowerDelta > 0;
    }

    /// <summary>
    /// Regras puras (zero UnityEngine) de drop de Blueprints de Nave (<c>bp_ship_*</c>)
    /// tanto de monstros/chefes de planeta quanto de naves inimigas em órbita no Espaço 3D.
    /// </summary>
    public static class ShipBlueprintDropRules
    {
        /// <summary>
        /// Escala global de drop de Blueprints (-59% exato: 1f - 0.59f = 0.41f),
        /// aplicada sobre as chances base/teto já com Sorte em monstros terrestres e naves orbitais.
        /// Monstros Espaciais multiplicam SpaceMonsterCatalog.BlueprintDropChance x RollOrbitalShipBlueprintDrop,
        /// portanto manter SpaceMonsterCatalog.cs intacto aplica -59% exato também a eles (evitando -83.2%).
        /// </summary>
        public const float BlueprintDropRateScale = 0.41f;

        public const int MinSoldierLevelForBlueprint = 3;
        public const float SoldierBaseChance = 0.028f;      // 2.8% pré-escala (1.15% efetivo) no Nv.3
        public const float SoldierPerLevelChance = 0.0022f; // cresce com o nível até o teto
        public const float SoldierMaxBaseChance = 0.085f;   // 8.5% pré-escala (3.49% efetivo) no Nv.29+
        public const float GeneralBaseChance = 0.22f;       // 22% pré-escala (9.02% efetivo) em Generais/Elites
        public const float BossBaseChance = 0.52f;          // 52% pré-escala (21.32% efetivo) em Chefes Únicos

        public const float OrbitalScoutChance = 0.08f;      // 8% pré-escala (3.28% efetivo) em caças orbitais
        public const float OrbitalEliteChance = 0.24f;      // 24% pré-escala (9.84% efetivo) em cruzadores com escudo
        public const float OrbitalBossChance = 0.68f;       // 68% pré-escala (27.88% efetivo) em dreadnoughts chefes

        private static readonly string[] RareBlueprints =
        {
            "bp_ship_wpn_heavy_torpedo",
            "bp_ship_arm_deflector_hull"
        };

        private static readonly string[] EpicBlueprints =
        {
            "bp_ship_wpn_rail_missiles",
            "bp_ship_mod_marshal_radar",
            "bp_ship_ai_aether_core_v2"
        };

        private static readonly string[] LegendaryBlueprints =
        {
            "bp_ship_wpn_nova_plasma_cannon",
            "bp_ship_shield_aegis_prism",
            "bp_ship_warp_tachyon_core",
            "bp_ship_ai_sovereign_singularity"
        };

        public static IReadOnlyList<string> GetRareBlueprints() => RareBlueprints;
        public static IReadOnlyList<string> GetEpicBlueprints() => EpicBlueprints;
        public static IReadOnlyList<string> GetLegendaryBlueprints() => LegendaryBlueprints;

        /// <summary>Chance efetiva (0..1) de um monstro terrestre dropar 1 Blueprint de Nave (escala global -59%).</summary>
        public static float ComputeMonsterBlueprintDropChance(int monsterLevel, MonsterCombatRank rank, float luckMultiplier = 1f)
        {
            float luck = Math.Max(0.5f, Math.Min(2.5f, float.IsNaN(luckMultiplier) || float.IsInfinity(luckMultiplier) ? 1f : luckMultiplier));
            if (rank == MonsterCombatRank.UniqueBoss)
                return Math.Min(0.92f, BossBaseChance * luck) * BlueprintDropRateScale;
            if (rank == MonsterCombatRank.General)
                return Math.Min(0.55f, GeneralBaseChance * luck) * BlueprintDropRateScale;
            if (monsterLevel < MinSoldierLevelForBlueprint)
                return 0f;
            float baseC = Math.Min(SoldierMaxBaseChance, SoldierBaseChance + (monsterLevel - MinSoldierLevelForBlueprint) * SoldierPerLevelChance);
            return Math.Min(0.18f, baseC * luck) * BlueprintDropRateScale;
        }

        /// <summary>
        /// Chance efetiva (0..1) de uma nave inimiga em órbita dropar 1 Blueprint de Nave (escala global -59%).
        /// Monstros Espaciais multiplicam SpaceMonsterCatalog.BlueprintDropChance x RollOrbitalShipBlueprintDrop,
        /// então SpaceMonsterCatalog.cs permanece inalterado para manter -59% exato (sem dupla redução de -83.2%).
        /// </summary>
        public static float ComputeOrbitalShipBlueprintDropChance(bool isBoss, bool isElite, float luckMultiplier = 1f)
        {
            float luck = Math.Max(0.5f, Math.Min(2.5f, float.IsNaN(luckMultiplier) || float.IsInfinity(luckMultiplier) ? 1f : luckMultiplier));
            float baseC = isBoss ? OrbitalBossChance : (isElite ? OrbitalEliteChance : OrbitalScoutChance);
            return Math.Min(0.95f, baseC * luck) * BlueprintDropRateScale;
        }

        /// <summary>
        /// Rola o drop de 1 Blueprint de Nave ao abater um monstro/chefe de planeta.
        /// Retorna <c>null</c> quando não cai blueprint.
        /// </summary>
        public static RolledDropResult RollMonsterBlueprintDrop(
            int monsterLevel,
            MonsterCombatRank rank,
            Random rng,
            float luckMultiplier = 1f)
        {
            float chance = ComputeMonsterBlueprintDropChance(monsterLevel, rank, luckMultiplier);
            if (chance <= 0f) return null;

            Random safeRng = rng ?? new Random();
            if (safeRng.NextDouble() >= chance) return null;

            string bpId = PickBlueprintByDifficulty(monsterLevel, rank, safeRng);
            if (string.IsNullOrEmpty(bpId)) return null;

            var def = ItemCatalog.Get(bpId);
            return new RolledDropResult
            {
                ItemId = bpId,
                Quantity = 1,
                RarityTier = def != null ? def.RarityTier : EquipmentRarityTier.Rare
            };
        }

        /// <summary>
        /// Rola o drop de 1 Blueprint de Nave ao destruir uma nave inimiga em órbita no Espaço 3D.
        /// Retorna <c>null</c> quando não cai blueprint.
        /// </summary>
        public static RolledDropResult RollOrbitalShipBlueprintDrop(
            bool isBoss,
            bool isElite,
            int planetDangerTier,
            Random rng,
            float luckMultiplier = 1f)
        {
            float chance = ComputeOrbitalShipBlueprintDropChance(isBoss, isElite, luckMultiplier);
            if (chance <= 0f) return null;

            Random safeRng = rng ?? new Random();
            if (safeRng.NextDouble() >= chance) return null;

            MonsterCombatRank equivRank = isBoss
                ? MonsterCombatRank.UniqueBoss
                : (isElite ? MonsterCombatRank.General : MonsterCombatRank.Soldier);
            int equivLevel = Math.Max(4, planetDangerTier * 8 + (isBoss ? 18 : (isElite ? 8 : 2)));
            string bpId = PickBlueprintByDifficulty(equivLevel, equivRank, safeRng);
            if (string.IsNullOrEmpty(bpId)) return null;

            var def = ItemCatalog.Get(bpId);
            return new RolledDropResult
            {
                ItemId = bpId,
                Quantity = 1,
                RarityTier = def != null ? def.RarityTier : EquipmentRarityTier.Rare
            };
        }

        private static string PickBlueprintByDifficulty(int level, MonsterCombatRank rank, Random r)
        {
            double roll = r.NextDouble();

            if (rank == MonsterCombatRank.UniqueBoss)
            {
                // Chefes: alto peso de Épico e Lendário (com Lendário crescente no nível 8+)
                double legChance = level >= 12 ? 0.50 : 0.28;
                double epicChance = 0.42;
                if (roll < legChance) return LegendaryBlueprints[r.Next(LegendaryBlueprints.Length)];
                if (roll < legChance + epicChance) return EpicBlueprints[r.Next(EpicBlueprints.Length)];
                return RareBlueprints[r.Next(RareBlueprints.Length)];
            }

            if (rank == MonsterCombatRank.General)
            {
                double legChance = level >= 15 ? 0.25 : (level >= 8 ? 0.12 : 0.04);
                double epicChance = level >= 8 ? 0.48 : 0.35;
                if (roll < legChance) return LegendaryBlueprints[r.Next(LegendaryBlueprints.Length)];
                if (roll < legChance + epicChance) return EpicBlueprints[r.Next(EpicBlueprints.Length)];
                return RareBlueprints[r.Next(RareBlueprints.Length)];
            }

            // Soldado comum: Nv.3-9 Raro; Nv.10-24 Raro/Épico; Nv.25+ Épico/Lendário
            if (level < 10)
                return RareBlueprints[r.Next(RareBlueprints.Length)];
            if (level < 25)
                return roll < 0.55
                    ? RareBlueprints[r.Next(RareBlueprints.Length)]
                    : EpicBlueprints[r.Next(EpicBlueprints.Length)];

            return roll < 0.62
                ? EpicBlueprints[r.Next(EpicBlueprints.Length)]
                : LegendaryBlueprints[r.Next(LegendaryBlueprints.Length)];
        }
    }

    /// <summary>
    /// Motor puro (zero UnityEngine) da **Forja Espacial do Hangar 360°**:
    /// - Catálogo das 13 receitas de módulos da Nave-Mãe (4 básicos liberados + 9 avançados trancados por Blueprint).
    /// - Desbloqueio permanente de Blueprints (<c>bp_ship_*</c>) salvos em <see cref="HangarFleetManager.UnlockedShipBlueprintIds"/>.
    /// - Reciclagem de Blueprints duplicados em Metais, Minerais e Soberanos.
    /// - Fabricação real consumindo Metais, Minerais e Soberanos.
    /// </summary>
    public static class ShipForgeBlueprintSystem
    {
        public const string BlueprintIconRarePath = "Textures/UI/ShipForge/icon_blueprint_rare";
        public const string BlueprintIconEpicPath = "Textures/UI/ShipForge/icon_blueprint_epic";
        public const string BlueprintIconLegendaryPath = "Textures/UI/ShipForge/icon_blueprint_legendary";

        private static readonly ShipForgeRecipe[] AllRecipes =
        {
            // ==================== ARMAS (4) ====================
            new ShipForgeRecipe
            {
                ItemId = "ship_wpn_twin_laser",
                Slot = MothershipSlotType.Weapon,
                Rarity = EquipmentRarityTier.Normal,
                Tier = 1,
                MetalsCost = 6, MineralsCost = 4, OrganicCost = 0, SovereignsCost = 120,
                RequiresBlueprint = false,
                BlueprintItemId = "",
                DropSourcePt = "Projeto padrão da frota (liberado).",
                DropSourceEn = "Standard fleet schematic (unlocked)."
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_wpn_heavy_torpedo",
                Slot = MothershipSlotType.Weapon,
                Rarity = EquipmentRarityTier.Rare,
                Tier = 2,
                MetalsCost = 14, MineralsCost = 10, OrganicCost = 0, SovereignsCost = 280,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_wpn_heavy_torpedo",
                DropSourcePt = "Dropa de monstros Nv.3+, Generais e caças orbitais.",
                DropSourceEn = "Drops from Lv.3+ monsters, Generals, and orbital fighters.",
                RecycleMetals = 6, RecycleMinerals = 5, RecycleOrganic = 0, RecycleSovereigns = 160
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_wpn_rail_missiles",
                Slot = MothershipSlotType.Weapon,
                Rarity = EquipmentRarityTier.Epic,
                Tier = 3,
                MetalsCost = 24, MineralsCost = 20, OrganicCost = 0, SovereignsCost = 520,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_wpn_rail_missiles",
                DropSourcePt = "Dropa de monstros Nv.10+, Generais, Chefes e cruzadores orbitais.",
                DropSourceEn = "Drops from Lv.10+ monsters, Generals, Bosses, and orbital cruisers.",
                RecycleMetals = 12, RecycleMinerals = 10, RecycleOrganic = 0, RecycleSovereigns = 320
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_wpn_nova_plasma_cannon",
                Slot = MothershipSlotType.Weapon,
                Rarity = EquipmentRarityTier.Legendary,
                Tier = 4,
                MetalsCost = 42, MineralsCost = 36, OrganicCost = 0, SovereignsCost = 980,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_wpn_nova_plasma_cannon",
                DropSourcePt = "Dropa de Chefes Únicos, monstros Nv.25+ e Dreadnoughts orbitais.",
                DropSourceEn = "Drops from Unique Bosses, Lv.25+ monsters, and orbital Dreadnoughts.",
                RecycleMetals = 20, RecycleMinerals = 18, RecycleOrganic = 0, RecycleSovereigns = 650
            },

            // ==================== CAMPO DE FORÇA / ESCUDOS (3) ====================
            new ShipForgeRecipe
            {
                ItemId = "ship_arm_titanium_plate",
                Slot = MothershipSlotType.ForceField,
                Rarity = EquipmentRarityTier.Normal,
                Tier = 1,
                MetalsCost = 8, MineralsCost = 4, OrganicCost = 0, SovereignsCost = 140,
                RequiresBlueprint = false,
                BlueprintItemId = "",
                DropSourcePt = "Projeto padrão da frota (liberado).",
                DropSourceEn = "Standard fleet schematic (unlocked)."
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_arm_deflector_hull",
                Slot = MothershipSlotType.ForceField,
                Rarity = EquipmentRarityTier.Rare,
                Tier = 2,
                MetalsCost = 16, MineralsCost = 12, OrganicCost = 0, SovereignsCost = 340,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_arm_deflector_hull",
                DropSourcePt = "Dropa de monstros Nv.3+, Generais e caças orbitais.",
                DropSourceEn = "Drops from Lv.3+ monsters, Generals, and orbital fighters.",
                RecycleMetals = 7, RecycleMinerals = 6, RecycleOrganic = 0, RecycleSovereigns = 180
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_shield_aegis_prism",
                Slot = MothershipSlotType.ForceField,
                Rarity = EquipmentRarityTier.Legendary,
                Tier = 4,
                MetalsCost = 44, MineralsCost = 40, OrganicCost = 0, SovereignsCost = 1050,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_shield_aegis_prism",
                DropSourcePt = "Dropa de Chefes Únicos, monstros Nv.25+ e Dreadnoughts orbitais.",
                DropSourceEn = "Drops from Unique Bosses, Lv.25+ monsters, and orbital Dreadnoughts.",
                RecycleMetals = 22, RecycleMinerals = 20, RecycleOrganic = 0, RecycleSovereigns = 700
            },

            // ==================== MOTOR DE DOBRA (3) ====================
            new ShipForgeRecipe
            {
                ItemId = "ship_mod_ion_thruster",
                Slot = MothershipSlotType.WarpDrive,
                Rarity = EquipmentRarityTier.Normal,
                Tier = 1,
                MetalsCost = 6, MineralsCost = 6, OrganicCost = 0, SovereignsCost = 130,
                RequiresBlueprint = false,
                BlueprintItemId = "",
                DropSourcePt = "Projeto padrão da frota (liberado).",
                DropSourceEn = "Standard fleet schematic (unlocked)."
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_mod_marshal_radar",
                Slot = MothershipSlotType.WarpDrive,
                Rarity = EquipmentRarityTier.Epic,
                Tier = 3,
                MetalsCost = 22, MineralsCost = 22, OrganicCost = 0, SovereignsCost = 540,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_mod_marshal_radar",
                DropSourcePt = "Dropa de monstros Nv.10+, Generais, Chefes e cruzadores orbitais.",
                DropSourceEn = "Drops from Lv.10+ monsters, Generals, Bosses, and orbital cruisers.",
                RecycleMetals = 11, RecycleMinerals = 12, RecycleOrganic = 0, RecycleSovereigns = 340
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_warp_tachyon_core",
                Slot = MothershipSlotType.WarpDrive,
                Rarity = EquipmentRarityTier.Legendary,
                Tier = 4,
                MetalsCost = 38, MineralsCost = 42, OrganicCost = 0, SovereignsCost = 1020,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_warp_tachyon_core",
                DropSourcePt = "Dropa de Chefes Únicos, monstros Nv.25+ e Dreadnoughts orbitais.",
                DropSourceEn = "Drops from Unique Bosses, Lv.25+ monsters, and orbital Dreadnoughts.",
                RecycleMetals = 18, RecycleMinerals = 22, RecycleOrganic = 0, RecycleSovereigns = 680
            },

            // ==================== IA REGENERATIVA (3) ====================
            new ShipForgeRecipe
            {
                ItemId = "ship_ai_nanite_v1",
                Slot = MothershipSlotType.RegenAi,
                Rarity = EquipmentRarityTier.Normal,
                Tier = 1,
                MetalsCost = 6, MineralsCost = 4, OrganicCost = 0, SovereignsCost = 140,
                RequiresBlueprint = false,
                BlueprintItemId = "",
                DropSourcePt = "Projeto padrão da frota (liberado).",
                DropSourceEn = "Standard fleet schematic (unlocked)."
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_ai_aether_core_v2",
                Slot = MothershipSlotType.RegenAi,
                Rarity = EquipmentRarityTier.Epic,
                Tier = 3,
                MetalsCost = 18, MineralsCost = 18, OrganicCost = 0, SovereignsCost = 580,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_ai_aether_core_v2",
                DropSourcePt = "Dropa de monstros Nv.10+, Generais, Chefes e cruzadores orbitais.",
                DropSourceEn = "Drops from Lv.10+ monsters, Generals, Bosses, and orbital cruisers.",
                RecycleMetals = 9, RecycleMinerals = 10, RecycleOrganic = 0, RecycleSovereigns = 360
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_ai_sovereign_singularity",
                Slot = MothershipSlotType.RegenAi,
                Rarity = EquipmentRarityTier.Legendary,
                Tier = 4,
                MetalsCost = 36, MineralsCost = 38, OrganicCost = 0, SovereignsCost = 1200,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_ai_sovereign_singularity",
                DropSourcePt = "Dropa de Chefes Únicos, monstros Nv.25+ e Dreadnoughts orbitais.",
                DropSourceEn = "Drops from Unique Bosses, Lv.25+ monsters, and orbital Dreadnoughts.",
                RecycleMetals = 18, RecycleMinerals = 19, RecycleOrganic = 0, RecycleSovereigns = 760
            }
        };

        public static IReadOnlyList<ShipForgeRecipe> GetAllRecipes() => AllRecipes;

        public static List<ShipForgeRecipe> GetRecipes(MothershipSlotType? slotFilter = null, bool onlyBlueprintLocked = false)
        {
            var list = new List<ShipForgeRecipe>(AllRecipes.Length);
            for (int i = 0; i < AllRecipes.Length; i++)
            {
                var r = AllRecipes[i];
                if (slotFilter.HasValue && r.Slot != slotFilter.Value) continue;
                if (onlyBlueprintLocked && !r.RequiresBlueprint) continue;
                list.Add(r);
            }
            return list;
        }

        public static ShipForgeRecipe GetRecipeByItemId(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            for (int i = 0; i < AllRecipes.Length; i++)
                if (string.Equals(AllRecipes[i].ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return AllRecipes[i];
            return null;
        }

        public static ShipForgeRecipe GetRecipeByBlueprintId(string blueprintItemId)
        {
            if (string.IsNullOrWhiteSpace(blueprintItemId)) return null;
            for (int i = 0; i < AllRecipes.Length; i++)
                if (!string.IsNullOrEmpty(AllRecipes[i].BlueprintItemId) &&
                    string.Equals(AllRecipes[i].BlueprintItemId, blueprintItemId, StringComparison.OrdinalIgnoreCase))
                    return AllRecipes[i];
            return null;
        }

        public static bool IsBlueprintItem(string itemId) => GetRecipeByBlueprintId(itemId) != null;

        public static string ResolveBlueprintIconPath(EquipmentRarityTier rarity)
        {
            switch (rarity)
            {
                case EquipmentRarityTier.Legendary: return BlueprintIconLegendaryPath;
                case EquipmentRarityTier.Epic:      return BlueprintIconEpicPath;
                default:                            return BlueprintIconRarePath;
            }
        }

        public static int GetTotalBlueprintCount()
        {
            int count = 0;
            for (int i = 0; i < AllRecipes.Length; i++)
                if (AllRecipes[i].RequiresBlueprint) count++;
            return count;
        }

        public static bool IsRecipeUnlocked(HangarFleetManager hangar, ShipForgeRecipe recipe)
        {
            if (recipe == null) return false;
            if (!recipe.RequiresBlueprint) return true;
            if (hangar == null || hangar.UnlockedShipBlueprintIds == null) return false;

            for (int i = 0; i < hangar.UnlockedShipBlueprintIds.Count; i++)
            {
                string id = hangar.UnlockedShipBlueprintIds[i];
                if (string.Equals(id, recipe.BlueprintItemId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(id, recipe.ItemId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static int GetUnlockedBlueprintCount(HangarFleetManager hangar)
        {
            int count = 0;
            for (int i = 0; i < AllRecipes.Length; i++)
            {
                if (AllRecipes[i].RequiresBlueprint && IsRecipeUnlocked(hangar, AllRecipes[i]))
                    count++;
            }
            return count;
        }

        public static int CountInventoryBlueprintsForRecipe(InventorySystem inv, ShipForgeRecipe recipe)
        {
            if (inv == null || recipe == null || string.IsNullOrEmpty(recipe.BlueprintItemId)) return 0;
            return inv.GetCount(recipe.BlueprintItemId);
        }

        public static int CountUndecodedBlueprintsInInventory(HangarFleetManager hangar, InventorySystem inv)
        {
            if (inv == null) return 0;
            int total = 0;
            for (int i = 0; i < AllRecipes.Length; i++)
            {
                var r = AllRecipes[i];
                if (!r.RequiresBlueprint) continue;
                if (!IsRecipeUnlocked(hangar, r) && inv.GetCount(r.BlueprintItemId) > 0)
                    total++;
            }
            return total;
        }

        public static ShipForgeMaterialSnapshot ReadMaterials(ResourceMineSystem resourceMine, InventorySystem inv)
        {
            return new ShipForgeMaterialSnapshot
            {
                HaveMetals = ReadSingleMaterial(PlanetResourceType.Metals, resourceMine, inv),
                HaveMinerals = ReadSingleMaterial(PlanetResourceType.Minerals, resourceMine, inv),
                HaveOrganic = ReadSingleMaterial(PlanetResourceType.OrganicMatter, resourceMine, inv),
                HaveSovereigns = inv != null ? inv.Gold : 0
            };
        }

        private static int ReadSingleMaterial(PlanetResourceType type, ResourceMineSystem resourceMine, InventorySystem inv)
        {
            int mineAmt = resourceMine != null ? resourceMine.GetResourceAmount(type) : 0;
            int invAmt = inv != null ? inv.GetCount(ResourceMineSystem.GetResourceItemId(type)) : 0;
            return Math.Max(mineAmt, invAmt);
        }

        public static bool HasMaterials(ShipForgeRecipe recipe, ResourceMineSystem resourceMine, InventorySystem inv)
        {
            if (recipe == null || inv == null) return false;
            var mat = ReadMaterials(resourceMine, inv);
            return mat.HaveMetals >= recipe.MetalsCost
                && mat.HaveMinerals >= recipe.MineralsCost
                && (recipe.OrganicCost <= 0 || mat.HaveOrganic >= recipe.OrganicCost)
                && mat.HaveSovereigns >= recipe.SovereignsCost;
        }

        /// <summary>
        /// Decodifica e consome 1 Blueprint (<c>bp_ship_*</c>) da bolsa, liberando permanentemente a receita na Forja Espacial.
        /// </summary>
        public static ShipForgeActionResult TryUnlockBlueprint(HangarFleetManager hangar, InventorySystem inv, string blueprintOrItemId)
        {
            if (hangar == null || inv == null)
                return Fail(LocalizationCatalog.T("Forja Espacial indisponível.", "Ship Forge unavailable."));

            var recipe = GetRecipeByBlueprintId(blueprintOrItemId) ?? GetRecipeByItemId(blueprintOrItemId);
            if (recipe == null || !recipe.RequiresBlueprint)
                return Fail(LocalizationCatalog.T("Projeto (Blueprint) inválido ou já liberado de fábrica.", "Invalid or factory-unlocked Blueprint."));

            if (IsRecipeUnlocked(hangar, recipe))
                return Fail(LocalizationCatalog.T("Este projeto já foi decodificado na Forja Espacial. Você pode reciclar a cópia extra por recursos!", "This blueprint is already unlocked in the Ship Forge. You can recycle the extra copy for resources!"));

            if (inv.GetCount(recipe.BlueprintItemId) <= 0)
            {
                var bpDef = ItemCatalog.Get(recipe.BlueprintItemId);
                string bpName = bpDef != null ? bpDef.Name : recipe.BlueprintItemId;
                return Fail(LocalizationCatalog.T(
                    $"Você não possui {bpName} na bolsa. {recipe.DropSourcePt}",
                    $"You do not own {bpName} in your bag. {recipe.DropSourceEn}"));
            }

            if (!inv.RemoveItem(recipe.BlueprintItemId, 1))
                return Fail(LocalizationCatalog.T("Falha ao consumir o Blueprint do inventário.", "Failed to consume Blueprint from inventory."));

            if (hangar.UnlockedShipBlueprintIds == null)
                hangar.UnlockedShipBlueprintIds = new List<string>();
            hangar.UnlockedShipBlueprintIds.Add(recipe.BlueprintItemId);

            var itemDef = ItemCatalog.Get(recipe.ItemId);
            string modName = itemDef != null ? itemDef.Name : recipe.ItemId;
            return new ShipForgeActionResult
            {
                Ok = true,
                UnlockedBlueprintId = recipe.BlueprintItemId,
                CraftedItemId = recipe.ItemId,
                Message = LocalizationCatalog.T(
                    $"Blueprint decodificado! Projeto de {modName} desbloqueado permanentemente na Forja Espacial.",
                    $"Blueprint decoded! {modName} schematic permanently unlocked in the Ship Forge.")
            };
        }

        /// <summary>
        /// Recicla 1 cópia duplicada de um Blueprint já desbloqueado em Metais, Minerais e SOB.
        /// </summary>
        public static ShipForgeActionResult TryRecycleDuplicateBlueprint(
            HangarFleetManager hangar,
            ResourceMineSystem resourceMine,
            InventorySystem inv,
            string blueprintOrItemId)
        {
            if (hangar == null || inv == null)
                return Fail(LocalizationCatalog.T("Forja Espacial indisponível.", "Ship Forge unavailable."));

            var recipe = GetRecipeByBlueprintId(blueprintOrItemId) ?? GetRecipeByItemId(blueprintOrItemId);
            if (recipe == null || !recipe.RequiresBlueprint)
                return Fail(LocalizationCatalog.T("Blueprint inválido para reciclagem.", "Invalid Blueprint for recycling."));

            if (!IsRecipeUnlocked(hangar, recipe))
                return Fail(LocalizationCatalog.T("Decodifique este Blueprint primeiro antes de reciclar cópias extras.", "Decode this Blueprint first before recycling spare copies."));

            if (inv.GetCount(recipe.BlueprintItemId) <= 0)
                return Fail(LocalizationCatalog.T("Nenhuma cópia extra deste Blueprint na bolsa.", "No spare copy of this Blueprint in your bag."));

            if (!inv.RemoveItem(recipe.BlueprintItemId, 1))
                return Fail(LocalizationCatalog.T("Falha ao desmontar Blueprint.", "Failed to salvage Blueprint."));

            GrantResource(PlanetResourceType.Metals, recipe.RecycleMetals, resourceMine, inv);
            GrantResource(PlanetResourceType.Minerals, recipe.RecycleMinerals, resourceMine, inv);
            if (recipe.RecycleOrganic > 0)
                GrantResource(PlanetResourceType.OrganicMatter, recipe.RecycleOrganic, resourceMine, inv);
            inv.Gold += recipe.RecycleSovereigns;

            return new ShipForgeActionResult
            {
                Ok = true,
                UnlockedBlueprintId = recipe.BlueprintItemId,
                RecycledMetals = recipe.RecycleMetals,
                RecycledMinerals = recipe.RecycleMinerals,
                RecycledOrganic = recipe.RecycleOrganic,
                RecycledSovereigns = recipe.RecycleSovereigns,
                Message = LocalizationCatalog.T(
                    $"Blueprint reciclado: +{recipe.RecycleMetals} Metais, +{recipe.RecycleMinerals} Minerais e +{recipe.RecycleSovereigns:N0} SOB!",
                    $"Blueprint salvaged: +{recipe.RecycleMetals} Metals, +{recipe.RecycleMinerals} Minerals & +{recipe.RecycleSovereigns:N0} SOB!")
            };
        }

        /// <summary>
        /// Forja o módulo da Nave-Mãe consumindo Metais, Minerais e SOB.
        /// Opcionalmente equipa imediatamente o módulo recém-forjado na Nave-Mãe.
        /// </summary>
        public static ShipForgeActionResult TryCraftShipModule(
            HangarFleetManager hangar,
            ResourceMineSystem resourceMine,
            InventorySystem inv,
            string itemId,
            bool autoEquip = false)
        {
            if (hangar == null || inv == null)
                return Fail(LocalizationCatalog.T("Forja Espacial indisponível.", "Ship Forge unavailable."));

            var recipe = GetRecipeByItemId(itemId);
            var def = ItemCatalog.Get(itemId);
            if (recipe == null || !MothershipLoadoutSystem.IsExclusiveShipEquipment(def))
                return Fail(LocalizationCatalog.T("Receita de módulo espacial inválida.", "Invalid ship module recipe."));

            if (!IsRecipeUnlocked(hangar, recipe))
            {
                var bpDef = ItemCatalog.Get(recipe.BlueprintItemId);
                string bpName = bpDef != null ? bpDef.Name : recipe.BlueprintItemId;
                return Fail(LocalizationCatalog.T(
                    $"Projeto bloqueado! Decodifique {bpName} primeiro. ({recipe.DropSourcePt})",
                    $"Schematic locked! Decode {bpName} first. ({recipe.DropSourceEn})"));
            }

            var have = ReadMaterials(resourceMine, inv);
            if (have.HaveMetals < recipe.MetalsCost ||
                have.HaveMinerals < recipe.MineralsCost ||
                (recipe.OrganicCost > 0 && have.HaveOrganic < recipe.OrganicCost) ||
                have.HaveSovereigns < recipe.SovereignsCost)
            {
                return Fail(LocalizationCatalog.T(
                    $"Materiais insuficientes para {def.Name}: requer {recipe.MetalsCost} Metais, {recipe.MineralsCost} Minerais e {recipe.SovereignsCost:N0} SOB.",
                    $"Insufficient materials for {def.Name}: requires {recipe.MetalsCost} Metals, {recipe.MineralsCost} Minerals & {recipe.SovereignsCost:N0} SOB."));
            }

            if (!inv.AddItem(def.Id, 1))
                return Fail(LocalizationCatalog.T("Bolsa cheia — libere espaço antes de forjar o módulo.", "Inventory full — free up space before forging."));

            ConsumeResource(PlanetResourceType.Metals, recipe.MetalsCost, resourceMine, inv);
            ConsumeResource(PlanetResourceType.Minerals, recipe.MineralsCost, resourceMine, inv);
            if (recipe.OrganicCost > 0)
                ConsumeResource(PlanetResourceType.OrganicMatter, recipe.OrganicCost, resourceMine, inv);
            inv.Gold -= recipe.SovereignsCost;
            hangar.ShipForgeTotalCrafted++;

            bool equipped = false;
            if (autoEquip)
            {
                if (hangar.MothershipLoadout == null)
                    hangar.MothershipLoadout = new MothershipLoadoutState();
                equipped = MothershipLoadoutSystem.Equip(hangar.MothershipLoadout, def.Id, inv, out _);
            }

            return new ShipForgeActionResult
            {
                Ok = true,
                CraftedItemId = def.Id,
                AutoEquipped = equipped,
                Message = equipped
                    ? LocalizationCatalog.T(
                        $"{def.Name} forjado e instalado imediatamente na Nave-Mãe!",
                        $"{def.Name} forged and immediately installed on the Mothership!")
                    : LocalizationCatalog.T(
                        $"{def.Name} forjado com sucesso e enviado ao estoque do Hangar!",
                        $"{def.Name} forged successfully and sent to Hangar storage!")
            };
        }

        public static ShipForgeMaterialShortfall ComputeMaterialShortfall(
            ShipForgeRecipe recipe,
            ResourceMineSystem resourceMine,
            InventorySystem inv)
        {
            if (recipe == null)
                return default;
            var have = ReadMaterials(resourceMine, inv);
            return new ShipForgeMaterialShortfall
            {
                MissingMetals = Math.Max(0, recipe.MetalsCost - have.HaveMetals),
                MissingMinerals = Math.Max(0, recipe.MineralsCost - have.HaveMinerals),
                MissingOrganic = 0,
                MissingSovereigns = Math.Max(0, recipe.SovereignsCost - have.HaveSovereigns)
            };
        }

        public static int CountCraftableRecipes(
            HangarFleetManager hangar,
            ResourceMineSystem resourceMine,
            InventorySystem inv)
        {
            if (inv == null) return 0;
            int count = 0;
            for (int i = 0; i < AllRecipes.Length; i++)
            {
                var r = AllRecipes[i];
                if (IsRecipeUnlocked(hangar, r) && HasMaterials(r, resourceMine, inv))
                    count++;
            }
            return count;
        }

        public static int CountDuplicateBlueprintsInInventory(HangarFleetManager hangar, InventorySystem inv)
        {
            if (inv == null) return 0;
            int total = 0;
            for (int i = 0; i < AllRecipes.Length; i++)
            {
                var r = AllRecipes[i];
                if (!r.RequiresBlueprint) continue;
                if (IsRecipeUnlocked(hangar, r))
                    total += Math.Max(0, inv.GetCount(r.BlueprintItemId));
            }
            return total;
        }

        /// <summary>
        /// Recicla em lote TODAS as cópias extras de Blueprints já decodificados na bolsa,
        /// preservando intactos quaisquer Blueprints ainda não decodificados.
        /// </summary>
        public static ShipForgeActionResult TryRecycleAllDuplicateBlueprints(
            HangarFleetManager hangar,
            ResourceMineSystem resourceMine,
            InventorySystem inv)
        {
            if (hangar == null || inv == null)
                return Fail(LocalizationCatalog.T("Forja Espacial indisponível.", "Ship Forge unavailable."));

            int totalCount = 0;
            int totalMetals = 0;
            int totalMinerals = 0;
            int totalOrganic = 0;
            int totalSovereigns = 0;

            for (int i = 0; i < AllRecipes.Length; i++)
            {
                var r = AllRecipes[i];
                if (!r.RequiresBlueprint || !IsRecipeUnlocked(hangar, r)) continue;
                int qty = inv.GetCount(r.BlueprintItemId);
                if (qty <= 0) continue;
                if (!inv.RemoveItem(r.BlueprintItemId, qty)) continue;

                totalCount += qty;
                totalMetals += r.RecycleMetals * qty;
                totalMinerals += r.RecycleMinerals * qty;
                if (r.RecycleOrganic > 0)
                    totalOrganic += r.RecycleOrganic * qty;
                totalSovereigns += r.RecycleSovereigns * qty;
            }

            if (totalCount <= 0)
                return Fail(LocalizationCatalog.T(
                    "Nenhuma cópia duplicada de Blueprint já decodificado na bolsa.",
                    "No spare copies of already-decoded Blueprints in your bag."));

            GrantResource(PlanetResourceType.Metals, totalMetals, resourceMine, inv);
            GrantResource(PlanetResourceType.Minerals, totalMinerals, resourceMine, inv);
            if (totalOrganic > 0)
                GrantResource(PlanetResourceType.OrganicMatter, totalOrganic, resourceMine, inv);
            inv.Gold += totalSovereigns;

            return new ShipForgeActionResult
            {
                Ok = true,
                RecycledCount = totalCount,
                RecycledMetals = totalMetals,
                RecycledMinerals = totalMinerals,
                RecycledOrganic = totalOrganic,
                RecycledSovereigns = totalSovereigns,
                Message = LocalizationCatalog.T(
                    $"{totalCount} Blueprint(s) extra(s) reciclado(s): +{totalMetals} Metais, +{totalMinerals} Minerais e +{totalSovereigns:N0} SOB!",
                    $"{totalCount} spare Blueprint(s) salvaged: +{totalMetals} Metals, +{totalMinerals} Minerals & +{totalSovereigns:N0} SOB!")
            };
        }

        /// <summary>
        /// Calcula o retorno (45% dos custos de forja) ao fundir 1 módulo excedente da Nave-Mãe no cadinho da Forja Espacial.
        /// </summary>
        public static ShipForgeSmeltYield GetModuleSmeltYield(string itemId)
        {
            var recipe = GetRecipeByItemId(itemId);
            if (recipe == null)
                return default;

            return new ShipForgeSmeltYield
            {
                Valid = true,
                Metals = Math.Max(1, (int)Math.Ceiling(recipe.MetalsCost * 0.45f)),
                Minerals = Math.Max(1, (int)Math.Ceiling(recipe.MineralsCost * 0.45f)),
                Organic = 0,
                Sovereigns = Math.Max(20, (int)Math.Ceiling(recipe.SovereignsCost * 0.45f))
            };
        }

        /// <summary>
        /// Funde 1 cópia sobressalente (no estoque do Hangar, sem remover o módulo equipado) recuperando 45% dos materiais da forja.
        /// </summary>
        public static ShipForgeActionResult TrySmeltSpareShipModule(
            ResourceMineSystem resourceMine,
            InventorySystem inv,
            string itemId)
        {
            if (inv == null)
                return Fail(LocalizationCatalog.T("Forja Espacial indisponível.", "Ship Forge unavailable."));

            var recipe = GetRecipeByItemId(itemId);
            var def = ItemCatalog.Get(itemId);
            if (recipe == null || !MothershipLoadoutSystem.IsExclusiveShipEquipment(def))
                return Fail(LocalizationCatalog.T("Módulo espacial inválido para fundição de sucata.", "Invalid ship module for smelting."));

            if (inv.GetCount(def.Id) <= 0)
                return Fail(LocalizationCatalog.T(
                    $"Você não possui cópia sobressalente de {def.Name} no estoque do Hangar.",
                    $"You do not own a spare copy of {def.Name} in Hangar storage."));

            if (!inv.RemoveItem(def.Id, 1))
                return Fail(LocalizationCatalog.T("Falha ao fundir o módulo do estoque.", "Failed to smelt module from storage."));

            var yield = GetModuleSmeltYield(def.Id);
            GrantResource(PlanetResourceType.Metals, yield.Metals, resourceMine, inv);
            GrantResource(PlanetResourceType.Minerals, yield.Minerals, resourceMine, inv);
            if (yield.Organic > 0)
                GrantResource(PlanetResourceType.OrganicMatter, yield.Organic, resourceMine, inv);
            inv.Gold += yield.Sovereigns;

            return new ShipForgeActionResult
            {
                Ok = true,
                CraftedItemId = def.Id,
                RecycledCount = 1,
                RecycledMetals = yield.Metals,
                RecycledMinerals = yield.Minerals,
                RecycledOrganic = yield.Organic,
                RecycledSovereigns = yield.Sovereigns,
                Message = LocalizationCatalog.T(
                    $"{def.Name.Replace(" [Nave]", "")} fundido no cadinho: +{yield.Metals} Metais, +{yield.Minerals} Minerais e +{yield.Sovereigns:N0} SOB!",
                    $"{def.Name.Replace(" [Nave]", "")} smelted in crucible: +{yield.Metals} Metals, +{yield.Minerals} Minerals & +{yield.Sovereigns:N0} SOB!")
            };
        }

        /// <summary>
        /// Compara numericamente o impacto exato (Poder de Combate, Ataque, Defesa, Casco, Escudo, Dobra, Regen e Crítico)
        /// de instalar <paramref name="candidateItemId"/> no lugar do módulo atualmente equipado na Nave-Mãe.
        /// </summary>
        public static ShipForgeUpgradeDelta ComputeUpgradeDelta(MothershipLoadoutState currentLoadout, string candidateItemId)
        {
            var def = ItemCatalog.Get(candidateItemId);
            if (!MothershipLoadoutSystem.IsExclusiveShipEquipment(def) ||
                !MothershipLoadoutSystem.TryMapSlot(def.EquipSlot, out var slot))
                return default;

            var beforeStats = MothershipLoadoutSystem.ComputeStats(currentLoadout);
            string equippedId = currentLoadout != null ? currentLoadout.GetEquippedId(slot) : "";
            bool same = !string.IsNullOrEmpty(equippedId) &&
                        string.Equals(equippedId, def.Id, StringComparison.OrdinalIgnoreCase);

            var projectedLoadout = new MothershipLoadoutState
            {
                WeaponItemId = currentLoadout != null ? currentLoadout.WeaponItemId : "",
                ForceFieldItemId = currentLoadout != null ? currentLoadout.ForceFieldItemId : "",
                WarpDriveItemId = currentLoadout != null ? currentLoadout.WarpDriveItemId : "",
                RegenAiItemId = currentLoadout != null ? currentLoadout.RegenAiItemId : ""
            };
            projectedLoadout.SetEquippedId(slot, def.Id);
            var afterStats = MothershipLoadoutSystem.ComputeStats(projectedLoadout);

            return new ShipForgeUpgradeDelta
            {
                Valid = true,
                Slot = slot,
                EquippedItemId = equippedId ?? "",
                IsSlotEmpty = string.IsNullOrEmpty(equippedId),
                IsSameAsEquipped = same,
                CurrentCombatPower = beforeStats.CombatPower,
                ProjectedCombatPower = afterStats.CombatPower,
                CombatPowerDelta = afterStats.CombatPower - beforeStats.CombatPower,
                AttackDelta = afterStats.Attack - beforeStats.Attack,
                DefenseDelta = afterStats.Defense - beforeStats.Defense,
                MaxHullDelta = afterStats.MaxHullHp - beforeStats.MaxHullHp,
                MaxShieldDelta = afterStats.MaxShieldHp - beforeStats.MaxShieldHp,
                CruiseSpeedDelta = afterStats.CruiseSpeed - beforeStats.CruiseSpeed,
                HullRegenDelta = afterStats.HullRegenPerSec - beforeStats.HullRegenPerSec,
                EnergyRegenDelta = afterStats.EnergyRegenPerSec - beforeStats.EnergyRegenPerSec,
                MaxEnergyDelta = afterStats.MaxAttackEnergy - beforeStats.MaxAttackEnergy,
                CritPercentDelta = (afterStats.CritChance - beforeStats.CritChance) * 100f
            };
        }

        public static List<string> FormatUpgradeDeltaChips(ShipForgeUpgradeDelta delta, bool english)
        {
            var chips = new List<string>(6);
            if (!delta.Valid || delta.IsSameAsEquipped) return chips;

            if (delta.CombatPowerDelta != 0)
                chips.Add($"{SignedInt(delta.CombatPowerDelta)} {(english ? "CP" : "PC")}");
            if (Math.Abs(delta.AttackDelta) >= 0.5f)
                chips.Add($"{SignedInt((int)Math.Round(delta.AttackDelta))} {(english ? "ATK" : "ATQ")}");
            if (Math.Abs(delta.DefenseDelta) >= 0.5f)
                chips.Add($"{SignedInt((int)Math.Round(delta.DefenseDelta))} DEF");
            if (Math.Abs(delta.MaxHullDelta) >= 0.5f)
                chips.Add($"{SignedInt((int)Math.Round(delta.MaxHullDelta))} {(english ? "Hull" : "Casco")}");
            if (Math.Abs(delta.MaxShieldDelta) >= 0.5f)
                chips.Add($"{SignedInt((int)Math.Round(delta.MaxShieldDelta))} {(english ? "Shield" : "Escudo")}");
            if (Math.Abs(delta.CruiseSpeedDelta) >= 0.5f)
                chips.Add($"{SignedInt((int)Math.Round(delta.CruiseSpeedDelta))} m/s");
            if (Math.Abs(delta.HullRegenDelta) >= 0.25f)
                chips.Add($"{SignedFloat(delta.HullRegenDelta)} HP/s");
            if (Math.Abs(delta.EnergyRegenDelta) >= 0.25f)
                chips.Add($"{SignedFloat(delta.EnergyRegenDelta)} EN/s");
            if (Math.Abs(delta.MaxEnergyDelta) >= 0.5f)
                chips.Add($"{SignedInt((int)Math.Round(delta.MaxEnergyDelta))} EN");
            if (Math.Abs(delta.CritPercentDelta) >= 0.5f)
                chips.Add($"{SignedInt((int)Math.Round(delta.CritPercentDelta))}% {(english ? "Crit" : "Crít")}");
            return chips;
        }

        private static string SignedInt(int v) => v > 0 ? $"+{v}" : v.ToString();
        private static string SignedFloat(float v) => v > 0f ? $"+{v:0.#}" : $"{v:0.#}";

        private static void ConsumeResource(PlanetResourceType type, int amount, ResourceMineSystem resourceMine, InventorySystem inv)
        {
            if (amount <= 0) return;
            string itemId = ResourceMineSystem.GetResourceItemId(type);
            if (resourceMine != null)
            {
                int fromMine = Math.Min(resourceMine.GetResourceAmount(type), amount);
                if (fromMine > 0)
                    resourceMine.ConsumeResource(type, fromMine, inv);
                int remainder = amount - fromMine;
                if (remainder > 0)
                    inv?.RemoveItem(itemId, remainder);
            }
            else
            {
                inv?.RemoveItem(itemId, amount);
            }
        }

        private static void GrantResource(PlanetResourceType type, int amount, ResourceMineSystem resourceMine, InventorySystem inv)
        {
            if (amount <= 0) return;
            if (resourceMine != null)
                resourceMine.AddResource(type, amount, inv);
            else
                inv?.AddItem(ResourceMineSystem.GetResourceItemId(type), amount);
        }

        private static ShipForgeActionResult Fail(string msg) => new ShipForgeActionResult { Ok = false, Message = msg };
    }
}
