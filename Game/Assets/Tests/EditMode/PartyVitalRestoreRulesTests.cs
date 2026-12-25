using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    public class PartyVitalRestoreRulesTests
    {
        [Test]
        public void SleepAtCampOrShip_RestoresFullHpAndMp()
        {
            var hero = MakeInjuredHero(hp: 20, mp: 3);
            ConsumableAndFoodRules.ApplySleepRecovery(new[] { hero }, "camp_khardun", out bool mana, out string campLog);
            Assert.IsTrue(mana);
            Assert.AreEqual(hero.MaxHp, hero.CurrentHp);
            Assert.AreEqual(hero.MaxMp, hero.CurrentMp);
            Assert.IsTrue(campLog.IndexOf("acampamento", StringComparison.OrdinalIgnoreCase) >= 0);

            hero.CurrentHp = 15;
            hero.CurrentMp = 2;
            ConsumableAndFoodRules.ApplySleepRecovery(new[] { hero }, "nave-mae", out _, out string shipLog);
            Assert.AreEqual(hero.MaxHp, hero.CurrentHp);
            Assert.AreEqual(hero.MaxMp, hero.CurrentMp);
            Assert.IsTrue(shipLog.IndexOf("nave", StringComparison.OrdinalIgnoreCase) >= 0);

            var session = new GameSession();
            session.Clock.SyncWithRealWorldClock = false;
            var unit = session.PlayerSquad[0];
            unit.CurrentHp = 18;
            unit.CurrentMp = 4;
            Assert.IsTrue(session.RestAtCampOrShip("Acampamento de Khar-Dûn").Ok);
            Assert.AreEqual(unit.MaxHp, unit.CurrentHp);
            Assert.AreEqual(unit.MaxMp, unit.CurrentMp);
        }

        [Test]
        public void SleepAndAdvanceDay_RestoresVitals_ButAutomaticDayPassDoesNot()
        {
            var session = new GameSession();
            session.Clock.SyncWithRealWorldClock = false;
            var hero = session.PlayerSquad[0];

            hero.CurrentHp = 22;
            hero.CurrentMp = 5;
            session.Clock.AdvanceHours(24);
            Assert.AreEqual(22, hero.CurrentHp, "A virada automática do dia não pode encher HP.");
            Assert.AreEqual(5, hero.CurrentMp, "A virada automática do dia não pode encher MP.");

            Assert.IsTrue(session.SleepAndAdvanceDay().Ok);
            Assert.AreEqual(hero.MaxHp, hero.CurrentHp);
            Assert.AreEqual(hero.MaxMp, hero.CurrentMp);
        }

        [Test]
        public void LevelUp_RefillsFullVitalsAndNeeds_WhileManualAttributeSpendDoesNot()
        {
            var unit = new CombatUnitState
            {
                UnitId = "hero_regen",
                Name = "Kael",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist,
                Level = 1,
                BaseMaxHp = 130,
                CurrentHp = 40,
                BaseMaxMp = 40,
                CurrentMp = 8,
                Hunger = 18f,
                Thirst = 12f,
                SurvivalNeedsInitialized = true,
                AutoLevelUpEnabled = false
            };

            var bystander = new CombatUnitState
            {
                UnitId = "ally_idle",
                Name = "Aria",
                IsPlayerTeam = true,
                ActiveJob = JobType.BioMage,
                Level = 1,
                BaseMaxHp = 120,
                CurrentHp = 35,
                BaseMaxMp = 50,
                CurrentMp = 10,
                Hunger = 33f,
                Thirst = 27f,
                SurvivalNeedsInitialized = true,
                AutoLevelUpEnabled = false
            };

            // Ganhar XP sem subir de nível NÃO enche HP/MP/Fome/Sede
            var (noLevelGained, _, _) = ExperienceSystem.AwardExperience(unit, 1, 10, new[] { unit, bystander });
            Assert.AreEqual(0, noLevelGained);
            Assert.AreEqual(40, unit.CurrentHp);
            Assert.AreEqual(8, unit.CurrentMp);
            Assert.AreEqual(18f, unit.Hunger, 0.01f);
            Assert.AreEqual(12f, unit.Thirst, 0.01f);

            // Subir de nível enche 100% HP, MP, Fome e Sede apenas de quem upou
            var (gained, _, _) = ExperienceSystem.AwardExperience(unit, 400, 50, new[] { unit, bystander });
            Assert.GreaterOrEqual(gained, 1);
            Assert.AreEqual(unit.MaxHp, unit.CurrentHp, "Level up deve encher HP.");
            Assert.AreEqual(unit.MaxMp, unit.CurrentMp, "Level up deve encher MP.");
            Assert.AreEqual(SurvivalNeedsSystem.MaxNeed, unit.Hunger, 0.01f, "Level up deve encher Fome.");
            Assert.AreEqual(SurvivalNeedsSystem.MaxNeed, unit.Thirst, 0.01f, "Level up deve encher Sede.");
            Assert.AreEqual(35, bystander.CurrentHp, "Quem não subiu de nível não pode receber cura.");
            Assert.AreEqual(10, bystander.CurrentMp);
            Assert.AreEqual(33f, bystander.Hunger, 0.01f);
            Assert.AreEqual(27f, bystander.Thirst, 0.01f);

            // Gastar atributos manualmente continua sem somar HP/MP atual
            unit.CurrentHp = Math.Max(1, unit.MaxHp / 2);
            unit.CurrentMp = Math.Max(0, unit.MaxMp / 3);
            Assert.Greater(unit.UnspentAttributePoints, 0);
            int hpAfterDamage = unit.CurrentHp;
            int mpAfterSpend = unit.CurrentMp;
            Assert.IsTrue(ExperienceSystem.SpendAttributePoint(unit, CoreAttributeType.Stamina, out _));
            Assert.AreEqual(hpAfterDamage, unit.CurrentHp, "Gastar Stamina não pode somar HP atual.");
            Assert.IsTrue(ExperienceSystem.SpendAttributePoint(unit, CoreAttributeType.Intelligence, out _));
            Assert.AreEqual(mpAfterSpend, unit.CurrentMp, "Gastar Inteligência não pode somar MP atual.");

            // No nível máximo, ganhar XP não dispara recarga
            unit.Level = ProgressionBalanceCurve.MaxHeroLevel;
            unit.Experience = 0;
            unit.CurrentHp = 10;
            unit.CurrentMp = 2;
            unit.Hunger = 20f;
            unit.Thirst = 15f;
            var (maxLvGained, _, _) = ExperienceSystem.AwardExperience(unit, 999999, 10);
            Assert.AreEqual(0, maxLvGained);
            Assert.AreEqual(10, unit.CurrentHp);
            Assert.AreEqual(2, unit.CurrentMp);
            Assert.AreEqual(20f, unit.Hunger, 0.01f);
            Assert.AreEqual(15f, unit.Thirst, 0.01f);
        }

        [Test]
        public void LevelUp_WithAutoLevelUpAndAutoEquip_StillEndsAtFullHpMpHungerAndThirst()
        {
            var session = new GameSession(4242);
            session.Clock.SyncWithRealWorldClock = false;
            var hero = session.PlayerSquad[0];
            session.Inventory.MaxWeight = 500f;
            var armorT4 = ItemCatalog.Get("eq_t4_hv_tita_solar");
            Assert.IsNotNull(armorT4);
            session.Inventory.AddItem(armorT4.Id, 1);

            hero.AutoLevelUpEnabled = true;
            hero.CurrentHp = Math.Max(1, hero.MaxHp / 4);
            hero.CurrentMp = Math.Max(0, hero.MaxMp / 5);
            hero.Hunger = 14f;
            hero.Thirst = 9f;
            hero.SurvivalNeedsInitialized = true;

            int xpNeed = ExperienceSystem.XpForNextLevel(hero.Level);
            var (gained, _, _) = ExperienceSystem.AwardExperience(hero, xpNeed + 10, 50, session.PlayerSquad);
            Assert.GreaterOrEqual(gained, 1);
            Assert.AreEqual(hero.MaxHp, hero.CurrentHp, "Após Auto Evolução + Auto Equip no level up, HP deve estar 100%.");
            Assert.AreEqual(hero.MaxMp, hero.CurrentMp, "Após Auto Evolução + Auto Equip no level up, MP deve estar 100%.");
            Assert.AreEqual(SurvivalNeedsSystem.MaxNeed, hero.Hunger, 0.01f, "Fome deve estar 100%.");
            Assert.AreEqual(SurvivalNeedsSystem.MaxNeed, hero.Thirst, 0.01f, "Sede deve estar 100%.");
        }

        [Test]
        public void GearPassiveRegen_SkipsPlayerParty_ButStillHealsEnemies()
        {
            var arena = new RealTimeTacticalCombatEngine(new Random(11));
            var hero = new FFXICombatant
            {
                UnitId = "hero",
                Name = "Kael",
                IsPlayerTeam = true,
                MaxHp = 1000,
                CurrentHp = 200,
                MaxMp = 400,
                CurrentMp = 40,
                EquippedArmorId = "eq_t1_hv_titaneo",
                PositionX = 0f,
                PositionZ = 0f
            };
            var enemy = new FFXICombatant
            {
                UnitId = "mob",
                Name = "Caranguejo",
                IsPlayerTeam = false,
                MaxHp = 1000,
                CurrentHp = 200,
                MaxMp = 400,
                CurrentMp = 40,
                EquippedArmorId = "eq_t1_hv_titaneo",
                PositionX = 12f,
                PositionZ = 12f
            };
            arena.AddCombatant(hero);
            arena.AddCombatant(enemy);

            var summary = RealTimeTacticalCombatEngine.EvaluateCombatantGear(hero);
            Assert.Greater(summary.FlatHpRegenPerRound, 0, "A armadura precisa ter regen para o teste ser válido.");

            arena.Tick(3.5f);
            Assert.AreEqual(200, hero.CurrentHp, "Regen de equipamento não pode curar o grupo.");
            Assert.AreEqual(40, hero.CurrentMp);
            Assert.AreEqual(200 + summary.FlatHpRegenPerRound, enemy.CurrentHp, "Inimigos ainda podem regenerar por equipamento.");
        }

        [Test]
        public void SyncFromCombatUnit_PreservesHpAndMpRatio()
        {
            var src = new CombatUnitState
            {
                UnitId = "hero",
                Name = "Kael",
                IsPlayerTeam = true,
                Level = 4,
                BaseMaxHp = 100,
                CurrentHp = 40,
                BaseMaxMp = 50,
                CurrentMp = 10
            };
            var dest = new FFXICombatant { UnitId = "hero", IsPlayerTeam = true };
            dest.SyncFromCombatUnit(src);
            int expectedHp = (int)Math.Round(src.CurrentHp * (double)dest.MaxHp / src.MaxHp);
            int expectedMp = (int)Math.Round(src.CurrentMp * (double)dest.MaxMp / src.MaxMp);
            Assert.AreEqual(expectedHp, dest.CurrentHp, "Deve preservar a fração de HP, não encher.");
            Assert.AreEqual(expectedMp, dest.CurrentMp, "Deve preservar a fração de MP, não encher.");
            Assert.Less(dest.CurrentHp, dest.MaxHp);
            Assert.Less(dest.CurrentMp, dest.MaxMp);
        }

        [Test]
        public void StartTacticalSkirmish_DoesNotRefillPartyHp()
        {
            var session = new GameSession();
            session.Clock.SyncWithRealWorldClock = false;
            var hero = session.PlayerSquad[0];
            hero.CurrentHp = 33;
            hero.CurrentMp = 7;
            Assert.IsTrue(session.StartTacticalSkirmish().Ok);
            Assert.AreEqual(33, hero.CurrentHp, "Entrar em combate não pode encher HP.");
            Assert.AreEqual(7, hero.CurrentMp, "Entrar em combate não pode encher MP.");
        }

        [Test]
        public void AllowedRestores_HpPotion_MpPotion_AndCureSkill_Work()
        {
            var session = new GameSession();
            session.Clock.SyncWithRealWorldClock = false;
            var hero = session.PlayerSquad[0];

            Assert.IsNotNull(ItemCatalog.Get("pot_heal"));
            Assert.IsTrue(ItemCatalog.Get("pot_heal").HealHp > 0 || ItemCatalog.Get("pot_heal").IsMedicalSupply);
            Assert.IsNotNull(ItemCatalog.Get("pot_mana"));
            Assert.AreEqual(15, ItemCatalog.Get("pot_mana").RestoreMp);
            Assert.IsNotNull(ItemCatalog.Get("pot_mana_rare"));
            Assert.AreEqual(50, ItemCatalog.Get("pot_mana_rare").RestoreMp);

            hero.CurrentHp = 40;
            int hpBefore = hero.CurrentHp;
            Assert.IsTrue(session.UseMedicalItem(hero.UnitId, "pot_heal").Ok);
            Assert.Greater(hero.CurrentHp, hpBefore);

            hero.CurrentMp = 5;
            session.Inventory.AddItem("pot_mana", 1);
            Assert.IsTrue(session.UseMedicalItem(hero.UnitId, "pot_mana").Ok);
            int mpAfterFirstTick = hero.CurrentMp;
            Assert.Greater(mpAfterFirstTick, 5, "Poção de Mana deve iniciar a recuperação em % MP/s imediatamente.");
            PotionBuffSystem.TickPotionBuffs(new[] { hero }, 9.0f);
            Assert.Greater(hero.CurrentMp, mpAfterFirstTick, "Poção de Mana deve continuar enchendo em % MP/s igual à de Vida.");

            int mpBeforeCure = hero.CurrentMp;
            hero.CurrentHp = 40;
            Assert.IsTrue(hero.UnlockedSkillIds.Contains("skill_first_aid"));
            Assert.IsTrue(session.CastExplorationHealSkill(hero.UnitId, hero.UnitId, "skill_first_aid").Ok);
            Assert.Greater(hero.CurrentHp, 40);
            Assert.Less(hero.CurrentMp, mpBeforeCure);
        }

        [Test]
        public void TacticalVictory_DoesNotHealFallen_ButLeaderNeverStaysAtZero()
        {
            var leader = MakeInjuredHero(hp: 0, mp: 3);
            var ally = MakeInjuredHero(hp: 0, mp: 7); ally.UnitId = "ally";
            var hurt = MakeInjuredHero(hp: 25, mp: 9); hurt.UnitId = "hurt";
            ConsumableAndFoodRules.SettleVitalsAfterTacticalVictory(leader, isLeader: true);
            ConsumableAndFoodRules.SettleVitalsAfterTacticalVictory(ally, isLeader: false);
            ConsumableAndFoodRules.SettleVitalsAfterTacticalVictory(hurt, isLeader: false);
            Assert.AreEqual(1, leader.CurrentHp, "Líder sai com 1 HP (sem o antigo 1/3), nunca 0.");
            Assert.IsFalse(leader.IsDowned);
            Assert.AreEqual(0, ally.CurrentHp, "Aliado caído não recupera HP na vitória.");
            Assert.IsTrue(ally.IsDowned, "Aliado caído fica caído até checkpoint/acampamento.");
            Assert.AreEqual(25, hurt.CurrentHp, "Ferido continua ferido.");
            Assert.AreEqual(9, hurt.CurrentMp);
        }

        [Test]
        public void CheckpointRevivesFallenWithOneHp_CampRevivesFull_StandingUntouched()
        {
            var fallen = MakeInjuredHero(hp: 0, mp: 6); fallen.IsDowned = true;
            var standing = MakeInjuredHero(hp: 40, mp: 5);
            int n = ConsumableAndFoodRules.ReviveDownedAtRestPoint(new[] { fallen, standing }, isCampOrShip: false);
            Assert.AreEqual(1, n);
            Assert.IsFalse(fallen.IsDowned);
            Assert.AreEqual(1, fallen.CurrentHp, "Checkpoint comum: levanta com 1 HP.");
            Assert.AreEqual(6, fallen.CurrentMp, "Checkpoint não restaura MP.");
            Assert.AreEqual(40, standing.CurrentHp, "Checkpoint não cura quem está de pé.");
            Assert.AreEqual(5, standing.CurrentMp);

            fallen.CurrentHp = 0; fallen.IsDowned = true;
            ConsumableAndFoodRules.ReviveDownedAtRestPoint(new[] { fallen }, isCampOrShip: true);
            Assert.AreEqual(fallen.MaxHp, fallen.CurrentHp, "Acampamento/nave: levanta cheio.");
            Assert.AreEqual(fallen.MaxMp, fallen.CurrentMp);
        }

        [Test]
        public void SaveAndLoad_PreserveCurrentHpAndMp()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pd_vitals_" + Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new LocalJsonSaveRepository(dir);
                var session = new GameSession();
                session.Clock.SyncWithRealWorldClock = false;
                var hero = session.PlayerSquad[0];
                int hp = Math.Max(1, hero.MaxHp / 3), mp = Math.Max(1, hero.MaxMp / 4);
                hero.CurrentHp = hp; hero.CurrentMp = mp;
                Assert.IsTrue(repo.Save(session, "save_slot_1"));

                var loaded = new GameSession();
                loaded.Clock.SyncWithRealWorldClock = false;
                Assert.IsTrue(repo.Load(loaded, "save_slot_1"));
                Assert.AreEqual(hp, loaded.PlayerSquad[0].CurrentHp, "Load não pode encher HP.");
                Assert.AreEqual(mp, loaded.PlayerSquad[0].CurrentMp, "Load não pode encher MP.");
            }
            finally
            {
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }

        private static CombatUnitState MakeInjuredHero(int hp, int mp)
        {
            return new CombatUnitState
            {
                UnitId = "hero",
                Name = "Kael",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist,
                BaseMaxHp = 130,
                CurrentHp = hp,
                BaseMaxMp = 40,
                CurrentMp = mp
            };
        }
    }
}
