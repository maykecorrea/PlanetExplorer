using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;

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
            // 1) Dano pequeno no início (1, 2, 3...) — com 3.0x HP nos monstros (54 HP no Lv.1), a vitória leva 27 rounds (6/32 HP)
            var duel1v1 = CombatEarlyGameBalanceSystem.SimulateEarlyDuel(heroLevel: 1, enemyLevel: 1, useSkilledTacticsAndCrits: false);
            Assert.IsTrue(duel1v1.HeroWon, "Herói Lv.1 deve vencer monstro Lv.1.");
            Assert.Greater(duel1v1.RoundsElapsed, 9, "Com +200% HP (54 HP), o duelo Lv.1 vs Lv.1 deve levar mais rounds que o baseline de 9 rounds.");
            Assert.That(duel1v1.HeroAvgHitDamage, Is.InRange(2, 4), $"Dano inicial Lv.1 vs Lv.1 deve ser pequeno (2..4), foi {duel1v1.HeroAvgHitDamage}.");
            Assert.That(duel1v1.EnemyAvgHitDamage, Is.InRange(1, 3), $"Dano do monstro Lv.1 no herói Lv.1 deve ser pequeno (1..3), foi {duel1v1.EnemyAvgHitDamage}.");

            // 2) Lv.1 vs Lv.2 (86 HP com 3.0x): sem tática perde rápido (11 rounds, 75 HP restantes); com tática (flanco/críticos) + Poção T1
            //    prolonga o duelo (18 rounds, cura real e 41 HP restantes), mas ainda perde contra inimigo +1 nível.
            var duel1v2Reckless = CombatEarlyGameBalanceSystem.SimulateEarlyDuel(heroLevel: 1, enemyLevel: 2, useSkilledTacticsAndCrits: false, healingPotionsTierToUse: 0);
            var duel1v2Skilled = CombatEarlyGameBalanceSystem.SimulateEarlyDuel(heroLevel: 1, enemyLevel: 2, useSkilledTacticsAndCrits: true, healingPotionsTierToUse: 1);
            Assert.IsFalse(duel1v2Reckless.HeroWon, "Lv.1 contra Lv.2 sem tática/crítico/poção deve perder (batalha difícil!).");
            Assert.IsFalse(duel1v2Skilled.HeroWon, "Lv.1 contra Lv.2 mesmo com tática + Poção T1 perde após +200% HP nos monstros (86 HP vs 32 HP do herói Lv.1).");
            Assert.Greater(duel1v2Skilled.RoundsElapsed, duel1v2Reckless.RoundsElapsed,
                "Jogar bem (flanco/críticos + Poção T1) deve prolongar o duelo contra o monstro Lv.2.");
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

            // 5) Curva de XP (+250% / 3.5x): Lv.1->2 = 315, Lv.2->3 = 1085, Lv.3->4 = 2380.
            Assert.AreEqual(315, ExperienceSystem.XpForNextLevel(1), "Lv.1 -> Lv.2 deve exigir 315 XP (90 * 3.5).");
            Assert.AreEqual(1085, ExperienceSystem.XpForNextLevel(2), "Lv.2 -> Lv.3 deve exigir 1085 XP (310 * 3.5).");
            Assert.AreEqual(2380, ExperienceSystem.XpForNextLevel(3), "Lv.3 -> Lv.4 deve exigir 2380 XP (680 * 3.5).");

            var progHero = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(1);
            int battle1Xp = 3 * CombatEarlyGameBalanceSystem.ComputeEnemyKillXp(1);
            Assert.AreEqual(96, battle1Xp, "1ª batalha (3 monstros Lv.1) deve conceder 96 XP.");
            ExperienceSystem.AwardExperience(progHero, battle1Xp, 15);
            Assert.AreEqual(1, progHero.Level, "Com +250% XP por nível, 96 XP mantém o herói no Lv.1 (precisa de 315 XP).");

            // Completando 315 XP acumulados sobe para o Lv.2; Lv.3 exige 1400 XP acumulados (315 + 1085).
            ExperienceSystem.AwardExperience(progHero, 315 - battle1Xp, 15);
            Assert.AreEqual(2, progHero.Level, "Ao atingir 315 XP acumulados deve subir exatamente para o Lv.2.");

            ExperienceSystem.AwardExperience(progHero, 1085 - 1, 15);
            Assert.AreEqual(2, progHero.Level, "Com 1399 XP acumulados (1084 no Lv.2) ainda não deve subir para o Lv.3.");
            ExperienceSystem.AwardExperience(progHero, 1, 15);
            Assert.AreEqual(3, progHero.Level, "Ao atingir 1400 XP acumulados (315 + 1085) deve subir para o Lv.3.");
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
            // 1) Multiplicadores canônicos globais (+200% HP nos monstros, -25% attack speed exclusivo do jogador)
            Assert.AreEqual(3.0f, ProgressionBalanceCurve.MonsterHpScaleMultiplier, 0.0001f);
            Assert.AreEqual(7.50f, CombatEarlyGameBalanceSystem.GlobalMonsterHpMultiplier, 0.0001f);
            Assert.AreEqual(1.50f, CombatEarlyGameBalanceSystem.GlobalMonsterDefMultiplier, 0.0001f);
            Assert.AreEqual(1.00f, CombatEarlyGameBalanceSystem.GlobalHeroMoveSpeedMultiplier, 0.0001f);
            Assert.AreEqual(0.1875f, CombatEarlyGameBalanceSystem.GlobalHeroAttackSpeedMultiplier, 0.0001f);

            // 2) Curva contínua e estritamente monotônica Lv.1→105 (com +200% / 3.0x HP via MonsterHpScaleMultiplier:
            //    Lv.1: Round(17.974000 * 3.0) = 54 HP, 5 DEF | Lv.2: Round(28.605173 * 3.0) = 86 HP, 6 DEF)
            var lv1 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(1);
            Assert.AreEqual(54, lv1.BaseMaxHp, "Soldado Lv.1 com +200% HP (3.0x) deve ter 54 HP.");
            Assert.AreEqual(5, lv1.BaseDef, "Soldado Lv.1 na curva unificada ARPG deve ter 5 DEF.");

            var lv2 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(2);
            Assert.AreEqual(86, lv2.BaseMaxHp, "Soldado Lv.2 com +200% HP (3.0x) deve ter 86 HP.");
            Assert.AreEqual(6, lv2.BaseDef, "Soldado Lv.2 na curva unificada ARPG deve ter 6 DEF.");

            var lv10 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(10);
            var lv11 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(11);
            var lv15 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(15);
            Assert.Greater(lv11.BaseMaxHp, lv10.BaseMaxHp, "Lv.11 HP não pode regredir abaixo do Lv.10 (zero cliff!).");
            Assert.Greater(lv11.BaseDef, lv10.BaseDef, "Lv.11 DEF não pode regredir abaixo do Lv.10.");
            Assert.Greater(lv11.BaseAtk, lv10.BaseAtk, "Lv.11 ATK não pode regredir abaixo do Lv.10.");
            Assert.Greater(lv15.BaseDef, lv10.BaseDef, "Lv.15 DEF deve superar Lv.10 DEF.");

            // 3) Bosses de Vael-Mora e Ecos do Mundo dos Sonhos (+200% HP / 3.0x)
            Assert.AreEqual(105000, PlanetDiscover.Core.VaelMora.VaelBossFight.BaseMaxHp);
            Assert.AreEqual(39000, PlanetDiscover.Core.VaelMora.CrystalGuardianFight.BaseMaxHp);
            Assert.AreEqual(39000, new PlanetDiscover.Core.VaelMora.GiantTreeEncounter().MaxHp);
            Assert.AreEqual(48000, new PlanetDiscover.Core.VaelMora.CosmicSlimeEncounter().MaxHp);
            Assert.AreEqual(81000, new PlanetDiscover.Core.VaelMora.SerpentBossFight().MaxHp);
            Assert.AreEqual(81000, new PlanetDiscover.Core.VaelMora.CosmicSerpentFight().MaxHp);
            Assert.AreEqual(67500, new PlanetDiscover.Core.VaelMora.GlobKingFight().MaxHp);
            Assert.AreEqual(525f, PlanetDiscover.Presentation.Dream.DreamNightmare.EchoHp, 0.01f);

            // 4) Velocidade de movimento do herói (-50%) em Vael-Mora, Mundo dos Sonhos, Nado e Arena 360°
            Assert.AreEqual(6.5f, PlanetDiscover.Presentation.VaelMora.VaelMoraSceneRuntimeController.WalkSpeed, 0.01f); // DS-215: velocidade unificada = Areias de Khar-Dûn
            Assert.AreEqual(6.5f * 1.38f, PlanetDiscover.Presentation.VaelMora.VaelMoraSceneRuntimeController.SprintSpeed, 0.01f);
            Assert.AreEqual(3.75f, PlanetDiscover.Core.VaelMora.Aquatic2DParams.MaxSpeed, 0.01f);
            Assert.AreEqual(6.5f, PlanetDiscover.Presentation.Dream.DreamWorldSceneRuntimeController.WalkSpeed, 0.01f); // DS-215: velocidade unificada = Areias de Khar-Dûn
            Assert.AreEqual(6.5f * 1.38f, PlanetDiscover.Presentation.Dream.DreamWorldSceneRuntimeController.SprintSpeed, 0.01f);
            Assert.AreEqual(5.2f, CombatLogicSettings.CreateDefaults().HeroCombatMoveSpeed, 0.01f);

            // 5) Attack speed do herói em Khar-Dûn, Vael-Mora e Mundo dos Sonhos:
            //    BaseAttackSpeedMultiplier = 1,5 (inalterado para monstros) + PlayerAttackSpeedMultiplier = 0,75 (-25% exclusivo do jogador)
            Assert.AreEqual(1.5f, CombatTuning.BaseAttackSpeedMultiplier, 0.0001f);
            Assert.AreEqual(0.75f, CombatTuning.PlayerAttackSpeedMultiplier, 0.0001f);
            Assert.AreEqual(2.20f / 1.5f / 0.75f, PlanetDiscover.Presentation.KharDunWorldCombatController.BasicAttackInterval, 0.01f);
            Assert.AreEqual(2.20f / 1.5f / 0.75f, PlanetDiscover.Presentation.VaelMora.VaelMoraSceneRuntimeController.LightCooldown, 0.01f);
            Assert.AreEqual(5.60f / 1.5f / 0.75f, PlanetDiscover.Presentation.VaelMora.VaelMoraSceneRuntimeController.HeavyCooldown, 0.01f);
            Assert.AreEqual(2.00f / 1.5f / 0.75f, PlanetDiscover.Presentation.Dream.DreamNightmare.HeroAttackCooldown, 0.01f);
        }

        [Test]
        public void ApplyCurveTo_IsIdempotent_PreservesEquipmentSetFoodPotionAndAttributeBonuses_AndSyncsBaseMag()
        {
            var unit = new CombatUnitState
            {
                UnitId = "hero_curve_test",
                Name = "Kael",
                Level = 15,
                ActiveJob = JobType.Vanguard,
                BaseMaxHp = 9999, // propositalmente corrompido para validar cura automática + idempotência
                BaseMaxMp = -500,
                BaseAtk = 1,
                BaseMag = 1,
                BaseDef = 1,
                CurrentHp = 500,
                CurrentMp = 100,
                Stamina = CombatUnitState.BaseAttributeBaseline + 5,
                Intelligence = CombatUnitState.BaseAttributeBaseline + 4,
                EquippedArmorId = "arm_t2_couraca_safira", // +75 HP, +15 MP
                EquippedFeetId = "bot_t2_botas_cineticas"
            };
            unit.JobProgress.Add(new JobProgressEntry { Job = JobType.StarPaladin, IsMastered = true });
            unit.ActiveFoodBuffs.Add(new ActiveFoodBuff
            {
                FoodId = "food_test",
                Name = "Ração Estelar",
                RemainingSeconds = 120f,
                TotalSeconds = 120f,
                BuffMaxHp = 40,
                BuffMaxMp = 20
            });
            unit.ActivePotionBuffs.Add(new ActivePotionBuff
            {
                PotionId = "pot_test_vit",
                Name = "Elixir de Vigor",
                RemainingSeconds = 120f,
                TotalSeconds = 120f,
                BonusMaxHp = 55,
                BonusMaxMp = 25
            });

            var curve = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(unit.Level);
            var armorDef = ItemCatalog.Get(unit.EquippedArmorId);
            var bootsDef = ItemCatalog.Get(unit.EquippedFeetId);
            int expectedEquipHp = (armorDef != null ? armorDef.BonusMaxHp : 0) + (bootsDef != null ? bootsDef.BonusMaxHp : 0);
            int expectedEquipMp = (armorDef != null ? armorDef.BonusMaxMp : 0) + (bootsDef != null ? bootsDef.BonusMaxMp : 0);
            int expectedSetHp = unit.ActiveArmorSetBonuses.BonusMaxHp;
            int expectedSetMp = unit.ActiveArmorSetBonuses.BonusMaxMp;

            int expectedMaxHp = curve.BaseMaxHp + unit.StaDelta * 8 + expectedEquipHp + expectedSetHp + 40 + 55;
            int expectedMaxMp = curve.BaseMaxMp + unit.IntDelta * 4 + expectedEquipMp + expectedSetMp + 20 + 25;

            KharDunWorldCombatController.ApplyCurveTo(unit);
            int baseHp1 = unit.BaseMaxHp;
            int baseMp1 = unit.BaseMaxMp;
            Assert.AreEqual(expectedMaxHp, unit.MaxHp, "ApplyCurveTo deve preservar 100% dos bônus de Equipamento, Conjunto, Comida, Poção e VIT.");
            Assert.AreEqual(expectedMaxMp, unit.MaxMp, "ApplyCurveTo deve preservar 100% dos bônus de Equipamento, Conjunto, Comida, Poção e INT.");
            Assert.AreEqual(curve.BaseAtk, unit.BaseAtk);
            Assert.AreEqual(curve.BaseMag, unit.BaseMag, "ApplyCurveTo deve sincronizar BaseMag com a curva do herói.");
            Assert.AreEqual(curve.BaseDef, unit.BaseDef);

            // Idempotência estrita: 10 chamadas consecutivas produzem valores bit-idênticos
            for (int i = 0; i < 10; i++)
                KharDunWorldCombatController.ApplyCurveTo(unit);
            Assert.AreEqual(baseHp1, unit.BaseMaxHp);
            Assert.AreEqual(baseMp1, unit.BaseMaxMp);
            Assert.AreEqual(expectedMaxHp, unit.MaxHp);
            Assert.AreEqual(expectedMaxMp, unit.MaxMp);

            // Segurança ao desequipar/expirar buffs SEM rechamar ApplyCurveTo: nunca colapsa para 1 HP!
            unit.EquippedArmorId = null;
            unit.EquippedFeetId = null;
            unit.ActiveFoodBuffs.Clear();
            unit.ActivePotionBuffs.Clear();
            Assert.AreEqual(curve.BaseMaxHp + unit.StaDelta * 8, unit.MaxHp, "Desequipar tudo após ApplyCurveTo deve retornar exatamente à curva + VIT.");
            Assert.AreEqual(curve.BaseMaxMp + unit.IntDelta * 4, unit.MaxMp, "Desequipar tudo após ApplyCurveTo deve retornar exatamente à curva + INT.");

            // M3a FIX-1: classes mágicas de alto MpGrowth e 7 Jobs masterizados nunca gravam BaseMaxHp/BaseMaxMp negativos nem colapsam para 0/0 MP ao trocar para Vanguard
            var bioMage = new CombatUnitState
            {
                UnitId = "hero_biomage_21",
                Name = "Lyra",
                Level = 21,
                ActiveJob = JobType.BioMage,
                CurrentHp = 500,
                CurrentMp = 140
            };
            KharDunWorldCombatController.ApplyCurveTo(bioMage);
            Assert.GreaterOrEqual(bioMage.BaseMaxHp, 1);
            Assert.GreaterOrEqual(bioMage.BaseMaxMp, 0);
            Assert.Greater(bioMage.MaxMp, 0);
            Assert.IsTrue(ExperienceSystem.SwitchJob(bioMage, JobType.Vanguard, out string bioSwitchReason), bioSwitchReason);
            Assert.GreaterOrEqual(bioMage.BaseMaxMp, 0);
            Assert.Greater(bioMage.MaxMp, 0, "BioMage Lv.21 -> Vanguard não pode colapsar MaxMp para 0.");
            Assert.Greater(bioMage.CurrentMp, 0, "BioMage Lv.21 -> Vanguard não pode zerar CurrentMp.");

            var chrono = new CombatUnitState
            {
                UnitId = "hero_chrono_50",
                Name = "Orion",
                Level = 50,
                ActiveJob = JobType.VoidChronomancer,
                CurrentHp = 2000,
                CurrentMp = 300
            };
            KharDunWorldCombatController.ApplyCurveTo(chrono);
            Assert.GreaterOrEqual(chrono.BaseMaxHp, 1);
            Assert.GreaterOrEqual(chrono.BaseMaxMp, 0);
            Assert.Greater(chrono.MaxMp, 0);
            Assert.IsTrue(ExperienceSystem.SwitchJob(chrono, JobType.Vanguard, out string chronoSwitchReason), chronoSwitchReason);
            Assert.GreaterOrEqual(chrono.BaseMaxMp, 0);
            Assert.Greater(chrono.MaxMp, 0, "VoidChronomancer Lv.50 -> Vanguard não pode colapsar MaxMp para 0.");
            Assert.Greater(chrono.CurrentMp, 0, "VoidChronomancer Lv.50 -> Vanguard não pode zerar CurrentMp.");

            var sevenMastered = new CombatUnitState
            {
                UnitId = "hero_mastered_7",
                Name = "Aether",
                Level = 1,
                ActiveJob = JobType.Colonist,
                CurrentHp = 32,
                CurrentMp = 20
            };
            var allJobs = new[]
            {
                JobType.Colonist, JobType.Vanguard, JobType.StarRanger, JobType.BioMage,
                JobType.Engineer, JobType.StarPaladin, JobType.VoidChronomancer
            };
            for (int j = 0; j < allJobs.Length; j++)
                sevenMastered.JobProgress.Add(new JobProgressEntry { Job = allJobs[j], IsMastered = true });
            Assert.AreEqual(7, sevenMastered.MasteredJobCount);
            KharDunWorldCombatController.ApplyCurveTo(sevenMastered);
            Assert.GreaterOrEqual(sevenMastered.BaseMaxHp, 1, "MasteredJobCount=7 no Lv.1 deve manter BaseMaxHp >= 1.");
            Assert.GreaterOrEqual(sevenMastered.BaseMaxMp, 0, "MasteredJobCount=7 no Lv.1 deve manter BaseMaxMp >= 0.");
            Assert.Greater(sevenMastered.MaxHp, 0);
            Assert.Greater(sevenMastered.MaxMp, 0);
        }

        [Test]
        public void WorldLootDropManager_CollectAllInRadius_3_2mVacuum_FullInventorySafety_AndSingleTargetPreserved()
        {
            Assert.AreEqual(3.2f, WorldLootDropManager.DefaultVacuumRadiusMeters, 0.001f);

            var mgr = WorldLootDropManager.EnsureForScene(SceneManager.GetActiveScene());
            mgr.ClearAllDrops();
            try
            {
                var session = new GameSession(4242);
                int goldBefore = session.Inventory.Gold;
                int potBefore = session.Inventory.GetCount("pot_heal");
                int oreBefore = session.Inventory.GetCount("ore_iron");

                Vector3 origin = new Vector3(20f, 0f, 20f);
                var nearDrops = mgr.SpawnMonsterLootDrops(
                    origin,
                    sobAmount: 250,
                    itemDrops: new List<RolledDropResult>
                    {
                        new RolledDropResult { ItemId = "pot_heal", Quantity = 2, RarityTier = EquipmentRarityTier.Normal },
                        new RolledDropResult { ItemId = "ore_iron", Quantity = 3, RarityTier = EquipmentRarityTier.Normal }
                    },
                    groundYSampler: (pt, defY) => 0f);
                Assert.AreEqual(3, nearDrops.Count);
                nearDrops[0].transform.position = origin + new Vector3(0.4f, 0f, 0.2f);
                nearDrops[1].transform.position = origin + new Vector3(1.5f, 0f, 0.0f);
                nearDrops[2].transform.position = origin + new Vector3(0.0f, 0f, 2.8f);

                var farDrops = mgr.SpawnMonsterLootDrops(
                    origin + new Vector3(4.5f, 0f, 0f),
                    sobAmount: 0,
                    itemDrops: new List<RolledDropResult>
                    {
                        new RolledDropResult { ItemId = "pot_mana", Quantity = 1, RarityTier = EquipmentRarityTier.Normal }
                    },
                    groundYSampler: (pt, defY) => 0f);
                Assert.AreEqual(1, farDrops.Count);
                farDrops[0].transform.position = origin + new Vector3(4.2f, 0f, 0.0f);

                Assert.AreEqual(3, mgr.CountCollectiblesInRadius(origin, WorldLootDropManager.DefaultVacuumRadiusMeters));

                // M3a FIX-7: raios <= 0 e NaN jamais inflam para 0,1 m nem contam/coletam drops próximos
                nearDrops[0].transform.position = origin + new Vector3(0.05f, 0f, 0f);
                Assert.AreEqual(0, mgr.CountCollectiblesInRadius(origin, 0f));
                Assert.AreEqual(0, mgr.CountCollectiblesInRadius(origin, -5f));
                Assert.AreEqual(0, mgr.CountCollectiblesInRadius(origin, float.NaN));
                Assert.AreEqual(0, mgr.CollectAllInRadius(origin, collectorTransform: null, session: session, radiusMeters: 0f));
                Assert.AreEqual(0, mgr.CollectAllInRadius(origin, collectorTransform: null, session: session, radiusMeters: -5f));
                Assert.AreEqual(0, mgr.CollectAllInRadius(origin, collectorTransform: null, session: session, radiusMeters: float.NaN));
                Assert.IsFalse(mgr.TryCollectNearest(origin, collectorTransform: null, session: session, maxRadiusMeters: 0f));
                Assert.IsFalse(mgr.TryCollectNearest(origin, collectorTransform: null, session: session, maxRadiusMeters: -5f));
                Assert.IsFalse(mgr.TryCollectNearest(origin, collectorTransform: null, session: session, maxRadiusMeters: float.NaN));
                nearDrops[0].transform.position = origin + new Vector3(0.4f, 0f, 0.2f);

                // 1) CollectAllInRadius recolhe todos os 3 drops dentro de 3,2 m de uma vez e mantém intacto o drop a 4,2 m
                int vacuumed = mgr.CollectAllInRadius(origin, collectorTransform: null, session: session);
                Assert.AreEqual(3, vacuumed, "Vacuum 3,2 m deve coletar pilha de SOB + 2 itens dentro do raio.");
                Assert.AreEqual(goldBefore + 250, session.Inventory.Gold);
                Assert.AreEqual(potBefore + 2, session.Inventory.GetCount("pot_heal"));
                Assert.AreEqual(oreBefore + 3, session.Inventory.GetCount("ore_iron"));
                Assert.IsTrue(farDrops[0].CanCollect, "Drop fora do raio (4,2 m) deve permanecer intacto no chão.");
                Assert.AreEqual(1, mgr.ActiveDrops.Count);

                // 2) TryCollectSingle recolhe estritamente 1 drop isolado; TryCollect rejeita drop inativo
                farDrops[0].gameObject.SetActive(false);
                Assert.IsFalse(mgr.TryCollect(farDrops[0], session, collectorTransform: null), "Drop inativo na hierarquia não deve ser coletado.");
                farDrops[0].gameObject.SetActive(true);
                int manaBefore = session.Inventory.GetCount("pot_mana");
                Assert.IsTrue(mgr.TryCollectSingle(farDrops[0], session, collectorTransform: null));
                Assert.AreEqual(manaBefore + 1, session.Inventory.GetCount("pot_mana"));
                Assert.AreEqual(0, mgr.ActiveDrops.Count);

                // 2b) CollectAllInRadius com raio <= 0/NaN e priorityDrop ativo coleta APENAS priorityDrop sem varrer vizinhos
                var prioPair = mgr.SpawnMonsterLootDrops(
                    origin,
                    sobAmount: 50,
                    itemDrops: new List<RolledDropResult>
                    {
                        new RolledDropResult { ItemId = "pot_mana", Quantity = 1, RarityTier = EquipmentRarityTier.Normal }
                    },
                    groundYSampler: (pt, defY) => 0f);
                prioPair[0].transform.position = origin + new Vector3(0.05f, 0f, 0f);
                prioPair[1].transform.position = origin + new Vector3(0.05f, 0f, 0f);
                int prioOnly = mgr.CollectAllInRadius(origin, collectorTransform: null, session: session, radiusMeters: 0f, priorityDrop: prioPair[1]);
                Assert.AreEqual(1, prioOnly, "Com radiusMeters=0f e priorityDrop explícito, deve coletar somente o priorityDrop.");
                Assert.IsTrue(prioPair[0].CanCollect, "Drop vizinho a 0,05 m não deve ser varrido quando radiusMeters <= 0.");
                mgr.ClearAllDrops();

                // 3) Segurança com mochila cheia: SOB ainda é aspirado, itens permanecem seguros no chão e no máximo 1 toast dispara
                var fullBatch = mgr.SpawnMonsterLootDrops(
                    origin,
                    sobAmount: 180,
                    itemDrops: new List<RolledDropResult>
                    {
                        new RolledDropResult { ItemId = "w2m_t1_machado_orbital", Quantity = 1, RarityTier = EquipmentRarityTier.Normal },
                        new RolledDropResult { ItemId = "w2r_t1_arco_composto", Quantity = 1, RarityTier = EquipmentRarityTier.Normal }
                    },
                    groundYSampler: (pt, defY) => 0f);
                fullBatch[0].transform.position = origin + new Vector3(0.5f, 0f, 0.0f);
                fullBatch[1].transform.position = origin + new Vector3(1.0f, 0f, 0.0f);
                fullBatch[2].transform.position = origin + new Vector3(1.4f, 0f, 0.0f);

                session.Inventory.MaxWeight = 0.01f;
                int toastCount = 0;
                string lastToast = null;
                int goldBeforeFull = session.Inventory.Gold;
                int collectedWhenFull = mgr.CollectAllInRadius(origin, collectorTransform: null, session: session, onToast: msg =>
                {
                    toastCount++;
                    lastToast = msg;
                });

                Assert.AreEqual(1, collectedWhenFull, "Com bolsa cheia, apenas a pilha de SOB dentro de 3,2 m deve ser coletada.");
                Assert.AreEqual(goldBeforeFull + 180, session.Inventory.Gold);
                Assert.IsTrue(fullBatch[1].CanCollect, "1º equipamento rejeitado deve permanecer intacto no chão.");
                Assert.IsTrue(fullBatch[2].CanCollect, "2º equipamento rejeitado deve permanecer intacto no chão.");
                Assert.AreEqual(1, toastCount, "Vacuum com vários itens rejeitados deve emitir no máximo 1 toast (anti-spam).");
                Assert.IsFalse(string.IsNullOrEmpty(lastToast));
            }
            finally
            {
                if (mgr != null)
                {
                    mgr.ClearAllDrops();
                    UnityEngine.Object.DestroyImmediate(mgr.gameObject);
                }
            }
        }
    }
}
