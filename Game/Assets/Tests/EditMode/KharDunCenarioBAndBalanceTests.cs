using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class KharDunCenarioBAndBalanceTests
    {
        [Test]
        public void CenarioB_48x32_FourPillars_AbyssBlocksIsland_CrystalBridgeUnlocksPedestalAndHiddenPortal()
        {
            var grid = KharDunCenarioBGridData.Build();
            Assert.AreEqual(48, KharDunCenarioBGridData.Width);
            Assert.AreEqual(32, KharDunCenarioBGridData.Height);
            Assert.IsFalse(KharDunCenarioBGridData.HasMonsters, "O Mapa das Torres (Cenário B) NÃO deve ter monstros!");

            string[] requiredSockets =
            {
                "Socket_EntryStairs_CenarioB", "Socket_PlayerSpawn_B", "Socket_Checkpoint_CenarioB_Entry",
                "Socket_FloorInscription_Tablet",
                "Socket_PuzzlePillar_NE", "Socket_PuzzlePillar_SE", "Socket_PuzzlePillar_NW", "Socket_PuzzlePillar_SW",
                "Socket_CrystalBridge", "Socket_CrystalPedestal",
                "Socket_Portal_ToCenarioC", "Trigger_ToCenarioC"
            };

            foreach (var name in requiredSockets)
                Assert.IsNotNull(grid.Sockets.Find(s => s.Name == name), $"Socket ausente no Cenário B: {name}");

            // 1. ANTES do enigma (ponte oculta): alcança Placa, todos os 4 Pilares e o Portal a Oeste, mas NÃO atravessa o Precipício!
            var beforeBridge = grid.ComputeReachableFromSpawn(bridgeMaterialized: false, maxStepDelta: 1);
            string[] outerReachable =
            {
                "Socket_FloorInscription_Tablet",
                "Socket_PuzzlePillar_NE", "Socket_PuzzlePillar_SE", "Socket_PuzzlePillar_NW", "Socket_PuzzlePillar_SW",
                "Socket_Portal_ToCenarioC"
            };
            foreach (var name in outerReachable)
            {
                var s = grid.Sockets.Find(x => x.Name == name);
                Assert.IsTrue(beforeBridge[s.GridX, s.GridY], $"Socket {name} precisa ser alcançável no anel externo ANTES da ponte!");
            }
            var pedestal = grid.Sockets.Find(x => x.Name == "Socket_CrystalPedestal");
            Assert.IsFalse(beforeBridge[pedestal.GridX, pedestal.GridY], "PRECIPÍCIO deve impedir acesso à Ilha Central antes do enigma!");

            // 2. DEPOIS do enigma (Ponte de Cristal ativa): atravessa o precipício até o Cristal no pedestal!
            var afterBridge = grid.ComputeReachableFromSpawn(bridgeMaterialized: true, maxStepDelta: 1);
            Assert.IsTrue(afterBridge[pedestal.GridX, pedestal.GridY], "Ponte de Cristal precisa conectar o anel externo até o Pedestal do Cristal!");

            // 3. Cenário B (Mapa das Torres) tem ZERO monstros — pure puzzle!
            int monsterSockets = 0;
            foreach (var s in grid.Sockets)
            {
                if (s.Category == KharDunCenarioBSocketCategory.CavernEncounterEnemy || s.Category == KharDunCenarioBSocketCategory.AmbushStoneMonster)
                    monsterSockets++;
            }
            Assert.AreEqual(0, monsterSockets, "O Mapa das Torres (Cenário B) não deve possuir nenhum monstro!");
        }

        [Test]
        public void Scene_KharDun_CenarioB_ExistsOnDisk()
        {
            string sceneFullPath = Path.Combine(Application.dataPath, "Scenes", "Scene_KharDun_CenarioB.unity");
            Assert.IsTrue(File.Exists(sceneFullPath), $"Cena {sceneFullPath} precisa estar criada!");
        }

        [Test]
        public void EarlyGameBalance_SmallDamageNumbers_Lv1VsLv3IsDeath_Lv1VsLv2WinnableWithCritsAndPotion_AndXpCurve()
        {
            // 1) Dano pequeno no início (1, 2, 3...)
            var duel1v1 = CombatEarlyGameBalanceSystem.SimulateEarlyDuel(heroLevel: 1, enemyLevel: 1, useSkilledTacticsAndCrits: false);
            Assert.IsTrue(duel1v1.HeroWon, "Herói Lv.1 deve vencer monstro Lv.1.");
            Assert.That(duel1v1.HeroAvgHitDamage, Is.InRange(2, 4), $"Dano inicial Lv.1 vs Lv.1 deve ser pequeno (2..4), foi {duel1v1.HeroAvgHitDamage}.");
            Assert.That(duel1v1.EnemyAvgHitDamage, Is.InRange(1, 3), $"Dano do monstro Lv.1 no herói Lv.1 deve ser pequeno (1..3), foi {duel1v1.EnemyAvgHitDamage}.");

            // 2) Lv.1 vs Lv.2: difícil sem tática/poção, MAS vencível batendo bem (flanco/crítico) + Poção de Vida T1 (% HP/s)!
            var duel1v2Reckless = CombatEarlyGameBalanceSystem.SimulateEarlyDuel(heroLevel: 1, enemyLevel: 2, useSkilledTacticsAndCrits: false, healingPotionsTierToUse: 0);
            var duel1v2Skilled = CombatEarlyGameBalanceSystem.SimulateEarlyDuel(heroLevel: 1, enemyLevel: 2, useSkilledTacticsAndCrits: true, healingPotionsTierToUse: 1);
            Assert.IsFalse(duel1v2Reckless.HeroWon, "Lv.1 contra Lv.2 sem tática/crítico/poção deve perder (batalha difícil!).");
            Assert.IsTrue(duel1v2Skilled.HeroWon, "Lv.1 contra Lv.2 jogando bem (críticos + Poção T1 %HP/s) deve conseguir vencer!");
            Assert.Greater(duel1v2Skilled.TotalPotionHpHealed, 0, "Poção de Vida T1 deve recuperar HP por segundo durante a luta!");

            // 3) Lv.1 vs Lv.3: DEATH certa mesmo jogando bem e usando Poção T1!
            var duel1v3 = CombatEarlyGameBalanceSystem.SimulateEarlyDuel(heroLevel: 1, enemyLevel: 3, useSkilledTacticsAndCrits: true, healingPotionsTierToUse: 1);
            Assert.IsFalse(duel1v3.HeroWon, "Herói Lv.1 enfrentando monstro Lv.3 precisa ser DEATH garantida!");
            Assert.LessOrEqual(duel1v3.HeroAvgHitDamage, 2, "Herói Lv.1 quase não deve arranhar monstro Lv.3 (1..2 de dano).");

            // 4) Poções de Vida em % HP/s sobem monotonicamente da Tier 1 (3.5%/s) até Tier 6 (14.5%/s)
            float prevRate = 0f;
            foreach (var tier in CombatEarlyGameBalanceSystem.HealingPotionTiers)
            {
                Assert.Greater(tier.HealPercentPerSecond, prevRate, $"Tier {tier.Tier} deve recuperar %/s maior que a anterior!");
                Assert.IsNotNull(ItemCatalog.Get(tier.ItemId), $"Poção {tier.ItemId} precisa estar registrada no ItemCatalog!");
                prevRate = tier.HealPercentPerSecond;
            }

            // Valida tick real em % MaxHP/s via UseMedicalItem + TickPotionBuffs
            var hero = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(1);
            hero.CurrentHp = 10;
            var inv = new InventorySystem();
            inv.AddItem("pot_heal", 2);
            bool used = ConsumableAndFoodRules.UseMedicalItem("pot_heal", hero, null, inv, false, out _);
            Assert.IsTrue(used);
            int hpAfterOpen = hero.CurrentHp;
            PotionBuffSystem.TickPotionBuffs(new[] { hero }, 5.0f);
            Assert.Greater(hero.CurrentHp, hpAfterOpen, "TickPotionBuffs deve continuar recuperando % MaxHP por segundo!");

            // 5) Curva de XP: 1ª batalha (3 monstros Lv.1) sobe pro Lv.2; depois precisa de 3+ batalhas pro Lv.3!
            var progHero = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(1);
            int battle1Xp = 3 * CombatEarlyGameBalanceSystem.ComputeEnemyKillXp(1);
            ExperienceSystem.AwardExperience(progHero, battle1Xp, 15);
            Assert.AreEqual(2, progHero.Level, "1ª batalha (3 monstros Lv.1) deve subir exatamente para o Lv.2!");

            // 2 batalhas adicionais ainda NÃO chegam no Lv.3; na 3ª+ batalha alcança Lv.3!
            int battleLv1Xp = 3 * CombatEarlyGameBalanceSystem.ComputeEnemyKillXp(1);
            ExperienceSystem.AwardExperience(progHero, battleLv1Xp, 15);
            ExperienceSystem.AwardExperience(progHero, battleLv1Xp, 15);
            Assert.AreEqual(2, progHero.Level, "Com apenas 2 batalhas extras ainda não deve subir para o Lv.3!");
            ExperienceSystem.AwardExperience(progHero, battleLv1Xp * 2, 15);
            Assert.AreEqual(3, progHero.Level, "Após 3–4 batalhas no Lv.2 deve subir para o Lv.3!");
            Assert.Greater(ExperienceSystem.XpForNextLevel(3), ExperienceSystem.XpForNextLevel(2) * 2,
                "Lv.3 -> Lv.4 deve ficar significativamente mais difícil!");
        }

        [Test]
        public void HealingPotions_Restore15PercentManaAt1PercentPerSecOnT1_AndScaleMonotonicallyThroughT6()
        {
            // 1) T1 = 1%/s por 15s = 15% Mana total; T1..T6 crescem monotonicamente em taxa/s e total
            var t1 = CombatEarlyGameBalanceSystem.GetHealingPotionSpec("pot_heal");
            Assert.NotNull(t1);
            Assert.AreEqual(0.01f, t1.ManaPercentPerSecond, 0.0001f);
            Assert.AreEqual(15f, t1.ManaDurationSeconds, 0.001f);
            Assert.AreEqual(0.15f, t1.TotalManaPercentRestored, 0.0001f);

            float prevMpRate = 0f;
            float prevMpTotal = 0f;
            foreach (var tier in CombatEarlyGameBalanceSystem.HealingPotionTiers)
            {
                Assert.Greater(tier.ManaPercentPerSecond, prevMpRate, $"Tier {tier.Tier} deve restaurar % MP/s maior que a anterior.");
                Assert.Greater(tier.TotalManaPercentRestored, prevMpTotal, $"Tier {tier.Tier} deve restaurar % MP total maior que a anterior.");
                prevMpRate = tier.ManaPercentPerSecond;
                prevMpTotal = tier.TotalManaPercentRestored;
            }

            // 2) Simulação tick-a-tick real com MaxMP=200 (T1 -> 1%/s = 2 MP/s × 15s = exatos 30 MP = 15%!)
            var unit = new CombatUnitState { UnitId = "mp_test", Level = 10, BaseMaxHp = 200, BaseMaxMp = 200 };
            unit.CurrentHp = unit.MaxHp; // Mesmo com HP cheio, pode beber se faltar Mana!
            unit.CurrentMp = 0;
            var inv = new InventorySystem();
            inv.AddItem("pot_heal", 1);

            Assert.IsTrue(ConsumableAndFoodRules.UseMedicalItem("pot_heal", unit, null, inv, false, out _));
            Assert.AreEqual(2, unit.CurrentMp, "1º segundo imediato da T1 deve recuperar 1% (2 MP de 200).");

            for (int sec = 0; sec < 14; sec++)
                PotionBuffSystem.TickPotionBuffs(new[] { unit }, 1.0f);

            Assert.AreEqual(30, unit.CurrentMp, "Ao fim dos 15s, a Poção de Vida T1 deve ter enchido exatamente 15% da Mana máxima (30/200).");

            // 3) Tier 6 (4%/s × 16s = 64% da Mana máxima -> 128/200 MP!)
            unit.CurrentMp = 0;
            inv.AddItem("pot_heal_t6", 1);
            Assert.IsTrue(ConsumableAndFoodRules.UseMedicalItem("pot_heal_t6", unit, null, inv, false, out _));
            for (int sec = 0; sec < 15; sec++)
                PotionBuffSystem.TickPotionBuffs(new[] { unit }, 1.0f);
            Assert.AreEqual(128, unit.CurrentMp, "Ao fim dos 16s, a Poção de Vida T6 deve encher exatamente 64% da Mana máxima (128/200).");
        }
    }
}
