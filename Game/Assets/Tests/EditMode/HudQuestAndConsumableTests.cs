using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class HudQuestAndConsumableTests
    {
        [TearDown]
        public void TearDown()
        {
            HudSafeArea.ResetForTests();
        }

        [Test]
        public void Tracker_UsesChapter01Objective_AsMainQuest_WithoutInventingEntries()
        {
            var session = new GameSession(7742);
            var entries = HudQuestTrackerModel.Build(session);
            Assert.Greater(entries.Count, 0);
            Assert.AreEqual(HudQuestKind.Main, entries[0].Kind);
            Assert.AreEqual(session.Chapter01Trilogy.ActiveObjectiveText, entries[0].Objective);
            StringAssert.Contains("CAPÍTULO I", entries[0].Title);
            Assert.AreEqual("chapter01_trilogy", entries[0].SourceId);

            for (int i = 1; i < entries.Count; i++)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(entries[i].SourceId));
                Assert.IsFalse(string.IsNullOrWhiteSpace(entries[i].Title));
            }
        }

        [Test]
        public void Tracker_ColorsAndKinds_DistinguishMainSecondaryAndCollection()
        {
            Assert.AreNotEqual(HudQuestChrome.Title(HudQuestKind.Main), HudQuestChrome.Title(HudQuestKind.Secondary));
            Assert.AreNotEqual(HudQuestChrome.Title(HudQuestKind.Main), HudQuestChrome.Title(HudQuestKind.Collection));
            Assert.IsTrue(HudQuestChrome.IsCollectionObjective(SideQuestObjectiveType.HarvestCrops));
            Assert.IsTrue(HudQuestChrome.IsCollectionObjective(SideQuestObjectiveType.MineResources));
            Assert.IsFalse(HudQuestChrome.IsCollectionObjective(SideQuestObjectiveType.WinCombats));
            Assert.IsTrue(HudQuestChrome.IsCollectionDaily(DailyTaskType.MineResources));
            Assert.IsFalse(HudQuestChrome.IsCollectionDaily(DailyTaskType.WinTacticalBattles));

            var session = new GameSession(7742);
            Assert.IsTrue(SideQuestCatalog.AcceptQuest(session.SideQuests, "sq_world_botanical_supply", 99, out _));
            Assert.IsTrue(SideQuestCatalog.AcceptQuest(session.SideQuests, "sq_world_monster_bounty", 99, out _));
            var entries = HudQuestTrackerModel.Build(session);

            bool foundCollection = false, foundSecondary = false;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].SourceId == "sq_world_botanical_supply")
                {
                    foundCollection = true;
                    Assert.AreEqual(HudQuestKind.Collection, entries[i].Kind);
                    Assert.AreEqual(0, entries[i].Current);
                    Assert.AreEqual(5, entries[i].Required);
                    StringAssert.Contains("Colher", entries[i].Objective);
                }
                if (entries[i].SourceId == "sq_world_monster_bounty")
                {
                    foundSecondary = true;
                    Assert.AreEqual(HudQuestKind.Secondary, entries[i].Kind);
                    Assert.Greater(entries[i].Required, 0);
                }
            }
            Assert.IsTrue(foundCollection, "A missão de colheita do catálogo deveria aparecer como coleta.");
            Assert.IsTrue(foundSecondary, "A caça do catálogo deveria aparecer como secundária.");
        }

        [Test]
        public void Tracker_EmptyState_WhenNoMainAndNoActiveQuests()
        {
            var session = new GameSession(7742);
            session.Chapter01Trilogy.Phase1Completed = true;
            session.Chapter01Trilogy.ActiveObjectiveText = "";
            session.MainStory.ChroniclesCompleted = true;
            session.DailyMissions.TodayMissions.Clear();
            session.SideQuests.AcceptedQuests.Clear();
            var entries = HudQuestTrackerModel.Build(session);
            Assert.AreEqual(0, entries.Count);
        }

        [Test]
        public void Tracker_KeepsFullCatalogTitles_NoEllipsisOrClippingInModel()
        {
            var session = new GameSession(7742);
            Assert.IsTrue(SideQuestCatalog.AcceptQuest(session.SideQuests, "sq_world_botanical_supply", 99, out _));
            Assert.IsTrue(SideQuestCatalog.AcceptQuest(session.SideQuests, "sq_world_monster_bounty", 99, out _));
            var entries = HudQuestTrackerModel.Build(session);
            for (int i = 0; i < entries.Count; i++)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(entries[i].Title));
                Assert.IsFalse(entries[i].Title.Contains("…"));
                Assert.IsFalse(entries[i].Title.EndsWith("..."));
            }
            var botan = entries.Find(e => e.SourceId == "sq_world_botanical_supply");
            var bounty = entries.Find(e => e.SourceId == "sq_world_monster_bounty");
            Assert.IsNotNull(botan);
            Assert.IsNotNull(bounty);
            StringAssert.Contains("Colônia", botan.Title);
            StringAssert.Contains("Hostil", bounty.Title);
            StringAssert.Contains("CAPÍTULO I: O Ferro que Aprendeu a Escutar", entries[0].Title);
        }

        [Test]
        public void ConsumableSlots_MatchSkillSlotSize()
        {
            Assert.AreEqual(HudUiKit.ActionSlotSize, HudConsumableQuickBar.SlotSize);
            Assert.AreEqual(58f, HudUiKit.ActionSlotSize);
        }

        [Test]
        public void ConsumableBar_AutoFillsPotions_HealFirst_AndExposesDefaultKeycaps()
        {
            var session = new GameSession(7742);
            var ids = HudConsumableQuickBar.ListUsableConsumables(session);
            Assert.GreaterOrEqual(ids.Count, 2);
            Assert.AreEqual("pot_heal", ids[0]);
            Assert.AreEqual("R", HudConsumableQuickBar.DefaultKeycaps[0]);
            Assert.AreEqual("T", HudConsumableQuickBar.DefaultKeycaps[1]);
            Assert.AreEqual("G", HudConsumableQuickBar.DefaultKeycaps[2]);
            Assert.AreEqual("V", HudConsumableQuickBar.DefaultKeycaps[3]);
            Assert.AreEqual("Potion", HudConsumableQuickBar.ActionPotion);
            Assert.Greater(HudConsumableQuickBar.CountOf(session, "pot_heal"), 0);
            Assert.IsTrue(HudConsumableQuickBar.IsUsableConsumable("pot_heal"));
            Assert.IsTrue(HudConsumableQuickBar.IsUsableConsumable("pot_fury_t1"));
            Assert.IsFalse(HudConsumableQuickBar.IsUsableConsumable("seed_turnip"));
        }

        [Test]
        public void Sidebar_DoesNotOverlapQuestCardOrConsumableColumn_AfterInset()
        {
            foreach (var res in new[] { (1280f, 720f), (1920f, 1080f), (2560f, 1080f), (1920f, 1200f) })
            {
                var geo = InventorySidebarLayout.Compute(res.Item1, res.Item2);
                float questRight = res.Item1 - 12f;
                float questLeft = questRight - InventorySidebarLayout.QuestCardWidth - geo.RightInset;
                float questTop = res.Item2 - InventorySidebarLayout.QuestCardTopOffset;
                float questBottom = questTop - 260f;
                Assert.IsFalse(
                    InventorySidebarLayout.Intersects(
                        geo.Left, geo.Bottom, geo.Width, geo.Height,
                        questLeft, questBottom, InventorySidebarLayout.QuestCardWidth, 260f),
                    $"Quest card sobreposto em {res.Item1}x{res.Item2}");

                float colLeft = res.Item1 - InventorySidebarLayout.ConsumableRightMargin
                    - InventorySidebarLayout.ConsumableColWidth - geo.RightInset;
                Assert.IsFalse(
                    InventorySidebarLayout.Intersects(
                        geo.Left, geo.Bottom, geo.Width, geo.Height,
                        colLeft, InventorySidebarLayout.ConsumableBottom,
                        InventorySidebarLayout.ConsumableColWidth, InventorySidebarLayout.ConsumableColHeight),
                    $"Coluna de consumíveis sobreposta em {res.Item1}x{res.Item2}");
            }
        }

        [Test]
        public void QuestBackend_WorldRelays_AdvanceAllPillars_AndTrackerDirectClaimWorksForDailiesAndChest()
        {
            var session = new GameSession(7742);
            session.Chapter01Trilogy.Phase1Completed = true;
            session.Chapter01Trilogy.ActiveObjectiveText = "";
            session.Inventory.Gold = 5000;
            session.Inventory.AddItem("pot_heal", 5);

            // 1) Relés de mundo 3D alimentam História Principal (Prólogo = HarvestOrGather), Diárias e Secundárias
            int stateEvents = 0;
            session.OnStateChanged += () => stateEvents++;

            session.NotifyWorldResourceGathered(isMining: true, amount: 4);
            session.NotifyWorldResourceGathered(isMining: false, amount: 3);
            session.NotifyWorldPotionUsed(2);
            session.NotifyWorldTradeCompleted(1);
            session.NotifyWorldEnemyDefeated(4, isBoss: false);
            session.NotifyWorldSkillCast(4);
            session.NotifyWorldCraftOrCook(1);
            session.NotifyWorldPlanetVisited("planet_oceania");
            Assert.GreaterOrEqual(stateEvents, 8, "Cada relé de mundo 3D deve disparar OnStateChanged para atualizar o HUD ao vivo.");

            // História Principal (Prólogo: Coletar 1 recurso) deve ter avançado para 1/1
            var mainEntry = HudQuestTrackerModel.BuildMain(session);
            Assert.AreEqual(1, mainEntry.Current);
            Assert.AreEqual(1, mainEntry.Required);
            Assert.IsTrue(mainEntry.Ready);

            // Todas as diárias aplicáveis do dia atingiram o alvo e aparecem prontas com CanDirectClaim
            var entries = HudQuestTrackerModel.Build(session);
            var readyDaily = entries.Find(e => e.Category == HudQuestCategory.DailyMission && e.Ready);
            Assert.IsFalse(string.IsNullOrEmpty(readyDaily.SourceId), "Pelo menos uma diária pronta deve aparecer no rastreador.");
            Assert.IsTrue(readyDaily.CanDirectClaim);
            Assert.IsFalse(string.IsNullOrEmpty(readyDaily.RewardHint));

            int dustBefore = session.CrystalDust;
            int goldBefore = session.Inventory.Gold;
            Assert.IsTrue(HudQuestTrackerModel.TryClaimEntry(session, readyDaily, out string claimMsg, out bool openJournal), claimMsg);
            Assert.IsFalse(openJournal);
            Assert.Greater(session.CrystalDust, dustBefore, "Resgate direto deve creditar Pó de Estrela.");
            Assert.Greater(session.Inventory.Gold, goldBefore, "Resgate direto deve creditar SOB.");

            // Completa e resgata todas as 5 diárias -> Baú Cósmico Diário 5/5 aparece no rastreador e pode ser resgatado direto!
            foreach (var m in session.DailyMissions.TodayMissions)
            {
                if (!m.Claimed)
                {
                    m.CurrentCount = m.TargetCount;
                    Assert.IsTrue(session.ClaimDailyMission(m.TemplateId).Ok);
                }
            }
            Assert.IsTrue(session.DailyMissions.IsFullChestReady);

            var withChest = HudQuestTrackerModel.Build(session);
            var chestEntry = withChest.Find(e => e.Category == HudQuestCategory.DailyChest);
            Assert.AreEqual(HudQuestTrackerModel.DailyChestSourceId, chestEntry.SourceId);
            Assert.IsTrue(chestEntry.Ready && chestEntry.CanDirectClaim);

            int dustBeforeChest = session.CrystalDust;
            Assert.IsTrue(HudQuestTrackerModel.TryClaimEntry(session, chestEntry, out string chestMsg, out _), chestMsg);
            Assert.Greater(session.CrystalDust, dustBeforeChest);
            Assert.AreEqual(1, session.DailyMissions.DailyStreakDays);
            Assert.IsTrue(session.DailyMissions.FullCompletionChestClaimed);
        }

        [Test]
        public void HudQuestTrackerCard_AaaLayout_KeepsHeaderControlsInsideBounds_AndSupportsDirectClaimAndLiveRefresh()
        {
            var canvasGo = new GameObject("QuestTrackerAaaTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var session = new GameSession(7742);
                bool journalOpened = false;
                string lastToast = null;

                var card = HudQuestTrackerCard.Build(
                    canvasGo.transform,
                    null,
                    onOpenJournal: () => journalOpened = true,
                    onClaimFeedback: msg => lastToast = msg);
                card.Refresh(session);

                Assert.AreEqual("CRÔNICAS DE ANU", card.DisplayedTitle);
                Assert.Greater(card.VisibleRowCount, 0);

                // Verifica que os botões do cabeçalho (JournalBtn e CollapseBtn) estão 100% DENTRO da largura da moldura
                var headerRt = card.transform.Find("Header") as RectTransform;
                var journalBtnRt = headerRt != null ? headerRt.Find("JournalBtn") as RectTransform : null;
                var collapseBtnRt = headerRt != null ? headerRt.Find("CollapseBtn") as RectTransform : null;
                Assert.IsNotNull(headerRt);
                Assert.IsNotNull(journalBtnRt);
                Assert.IsNotNull(collapseBtnRt);
                Assert.LessOrEqual(collapseBtnRt.anchoredPosition.x, -10f, "Botão de recolher deve ficar estritamente dentro da borda direita.");
                Assert.Less(journalBtnRt.anchoredPosition.x, collapseBtnRt.anchoredPosition.x - collapseBtnRt.sizeDelta.x * 0.5f,
                    "Botão [J] do diário não pode sobrepor o botão de recolher.");

                // Clicar em JournalBtn aciona callback do Diário
                journalBtnRt.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.IsTrue(journalOpened);

                // Completa a 1ª diária via evento da sessão e confirma atualização ao vivo + botão RESGATAR ativo
                var firstDaily = session.DailyMissions.TodayMissions[0];
                firstDaily.CurrentCount = firstDaily.TargetCount;
                session.NotifyStateChanged();

                int dustBefore = session.CrystalDust;
                UnityEngine.UI.Button activeClaimBtn = null;
                foreach (var btn in card.GetComponentsInChildren<UnityEngine.UI.Button>(false))
                {
                    if (btn.name == "ClaimBtn")
                    {
                        activeClaimBtn = btn;
                        break;
                    }
                }
                Assert.IsNotNull(activeClaimBtn, "Missão pronta deve exibir botão interativo ClaimBtn (✦ RESGATAR) no cartão.");
                activeClaimBtn.onClick.Invoke();

                Assert.IsTrue(firstDaily.Claimed, "Clicar em ✦ RESGATAR no cartão deve concluir a missão no backend.");
                Assert.Greater(session.CrystalDust, dustBefore);
                Assert.IsFalse(string.IsNullOrEmpty(lastToast));
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
