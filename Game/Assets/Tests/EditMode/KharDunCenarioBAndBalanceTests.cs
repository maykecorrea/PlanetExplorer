using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core;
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

            // 2) Lv.1 vs Lv.2: com monstros +150% HP / +50% DEF, ir sem tática perde rápido e tática+poção causa muito mais dano e cura %HP/s!
            var duel1v2Reckless = CombatEarlyGameBalanceSystem.SimulateEarlyDuel(heroLevel: 1, enemyLevel: 2, useSkilledTacticsAndCrits: false, healingPotionsTierToUse: 0);
            var duel1v2Skilled = CombatEarlyGameBalanceSystem.SimulateEarlyDuel(heroLevel: 1, enemyLevel: 2, useSkilledTacticsAndCrits: true, healingPotionsTierToUse: 1);
            Assert.IsFalse(duel1v2Reckless.HeroWon, "Lv.1 contra Lv.2 sem tática/crítico/poção deve perder (batalha difícil!).");
            Assert.Less(duel1v2Skilled.EnemyRemainingHp, duel1v2Reckless.EnemyRemainingHp,
                "Jogar bem (flanco/críticos + Poção T1) deve causar significativamente mais dano no monstro Lv.2.");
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
        public void HealingPotions_RestoreHpOnly_NeverMana_AcrossAllSixTiers()
        {
            // 1) Poções de Vida T1..T6 recuperam APENAS Vida (ManaPercentPerSecond == 0) e sem menção a Mana na descrição
            var t1 = CombatEarlyGameBalanceSystem.GetHealingPotionSpec("pot_heal");
            Assert.NotNull(t1);
            Assert.AreEqual(0f, t1.ManaPercentPerSecond, 0.0001f);
            Assert.AreEqual(0f, t1.ManaDurationSeconds, 0.001f);
            Assert.AreEqual(0f, t1.TotalManaPercentRestored, 0.0001f);

            foreach (var tier in CombatEarlyGameBalanceSystem.HealingPotionTiers)
            {
                Assert.AreEqual(0f, tier.ManaPercentPerSecond, 0.0001f, $"Tier {tier.Tier} ({tier.ItemId}) deve restaurar apenas Vida, sem Mana.");
                Assert.AreEqual(0f, tier.TotalManaPercentRestored, 0.0001f, $"Tier {tier.Tier} ({tier.ItemId}) não pode restaurar Mana.");
                var def = ItemCatalog.Get(tier.ItemId);
                Assert.NotNull(def);
                StringAssert.DoesNotContain("Mana", def.Description, $"Descrição de {tier.ItemId} não deve citar Mana.");
                StringAssert.DoesNotContain("MP/s", def.Description, $"Descrição de {tier.ItemId} não deve citar MP/s.");
            }

            // 2) Com HP cheio e MP zerado, Poção de Vida NÃO deve ser consumida
            var unit = new CombatUnitState { UnitId = "hp_only_test", Level = 10, BaseMaxHp = 200, BaseMaxMp = 200 };
            unit.CurrentHp = unit.MaxHp;
            unit.CurrentMp = 0;
            var inv = new InventorySystem();
            inv.AddItem("pot_heal", 2);

            Assert.IsFalse(ConsumableAndFoodRules.UseMedicalItem("pot_heal", unit, null, inv, false, out _),
                "Com HP cheio e MP vazio, Poção de Vida não deve ser consumida.");
            Assert.AreEqual(2, inv.GetCount("pot_heal"));

            // 3) Com HP baixo e MP zerado, Poção de Vida cura HP ao longo dos 10s mantendo MP = 0
            unit.CurrentHp = 40;
            Assert.IsTrue(ConsumableAndFoodRules.UseMedicalItem("pot_heal", unit, null, inv, false, out _));
            Assert.AreEqual(0, unit.CurrentMp, "1º segundo da Poção de Vida não pode restaurar Mana.");

            for (int sec = 0; sec < 10; sec++)
                PotionBuffSystem.TickPotionBuffs(new[] { unit }, 1.0f);

            Assert.Greater(unit.CurrentHp, 100, "Poção de Vida T1 deve continuar curando HP continuamente.");
            Assert.AreEqual(0, unit.CurrentMp, "Ao fim dos 10s, Poção de Vida T1 deve manter MP inalterado (apenas Vida).");
        }

        [Test]
        public void ManaPotions_RestorePercentMaxMpPerSecond_MatchingHealingPotions_AndStackWithHpPotion()
        {
            // 1) Poção de Mana T1 (pot_mana) segue exatamente a mesma taxa percentual/s da Poção de Vida T1 (3.5%/s × 10s = 35%)
            var healT1 = CombatEarlyGameBalanceSystem.GetHealingPotionSpec("pot_heal");
            var manaT1 = CombatEarlyGameBalanceSystem.GetManaPotionSpec("pot_mana");
            var manaRare = CombatEarlyGameBalanceSystem.GetManaPotionSpec("pot_mana_rare");
            var healT4 = CombatEarlyGameBalanceSystem.GetHealingPotionSpec("pot_heal_t4");

            Assert.NotNull(manaT1);
            Assert.NotNull(manaRare);
            Assert.AreEqual(healT1.HealPercentPerSecond, manaT1.ManaPercentPerSecond, 0.0001f);
            Assert.AreEqual(healT1.DurationSeconds, manaT1.DurationSeconds, 0.001f);
            Assert.AreEqual(healT1.TotalPercentRestored, manaT1.TotalManaPercentRestored, 0.0001f);
            Assert.AreEqual(healT4.HealPercentPerSecond, manaRare.ManaPercentPerSecond, 0.0001f);
            Assert.AreEqual(healT4.DurationSeconds, manaRare.DurationSeconds, 0.001f);

            // Descrições percentuais (PT-BR e EN) sem números planos antigos
            var manaDef = ItemCatalog.Get("pot_mana");
            var manaRareDef = ItemCatalog.Get("pot_mana_rare");
            StringAssert.Contains("% MP/s", manaDef.Description);
            StringAssert.Contains("% MP/s", manaRareDef.Description);
            StringAssert.Contains("% MP/s", EnglishTextCatalog.Translate(manaDef.Description));
            StringAssert.Contains("% MP/s", EnglishTextCatalog.Translate(manaRareDef.Description));

            // 2) Uso simultâneo de Poção de Vida + Poção de Mana: ambas empilham e recuperam 35% de HP e 35% de MP!
            var unit = new CombatUnitState { UnitId = "mp_pct_test", Level = 20, BaseMaxHp = 200, BaseMaxMp = 200 };
            unit.CurrentHp = 40;
            unit.CurrentMp = 40;
            var inv = new InventorySystem();
            inv.AddItem("pot_heal", 2);
            inv.AddItem("pot_mana", 2);
            inv.AddItem("pot_mana_rare", 1);

            Assert.IsTrue(ConsumableAndFoodRules.UseMedicalItem("pot_heal", unit, null, inv, false, out _));
            Assert.IsTrue(ConsumableAndFoodRules.UseMedicalItem("pot_mana", unit, null, inv, false, out _),
                "Poção de Mana deve empilhar normalmente enquanto a Poção de Vida estiver ativa.");
            Assert.AreEqual(47, unit.CurrentHp, "1º segundo de pot_heal em 200 MaxHP = +7 HP (3.5%).");
            Assert.AreEqual(47, unit.CurrentMp, "1º segundo de pot_mana em 200 MaxMP = +7 MP (3.5%).");

            // 3) Duplicata de Poção de Mana bloqueada sem consumir item
            Assert.IsFalse(ConsumableAndFoodRules.UseMedicalItem("pot_mana", unit, null, inv, false, out _));
            Assert.AreEqual(1, inv.GetCount("pot_mana"), "2ª Poção de Mana bloqueada não pode ser consumida.");

            // 4) Ao longo dos 9s restantes, ambas completam exatamente +70 (35% de 200) -> 110 HP e 110 MP!
            for (int sec = 0; sec < 10; sec++)
                PotionBuffSystem.TickPotionBuffs(new[] { unit }, 1.0f);

            Assert.AreEqual(110, unit.CurrentHp, "pot_heal T1 deve restaurar 35% do HP Máx em 10s.");
            Assert.AreEqual(110, unit.CurrentMp, "pot_mana T1 deve restaurar 35% do MP Máx em 10s, igual à de Vida.");

            // 5) Poção de Mana Estelar [Rara] (T4: 8.5%/s × 12s = 102% MP) enche 100% da barra a partir de 0 MP
            unit.CurrentMp = 0;
            Assert.IsTrue(ConsumableAndFoodRules.UseMedicalItem("pot_mana_rare", unit, null, inv, false, out _));
            Assert.AreEqual(17, unit.CurrentMp, "1º segundo de pot_mana_rare em 200 MaxMP = +17 MP (8.5%).");
            for (int sec = 0; sec < 12; sec++)
                PotionBuffSystem.TickPotionBuffs(new[] { unit }, 1.0f);
            Assert.AreEqual(200, unit.CurrentMp, "pot_mana_rare deve encher completamente a barra de Mana em 12s.");
        }

        [Test]
        public void GlobalCombatBalance_Applies150PctMonsterHp_50PctMonsterDef_Minus50PctHeroMove_AndMinus75PctAttackSpeed()
        {
            // 1) Multiplicadores canônicos globais
            Assert.AreEqual(2.50f, CombatEarlyGameBalanceSystem.GlobalMonsterHpMultiplier, 0.0001f);
            Assert.AreEqual(1.50f, CombatEarlyGameBalanceSystem.GlobalMonsterDefMultiplier, 0.0001f);
            Assert.AreEqual(0.50f, CombatEarlyGameBalanceSystem.GlobalHeroMoveSpeedMultiplier, 0.0001f);
            Assert.AreEqual(0.25f, CombatEarlyGameBalanceSystem.GlobalHeroAttackSpeedMultiplier, 0.0001f);

            // 2) Monstros Lv.1-10 e Boss Colosso Caranguejo: +150% HP (2,5x) e +50% DEF (1,5x) sem dupla multiplicação
            var lv1 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(1);
            Assert.AreEqual(25, lv1.BaseMaxHp, "Monstro Lv.1 deve ter 10 * 2.5 = 25 HP.");
            Assert.AreEqual(6, lv1.BaseDef, "Monstro Lv.1 deve ter 4 * 1.5 = 6 DEF.");

            var lv2 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(2);
            Assert.AreEqual(48, lv2.BaseMaxHp, "Monstro Lv.2 deve ter round(19 * 2.5) = 48 HP.");
            Assert.AreEqual(12, lv2.BaseDef, "Monstro Lv.2 deve ter 8 * 1.5 = 12 DEF.");

            // 3) Bosses de Vael-Mora e Ecos do Mundo dos Sonhos (+150% HP)
            Assert.AreEqual(35000, PlanetDiscover.Core.VaelMora.VaelBossFight.BaseMaxHp);
            Assert.AreEqual(13000, PlanetDiscover.Core.VaelMora.CrystalGuardianFight.BaseMaxHp);
            Assert.AreEqual(13000, new PlanetDiscover.Core.VaelMora.GiantTreeEncounter().MaxHp);
            Assert.AreEqual(16000, new PlanetDiscover.Core.VaelMora.CosmicSlimeEncounter().MaxHp);
            Assert.AreEqual(27000, new PlanetDiscover.Core.VaelMora.SerpentBossFight().MaxHp);
            Assert.AreEqual(27000, new PlanetDiscover.Core.VaelMora.CosmicSerpentFight().MaxHp);
            Assert.AreEqual(22500, new PlanetDiscover.Core.VaelMora.GlobKingFight().MaxHp);
            Assert.AreEqual(175f, PlanetDiscover.Presentation.Dream.DreamNightmare.EchoHp, 0.01f);

            // 4) Velocidade de movimento do herói (-50%) em Vael-Mora, Mundo dos Sonhos, Nado e Arena 360°
            Assert.AreEqual(3.1f, PlanetDiscover.Presentation.VaelMora.VaelMoraSceneRuntimeController.WalkSpeed, 0.01f);
            Assert.AreEqual(4.5f, PlanetDiscover.Presentation.VaelMora.VaelMoraSceneRuntimeController.SprintSpeed, 0.01f);
            Assert.AreEqual(3.75f, PlanetDiscover.Core.VaelMora.Aquatic2DParams.MaxSpeed, 0.01f);
            Assert.AreEqual(3.25f, PlanetDiscover.Presentation.Dream.DreamWorldSceneRuntimeController.WalkSpeed, 0.01f);
            Assert.AreEqual(6.65f, PlanetDiscover.Presentation.Dream.DreamWorldSceneRuntimeController.SprintSpeed, 0.01f);
            Assert.AreEqual(2.7f, CombatLogicSettings.CreateDefaults().HeroCombatMoveSpeed, 0.01f);

            // 5) Attack speed do herói (-75% -> intervalo 4x) em Khar-Dûn, Vael-Mora e Mundo dos Sonhos
            //    + t679u: attack speed base +50% (CombatTuning.BaseAttackSpeedMultiplier = 1,5 → intervalo ÷ 1,5)
            Assert.AreEqual(1.5f, CombatTuning.BaseAttackSpeedMultiplier, 0.0001f);
            Assert.AreEqual(2.20f / 1.5f, PlanetDiscover.Presentation.KharDunWorldCombatController.BasicAttackInterval, 0.01f);
            Assert.AreEqual(2.20f / 1.5f, PlanetDiscover.Presentation.VaelMora.VaelMoraSceneRuntimeController.LightCooldown, 0.01f);
            Assert.AreEqual(5.60f / 1.5f, PlanetDiscover.Presentation.VaelMora.VaelMoraSceneRuntimeController.HeavyCooldown, 0.01f);
            Assert.AreEqual(2.00f / 1.5f, PlanetDiscover.Presentation.Dream.DreamNightmare.HeroAttackCooldown, 0.01f);
        }
    }
}
