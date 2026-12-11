using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.TimeEvents;

namespace PlanetDiscover.Tests.EditMode
{
    public class CosmicTimeDwarfRotationAndSurvivalTests
    {
        [Test]
        public void DwarfMerchant_Curated24hStock_Has3To5PerType_LowLevelCommonMax1Rare_RandomAnd1xBuyLimit()
        {
            var shop = new KoorDwarfMerchantSystem();
            shop.RelocateToShipEngineRoomAfterRescue();

            var signatures = new HashSet<string>();
            for (int day = 1; day <= 8; day++)
            {
                shop.RotateDailyCuratedStock(day, forceReroll: true);
                Assert.IsTrue(shop.IsCurrentStockValidCuratedRotation(), $"Dia {day} falhou na validação curada.");

                int consumables = 0;
                int equipment = 0;
                int materials = 0;
                int rareCount = 0;
                int foodCount = 0;
                int drinkCount = 0;

                foreach (var entry in shop.Stock)
                {
                    Assert.AreEqual(1, entry.MaxStock, "Todo item do Anão deve ter limite 1× de compra.");
                    Assert.AreEqual(1, entry.RemainingStock, "Rotação nova deve começar com 1/1 disponível.");

                    var def = ItemCatalog.Get(entry.ItemId);
                    Assert.NotNull(def);
                    Assert.LessOrEqual(def.RequiredLevel, KoorDwarfMerchantSystem.CuratedMaxRequiredLevel,
                        $"Item {def.Id} deve ser low-level (<= Nv. {KoorDwarfMerchantSystem.CuratedMaxRequiredLevel}).");
                    Assert.IsTrue(def.RarityTier == EquipmentRarityTier.Normal || def.RarityTier == EquipmentRarityTier.Rare,
                        $"Item {def.Id} não pode ultrapassar raridade Rara (encontrado {def.RarityTier}).");
                    if (def.RarityTier == EquipmentRarityTier.Rare) rareCount++;

                    var cat = UniversalShopLogic.ClassifyCategory(def);
                    if (cat == ShopCategoryFilter.Consumables)
                    {
                        consumables++;
                        if (def.Category == ItemCategory.Food && def.IsDrink) drinkCount++;
                        else if (def.Category == ItemCategory.Food) foodCount++;
                    }
                    else if (cat == ShopCategoryFilter.Equipment) equipment++;
                    else if (cat == ShopCategoryFilter.Materials) materials++;
                }

                Assert.GreaterOrEqual(consumables, 3, "Mínimo 3 Consumíveis.");
                Assert.LessOrEqual(consumables, 5, "Máximo 5 Consumíveis.");
                Assert.GreaterOrEqual(equipment, 3, "Mínimo 3 Equipamentos.");
                Assert.LessOrEqual(equipment, 5, "Máximo 5 Equipamentos.");
                Assert.GreaterOrEqual(materials, 3, "Mínimo 3 Materiais.");
                Assert.LessOrEqual(materials, 5, "Máximo 5 Materiais.");
                Assert.LessOrEqual(rareCount, 1, "No máximo 1 item Raro por rotação.");
                Assert.GreaterOrEqual(foodCount, 1, "Deve haver ao menos 1 alimento na rotação.");
                Assert.GreaterOrEqual(drinkCount, 1, "Deve haver ao menos 1 bebida na rotação.");

                signatures.Add(string.Join(",", shop.Stock.Select(s => s.ItemId).OrderBy(x => x)));
            }

            Assert.Greater(signatures.Count, 3, "A seleção de 24h deve variar aleatoriamente entre os dias.");

            // Limite de 1× de compra: compra 1 funciona, 2ª compra falha
            var inv = new InventorySystem { Gold = 5000 };
            string targetId = shop.Stock[0].ItemId;
            Assert.IsTrue(shop.TryBuyItem(inv, targetId, 1, out _, out _));
            Assert.AreEqual(0, shop.GetRemainingStock(targetId));
            Assert.IsFalse(shop.TryBuyItem(inv, targetId, 1, out _, out _), "Segunda compra do mesmo item deve ser bloqueada.");
        }

        [Test]
        public void SolCentralClock_SleepConsumes12Hours_And24hRolloverRotatesDwarfShop()
        {
            using (var session = new GameSession())
            {
                Assert.IsFalse(session.Clock.SyncWithRealWorldClock, "Relógio oficial deve rodar pelo Sol Central Cósmico.");
                Assert.AreEqual(1, session.Clock.CosmicCycleDay);
                Assert.AreEqual(6, session.Clock.Hour);
                Assert.IsTrue(session.Clock.FormatCosmicDateAndTimeCompact().Contains("Sol Central"));

                // Compra 1 item no Dia 1 -> esgota (0/1)
                session.Inventory.Gold = 5000;
                string day1Item = session.KoorDwarfMerchant.Stock[0].ItemId;
                Assert.IsTrue(session.TryBuyFromKoorDwarf(day1Item, 1).Ok);
                Assert.AreEqual(0, session.KoorDwarfMerchant.GetRemainingStock(day1Item));

                // 1º Sono: consome exatamente 12h (06:00 -> 18:00, ainda Dia 1)
                Assert.IsTrue(session.RestAtCampOrShip("Quarto do Capitão").Ok);
                Assert.AreEqual(18, session.Clock.Hour);
                Assert.AreEqual(1, session.Clock.CosmicCycleDay);
                Assert.AreEqual(0, session.KoorDwarfMerchant.GetRemainingStock(day1Item), "Mesmo dia: item segue 0/1 até completar 24h.");

                // 2º Sono: consome mais 12h (18:00 -> 06:00 do Dia 2 -> 24h completas, rotaciona a loja!)
                Assert.IsTrue(session.RestAtCampOrShip("Quarto do Capitão").Ok);
                Assert.AreEqual(6, session.Clock.Hour);
                Assert.AreEqual(2, session.Clock.CosmicCycleDay);
                Assert.AreEqual(2, session.KoorDwarfMerchant.LastRotationCosmicDay);
                Assert.IsTrue(session.KoorDwarfMerchant.Stock.All(e => e.RemainingStock == 1),
                    "Após virada de 24h do Sol Central, todos os itens da nova rotação começam em 1/1!");
            }
        }

        [Test]
        public void SurvivalNeeds_DrainsHeroAndSecondary_FoodAndDrinkRestore_AndZeroBothTriggersDeathAndCheckpointRewind()
        {
            using (var session = new GameSession())
            {
                Assert.GreaterOrEqual(session.PlayerSquad.Count, 2, "Esquadrão inicial tem Herói + personagem secundário.");
                var hero = session.PlayerSquad[0];
                var ally = session.PlayerSquad[1];

                // Grava um checkpoint inicial válido
                session.RememberCheckpointSnapshot("Socket_Test_Camp");

                // Drena 10 horas cósmicas em ambos (herói e secundário!)
                var r1 = SurvivalNeedsSystem.ApplyCosmicHoursDrain(session.PlayerSquad, 10f, isSleeping: false);
                Assert.IsFalse(r1.TriggerGameOver);
                Assert.Less(hero.Hunger, 100f);
                Assert.Less(hero.Thirst, 100f);
                Assert.Less(ally.Hunger, 100f);
                Assert.Less(ally.Thirst, 100f);

                // Alimentar & hidratar herói e personagem secundário funciona
                session.Inventory.AddItem("food_travel_ration", 2);
                session.Inventory.AddItem("drink_purified_water", 2);
                float allyHBefore = ally.Hunger;
                float allyTBefore = ally.Thirst;
                Assert.IsTrue(session.EatFoodBuff(ally.UnitId, "food_travel_ration").Ok);
                Assert.IsTrue(session.EatFoodBuff(ally.UnitId, "drink_purified_water").Ok);
                Assert.Greater(ally.Hunger, allyHBefore);
                Assert.Greater(ally.Thirst, allyTBefore);

                // Deixa personagem secundário chegar a 0 Fome & 0 Sede -> secundário morre!
                ally.Hunger = 1f;
                ally.Thirst = 1f;
                hero.Hunger = 80f;
                hero.Thirst = 80f;
                var rSec = SurvivalNeedsSystem.ApplyCosmicHoursDrain(session.PlayerSquad, 2f, isSleeping: false);
                Assert.IsFalse(ally.IsAlive, "Personagem secundário deve morrer ao zerar Fome e Sede!");
                Assert.IsTrue(ally.DiedFromStarvationOrDehydration);
                Assert.AreEqual(1, rSec.SecondaryDeathUnitIds.Count);
                Assert.IsFalse(rSec.TriggerGameOver, "Enquanto o herói principal estiver vivo, não é Game Over imediato.");

                // Agora deixa o Herói Principal zerar Fome & Sede -> MORRE E GAME OVER -> volta ao último Checkpoint!
                bool gameOverFired = false;
                session.OnSurvivalGameOver += _ => gameOverFired = true;
                hero.Hunger = 1f;
                hero.Thirst = 1f;
                var rHero = session.TickCosmicTimeAndSurvival(session.Clock.SecondsPerGameHour * 2f, paused: false);
                Assert.IsTrue(rHero.TriggerGameOver, "Zerar Fome e Sede do herói deve disparar GAME OVER.");
                Assert.IsTrue(gameOverFired);
                Assert.IsFalse(hero.IsAlive);

                // Rewind para o último Checkpoint restaura herói & secundário vivos e com níveis seguros (sem loop de morte)
                Assert.IsTrue(session.TryRewindToLastCheckpoint(out _));
                Assert.IsTrue(session.PlayerSquad[0].IsAlive);
                Assert.GreaterOrEqual(session.PlayerSquad[0].Hunger, SurvivalNeedsSystem.PostRewindSafeMinimum);
                Assert.GreaterOrEqual(session.PlayerSquad[0].Thirst, SurvivalNeedsSystem.PostRewindSafeMinimum);
                Assert.IsFalse(session.PlayerSquad[0].DiedFromStarvationOrDehydration);
            }
        }
    }
}
