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
    /// Valida o sistema completo da **Forja Espacial**, **Blueprints de Nave**, **Drops de Monstros/Chefes/Naves Orbitais**,
    /// **11 Artes AAA + USS** e os **4 Sub-Modais** do <see cref="ShipForgeModalView"/> integrados ao <see cref="HangarInteriorRuntimeController"/>.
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

            var seenItemIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenBpIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < recipes.Count; i++)
            {
                var r = recipes[i];
                Assert.IsTrue(seenItemIds.Add(r.ItemId), $"ItemId duplicado na Forja: {r.ItemId}");

                var itemDef = ItemCatalog.Get(r.ItemId);
                Assert.IsNotNull(itemDef, $"Item da receita ausente no ItemCatalog: {r.ItemId}");
                Assert.IsTrue(MothershipLoadoutSystem.IsExclusiveShipEquipment(itemDef),
                    $"Item {r.ItemId} deve ser equipamento exclusivo da Nave-Mãe.");
                Assert.Greater(r.MetalsCost, 0);
                Assert.Greater(r.MineralsCost, 0);
                Assert.Greater(r.OrganicCost, 0);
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

            // Zera recursos para testar bloqueio por falta de materiais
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

            var failRes = session.ForgeShipModule(itemId, autoEquip: false);
            Assert.IsFalse(failRes.Ok, "Forja deve falhar sem Metais/Minerais/Orgânica/SOB suficientes.");

            // Adiciona materiais exatos + folga
            session.ResourceMine.AddResource(PlanetResourceType.Metals, recipe.MetalsCost + 5, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, recipe.MineralsCost + 4, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, recipe.OrganicCost + 3, session.Inventory);
            session.Inventory.Gold = recipe.SovereignsCost + 50;

            int beforeQty = session.Inventory.GetCount(itemId);
            var okRes = session.ForgeShipModule(itemId, autoEquip: false);
            Assert.IsTrue(okRes.Ok, $"Forja de módulo T1 deveria ter sucesso: {okRes.Message}");
            Assert.AreEqual(beforeQty + 1, session.Inventory.GetCount(itemId));
            Assert.AreEqual(5, session.ResourceMine.Metals);
            Assert.AreEqual(4, session.ResourceMine.Minerals);
            Assert.AreEqual(3, session.ResourceMine.OrganicMatter);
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

            // Dá recursos fartos, mas sem Blueprint
            session.ResourceMine.AddResource(PlanetResourceType.Metals, recipe.MetalsCost + 20, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, recipe.MineralsCost + 20, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, recipe.OrganicCost + 20, session.Inventory);
            session.Inventory.Gold = recipe.SovereignsCost + 500;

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
            Assert.AreEqual(itemId, session.GetOrCreateMothershipLoadout().GetEquippedId(MothershipSlotType.Weapon));
        }

        [Test]
        public void Forge_DuplicateBlueprintRecycle_GrantsResourcesAndSovereigns()
        {
            var session = new GameSession();
            var recipe = ShipForgeBlueprintSystem.GetRecipeByBlueprintId("bp_ship_wpn_rail_missiles");
            Assert.IsNotNull(recipe);

            Assert.IsTrue(session.Inventory.AddItem(recipe.BlueprintItemId, 2));

            // Não pode reciclar antes de decodificar a primeira cópia
            var earlyRecycle = session.RecycleDuplicateShipBlueprint(recipe.BlueprintItemId);
            Assert.IsFalse(earlyRecycle.Ok);

            // Decodifica 1 cópia
            var dec = session.UnlockShipForgeBlueprint(recipe.BlueprintItemId);
            Assert.IsTrue(dec.Ok);
            Assert.AreEqual(1, session.Inventory.GetCount(recipe.BlueprintItemId));

            int metals0 = session.ResourceMine.Metals;
            int minerals0 = session.ResourceMine.Minerals;
            int organic0 = session.ResourceMine.OrganicMatter;
            int gold0 = session.Inventory.Gold;

            // Recicla a cópia extra
            var rec = session.RecycleDuplicateShipBlueprint(recipe.BlueprintItemId);
            Assert.IsTrue(rec.Ok, rec.Message);
            Assert.AreEqual(0, session.Inventory.GetCount(recipe.BlueprintItemId));
            Assert.AreEqual(metals0 + recipe.RecycleMetals, session.ResourceMine.Metals);
            Assert.AreEqual(minerals0 + recipe.RecycleMinerals, session.ResourceMine.Minerals);
            Assert.AreEqual(organic0 + recipe.RecycleOrganic, session.ResourceMine.OrganicMatter);
            Assert.AreEqual(gold0 + recipe.RecycleSovereigns, session.Inventory.Gold);
        }

        [Test]
        public void Drops_MonsterAndOrbitalBlueprintRules_FollowLevelAndRankTiers()
        {
            // Soldados Nv.1 e Nv.2 nunca dropam Blueprint
            Assert.AreEqual(0f, ShipBlueprintDropRules.ComputeMonsterBlueprintDropChance(1, MonsterCombatRank.Soldier, 2f));
            Assert.AreEqual(0f, ShipBlueprintDropRules.ComputeMonsterBlueprintDropChance(2, MonsterCombatRank.Soldier, 2f));

            var rng = new System.Random(1337);
            for (int i = 0; i < 200; i++)
                Assert.IsNull(ShipBlueprintDropRules.RollMonsterBlueprintDrop(1, MonsterCombatRank.Soldier, rng, 2f));

            // Soldados Nv.5 dropam somente Raros
            int rareHits = 0;
            for (int i = 0; i < 800; i++)
            {
                var d = ShipBlueprintDropRules.RollMonsterBlueprintDrop(5, MonsterCombatRank.Soldier, rng, 2.0f);
                if (d == null) continue;
                rareHits++;
                Assert.IsTrue(ShipForgeBlueprintSystem.IsBlueprintItem(d.ItemId));
                Assert.AreEqual(EquipmentRarityTier.Rare, d.RarityTier);
            }
            Assert.Greater(rareHits, 5, "Soldados Nv.5 devem dropar Blueprints Raros estatisticamente.");

            // Chefes Únicos Nv.15 dropam Raros, Épicos e Lendários com alta taxa (inclusive via MonsterBestiaryCodex)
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
            Assert.Greater(bossTotal, 80, "Chefes Únicos devem dropar Blueprints com frequência alta (~52% base).");
            Assert.Greater(bossEpic, 15);
            Assert.Greater(bossLeg, 20);

            // Naves inimigas orbitais também dropam Blueprints escalando por classe
            int orbitalHits = 0;
            for (int i = 0; i < 120; i++)
            {
                var od = ShipBlueprintDropRules.RollOrbitalShipBlueprintDrop(isBoss: true, isElite: true, planetDangerTier: 3, rng: rng, luckMultiplier: 1.2f);
                if (od != null && ShipForgeBlueprintSystem.IsBlueprintItem(od.ItemId))
                    orbitalHits++;
            }
            Assert.Greater(orbitalHits, 55, "Dreadnoughts orbitais Boss devem dropar Blueprints com alta frequência (~68% base).");
        }

        [Test]
        public void ArtAndUi_All11ShipForgeTexturesStyleSheetAnd4SubModals_LoadAndCycleCleanly()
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

            // Cicla pelos 4 Sub-Modais AAA e valida HandleEscape fechando o sub-modal primeiro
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
            ctrl.ShipForgeModal.CloseSubModal();

            ctrl.ShipForgeModal.OpenDropGuideModal();
            Assert.IsTrue(ctrl.ShipForgeModal.IsAnySubModalOpen);
            ctrl.ShipForgeModal.HandleEscape();
            Assert.IsFalse(ctrl.ShipForgeModal.IsAnySubModalOpen);

            // Segundo Escape fecha o painel da Forja Espacial
            ctrl.ShipForgeModal.HandleEscape();
            Assert.IsFalse(ctrl.IsShipForgeModalOpen);
        }
    }
}
