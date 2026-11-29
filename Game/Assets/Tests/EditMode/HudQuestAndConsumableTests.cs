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
    }
}
