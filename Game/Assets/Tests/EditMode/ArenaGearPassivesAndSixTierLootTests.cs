using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    public class ArenaGearPassivesAndSixTierLootTests
    {
        [Test]
        public void Arena360_GearPassives_StartupBuffs_Mitigation_Reflect_KnockbackImmunity_AndDebuffBlock_Work()
        {
            var arena = new RealTimeTacticalCombatEngine(new Random(42));

            // 1. Armadura T6 Deus Muralha: Protect + Shell + Reraise + -25% dano + Imune Knockback + Imune Petrify/Doom
            var tankUnit = new CombatUnitState
            {
                UnitId = "hero_tank",
                Name = "Kael Muralha",
                IsPlayerTeam = true,
                Level = 50,
                EquippedArmorId = "eq_t6_hv_deus_muralha",
                EquippedRingId = "ring_prot_t6"
            };
            var tank = new FFXICombatant
            {
                UnitId = "hero_tank",
                Name = "Kael Muralha",
                IsPlayerTeam = true,
                PositionX = 0f,
                PositionZ = 0f
            };
            tank.SyncFromCombatUnit(tankUnit);
            arena.AddCombatant(tank);

            Assert.IsTrue(tank.HasStatus(StatusEffectType.Protect), "eq_t6_hv_deus_muralha deve conceder Protect no início da Arena 360°.");
            Assert.IsTrue(tank.HasStatus(StatusEffectType.Shell), "eq_t6_hv_deus_muralha deve conceder Shell no início da Arena 360°.");
            Assert.IsTrue(tank.HasStatus(StatusEffectType.Reraise), "eq_t6_hv_deus_muralha deve conceder Reraise no início da Arena 360°.");

            // Imunidade a Knockback: empurrão não deve mover o tank!
            var boss = new FFXICombatant
            {
                UnitId = "boss_01",
                Name = "Colosso",
                IsPlayerTeam = false,
                MaxHp = 10000,
                CurrentHp = 10000,
                PositionX = 0f,
                PositionZ = 2.0f,
                EquippedArmorId = "eq_t5_hv_monolito" // Reflete 20% de todo dano!
            };
            arena.AddCombatant(boss);

            float beforeZ = tank.PositionZ;
            arena.ExecuteKnockbackPush("boss_01", "hero_tank", 4.0f);
            Assert.AreEqual(beforeZ, tank.PositionZ, 0.01f, "eq_t6_hv_deus_muralha deve bloquear Knockback na Arena 360°.");

            // Imunidade a Slow/Stop com Borboleta T6
            var butterfly = new FFXICombatant
            {
                UnitId = "hero_butterfly",
                Name = "Borboleta",
                IsPlayerTeam = true,
                EquippedArmorId = "eq_t6_md_borboleta",
                PositionX = 3f,
                PositionZ = 0f
            };
            arena.AddCombatant(butterfly);
            Assert.IsTrue(butterfly.HasStatus(StatusEffectType.Haste), "eq_t6_md_borboleta deve iniciar com Haste.");
            arena.ApplyTimeSlowOrStop("boss_01", "hero_butterfly");
            Assert.IsFalse(butterfly.HasStatus(StatusEffectType.Slow), "eq_t6_md_borboleta deve bloquear Slow na Arena 360°.");

            // Reflexo de dano de eq_t5_hv_monolito (20% de todo dano volta ao atacante!)
            int tankHpBefore = tank.CurrentHp;
            int dmgDealt = arena.CastElementalMagic("hero_tank", "boss_01", ElementType.Fire, 350, 20);
            Assert.Greater(dmgDealt, 0);
            Assert.Less(tank.CurrentHp, tankHpBefore, "eq_t5_hv_monolito deve refletir dano de volta ao atacante na Arena 360°.");
        }

        [Test]
        public void Arena360_GearPassives_MpCostDiscount_AndElementalResist_MatchTacticalEngine()
        {
            var arena = new RealTimeTacticalCombatEngine(new Random(77));

            var mage = new FFXICombatant
            {
                UnitId = "mage_t6",
                Name = "Oráculo",
                IsPlayerTeam = true,
                MaxMp = 500,
                CurrentMp = 500,
                Int = 150,
                MagicAttackBonus = 220,
                EquippedArmorId = "eq_t6_lt_oraculo_sup", // -30% MP cost +50% MAG
                EquippedNecklaceId = "neck_arc_fire_t6",  // -15% MP cost adicional em arc_fire (= -45% total!)
                PositionX = 0f,
                PositionZ = 0f
            };
            var targetPlain = new FFXICombatant
            {
                UnitId = "dummy_plain",
                Name = "Alvo Comum",
                IsPlayerTeam = false,
                MaxHp = 20000,
                CurrentHp = 20000,
                PositionX = 0f,
                PositionZ = 5f
            };
            var targetRes = new FFXICombatant
            {
                UnitId = "dummy_res",
                Name = "Alvo Protegido",
                IsPlayerTeam = false,
                MaxHp = 20000,
                CurrentHp = 20000,
                EquippedRingId = "ring_prot_t6",
                EquippedAllElementalResistBonusPercent = 0.42f,
                PositionX = 1f,
                PositionZ = 5f
            };
            arena.AddCombatant(mage);
            arena.AddCombatant(targetPlain);
            arena.AddCombatant(targetRes);

            int mpBefore = mage.CurrentMp;
            int dmgPlain = arena.CastElementalMagic("mage_t6", "dummy_plain", ElementType.Fire, 400, 100);
            int mpSpent = mpBefore - mage.CurrentMp;
            Assert.AreEqual(55, mpSpent, "Armadura Oráculo T6 (-30%) + Colar Fogo T6 (-15%) devem reduzir custo de 100 MP para 55 MP.");

            int dmgRes = arena.CastElementalMagic("mage_t6", "dummy_res", ElementType.Fire, 400, 100);
            Assert.Less(dmgRes, dmgPlain, "Anel de Proteção T6 (+42% resistência elemental) deve reduzir claramente o dano mágico na Arena 360°.");
        }

        [Test]
        public void SixTierEquipment_FullCoverage_InPlanetChests_Shops_BattleDrops_AndSideQuests()
        {
            TreasureChestCatalog.EnsureInitialized();

            string[] planets =
            {
                "planet_terra_verde", "planet_khardun", "planet_oceania", "planet_ferrum",
                "planet_cristal", "planet_vulcan", "planet_duna", "planet_vyr",
                "planet_fenda", "planet_eclipse", "planet_anu_core"
            };

            var reachableInChests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string pid in planets)
            {
                var table = TreasureChestCatalog.GetTableForPlanet(pid);
                Assert.IsNotNull(table);
                foreach (var id in table.NormalItems) reachableInChests.Add(id);
                foreach (var id in table.RareItems) reachableInChests.Add(id);
                foreach (var id in table.EpicItems) reachableInChests.Add(id);
                foreach (var id in table.LegendaryJackpotItems) reachableInChests.Add(id);

                // Loja planetária de cada planeta tem equipamentos 6 Tiers reais!
                var shopPool = SixTierLootAndShopCatalog.GetPlanetShopEquipmentIds(pid);
                Assert.GreaterOrEqual(shopPool.Count, 10, $"Planeta {pid} deve vender ao menos 10 equipamentos 6 Tiers.");
            }

            // Verifica cobertura 100% das 36 Armaduras (eq_t1..t6_hv/md/lt_*) e dos 30 Anéis (ring_*_t1..t6) nos Baús!
            int checkedArmors = 0;
            int checkedRings = 0;
            foreach (var def in ItemCatalog.All)
            {
                if (def == null || def.Category != ItemCategory.Equipment) continue;
                if (def.Id.StartsWith("eq_t", StringComparison.OrdinalIgnoreCase) && def.EquipSlot == EquipmentSlot.Armor)
                {
                    checkedArmors++;
                    Assert.IsTrue(reachableInChests.Contains(def.Id), $"Armadura {def.Id} não está acessível em nenhum baú planetário!");
                }
                else if (def.Id.StartsWith("ring_", StringComparison.OrdinalIgnoreCase) && (def.EquipSlot == EquipmentSlot.Ring || def.EquipSlot == EquipmentSlot.Ring2))
                {
                    checkedRings++;
                    Assert.IsTrue(reachableInChests.Contains(def.Id), $"Anel {def.Id} não está acessível em nenhum baú planetário!");
                }
            }
            Assert.AreEqual(36, checkedArmors, "Deve validar todas as 36 Armaduras 6 Tiers.");
            Assert.AreEqual(30, checkedRings, "Deve validar todos os 30 Anéis 6 Tiers.");

            // ResolveBattleRewardsWithSixTierLoot garante drops 6 Tiers em chefes!
            var rewards = WeaponTierAndCrystalLootSystem.ResolveBattleRewardsWithSixTierLoot(
                "planet_vulcan", 5, 3, isBossEncounter: true, null, true, null, null, new Random(123));
            Assert.GreaterOrEqual(rewards.CollectedLootItems.Count, 1, "Chefe deve garantir ao menos 1 equipamento 6 Tiers no 3º Pilar.");
            Assert.IsNotNull(ItemCatalog.Get(rewards.CollectedLootItems[0]));

            // Contratos de Recompensa Mundial entregam BonusEquipmentRewardItemId válido!
            var sq = SideQuestCatalog.Get("sq_world_monster_bounty");
            Assert.IsNotNull(sq);
            Assert.IsFalse(string.IsNullOrEmpty(sq.BonusEquipmentRewardItemId));
            Assert.IsNotNull(ItemCatalog.Get(sq.BonusEquipmentRewardItemId));
        }

        [Test]
        public void DwarfMerchant_ShipEngineRoom_UnlocksSixTierEquipment_PreservingZeroMarkupPotions()
        {
            var merchant = new KoorDwarfMerchantSystem();
            // Na caverna ainda não desbloqueia equipamentos 6 Tiers da oficina da nave
            Assert.AreEqual(0, merchant.SyncShipBlacksmithEquipmentStock(heroLevel: 40, highestChapterUnlocked: 5));

            // Após resgate para a Sala de Máquinas: 0% juros, poções ilimitadas + equipamentos T1..T3!
            merchant.RelocateToShipEngineRoomAfterRescue();
            int added = merchant.SyncShipBlacksmithEquipmentStock(heroLevel: 40, highestChapterUnlocked: 5);
            Assert.Greater(added, 20, "Anão na Sala de Máquinas deve liberar o catálogo T1..T3 de equipamentos.");

            var healDef = ItemCatalog.Get("pot_heal");
            Assert.AreEqual(healDef.BasePrice, merchant.GetBuyPrice("pot_heal"), "Poção de Vida segue a 0% juros na Nave.");
            Assert.Less(merchant.GetRemainingStock("pot_heal"), 0, "Poção de Vida segue ilimitada na Nave.");

            var armorDef = ItemCatalog.Get("eq_t3_hv_fortaleza");
            Assert.IsNotNull(merchant.GetEntry("eq_t3_hv_fortaleza"), "Armadura T3 deve estar disponível na loja do Anão no Lv. 40.");
            Assert.AreEqual(armorDef.BasePrice, merchant.GetBuyPrice("eq_t3_hv_fortaleza"), "Equipamentos no Anão da Nave também têm 0% de juros!");
        }
    }
}
