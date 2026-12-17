using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes de regressão dos Prints 9 e 13:
    /// - Print 9: Tier dedicada ÚNICO DE CHEFE (<see cref="EquipmentRarityTier.BossUnique"/>) — NUNCA vendida em lojas,
    ///   NUNCA dropa de monstros comuns/elites ou baús comuns, dropa EXCLUSIVAMENTE de Chefes.
    /// - Print 13: Remoção completa da lógica de Ombreiras (slot, item, receita, 3D, stats) mantendo os 11 espaços
    ///   reais sem ombreira e compatibilidade segura com saves legados.
    /// </summary>
    public sealed class BossUniqueAndNoShouldersTests
    {
        [Test]
        public void Print9_BossUniqueTier_CatalogMetadataLabelsAndIconsAreValid()
        {
            Assert.AreEqual(7, (int)EquipmentRarityTier.BossUnique);
            Assert.Greater((int)EquipmentRarityTier.BossUnique, (int)EquipmentRarityTier.Unique);
            Assert.AreEqual("ÚNICO DE CHEFE", BossUniqueItemRules.TierLabel(true));
            Assert.AreEqual("BOSS UNIQUE", BossUniqueItemRules.TierLabel(false));
            Assert.AreEqual("ÚNICO DE CHEFE", UniversalShopLogic.FormatRarityLabel(EquipmentRarityTier.BossUnique));
            Assert.AreEqual("★ ÚNICO DE CHEFE", MonsterBestiaryCodex.GetRarityTierLabel(EquipmentRarityTier.BossUnique));

            // Escama Trifásica (Print 9) + todos os itens exclusivos de Chefe
            var escama = ItemCatalog.Get(VaelMoraIds.EscamaTrifasicaItemId);
            Assert.IsNotNull(escama);
            Assert.AreEqual(EquipmentRarityTier.BossUnique, escama.RarityTier);
            Assert.IsTrue(escama.IsBossExclusive);
            Assert.IsTrue(escama.IsBossUnique);
            Assert.IsFalse(escama.CanBeSoldByShop);

            int bossItemCount = 0;
            foreach (string id in BossUniqueItemRules.AllBossExclusiveIds)
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, "Item BossUnique ausente no ItemCatalog: " + id);
                Assert.AreEqual(EquipmentRarityTier.BossUnique, def.RarityTier, id);
                Assert.IsTrue(def.IsBossExclusive, id);
                Assert.IsFalse(def.CanBeSoldByShop, id);
                Assert.IsFalse(string.IsNullOrEmpty(def.BossSourceSpeciesId), "Sem BossSourceSpeciesId: " + id);
                Assert.IsNotNull(Resources.Load<Texture2D>(def.GetThumbnailResourcePath()), "Ícone ausente: " + def.GetThumbnailResourcePath());
                if (!string.IsNullOrEmpty(def.ResourceModelPath))
                    Assert.IsNotNull(Resources.Load<GameObject>(def.ResourceModelPath), "Modelo 3D ausente em Resources: " + def.ResourceModelPath);
                bossItemCount++;
            }
            Assert.GreaterOrEqual(bossItemCount, 15, "Catálogo curado deve cobrir Vael-Mora + todos os 11 Chefes planetários.");
        }

        [Test]
        public void Print9_BossUniqueItems_NeverAppearForSaleInAnyShop_AndNeverQuickSellAsJunk()
        {
            var shop = new KoorDwarfMerchantSystem();
            var inv = new InventorySystem { MaxWeight = 9999f, Gold = 999999 };

            // 1) 30 dias de rotação 24h (Caverna e Sala de Máquinas) -> ZERO BossUnique (especialmente Escama Trifásica!)
            for (int day = 1; day <= 30; day++)
            {
                if (day == 16) shop.RelocateToShipEngineRoomAfterRescue();
                shop.RotateDailyCuratedStock(day, forceReroll: true);
                Assert.IsTrue(shop.IsCurrentStockValidCuratedRotation(), $"Dia {day}");
                foreach (var entry in shop.Stock)
                {
                    Assert.IsFalse(BossUniqueItemRules.IsBossExclusive(entry.ItemId),
                        $"Item BossUnique vazou para o estoque do Anão no dia {day}: {entry.ItemId}");
                }
            }

            // 2) AddStockEntry recusa, injeção manual/save legado é filtrada em BuildRows(Buy), TryBuyItem recusa e rotação invalida
            foreach (string id in BossUniqueItemRules.AllBossExclusiveIds)
            {
                var def = ItemCatalog.Get(id);
                Assert.IsFalse(KoorDwarfMerchantSystem.IsEligibleForCuratedDwarfShop(def), id);
                Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(def), "BossUnique nunca é sucata: " + id);

                int before = shop.Stock.Count;
                shop.AddStockEntry(id, 1);
                Assert.AreEqual(before, shop.Stock.Count, "AddStockEntry deve recusar BossUnique: " + id);
            }

            // Simula save legado que ainda tinha Escama Trifásica no estoque do Anão
            shop.Stock.Add(new MerchantStockEntry
            {
                ItemId = VaelMoraIds.EscamaTrifasicaItemId,
                DisplayName = "Escama Trifásica",
                MaxStock = 1,
                RemainingStock = 1,
                NormalBasePrice = 900,
                MerchantUnitPrice = 855
            });
            Assert.IsFalse(shop.IsCurrentStockValidCuratedRotation(), "Save legado com item de Boss na loja deve invalidar e rerrolar.");
            var buyRows = UniversalShopLogic.BuildRows(shop, inv, ShopModeTab.Buy, ShopCategoryFilter.All, ShopSortMode.Name, null);
            Assert.IsFalse(buyRows.Any(r => BossUniqueItemRules.IsBossExclusive(r.ItemId)), "BuildRows(Buy) deve filtrar BossUnique injetado.");
            Assert.IsFalse(shop.TryBuyItem(inv, VaelMoraIds.EscamaTrifasicaItemId, 1, out int spent, out string refuseMsg));
            Assert.AreEqual(0, spent);
            StringAssert.Contains("Único de Chefe", refuseMsg);

            // Auto-limpeza ao sincronizar o dia cósmico
            shop.EnsureCuratedStockForCosmicDay(shop.LastRotationCosmicDay);
            Assert.IsTrue(shop.IsCurrentStockValidCuratedRotation());
            Assert.IsFalse(shop.Stock.Any(e => BossUniqueItemRules.IsBossExclusive(e.ItemId)));

            // 3) Catálogos planetários, oficina da nave, 6 Tiers e baús comuns: ZERO BossUnique
            for (int t = 1; t <= 6; t++)
                Assert.IsFalse(SixTierLootAndShopCatalog.GetEquipmentIdsForTier(t, includeHeroBoundUniques: true)
                    .Any(BossUniqueItemRules.IsBossExclusive), $"GetEquipmentIdsForTier({t}) vazou BossUnique.");

            Assert.IsFalse(SixTierLootAndShopCatalog.GetDwarfShipEquipmentIds(100, 10)
                .Any(BossUniqueItemRules.IsBossExclusive));

            using (var session = new GameSession(9901))
            {
                TreasureChestCatalog.EnsureInitialized();
                foreach (var planet in session.Galaxy.Planets)
                {
                    Assert.IsFalse(SixTierLootAndShopCatalog.GetPlanetShopEquipmentIds(planet.PlanetId)
                        .Any(BossUniqueItemRules.IsBossExclusive), "Loja planetária vazou BossUnique: " + planet.PlanetId);

                    var chest = TreasureChestCatalog.GetTableForPlanet(planet.PlanetId);
                    var allChestIds = chest.CommonLootItems.Concat(chest.NormalItems).Concat(chest.RareItems)
                        .Concat(chest.EpicItems).Concat(chest.LegendaryJackpotItems);
                    Assert.IsFalse(allChestIds.Any(BossUniqueItemRules.IsBossExclusive),
                        "Baú comum planetário vazou BossUnique: " + planet.PlanetId);
                }

                // Compra planetária direta recusada
                session.Inventory.Gold = 999999;
                Assert.IsFalse(session.Trade.BuyFromPlanet(VaelMoraIds.EscamaTrifasicaItemId, 1, session.ActivePlanet, session.Inventory, false, out string pMsg));
                StringAssert.Contains("Único de Chefe", pMsg);

                // Vender Sucata preserva itens BossUnique
                session.Inventory.AddItem(VaelMoraIds.EscamaTrifasicaItemId, 1);
                session.Inventory.AddItem(BossUniqueItemRules.LaminaCarapacaColossoId, 1);
                session.Inventory.AddItem("drop_slime", 2);
                UniversalShopLogic.TrySellAllJunk(session.KoorDwarfMerchant, session.Inventory, out _, out _, out _);
                Assert.AreEqual(1, session.Inventory.GetCount(VaelMoraIds.EscamaTrifasicaItemId));
                Assert.AreEqual(1, session.Inventory.GetCount(BossUniqueItemRules.LaminaCarapacaColossoId));
            }
        }

        [Test]
        public void Print9_BossUniqueItems_DropExclusivelyFromBosses_NeverFromRegularOrGeneralMobs()
        {
            MonsterBestiaryCodex.EnsureInitialized();

            // 1) Pool global de mobs (tiers 1..6) tem ZERO BossUnique
            for (int t = 1; t <= 6; t++)
            {
                var pool = MonsterEquipmentDropRules.GetGlobalPool(t);
                Assert.IsFalse(pool.Any(BossUniqueItemRules.IsBossExclusive), $"GlobalPool tier {t} contém BossUnique.");
            }

            // 2) Nenhum monstro não-Chefe tem drop BossUnique na tabela ou em milhares de rolagens
            var rng = new System.Random(202609);
            int bossCount = 0;
            foreach (var m in MonsterBestiaryCodex.AllMonsters)
            {
                if (!m.IsBoss)
                {
                    Assert.IsFalse(m.Drops.Any(d => BossUniqueItemRules.IsBossExclusive(d.ItemId)),
                        $"Monstro não-Chefe {m.SpeciesId} possui BossUnique na tabela!");

                    for (int i = 0; i < 80; i++)
                    {
                        var legacy = MonsterBestiaryCodex.RollMonsterDrops(m.SpeciesId, rng, 2.0f);
                        var leveled = MonsterBestiaryCodex.RollMonsterDrops(m.SpeciesId, rng, 2.0f, m.MaxLevel, m.Rank);
                        Assert.IsFalse(legacy.Any(d => BossUniqueItemRules.IsBossExclusive(d.ItemId)), m.SpeciesId);
                        Assert.IsFalse(leveled.Any(d => BossUniqueItemRules.IsBossExclusive(d.ItemId)), m.SpeciesId);
                    }
                }
                else
                {
                    bossCount++;
                    Assert.IsTrue(m.Drops.Any(d => BossUniqueItemRules.IsBossExclusive(d.ItemId)),
                        $"Chefe {m.SpeciesId} deve possuir ao menos 1 drop BossUnique.");

                    // Mesmo se rolarmos a espécie do chefe forçando patente Soldado ou General, BossUnique é bloqueado!
                    for (int i = 0; i < 120; i++)
                    {
                        var asSoldier = MonsterBestiaryCodex.RollMonsterDrops(m.SpeciesId, rng, 2.0f, m.MaxLevel, MonsterCombatRank.Soldier);
                        var asGeneral = MonsterBestiaryCodex.RollMonsterDrops(m.SpeciesId, rng, 2.0f, m.MaxLevel, MonsterCombatRank.General);
                        Assert.IsFalse(asSoldier.Any(d => BossUniqueItemRules.IsBossExclusive(d.ItemId)), "Override Soldado vazou BossUnique em " + m.SpeciesId);
                        Assert.IsFalse(asGeneral.Any(d => BossUniqueItemRules.IsBossExclusive(d.ItemId)), "Override General vazou BossUnique em " + m.SpeciesId);
                    }

                    // Como Chefe real (UniqueBoss), o item BossUnique efetivamente dropa!
                    bool droppedBossUnique = false;
                    for (int i = 0; i < 200 && !droppedBossUnique; i++)
                    {
                        var bossRoll = MonsterBestiaryCodex.RollMonsterDrops(m.SpeciesId, rng, 1.5f, m.MaxLevel, MonsterCombatRank.UniqueBoss);
                        if (bossRoll.Any(d => BossUniqueItemRules.IsBossExclusive(d.ItemId)))
                            droppedBossUnique = true;
                    }
                    Assert.IsTrue(droppedBossUnique, $"Chefe {m.SpeciesId} deveria conseguir dropar seu item BossUnique.");
                }
            }
            Assert.AreEqual(11, bossCount, "Todos os 11 Chefes planetários devem ter drops BossUnique.");

            // 3) Espécies sem entrada no Bestiário (pool global) nunca dropam BossUnique como Soldado ou General
            for (int i = 0; i < 500; i++)
            {
                var mob = MonsterBestiaryCodex.RollMonsterDrops("vaelmora_slimeacidocomum", rng, 2.0f, 80, MonsterCombatRank.General);
                Assert.IsFalse(mob.Any(d => BossUniqueItemRules.IsBossExclusive(d.ItemId)));
            }
        }

        [Test]
        public void Print13_ShouldersLogicCompletelyDeleted_AndLegacySavesLoadSafely()
        {
            // 1) Enum, ItemCatalog, Crafting, CombatUnitState, GemSocketRules sem nenhuma ombreira
            var slotNames = Enum.GetNames(typeof(EquipmentSlot));
            Assert.IsFalse(slotNames.Any(n => n.IndexOf("Shoulder", StringComparison.OrdinalIgnoreCase) >= 0),
                "EquipmentSlot não deve conter Shoulder.");
            Assert.IsNull(ItemCatalog.Get("eq_shoulder_pauldron"), "eq_shoulder_pauldron deve ter sido deletado.");
            Assert.IsFalse(ItemCatalog.All.Any(d => d != null &&
                ((d.Id ?? "").IndexOf("shoulder", StringComparison.OrdinalIgnoreCase) >= 0
                 || (d.Id ?? "").IndexOf("pauldron", StringComparison.OrdinalIgnoreCase) >= 0
                 || (d.Name ?? "").IndexOf("ombreira", StringComparison.OrdinalIgnoreCase) >= 0)),
                "Nenhum item de ombreira deve existir no ItemCatalog.");
            Assert.IsFalse(CraftingEngine.Recipes.Any(r =>
                r.RecipeId.IndexOf("shoulder", StringComparison.OrdinalIgnoreCase) >= 0
                || r.ResultItemId == "eq_shoulder_pauldron"),
                "Nenhuma receita de ombreira deve existir em CraftingEngine.");
            Assert.IsNull(typeof(CombatUnitState).GetField("EquippedShoulderId"),
                "CombatUnitState não deve mais declarar EquippedShoulderId.");

            // 2) Save legado com EquippedShoulderId, eq_shoulder_pauldron, socket em slot 5 e Escama Trifásica na loja carrega sem crash!
            using (var session = new GameSession(1313))
            {
                var repo = new LocalJsonSaveRepository();
                string json = repo.SerializeToJson(session);

                // Injeta campos legados no JSON antes de desserializar
                string legacyJson = json.Replace(
                    "\"EquippedArmorId\":",
                    "\"EquippedShoulderId\": \"eq_shoulder_pauldron\",\n            \"EquippedArmorId\":");
                Assert.AreNotEqual(json, legacyJson, "Pré-condição: JSON precisa conter EquippedArmorId.");

                using (var restored = new GameSession(1313))
                {
                    Assert.DoesNotThrow(() => repo.DeserializeFromJson(restored, legacyJson));
                    var hero = restored.PlayerSquad[0];
                    Assert.IsNotNull(hero);

                    // Simula gema legada gravada no antigo slot 5 (Shoulder) + item removido na mochila
                    hero.SocketedGems.Add(new EquippedGemSocketEntry
                    {
                        Slot = (EquipmentSlot)5,
                        SocketIndex = 0,
                        HostItemId = "eq_shoulder_pauldron",
                        GemItemId = "gem_rubi_t1"
                    });
                    Assert.DoesNotThrow(() =>
                    {
                        _ = hero.EffectiveDef;
                        _ = hero.EnumerateEquippedItemIds().ToList();
                        _ = ArmorSetEvaluator.EvaluateAllSets(hero);
                        _ = AvatarCoverageRules.ComputeCoverageMask(hero);
                        _ = EquipmentLoadoutSignature.Compute(hero);
                        _ = GemSocketRules.IsEntryActive(hero, hero.SocketedGems[hero.SocketedGems.Count - 1]);
                    });
                    Assert.IsFalse(GemSocketRules.IsEntryActive(hero, hero.SocketedGems[hero.SocketedGems.Count - 1]),
                        "Gema legada no antigo slot 5 deve ficar inativa sem crashar.");
                }
            }
        }
    }
}
