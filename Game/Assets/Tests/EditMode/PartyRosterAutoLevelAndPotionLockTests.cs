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

        [Test]
        public void AutoLevelUp_DefaultsFalse_AndAutoEquipsBestGearWhenEnabled()
        {
            var freshUnit = new CombatUnitState { UnitId = "def_auto", Name = "Default Hero", IsPlayerTeam = true };
            Assert.IsFalse(freshUnit.AutoLevelUpEnabled, "Auto Level Up deve vir desligado (MANUAL) por padrão.");
            Assert.AreEqual(AutoLevelUpDestinyMode.Balanced, freshUnit.AutoLevelUpDestiny);

            var session = new GameSession(8842);
            var hero = session.PlayerSquad[0];
            Assert.IsFalse(hero.AutoLevelUpEnabled, "Herói inicial da sessão deve iniciar com Auto Level Up desligado (MANUAL).");

            // Subir de nível no modo padrão (MANUAL) deve preservar pontos pendentes para o jogador distribuir
            int xpFirst = ExperienceSystem.XpForNextLevel(hero.Level);
            ExperienceSystem.AwardExperience(hero, xpFirst + 10, 50);
            Assert.Greater(hero.UnspentAttributePoints, 0, "Ao subir de nível no modo padrão (MANUAL), pontos não devem ser gastos automaticamente.");

            session.Inventory.MaxWeight = 500f;
            var armorT1 = ItemCatalog.Get("eq_t1_md_explorador");
            var armorT4 = ItemCatalog.Get("eq_t4_hv_tita_solar");
            Assert.IsNotNull(armorT1);
            Assert.IsNotNull(armorT4);

            // Adiciona T1 e T4 na bolsa e ativa Auto Evolução: deve equipar T4 (melhor) automaticamente
            session.Inventory.AddItem(armorT1.Id, 1);
            session.Inventory.AddItem(armorT4.Id, 1);
            var cfg = session.ConfigureUnitAutoLevelUp(hero.UnitId, true, AutoLevelUpDestinyMode.Balanced, applyImmediately: true);
            Assert.IsTrue(cfg.Ok);
            Assert.IsTrue(hero.AutoLevelUpEnabled);
            Assert.AreEqual(armorT4.Id, hero.EquippedArmorId, "Auto Evolução deve equipar a melhor armadura (T4) da bolsa.");
            Assert.AreEqual(1, session.Inventory.GetCount(armorT1.Id), "Item inferior (T1) permanece na bolsa.");

            // Subir de nível após ativar Auto Evolução aloca pontos automaticamente (sem jamais rebaixar)
            int xpNeed = ExperienceSystem.XpForNextLevel(hero.Level);
            ExperienceSystem.AwardExperience(hero, xpNeed + 10, 50);
            Assert.AreEqual(0, hero.UnspentAttributePoints, "Ao subir de nível com Auto Evolução ligada, pontos devem ser alocados automaticamente.");
            Assert.AreEqual(armorT4.Id, hero.EquippedArmorId, "Não deve trocar T4 por T1 inferior.");
        }

        [Test]
        public void PartyTab_LoadsCosmicArt_Renders3DFormation_Picks3DCharacter_AndManagesIndividualAi()
        {
            // 1) Todas as artes AAA e USS dedicadas da aba GRUPO existem em Resources
            Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PartyTabIconResource), "Ícone da aba GRUPO ausente.");
            Assert.IsNotNull(Resources.Load<StyleSheet>(SplitCharacterModalPanel.PartyStylesheetResource), "PartyFormationTab.uss ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PartyStageBackdropResource), "Fundo do santuário 3D ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PartyInspectorFrameResource), "Moldura cósmica do inspetor ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.PartyTotalPowerFrameResource), "Moldura dourada alada do Poder de Combate Total ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(PartyFormation3DStage.GoldPedestalResource), "Pedestal dourado ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(PartyFormation3DStage.CyanPedestalResource), "Pedestal ciano ausente.");

            // 2) Geometria das 4 formações 3D mantém os 5 espaços separados sem sobreposição
            foreach (PlanetDiscover.Core.Story.PartyFormationKind form in System.Enum.GetValues(typeof(PlanetDiscover.Core.Story.PartyFormationKind)))
            {
                for (int a = 0; a < PlanetDiscover.Core.Story.PartyFormationLayoutRules.MaxFormationSlots; a++)
                {
                    var pa = PlanetDiscover.Core.Story.PartyFormationLayoutRules.GetSlotPose(form, a);
                    for (int b = a + 1; b < PlanetDiscover.Core.Story.PartyFormationLayoutRules.MaxFormationSlots; b++)
                    {
                        var pb = PlanetDiscover.Core.Story.PartyFormationLayoutRules.GetSlotPose(form, b);
                        float dx = pa.X - pb.X, dz = pa.Z - pb.Z;
                        Assert.Greater(Mathf.Sqrt(dx * dx + dz * dz), 0.9f, $"Sobreposição em {form} slots {a}/{b}");
                    }
                }
            }

            var holder = new GameObject("PartyTab3DFormationTestHost");
            try
            {
                var session = new GameSession(9201);
                var valerius = new CombatUnitState { UnitId = "party_valerius", Name = "Valerius Korr", Level = 8, IsPlayerTeam = true, BaseMaxHp = 240, CurrentHp = 240, BaseMaxMp = 80, CurrentMp = 80 };
                var aurelia = new CombatUnitState { UnitId = "party_aurelia", Name = "Aurelia Solis", Level = 9, IsPlayerTeam = true, BaseMaxHp = 220, CurrentHp = 220, BaseMaxMp = 110, CurrentMp = 110 };
                Assert.IsTrue(session.AddRecruitToRoster(valerius).Ok);
                Assert.IsTrue(session.AddRecruitToRoster(aurelia).Ok);

                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr, starterUnit: session.PlayerSquad[0], inventory: session.Inventory);
                modal.SetSession(session);

                // Abre diretamente a 7ª aba: GRUPO
                modal.Open(CharacterModalTab.Party);
                Assert.AreEqual(CharacterModalTab.Party, modal.ActiveTab);
                var panel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.AreEqual(7, panel.Q("character_sidebar_tabs").childCount, "Menu deve exibir todas as 7 abas incluindo GRUPO.");
                Assert.IsNotNull(panel.Q("party_management_root"));
                Assert.IsNotNull(panel.Q("party_formation_3d_viewport"));
                Assert.IsNotNull(panel.Q("party_formation_3d_rt"));
                Assert.IsNotNull(panel.Q("party_character_inspector_panel"));
                Assert.IsNotNull(panel.Q("party_inspector_frame_art"));

                // Barra superior antiga removida; brasão centralizado de Poder de Combate Total presente no topo do palco 3D
                Assert.IsNull(panel.Q("party_formation_topbar"), "Linha superior antiga (party_formation_topbar) deve estar removida.");
                Assert.IsNull(panel.Q("btn_party_active_formation_pill"), "Botão de formação na linha superior deve estar removido.");
                Assert.IsNull(panel.Q("btn_party_jump_reserve"), "Botão Reserva na linha superior deve estar removido.");
                Assert.IsNotNull(panel.Q("party_total_power_banner"), "Contêiner centralizado do Poder de Combate Total ausente.");
                var powerCrest = panel.Q("party_squad_power_crest");
                Assert.IsNotNull(powerCrest, "Brasão moldurado do Poder de Combate Total ausente.");
                Assert.IsTrue(powerCrest.ClassListContains("pd-has-art-bg"));
                Assert.IsNotNull(panel.Q<Label>("party_squad_power_kicker"));
                var powerValLbl = panel.Q<Label>("party_squad_power_label");
                Assert.IsNotNull(powerValLbl);
                int expectedTotalPower = 0;
                for (int i = 0; i < session.PlayerSquad.Count; i++)
                    expectedTotalPower += PlanetDiscover.Core.Combat.CombatPowerCalculator.Compute(session.PlayerSquad[i]);
                Assert.AreEqual(
                    PlanetDiscover.Core.Combat.CombatPowerCalculator.Format(
                        expectedTotalPower,
                        PlanetDiscover.Presentation.GameSettingsManager.CurrentLanguage == GameLanguage.BR || PlanetDiscover.Presentation.GameSettingsManager.CurrentLanguage == GameLanguage.PT),
                    powerValLbl.text,
                    "Brasão central deve exibir o Poder de Combate Total formatado da equipe ativa.");

                // Mini-cards PC/Fome/Sede removidos do inspetor e botão AUTO EVOLUÇÃO em linha reta única
                Assert.IsNull(panel.Q("party_inspector_stats"), "Bloco PC/FOME/SEDE deve estar removido do card do herói.");
                var autoEvoBtn = panel.Q<Button>("btn_party_open_autolevel");
                Assert.IsNotNull(autoEvoBtn, "Botão AUTO EVOLUÇÃO ausente.");
                Assert.IsNotNull(autoEvoBtn.Q("auto_evo_inline_row"), "Botão AUTO EVOLUÇÃO deve organizar texto e ícone em linha reta única.");
                Assert.AreEqual(FlexDirection.Row, autoEvoBtn.Q("auto_evo_inline_row").style.flexDirection.value);

                // Palco 3D real com os 3 personagens ativos em formação + picking 3D direto
                var stage = modal.PartyFormationStage;
                Assert.IsNotNull(stage, "PartyFormation3DStage deve ser criado ao abrir a aba GRUPO.");
                Assert.AreEqual(3, stage.OccupiedSlotCount, "Os 3 membros ativos devem estar posicionados no palco 3D.");
                Assert.IsTrue(stage.TryGetSlotScreenAnchors(1, out Vector2 valHeadUv, out Vector2 valFeetUv));
                int pickedSlot = stage.PickSlotAtNormalizedViewport(valHeadUv.x, (valHeadUv.y + valFeetUv.y) * 0.5f, out string pickedId);
                Assert.AreEqual(1, pickedSlot, "Clique no personagem 3D do espaço 1 deve detectar Valerius.");
                Assert.AreEqual("party_valerius", pickedId);

                // Selecionar o personagem 3D abre o painel lateral dele e permite gerenciar sua IA individual
                Assert.IsTrue(modal.SelectPartyFormationMember(pickedSlot, pickedId));
                Assert.AreSame(valerius, modal.CurrentUnit);
                StringAssert.Contains("Valerius", panel.Q<Label>("party_inspector_hero_name").text);
                Assert.IsNotNull(panel.Q("party_ai_console_section"));
                Assert.IsNotNull(panel.Q<Button>("btn_party_ai_mode_Defensive"));

                // IA individual: Valerius sincroniza com PartnerAi; Aurelia mantém perfil independente
                var valAi = session.GetPartnerAiSettings(valerius.UnitId);
                var aurAi = session.GetPartnerAiSettings(aurelia.UnitId);
                valAi.Mode = PlanetDiscover.Core.Story.PartnerAiMode.Defensive;
                aurAi.Mode = PlanetDiscover.Core.Story.PartnerAiMode.Follow;
                Assert.AreEqual(PlanetDiscover.Core.Story.PartnerAiMode.Defensive, session.Chapter01Trilogy.PartnerAi.Mode);
                Assert.AreEqual(PlanetDiscover.Core.Story.PartnerAiMode.Follow, session.GetPartnerAiSettings(aurelia.UnitId).Mode);

                // Troca de formação e reordenação de espaços ativos
                session.SetPartyFormation(PlanetDiscover.Core.Story.PartyFormationKind.StarDiamond);
                Assert.AreEqual(PlanetDiscover.Core.Story.PartyFormationKind.StarDiamond, session.ActivePartyFormation);
                Assert.IsTrue(session.MoveActivePartySlot(valerius.UnitId, +1));
                Assert.AreSame(aurelia, session.PlayerSquad[1]);
                Assert.AreSame(valerius, session.PlayerSquad[2]);

                // Ordem global do líder aplica o modo a todos os aliados
                session.ApplyPartyWideAiMode(PlanetDiscover.Core.Story.PartnerAiMode.Passive);
                Assert.AreEqual(PlanetDiscover.Core.Story.PartnerAiMode.Passive, session.GetPartnerAiSettings(valerius.UnitId).Mode);
                Assert.AreEqual(PlanetDiscover.Core.Story.PartnerAiMode.Passive, session.GetPartnerAiSettings(aurelia.UnitId).Mode);

                // Central Tática de Formações lateral + 4 mapas oficiais + Vantagens & Desvantagens + 5 pins
                Assert.IsNotNull(panel.Q("party_page_scroll"), "Aba GRUPO deve ter página rolável principal.");
                Assert.IsNotNull(panel.Q("party_formation_tactical_section"), "Seção tática de formações deve existir na coluna lateral.");
                Assert.IsNotNull(panel.Q("party_formation_map_stage"), "Mapa holotático de posicionamento deve existir.");
                Assert.IsNotNull(panel.Q("party_formation_advantages_box"), "Quadro de Vantagens deve existir.");
                Assert.IsNotNull(panel.Q("party_formation_disadvantages_box"), "Quadro de Desvantagens deve existir.");
                Assert.IsNotNull(panel.Q("party_reserve_section"), "Seção de Reserva deve existir na coluna lateral.");
                for (int p = 0; p < PlanetDiscover.Core.Story.PartyFormationLayoutRules.MaxFormationSlots; p++)
                    Assert.IsNotNull(panel.Q($"party_map_pin_{p}"), $"Pin {p} do mapa tático deve existir.");

                // Verifica seleção visual ativa dos botões (blindada contra .pd-root Button)
                modal.SelectPartyFormationMember(1, aurelia.UnitId);
                var passiveBtn = panel.Q<Button>("btn_party_ai_mode_Passive");
                Assert.IsNotNull(passiveBtn);
                Assert.IsTrue(passiveBtn.ClassListContains("pd-party-ai-chip--active"), "Botão selecionado de IA deve ter classe ativa.");
                StringAssert.StartsWith("✦ ", passiveBtn.text, "Botão selecionado deve ter marcador visual ✦.");

                var activeFormCard = panel.Q<Button>("btn_party_formation_StarDiamond");
                Assert.IsNotNull(activeFormCard);
                Assert.IsTrue(activeFormCard.ClassListContains("pd-party-form-card--active"), "Card da formação ativa deve estar visualmente selecionado.");

                // Reserva: ao colocar Valerius em reserva, ele SOME do palco 3D e nunca duplica na reserva!
                Assert.IsTrue(session.SetUnitActiveInParty(valerius.UnitId, false).Ok);
                modal.Open(CharacterModalTab.Party);
                Assert.AreEqual(2, stage.OccupiedSlotCount, "Personagem colocado em Reserva deve sumir imediatamente do palco 3D.");
                Assert.AreEqual(1, session.ReserveSquad.Count, "Reserva deve conter exatamente 1 entrada sem duplicatas.");
                Assert.IsFalse(session.IsUnitActiveInParty(valerius.UnitId));
                Assert.IsNotNull(panel.Q($"party_reserve_card_{valerius.UnitId}"), "Card do herói em Reserva deve aparecer na aba Reserva.");

                // Reativar traz de volta para o palco 3D sem deixar cópia na reserva
                Assert.IsTrue(session.SetUnitActiveInParty(valerius.UnitId, true).Ok);
                modal.Open(CharacterModalTab.Party);
                Assert.AreEqual(3, stage.OccupiedSlotCount, "Reativar deve devolver o personagem ao palco 3D.");
                Assert.AreEqual(0, session.ReserveSquad.Count, "Reserva deve ficar vazia após reativar o único aliado.");

                modal.Close();
                Assert.IsFalse(stage.IsStageVisible, "Fechar a ficha deve ocultar a câmera 3D da formação.");
            }
            finally
            {
                var pStage = GameObject.Find("PartyFormation3DStageRoot");
                if (pStage != null) UnityEngine.Object.DestroyImmediate(pStage);
                var stageRoot = GameObject.Find("Hero3DInspectionStageRoot");
                if (stageRoot != null) UnityEngine.Object.DestroyImmediate(stageRoot);
                UnityEngine.Object.DestroyImmediate(holder);
                PlanetDiscover.Presentation.HudSafeArea.ResetForTests();
                PlanetDiscover.Presentation.GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void PartyFormation_AllFourMapsAndTacticalProfiles_AndReserveDeduplicationWorkCleanly()
        {
            // 1) Todas as 4 artes de mapa tático existem em Resources e cada formação tem vantagens/desvantagens e 5 pins
            foreach (PlanetDiscover.Core.Story.PartyFormationKind form in System.Enum.GetValues(typeof(PlanetDiscover.Core.Story.PartyFormationKind)))
            {
                var profile = PlanetDiscover.Core.Story.PartyFormationLayoutRules.GetTacticalProfile(form);
                Assert.IsNotNull(profile, $"Perfil tático de {form} não pode ser nulo.");
                Assert.IsNotNull(Resources.Load<Texture2D>(profile.MapTextureResource), $"Mapa tático {profile.MapTextureResource} deve existir em Resources.");
                Assert.GreaterOrEqual(profile.AdvantagesPt.Length, 2, $"{form} deve listar vantagens.");
                Assert.GreaterOrEqual(profile.DisadvantagesPt.Length, 2, $"{form} deve listar desvantagens.");
                Assert.AreEqual(5, profile.SlotMapX.Length);
                Assert.AreEqual(5, profile.SlotMapY.Length);
            }

            // 2) Deduplicação blindada contra saves antigos com múltiplos clones no PlayerSquad / ReserveSquad
            var session = new GameSession(9202);
            var allyA = new CombatUnitState { UnitId = "party_valerius", Name = "Valerius Korr", Level = 5, IsPlayerTeam = true, BaseMaxHp = 180, CurrentHp = 180 };
            var allyDup1 = new CombatUnitState { UnitId = "party_valerius", Name = "Valerius Korr", Level = 5, IsPlayerTeam = true, BaseMaxHp = 180, CurrentHp = 180 };
            var allyDup2 = new CombatUnitState { UnitId = "party_valerius", Name = "Valerius Korr", Level = 5, IsPlayerTeam = true, BaseMaxHp = 180, CurrentHp = 180 };
            session.PlayerSquad.Add(allyA);
            session.PlayerSquad.Add(allyDup1);
            session.ReserveSquad.Add(allyDup2);

            Assert.IsTrue(session.SetUnitActiveInParty("party_valerius", false).Ok);
            Assert.IsFalse(session.IsUnitActiveInParty("party_valerius"), "Todas as cópias devem sair do grupo ativo.");
            Assert.AreEqual(1, session.ReserveSquad.FindAll(u => u != null && u.UnitId == "party_valerius").Count, "Reserva nunca pode duplicar o mesmo personagem.");
        }

        [Test]
        public void PartyStage_RenderTextureMatchesViewportAspect_NoHorizontalStretch()
        {
            // Viewport alto (aba GRUPO ampliada): RT deve ter o MESMO aspecto do viewport (StretchToFill sem distorção).
            Assert.IsTrue(PartyFormation3DStage.TryComputeTextureSizeForViewport(1360f, 860f, out int w, out int h));
            Assert.AreEqual(1360f / 860f, (float)w / h, 0.01f, "RT precisa ter o aspecto do viewport.");
            Assert.LessOrEqual(w, PartyFormation3DStage.MaxDynamicTextureWidth);
            Assert.LessOrEqual(h, PartyFormation3DStage.MaxDynamicTextureHeight);

            // Viewport ultra-largo (caso do bug: personagem esticado) também casa o aspecto.
            Assert.IsTrue(PartyFormation3DStage.TryComputeTextureSizeForViewport(1360f, 560f, out int w2, out int h2));
            Assert.AreEqual(1360f / 560f, (float)w2 / h2, 0.01f);

            // Viewport ainda sem layout não troca nada.
            Assert.IsFalse(PartyFormation3DStage.TryComputeTextureSizeForViewport(float.NaN, 0f, out _, out _));

            // FOV: referência 1.6 mantém 27.5°, mais largo mantém 27.5°, mais alto abre o FOV vertical (mantém as vagas laterais).
            Assert.AreEqual(PartyFormation3DStage.StageFieldOfView, PartyFormation3DStage.ComputeVerticalFovForAspect(PartyFormation3DStage.ReferenceStageAspect), 0.01f);
            Assert.AreEqual(PartyFormation3DStage.StageFieldOfView, PartyFormation3DStage.ComputeVerticalFovForAspect(2.4f), 0.01f);
            float tallFov = PartyFormation3DStage.ComputeVerticalFovForAspect(1.2f);
            Assert.Greater(tallFov, PartyFormation3DStage.StageFieldOfView);
            float refHalfH = Mathf.Atan(Mathf.Tan(PartyFormation3DStage.StageFieldOfView * 0.5f * Mathf.Deg2Rad) * PartyFormation3DStage.ReferenceStageAspect);
            float tallHalfH = Mathf.Atan(Mathf.Tan(tallFov * 0.5f * Mathf.Deg2Rad) * 1.2f);
            Assert.AreEqual(refHalfH, tallHalfH, 0.001f, "Abertura horizontal deve ser preservada em viewports mais altos.");

            // Câmera real: FOV limitado (sem grande-angular que deforma o corpo); a largura é compensada afastando a câmera.
            foreach (float a in new[] { 0.6f, 0.8f, 1.0f, 1.2f, 1.6f, 2.4f })
            {
                float camFov = PartyFormation3DStage.ComputeCameraFovForAspect(a);
                Assert.LessOrEqual(camFov, PartyFormation3DStage.MaxCameraFov + 0.001f, "FOV da câmera não pode passar do máximo.");
                float dist = PartyFormation3DStage.ComputeDistanceFactorForAspect(a);
                Assert.GreaterOrEqual(dist, 1f);
                float halfH = Mathf.Tan(camFov * 0.5f * Mathf.Deg2Rad) * a * dist;
                float refTan = Mathf.Tan(PartyFormation3DStage.StageFieldOfView * 0.5f * Mathf.Deg2Rad) * PartyFormation3DStage.ReferenceStageAspect;
                Assert.GreaterOrEqual(halfH, refTan - 0.001f, "Largura horizontal de referência precisa continuar visível.");
                float spread = PartyFormation3DStage.ComputeSpreadFactorForAspect(a);
                Assert.That(spread, Is.InRange(0.8f, 1f));
            }
            Assert.AreEqual(1f, PartyFormation3DStage.ComputeDistanceFactorForAspect(2.4f), 0.001f);
        }
    }
}
