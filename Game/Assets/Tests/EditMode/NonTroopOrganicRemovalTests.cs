using System;
using NUnit.Framework;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Garante a regra de economia: Matéria Orgânica é exclusiva para criação/recrutamento de tropas e seres vivos.
    /// Nenhum sistema de forja de naves, desbloqueio/frota, subsistemas da Nave-Mãe, prédios, upgrades,
    /// mineração estrutural, conquista ou receitas de crafting pode exigir ou devolver Matéria Orgânica.
    /// </summary>
    public sealed class NonTroopOrganicRemovalTests
    {
        [Test]
        public void ShipForge_All13Recipes_HaveZeroOrganicCostRecycleAndSmeltYield()
        {
            var recipes = ShipForgeBlueprintSystem.GetAllRecipes();
            Assert.AreEqual(13, recipes.Count, "A Forja Espacial deve conter exatamente 13 receitas.");

            for (int i = 0; i < recipes.Count; i++)
            {
                var r = recipes[i];
                Assert.AreEqual(0, r.OrganicCost, $"Receita {r.ItemId} deve ter OrganicCost == 0.");
                Assert.AreEqual(0, r.RecycleOrganic, $"Receita {r.ItemId} deve ter RecycleOrganic == 0.");

                var yield = ShipForgeBlueprintSystem.GetModuleSmeltYield(r.ItemId);
                Assert.IsTrue(yield.Valid, $"Fundição inválida para receita {r.ItemId}.");
                Assert.AreEqual(0, yield.Organic, $"Fundição de {r.ItemId} deve retornar Organic == 0.");
            }
        }

        [Test]
        public void PlayableShips_AllCatalogShips_HaveZeroUnlockOrganic()
        {
            var ships = PlayableShipCatalog.GetAll();
            Assert.GreaterOrEqual(ships.Count, 11, "Catálogo deve conter ao menos as 11 naves da Armada.");

            for (int i = 0; i < ships.Count; i++)
            {
                var s = ships[i];
                Assert.AreEqual(0, s.UnlockOrganic, $"Nave {s.ShipId} deve ter UnlockOrganic == 0.");
            }
        }

        [Test]
        public void HangarBattleFleet_BuildAndUpgradeCosts_HaveZeroOrganic()
        {
            var ships = PlayableShipCatalog.GetAll();
            for (int i = 0; i < ships.Count; i++)
            {
                var def = ships[i];
                var buildCost = HangarBattleFleetRules.ComputeBuildCost(def);
                Assert.AreEqual(0, buildCost.Organic, $"ComputeBuildCost({def.ShipId}) deve ter Organic == 0.");

                for (int lv = 1; lv <= 5; lv++)
                {
                    var upgradeCost = HangarBattleFleetRules.ComputeUpgradeCost(def, lv);
                    Assert.AreEqual(0, upgradeCost.Organic, $"ComputeUpgradeCost({def.ShipId}, lv={lv}) deve ter Organic == 0.");
                }
            }
        }

        [Test]
        public void MotherShipEngineControl_AllSubsystemUpgrades_HaveZeroOrganicCost()
        {
            var ship = new StarshipState();
            var upgrades = new BaseUpgradeManager();
            var inv = new InventorySystem();
            var resources = new ResourceMineSystem();

            foreach (ShipSubsystemType subsystem in new[]
            {
                ShipSubsystemType.WarpDrive,
                ShipSubsystemType.FuelTank,
                ShipSubsystemType.ReactorStabilizer,
                ShipSubsystemType.PlanetaryShield
            })
            {
                for (int step = 0; step < 5; step++)
                {
                    var preview = MotherShipEngineControlSystem.GetSubsystemPreview(ship, upgrades, inv, resources, subsystem);
                    Assert.AreEqual(0, preview.OrganicCost, $"Subsistema {subsystem} (Nv.{preview.CurrentLevel}) deve ter OrganicCost == 0.");

                    if (preview.IsMaxLevel) break;

                    // Garante que avança de nível com OrganicMatter == 0 e sem consumir Orgânica.
                    inv.Gold = preview.GoldCost + 10;
                    resources.Metals = preview.MetalsCost + 10;
                    resources.Minerals = preview.MineralsCost + 10;
                    resources.OrganicMatter = 5;

                    bool ok = MotherShipEngineControlSystem.TryUpgradeSubsystem(ship, upgrades, inv, resources, subsystem, out var res);
                    Assert.IsTrue(ok && res.Ok, $"Upgrade de {subsystem} deveria funcionar sem gastar Orgânica: {res.MessagePt}");
                    Assert.AreEqual(5, resources.OrganicMatter, $"Upgrade de {subsystem} não pode consumir Matéria Orgânica.");
                }
            }
        }

        [Test]
        public void BaseUpgradeManager_All6Modules_HaveZeroBaseAndNextOrganicCost()
        {
            Assert.AreEqual(6, BaseUpgradeManager.Catalog.Count, "BaseUpgradeManager deve conter exatamente 6 módulos.");
            var mgr = new BaseUpgradeManager();

            foreach (var kv in BaseUpgradeManager.Catalog)
            {
                Assert.AreEqual(0, kv.Value.BaseOrganicCost, $"Módulo {kv.Key} deve ter BaseOrganicCost == 0.");
                var next = mgr.GetNextUpgradeCost(kv.Key);
                Assert.AreEqual(0, next.organicCost, $"GetNextUpgradeCost({kv.Key}) deve retornar organicCost == 0.");
            }
        }

        [Test]
        public void BaseBuildingCatalog_AllBuildings_HaveZeroOrganicCostAndFormatOmitsOrg()
        {
            var all = BaseBuildingCatalog.AllIncludingDefenses();
            Assert.Greater(all.Count, 0);

            for (int i = 0; i < all.Count; i++)
            {
                var def = all[i];
                Assert.AreEqual(0, def.Cost.Organic, $"Prédio {def.Id} deve ter Cost.Organic == 0.");

                string formatted = BaseBuildingCatalog.FormatCost(def.Cost);
                Assert.IsFalse(formatted.IndexOf("Org", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"FormatCost({def.Id}) não deve exibir 'Org': '{formatted}'");

                var refund = BasePlacementRules.ComputeDemolishRefund(def);
                Assert.AreEqual(0, refund.Organic, $"Reembolso de demolição de {def.Id} deve ter Organic == 0.");
            }
        }

        [Test]
        public void ResourceMineSystem_MineUpgradeIsZeroOrganic_WhileBioWorkerRecruitmentStillRequiresOrganic()
        {
            var mine = new ResourceMineSystem();

            for (int level = 1; level <= 4; level++)
            {
                var upg = mine.GetUpgradeMineCost(level);
                Assert.AreEqual(0, upg.organic, $"Upgrade da mina (Nv.{level}) deve ter organic == 0.");
            }

            var beingCost = mine.GetRecruitCost(MinerKind.Being);
            Assert.Greater(beingCost.organic, 0, "Recrutamento de MinerKind.Being (ser vivo) ainda deve exigir Matéria Orgânica.");
        }

        [Test]
        public void BarracksAndFleetSystem_StarshipsAreZeroOrganic_WhileLivingTroopsStillRequireOrganic()
        {
            foreach (StarshipClass shipClass in new[]
            {
                StarshipClass.Mothership,
                StarshipClass.TroopTransport,
                StarshipClass.ResourceFreighter
            })
            {
                var shipCost = BarracksAndFleetSystem.GetShipBuildCost(shipClass);
                Assert.AreEqual(0, shipCost.organic, $"Construção de {shipClass} deve ter organic == 0.");
            }

            var cloneCost = BarracksAndFleetSystem.GetTroopCost(TroopOriginKind.BiologicalClone);
            Assert.Greater(cloneCost.organic, 0, "BiologicalClone ainda deve exigir Matéria Orgânica.");

            var mutantCost = BarracksAndFleetSystem.GetTroopCost(TroopOriginKind.SporeMutant);
            Assert.Greater(mutantCost.organic, 0, "SporeMutant ainda deve exigir Matéria Orgânica.");
        }

        [Test]
        public void OrbitalFleetCombatSystem_HangarUpgradeBuildAndUpgradeCosts_HaveZeroOrganic()
        {
            foreach (CombatShipRole role in new[]
            {
                CombatShipRole.InfantryFighter,
                CombatShipRole.TankBomber,
                CombatShipRole.LongRangeArtillery
            })
            {
                var buildCost = HangarFleetManager.GetCombatShipBuildCost(role);
                Assert.AreEqual(0, buildCost.organic, $"GetCombatShipBuildCost({role}) deve ter organic == 0.");
            }

            for (int tier = 1; tier <= 3; tier++)
            {
                var upgCost = HangarFleetManager.GetShipUpgradeCost(tier);
                Assert.AreEqual(0, upgCost.organic, $"GetShipUpgradeCost(tier={tier}) deve ter organic == 0.");
            }

            // Hangar floor upgrade (1->2->3) deve funcionar com OrganicMatter == 0 e preservar saldo positivo.
            var hangar = new HangarFleetManager();
            var resources = new ResourceMineSystem { Metals = 200, Minerals = 200, OrganicMatter = 9 };
            var inv = new InventorySystem { Gold = 5000 };

            Assert.IsTrue(hangar.UpgradeHangarFloor(BarracksAndFleetSystem.MainBasePlanetId, resources, inv, out string reason1), reason1);
            Assert.AreEqual(2, hangar.HangarLevel);
            Assert.AreEqual(9, resources.OrganicMatter, "Evolução do Hangar não pode consumir Matéria Orgânica.");

            Assert.IsTrue(hangar.UpgradeHangarFloor(BarracksAndFleetSystem.MainBasePlanetId, resources, inv, out string reason2), reason2);
            Assert.AreEqual(3, hangar.HangarLevel);
            Assert.AreEqual(9, resources.OrganicMatter, "Evolução do Hangar não pode consumir Matéria Orgânica.");
        }

        [Test]
        public void PlanetConquestManager_ColonyUpgradeCost_HasZeroOrganic()
        {
            for (int level = 1; level <= 5; level++)
            {
                var cost = PlanetConquestManager.GetColonyUpgradeCost(level);
                Assert.AreEqual(0, cost.organic, $"GetColonyUpgradeCost(lv={level}) deve ter organic == 0.");
            }
        }

        [Test]
        public void CraftingEngine_AllRecipes_ContainZeroResOrganicIngredients()
        {
            Assert.Greater(CraftingEngine.Recipes.Count, 0, "CraftingEngine.Recipes não pode estar vazio.");

            for (int i = 0; i < CraftingEngine.Recipes.Count; i++)
            {
                var recipe = CraftingEngine.Recipes[i];
                if (recipe.Ingredients == null) continue;
                for (int j = 0; j < recipe.Ingredients.Count; j++)
                {
                    Assert.AreNotEqual("res_organic", recipe.Ingredients[j].ItemId,
                        $"Receita de crafting '{recipe.RecipeId}' não deve usar 'res_organic'.");
                }
            }
        }
    }
}
