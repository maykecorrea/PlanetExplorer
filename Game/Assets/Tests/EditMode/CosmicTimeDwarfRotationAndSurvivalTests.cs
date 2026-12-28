using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;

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
                    if (KoorDwarfMerchantSystem.IsAlwaysUnlimitedPotion(entry.ItemId))
                    {
                        Assert.LessOrEqual(entry.MaxStock, 0, "Poções de Vida/Mana do Anão têm estoque ilimitado.");
                    }
                    else
                    {
                        Assert.AreEqual(1, entry.MaxStock, "Todo item do Anão (exceto poções de Vida/Mana) deve ter limite 1× de compra.");
                        Assert.AreEqual(1, entry.RemainingStock, "Rotação nova deve começar com 1/1 disponível.");
                    }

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
                Assert.LessOrEqual(consumables, 7, "Máximo 5 Consumíveis da rotação + 2 poções fixas ilimitadas.");
                Assert.GreaterOrEqual(equipment, 3, "Mínimo 3 Equipamentos.");
                Assert.LessOrEqual(equipment, 7, "Máximo 5 Equipamentos da rotação + 2 mochilas fixas.");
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
            string targetId = shop.Stock.First(e => e.MaxStock > 0).ItemId;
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
                string day1Item = session.KoorDwarfMerchant.Stock.Find(e => e.MaxStock > 0).ItemId;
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
                Assert.IsTrue(session.KoorDwarfMerchant.Stock.Where(e => !KoorDwarfMerchantSystem.IsAlwaysUnlimitedPotion(e.ItemId)).All(e => e.RemainingStock == 1),
                    "Após virada de 24h do Sol Central, todos os itens da nova rotação começam em 1/1!");
            }
        }

        [Test]
        public void SurvivalNeeds_HeroOnly_CompanionsAlwaysSatiated_PausedInMotherShip_AndZeroTriggersGameOverRewind()
        {
            using (var session = new GameSession())
            {
                Assert.GreaterOrEqual(session.PlayerSquad.Count, 2, "Esquadrão inicial tem Herói + personagem secundário.");
                var hero = session.PlayerSquad[0];
                var ally = session.PlayerSquad[1];

                // Fora da Nave-Mãe (exploração em planeta)
                session.TravelFromMotherShipToPlanet(session.ActivePlanet.PlanetId);
                Assert.IsFalse(session.IsInsideMotherShip);

                // Grava um checkpoint inicial válido
                session.RememberCheckpointSnapshot("Socket_Test_Camp");

                // Drena 10 horas cósmicas: SOMENTE o personagem principal (índice 0) drena; companheiro fica em 100/100!
                ally.Hunger = 40f;
                ally.Thirst = 35f;
                var r1 = SurvivalNeedsSystem.ApplyCosmicHoursDrain(session.PlayerSquad, 10f, isSleeping: false);
                Assert.IsFalse(r1.TriggerGameOver);
                Assert.Less(hero.Hunger, 100f);
                Assert.Less(hero.Thirst, 100f);
                Assert.AreEqual(100f, ally.Hunger, 0.001f, "Companheiro da party não sente Fome.");
                Assert.AreEqual(100f, ally.Thirst, 0.001f, "Companheiro da party não sente Sede.");
                Assert.IsFalse(ally.DiedFromStarvationOrDehydration);

                // Alimentar/hidratar herói funciona; companheiro continua imune a morte por Fome/Sede
                session.Inventory.AddItem("food_travel_ration", 2);
                session.Inventory.AddItem("drink_purified_water", 2);
                float heroHBefore = hero.Hunger;
                float heroTBefore = hero.Thirst;
                Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_travel_ration").Ok);
                Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "drink_purified_water").Ok);
                Assert.Greater(hero.Hunger, heroHBefore);
                Assert.Greater(hero.Thirst, heroTBefore);

                // Mesmo se um save legado tentar deixar companheiro com 1/1, ele volta a 100/100 e vivo
                ally.Hunger = 1f;
                ally.Thirst = 1f;
                hero.Hunger = 62f;
                hero.Thirst = 58f;
                var rSec = SurvivalNeedsSystem.ApplyCosmicHoursDrain(session.PlayerSquad, 2f, isSleeping: false);
                Assert.IsTrue(ally.IsAlive, "Companheiro nunca morre de Fome e Sede.");
                Assert.IsFalse(ally.DiedFromStarvationOrDehydration);
                Assert.AreEqual(100f, ally.Hunger, 0.001f);
                Assert.AreEqual(100f, ally.Thirst, 0.001f);
                Assert.AreEqual(0, rSec.SecondaryDeathUnitIds.Count);
                Assert.IsFalse(rSec.TriggerGameOver);

                // Troca de personagem controlado ([TAB]): Fome/Sede acompanham o slot ativo (sem exploit de refill) e antigo líder fica 100/100
                float leaderHBeforeSwap = session.PlayerSquad[0].Hunger;
                float leaderTBeforeSwap = session.PlayerSquad[0].Thirst;
                Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(session.PlayerSquad, out var prevLead, out var newLead, out _));
                Assert.AreEqual(leaderHBeforeSwap, newLead.Hunger, 0.01f);
                Assert.AreEqual(leaderTBeforeSwap, newLead.Thirst, 0.01f);
                Assert.AreEqual(100f, prevLead.Hunger, 0.01f);
                Assert.AreEqual(100f, prevLead.Thirst, 0.01f);
                // Retorna para o herói original
                Assert.IsTrue(PartyLeaderSwitchRules.TryPromoteAliveLeader(session.PlayerSquad, hero, out _));
                Assert.AreSame(hero, session.PlayerSquad[0]);

                // Dentro da Nave-Mãe: dreno de Fome e Sede PARA COMPLETAMENTE (tanto em tick quanto ao dormir!)
                session.EnterMotherShipDeck(MotherShipDeckLevel.Level3_CrewQuarters);
                Assert.IsTrue(session.IsInsideMotherShip);
                hero.Hunger = 30f;
                hero.Thirst = 28f;
                var rShipTick = session.TickCosmicTimeAndSurvival(session.Clock.SecondsPerGameHour * 8f, paused: false);
                Assert.IsFalse(rShipTick.AnyChanged);
                Assert.IsFalse(rShipTick.TriggerGameOver);
                Assert.AreEqual(30f, hero.Hunger, 0.001f, "Fome do herói não pode baixar dentro da Nave-Mãe.");
                Assert.AreEqual(28f, hero.Thirst, 0.001f, "Sede do herói não pode baixar dentro da Nave-Mãe.");

                var rShipSleep = session.RestAtCampOrShip("Quarto do Capitão", "Socket_L3_CaptainCabin");
                Assert.IsTrue(rShipSleep.Ok);
                Assert.AreEqual(30f, hero.Hunger, 0.001f, "Dormir dentro da Nave-Mãe não pode drenar Fome.");
                Assert.AreEqual(28f, hero.Thirst, 0.001f, "Dormir dentro da Nave-Mãe não pode drenar Sede.");

                // Saindo novamente da Nave-Mãe: Fome/Sede voltam a drenar apenas no herói principal
                session.TravelFromMotherShipToPlanet(session.ActivePlanet.PlanetId);
                Assert.IsFalse(session.IsInsideMotherShip);
                bool gameOverFired = false;
                session.OnSurvivalGameOver += _ => gameOverFired = true;
                hero.Hunger = 1f;
                hero.Thirst = 1f;
                var rHero = session.TickCosmicTimeAndSurvival(session.Clock.SecondsPerGameHour * 2f, paused: false);
                Assert.IsTrue(rHero.TriggerGameOver, "Zerar Fome e Sede do herói fora da nave deve disparar GAME OVER.");
                Assert.IsTrue(gameOverFired);
                Assert.IsFalse(hero.IsAlive);

                // Rewind para o último Checkpoint restaura herói com níveis seguros e companheiro em 100/100
                Assert.IsTrue(session.TryRewindToLastCheckpoint(out _));
                Assert.IsTrue(session.PlayerSquad[0].IsAlive);
                Assert.GreaterOrEqual(session.PlayerSquad[0].Hunger, SurvivalNeedsSystem.PostRewindSafeMinimum);
                Assert.GreaterOrEqual(session.PlayerSquad[0].Thirst, SurvivalNeedsSystem.PostRewindSafeMinimum);
                Assert.IsFalse(session.PlayerSquad[0].DiedFromStarvationOrDehydration);
                Assert.AreEqual(100f, session.PlayerSquad[1].Hunger, 0.001f);
                Assert.AreEqual(100f, session.PlayerSquad[1].Thirst, 0.001f);
            }
        }

        [Test]
        public void BeverageSystem_AllFoodAndDrinkThumbnailsExist_AndFullHydrationStackingCleanseCtLogicWorks()
        {
            // 1) TODA comida e bebida do catálogo precisa ter miniatura real carregável em Resources (zero quadrado preto!)
            int drinkCount = 0;
            foreach (var def in ItemCatalog.All)
            {
                if (def.Category != ItemCategory.Food) continue;
                string path = def.GetThumbnailResourcePath();
                Assert.IsFalse(string.IsNullOrEmpty(path), $"Item {def.Id} deve ter ThumbnailResourcePath.");
                var tex = UnityEngine.Resources.Load<UnityEngine.Texture2D>(path);
                Assert.IsNotNull(tex, $"Miniatura ausente em Resources para {def.Id}: {path}");
                if (def.IsDrink && !def.IsSuperiorQuality) drinkCount++;
            }
            Assert.GreaterOrEqual(drinkCount, 14, "Catálogo deve possuir ao menos 14 bebidas distintas.");

            // 2) Mock 3D de drop no chão deve usar garrafa (PotionFlask) para bebidas e prato (FoodDish) para sólidos
            Assert.AreEqual(Item3DMockShape.PotionFlask, Item3DMockCatalog.ResolveMockShape(ItemCatalog.Get("drink_purified_water"), "drink_purified_water"));
            Assert.AreEqual(Item3DMockShape.PotionFlask, Item3DMockCatalog.ResolveMockShape(ItemCatalog.Get("drink_anu_royal_mead"), "drink_anu_royal_mead"));
            Assert.AreEqual(Item3DMockShape.FoodDish, Item3DMockCatalog.ResolveMockShape(ItemCatalog.Get("food_travel_ration"), "food_travel_ration"));

            using (var session = new GameSession())
            {
                var hero = session.PlayerSquad[0];
                session.Inventory.MaxSlots = 64;
                SurvivalNeedsSystem.EnsureInitialized(hero);

                // 3) Penalidade real de desidratação vs Vigor Hidratado (+1 VEL / +4% Acerto)
                int baseSpeedNeutral = hero.EffectiveSpeed;
                float baseHitNeutral = hero.BonusHitChance;

                hero.Thirst = 8f; // Desidratação crítica (<=10%) -> -2 VEL, -6% Acerto
                Assert.AreEqual(HydrationStateTier.SevereDehydration, DrinkAndHydrationSystem.GetHydrationState(hero));
                Assert.Less(hero.EffectiveSpeed, baseSpeedNeutral);
                Assert.Less(hero.BonusHitChance, baseHitNeutral);

                // 4) Beber Água Purificada restaura Sede e ativa Escudo de Hidratação -> Vigor Hidratado (+1 VEL, +4% Acerto)!
                hero.Thirst = 30f;
                session.Inventory.AddItem("drink_purified_water", 3);
                Assert.IsTrue(session.DrinkBeverage(hero.UnitId, "drink_purified_water").Ok);
                Assert.IsTrue(hero.HasHydrationShield);
                Assert.AreEqual(HydrationStateTier.ShieldedHydrated, DrinkAndHydrationSystem.GetHydrationState(hero));
                Assert.AreEqual(baseSpeedNeutral + DrinkAndHydrationSystem.ShieldedHydratedSpeedBonus, hero.EffectiveSpeed);
                Assert.AreEqual(baseHitNeutral + DrinkAndHydrationSystem.ShieldedHydratedHitBonus, hero.BonusHitChance, 0.0001f);

                // 5) Anti-desperdício: com Sede >= 95% e Escudo igual/melhor já ativo, água comum não desperdiça garrafa
                hero.Thirst = 100f;
                int waterCountBefore = session.Inventory.GetCount("drink_purified_water");
                Assert.IsFalse(session.DrinkBeverage(hero.UnitId, "drink_purified_water").Ok);
                Assert.AreEqual(waterCountBefore, session.Inventory.GetCount("drink_purified_water"));

                // 6) Escudo de Hidratação reduz de fato a perda de Sede por horas cósmicas!
                var unitNoShield = new CombatUnitState { UnitId = "test_no_shield", IsPlayerTeam = true, Hunger = 100f, Thirst = 100f, SurvivalNeedsInitialized = true };
                var unitWithShield = new CombatUnitState
                {
                    UnitId = "test_shield",
                    IsPlayerTeam = true,
                    Hunger = 100f,
                    Thirst = 100f,
                    SurvivalNeedsInitialized = true,
                    HydrationDrainReduction = 0.50f,
                    HydrationShieldHours = 10f
                };
                SurvivalNeedsSystem.ApplyCosmicHoursDrain(new[] { unitNoShield }, 4f);
                SurvivalNeedsSystem.ApplyCosmicHoursDrain(new[] { unitWithShield }, 4f);
                Assert.Greater(unitWithShield.Thirst, unitNoShield.Thirst + 4f, "Escudo de Hidratação deve reduzir significativamente a drenagem de Sede.");
                Assert.AreEqual(6f, unitWithShield.HydrationShieldHours, 0.01f);

                // 7) Estimulante (Café Cósmico) concede CT imediato + limpa Lentidão
                hero.ChargeTime = 20f;
                hero.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 10f });
                session.Inventory.AddItem("drink_cosmic_espresso", 1);
                Assert.IsTrue(session.DrinkBeverage(hero.UnitId, "drink_cosmic_espresso").Ok);
                Assert.GreaterOrEqual(hero.ChargeTime, 42f);
                Assert.IsFalse(hero.HasStatus(StatusEffectType.Slow));

                // 8) Empilhamento independente: Banquete Sólido Especial + Bebida Especial Real coexistem!
                session.Inventory.AddItem("food_special_tupa_feast", 1);
                session.Inventory.AddItem("drink_anu_royal_mead", 1);
                hero.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 10f });
                Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_special_tupa_feast").Ok);
                Assert.IsTrue(session.DrinkBeverage(hero.UnitId, "drink_anu_royal_mead").Ok);
                Assert.IsTrue(hero.ActiveFoodBuffs.Any(b => b.FoodId == "food_special_tupa_feast"), "Bebida Especial não deve apagar Banquete Sólido!");
                Assert.IsTrue(hero.ActiveFoodBuffs.Any(b => b.FoodId == "drink_anu_royal_mead"), "Bebida Especial deve empilhar junto ao Banquete!");
                Assert.IsFalse(hero.HasStatus(StatusEffectType.Poison), "Hidromel Real de ANU deve purificar debuffs ativos!");

                // 9) Cozinha prepara bebidas com Grande Sucesso gerando ★ Reserva / ★ Obra-Prima
                session.Inventory.Gold = 5000;
                Assert.IsTrue(session.BuyKitchenIngredient("drink_purified_water", 6).Ok);
                Assert.IsTrue(session.BuyKitchenIngredient("crop_crystalberry", 4).Ok);
                var brewGreat = session.CookKitchenRecipeDetailed("brew_starfruit_juice", 1, KitchenLocation.MotherShipGalley, () => 0.99f);
                Assert.IsTrue(brewGreat.Ok);
                Assert.AreEqual(KitchenCookOutcome.GreatSuccess, brewGreat.Outcome);
                Assert.AreEqual("drink_starfruit_juice_superior", brewGreat.SuperiorItemId);
                Assert.GreaterOrEqual(session.Inventory.GetCount("drink_starfruit_juice_superior"), 1);
            }
        }
    
        [Test]
        public void DwarfMerchant_AlwaysSellsHealthAndManaPotions_WithUnlimitedStock_InCavernAndMotherShip()
        {
            foreach (bool ship in new[] { false, true })
            {
                var shop = new KoorDwarfMerchantSystem();
                if (ship) shop.RelocateToShipEngineRoomAfterRescue();

                for (int day = 1; day <= 6; day++)
                {
                    shop.EnsureCuratedStockForCosmicDay(day);
                    Assert.IsTrue(shop.IsCurrentStockValidCuratedRotation(), $"Dia {day} inválido.");
                    foreach (var id in new[] { KoorDwarfMerchantSystem.AlwaysHealthPotionId, KoorDwarfMerchantSystem.AlwaysManaPotionId })
                    {
                        var e = shop.GetEntry(id);
                        Assert.IsNotNull(e, $"{id} deve estar sempre à venda (nave={ship}, dia={day}).");
                        Assert.LessOrEqual(e.MaxStock, 0, $"{id} deve ter estoque ilimitado.");
                        Assert.AreEqual(1, shop.Stock.Count(x => x.ItemId == id), $"{id} não pode duplicar.");
                    }

                    var inv = new InventorySystem { Gold = 1000000 };
                    Assert.IsTrue(shop.TryBuyItem(inv, "pot_heal", 25, out _, out string m1), m1);
                    Assert.IsTrue(shop.TryBuyItem(inv, "pot_mana", 25, out _, out string m2), m2);
                    Assert.AreEqual(25, inv.GetCount("pot_heal"));
                    Assert.AreEqual(25, inv.GetCount("pot_mana"));
                    Assert.LessOrEqual(shop.GetEntry("pot_heal").MaxStock, 0);
                }
            }

            // Save antigo: poções ausentes ou limitadas -> migradas sem perder o resto da vitrine.
            var legacy = new KoorDwarfMerchantSystem();
            legacy.Stock.RemoveAll(e => KoorDwarfMerchantSystem.IsAlwaysUnlimitedPotion(e.ItemId));
            int before = legacy.Stock.Count;
            legacy.EnsureCuratedStockForCosmicDay(legacy.LastRotationCosmicDay);
            Assert.AreEqual(before + 2, legacy.Stock.Count);
            Assert.IsNotNull(legacy.GetEntry("pot_heal"));
            Assert.IsNotNull(legacy.GetEntry("pot_mana"));

            // UI: estoque ilimitado mostra ∞ e MAX só depende de ouro/mochila.
            Assert.AreEqual("Estoque: ∞", ShopText.StockLine(ShopModeTab.Buy, 99, -1));
            var rows = UniversalShopLogic.BuildRows(legacy, new InventorySystem { Gold = 1000000 }, ShopModeTab.Buy,
                ShopCategoryFilter.All, ShopSortMode.Name, null);
            var healRow = rows.First(r => r.ItemId == "pot_heal");
            int maxQty = UniversalShopLogic.ComputeMaxActionQuantity(healRow, new InventorySystem { Gold = 1000000 });
            Assert.Greater(maxQty, 99, "MAX das poções ilimitadas não pode ficar preso no teto de 99.");
        }

        [Test]
        public void DwarfMerchant_UpgradeBackpacks_AlwaysListedExtremelyExpensive_EquipAndAntiExploitGuards()
        {
            var bp1 = ItemCatalog.Get("eq_backpack_t1");
            var bp2 = ItemCatalog.Get(KoorDwarfMerchantSystem.UpgradeBackpackTier2Id);
            var bp3 = ItemCatalog.Get(KoorDwarfMerchantSystem.UpgradeBackpackTier3Id);
            Assert.NotNull(bp1);
            Assert.NotNull(bp2);
            Assert.NotNull(bp3);

            // 1. Todas as mochilas extremamente caras (e coerentes com a economia real).
            Assert.GreaterOrEqual(bp1.BasePrice, 10000, "eq_backpack_t1 deve ser extremamente cara.");
            Assert.GreaterOrEqual(bp2.BasePrice, 25000, "eq_backpack_t2 deve ser extremamente cara.");
            Assert.GreaterOrEqual(bp3.BasePrice, 85000, "eq_backpack_t3 deve ser extremamente cara.");
            Assert.Less(bp1.BasePrice, bp2.BasePrice);
            Assert.Less(bp2.BasePrice, bp3.BasePrice);
            Assert.IsTrue(bp2.CanBeSoldByShop && bp3.CanBeSoldByShop);
            Assert.IsFalse(bp1.IsHistorical || bp2.IsHistorical || bp3.IsHistorical, "Mochilas não são itens históricos.");
            Assert.IsFalse(bp1.IsSellProtected || bp2.IsSellProtected || bp3.IsSellProtected);

            // 2. Sempre à venda no Anão (Caverna +50%, Nave 0%, Sobrevivente hostil +15%), sem listar t1 e sem duplicatas.
            foreach (int mode in new[] { 0, 1, 2 })
            {
                var shop = new KoorDwarfMerchantSystem();
                if (mode == 1) shop.RelocateToShipEngineRoomAfterRescue();
                else if (mode == 2) shop.RelocateToShipEngineRoomAsBitterSurvivor();

                for (int day = 1; day <= 4; day++)
                {
                    shop.EnsureCuratedStockForCosmicDay(day);
                    Assert.IsTrue(shop.IsCurrentStockValidCuratedRotation(), $"Rotação inválida (mode={mode}, day={day}).");
                    Assert.IsNull(shop.GetEntry("eq_backpack_t1"), "Mochila inicial t1 não deve estar à venda.");
                    Assert.IsFalse(KoorDwarfMerchantSystem.IsEligibleForCuratedDwarfShop(bp1));
                    Assert.IsFalse(KoorDwarfMerchantSystem.IsEligibleForCuratedDwarfShop(bp2));
                    Assert.IsFalse(KoorDwarfMerchantSystem.IsEligibleForCuratedDwarfShop(bp3));

                    int expectedT2 = mode == 0 ? 37500 : (mode == 1 ? 25000 : 28750);
                    int expectedT3 = mode == 0 ? 127500 : (mode == 1 ? 85000 : 97750);

                    var e2 = shop.GetEntry("eq_backpack_t2");
                    var e3 = shop.GetEntry("eq_backpack_t3");
                    Assert.NotNull(e2, $"eq_backpack_t2 ausente (mode={mode}, day={day}).");
                    Assert.NotNull(e3, $"eq_backpack_t3 ausente (mode={mode}, day={day}).");
                    Assert.AreEqual(1, shop.Stock.Count(x => x.ItemId == "eq_backpack_t2"));
                    Assert.AreEqual(1, shop.Stock.Count(x => x.ItemId == "eq_backpack_t3"));
                    Assert.AreEqual(1, e2.MaxStock);
                    Assert.AreEqual(1, e3.MaxStock);
                    Assert.AreEqual(expectedT2, shop.GetBuyPrice("eq_backpack_t2"));
                    Assert.AreEqual(expectedT3, shop.GetBuyPrice("eq_backpack_t3"));
                }

                // Garante que o primeiro item limitado da rotação continua sendo um item curado barato (não mochila).
                Assert.IsFalse(KoorDwarfMerchantSystem.IsAlwaysUpgradeBackpack(shop.Stock.First(e => e.MaxStock > 0).ItemId));
            }

            // 3. Formatação e projeção da UI (sem overflow / MAX travado em 1).
            Assert.AreEqual("127.500", ShopLayoutMath.FormatAmount(127500, true));
            Assert.AreEqual("127,500", ShopLayoutMath.FormatAmount(127500, false));
            var cavernShop = new KoorDwarfMerchantSystem();
            var richInv = new InventorySystem { Gold = 500000 };
            var eqRows = UniversalShopLogic.BuildRows(cavernShop, richInv, ShopModeTab.Buy,
                ShopCategoryFilter.Equipment, ShopSortMode.PriceDesc, null);
            var rowT3 = eqRows.First(r => r.ItemId == "eq_backpack_t3");
            var rowT2 = eqRows.First(r => r.ItemId == "eq_backpack_t2");
            Assert.AreEqual(127500, rowT3.EffectiveUnitPrice);
            Assert.AreEqual(37500, rowT2.EffectiveUnitPrice);
            Assert.AreEqual(1, UniversalShopLogic.ComputeMaxActionQuantity(rowT3, richInv));
            Assert.AreEqual(1, UniversalShopLogic.ComputeMaxActionQuantity(rowT2, richInv));

            // 4. Migração de save antigo: mochilas ausentes ou preço antigo são normalizados sem perder estoque curado nem restocar 0/1 no mesmo dia.
            var legacy = new KoorDwarfMerchantSystem();
            legacy.Stock.RemoveAll(e => KoorDwarfMerchantSystem.IsAlwaysUpgradeBackpack(e.ItemId));
            int beforeLegacy = legacy.Stock.Count;
            Assert.IsTrue(legacy.IsCurrentStockValidCuratedRotation());
            legacy.EnsureCuratedStockForCosmicDay(legacy.LastRotationCosmicDay);
            Assert.AreEqual(beforeLegacy + 2, legacy.Stock.Count);
            Assert.AreEqual(37500, legacy.GetBuyPrice("eq_backpack_t2"));
            Assert.AreEqual(127500, legacy.GetBuyPrice("eq_backpack_t3"));

            var oldPriceEntry = legacy.GetEntry("eq_backpack_t2");
            oldPriceEntry.NormalBasePrice = 350;
            oldPriceEntry.MerchantUnitPrice = 525;
            oldPriceEntry.RemainingStock = 0;
            legacy.EnsureCuratedStockForCosmicDay(legacy.LastRotationCosmicDay);
            Assert.AreEqual(25000, oldPriceEntry.NormalBasePrice);
            Assert.AreEqual(37500, oldPriceEntry.MerchantUnitPrice);
            Assert.AreEqual(0, oldPriceEntry.RemainingStock, "Não deve restocar mochila já comprada no mesmo dia cósmico.");

            // Save legado contendo eq_backpack_t1 é rejeitado e re-rolado sem t1.
            var withStarter = new KoorDwarfMerchantSystem();
            withStarter.Stock.Add(new MerchantStockEntry { ItemId = "eq_backpack_t1", MaxStock = 1, RemainingStock = 1, NormalBasePrice = 10000, MerchantUnitPrice = 15000 });
            Assert.IsFalse(withStarter.IsCurrentStockValidCuratedRotation());
            withStarter.EnsureCuratedStockForCosmicDay(withStarter.LastRotationCosmicDay);
            Assert.IsNull(withStarter.GetEntry("eq_backpack_t1"));

            // 5. Compra + equip + teto de afinidade (evita pular do Nv. 1 para Nv. 4/5 em uma compra).
            using (var session = new GameSession())
            {
                session.KoorDwarfMerchant.RelocateToShipEngineRoomAfterRescue();
                session.Inventory.Gold = 200000;
                Assert.AreEqual(1, session.MedicalBackpack.Tier);
                Assert.AreEqual(20, session.MedicalBackpack.Capacity);

                Assert.IsTrue(session.TryBuyFromKoorDwarf("eq_backpack_t2", 1).Ok);
                Assert.AreEqual(200000 - 25000, session.Inventory.Gold);
                Assert.AreEqual(0, session.KoorDwarfMerchant.GetRemainingStock("eq_backpack_t2"));
                Assert.IsFalse(session.TryBuyFromKoorDwarf("eq_backpack_t2", 1).Ok);
                Assert.AreEqual(1, session.KoorDwarfMerchant.AffinityLevel, "Compra de mochila não pode subir afinidade instantaneamente.");
                Assert.LessOrEqual(session.KoorDwarfMerchant.AffinityXp, 25.01f);

                Assert.IsTrue(session.EquipMedicalBackpack("eq_backpack_t2").Ok);
                Assert.AreEqual(2, session.MedicalBackpack.Tier);
                Assert.AreEqual(50, session.MedicalBackpack.Capacity);
                Assert.AreEqual(1, session.Inventory.GetCount("eq_backpack_t1"), "Mochila inicial volta para o inventário ao trocar.");

                Assert.IsTrue(session.TryBuyFromKoorDwarf("eq_backpack_t3", 1).Ok);
                Assert.AreEqual(200000 - 25000 - 85000, session.Inventory.Gold);
                Assert.IsTrue(session.EquipMedicalBackpack("eq_backpack_t3").Ok);
                Assert.AreEqual(3, session.MedicalBackpack.Tier);
                Assert.AreEqual(150, session.MedicalBackpack.Capacity);
                Assert.LessOrEqual(session.KoorDwarfMerchant.AffinityXp, 50.01f);
                Assert.AreEqual(1, session.KoorDwarfMerchant.AffinityLevel);

                // 6. Anti-exploit: revenda, Sell tab, VENDER SUCATA, tooltip, craft e quest grátis bloqueados.
                session.Inventory.AddItem("eq_backpack_t2", 1);
                session.Inventory.AddItem("eq_backpack_t3", 1);
                int goldBeforeExploit = session.Inventory.Gold;
                foreach (var id in new[] { "eq_backpack_t1", "eq_backpack_t2", "eq_backpack_t3" })
                {
                    var def = ItemCatalog.Get(id);
                    Assert.IsFalse(def.CanSell, $"{id} não pode ser vendida.");
                    Assert.AreEqual(0, NpcMerchantShop.ComputeSellValue(id));
                    Assert.IsFalse(session.KoorDwarfMerchant.TrySellItem(session.Inventory, id, 1, out int got, out _));
                    Assert.AreEqual(0, got);
                    Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(def), $"{id} nunca pode entrar em VENDER SUCATA.");
                    var cmp = ItemHoverComparisonEngine.BuildComparison(def, null, 1);
                    Assert.AreEqual(0, cmp.SellPriceSovereigns);
                }

                var sellRows = UniversalShopLogic.BuildRows(session.KoorDwarfMerchant, session.Inventory,
                    ShopModeTab.Sell, ShopCategoryFilter.All, ShopSortMode.Name, null);
                Assert.IsFalse(sellRows.Any(r => r.ItemId.StartsWith("eq_backpack_", StringComparison.OrdinalIgnoreCase)),
                    "Mochilas não devem aparecer na aba VENDER.");
                Assert.IsFalse(UniversalShopLogic.TrySellAllJunk(session.KoorDwarfMerchant, session.Inventory, out _, out _, out _));
                Assert.AreEqual(goldBeforeExploit, session.Inventory.Gold);
                Assert.AreEqual(0, session.KoorDwarfMerchant.BuybackItems.Count);
                Assert.AreEqual(1, session.Inventory.GetCount("eq_backpack_t1"));
                Assert.AreEqual(1, session.Inventory.GetCount("eq_backpack_t2"));
                Assert.AreEqual(1, session.Inventory.GetCount("eq_backpack_t3"));

                // Sem receita de craft para nenhuma mochila e sem mochila grátis na quest sq_world_galactic_merchant.
                Assert.IsFalse(CraftingEngine.Recipes.Any(r => r.ResultItemId != null && r.ResultItemId.StartsWith("eq_backpack_", StringComparison.OrdinalIgnoreCase)),
                    "Não deve existir receita barata de craft para mochilas.");
                var merchantQuest = PlanetDiscover.Core.Quests.SideQuestCatalog.Get("sq_world_galactic_merchant");
                Assert.NotNull(merchantQuest);
                Assert.IsFalse((merchantQuest.RewardItemId ?? string.Empty).StartsWith("eq_backpack_", StringComparison.OrdinalIgnoreCase),
                    "Contrato de Cap. 1 não pode entregar mochila grátis.");
            }
        }
    }
}
