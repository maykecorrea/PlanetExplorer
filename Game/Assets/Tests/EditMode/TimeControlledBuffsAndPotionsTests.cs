using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Regressão completa (Print 1): garante que TODOS os buffs de comidas, bebidas e poções
    /// são 100% controlados por tempo real (segundos/minutos), sem qualquer lógica ou texto de
    /// "por X combates", decaimento ao fim de batalha ou contagem de dias.
    /// </summary>
    public class TimeControlledBuffsAndPotionsTests
    {
        [Test]
        public void AllPotionsAndFoods_HaveRealTimeDurations_AndZeroCombatCountDescriptions()
        {
            Assert.AreEqual(15, PotionBuffSystem.AllPotions.Count);
            foreach (var p in PotionBuffSystem.AllPotions)
            {
                Assert.GreaterOrEqual(p.DurationSeconds, 300f, $"Poção {p.ItemId} deve durar ao menos 5 min (300s).");
                StringAssert.DoesNotContain("combates)", p.Description ?? "", $"Poção {p.ItemId} não pode citar contagem de combates.");
                StringAssert.DoesNotContain("combats", p.Description ?? "", $"Poção {p.ItemId} não pode citar combats.");

                var catDef = ItemCatalog.Get(p.ItemId);
                Assert.IsNotNull(catDef, $"Poção {p.ItemId} precisa existir no ItemCatalog.");
                StringAssert.DoesNotContain("combates)", catDef.Description ?? "", $"ItemCatalog {p.ItemId} não pode citar contagem de combates.");
            }

            var recipes = KitchenCookingSystem.GetAllRecipes();
            Assert.AreEqual(20, recipes.Count);
            foreach (var info in recipes)
            {
                var baseDef = info.ResultDef;
                var supDef = info.SuperiorResultDef;
                Assert.IsNotNull(baseDef);
                Assert.IsNotNull(supDef);

                Assert.GreaterOrEqual(baseDef.BuffDurationSeconds, 600f, $"Receita {baseDef.Id} deve durar ao menos 10 min (600s).");
                Assert.Greater(supDef.BuffDurationSeconds, baseDef.BuffDurationSeconds, $"Superior {supDef.Id} deve durar mais tempo que o padrão.");

                StringAssert.DoesNotContain("combate", (baseDef.Description ?? "").ToLowerInvariant(), $"Descrição de {baseDef.Id} não pode citar combates.");
                StringAssert.DoesNotContain("combate", (supDef.Description ?? "").ToLowerInvariant(), $"Descrição de {supDef.Id} não pode citar combates.");

                string sumPt = KitchenCookingSystem.FormatBuffSummary(baseDef, english: false);
                string sumEn = KitchenCookingSystem.FormatBuffSummary(baseDef, english: true);
                StringAssert.Contains("min", sumPt);
                StringAssert.Contains("min", sumEn);
                StringAssert.DoesNotContain("combate", sumPt.ToLowerInvariant());
                StringAssert.DoesNotContain("combat", sumEn.ToLowerInvariant());
            }

            // Regressão direta do Print 1: Tônico Mineral Criogênico [Raro]
            var cryo = ItemCatalog.Get("drink_cryo_mineral_tonic");
            var cryoSup = ItemCatalog.Get("drink_cryo_mineral_tonic_superior");
            Assert.IsNotNull(cryo);
            Assert.IsNotNull(cryoSup);
            Assert.AreEqual(900f, cryo.BuffDurationSeconds, 0.01f, "Tônico Mineral Criogênico [Raro] deve durar 15 min (900s).");
            Assert.AreEqual(1200f, cryoSup.BuffDurationSeconds, 0.01f, "Tônico Mineral Criogênico Superior deve durar 20 min (1200s).");
            StringAssert.Contains("15 min", cryo.Description);
            StringAssert.DoesNotContain("combate", cryo.Description.ToLowerInvariant());
        }

        [Test]
        public void FoodDrinkAndPotionBuffs_TickSmoothlyByRealTime_ZeroCombatDecay_AndExpireAtZero()
        {
            var session = new GameSession(7711);
            var hero = session.PlayerSquad[0];
            session.Inventory.AddItem("food_atk_steak", 2);
            session.Inventory.AddItem("drink_cryo_mineral_tonic", 2);
            session.Inventory.AddItem("pot_fury_t1", 2);

            int baseAtk = hero.EffectiveAtk;
            int baseDef = hero.EffectiveDef;
            int baseMaxHp = hero.MaxHp;

            Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_atk_steak").Ok);
            Assert.IsTrue(session.DrinkBeverage(hero.UnitId, "drink_cryo_mineral_tonic").Ok);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_fury_t1").Ok);

            var steakBuff = hero.ActiveFoodBuffs.First(b => b.FoodId == "food_atk_steak");
            var cryoBuff = hero.ActiveFoodBuffs.First(b => b.FoodId == "drink_cryo_mineral_tonic");
            var furyBuff = hero.ActivePotionBuffs.First(b => b.PotionId == "pot_fury_t1");

            Assert.AreEqual(600f, steakBuff.RemainingSeconds, 0.01f);
            Assert.AreEqual(600f, steakBuff.TotalSeconds, 0.01f);
            Assert.AreEqual(900f, cryoBuff.RemainingSeconds, 0.01f);
            Assert.AreEqual(900f, cryoBuff.TotalSeconds, 0.01f);
            Assert.AreEqual(300f, furyBuff.RemainingSeconds, 0.01f);
            Assert.AreEqual(300f, furyBuff.TotalSeconds, 0.01f);
            Assert.Greater(hero.EffectiveAtk, baseAtk);
            Assert.Greater(hero.EffectiveDef, baseDef);
            Assert.Greater(hero.MaxHp, baseMaxHp);

            // Encerrar 10 combates e 10 dias NÃO pode causar qualquer decaimento nos buffs!
            var grid = new WorldGrid3D(101, PlanetBiome.Temperate);
            grid.EnsureChunk(0, 0);
            var combat = new TacticalCombatEngine(grid, new Random(101));
            for (int c = 0; c < 10; c++)
            {
                ConsumableAndFoodRules.AdvanceCombatBuffs(session.PlayerSquad);
                ConsumableAndFoodRules.AdvanceDayBuffs(session.PlayerSquad);
                combat.EndEncounter();
            }

            Assert.AreEqual(600f, steakBuff.RemainingSeconds, 0.01f, "Fim de combate/dia não deve reduzir duração de comida.");
            Assert.AreEqual(900f, cryoBuff.RemainingSeconds, 0.01f, "Fim de combate/dia não deve reduzir duração de bebida.");
            Assert.AreEqual(300f, furyBuff.RemainingSeconds, 0.01f, "Fim de combate/dia não deve reduzir duração de poção.");

            // Tick em tempo real via GameSession.Tick(dt): decrementa suavemente todos os 3 buffs!
            session.Tick(18f);
            Assert.AreEqual(582f, steakBuff.RemainingSeconds, 0.01f);
            Assert.AreEqual(882f, cryoBuff.RemainingSeconds, 0.01f);
            Assert.AreEqual(282f, furyBuff.RemainingSeconds, 0.01f);
            Assert.AreEqual("09:42", PotionBuffSystem.FormatLiveCountdown(steakBuff.RemainingSeconds));

            // Avança 282s -> poção (300s) expira exatamente em 0, comidas/bebidas continuam ativas!
            var logs = new List<string>();
            PotionBuffSystem.TickPotionBuffs(session.PlayerSquad, 282f, logs);
            Assert.AreEqual(0, hero.ActivePotionBuffs.Count, "Poção de 5 min deve expirar após 300s totais.");
            Assert.AreEqual(2, hero.ActiveFoodBuffs.Count, "Comida (10 min) e bebida (15 min) continuam ativas aos 5 min.");
            Assert.AreEqual(300f, steakBuff.RemainingSeconds, 0.01f);
            Assert.AreEqual(600f, cryoBuff.RemainingSeconds, 0.01f);
            Assert.IsTrue(logs.Any(l => l.Contains("expirou")), "Expiração de poção deve registrar log.");

            // Avança mais 300s -> comida (600s) expira, bebida (900s) segue ativa com 300s restantes!
            logs.Clear();
            hero.TickActiveBuffs(300f, logs);
            Assert.AreEqual(1, hero.ActiveFoodBuffs.Count);
            Assert.AreEqual("drink_cryo_mineral_tonic", hero.ActiveFoodBuffs[0].FoodId);
            Assert.AreEqual(300f, cryoBuff.RemainingSeconds, 0.01f);
            Assert.IsTrue(logs.Any(l => l.Contains("expirou")), "Expiração de comida deve registrar log.");

            // Avança os 300s finais -> bebida expira e atributos voltam exatamente ao valor base!
            hero.TickActiveBuffs(300f, logs);
            Assert.AreEqual(0, hero.ActiveFoodBuffs.Count);
            Assert.AreEqual(baseAtk, hero.EffectiveAtk);
            Assert.AreEqual(baseDef, hero.EffectiveDef);
            Assert.AreEqual(baseMaxHp, hero.MaxHp);
            Assert.LessOrEqual(hero.CurrentHp, hero.MaxHp);
        }

        [Test]
        public void HeroStatusEffectsTray_AndModals_DisplayLiveCountdowns_AndNeverShowCombates()
        {
            var session = new GameSession(7712);
            var hero = session.PlayerSquad[0];
            session.Inventory.AddItem("food_atk_steak", 1);
            session.Inventory.AddItem("drink_cryo_mineral_tonic", 1);
            session.Inventory.AddItem("pot_fury_t1", 1);

            Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_atk_steak").Ok);
            Assert.IsTrue(session.DrinkBeverage(hero.UnitId, "drink_cryo_mineral_tonic").Ok);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_fury_t1").Ok);

            // Simula 18s passados -> 600s -> 582s ("09:42")
            PotionBuffSystem.TickPotionBuffs(session.PlayerSquad, 18f);

            var pos = new List<HeroActiveEffectViewData>();
            var neg = new List<HeroActiveEffectViewData>();
            HeroStatusEffectsTray.CollectEffects(hero, null, null, pos, neg);

            var steakView = pos.FirstOrDefault(e => e.Key == "food:food_atk_steak");
            var cryoView = pos.FirstOrDefault(e => e.Key == "drink:drink_cryo_mineral_tonic");
            var potView = pos.FirstOrDefault(e => e.Key == "pot:pot_fury_t1");
            var shieldView = pos.FirstOrDefault(e => e.Key == "hydration:shield");

            Assert.IsNotNull(steakView);
            Assert.IsNotNull(cryoView);
            Assert.IsNotNull(potView);
            Assert.IsNotNull(shieldView);

            Assert.AreEqual("09:42", steakView.FormatBadgeTimer());
            Assert.AreEqual("Restante: 09:42", steakView.FormatDetailedTimer());
            Assert.AreEqual("14:42", cryoView.FormatBadgeTimer());
            Assert.AreEqual("04:42", potView.FormatBadgeTimer());
            Assert.AreEqual("10h", shieldView.FormatBadgeTimer());

            foreach (var fx in pos)
            {
                StringAssert.DoesNotContain("combate", fx.FormatBadgeTimer().ToLowerInvariant());
                StringAssert.DoesNotContain("combate", fx.FormatDetailedTimer().ToLowerInvariant());
                StringAssert.DoesNotContain("x", fx.FormatBadgeTimer().ToLowerInvariant());
            }

            // Alerta de poção ativada nunca mostra "combates"
            var potDef = ItemCatalog.Get("pot_fury_t1");
            var payload = PotionActivationAlertModal.BuildActivatedPayload(
                potDef, hero, hero.ActivePotionBuffs[0], "", 0, portugueseOverride: true);
            StringAssert.Contains("5 min", payload.TimerOrDurationLine);
            StringAssert.DoesNotContain("combate", payload.TimerOrDurationLine.ToLowerInvariant());

            // Legado seguro: ActiveFoodBuff com RemainingSeconds = 0 não concede bônus nem aparece no HUD
            int atkBeforeLegacy = hero.EffectiveAtk;
            hero.ActiveFoodBuffs.Add(new ActiveFoodBuff
            {
                FoodId = "food_def_fondue",
                Name = "Fondue Legado Expirado",
                RemainingSeconds = 0f,
                BuffAtk = 99,
                BuffDef = 99
            });
            Assert.AreEqual(atkBeforeLegacy, hero.EffectiveAtk);
            HeroStatusEffectsTray.CollectEffects(hero, null, null, pos, neg);
            Assert.IsFalse(pos.Any(e => e.Key == "food:food_def_fondue"));
        }

        [Test]
        public void FormatHelpers_ProduceCleanMinuteAndCountdownStrings()
        {
            Assert.AreEqual("5 min", PotionBuffSystem.FormatDurationLabel(300f));
            Assert.AreEqual("10 min", PotionBuffSystem.FormatDurationLabel(600f));
            Assert.AreEqual("15 min", PotionBuffSystem.FormatDurationLabel(900f));
            Assert.AreEqual("20 min", PotionBuffSystem.FormatDurationLabel(1200f));
            Assert.AreEqual("45s", PotionBuffSystem.FormatDurationLabel(45f));
            Assert.AreEqual("09:42", PotionBuffSystem.FormatLiveCountdown(582f));
            Assert.AreEqual("00:45", PotionBuffSystem.FormatLiveCountdown(45f));
            Assert.AreEqual("1:05:00", PotionBuffSystem.FormatLiveCountdown(3900f));
            Assert.AreEqual("00:00", PotionBuffSystem.FormatLiveCountdown(0f));
        }
    }
}
