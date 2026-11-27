using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    public class GemSocketSystemTests
    {
        [Test]
        public void CatalogRegistersAll36GemsAcross6FamiliesAnd6Tiers_WithMonotonicScaling()
        {
            int totalFound = 0;
            for (int f = 0; f < GemSocketCatalog.FamilyCount; f++)
            {
                var family = (GemFamily)f;
                int prevPrice = 0;
                for (int t = 1; t <= GemSocketCatalog.TierCount; t++)
                {
                    string id = GemSocketCatalog.BuildGemId(family, t);
                    var def = ItemCatalog.Get(id);
                    Assert.IsNotNull(def, $"Gema ausente no ItemCatalog: {id}");
                    Assert.IsTrue(GemSocketManager.IsGem(def), $"GemSocketManager.IsGem deve retornar true para {id}");
                    Assert.AreEqual((EquipmentRarityTier)t, def.RarityTier, $"RarityTier incorreta para {id}");
                    Assert.Greater(def.BasePrice, prevPrice, $"Preço da gema {id} deve crescer com o Tier.");
                    Assert.IsNotEmpty(GemSocketManager.BuildGemShortBonusText(def), $"Gema {id} precisa conceder bônus reais.");
                    var tex = Resources.Load<Texture2D>($"Textures/UI/Items/{id}");
                    Assert.IsNotNull(tex, $"Arte 2D dedicada ausente em Resources/Textures/UI/Items/{id}.png");
                    prevPrice = def.BasePrice;
                    totalFound++;
                }
            }

            Assert.AreEqual(36, totalFound, "Catálogo oficial deve conter exatamente 36 Gemas (6 famílias × 6 Tiers).");
        }

        [Test]
        public void UniqueWeaponAwakens0To5GemSlotsByHeroLevel_AndRejectsLockedSockets()
        {
            var inv = new InventorySystem();
            inv.AddItem("wpn_leg_paladina_solar", 1);
            inv.AddItem("gem_rubi_t2", 5);

            var unit = new CombatUnitState { UnitId = "hero_test", Name = "Herói Teste", Level = 1 };
            Assert.IsTrue(EquipmentManager.EquipItem(unit, "wpn_leg_paladina_solar", inv, out _));

            // Lv. 1 -> 0 slots abertos (máximo potencial = 5)
            Assert.AreEqual(5, GemSocketManager.GetMaxPossibleSlotCount(unit, EquipmentSlot.Weapon));
            Assert.AreEqual(0, GemSocketManager.GetUnlockedSlotCount(unit, EquipmentSlot.Weapon));
            Assert.IsFalse(GemSocketManager.SocketGem(unit, EquipmentSlot.Weapon, 0, "gem_rubi_t2", inv, out string lockMsg));
            StringAssert.Contains("15", lockMsg);

            // Progressão oficial: Lv.15=1, Lv.30=2, Lv.50=3, Lv.70=4, Lv.85=5
            unit.Level = 15; Assert.AreEqual(1, GemSocketManager.GetUnlockedSlotCount(unit, EquipmentSlot.Weapon));
            unit.Level = 30; Assert.AreEqual(2, GemSocketManager.GetUnlockedSlotCount(unit, EquipmentSlot.Weapon));
            unit.Level = 50; Assert.AreEqual(3, GemSocketManager.GetUnlockedSlotCount(unit, EquipmentSlot.Weapon));
            unit.Level = 70; Assert.AreEqual(4, GemSocketManager.GetUnlockedSlotCount(unit, EquipmentSlot.Weapon));
            unit.Level = 85; Assert.AreEqual(5, GemSocketManager.GetUnlockedSlotCount(unit, EquipmentSlot.Weapon));

            // No Lv.85, engasta todas as 5 gemas nos 5 slots despertados!
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(GemSocketManager.SocketGem(unit, EquipmentSlot.Weapon, i, "gem_rubi_t2", inv, out string msg), msg);
            }
            Assert.AreEqual(5, GemSocketManager.CountSocketedGems(unit, EquipmentSlot.Weapon));
            Assert.AreEqual(0, inv.GetCount("gem_rubi_t2"));
        }

        [Test]
        public void SocketedGemsApplyRealCombatStats_SwapCleanly_AndAutoReturnOnUnequip()
        {
            var inv = new InventorySystem();
            inv.AddItem("wpn_leg_paladina_solar", 1);
            inv.AddItem("gem_rubi_t4", 1);
            inv.AddItem("gem_esmeralda_t4", 1);
            inv.AddItem("gem_ametista_t5", 1);

            var unit = new CombatUnitState { UnitId = "hero_stats", Name = "Kael", Level = 70 };
            Assert.IsTrue(EquipmentManager.EquipItem(unit, "wpn_leg_paladina_solar", inv, out _));

            int baseAtk = unit.EffectiveAtk;
            float baseCrit = unit.BonusCritChance;
            int baseSpd = unit.EffectiveSpeed;
            float baseAspd = unit.EquippedAttackSpeedBonusPercent;
            float baseElemRes = unit.EquippedAllElementalResistBonusPercent;

            // Engasta Rubi T4 (+22 ATK, +7% Crít) + Esmeralda T4 (+5 SPD, +12% ASPD) + Ametista T5 (+22% ElemRes)
            Assert.IsTrue(GemSocketManager.SocketGem(unit, EquipmentSlot.Weapon, 0, "gem_rubi_t4", inv, out _));
            Assert.IsTrue(GemSocketManager.SocketGem(unit, EquipmentSlot.Weapon, 1, "gem_esmeralda_t4", inv, out _));
            Assert.IsTrue(GemSocketManager.SocketGem(unit, EquipmentSlot.Weapon, 2, "gem_ametista_t5", inv, out _));

            var rubiT4 = ItemCatalog.Get("gem_rubi_t4");
            var esmT4 = ItemCatalog.Get("gem_esmeralda_t4");
            var ameT5 = ItemCatalog.Get("gem_ametista_t5");

            Assert.Greater(unit.EffectiveAtk, baseAtk, "Gema Rubi T4 deve somar ATK real.");
            Assert.AreEqual(baseCrit + rubiT4.BonusCritChance, unit.BonusCritChance, 0.001f, "Gema Rubi T4 deve somar Crítico real.");
            Assert.AreEqual(baseSpd + esmT4.BonusSpeed, unit.EffectiveSpeed, "Gema Esmeralda T4 deve somar SPD real.");
            Assert.AreEqual(baseAspd + esmT4.BonusAttackSpeedPercent, unit.EquippedAttackSpeedBonusPercent, 0.001f);
            Assert.AreEqual(baseElemRes + ameT5.BonusElementalResistPercent, unit.EquippedAllElementalResistBonusPercent, 0.001f);

            // Troca de gema no Slot #0 (Rubi T4 -> Safira T3) devolve Rubi T4 ao inventário
            inv.AddItem("gem_safira_t3", 1);
            Assert.IsTrue(GemSocketManager.SocketGem(unit, EquipmentSlot.Weapon, 0, "gem_safira_t3", inv, out _));
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t4"), "Gema substituída deve retornar ao inventário.");
            Assert.AreEqual("gem_safira_t3", GemSocketManager.GetSocketedGemId(unit, EquipmentSlot.Weapon, 0));

            // Remoção direta devolve Safira T3
            Assert.IsTrue(GemSocketManager.UnsocketGem(unit, EquipmentSlot.Weapon, 0, inv, out _));
            Assert.AreEqual(1, inv.GetCount("gem_safira_t3"));
            Assert.IsNull(GemSocketManager.GetSocketedGemId(unit, EquipmentSlot.Weapon, 0));

            // Desequipar arma devolve automaticamente as gemas restantes (Esmeralda T4 + Ametista T5) e zera bônus!
            Assert.IsTrue(EquipmentManager.UnequipSlot(unit, EquipmentSlot.Weapon, inv, out _));
            Assert.AreEqual(1, inv.GetCount("gem_esmeralda_t4"));
            Assert.AreEqual(1, inv.GetCount("gem_ametista_t5"));
            Assert.AreEqual(0, unit.SocketedGems.Count);
        }

        [Test]
        public void GemFusion2To1_RespectsChances_Consumes2OnSuccess_LosesOnly1AndCostOnFailure()
        {
            // Verifica tabela exata de probabilidades: 75% -> 60% -> 45% -> 20% -> 10%
            Assert.AreEqual(75, GemSocketManager.GetFusionSuccessChancePercent(1));
            Assert.AreEqual(60, GemSocketManager.GetFusionSuccessChancePercent(2));
            Assert.AreEqual(45, GemSocketManager.GetFusionSuccessChancePercent(3));
            Assert.AreEqual(20, GemSocketManager.GetFusionSuccessChancePercent(4));
            Assert.AreEqual(10, GemSocketManager.GetFusionSuccessChancePercent(5));

            var inv = new InventorySystem { Gold = 50000 };
            inv.AddItem("gem_rubi_t1", 2);

            // 1. SUCESSO (2x T1 -> 1x T2) usando Soberanos (forcedRoll = 0.10 < 0.75)
            int sobBefore = inv.Gold;
            var okOutcome = GemSocketManager.TryFuseTwoGems("gem_rubi_t1", inv, out string t2Id, out string msg, forcedRoll: 0.10);
            Assert.AreEqual(GemFusionOutcome.Succeeded, okOutcome, msg);
            Assert.AreEqual("gem_rubi_t2", t2Id);
            Assert.AreEqual(0, inv.GetCount("gem_rubi_t1"), "Sucesso deve consumir as 2 gemas base.");
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t2"), "Sucesso deve conceder 1 gema T2.");
            Assert.AreEqual(sobBefore - GemSocketManager.GetFusionSovereignCost(1), inv.Gold);

            // 2. INVÁLIDO: apenas 1 gema T2 não permite combinar e não gasta nada
            int sobCheck = inv.Gold;
            Assert.AreEqual(GemFusionOutcome.Invalid, GemSocketManager.TryFuseTwoGems("gem_rubi_t2", inv, out _, out _, forcedRoll: 0.0));
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t2"));
            Assert.AreEqual(sobCheck, inv.Gold);

            // 3. FALHA (2x T2 com forcedRoll = 0.85 >= 0.60): perde APENAS 1 gema (sobra 1!) e perde os Soberanos investidos!
            inv.AddItem("gem_rubi_t2", 1); // total = 2x T2
            int sobBeforeFail = inv.Gold;
            var failOutcome = GemSocketManager.TryFuseTwoGems("gem_rubi_t2", inv, out string failUpgraded, out string failMsg, forcedRoll: 0.85);
            Assert.AreEqual(GemFusionOutcome.Failed, failOutcome, failMsg);
            Assert.IsNull(failUpgraded);
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t2"), "Na falha, jogador perde apenas 1 runa/gema e fica com 1!");
            Assert.AreEqual(0, inv.GetCount("gem_rubi_t3"));
            Assert.AreEqual(sobBeforeFail - GemSocketManager.GetFusionSovereignCost(2), inv.Gold, "Na falha, o recurso investido deve ser perdido.");

            // 4. FALHA e SUCESSO com Pó de Cristal (T4 -> T5 = 20%):
            inv.AddItem("gem_opala_t4", 2);
            int dust = 500;
            var dustFail = GemSocketManager.TryFuseTwoGemsWithDust("gem_opala_t4", inv, ref dust, out _, out _, forcedRoll: 0.50);
            Assert.AreEqual(GemFusionOutcome.Failed, dustFail);
            Assert.AreEqual(1, inv.GetCount("gem_opala_t4"), "Falha com Pó de Cristal preserva 1 gema.");
            Assert.AreEqual(500 - GemSocketManager.GetFusionDustCost(4), dust, "Falha com Pó de Cristal consome o Pó investido.");

            inv.AddItem("gem_opala_t4", 1); // volta para 2x T4
            var dustOk = GemSocketManager.TryFuseTwoGemsWithDust("gem_opala_t4", inv, ref dust, out string t5Id, out _, forcedRoll: 0.15);
            Assert.AreEqual(GemFusionOutcome.Succeeded, dustOk);
            Assert.AreEqual("gem_opala_t5", t5Id);
            Assert.AreEqual(1, inv.GetCount("gem_opala_t5"));

            // 5. T6 já é o máximo (Invalid)
            inv.AddItem("gem_opala_t6", 2);
            Assert.AreEqual(GemFusionOutcome.Invalid, GemSocketManager.TryFuseTwoGems("gem_opala_t6", inv, out _, out _, forcedRoll: 0.0));

            // 6. Validação estatística em 10.000 combinações T4->T5 (alvo 20% ± 2%)
            var rng = new System.Random(7742);
            int wins = 0;
            const int trials = 10000;
            for (int i = 0; i < trials; i++)
            {
                var tInv = new InventorySystem { Gold = 10000 };
                tInv.AddItem("gem_rubi_t4", 2);
                if (GemSocketManager.TryFuseTwoGems("gem_rubi_t4", tInv, out _, out _, rng: rng) == GemFusionOutcome.Succeeded)
                    wins++;
            }
            double rate = wins / (double)trials;
            Assert.That(rate, Is.InRange(0.18, 0.22), $"Taxa T4->T5 esperada ~20%, obtida {rate:P2}.");
        }

        [Test]
        public void SocketedGemsPersistAcrossSaveAndLoad_AndTreasureChestsContainValidGems()
        {
            var session = new GameSession(7742);
            try
            {
                var leader = session.PlayerSquad[0];
                leader.Level = 50;
                session.Inventory.AddItem("wpn_leg_paladina_solar", 1);
                session.Inventory.AddItem("gem_diamante_t4", 1);
                Assert.IsTrue(EquipmentManager.EquipItem(leader, "wpn_leg_paladina_solar", session.Inventory, out _));
                Assert.IsTrue(GemSocketManager.SocketGem(leader, EquipmentSlot.Weapon, 0, "gem_diamante_t4", session.Inventory, out _));
                int expectedDef = leader.EffectiveDef;
                int expectedHp = leader.MaxHp;

                var repo = new LocalJsonSaveRepository();
                string json = repo.SerializeToJson(session);

                var restored = new GameSession(7742);
                try
                {
                    repo.DeserializeFromJson(restored, json);
                    var restoredLeader = restored.PlayerSquad[0];
                    Assert.AreEqual("gem_diamante_t4", GemSocketManager.GetSocketedGemId(restoredLeader, EquipmentSlot.Weapon, 0));
                    Assert.AreEqual(expectedDef, restoredLeader.EffectiveDef, "DEF com gema engastada deve persistir no Save/Load.");
                    Assert.AreEqual(expectedHp, restoredLeader.MaxHp, "MaxHP com gema engastada deve persistir no Save/Load.");
                }
                finally
                {
                    restored.Dispose();
                }

                // Baús de todos os 11 planetas possuem gemas válidas integradas
                var galaxy = new StarGalaxySystem(7742);
                foreach (var p in galaxy.Planets)
                {
                    var table = TreasureChestCatalog.GetTableForPlanet(p.PlanetId);
                    bool hasGem = table.NormalItems.Exists(GemSocketManager.IsGem)
                               || table.RareItems.Exists(GemSocketManager.IsGem)
                               || table.LegendaryJackpotItems.Exists(GemSocketManager.IsGem);
                    Assert.IsTrue(hasGem, $"Baú do planeta {p.PlanetId} deve conter gemas válidas.");
                }
            }
            finally
            {
                session.Dispose();
            }
        }
    }
}
