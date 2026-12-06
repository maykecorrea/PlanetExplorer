using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Farming
{
    public class CropDefinition
    {
        public string CropId;
        public string Name;
        public string HarvestItemId;
        public int DaysToMature;
        public int MinYield = 1;
        public int MaxYield = 2;
        public bool Regrows;
        public float RegrowResetProgress = 0.55f;
        public PlanetBiome PreferredBiome;
        public Season PreferredSeason;
    }

    public static class CropCatalog
    {
        private static readonly Dictionary<string, CropDefinition> Crops = new Dictionary<string, CropDefinition>
        {
            ["turnip"] = new CropDefinition
            {
                CropId = "turnip",
                Name = "Nabo Estelar",
                HarvestItemId = "crop_turnip",
                DaysToMature = 2,
                MinYield = 1,
                MaxYield = 2,
                Regrows = false,
                PreferredBiome = PlanetBiome.Temperate,
                PreferredSeason = Season.Spring
            },
            ["moonwheat"] = new CropDefinition
            {
                CropId = "moonwheat",
                Name = "Trigo Lunar",
                HarvestItemId = "crop_moonwheat",
                DaysToMature = 3,
                MinYield = 2,
                MaxYield = 3,
                Regrows = true,
                RegrowResetProgress = 0.5f,
                PreferredBiome = PlanetBiome.Oceanic,
                PreferredSeason = Season.Summer
            },
            ["solarpepper"] = new CropDefinition
            {
                CropId = "solarpepper",
                Name = "Pimenta Solar",
                HarvestItemId = "crop_solarpepper",
                DaysToMature = 4,
                MinYield = 1,
                MaxYield = 2,
                Regrows = true,
                RegrowResetProgress = 0.6f,
                PreferredBiome = PlanetBiome.Volcanic,
                PreferredSeason = Season.Summer
            },
            ["crystalberry"] = new CropDefinition
            {
                CropId = "crystalberry",
                Name = "Fruta-Cristal",
                HarvestItemId = "crop_crystalberry",
                DaysToMature = 5,
                MinYield = 1,
                MaxYield = 2,
                Regrows = false,
                PreferredBiome = PlanetBiome.Crystalline,
                PreferredSeason = Season.Autumn
            }
        };

        public static CropDefinition Get(string cropId)
        {
            return cropId != null && Crops.TryGetValue(cropId, out var c) ? c : null;
        }
    }

    /// <summary>
    /// Simulação da Fazenda estilo Harvest Moon:
    /// arar solo -> plantar semente -> regar -> crescer por dias/estação/bioma -> colher com qualidade.
    /// </summary>
    public static class FarmingEngine
    {
        public static bool TillSoil(WorldGrid3D grid, int tx, int tz, out string reason)
        {
            var cell = grid.GetTile(tx, tz);
            if (!cell.IsWalkable() || cell.Structure != null)
            {
                reason = "Espaço bloqueado para arar.";
                return false;
            }
            if (cell.Ground == GroundType.Stone)
            {
                reason = "Solo rochoso não pode ser arado.";
                return false;
            }
            if (cell.Crop == null) cell.Crop = new CropPlotState();
            if (cell.Crop.IsTilled)
            {
                reason = "Este quadrado já está arado.";
                return false;
            }

            cell.Crop.IsTilled = true;
            cell.Ground = GroundType.Soil;
            grid.MarkDirty(tx, tz, true);
            reason = "Solo arado pronto para plantio.";
            return true;
        }

        public static bool WaterPlot(WorldGrid3D grid, int tx, int tz, out string reason)
        {
            var cell = grid.GetTile(tx, tz);
            if (cell.Crop == null || !cell.Crop.IsTilled)
            {
                reason = "Are o solo antes de regar.";
                return false;
            }
            if (cell.Crop.IsWatered)
            {
                reason = "Solo já está regado hoje.";
                return false;
            }

            cell.Crop.IsWatered = true;
            cell.Crop.DaysWithoutWater = 0;
            cell.Ground = GroundType.IrrigatedSoil;
            grid.MarkDirty(tx, tz, true);
            reason = "Plantação regada.";
            return true;
        }

        public static bool FertilizePlot(WorldGrid3D grid, int tx, int tz, InventorySystem inv, out string reason)
        {
            var cell = grid.GetTile(tx, tz);
            if (cell.Crop == null || !cell.Crop.IsTilled)
            {
                reason = "Are o solo primeiro.";
                return false;
            }
            if (!inv.RemoveItem("item_fertilizer", 1))
            {
                reason = "Sem Adubo Bio-Ativo no inventário.";
                return false;
            }

            cell.Crop.FertilizerBonus = Math.Min(0.50f, cell.Crop.FertilizerBonus + 0.30f);
            grid.MarkDirty(tx, tz, true);
            reason = "Solo adubado (+30% velocidade/qualidade).";
            return true;
        }

        public static bool PlantSeed(WorldGrid3D grid, int tx, int tz, string seedItemId, InventorySystem inv, out string reason)
        {
            var item = ItemCatalog.Get(seedItemId);
            if (item == null || item.Category != ItemCategory.Seed || string.IsNullOrEmpty(item.PlantsCropId))
            {
                reason = "Item selecionado não é uma semente.";
                return false;
            }

            var cell = grid.GetTile(tx, tz);
            if (cell.Crop == null || !cell.Crop.IsTilled)
            {
                reason = "Are o solo antes de plantar.";
                return false;
            }
            if (cell.Crop.HasSeed)
            {
                reason = "Já existe uma planta neste quadrado.";
                return false;
            }
            if (!inv.RemoveItem(seedItemId, 1))
            {
                reason = $"Sem {item.Name} suficiente.";
                return false;
            }

            cell.Crop.CropId = item.PlantsCropId;
            cell.Crop.GrowthProgress = 0f;
            cell.Crop.IsWithered = false;
            cell.Crop.DaysWithoutWater = 0;
            grid.MarkDirty(tx, tz, true);
            reason = $"{item.Name} plantada!";
            return true;
        }

        public static bool Harvest(
            WorldGrid3D grid,
            int tx,
            int tz,
            InventorySystem inv,
            int greenhouseLevel,
            Random rng,
            out string harvestedItemId,
            out int amount,
            out ItemQuality quality,
            out string reason)
        {
            harvestedItemId = null;
            amount = 0;
            quality = ItemQuality.Normal;

            var cell = grid.GetTile(tx, tz);
            if (cell.Crop == null || !cell.Crop.HasSeed)
            {
                reason = "Não há plantação neste quadrado.";
                return false;
            }

            if (cell.Crop.IsWithered)
            {
                cell.Crop.CropId = null;
                cell.Crop.IsWithered = false;
                cell.Crop.GrowthProgress = 0f;
                grid.MarkDirty(tx, tz, true);
                reason = "Planta murcha removida.";
                return false;
            }

            if (!cell.Crop.IsMature)
            {
                int pct = (int)(cell.Crop.GrowthProgress * 100f);
                reason = $"Ainda crescendo ({pct}%).";
                return false;
            }

            var def = CropCatalog.Get(cell.Crop.CropId);
            if (def == null)
            {
                reason = "Definição de cultivo inválida.";
                return false;
            }

            amount = rng.Next(def.MinYield, def.MaxYield + 1);
            double qRoll = rng.NextDouble() + cell.Crop.FertilizerBonus * 0.45 + greenhouseLevel * 0.08;
            if (qRoll > 1.25) quality = ItemQuality.Cosmic;
            else if (qRoll > 0.95) quality = ItemQuality.Gold;
            else if (qRoll > 0.65) quality = ItemQuality.Silver;
            else quality = ItemQuality.Normal;

            if (!inv.AddItem(def.HarvestItemId, amount, quality))
            {
                reason = "Inventário cheio! Guarde itens ou evolua o Silo.";
                return false;
            }

            harvestedItemId = def.HarvestItemId;
            if (def.Regrows)
            {
                cell.Crop.GrowthProgress = def.RegrowResetProgress;
            }
            else
            {
                cell.Crop.CropId = null;
                cell.Crop.GrowthProgress = 0f;
                cell.Crop.FertilizerBonus = 0f;
            }

            grid.MarkDirty(tx, tz, true);
            var hItem = ItemCatalog.Get(harvestedItemId);
            reason = $"Colhido {amount}x {hItem?.Name ?? harvestedItemId} ({quality})!";
            return true;
        }

        /// <summary>
        /// Avança um dia para todas as plantações do planeta ativo.
        /// Considera irrigação, Estufa Climática (Lv.2+ irriga automático) e Eventos Especiais.
        /// </summary>
        public static int AdvanceDay(
            WorldGrid3D grid,
            PlanetBiome biome,
            Season season,
            int greenhouseLevel,
            float eventGrowthMult,
            float heroHarvestSpeedMultiplier = 1f)
        {
            int maturedCount = 0;
            float speedGrowthMult = Math.Max(1f, heroHarvestSpeedMultiplier); // Speed · Ritmo de Colheita (+2%/pt)
            bool autoWater = greenhouseLevel >= 2;

            foreach (var (tx, tz, cell) in grid.EnumerateLoadedFarmPlots())
            {
                var plot = cell.Crop;
                if (plot == null) continue;

                if (autoWater && plot.IsTilled)
                {
                    plot.IsWatered = true;
                    cell.Ground = GroundType.IrrigatedSoil;
                }

                if (plot.HasSeed && !plot.IsWithered && !plot.IsMature)
                {
                    if (plot.IsWatered)
                    {
                        var def = CropCatalog.Get(plot.CropId);
                        if (def != null)
                        {
                            float biomeMult = 1.0f;
                            if (def.PreferredBiome == biome) biomeMult = 1.25f;
                            else if (greenhouseLevel == 0 && def.PreferredBiome == PlanetBiome.Volcanic && biome != PlanetBiome.Volcanic)
                                biomeMult = 0.6f;

                            float seasonMult = (def.PreferredSeason == season || greenhouseLevel >= 1) ? 1.0f : 0.7f;
                            float dailyGain = (1f / def.DaysToMature) * biomeMult * seasonMult * (1f + plot.FertilizerBonus) * eventGrowthMult * speedGrowthMult;

                            plot.GrowthProgress = Math.Min(1f, plot.GrowthProgress + dailyGain);
                            plot.DaysWithoutWater = 0;
                            if (plot.IsMature) maturedCount++;
                        }
                    }
                    else
                    {
                        plot.DaysWithoutWater++;
                        if (plot.DaysWithoutWater >= 3)
                            plot.IsWithered = true;
                    }
                }

                if (!autoWater)
                {
                    plot.IsWatered = false;
                    if (plot.IsTilled) cell.Ground = GroundType.Soil;
                }

                grid.MarkDirty(tx, tz, true);
            }

            return maturedCount;
        }
    }
}
