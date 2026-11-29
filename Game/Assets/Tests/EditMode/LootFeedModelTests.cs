using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class LootFeedModelTests
    {
        private LootFeedModel _feed;
        private List<LootFeedEntry> _batch;

        [SetUp]
        public void SetUp()
        {
            _feed = new LootFeedModel();
            _batch = new List<LootFeedEntry>(8);
        }

        private static LootFeedEntry Item(string name, EquipmentRarityTier rarity, int qty = 1, string id = null)
        {
            return new LootFeedEntry
            {
                Kind = LootFeedEntryKind.Item,
                Key = id ?? name,
                DisplayName = name,
                Amount = qty,
                Rarity = rarity,
                IconResourcePath = "Textures/UI/Items/" + (id ?? "mock")
            };
        }

        [Test]
        public void Order_ItemsByRarityDescending_CurrenciesAlwaysLast()
        {
            _batch.Add(LootFeedFactory.Sovereigns(56));
            _batch.Add(Item("Pele Comum", EquipmentRarityTier.Normal));
            _batch.Add(LootFeedFactory.Experience(80));
            _batch.Add(Item("Lâmina Épica", EquipmentRarityTier.Epic));
            _batch.Add(LootFeedFactory.CrystalDust(12));
            _batch.Add(Item("Anel Raro", EquipmentRarityTier.Rare));
            _batch.Add(Item("Relíquia Única", EquipmentRarityTier.Unique));

            _feed.Push(_batch);

            Assert.AreEqual(7, _feed.Count);
            Assert.AreEqual("Relíquia Única", _feed[0].DisplayName);
            Assert.AreEqual("Lâmina Épica", _feed[1].DisplayName);
            Assert.AreEqual("Anel Raro", _feed[2].DisplayName);
            Assert.AreEqual("Pele Comum", _feed[3].DisplayName);
            Assert.AreEqual(LootFeedKeys.Experience, _feed[4].Key);
            Assert.AreEqual(LootFeedKeys.Sovereigns, _feed[5].Key);
            Assert.AreEqual(LootFeedKeys.CrystalDust, _feed[6].Key);
            Assert.AreEqual("+80", _feed[4].FormatAmount());
            Assert.AreEqual("+56", _feed[5].FormatAmount());
            Assert.AreEqual("x1", _feed[0].FormatAmount());
        }

        [Test]
        public void Order_EqualRarity_KeepsStableOrder()
        {
            _batch.Add(Item("A", EquipmentRarityTier.Rare));
            _batch.Add(Item("B", EquipmentRarityTier.Rare));
            _batch.Add(Item("C", EquipmentRarityTier.Rare));
            _feed.Push(_batch);
            Assert.AreEqual("A", _feed[0].DisplayName);
            Assert.AreEqual("B", _feed[1].DisplayName);
            Assert.AreEqual("C", _feed[2].DisplayName);
        }

        [Test]
        public void Append_NewItemsGoAfterCurrentItems_BeforeCurrencies_SortedByRarity()
        {
            _batch.Add(Item("Normal", EquipmentRarityTier.Normal));
            _batch.Add(LootFeedFactory.Experience(80));
            _batch.Add(LootFeedFactory.Sovereigns(56));
            _feed.Push(_batch);

            var extra = new List<LootFeedEntry>
            {
                Item("Raro novo", EquipmentRarityTier.Rare),
                Item("Épico novo", EquipmentRarityTier.Epic)
            };
            _feed.Push(extra);

            Assert.AreEqual(5, _feed.Count);
            Assert.AreEqual("Normal", _feed[0].DisplayName, "Itens que já estavam visíveis ficam no lugar.");
            Assert.AreEqual("Épico novo", _feed[1].DisplayName, "O lote novo entra no fim dos itens, ordenado por raridade.");
            Assert.AreEqual("Raro novo", _feed[2].DisplayName);
            Assert.AreEqual(LootFeedKeys.Experience, _feed[3].Key);
            Assert.AreEqual(LootFeedKeys.Sovereigns, _feed[4].Key);
        }

        [Test]
        public void Merge_RepeatedXpAndCurrency_SumsAndPulses()
        {
            _batch.Add(Item("Pele", EquipmentRarityTier.Normal));
            _batch.Add(LootFeedFactory.Experience(80));
            _batch.Add(LootFeedFactory.Sovereigns(56));
            _feed.Push(_batch);
            var firstXp = _feed[1];
            var firstGold = _feed[2];

            var more = new List<LootFeedEntry>
            {
                LootFeedFactory.Experience(40),
                LootFeedFactory.Sovereigns(20)
            };
            _feed.Push(more);

            Assert.AreEqual(3, _feed.Count, "XP e Soberanos existentes são fundidos, não duplicados.");
            Assert.AreSame(firstXp, _feed[1]);
            Assert.AreSame(firstGold, _feed[2]);
            Assert.AreEqual(120f, _feed[1].Amount, 0.01f);
            Assert.AreEqual(76f, _feed[2].Amount, 0.01f);
            Assert.IsTrue(_feed[1].WantsPulse);
            Assert.IsTrue(_feed[2].WantsPulse);
            Assert.AreEqual("+120", _feed[1].FormatAmount());
        }

        [Test]
        public void Timing_HoldHalfSecond_ThenStaggerTwoTenthsFromTheTop()
        {
            _batch.Add(Item("A", EquipmentRarityTier.Epic));
            _batch.Add(Item("B", EquipmentRarityTier.Rare));
            _batch.Add(Item("C", EquipmentRarityTier.Normal));
            _batch.Add(LootFeedFactory.Experience(80));
            _batch.Add(LootFeedFactory.Sovereigns(56));
            _feed.Push(_batch);

            Assert.AreEqual(LootFeedModel.Phase.Holding, _feed.CurrentPhase);
            _feed.Tick(LootFeedModel.HoldSeconds - 0.05f);
            Assert.AreEqual(5, _feed.Count);
            Assert.IsFalse(_feed[0].IsFading);
            Assert.AreEqual(LootFeedModel.Phase.Holding, _feed.CurrentPhase);

            _feed.Tick(0.05f);
            Assert.AreEqual(LootFeedModel.Phase.Dismissing, _feed.CurrentPhase);
            Assert.IsTrue(_feed[0].IsFading, "No 0,5 s a linha do topo começa o fade.");
            Assert.AreEqual(0f, _feed[0].Fade01, 0.001f, "O frame em que o fade começa ainda está opaco.");
            Assert.IsFalse(_feed[1].IsFading);
            Assert.AreEqual(5, _feed.Count);

            _feed.Tick(LootFeedModel.StaggerSeconds);
            Assert.AreEqual(4, _feed.Count, "A cada 0,2 s a linha do topo termina o fade e sai; a lista sobe.");
            Assert.AreEqual("B", _feed[0].DisplayName);
            Assert.IsTrue(_feed[0].IsFading, "A próxima linha do topo entra em fade no mesmo compasso de 0,2 s.");
            Assert.AreEqual(0f, _feed[0].Fade01, 0.001f);
            Assert.AreEqual("C", _feed[1].DisplayName);
            Assert.IsFalse(_feed[1].IsFading);

            _feed.Tick(LootFeedModel.StaggerSeconds);
            Assert.AreEqual(3, _feed.Count);
            Assert.AreEqual("C", _feed[0].DisplayName);
            Assert.IsTrue(_feed[0].IsFading);

            _feed.Tick(LootFeedModel.StaggerSeconds);
            Assert.AreEqual(2, _feed.Count);
            Assert.AreEqual(LootFeedKeys.Experience, _feed[0].Key);
            Assert.IsTrue(_feed[0].IsFading);

            _feed.Tick(LootFeedModel.StaggerSeconds);
            Assert.AreEqual(1, _feed.Count);
            Assert.AreEqual(LootFeedKeys.Sovereigns, _feed[0].Key);
            Assert.IsTrue(_feed[0].IsFading);

            _feed.Tick(LootFeedModel.FadeSeconds);
            Assert.AreEqual(0, _feed.Count);
            Assert.AreEqual(LootFeedModel.Phase.Idle, _feed.CurrentPhase);
        }

        [Test]
        public void Timing_HoldResetsWhenNewItemsArriveDuringHold_ButDismissKeepsCadence()
        {
            _batch.Add(Item("A", EquipmentRarityTier.Normal));
            _batch.Add(LootFeedFactory.Experience(10));
            _feed.Push(_batch);
            _feed.Tick(0.40f);
            Assert.AreEqual(LootFeedModel.Phase.Holding, _feed.CurrentPhase);

            _feed.Push(new List<LootFeedEntry> { Item("B", EquipmentRarityTier.Rare) });
            _feed.Tick(LootFeedModel.HoldSeconds - 0.05f);
            Assert.AreEqual(LootFeedModel.Phase.Holding, _feed.CurrentPhase, "Chegada no hold recomeça os 0,5 s.");
            Assert.IsFalse(_feed[0].IsFading);

            _feed.Tick(0.05f);
            Assert.AreEqual(LootFeedModel.Phase.Dismissing, _feed.CurrentPhase);
            Assert.IsTrue(_feed[0].IsFading);

            // Durante o dismiss, item novo vai para o fim dos itens (antes do XP) e não reinicia o hold.
            _feed.Push(new List<LootFeedEntry> { Item("C", EquipmentRarityTier.Epic) });
            Assert.AreEqual(LootFeedModel.Phase.Dismissing, _feed.CurrentPhase);
            Assert.AreEqual("A", _feed[0].DisplayName);
            Assert.AreEqual("B", _feed[1].DisplayName);
            Assert.AreEqual("C", _feed[2].DisplayName, "C entra no fim dos itens, depois de B e antes do XP.");
            Assert.AreEqual(LootFeedKeys.Experience, _feed[3].Key);
            Assert.IsFalse(_feed[2].IsFading);
        }

        [Test]
        public void Factory_KillBatch_UsesItemThumbnailsAndLeavesCurrenciesLast()
        {
            var drops = new List<RolledDropResult>
            {
                new RolledDropResult { ItemId = "pot_heal", Quantity = 2, RarityTier = EquipmentRarityTier.Normal },
                new RolledDropResult { ItemId = "pot_fury_t1", Quantity = 1, RarityTier = EquipmentRarityTier.Rare }
            };
            LootFeedFactory.CollectKillRewards(_batch, drops, 80, 56);
            _feed.Push(_batch);

            Assert.AreEqual(4, _feed.Count);
            Assert.AreEqual("pot_fury_t1", _feed[0].Key);
            Assert.AreEqual("Textures/UI/Items/pot_fury_t1", _feed[0].IconResourcePath);
            Assert.AreEqual("x1", _feed[0].FormatAmount());
            Assert.AreEqual("pot_heal", _feed[1].Key);
            Assert.AreEqual("Textures/UI/Items/pot_heal", _feed[1].IconResourcePath);
            Assert.AreEqual("x2", _feed[1].FormatAmount());
            Assert.AreEqual(LootFeedKeys.Experience, _feed[2].Key);
            Assert.AreEqual(LootFeedKeys.Sovereigns, _feed[3].Key);
        }

        [Test]
        public void Factory_ChestBatch_PutsGoldAndCrystalDustLast_NoXp()
        {
            var result = new TreasureChestOpenResult
            {
                GoldEarned = 30,
                CrystalDustEarned = 8,
                DroppedItems = new List<RolledDropResult>
                {
                    new RolledDropResult { ItemId = "pot_heal", Quantity = 1, RarityTier = EquipmentRarityTier.Normal }
                }
            };
            LootFeedFactory.CollectChestRewards(_batch, result);
            _feed.Push(_batch);
            Assert.AreEqual(3, _feed.Count);
            Assert.AreEqual("pot_heal", _feed[0].Key);
            Assert.AreEqual(LootFeedKeys.Sovereigns, _feed[1].Key);
            Assert.AreEqual("+30", _feed[1].FormatAmount());
            Assert.AreEqual(LootFeedKeys.CrystalDust, _feed[2].Key);
            Assert.AreEqual("+8", _feed[2].FormatAmount());
        }

        [Test]
        public void Layout_DoesNotOverlapHudAt1080pAnd1440p()
        {
            AssertLayoutFree(1920f, 1080f, inventoryOpen: false);
            AssertLayoutFree(2560f, 1440f, inventoryOpen: false);
            AssertLayoutFree(1920f, 1080f, inventoryOpen: true);
            AssertLayoutFree(2560f, 1440f, inventoryOpen: true);
            AssertLayoutFree(2560f, 1080f, inventoryOpen: true);
        }

        private static void AssertLayoutFree(float screenW, float screenH, bool inventoryOpen)
        {
            var place = LootFeedLayout.Compute(screenW, screenH);
            var feed = LootFeedLayout.ToRect(place);
            float inset = 0f;
            if (inventoryOpen)
            {
                var side = LootFeedLayout.InventorySidebarRect(place.LogicalWidth, place.LogicalHeight);
                inset = InventorySidebarLayout.Compute(place.LogicalWidth, place.LogicalHeight).RightInset;
                Assert.IsFalse(LootFeedLayout.Intersects(feed, side),
                    $"Feed encosta na sidebar em {screenW}x{screenH}");
            }

            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.ChatRect()),
                $"Feed encosta no chat em {screenW}x{screenH}");
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.SkillBarRect(place.LogicalWidth)),
                $"Feed encosta na skill bar em {screenW}x{screenH}");
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.MinimapRect(place.LogicalWidth, place.LogicalHeight, inset)),
                $"Feed encosta no minimapa em {screenW}x{screenH}");
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.QuestTrackerRect(place.LogicalWidth, place.LogicalHeight, inset)),
                $"Feed encosta no rastreador em {screenW}x{screenH}");
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.PartyRect(place.LogicalHeight)),
                $"Feed encosta na party em {screenW}x{screenH}");
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.ChestModalRect(place.LogicalWidth, place.LogicalHeight)),
                $"Feed encosta no modal do baú em {screenW}x{screenH}");
            Assert.GreaterOrEqual(feed.Bottom, 164f, "O feed fica acima do chat / da barra.");
            Assert.AreEqual(LootFeedLayout.Width, feed.Width, 0.01f);
            Assert.Less(feed.Right, place.LogicalWidth * 0.45f, "O feed fica no lado esquerdo, fora do centro.");
        }

        [Test]
        public void Frames_ReuseLoginBarAndLootSlotArt_ByRarity()
        {
            Assert.AreEqual("input_login_field_bar", OrnateUiFrames.SlimRowArtName);
            Assert.AreEqual("Textures/UI/Login/input_login_field_bar", OrnateUiFrames.SlimRowResourcePath);
            Assert.AreEqual("pd-ornate-row", OrnateUiFrames.SlimRowUssClass);
            Assert.AreEqual("pd-ornate-item-slot", OrnateUiFrames.ItemSlotUssClass);
            Assert.AreEqual(44f, OrnateUiFrames.SlimRowHeight, 0.01f, "Mesma altura da barra do login.");
            Assert.AreEqual(OrnateUiFrames.SlimRowHeight, LootFeedLayout.RowHeight, 0.01f);

            float gemInset = OrnateUiFrames.SlimRowGemInset(LootFeedLayout.Width);
            Assert.AreEqual(30f, OrnateUiFrames.SlimRowPadRight, 0.01f);
            Assert.AreEqual(30f, OrnateUiFrames.SlimRowPadLeft, 0.01f);
            Assert.GreaterOrEqual(OrnateUiFrames.SlimRowPadRight, gemInset + OrnateUiFrames.SlimRowGemClearance - 0.5f,
                "O xN / +valor precisa passar da gema direita com ~8 px de folga.");
            Assert.GreaterOrEqual(OrnateUiFrames.SlimRowPadLeft, gemInset + OrnateUiFrames.SlimRowGemClearance - 0.5f,
                "O slot não pode encostar na gema esquerda.");
            Assert.AreEqual(gemInset + 8f, OrnateUiFrames.SlimRowPaddingForWidth(LootFeedLayout.Width), 0.05f);

            Assert.AreEqual(OrnateUiFrames.ItemSlotCommonPath, OrnateUiFrames.ItemSlotResourcePathFor(EquipmentRarityTier.Normal));
            Assert.AreEqual(OrnateUiFrames.ItemSlotRarePath, OrnateUiFrames.ItemSlotResourcePathFor(EquipmentRarityTier.Rare));
            Assert.AreEqual(OrnateUiFrames.ItemSlotEpicPath, OrnateUiFrames.ItemSlotResourcePathFor(EquipmentRarityTier.Epic));
            Assert.AreEqual(OrnateUiFrames.ItemSlotLegendaryPath, OrnateUiFrames.ItemSlotResourcePathFor(EquipmentRarityTier.Legendary));
            Assert.AreEqual(OrnateUiFrames.ItemSlotLegendaryPath, OrnateUiFrames.ItemSlotResourcePathFor(EquipmentRarityTier.UltraLegendary));
            Assert.AreEqual(OrnateUiFrames.ItemSlotLegendaryPath, OrnateUiFrames.ItemSlotResourcePathFor(EquipmentRarityTier.Unique));
            Assert.AreEqual("pd-ornate-item-slot--epic", OrnateUiFrames.ItemSlotRarityUssClass(EquipmentRarityTier.Epic));
        }

        [Test]
        public void ExperienceIcon_UsesReservedPath_NotGeneratedBitmap()
        {
            Assert.AreEqual("Textures/UI/panels/icon_xp", LootFeedKeys.ExperienceIconPath);
            Assert.AreEqual(OrnateUiFrames.ExperienceIconResourcePath, LootFeedKeys.ExperienceIconPath);
            Assert.AreNotEqual("generated:xp", LootFeedKeys.ExperienceIconPath);
            var xp = LootFeedFactory.Experience(80);
            Assert.AreEqual(OrnateUiFrames.ExperienceIconResourcePath, xp.IconResourcePath);
        }
    }
}
