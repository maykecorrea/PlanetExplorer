using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Receita oficial da Forja Espacial para fabricar um módulo exclusivo da Nave-Mãe
    /// usando Metais (<c>res_metals</c>), Minerais (<c>res_minerals</c>), Matéria Orgânica (<c>res_organic</c>)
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
    }

    /// <summary>
    /// Regras puras (zero UnityEngine) de drop de Blueprints de Nave (<c>bp_ship_*</c>)
    /// tanto de monstros/chefes de planeta quanto de naves inimigas em órbita no Espaço 3D.
    /// </summary>
    public static class ShipBlueprintDropRules
    {
        public const int MinSoldierLevelForBlueprint = 3;
        public const float SoldierBaseChance = 0.028f;      // 2.8% no Nv.3
        public const float SoldierPerLevelChance = 0.0022f; // cresce com o nível até o teto
        public const float SoldierMaxBaseChance = 0.085f;
        public const float GeneralBaseChance = 0.22f;       // 22% em Generais/Elites
        public const float BossBaseChance = 0.52f;          // 52% em Chefes Únicos

        public const float OrbitalScoutChance = 0.08f;      // 8% em caças orbitais
        public const float OrbitalEliteChance = 0.24f;      // 24% em cruzadores com escudo
        public const float OrbitalBossChance = 0.68f;       // 68% em dreadnoughts chefes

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

        /// <summary>Chance efetiva (0..1) de um monstro terrestre dropar 1 Blueprint de Nave.</summary>
        public static float ComputeMonsterBlueprintDropChance(int monsterLevel, MonsterCombatRank rank, float luckMultiplier = 1f)
        {
            float luck = Math.Max(0.5f, Math.Min(2.5f, float.IsNaN(luckMultiplier) || float.IsInfinity(luckMultiplier) ? 1f : luckMultiplier));
            if (rank == MonsterCombatRank.UniqueBoss)
                return Math.Min(0.92f, BossBaseChance * luck);
            if (rank == MonsterCombatRank.General)
                return Math.Min(0.55f, GeneralBaseChance * luck);
            if (monsterLevel < MinSoldierLevelForBlueprint)
                return 0f;
            float baseC = Math.Min(SoldierMaxBaseChance, SoldierBaseChance + (monsterLevel - MinSoldierLevelForBlueprint) * SoldierPerLevelChance);
            return Math.Min(0.18f, baseC * luck);
        }

        /// <summary>Chance efetiva (0..1) de uma nave inimiga em órbita dropar 1 Blueprint de Nave.</summary>
        public static float ComputeOrbitalShipBlueprintDropChance(bool isBoss, bool isElite, float luckMultiplier = 1f)
        {
            float luck = Math.Max(0.5f, Math.Min(2.5f, float.IsNaN(luckMultiplier) || float.IsInfinity(luckMultiplier) ? 1f : luckMultiplier));
            float baseC = isBoss ? OrbitalBossChance : (isElite ? OrbitalEliteChance : OrbitalScoutChance);
            return Math.Min(0.95f, baseC * luck);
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
    /// - Reciclagem de Blueprints duplicados em Minerais, Metais, Matéria Orgânica e Soberanos.
    /// - Fabricação real consumindo Metais, Minerais, Matéria Orgânica e Soberanos.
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
                MetalsCost = 6, MineralsCost = 4, OrganicCost = 2, SovereignsCost = 120,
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
                MetalsCost = 14, MineralsCost = 10, OrganicCost = 4, SovereignsCost = 280,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_wpn_heavy_torpedo",
                DropSourcePt = "Dropa de monstros Nv.3+, Generais e caças orbitais.",
                DropSourceEn = "Drops from Lv.3+ monsters, Generals, and orbital fighters.",
                RecycleMetals = 6, RecycleMinerals = 5, RecycleOrganic = 2, RecycleSovereigns = 160
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_wpn_rail_missiles",
                Slot = MothershipSlotType.Weapon,
                Rarity = EquipmentRarityTier.Epic,
                Tier = 3,
                MetalsCost = 24, MineralsCost = 20, OrganicCost = 8, SovereignsCost = 520,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_wpn_rail_missiles",
                DropSourcePt = "Dropa de monstros Nv.10+, Generais, Chefes e cruzadores orbitais.",
                DropSourceEn = "Drops from Lv.10+ monsters, Generals, Bosses, and orbital cruisers.",
                RecycleMetals = 12, RecycleMinerals = 10, RecycleOrganic = 4, RecycleSovereigns = 320
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_wpn_nova_plasma_cannon",
                Slot = MothershipSlotType.Weapon,
                Rarity = EquipmentRarityTier.Legendary,
                Tier = 4,
                MetalsCost = 42, MineralsCost = 36, OrganicCost = 16, SovereignsCost = 980,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_wpn_nova_plasma_cannon",
                DropSourcePt = "Dropa de Chefes Únicos, monstros Nv.25+ e Dreadnoughts orbitais.",
                DropSourceEn = "Drops from Unique Bosses, Lv.25+ monsters, and orbital Dreadnoughts.",
                RecycleMetals = 20, RecycleMinerals = 18, RecycleOrganic = 8, RecycleSovereigns = 650
            },

            // ==================== CAMPO DE FORÇA / ESCUDOS (3) ====================
            new ShipForgeRecipe
            {
                ItemId = "ship_arm_titanium_plate",
                Slot = MothershipSlotType.ForceField,
                Rarity = EquipmentRarityTier.Normal,
                Tier = 1,
                MetalsCost = 8, MineralsCost = 4, OrganicCost = 2, SovereignsCost = 140,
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
                MetalsCost = 16, MineralsCost = 12, OrganicCost = 6, SovereignsCost = 340,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_arm_deflector_hull",
                DropSourcePt = "Dropa de monstros Nv.3+, Generais e caças orbitais.",
                DropSourceEn = "Drops from Lv.3+ monsters, Generals, and orbital fighters.",
                RecycleMetals = 7, RecycleMinerals = 6, RecycleOrganic = 3, RecycleSovereigns = 180
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_shield_aegis_prism",
                Slot = MothershipSlotType.ForceField,
                Rarity = EquipmentRarityTier.Legendary,
                Tier = 4,
                MetalsCost = 44, MineralsCost = 40, OrganicCost = 18, SovereignsCost = 1050,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_shield_aegis_prism",
                DropSourcePt = "Dropa de Chefes Únicos, monstros Nv.25+ e Dreadnoughts orbitais.",
                DropSourceEn = "Drops from Unique Bosses, Lv.25+ monsters, and orbital Dreadnoughts.",
                RecycleMetals = 22, RecycleMinerals = 20, RecycleOrganic = 8, RecycleSovereigns = 700
            },

            // ==================== MOTOR DE DOBRA (3) ====================
            new ShipForgeRecipe
            {
                ItemId = "ship_mod_ion_thruster",
                Slot = MothershipSlotType.WarpDrive,
                Rarity = EquipmentRarityTier.Normal,
                Tier = 1,
                MetalsCost = 6, MineralsCost = 6, OrganicCost = 2, SovereignsCost = 130,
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
                MetalsCost = 22, MineralsCost = 22, OrganicCost = 10, SovereignsCost = 540,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_mod_marshal_radar",
                DropSourcePt = "Dropa de monstros Nv.10+, Generais, Chefes e cruzadores orbitais.",
                DropSourceEn = "Drops from Lv.10+ monsters, Generals, Bosses, and orbital cruisers.",
                RecycleMetals = 11, RecycleMinerals = 12, RecycleOrganic = 5, RecycleSovereigns = 340
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_warp_tachyon_core",
                Slot = MothershipSlotType.WarpDrive,
                Rarity = EquipmentRarityTier.Legendary,
                Tier = 4,
                MetalsCost = 38, MineralsCost = 42, OrganicCost = 16, SovereignsCost = 1020,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_warp_tachyon_core",
                DropSourcePt = "Dropa de Chefes Únicos, monstros Nv.25+ e Dreadnoughts orbitais.",
                DropSourceEn = "Drops from Unique Bosses, Lv.25+ monsters, and orbital Dreadnoughts.",
                RecycleMetals = 18, RecycleMinerals = 22, RecycleOrganic = 8, RecycleSovereigns = 680
            },

            // ==================== IA REGENERATIVA (3) ====================
            new ShipForgeRecipe
            {
                ItemId = "ship_ai_nanite_v1",
                Slot = MothershipSlotType.RegenAi,
                Rarity = EquipmentRarityTier.Normal,
                Tier = 1,
                MetalsCost = 6, MineralsCost = 4, OrganicCost = 6, SovereignsCost = 140,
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
                MetalsCost = 18, MineralsCost = 18, OrganicCost = 24, SovereignsCost = 580,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_ai_aether_core_v2",
                DropSourcePt = "Dropa de monstros Nv.10+, Generais, Chefes e cruzadores orbitais.",
                DropSourceEn = "Drops from Lv.10+ monsters, Generals, Bosses, and orbital cruisers.",
                RecycleMetals = 9, RecycleMinerals = 10, RecycleOrganic = 12, RecycleSovereigns = 360
            },
            new ShipForgeRecipe
            {
                ItemId = "ship_ai_sovereign_singularity",
                Slot = MothershipSlotType.RegenAi,
                Rarity = EquipmentRarityTier.Legendary,
                Tier = 4,
                MetalsCost = 36, MineralsCost = 38, OrganicCost = 40, SovereignsCost = 1200,
                RequiresBlueprint = true,
                BlueprintItemId = "bp_ship_ai_sovereign_singularity",
                DropSourcePt = "Dropa de Chefes Únicos, monstros Nv.25+ e Dreadnoughts orbitais.",
                DropSourceEn = "Drops from Unique Bosses, Lv.25+ monsters, and orbital Dreadnoughts.",
                RecycleMetals = 18, RecycleMinerals = 19, RecycleOrganic = 20, RecycleSovereigns = 760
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
                && mat.HaveOrganic >= recipe.OrganicCost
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
        /// Recicla 1 cópia duplicada de um Blueprint já desbloqueado em Metais, Minerais, Matéria Orgânica e SOB.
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
                    $"Blueprint reciclado: +{recipe.RecycleMetals} Metais, +{recipe.RecycleMinerals} Minerais, +{recipe.RecycleOrganic} Mat. Orgânica e +{recipe.RecycleSovereigns:N0} SOB!",
                    $"Blueprint salvaged: +{recipe.RecycleMetals} Metals, +{recipe.RecycleMinerals} Minerals, +{recipe.RecycleOrganic} Organic Matter & +{recipe.RecycleSovereigns:N0} SOB!")
            };
        }

        /// <summary>
        /// Forja o módulo da Nave-Mãe consumindo Metais, Minerais, Matéria Orgânica e SOB.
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
                have.HaveOrganic < recipe.OrganicCost ||
                have.HaveSovereigns < recipe.SovereignsCost)
            {
                return Fail(LocalizationCatalog.T(
                    $"Materiais insuficientes para {def.Name}: requer {recipe.MetalsCost} Metais, {recipe.MineralsCost} Minerais, {recipe.OrganicCost} Mat. Orgânica e {recipe.SovereignsCost:N0} SOB.",
                    $"Insufficient materials for {def.Name}: requires {recipe.MetalsCost} Metals, {recipe.MineralsCost} Minerals, {recipe.OrganicCost} Organic Matter & {recipe.SovereignsCost:N0} SOB."));
            }

            if (!inv.AddItem(def.Id, 1))
                return Fail(LocalizationCatalog.T("Bolsa cheia — libere espaço antes de forjar o módulo.", "Inventory full — free up space before forging."));

            ConsumeResource(PlanetResourceType.Metals, recipe.MetalsCost, resourceMine, inv);
            ConsumeResource(PlanetResourceType.Minerals, recipe.MineralsCost, resourceMine, inv);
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
