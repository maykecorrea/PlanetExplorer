using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida o sistema completo da **Forja Espacial**, **Blueprints de Nave**, **Deltas de Equipamento**,
    /// **Fundição de Sobressalentes**, **Reciclagem em Lote**, **Drops de Monstros/Chefes/Naves Orbitais**,
    /// **12 Artes AAA + USS** e os **5 Sub-Modais** do <see cref="ShipForgeModalView"/> integrados ao <see cref="HangarInteriorRuntimeController"/>.
    /// </summary>
    public class ShipForgeAndBlueprintDropTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null)
                    UnityEngine.Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();

            foreach (string name in new[]
            {
                "hangar_360_interior_Room3D",
                "Hangar360_LightsAndVfx",
                "Hangar360_InteractableStations",
                "Hangar360_HeroActor",
                "ShipForgeModal_UIDoc"
            })
            {
                var go = GameObject.Find(name);
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Catalog_All13ShipRecipesAnd9Blueprints_ExistWithValidIconsAnd3DShapes()
        {
            var recipes = ShipForgeBlueprintSystem.GetAllRecipes();
            Assert.AreEqual(13, recipes.Count, "A Forja Espacial deve conter todos os 13 módulos exclusivos da Nave-Mãe.");
            Assert.AreEqual(9, ShipForgeBlueprintSystem.GetTotalBlueprintCount(), "Devem existir exatamente 9 módulos avançados trancados por Blueprint.");

            // Garante cobertura 100% de TODO o catálogo oficial de equipamentos de nave
            var officialCatalog = MothershipLoadoutSystem.GetOfficialShipModuleCatalog();
            Assert.AreEqual(13, officialCatalog.Count);
            for (int i = 0; i < officialCatalog.Count; i++)
            {
                Assert.IsNotNull(ShipForgeBlueprintSystem.GetRecipeByItemId(officialCatalog[i].Id),
                    $"Equipamento oficial de nave {officialCatalog[i].Id} precisa ter receita na Forja Espacial.");
            }

            var seenItemIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenBpIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < recipes.Count; i++)
            {
                var r = recipes[i];
                Assert.IsTrue(seenItemIds.Add(r.ItemId), $"ItemId duplicado na Forja: {r.ItemId}");

                // Zero wording de "comprar" / "buy" nas receitas
                Assert.IsFalse((r.DropSourcePt ?? "").IndexOf("comprar", StringComparison.OrdinalIgnoreCase) >= 0);
                Assert.IsFalse((r.DropSourceEn ?? "").IndexOf("buy", StringComparison.OrdinalIgnoreCase) >= 0);

                var itemDef = ItemCatalog.Get(r.ItemId);
                Assert.IsNotNull(itemDef, $"Item da receita ausente no ItemCatalog: {r.ItemId}");
                Assert.IsTrue(MothershipLoadoutSystem.IsExclusiveShipEquipment(itemDef),
                    $"Item {r.ItemId} deve ser equipamento exclusivo da Nave-Mãe.");
                Assert.Greater(r.MetalsCost, 0);
                Assert.Greater(r.MineralsCost, 0);
                Assert.AreEqual(0, r.OrganicCost, $"Receita {r.ItemId} não deve exigir Matéria Orgânica (uso exclusivo de tropas).");
                Assert.AreEqual(0, r.RecycleOrganic, $"Receita {r.ItemId} não deve devolver Matéria Orgânica na reciclagem.");
                Assert.Greater(r.SovereignsCost, 0);

                if (r.RequiresBlueprint)
                {
                    Assert.IsTrue(seenBpIds.Add(r.BlueprintItemId), $"Blueprint duplicado: {r.BlueprintItemId}");
                    var bpDef = ItemCatalog.Get(r.BlueprintItemId);
                    Assert.IsNotNull(bpDef, $"Blueprint ausente no ItemCatalog: {r.BlueprintItemId}");
                    Assert.AreEqual(ItemCategory.MonsterDrop, bpDef.Category,
                        $"Blueprint {r.BlueprintItemId} deve usar ItemCategory.MonsterDrop para não poluir lista de módulos equipáveis.");
                    Assert.IsFalse(MothershipLoadoutSystem.IsExclusiveShipEquipment(bpDef),
                        $"Blueprint {r.BlueprintItemId} não pode ser confundido com peça equipável da nave.");
                    Assert.IsNotNull(Resources.Load<Texture2D>(bpDef.ThumbnailResourcePath),
                        $"Ícone do Blueprint ausente em Resources/{bpDef.ThumbnailResourcePath}");
                    Assert.AreEqual(Item3DMockShape.GemCrystal, Item3DMockCatalog.ResolveMockShape(bpDef),
                        $"Blueprint {r.BlueprintItemId} deve usar forma 3D cristal/holograma no chão.");
                }
            }
        }

        [Test]
        public void Forge_BaseTier1Module_ConsumesMaterialsAndAddsItemToInventory()
        {
            var session = new GameSession();
            string itemId = "ship_wpn_twin_laser";
            var recipe = ShipForgeBlueprintSystem.GetRecipeByItemId(itemId);
            Assert.IsNotNull(recipe);
            Assert.IsFalse(recipe.RequiresBlueprint);

            // Zera recursos para testar bloqueio e cálculo exato de faltas
            session.Inventory.Gold = 0;
            session.ResourceMine.Metals = 0;
            session.ResourceMine.Minerals = 0;
            session.ResourceMine.OrganicMatter = 0;
            int beforeInvMetals = session.Inventory.GetCount("res_metals");
            if (beforeInvMetals > 0) session.Inventory.RemoveItem("res_metals", beforeInvMetals);
            int beforeInvMinerals = session.Inventory.GetCount("res_minerals");
            if (beforeInvMinerals > 0) session.Inventory.RemoveItem("res_minerals", beforeInvMinerals);
            int beforeInvOrganic = session.Inventory.GetCount("res_organic");
            if (beforeInvOrganic > 0) session.Inventory.RemoveItem("res_organic", beforeInvOrganic);

            var shortfall = ShipForgeBlueprintSystem.ComputeMaterialShortfall(recipe, session.ResourceMine, session.Inventory);
            Assert.IsFalse(shortfall.HasAll);
            Assert.AreEqual(recipe.MetalsCost, shortfall.MissingMetals);
            Assert.AreEqual(recipe.MineralsCost, shortfall.MissingMinerals);
            Assert.AreEqual(0, shortfall.MissingOrganic);
            Assert.AreEqual(recipe.SovereignsCost, shortfall.MissingSovereigns);
            Assert.AreEqual(0, ShipForgeBlueprintSystem.CountCraftableRecipes(session.Hangar, session.ResourceMine, session.Inventory));

            var failRes = session.ForgeShipModule(itemId, autoEquip: false);
            Assert.IsFalse(failRes.Ok, "Forja deve falhar sem Metais/Minerais/SOB suficientes.");
            Assert.IsFalse((failRes.Message ?? "").IndexOf("Orgân", StringComparison.OrdinalIgnoreCase) >= 0,
                $"Mensagem de erro da Forja não deve mencionar Matéria Orgânica: '{failRes.Message}'");
            Assert.IsFalse((failRes.Message ?? "").IndexOf("Organic", StringComparison.OrdinalIgnoreCase) >= 0,
                $"Mensagem de erro da Forja não deve mencionar Organic: '{failRes.Message}'");

            // Adiciona materiais exatos + folga (e saldo de Orgânica apenas para confirmar que não é tocado)
            session.ResourceMine.AddResource(PlanetResourceType.Metals, recipe.MetalsCost + 5, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, recipe.MineralsCost + 4, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, 3, session.Inventory);
            session.Inventory.Gold = recipe.SovereignsCost + 50;
            int orgBeforeCraft = session.ResourceMine.OrganicMatter;
            int invOrgBeforeCraft = session.Inventory.GetCount("res_organic");

            Assert.IsTrue(ShipForgeBlueprintSystem.ComputeMaterialShortfall(recipe, session.ResourceMine, session.Inventory).HasAll);
            Assert.GreaterOrEqual(ShipForgeBlueprintSystem.CountCraftableRecipes(session.Hangar, session.ResourceMine, session.Inventory), 1);

            int beforeQty = session.Inventory.GetCount(itemId);
            var okRes = session.ForgeShipModule(itemId, autoEquip: false);
            Assert.IsTrue(okRes.Ok, $"Forja de módulo T1 deveria ter sucesso: {okRes.Message}");
            Assert.AreEqual(beforeQty + 1, session.Inventory.GetCount(itemId));
            Assert.AreEqual(5, session.ResourceMine.Metals);
            Assert.AreEqual(4, session.ResourceMine.Minerals);
            Assert.AreEqual(orgBeforeCraft, session.ResourceMine.OrganicMatter, "Forja não deve consumir Matéria Orgânica.");
            Assert.AreEqual(invOrgBeforeCraft, session.Inventory.GetCount("res_organic"), "Forja não deve remover res_organic do inventário.");
            Assert.AreEqual(50, session.Inventory.Gold);
            Assert.AreEqual(1, session.Hangar.ShipForgeTotalCrafted);
        }

        [Test]
        public void Forge_BlueprintLockedLegendaryModule_RequiresUnlockThenForgesAndAutoEquips()
        {
            var session = new GameSession();
            string itemId = "ship_wpn_nova_plasma_cannon";
            var recipe = ShipForgeBlueprintSystem.GetRecipeByItemId(itemId);
            Assert.IsNotNull(recipe);
            Assert.IsTrue(recipe.RequiresBlueprint);

            // Dá recursos fartos (sem precisar de Matéria Orgânica), mas sem Blueprint
            Assert.AreEqual(0, recipe.OrganicCost);
            session.ResourceMine.AddResource(PlanetResourceType.Metals, recipe.MetalsCost + 20, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, recipe.MineralsCost + 20, session.Inventory);
            session.Inventory.Gold = recipe.SovereignsCost + 500;
            int orgBeforeLeg = session.ResourceMine.OrganicMatter;

            Assert.IsFalse(ShipForgeBlueprintSystem.IsRecipeUnlocked(session.Hangar, recipe));
            var blocked = session.ForgeShipModule(itemId, autoEquip: true);
            Assert.IsFalse(blocked.Ok, "Módulo Lendário não pode ser forjado antes de decodificar o Blueprint.");

            // Sem Blueprint na bolsa, decodificar deve falhar
            var noBp = session.UnlockShipForgeBlueprint(recipe.BlueprintItemId);
            Assert.IsFalse(noBp.Ok);

            // Entrega o Blueprint na bolsa e decodifica
            Assert.IsTrue(session.Inventory.AddItem(recipe.BlueprintItemId, 1));
            Assert.AreEqual(1, ShipForgeBlueprintSystem.CountUndecodedBlueprintsInInventory(session.Hangar, session.Inventory));

            var unlocked = session.UnlockShipForgeBlueprint(recipe.BlueprintItemId);
            Assert.IsTrue(unlocked.Ok, unlocked.Message);
            Assert.IsTrue(ShipForgeBlueprintSystem.IsRecipeUnlocked(session.Hangar, recipe));
            Assert.AreEqual(0, session.Inventory.GetCount(recipe.BlueprintItemId));
            Assert.AreEqual(1, ShipForgeBlueprintSystem.GetUnlockedBlueprintCount(session.Hangar));

            // Agora forja com autoEquip = true
            var crafted = session.ForgeShipModule(itemId, autoEquip: true);
            Assert.IsTrue(crafted.Ok, crafted.Message);
            Assert.IsTrue(crafted.AutoEquipped, "Módulo deveria ter sido equipado automaticamente na Nave-Mãe.");
            Assert.AreEqual(orgBeforeLeg, session.ResourceMine.OrganicMatter, "Forja Lendária não deve consumir Matéria Orgânica.");
            Assert.AreEqual(itemId, session.GetOrCreateMothershipLoadout().GetEquippedId(MothershipSlotType.Weapon));
        }

        [Test]
        public void Forge_DuplicateBlueprintRecycle_SingleAndBatch_PreservesUndecodedBlueprints()
        {
            var session = new GameSession();
            var recipe = ShipForgeBlueprintSystem.GetRecipeByBlueprintId("bp_ship_wpn_rail_missiles");
            var lockedRecipe = ShipForgeBlueprintSystem.GetRecipeByBlueprintId("bp_ship_warp_tachyon_core");
            Assert.IsNotNull(recipe);
            Assert.IsNotNull(lockedRecipe);

            Assert.IsTrue(session.Inventory.AddItem(recipe.BlueprintItemId, 3));
            Assert.IsTrue(session.Inventory.AddItem(lockedRecipe.BlueprintItemId, 1));

            // Não pode reciclar antes de decodificar a primeira cópia
            var earlyRecycle = session.RecycleDuplicateShipBlueprint(recipe.BlueprintItemId);
            Assert.IsFalse(earlyRecycle.Ok);
            Assert.AreEqual(0, ShipForgeBlueprintSystem.CountDuplicateBlueprintsInInventory(session.Hangar, session.Inventory));

            // Decodifica 1 cópia de rail_missiles (sobram 2 extras; tachyon_core permanece não decodificado)
            var dec = session.UnlockShipForgeBlueprint(recipe.BlueprintItemId);
            Assert.IsTrue(dec.Ok);
            Assert.AreEqual(2, session.Inventory.GetCount(recipe.BlueprintItemId));
            Assert.AreEqual(2, ShipForgeBlueprintSystem.CountDuplicateBlueprintsInInventory(session.Hangar, session.Inventory));

            int metals0 = session.ResourceMine.Metals;
            int minerals0 = session.ResourceMine.Minerals;
            int organic0 = session.ResourceMine.OrganicMatter;
            int gold0 = session.Inventory.Gold;

            // Recicla 1 cópia individual
            var rec = session.RecycleDuplicateShipBlueprint(recipe.BlueprintItemId);
            Assert.IsTrue(rec.Ok, rec.Message);
            Assert.AreEqual(1, session.Inventory.GetCount(recipe.BlueprintItemId));
            Assert.AreEqual(metals0 + recipe.RecycleMetals, session.ResourceMine.Metals);
            Assert.AreEqual(minerals0 + recipe.RecycleMinerals, session.ResourceMine.Minerals);
            Assert.AreEqual(0, recipe.RecycleOrganic);
            Assert.AreEqual(0, rec.RecycledOrganic);
            Assert.AreEqual(organic0, session.ResourceMine.OrganicMatter, "Reciclagem de Blueprint não deve alterar Matéria Orgânica.");
            Assert.AreEqual(gold0 + recipe.RecycleSovereigns, session.Inventory.Gold);

            // Recicla em lote a cópia extra restante — sem tocar no Blueprint ainda não decodificado!
            var batch = ShipForgeBlueprintSystem.TryRecycleAllDuplicateBlueprints(session.Hangar, session.ResourceMine, session.Inventory);
            Assert.IsTrue(batch.Ok, batch.Message);
            Assert.AreEqual(1, batch.RecycledCount);
            Assert.AreEqual(0, batch.RecycledOrganic);
            Assert.AreEqual(organic0, session.ResourceMine.OrganicMatter, "Reciclagem em lote não deve alterar Matéria Orgânica.");
            Assert.AreEqual(0, session.Inventory.GetCount(recipe.BlueprintItemId));
            Assert.AreEqual(1, session.Inventory.GetCount(lockedRecipe.BlueprintItemId),
                "Reciclagem em lote nunca pode consumir Blueprint ainda não decodificado.");
        }

        [Test]
        public void Forge_UpgradeDeltaAndSpareModuleSmelting_ComputeAccurateGainsAndReturn45Percent()
        {
            var session = new GameSession();
            var loadout = session.GetOrCreateMothershipLoadout();
            loadout.SetEquippedId(MothershipSlotType.Weapon, "ship_wpn_twin_laser");

            // Comparação T1 -> T4 Lendário mostra ganho claro de PC e ATQ
            var delta = ShipForgeBlueprintSystem.ComputeUpgradeDelta(loadout, "ship_wpn_nova_plasma_cannon");
            Assert.IsTrue(delta.Valid);
            Assert.IsTrue(delta.IsUpgrade);
            Assert.IsFalse(delta.IsSameAsEquipped);
            Assert.Greater(delta.CombatPowerDelta, 0);
            Assert.Greater(delta.AttackDelta, 15f);
            Assert.Greater(delta.CritPercentDelta, 10f);
            var chips = ShipForgeBlueprintSystem.FormatUpgradeDeltaChips(delta, english: false);
            Assert.GreaterOrEqual(chips.Count, 3);

            // Mesmo módulo equipado tem delta 0 e flag IsSameAsEquipped
            var sameDelta = ShipForgeBlueprintSystem.ComputeUpgradeDelta(loadout, "ship_wpn_twin_laser");
            Assert.IsTrue(sameDelta.IsSameAsEquipped);
            Assert.AreEqual(0, sameDelta.CombatPowerDelta);

            // Fundição de cópia sobressalente devolve 45% dos recursos (zero Matéria Orgânica) sem desequipar o instalado
            Assert.IsTrue(session.Inventory.AddItem("ship_wpn_twin_laser", 1));
            var yield = ShipForgeBlueprintSystem.GetModuleSmeltYield("ship_wpn_twin_laser");
            Assert.IsTrue(yield.Valid);
            Assert.AreEqual(0, yield.Organic, "Fundição de módulo não deve devolver Matéria Orgânica.");
            int m0 = session.ResourceMine.Metals;
            int min0 = session.ResourceMine.Minerals;
            int org0 = session.ResourceMine.OrganicMatter;
            int g0 = session.Inventory.Gold;

            var smelt = ShipForgeBlueprintSystem.TrySmeltSpareShipModule(session.ResourceMine, session.Inventory, "ship_wpn_twin_laser");
            Assert.IsTrue(smelt.Ok, smelt.Message);
            Assert.AreEqual(0, session.Inventory.GetCount("ship_wpn_twin_laser"));
            Assert.AreEqual("ship_wpn_twin_laser", loadout.GetEquippedId(MothershipSlotType.Weapon),
                "Fundir cópia sobressalente não pode remover o módulo equipado.");
            Assert.AreEqual(m0 + yield.Metals, session.ResourceMine.Metals);
            Assert.AreEqual(min0 + yield.Minerals, session.ResourceMine.Minerals);
            Assert.AreEqual(org0, session.ResourceMine.OrganicMatter, "Fundição não deve alterar Matéria Orgânica.");
            Assert.AreEqual(g0 + yield.Sovereigns, session.Inventory.Gold);
        }

        [Test]
        public void Drops_MonsterAndOrbitalBlueprintRules_FollowLevelAndRankTiers()
        {
            // Escala global de drop de Blueprints (-59% exato: 0.41f)
            Assert.AreEqual(0.41f, ShipBlueprintDropRules.BlueprintDropRateScale, 1e-4f);

            // Soldados Nv.1 e Nv.2 nunca dropam Blueprint
            Assert.AreEqual(0f, ShipBlueprintDropRules.ComputeMonsterBlueprintDropChance(1, MonsterCombatRank.Soldier, 2f));
            Assert.AreEqual(0f, ShipBlueprintDropRules.ComputeMonsterBlueprintDropChance(2, MonsterCombatRank.Soldier, 2f));

            // Chances exatas pós-escala (-59%) em monstros terrestres
            Assert.AreEqual((0.028f + 2 * 0.0022f) * 0.41f, ShipBlueprintDropRules.ComputeMonsterBlueprintDropChance(5, MonsterCombatRank.Soldier, 1.0f), 1e-4f);
            Assert.AreEqual(0.18f * 0.41f, ShipBlueprintDropRules.ComputeMonsterBlueprintDropChance(30, MonsterCombatRank.Soldier, 2.5f), 1e-4f);
            Assert.AreEqual(0.22f * 0.41f, ShipBlueprintDropRules.ComputeMonsterBlueprintDropChance(10, MonsterCombatRank.General, 1.0f), 1e-4f);
            Assert.AreEqual(0.55f * 0.41f, ShipBlueprintDropRules.ComputeMonsterBlueprintDropChance(10, MonsterCombatRank.General, 2.5f), 1e-4f);
            Assert.AreEqual(0.52f * 0.41f, ShipBlueprintDropRules.ComputeMonsterBlueprintDropChance(15, MonsterCombatRank.UniqueBoss, 1.0f), 1e-4f);
            Assert.AreEqual(0.92f * 0.41f, ShipBlueprintDropRules.ComputeMonsterBlueprintDropChance(15, MonsterCombatRank.UniqueBoss, 2.5f), 1e-4f);

            // Chances exatas pós-escala (-59%) em naves inimigas orbitais
            Assert.AreEqual(0.08f * 0.41f, ShipBlueprintDropRules.ComputeOrbitalShipBlueprintDropChance(isBoss: false, isElite: false, luckMultiplier: 1.0f), 1e-4f);
            Assert.AreEqual(0.24f * 0.41f, ShipBlueprintDropRules.ComputeOrbitalShipBlueprintDropChance(isBoss: false, isElite: true, luckMultiplier: 1.0f), 1e-4f);
            Assert.AreEqual(0.68f * 0.41f, ShipBlueprintDropRules.ComputeOrbitalShipBlueprintDropChance(isBoss: true, isElite: true, luckMultiplier: 1.0f), 1e-4f);
            Assert.AreEqual(0.95f * 0.41f, ShipBlueprintDropRules.ComputeOrbitalShipBlueprintDropChance(isBoss: true, isElite: true, luckMultiplier: 2.5f), 1e-4f);

            var rng = new System.Random(1337);
            for (int i = 0; i < 200; i++)
                Assert.IsNull(ShipBlueprintDropRules.RollMonsterBlueprintDrop(1, MonsterCombatRank.Soldier, rng, 2f));

            // Soldados Nv.5 dropam somente Raros (~2.66% efetivo c/ sorte 2.0x)
            int rareHits = 0;
            for (int i = 0; i < 800; i++)
            {
                var d = ShipBlueprintDropRules.RollMonsterBlueprintDrop(5, MonsterCombatRank.Soldier, rng, 2.0f);
                if (d == null) continue;
                rareHits++;
                Assert.IsTrue(ShipForgeBlueprintSystem.IsBlueprintItem(d.ItemId));
                Assert.AreEqual(EquipmentRarityTier.Rare, d.RarityTier);
            }
            Assert.GreaterOrEqual(rareHits, 4, "Soldados Nv.5 devem dropar Blueprints Raros estatisticamente.");

            // Chefes Únicos Nv.15 dropam Raros, Épicos e Lendários (~21.32% base, ~29.85% c/ sorte 1.4x, inclusive via MonsterBestiaryCodex)
            int bossTotal = 0, bossEpic = 0, bossLeg = 0;
            for (int i = 0; i < 200; i++)
            {
                var drops = MonsterBestiaryCodex.RollMonsterDrops(
                    "shroom_warden_alpha", rng, luckMultiplier: 1.4f, monsterLevel: 15, rankOverride: MonsterCombatRank.UniqueBoss);
                for (int j = 0; j < drops.Count; j++)
                {
                    if (!ShipForgeBlueprintSystem.IsBlueprintItem(drops[j].ItemId)) continue;
                    bossTotal++;
                    if (drops[j].RarityTier == EquipmentRarityTier.Epic) bossEpic++;
                    if (drops[j].RarityTier == EquipmentRarityTier.Legendary) bossLeg++;
                }
            }
            Assert.Greater(bossTotal, 30, "Chefes Únicos devem dropar Blueprints com frequência pós-escala (~21.32% base).");
            Assert.Greater(bossEpic, 8);
            Assert.Greater(bossLeg, 10);

            // Naves inimigas orbitais também dropam Blueprints escalando por classe (~27.88% base, ~33.46% c/ sorte 1.2x)
            int orbitalHits = 0;
            for (int i = 0; i < 120; i++)
            {
                var od = ShipBlueprintDropRules.RollOrbitalShipBlueprintDrop(isBoss: true, isElite: true, planetDangerTier: 3, rng: rng, luckMultiplier: 1.2f);
                if (od != null && ShipForgeBlueprintSystem.IsBlueprintItem(od.ItemId))
                    orbitalHits++;
            }
            Assert.Greater(orbitalHits, 20, "Dreadnoughts orbitais Boss devem dropar Blueprints pós-escala (~27.88% base).");
        }

        [Test]
        public void ArtAndUi_All12ShipForgeTexturesStyleSheetAnd5SubModals_LoadAndCycleCleanly()
        {
            Assert.IsNotNull(Resources.Load<StyleSheet>(ShipForgeModalView.StyleSheetResourcePath),
                $"USS ausente em Resources/{ShipForgeModalView.StyleSheetResourcePath}");

            string[] requiredTextures =
            {
                ShipForgeModalView.BgSanctumResourcePath,
                ShipForgeModalView.OuterFrameResourcePath,
                ShipForgeModalView.SubModalFrameResourcePath,
                ShipForgeModalView.CardUnlockedFrameResourcePath,
                ShipForgeModalView.CardLockedFrameResourcePath,
                ShipForgeModalView.CraftBtnResourcePath,
                ShipForgeModalView.UnlockBtnResourcePath,
                ShipForgeModalView.EmblemResourcePath,
                ShipForgeModalView.ResultBurstResourcePath,
                ShipForgeModalView.DecodeSuccessCrestResourcePath,
                ShipForgeModalView.DecodeErrorCrestResourcePath,
                ShipForgeModalView.DecodeSuccessAuraResourcePath,
                ShipForgeModalView.DecodeErrorAuraResourcePath,
                ShipForgeModalView.BlueprintRareIconPath,
                ShipForgeModalView.BlueprintEpicIconPath,
                ShipForgeModalView.BlueprintLegendaryIconPath
            };
            foreach (string path in requiredTextures)
            {
                Assert.IsNotNull(Resources.Load<Texture2D>(path), $"Arte AAA da Forja Espacial ausente em Resources/{path}");
            }

            var camGo = new GameObject("TestShipForgeCam");
            var cam = camGo.AddComponent<Camera>();
            _created.Add(camGo);

            var ctrlGo = new GameObject("TestShipForgeHangarCtrl");
            var ctrl = ctrlGo.AddComponent<HangarInteriorRuntimeController>();
            ctrl.HangarCamera = cam;
            _created.Add(ctrlGo);

            var session = new GameSession();
            ctrl.InitializeHangarRuntime(session, createHud: false);

            ctrl.OpenShipForgeModal("ship_wpn_twin_laser");
            Assert.IsTrue(ctrl.IsShipForgeModalOpen, "OpenShipForgeModal deve abrir o painel da Forja Espacial.");
            Assert.IsNotNull(ctrl.ShipForgeModal);
            Assert.AreEqual("ship_wpn_twin_laser", ctrl.ShipForgeModal.SelectedRecipeItemId);

            // Cicla pelos 6 Sub-Modais AAA e valida HandleEscape fechando o sub-modal primeiro
            ctrl.ShipForgeModal.OpenForgeConfirmModal("ship_wpn_twin_laser");
            Assert.IsTrue(ctrl.ShipForgeModal.IsAnySubModalOpen);
            ctrl.ShipForgeModal.HandleEscape();
            Assert.IsFalse(ctrl.ShipForgeModal.IsAnySubModalOpen);
            Assert.IsTrue(ctrl.IsShipForgeModalOpen, "Primeiro Escape deve fechar apenas o sub-modal ativo.");

            ctrl.ShipForgeModal.OpenForgeResultModal("ship_wpn_twin_laser", wasAutoEquipped: false);
            Assert.IsTrue(ctrl.ShipForgeModal.IsAnySubModalOpen);
            ctrl.ShipForgeModal.CloseSubModal();

            ctrl.ShipForgeModal.OpenBlueprintUnlockModal("ship_wpn_nova_plasma_cannon");
            Assert.IsTrue(ctrl.ShipForgeModal.IsAnySubModalOpen);

            // 1) Decodificação sem o Blueprint na bolsa -> abre Modal de FALHA
            var failDecode = ctrl.ShipForgeModal.ExecuteBlueprintDecode("ship_wpn_nova_plasma_cannon");
            Assert.IsFalse(failDecode.Ok, "Sem Blueprint na bolsa, decodificação deve falhar.");
            Assert.IsTrue(ctrl.ShipForgeModal.IsDecodeResultModalOpen, "Falha na decodificação deve abrir o Modal de Resultado (Falha).");
            Assert.IsFalse(ctrl.ShipForgeModal.LastDecodeResultSucceeded);
            ctrl.ShipForgeModal.HandleEscape();
            Assert.IsFalse(ctrl.ShipForgeModal.IsDecodeResultModalOpen);
            Assert.IsTrue(ctrl.IsShipForgeModalOpen);

            // 2) Decodificação com o Blueprint na bolsa -> abre Modal de SUCESSO
            session.Inventory.AddItem("bp_ship_wpn_nova_plasma_cannon", 1);
            var okDecode = ctrl.ShipForgeModal.ExecuteBlueprintDecode("ship_wpn_nova_plasma_cannon");
            Assert.IsTrue(okDecode.Ok, okDecode.Message);
            Assert.IsTrue(ctrl.ShipForgeModal.IsDecodeResultModalOpen, "Sucesso na decodificação deve abrir o Modal de Resultado (Sucesso).");
            Assert.IsTrue(ctrl.ShipForgeModal.LastDecodeResultSucceeded);
            ctrl.ShipForgeModal.HandleEscape();
            Assert.IsFalse(ctrl.ShipForgeModal.IsDecodeResultModalOpen);
            Assert.IsTrue(ctrl.IsShipForgeModalOpen);

            // 3) Tentar decodificar novamente um Blueprint já desbloqueado -> abre Modal de FALHA explicativo
            var dupDecode = ctrl.ShipForgeModal.ExecuteBlueprintDecode("ship_wpn_nova_plasma_cannon");
            Assert.IsFalse(dupDecode.Ok);
            Assert.IsTrue(ctrl.ShipForgeModal.IsDecodeResultModalOpen);
            Assert.IsFalse(ctrl.ShipForgeModal.LastDecodeResultSucceeded);
            ctrl.ShipForgeModal.CloseSubModal();

            ctrl.ShipForgeModal.OpenDropGuideModal();
            Assert.IsTrue(ctrl.ShipForgeModal.IsAnySubModalOpen);
            ctrl.ShipForgeModal.HandleEscape();
            Assert.IsFalse(ctrl.ShipForgeModal.IsAnySubModalOpen);

            ctrl.ShipForgeModal.OpenSmeltConfirmModal("ship_wpn_twin_laser");
            Assert.IsTrue(ctrl.ShipForgeModal.IsAnySubModalOpen);
            ctrl.ShipForgeModal.HandleEscape();
            Assert.IsFalse(ctrl.ShipForgeModal.IsAnySubModalOpen);

            // Escape seguinte fecha o painel da Forja Espacial
            ctrl.ShipForgeModal.HandleEscape();
            Assert.IsFalse(ctrl.IsShipForgeModalOpen);
        }

        [Test]
        public void ShipEquipmentAndForge_UseOfficialSovereignCoin_LevelShipStage_AndForgeOnly()
        {
            Assert.AreEqual(CosmicTheme.IconSovereignCoin3D, ShipEquipmentModalView.SovereignsIconResourcePath,
                "Menu da Nave deve usar a moeda oficial de Soberanos (CosmicTheme.IconSovereignCoin3D).");
            Assert.AreEqual(CosmicTheme.IconSovereignCoin3D, ShipForgeModalView.SovereignsIconPath,
                "Forja Espacial deve usar a moeda oficial de Soberanos (CosmicTheme.IconSovereignCoin3D).");
            Assert.IsNotNull(Resources.Load<Texture2D>(CosmicTheme.IconSovereignCoin3D),
                "Textura oficial icon_sovereign_coin_3d deve carregar em Resources.");

            var stageGo = new GameObject("TestShip3DStage");
            _created.Add(stageGo);
            var stage = stageGo.AddComponent<Ship3DInspectionStage>();
            stage.EnsureBuilt();
            stage.ResetOrbit();

            Assert.IsNotNull(stage.ShipPivot);
            Assert.IsNotNull(stage.StageCamera);
            float pivotPitchX = Mathf.DeltaAngle(0f, stage.ShipPivot.localEulerAngles.x);
            Assert.AreEqual(0f, pivotPitchX, 0.05f, "Nave 3D no palco deve permanecer nivelada (pitch apenas na câmera, nunca entortando o casco).");
            Assert.Greater(stage.StageCamera.transform.localPosition.y, 0.5f, "Câmera orbital deve prover a elevação de ângulo heroico.");

            var equipGo = new GameObject("TestShipEquipModal");
            _created.Add(equipGo);
            var modal = equipGo.AddComponent<ShipEquipmentModalView>();
            Assert.IsFalse(modal.IsArsenalCatalogAllowed, "Compra direta de peças no Menu da Nave deve permanecer desabilitada (somente Forja Espacial).");
        }
    }
}
