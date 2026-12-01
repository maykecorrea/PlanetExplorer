using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    public class MissionsAndPotionBuffsTests
    {
        [Test]
        public void MainStoryChronicles_LinearSpine_7SwordFragments_9Legendaries_CanonicalNames_AndCosmeticMonuments()
        {
            Assert.AreEqual(12, MainStoryChroniclesCatalog.Chapters.Count, "Esperado Prólogo + 10 Capítulos + Epílogo = 12 atos lineares.");

            // Verifica exatamente os 7 Fragmentos da Espada do Destino em ordem crescente 1..7
            var fragments = MainStoryChroniclesCatalog.Chapters
                .Where(c => c.GrantsSwordFragmentNumber > 0)
                .Select(c => c.GrantsSwordFragmentNumber)
                .ToList();
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6, 7 }, fragments, "A espinha linear deve reunir exatamente os 7 Fragmentos da Espada do Destino (1..7).");

            // Verifica recrutamento exato dos 9 Heróis Lendários na ordem causal do livro
            var legendaries = MainStoryChroniclesCatalog.Chapters
                .Where(c => !string.IsNullOrEmpty(c.FeaturedLegendaryId) && c.FeaturedLegendaryId != "hero_prince_anu")
                .Select(c => c.FeaturedLegendaryId)
                .ToList();
            Assert.AreEqual(9, legendaries.Count, "Todos os 9 Heróis Lendários devem entrar na espinha linear.");
            Assert.AreEqual(9, legendaries.Distinct().Count(), "Os 9 IDs de Heróis Lendários devem ser únicos.");
            CollectionAssert.AreEqual(new[]
            {
                "grao_arquiteto_lamina",    // Cap. I   — Valerius Korr
                "paladina_solar",         // Cap. II  — Angelica Solis
                "engenheiro_balistico",   // Cap. III — Dante Ferros
                "quebradora_sistemas",    // Cap. IV  — Rhea Voss
                "inquisidor_psionico",    // Cap. V   — Lucien Vey
                "hibrida_draconica",      // Cap. VI  — Nyra Astria
                "mercenario_dimensional", // Cap. VII — Kieran Ashvale
                "gemeos_anomalia",        // Cap. VIII— Selene & Noxian Vaelor
                "corsario_estelar"        // Cap. IX  — Darian Locke
            }, legendaries);

            // Regras canônicas de nomes & diálogos
            var ch1 = MainStoryChroniclesCatalog.Chapters[1];
            Assert.IsTrue(ch1.OpeningDialogue.Contains("luminoso"), "Valerius Korr deve chamar o protagonista de 'luminoso'.");
            Assert.IsFalse(ch1.OpeningDialogue.ToLowerInvariant().Contains("lagarta"), "Valerius Korr nunca deve usar 'lagarta'.");

            var ch2 = MainStoryChroniclesCatalog.Chapters[2];
            Assert.AreEqual("Angelica Solis", ch2.FeaturedLegendaryName, "Nome canônico da Paladina Solar deve ser Angelica Solis.");
            Assert.IsTrue(ch2.TriggersSovereignSacrifice);

            // Capítulo X — Clímax linear contra Arquiteto Malakor + 3 Monumentos Cosméticos no Epílogo
            var ch10 = MainStoryChroniclesCatalog.Chapters[10];
            Assert.AreEqual("Arquiteto Malakor", ch10.SpeakerName);
            Assert.AreEqual(3, ch10.CosmeticChoices.Count, "Capítulo X deve oferecer 3 assinaturas cosméticas de Monumento do Epílogo.");
        }

        [Test]
        public void MainStoryChronicles_RealWeightChoices_ShortcutKillsAnchor_BrutalHordeSavesAnchor_Cap2CosmeticSwap_AndSaveLoad()
        {
            var session = new GameSession(5511);
            var ch0 = MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory);
            Assert.AreEqual("anu_00_prologo", ch0.ChapterId);
            Assert.IsTrue(session.GetActiveQuestObjectiveMarker(out _, out _, out string markerLabel));
            Assert.IsTrue(markerLabel.Contains("PRÓLOGO"));

            // 1. PRÓLOGO — Escolher ATALHO (1.0x) MATA Aprendiz Toren e grava no Memorial de ANU!
            Assert.IsTrue(session.PerformFarmTool("harvest", -2, 0).Ok);
            Assert.IsFalse(session.ClaimCurrentMainStoryChapter().Ok, "Deve exigir decisão no Dilema de Peso Real antes de concluir.");
            Assert.IsTrue(session.SelectMainStoryStance(ChapterConsequenceStance.ShortcutAtCost).Ok);

            int goldBeforeShortcut = session.Inventory.Gold;
            Assert.IsTrue(session.ClaimCurrentMainStoryChapter("cos_prologo_aura_ouro").Ok);
            Assert.Greater(session.Inventory.Gold, goldBeforeShortcut + 300, "Atalho concede bônus imediato em Ouro.");
            Assert.AreEqual(0, session.MainStory.SavedAnchorNpcs.Count);
            Assert.AreEqual(1, session.MainStory.FallenAnchorMemorial.Count, "Atalho no Prólogo deve matar Aprendiz Toren e gravá-lo no Memorial!");
            Assert.AreEqual("npc_toren", session.MainStory.FallenAnchorMemorial[0].AnchorNpcId);
            Assert.IsFalse(session.MainStory.FallenAnchorMemorial[0].Survived);
            Assert.AreEqual(1, session.MainStory.ShortcutsTaken);
            Assert.AreEqual(1, session.MainStory.UnlockedLifeLessons.Count, "Prólogo deve gravar 1ª Lição da Consciência.");
            Assert.IsTrue(session.SideQuests.IsClassUnlocked("vanguarda"), "Prólogo deve desbloquear Vanguarda.");

            // 2. CAPÍTULO I (Khar-Dûn · Valerius Korr · Ferreiro Mako) — PROVAÇÃO DA COMPAIXÃO dispara HORDA BRUTAL real!
            Assert.AreEqual("anu_01_khar_dun", MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory).ChapterId);
            Assert.IsFalse(session.SelectMainStoryStance(ChapterConsequenceStance.AwakenedThirdWay).Ok,
                "Terceira Via deve ser bloqueada antes de resolver o Enigma Integrado.");

            Assert.IsTrue(session.SelectMainStoryStance(ChapterConsequenceStance.CompassionBrutalHorde).Ok);
            // Mesmo com 1 vitória comum simulada, NÃO pode concluir sem vencer a Horda Brutal!
            MainStoryChroniclesCatalog.NotifyProgress(session.MainStory, ChronicleStageObjectiveType.WinTacticalBattles, 1);
            Assert.IsFalse(session.ClaimCurrentMainStoryChapter().Ok,
                "Provação da Compaixão deve bloquear conclusão até vencer a Batalha de Horda Brutal!");

            // Inicia batalha real de Horda Brutal -> deve spawnar 9 monstros (Chefe em Fúria + 8 minions da horda)!
            Assert.IsTrue(session.StartCurrentMainStoryBossEncounter().Ok);
            var enemies = session.Combat.Units.Where(u => !u.IsPlayerTeam).ToList();
            Assert.GreaterOrEqual(enemies.Count, 8, "Horda Brutal 2.8x em Khar-Dûn deve spawnar 8+ monstros no tabuleiro!");
            var enragedBoss = enemies.First(e => e.UnitId.StartsWith("story_boss_"));
            Assert.IsTrue(enragedBoss.Name.Contains("FÚRIA DA HORDA"));
            Assert.GreaterOrEqual(enragedBoss.BaseMaxHp, 440, "Chefe em Fúria deve escalar HP em 1.6x (280 * 1.6 = 448).");

            // Derrota toda a Horda Brutal pelo fluxo real do GameSession.Tick -> CheckCombatEndConditions
            foreach (var e in enemies)
            {
                e.CurrentHp = 0;
                e.IsDowned = true;
            }
            session.Tick(0.1f);
            Assert.IsTrue(session.MainStory.ChapterHordeCleared, "Derrotar a Horda Brutal deve liberar ChapterHordeCleared.");
            Assert.GreaterOrEqual(session.MainStory.TotalHordeEnemiesSlainInStory, enemies.Count);

            int dustBeforeCap1 = session.CrystalDust;
            Assert.IsTrue(session.ClaimCurrentMainStoryChapter().Ok);
            Assert.Greater(session.CrystalDust, dustBeforeCap1 + 120, "Salvar Mako na Horda Brutal deve conceder grande bônus de Pó de Cristal.");
            Assert.AreEqual(1, session.MainStory.SwordFragmentsCollected, "Cap. I deve encaixar o Fragmento 1/7 (Matéria).");
            Assert.AreEqual(1, session.MainStory.SavedAnchorNpcs.Count, "Ferreiro Mako deve sobreviver para o Epílogo!");
            Assert.AreEqual("npc_mako", session.MainStory.SavedAnchorNpcs[0].AnchorNpcId);
            Assert.IsTrue(session.MainStory.SavedAnchorNpcs[0].Survived);
            Assert.AreEqual(1, session.MainStory.CompassionTrialsCompleted);
            Assert.IsTrue(session.MainStory.RecruitedLegendaryIds.Contains("grao_arquiteto_lamina"), "Cap. I deve recrutar Valerius Korr.");
            Assert.IsTrue(session.MainStory.UnlockedCosmeticSignatures.Contains("runa_korr_muralha_prata"));

            // 3. CAPÍTULO II (Vael-Mora · Angelica Solis · Escudeiro Lir) — Enigma + Terceira Via + Troca Cosmética de [Portador]!
            Assert.AreEqual("anu_02_vael_mora", MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory).ChapterId);
            Assert.IsTrue(session.SolveCurrentMainStoryPuzzle().Ok);
            Assert.IsTrue(session.SelectMainStoryStance(ChapterConsequenceStance.AwakenedThirdWay).Ok);

            Assert.IsTrue(session.StartCurrentMainStoryBossEncounter().Ok);
            var thirdWayEnemies = session.Combat.Units.Where(u => !u.IsPlayerTeam).ToList();
            Assert.AreEqual(5, thirdWayEnemies.Count, "Terceira Via 1.6x deve spawnar 5 guardiões de elite táticos.");
            foreach (var e in thirdWayEnemies)
            {
                e.CurrentHp = 0;
                e.IsDowned = true;
            }
            session.Tick(0.1f);

            // Troca cosmética de [Portador] para Angelica Solis mantendo 100% do mesmo inventário e história linear
            int goldBeforeSwap = session.Inventory.Gold;
            int dustBeforeSwap = session.CrystalDust;
            Assert.IsTrue(session.ChooseChapter2BearerIdentity(true).Ok);
            Assert.AreEqual(goldBeforeSwap, session.Inventory.Gold);
            Assert.AreEqual(dustBeforeSwap, session.CrystalDust);

            Assert.IsTrue(session.ClaimCurrentMainStoryChapter().Ok);
            Assert.IsTrue(session.MainStory.SovereignSacrificeOccurred);
            Assert.IsTrue(session.MainStory.PlayAsAngelicaSolisBearer);
            Assert.AreEqual("Angelica Solis (Portadora de ANU)", session.MainStory.ActiveBearerName);
            Assert.AreEqual(2, session.MainStory.SwordFragmentsCollected, "Cap. II deve encaixar o Fragmento 2/7 (Chama Solar).");
            Assert.AreEqual(2, session.MainStory.SavedAnchorNpcs.Count, "Escudeiro Lir deve sobreviver via Terceira Via!");
            Assert.AreEqual(1, session.MainStory.ThirdWayAwakenings);
            Assert.IsTrue(session.MainStory.UnlockedLifeLessons.Last().AwakenedViaThirdWay);
            Assert.IsTrue(session.MainStory.RecruitedLegendaryIds.Contains("paladina_solar"), "Cap. II deve recrutar Angelica Solis.");
            Assert.IsTrue(session.SideQuests.IsClassUnlocked("luminar"), "Cap. II deve desbloquear Luminar.");
            Assert.AreEqual("anu_03_ferrum_ix", MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory).ChapterId,
                "Próximo elo causal deve ser Ferrum-IX sem bifurcações quebradas.");

            // 4. Persistência JSON Save/Load da nova narrativa completa (Fragmentos, Memorial, Vidas Salvas, Lições, Portador)
            var repo = new LocalJsonSaveRepository();
            string json = repo.SerializeToJson(session);
            var loaded = new GameSession(9999);
            repo.DeserializeFromJson(loaded, json);

            Assert.AreEqual(2, loaded.MainStory.SwordFragmentsCollected);
            Assert.AreEqual("Angelica Solis (Portadora de ANU)", loaded.MainStory.ActiveBearerName);
            Assert.IsTrue(loaded.MainStory.PlayAsAngelicaSolisBearer);
            Assert.AreEqual(2, loaded.MainStory.SavedAnchorNpcs.Count);
            Assert.AreEqual(1, loaded.MainStory.FallenAnchorMemorial.Count);
            Assert.AreEqual(3, loaded.MainStory.UnlockedLifeLessons.Count);
            Assert.AreEqual("anu_03_ferrum_ix", MainStoryChroniclesCatalog.GetCurrentChapter(loaded.MainStory).ChapterId);
        }

        [Test]
        public void SideQuests_AcceptTrackProgressClaim_UnlocksArcanaClasses_AndGatesLockedClasses()
        {
            Assert.GreaterOrEqual(SideQuestCatalog.AllQuests.Count, 26, "Esperado 20 Provas de Classe + 6 Contratos do Mundo.");

            var session = new GameSession(6622);
            var hero = session.PlayerSquad[0];

            // Classe luminar inicia bloqueada (somente sucateiro e bio_alquimista liberadas no começo)
            Assert.IsFalse(session.SideQuests.IsClassUnlocked("luminar"));
            Assert.IsFalse(session.SwitchUnitArcanaClass(hero.UnitId, "luminar").Ok);

            // Aceita prova secundária da classe Luminar (usar/beber 2 poções)
            Assert.IsTrue(session.AcceptSideQuest("sq_class_luminar").Ok);
            Assert.AreEqual(SideQuestStatus.Active, SideQuestCatalog.GetStatus(session.SideQuests, "sq_class_luminar", session.MainStory.CurrentChapterIndex));

            // Bebe 2 poções de buff -> progride automaticamente 2/2 -> ReadyToClaim!
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_fury_t1").Ok);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_arcane_t1").Ok);
            Assert.AreEqual(SideQuestStatus.ReadyToClaim, SideQuestCatalog.GetStatus(session.SideQuests, "sq_class_luminar", session.MainStory.CurrentChapterIndex));

            int goldBefore = session.Inventory.Gold;
            int dustBefore = session.CrystalDust;
            Assert.IsTrue(session.ClaimSideQuest("sq_class_luminar").Ok);

            Assert.Greater(session.Inventory.Gold, goldBefore);
            Assert.Greater(session.CrystalDust, dustBefore);
            Assert.IsTrue(session.SideQuests.IsClassUnlocked("luminar"), "Reivindicar a missão secundária deve desbloquear a Classe Arcana Luminar!");
            Assert.IsTrue(session.SwitchUnitArcanaClass(hero.UnitId, "luminar").Ok);
            Assert.AreEqual("luminar", hero.ArcanaClassId);
        }

        [Test]
        public void DailyMissions_Generate5Tasks_AwardCrystalDust_OpenChest5of5_AndRolloverNextDay()
        {
            var session = new GameSession(7733);
            Assert.AreEqual(DailyMissionSystem.MissionsPerDay, session.DailyMissions.TodayMissions.Count);
            Assert.IsFalse(session.ClaimDailyCompletionChest().Ok, "Baú 5/5 não deve abrir antes de resgatar as 5 diárias.");

            int dustStart = session.CrystalDust;
            // Completa e resgata todas as 5 missões diárias do dia
            foreach (var dm in session.DailyMissions.TodayMissions)
            {
                DailyMissionSystem.NotifyProgress(session.DailyMissions, dm.TaskType, dm.TargetCount);
                Assert.IsTrue(dm.IsReadyToClaim, $"Diária {dm.Title} deveria estar pronta.");
                Assert.IsTrue(session.ClaimDailyMission(dm.TemplateId).Ok);
            }

            Assert.Greater(session.CrystalDust, dustStart + 100, "As 5 diárias devem conceder Pó de Cristal substancial.");
            Assert.IsTrue(session.DailyMissions.IsFullChestReady);

            int dustBeforeChest = session.CrystalDust;
            int supremeBefore = session.Inventory.GetCount("pot_supreme_anu");
            Assert.IsTrue(session.ClaimDailyCompletionChest().Ok);
            Assert.GreaterOrEqual(session.CrystalDust, dustBeforeChest + DailyMissionSystem.DailyChestBaseCrystalDust);
            Assert.AreEqual(supremeBefore + 1, session.Inventory.GetCount("pot_supreme_anu"));
            Assert.AreEqual(1, session.DailyMissions.DailyStreakDays);

            // Vira o dia -> gera novo quadro mantendo a sequência (Streak = 1 -> +10% Pó de Cristal)
            int dayBefore = session.Clock.Day;
            session.SleepAndAdvanceDay();
            Assert.AreEqual(dayBefore + 1, session.Clock.Day);
            Assert.AreEqual(DailyMissionSystem.MissionsPerDay, session.DailyMissions.TodayMissions.Count);
            Assert.AreEqual(0, session.DailyMissions.ClaimedCountToday);
            Assert.IsFalse(session.DailyMissions.FullCompletionChestClaimed);
            Assert.AreEqual(1, session.DailyMissions.DailyStreakDays);
            Assert.AreEqual(1.10f, session.DailyMissions.StreakCrystalDustMultiplier, 0.001f);
        }

        [Test]
        public void PotionBuffSystem_All15Potions_StackByCategory_Regen_CleanseImmunity_UpgradeGuard_AndSaveLoad()
        {
            Assert.AreEqual(15, PotionBuffSystem.AllPotions.Count, "Esperado 15 poções de buff registradas.");
            foreach (var p in PotionBuffSystem.AllPotions)
                Assert.IsNotNull(ItemCatalog.Get(p.ItemId), $"Poção {p.ItemId} precisa estar no ItemCatalog!");

            var session = new GameSession(8844);
            var hero = session.PlayerSquad[0];

            // Adiciona 2 de cada poção ao inventário para testar todas as regras
            foreach (var p in PotionBuffSystem.AllPotions)
                session.Inventory.AddItem(p.ItemId, 2);

            int baseAtk = hero.EffectiveAtk;
            int baseMag = hero.EffectiveMag;
            int baseDef = hero.EffectiveDef;
            int baseSpd = hero.EffectiveSpeed;
            int baseMove = hero.MoveRange;
            int baseMaxHp = hero.MaxHp;
            float baseCrit = hero.BonusCritChance;

            // 1. Empilhamento entre categorias diferentes
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_fury_t1").Ok);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_arcane_t1").Ok);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_iron_t1").Ok);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_haste_t1").Ok);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_crit_t1").Ok);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_vital_regen").Ok);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_xp_boost").Ok);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_supreme_anu").Ok);

            Assert.Greater(hero.EffectiveAtk, baseAtk);
            Assert.Greater(hero.EffectiveMag, baseMag);
            Assert.Greater(hero.EffectiveDef, baseDef);
            Assert.Greater(hero.EffectiveSpeed, baseSpd);
            Assert.Greater(hero.MoveRange, baseMove);
            Assert.Greater(hero.MaxHp, baseMaxHp);
            Assert.Greater(hero.BonusCritChance, baseCrit);
            Assert.Greater(hero.PotionCritDamageBonus, 0.20f);
            Assert.Greater(hero.PotionDamageReduction, 0.15f);
            Assert.Greater(hero.PotionXpMultiplier, 1.50f);

            // 2. Regra estrita: enquanto sob efeito de uma poção da categoria, NÃO permite beber NENHUMA outra do mesmo tipo (nem mesmo tier nem superior) sem consumir
            int furyT1Before = session.Inventory.GetCount("pot_fury_t1");
            int furyT2Before = session.Inventory.GetCount("pot_fury_t2");
            Assert.IsFalse(session.DrinkBuffPotion(hero.UnitId, "pot_fury_t1").Ok, "Não deve permitir beber outra poção igual enquanto ativa.");
            Assert.IsFalse(session.DrinkBuffPotion(hero.UnitId, "pot_fury_t2").Ok, "Não deve permitir beber outra poção da mesma categoria enquanto o efeito estiver ativo.");
            Assert.AreEqual(furyT1Before, session.Inventory.GetCount("pot_fury_t1"), "Poção bloqueada não pode ser consumida.");
            Assert.AreEqual(furyT2Before, session.Inventory.GetCount("pot_fury_t2"), "Poção bloqueada não pode ser consumida.");

            // Após expirar a categoria, pode usar a próxima poção daquela categoria normalmente
            int atkWithFuryT1 = hero.EffectiveAtk;
            hero.ActivePotionBuffs.RemoveAll(b => b.Category == PotionBuffCategory.OffensivePhysical);
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_fury_t2").Ok);
            Assert.Greater(hero.EffectiveAtk, atkWithFuryT1);
            Assert.IsFalse(session.DrinkBuffPotion(hero.UnitId, "pot_fury_t1").Ok, "Categoria ativa volta a bloquear qualquer poção do mesmo tipo.");

            // 3. Regen em tempo real via Tick(deltaSeconds)
            hero.CurrentHp = 40;
            session.Tick(5.0f);
            Assert.Greater(hero.CurrentHp, 40, "Soro Bio-Regenerativo + Elixir Supremo devem curar HP em tempo real.");

            // 4. Panacéia purifica debuffs ativos e ativa Imunidade a Debuffs
            hero.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 30f });
            hero.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Silence, RemainingSeconds = 30f });
            Assert.IsTrue(session.DrinkBuffPotion(hero.UnitId, "pot_panacea").Ok);
            Assert.IsFalse(hero.HasStatus(StatusEffectType.Poison));
            Assert.IsFalse(hero.HasStatus(StatusEffectType.Silence));
            Assert.IsTrue(hero.HasDebuffImmunity);

            // 5. Persistência completa Save/Load (CrystalDust + MainStory + SideQuests + DailyMissions + ActivePotionBuffs)
            session.CrystalDust = 777;
            var repo = new LocalJsonSaveRepository();
            string json = repo.SerializeToJson(session);

            var loaded = new GameSession(9999);
            repo.DeserializeFromJson(loaded, json);
            Assert.AreEqual(777, loaded.CrystalDust);
            Assert.AreEqual(session.PlayerSquad[0].ActivePotionBuffs.Count, loaded.PlayerSquad[0].ActivePotionBuffs.Count);
            Assert.AreEqual(session.DailyMissions.TodayMissions.Count, loaded.DailyMissions.TodayMissions.Count);
        }

        [Test]
        public void CrewDialoguesAndLiveBanter_UnlockWithProgress_SubstituteBearer_GrantBondBonus_AndPersist()
        {
            Assert.AreEqual(15, CrewDialogueAndBanterCatalog.AllScenes.Count, "Esperadas todas as 15 cenas naturais de diálogo da tripulação (a 15ª é a Gratidão do Anão na Sala de Máquinas).");
            Assert.AreEqual(47, CrewDialogueAndBanterCatalog.AllBanters.Count, "Esperados todos os 47 banters vivos cotidianos (combate, horda, poções, crítico, HP baixo, vitória e exploração).");

            var session = new GameSession(9912);
            // Início (Prólogo): cena do Hangar disponível, cenas futuras bloqueadas
            var initialScenes = CrewDialogueAndBanterCatalog.GetAvailableScenes(session.MainStory);
            Assert.IsTrue(initialScenes.Exists(s => s.SceneId == "conv_00_casulo_e_toren"));
            Assert.IsFalse(initialScenes.Exists(s => s.SceneId == "conv_01_cha_amargo_korr"));
            Assert.IsFalse(session.PlayCrewDialogueScene("conv_01_cha_amargo_korr").Ok);

            // Assistir pela 1ª vez concede +15 Pó de Cristal e grava em WatchedCrewSceneIds
            int dustBefore = session.CrystalDust;
            Assert.IsTrue(session.PlayCrewDialogueScene("conv_00_casulo_e_toren").Ok);
            Assert.AreEqual(dustBefore + 15, session.CrystalDust);
            Assert.IsTrue(session.MainStory.WatchedCrewSceneIds.Contains("conv_00_casulo_e_toren"));

            // Reassistir não duplica bônus
            Assert.IsTrue(session.PlayCrewDialogueScene("conv_00_casulo_e_toren").Ok);
            Assert.AreEqual(dustBefore + 15, session.CrystalDust);

            // Simula recrutamento completo + 1 vida salva + 1 cicatriz no Memorial + troca para Angelica Solis
            session.MainStory.CurrentChapterIndex = 2;
            session.MainStory.RecruitedLegendaryIds.Add("grao_arquiteto_lamina");
            session.MainStory.RecruitedLegendaryIds.Add("paladina_solar");
            session.MainStory.RecruitedLegendaryIds.Add("engenheiro_balistico");
            session.MainStory.RecruitedLegendaryIds.Add("quebradora_sistemas");
            session.MainStory.SavedAnchorNpcs.Add(new AnchorFateRecord { AnchorNpcId = "npc_mako", Survived = true });
            session.MainStory.FallenAnchorMemorial.Add(new AnchorFateRecord { AnchorNpcId = "npc_toren", Survived = false });
            session.ChooseChapter2BearerIdentity(true);

            var unlocked = CrewDialogueAndBanterCatalog.GetAvailableScenes(session.MainStory);
            Assert.IsTrue(unlocked.Exists(s => s.SceneId == "conv_01_cha_amargo_korr"));
            Assert.IsTrue(unlocked.Exists(s => s.SceneId == "conv_reacao_vidas_salvas"));
            Assert.IsTrue(unlocked.Exists(s => s.SceneId == "conv_reacao_memorial_cicatriz"));

            session.RecentLogs.Clear();
            Assert.IsTrue(session.PlayCrewDialogueScene("conv_01_cha_amargo_korr").Ok);
            Assert.IsTrue(session.RecentLogs.Any(l => l.Contains("Angelica Solis")),
                "Placeholder [Portador] deve ser substituído dinamicamente por Angelica Solis após o Cap. II!");

            // Testa disparo de banter cotidiano na exploração, HP baixo e anti-repetição
            Assert.IsTrue(session.TriggerExplorationBanter(), "Deve disparar banter cotidiano na exploração com Korr/Dante/Rhea/Angelica.");
            var firstCombatBanter = CrewDialogueAndBanterCatalog.PickBanter(LiveBanterTrigger.CombatStart, session.MainStory, new Random(1));
            var secondCombatBanter = CrewDialogueAndBanterCatalog.PickBanter(LiveBanterTrigger.CombatStart, session.MainStory, new Random(1), firstCombatBanter.BanterId);
            Assert.AreNotEqual(firstCombatBanter.BanterId, secondCombatBanter.BanterId, "Filtro anti-repetição deve evitar repetir o mesmo banter seguido.");

            // Persistência Save/Load preserva WatchedCrewSceneIds
            var repo = new LocalJsonSaveRepository();
            string json = repo.SerializeToJson(session);
            var loaded = new GameSession(9913);
            repo.DeserializeFromJson(loaded, json);
            Assert.IsTrue(loaded.MainStory.WatchedCrewSceneIds.Contains("conv_00_casulo_e_toren"));
            Assert.IsTrue(loaded.MainStory.WatchedCrewSceneIds.Contains("conv_01_cha_amargo_korr"));
        }

        [Test]
        public void QuantumOracle_TimeMastery_SlowEscalatesToStop_AndRollbackRewindsAllyKeepingEnemyDamage()
        {
            var oracleDef = AetherChroniclesCatalog.GetClass("oraculo_quantico");
            Assert.IsNotNull(oracleDef);
            Assert.AreEqual(7, oracleDef.ActiveSkills.Count, "Oráculo Quântico deve possuir todas as 7 magias exclusivas de Tempo & Rollback.");

            var grid = new PlanetDiscover.Core.World.WorldGrid3D(4242, PlanetDiscover.Core.World.PlanetBiome.Temperate);
            grid.EnsureChunk(0, 0);
            var combat = new TacticalCombatEngine(grid, new Random(101));

            var oracle = new CombatUnitState
            {
                UnitId = "oracle_1",
                Name = "Oráculo Quântico",
                IsPlayerTeam = true,
                ActiveJob = JobType.VoidChronomancer,
                ArcanaClassId = "oraculo_quantico",
                Level = 12,
                BaseMaxHp = 180,
                CurrentHp = 180,
                BaseMaxMp = 160,
                CurrentMp = 160,
                BaseMag = 45,
                BaseDef = 16,
                BaseSpeed = 12,
                Position = new PlanetDiscover.Core.World.TileCoord(0, 0)
            };

            var vanguardAlly = new CombatUnitState
            {
                UnitId = "ally_mage",
                Name = "Aliado Arcanista",
                IsPlayerTeam = true,
                ActiveJob = JobType.VoidChronomancer,
                ArcanaClassId = "arcanista_plasma",
                Level = 12,
                BaseMaxHp = 140,
                CurrentHp = 120,
                BaseMaxMp = 100,
                CurrentMp = 90,
                BaseMag = 50,
                BaseDef = 12,
                BaseSpeed = 12,
                Position = new PlanetDiscover.Core.World.TileCoord(1, 0),
                UnlockedSkillIds = new List<string> { "skill_basic_strike", "skill_meteor_drop", "ora_echo_cast" }
            };

            var boss = new CombatUnitState
            {
                UnitId = "boss_chrono",
                Name = "Sentinela Temporal",
                IsPlayerTeam = false,
                ActiveJob = JobType.Vanguard,
                Level = 12,
                BaseMaxHp = 900,
                CurrentHp = 900,
                BaseAtk = 140, // Forte o suficiente para matar o aliado num golpe!
                BaseDef = 10,
                BaseSpeed = 10,
                Position = new PlanetDiscover.Core.World.TileCoord(1, 2),
                UnlockedSkillIds = new List<string> { "skill_basic_strike" }
            };

            combat.StartEncounter(new[] { oracle, vanguardAlly, boss });

            // 1. Lança do Segundo Partido: 1º acerto aplica SLOW; 2º acerto escala SLOW -> STOP por vários turnos!
            oracle.ChargeTime = 100f;
            var hit1 = combat.ExecuteSkill(oracle, "ora_chrono_dart", boss.Position, out _);
            Assert.AreEqual(1, hit1.Count);
            Assert.IsTrue(boss.HasStatus(StatusEffectType.Slow), "1º ataque temporal deve aplicar Slow.");
            Assert.IsFalse(boss.HasStatus(StatusEffectType.Stop));

            oracle.ChargeTime = 100f;
            // Recarga universal da skill (13s) concluída entre os dois lançamentos.
            oracle.SkillCooldowns.RemoveAll(c => c.SkillId == "ora_chrono_dart");
            var hit2 = combat.ExecuteSkill(oracle, "ora_chrono_dart", boss.Position, out _);
            Assert.AreEqual(1, hit2.Count);
            Assert.IsTrue(boss.HasStatus(StatusEffectType.Stop), "2º ataque em alvo sob Slow deve congelar em STOP por turnos!");
            Assert.IsFalse(boss.HasStatus(StatusEffectType.Slow));

            // 2. Rollback Quântico: grava Foto Temporal (HP 120, MP 90, Pos (1,0), 0 cooldowns)
            oracle.ChargeTime = 100f;
            var rbRes = combat.ExecuteSkill(oracle, "ora_rollback", vanguardAlly.Position, out _);
            Assert.AreEqual(1, rbRes.Count);
            Assert.IsTrue(vanguardAlly.QuantumRollback.IsActive);
            Assert.AreEqual(120, vanguardAlly.QuantumRollback.SnapshotHp);
            Assert.AreEqual(90, vanguardAlly.QuantumRollback.SnapshotMp);

            // Aliado anda pra frente, gasta MP + coloca skill em cooldown e CAUSA DANO MASSIVO no chefe!
            Assert.IsTrue(combat.MoveUnit(vanguardAlly, new PlanetDiscover.Core.World.TileCoord(1, 1), out _));
            int bossHpBeforeAllySpell = boss.CurrentHp;
            vanguardAlly.ChargeTime = 100f;
            var allySpell = combat.ExecuteSkill(vanguardAlly, "ora_echo_cast", boss.Position, out _);
            Assert.AreEqual(1, allySpell.Count);
            Assert.Less(vanguardAlly.CurrentMp, 90, "Aliado gastou MP para lançar a magia.");
            Assert.IsTrue(vanguardAlly.IsSkillOnCooldown("ora_echo_cast"), "Skill do aliado entrou em cooldown.");
            int bossHpAfterAllySpell = boss.CurrentHp;
            Assert.Less(bossHpAfterAllySpell, bossHpBeforeAllySpell, "Magia do aliado causou dano real no inimigo.");

            // Chefe ataca e MATA o aliado (HP cai a 0) -> ROLLBACK QUÂNTICO rebobina o aliado!
            boss.Statuses.Clear(); // libera chefe para contra-atacar no teste
            boss.ChargeTime = 100f;
            vanguardAlly.CurrentHp = 15; // garante golpe letal
            var lethalHit = combat.ExecuteSkill(boss, "skill_basic_strike", vanguardAlly.Position, out _);
            Assert.AreEqual(1, lethalHit.Count);
            Assert.IsFalse(lethalHit[0].TargetDefeated, "Rollback Quântico deve impedir a morte rebobinando o aliado!");
            Assert.IsTrue(vanguardAlly.IsAlive);
            Assert.AreEqual(120, vanguardAlly.CurrentHp, "HP restaurado exatamente para a Foto Temporal!");
            Assert.AreEqual(90, vanguardAlly.CurrentMp, "MP restaurado exatamente para a Foto Temporal!");
            Assert.AreEqual(new PlanetDiscover.Core.World.TileCoord(1, 0), vanguardAlly.Position, "Posição restaurada no tempo!");
            Assert.IsFalse(vanguardAlly.IsSkillOnCooldown("ora_echo_cast"), "Cooldowns das skills restaurados como antes de lançar!");
            Assert.IsFalse(vanguardAlly.QuantumRollback.IsActive, "Buff de Rollback foi consumido ao salvar da morte.");
            Assert.AreEqual(bossHpAfterAllySpell, boss.CurrentHp, "REGRA DE OURO: TODO o dano causado pelo aliado no inimigo permaneceu intacto!");

            // 3. Colapso da Ampulheta (Ultimate): DOBRA o dano em alvo sob Stop e estende Stop!
            oracle.ChargeTime = 100f;
            combat.ExecuteSkill(oracle, "ora_stasis_prison", boss.Position, out _);
            Assert.IsTrue(boss.HasStatus(StatusEffectType.Stop));
            float stopBefore = boss.Statuses.Find(s => s.Type == StatusEffectType.Stop).RemainingSeconds;
            oracle.ChargeTime = 100f;
            var ult = combat.ExecuteSkill(oracle, "ora_temporal_collapse", boss.Position, out _);
            Assert.Greater(ult[0].FinalAmount, 80, "Colapso da Ampulheta deve dobrar dano contra alvo sob Stop.");
            Assert.Greater(boss.Statuses.Find(s => s.Type == StatusEffectType.Stop).RemainingSeconds, stopBefore, "Ultimate deve estender a duração de Stop!");
        }
    }
}
