using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class PartyRosterAutoLevelAndPotionLockTests
    {
        [Test]
        public void Potions_BlockAnyReuseOfSameTypeWhileActive_WithoutConsumingInventory()
        {
            var session = new GameSession(5512);
            var hero = session.PlayerSquad[0];
            hero.CurrentHp = Math.Max(1, hero.MaxHp / 2);

            session.Inventory.AddItem("pot_heal", 3);
            session.Inventory.AddItem("pot_fury_t1", 2);
            session.Inventory.AddItem("pot_fury_t2", 2);
            session.Inventory.AddItem("pot_iron_t1", 2);

            // 1. Poção de cura contínua (VitalityRegen): 1ª ativa, 2ª bloqueada sem consumir
            int healBefore = session.Inventory.GetCount("pot_heal");
            Assert.IsTrue(ConsumableAndFoodRules.UseMedicalItem("pot_heal", hero, session.MedicalBackpack, session.Inventory, false, out _));
            Assert.AreEqual(healBefore - 1, session.Inventory.GetCount("pot_heal"));

            hero.CurrentHp = Math.Max(1, hero.MaxHp / 2);
            bool secondHeal = ConsumableAndFoodRules.UseMedicalItem("pot_heal", hero, session.MedicalBackpack, session.Inventory, false, out string healBlockMsg);
            Assert.IsFalse(secondHeal, "Não pode usar outra poção de cura enquanto já estiver sob efeito de cura contínua.");
            Assert.AreEqual(healBefore - 1, session.Inventory.GetCount("pot_heal"), "Poção bloqueada não deve ser consumida.");
            Assert.IsFalse(string.IsNullOrEmpty(healBlockMsg));

            // 2. Poções de buff: categorias diferentes empilham, mesma categoria bloqueia (inclusive Tier diferente)
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_fury_t1").Ok);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_iron_t1").Ok, "Categoria diferente deve continuar empilhando.");

            int furyT1 = session.Inventory.GetCount("pot_fury_t1");
            int furyT2 = session.Inventory.GetCount("pot_fury_t2");
            Assert.IsFalse(session.DrinkBuffPotion(hero.UnitId, "pot_fury_t1").Ok);
            Assert.IsFalse(session.DrinkBuffPotion(hero.UnitId, "pot_fury_t2").Ok);
            Assert.AreEqual(furyT1, session.Inventory.GetCount("pot_fury_t1"));
            Assert.AreEqual(furyT2, session.Inventory.GetCount("pot_fury_t2"));

            // 3. Após expirar, volta a permitir
            hero.ActivePotionBuffs.RemoveAll(b => b.Category == PotionBuffCategory.OffensivePhysical);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_fury_t2").Ok);
        }

        [Test]
        public void PartyRoster_EnforcesMax5Active_SupportsUnlimitedReserve_AndEditsReserveUnits()
        {
            var session = new GameSession(7719);
            while (session.PlayerSquad.Count < GameSession.MaxActivePartySize)
            {
                int idx = session.PlayerSquad.Count + 1;
                var ally = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(2);
                ally.UnitId = "ally_" + idx;
                ally.Name = "Aliado " + idx;
                Assert.IsTrue(session.AddRecruitToRoster(ally).Ok);
            }
            Assert.AreEqual(5, session.PlayerSquad.Count);

            // 6º e 7º recrutas entram automaticamente na Reserva (OFF)
            var res1 = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(2);
            res1.UnitId = "reserve_6";
            res1.Name = "Lyra Reserva";
            res1.UnspentAttributePoints = 3;
            Assert.IsTrue(session.AddRecruitToRoster(res1).Ok);

            var res2 = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(2);
            res2.UnitId = "reserve_7";
            res2.Name = "Toren Reserva";
            Assert.IsTrue(session.AddRecruitToRoster(res2).Ok);

            Assert.AreEqual(5, session.PlayerSquad.Count);
            Assert.AreEqual(2, session.ReserveSquad.Count);

            // Tentar ativar com grupo cheio (5/5) deve falhar
            Assert.IsFalse(session.SetUnitActiveInParty("reserve_6", true).Ok);
            // Não pode desativar o líder principal
            Assert.IsFalse(session.SetUnitActiveInParty(session.PlayerSquad[0].UnitId, false).Ok);

            // Mesmo em Reserva, o personagem pode ter atributos e skills editados normalmente
            Assert.IsTrue(session.SpendHeroAttributePoint("reserve_6", CoreAttributeType.Strength).Ok);
            Assert.IsTrue(session.CommitHeroAttributeDistribution("reserve_6").Ok);

            // Troca 1 ativo para reserva e ativa o reserva_6
            string swapOutId = session.PlayerSquad[1].UnitId;
            Assert.IsTrue(session.SetUnitActiveInParty(swapOutId, false).Ok);
            Assert.AreEqual(4, session.PlayerSquad.Count);
            Assert.IsTrue(session.SetUnitActiveInParty("reserve_6", true).Ok);
            Assert.AreEqual(5, session.PlayerSquad.Count);
            Assert.IsTrue(session.IsUnitActiveInParty("reserve_6"));

            // Persistência Save/Load preserva ativos, reserva e Auto Level Up
            Assert.IsTrue(session.ConfigureUnitAutoLevelUp("reserve_7", true, AutoLevelUpDestinyMode.Defensive, applyImmediately: false).Ok);
            var repo = new LocalJsonSaveRepository();
            string json = repo.SerializeToJson(session);
            var loaded = new GameSession(999);
            repo.DeserializeFromJson(loaded, json);

            Assert.AreEqual(5, loaded.PlayerSquad.Count);
            Assert.AreEqual(2, loaded.ReserveSquad.Count);
            var loadedRes7 = loaded.FindRosterUnit("reserve_7");
            Assert.IsNotNull(loadedRes7);
            Assert.IsTrue(loadedRes7.AutoLevelUpEnabled);
            Assert.AreEqual(AutoLevelUpDestinyMode.Defensive, loadedRes7.AutoLevelUpDestiny);
        }

        [Test]
        public void AutoLevelUp_ThreeDestinies_AllocateAttributesAndSkills_AndModalWorksInCharacterSheet()
        {
            var session = new GameSession(4401);
            var aggUnit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(1);
            aggUnit.UnitId = "auto_agg";
            aggUnit.Name = "Kael Agressivo";
            aggUnit.UnspentAttributePoints = 8;
            aggUnit.JobPoints = 350;
            aggUnit.AutoLevelUpEnabled = true;
            aggUnit.AutoLevelUpDestiny = AutoLevelUpDestinyMode.Aggressive;

            var defUnit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(1);
            defUnit.UnitId = "auto_def";
            defUnit.Name = "Valerius Defensivo";
            defUnit.UnspentAttributePoints = 8;
            defUnit.JobPoints = 350;
            defUnit.AutoLevelUpEnabled = true;
            defUnit.AutoLevelUpDestiny = AutoLevelUpDestinyMode.Defensive;

            Assert.IsTrue(ExperienceSystem.ApplyAutoLevelUp(aggUnit, GameLanguage.BR, out int aggAttrs, out int aggSkills, out _));
            Assert.IsTrue(ExperienceSystem.ApplyAutoLevelUp(defUnit, GameLanguage.BR, out int defAttrs, out int defSkills, out _));

            Assert.AreEqual(8, aggAttrs);
            Assert.AreEqual(8, defAttrs);
            Assert.Greater(aggUnit.Strength, defUnit.Strength, "1º Agressivo deve investir mais em Força/ofensiva que 3º Defensivo.");
            Assert.Greater(defUnit.Stamina, aggUnit.Stamina, "3º Defensivo deve investir mais em Vitalidade que 1º Agressivo.");
            Assert.GreaterOrEqual(aggSkills, 1, "Auto Level Up deve evoluir habilidades disponíveis na árvore.");
            Assert.GreaterOrEqual(defSkills, 1, "Auto Level Up defensivo deve evoluir habilidades disponíveis na árvore.");
            Assert.IsFalse(aggUnit.HasPendingAttributeDraft, "Pontos do Auto Level Up já ficam confirmados/salvos.");

            // Subir de nível via AwardExperience com AutoLevelUpEnabled aplica automaticamente
            int strBefore = aggUnit.Strength;
            int lvBefore = aggUnit.Level;
            int xpNeed = ExperienceSystem.XpForNextLevel(aggUnit.Level);
            ExperienceSystem.AwardExperience(aggUnit, xpNeed + 10, 120);
            Assert.Greater(aggUnit.Level, lvBefore);
            Assert.AreEqual(0, aggUnit.UnspentAttributePoints, "Novo nível com Auto Level Up ligado deve alocar pontos automaticamente.");
            Assert.GreaterOrEqual(aggUnit.Strength, strBefore);

            // Valida UI: faixa de troca de grupo + modal dos 3 destinos na Ficha do Herói
            var holder = new GameObject("PartyAutoModalHost");
            try
            {
                session.AddRecruitToRoster(defUnit);
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr, starterUnit: session.PlayerSquad[0], inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.SetSession(session);
                modal.Open(CharacterModalTab.Attributes);

                var panel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.IsNotNull(panel.Q("party_roster_switcher_bar"));
                Assert.IsNotNull(panel.Q($"party_roster_chip_{defUnit.UnitId}"));
                Assert.IsNotNull(panel.Q<Button>("btn_open_auto_levelup_modal"));

                Assert.IsTrue(modal.SelectRosterUnit(defUnit));
                Assert.AreSame(defUnit, modal.CurrentUnit);

                modal.OpenAutoLevelUpDestinyModal();
                Assert.IsTrue(modal.IsAutoLevelUpModalOpen);
                Assert.IsNotNull(uiMgr.Root.Q("auto_destiny_card_aggressive"));
                Assert.IsNotNull(uiMgr.Root.Q("auto_destiny_card_balanced"));
                Assert.IsNotNull(uiMgr.Root.Q("auto_destiny_card_defensive"));

                modal.ApplyAutoLevelUpDestiny(true, AutoLevelUpDestinyMode.Balanced, applyImmediately: false);
                Assert.AreEqual(AutoLevelUpDestinyMode.Balanced, defUnit.AutoLevelUpDestiny);
                modal.CloseAutoLevelUpDestinyModal();
                Assert.IsFalse(modal.IsAutoLevelUpModalOpen);
                modal.Close();
            }
            finally
            {
                var stageRoot = GameObject.Find("Hero3DInspectionStageRoot");
                if (stageRoot != null) UnityEngine.Object.DestroyImmediate(stageRoot);
                UnityEngine.Object.DestroyImmediate(holder);
                PlanetDiscover.Presentation.HudSafeArea.ResetForTests();
                PlanetDiscover.Presentation.GameCursorTheme.ResetUiPointerForTests();
            }
        }
    }
}
