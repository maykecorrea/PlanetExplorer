using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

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
        public void Queue_MultipleKillsEnterFifoList_PresentedOneByOneWithFadeOutAndFadeIn()
        {
            var kill1 = new List<LootFeedEntry>
            {
                Item("Minério de Ferro", EquipmentRarityTier.Normal),
                LootFeedFactory.Experience(80),
                LootFeedFactory.Sovereigns(56)
            };
            var kill2 = new List<LootFeedEntry>
            {
                Item("Lâmina Rara", EquipmentRarityTier.Rare),
                LootFeedFactory.Experience(120),
                LootFeedFactory.Sovereigns(90)
            };
            var kill3 = new List<LootFeedEntry>
            {
                Item("Orbe Épico", EquipmentRarityTier.Epic),
                LootFeedFactory.Experience(200)
            };

            _feed.Push(kill1);
            int gen1 = _feed.BatchGeneration;
            Assert.AreEqual(3, _feed.Count);
            Assert.AreEqual(0, _feed.QueuedCount);
            Assert.AreEqual("Minério de Ferro", _feed[0].DisplayName);

            // Kills seguintes entram na fila FIFO sem sobrescrever o kill atual.
            _feed.Push(kill2);
            _feed.Push(kill3);
            Assert.AreEqual(3, _feed.Count, "Kill atual permanece visível até concluir seu ciclo.");
            Assert.AreEqual("Minério de Ferro", _feed[0].DisplayName);
            Assert.AreEqual(2, _feed.QueuedCount);
            Assert.LessOrEqual(_feed.HoldLeft, LootFeedModel.QueuedHoldSeconds + 0.001f);

            // Avança até o kill 1 fazer fade-out completo e puxar o kill 2 da fila com fade-in.
            bool switchedToKill2 = false;
            for (int step = 0; step < 200; step++)
            {
                _feed.Tick(0.05f);
                if (_feed.BatchGeneration != gen1)
                {
                    switchedToKill2 = true;
                    break;
                }
            }

            Assert.IsTrue(switchedToKill2, "Kill 2 deve entrar automaticamente após o fade-out do kill 1.");
            int gen2 = _feed.BatchGeneration;
            Assert.AreEqual(1, _feed.QueuedCount);
            Assert.AreEqual(3, _feed.Count);
            Assert.AreEqual("Lâmina Rara", _feed[0].DisplayName);
            Assert.AreEqual(0f, _feed[0].FadeIn01, 0.001f, "Novo kill começa em fade-in do zero.");
            Assert.Greater(_feed[1].EnterDelay, 0f, "Linhas do novo kill entram escalonadas 1 por 1.");

            // Avança até o kill 2 sair e o kill 3 (último da fila) entrar.
            bool switchedToKill3 = false;
            for (int step = 0; step < 200; step++)
            {
                _feed.Tick(0.05f);
                if (_feed.BatchGeneration != gen2)
                {
                    switchedToKill3 = true;
                    break;
                }
            }

            Assert.IsTrue(switchedToKill3, "Kill 3 deve entrar após o fade-out do kill 2.");
            Assert.AreEqual(0, _feed.QueuedCount);
            Assert.AreEqual(2, _feed.Count);
            Assert.AreEqual("Orbe Épico", _feed[0].DisplayName);
            Assert.AreEqual(LootFeedModel.HoldSeconds, _feed.HoldLeft, 0.01f, "Último kill sem fila volta ao hold completo.");
        }

        [Test]
        public void FadeIn_RowsEnterOneByOneWithStaggerAndReachFullOpacity()
        {
            _batch.Add(Item("Pele", EquipmentRarityTier.Normal));
            _batch.Add(LootFeedFactory.Experience(80));
            _batch.Add(LootFeedFactory.Sovereigns(56));
            _feed.Push(_batch);

            Assert.AreEqual(0f, _feed[0].FadeIn01, 0.001f);
            Assert.AreEqual(0f, _feed[1].FadeIn01, 0.001f);
            Assert.AreEqual(0f, _feed[2].FadeIn01, 0.001f);
            Assert.AreEqual(0f, _feed[0].EnterDelay, 0.001f);
            Assert.AreEqual(LootFeedModel.EnterStaggerSeconds, _feed[1].EnterDelay, 0.001f);
            Assert.AreEqual(LootFeedModel.EnterStaggerSeconds * 2f, _feed[2].EnterDelay, 0.001f);

            _feed.Tick(LootFeedModel.EnterStaggerSeconds * 0.5f);
            Assert.Greater(_feed[0].FadeIn01, 0f, "Linha 0 inicia o fade-in imediatamente.");
            Assert.AreEqual(0f, _feed[1].FadeIn01, 0.001f, "Linha 1 ainda aguarda seu compasso de entrada.");
            Assert.AreEqual(0f, _feed[2].FadeIn01, 0.001f);

            _feed.Tick(LootFeedModel.EnterStaggerSeconds);
            Assert.Greater(_feed[1].FadeIn01, 0f, "Linha 1 entra em fade-in depois da linha 0.");
            Assert.AreEqual(0f, _feed[2].FadeIn01, 0.001f, "Linha 2 ainda aguarda.");

            _feed.Tick(LootFeedModel.FadeInSeconds + LootFeedModel.EnterStaggerSeconds * 3f);
            Assert.AreEqual(1f, _feed[0].EffectiveAlpha, 0.001f);
            Assert.AreEqual(1f, _feed[1].EffectiveAlpha, 0.001f);
            Assert.AreEqual(1f, _feed[2].EffectiveAlpha, 0.001f);
        }

        [Test]
        public void Timing_LongHold_ThenSlowCascadeFromTheTop()
        {
            // Mayke: "os itens do loot tão sumindo muito rápido" — antes 0,5 s visível + 0,2 s de fade.
            Assert.That(LootFeedModel.HoldSeconds, Is.InRange(12f, 15f), "fica ~12-15 s na tela");
            Assert.GreaterOrEqual(LootFeedModel.FadeSeconds, 1.2f, "fade lento");
            Assert.GreaterOrEqual(LootFeedModel.StaggerSeconds, 0.4f);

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
            Assert.IsTrue(_feed[0].IsFading, "No fim do hold a linha do topo começa o fade.");
            Assert.AreEqual(0f, _feed[0].Fade01, 0.001f, "O frame em que o fade começa ainda está opaco.");
            Assert.IsFalse(_feed[1].IsFading);

            _feed.Tick(LootFeedModel.StaggerSeconds);
            Assert.AreEqual(5, _feed.Count, "Fade lento: a do topo ainda está saindo quando a próxima começa.");
            Assert.IsTrue(_feed[1].IsFading, "A próxima entra em fade no compasso do stagger.");
            Assert.Greater(_feed[0].Fade01, 0.2f);
            Assert.Less(_feed[0].Fade01, 1f);
            Assert.IsFalse(_feed[2].IsFading);

            // Some tudo depois de stagger×(n-1) + fade
            float rest = LootFeedModel.StaggerSeconds * 3f + LootFeedModel.FadeSeconds + 0.05f;
            for (float t = 0f; t < rest; t += 0.05f) _feed.Tick(0.05f);
            Assert.AreEqual(0, _feed.Count);
            Assert.AreEqual(LootFeedModel.Phase.Idle, _feed.CurrentPhase);
        }

        [Test]
        public void Timing_HoverHoldFreezesAndRestoresOpacity_ThenResumesWithGrace()
        {
            _batch.Add(Item("A", EquipmentRarityTier.Rare));
            _batch.Add(Item("B", EquipmentRarityTier.Normal));
            _feed.Push(_batch);
            _feed.Tick(LootFeedModel.HoldSeconds + LootFeedModel.StaggerSeconds * 0.5f);
            Assert.AreEqual(LootFeedModel.Phase.Dismissing, _feed.CurrentPhase);
            Assert.IsTrue(_feed[0].IsFading);

            _feed.SetHoverHold(true);
            Assert.IsFalse(_feed[0].IsFading, "Mouse em cima: quem estava saindo volta opaco.");
            Assert.AreEqual(0f, _feed[0].Fade01, 0.001f);
            _feed.Tick(120f);
            Assert.AreEqual(2, _feed.Count, "Com o mouse em cima nada sai, nem depois de 2 min.");

            _feed.SetHoverHold(false);
            Assert.AreEqual(LootFeedModel.Phase.Holding, _feed.CurrentPhase);
            Assert.GreaterOrEqual(_feed.HoldLeft, LootFeedModel.ResumeHoldSeconds - 0.001f);
            _feed.Tick(LootFeedModel.ResumeHoldSeconds - 0.1f);
            Assert.IsFalse(_feed[0].IsFading, "Ainda segura alguns segundos depois de tirar o mouse.");
        }

        [Test]
        public void Queue_HoverHoldPausesCurrentKillAndPreservesQueuedKills()
        {
            _feed.Push(new List<LootFeedEntry> { Item("Kill A", EquipmentRarityTier.Normal), LootFeedFactory.Experience(10) });
            _feed.Push(new List<LootFeedEntry> { Item("Kill B", EquipmentRarityTier.Rare) });
            Assert.AreEqual(1, _feed.QueuedCount);

            _feed.SetHoverHold(true);
            _feed.Tick(60f);
            Assert.AreEqual("Kill A", _feed[0].DisplayName, "Hover segura o kill atual sem avançar a fila.");
            Assert.AreEqual(1, _feed.QueuedCount);

            // Novo kill chegando durante o hover também entra na fila sem se perder.
            _feed.Push(new List<LootFeedEntry> { Item("Kill C", EquipmentRarityTier.Epic) });
            Assert.AreEqual("Kill A", _feed[0].DisplayName);
            Assert.AreEqual(2, _feed.QueuedCount);

            _feed.SetHoverHold(false);
            Assert.GreaterOrEqual(_feed.HoldLeft, LootFeedModel.ResumeHoldSeconds - 0.001f);

            int genA = _feed.BatchGeneration;
            for (int i = 0; i < 200 && _feed.BatchGeneration == genA; i++) _feed.Tick(0.05f);
            Assert.AreEqual("Kill B", _feed[0].DisplayName, "Ao sair do hover, Kill B entra na ordem FIFO.");
            Assert.AreEqual(1, _feed.QueuedCount);

            int genB = _feed.BatchGeneration;
            for (int i = 0; i < 200 && _feed.BatchGeneration == genB; i++) _feed.Tick(0.05f);
            Assert.AreEqual("Kill C", _feed[0].DisplayName, "Depois de Kill B, Kill C entra em seguida.");
            Assert.AreEqual(0, _feed.QueuedCount);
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
        public void Layout_RightRail_DoesNotOverlapHudAt1080p768pAnd1440p()
        {
            AssertLayoutFree(1920f, 1080f, inventoryOpen: false);
            AssertLayoutFree(1366f, 768f, inventoryOpen: false);
            AssertLayoutFree(2560f, 1440f, inventoryOpen: false);
            AssertLayoutFree(1920f, 1080f, inventoryOpen: true);
            AssertLayoutFree(2560f, 1440f, inventoryOpen: true);
            AssertLayoutFree(2560f, 1080f, inventoryOpen: true);
        }

        private static void AssertLayoutFree(float screenW, float screenH, bool inventoryOpen)
        {
            var probe = LootFeedLayout.Compute(screenW, screenH);
            float inset = inventoryOpen ? InventorySidebarLayout.Compute(probe.LogicalWidth, probe.LogicalHeight).RightInset : 0f;
            var place = LootFeedLayout.Compute(screenW, screenH, inset);
            var feed = LootFeedLayout.ToRect(place);
            float lw = place.LogicalWidth, lh = place.LogicalHeight;
            string at = $" em {screenW}x{screenH} (inventário {(inventoryOpen ? "aberto" : "fechado")})";

            if (inventoryOpen)
                Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.InventorySidebarRect(lw, lh)), "Feed encosta na sidebar" + at);
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.SkillBarRect(lw)), "Feed encosta na skill bar" + at);
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.RailMinimapRect(lw, lh, inset)), "Feed encosta no minimapa" + at);
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.RailDockRect(lw, lh, inset)), "Feed encosta no dock de itens" + at);
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.RailTopToggleRect(lw, lh, inset)), "Feed encosta no toggle de Atalhos" + at);
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.PartyRect(lh)), "Feed encosta na party" + at);
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.ChestModalRect(lw, lh)), "Feed encosta no modal do baú" + at);
            if (inventoryOpen)
            {
                // Inventário aberto: o feed pausa e some (não invade o modal do baú nem a skill bar).
                Assert.AreEqual(0, place.Rows, "Feed pausado com o inventário aberto" + at);
                Assert.AreEqual(0f, feed.Width, 0.01f);
                return;
            }
            Assert.AreEqual(LootFeedLayout.Width, feed.Width, 0.01f);
            Assert.Greater(feed.Left, lw * 0.6f, "O feed fica no trilho direito" + at);
            Assert.AreEqual(lw - LootFeedLayout.RightMargin - inset, feed.Right, 0.01f, "Encostado na margem direita (16 px)" + at);
            Assert.That(place.Rows, Is.InRange(3, (int)LootFeedLayout.MaxRows));
        }

        [Test]
        public void Layout_AionScene_FeedStartsUnderQuestTracker()
        {
            float top = 480f, reserve = HudConsumableQuickBar.BottomMargin + HudConsumableQuickBar.ColumnHeight + 16f;
            var place = LootFeedLayout.Compute(1920f, 1080f, 0f, top, reserve);
            var feed = LootFeedLayout.ToRect(place);
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.QuestTrackerRect(place.LogicalWidth, place.LogicalHeight, 0f)));
            Assert.IsFalse(LootFeedLayout.Intersects(feed, LootFeedLayout.MinimapRect(place.LogicalWidth, place.LogicalHeight, 0f)));
            Assert.GreaterOrEqual(feed.Bottom, reserve - 0.01f, "Acima da coluna de consumíveis");
        }

        [Test]
        public void Frames_ReuseLoginBarAndLootSlotArt_ByRarity()
        {
            Assert.AreEqual("input_login_field_bar", OrnateUiFrames.SlimRowArtName);
            Assert.AreEqual("Textures/UI/Login/input_login_field_bar", OrnateUiFrames.SlimRowResourcePath);
            Assert.AreEqual("pd-ornate-row", OrnateUiFrames.SlimRowUssClass);
            Assert.AreEqual("pd-ornate-item-slot", OrnateUiFrames.ItemSlotUssClass);
            Assert.AreEqual(44f, OrnateUiFrames.SlimRowHeight, 0.01f, "Mesma altura da barra do login.");
            // (o feed de loot agora usa linhas chanfradas sob medida; a arte da barra do login segue nos 300 px nominais)
            const float slimNominalWidth = 300f;
            float gemInset = OrnateUiFrames.SlimRowGemInset(slimNominalWidth);
            Assert.AreEqual(30f, OrnateUiFrames.SlimRowPadRight, 0.01f);
            Assert.AreEqual(30f, OrnateUiFrames.SlimRowPadLeft, 0.01f);
            Assert.GreaterOrEqual(OrnateUiFrames.SlimRowPadRight, gemInset + OrnateUiFrames.SlimRowGemClearance - 0.5f,
                "O xN / +valor precisa passar da gema direita com ~8 px de folga.");
            Assert.GreaterOrEqual(OrnateUiFrames.SlimRowPadLeft, gemInset + OrnateUiFrames.SlimRowGemClearance - 0.5f,
                "O slot não pode encostar na gema esquerda.");
            Assert.AreEqual(gemInset + 8f, OrnateUiFrames.SlimRowPaddingForWidth(slimNominalWidth), 0.05f);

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
        [Test]
        public void Rows_SizedToContent_LongNamesWrapToTwoLines_NeverEllipsis()
        {
            Assert.AreEqual(480f, LootFeedLayout.MaxRowWidth, 0.01f, "largura máxima ~480 px");
            foreach (float pad in new[] { LootFeedLayout.RowPadLeft, LootFeedLayout.RowPadRight, LootFeedLayout.RowPadY, LootFeedLayout.SlotGap, LootFeedLayout.AmountGap })
                Assert.That(pad == 8f || pad == 12f || pad == 16f, "padding na escala 8/12/16");
            float x1 = LootFeedLayout.EstimateTextWidth("x1", LootFeedLayout.AmountFontSize);
            Assert.AreEqual(1, LootFeedLayout.NameLines("Poção de Vida", x1));
            Assert.AreEqual(1, LootFeedLayout.NameLines("Mochila Médica Nível 2", x1), "cabe inteiro numa linha de até 480 px");
            Assert.AreEqual(2, LootFeedLayout.NameLines("Mochila Médica Nível 2 (50 espaços) de Couro Reforçado do Koor", x1));
            Assert.AreEqual(LootFeedLayout.RowHeight, LootFeedLayout.RowHeightForLines(1), 0.01f);
            Assert.Greater(LootFeedLayout.RowHeightForLines(2), LootFeedLayout.RowHeight, "2 linhas: a linha cresce");
            Assert.LessOrEqual(LootFeedLayout.RowPadLeft + LootFeedLayout.SlotSize + LootFeedLayout.SlotGap + LootFeedLayout.NameMaxWidth(x1)
                + LootFeedLayout.AmountGap + x1 + LootFeedLayout.RowPadRight, LootFeedLayout.MaxRowWidth + 0.01f);

            var ov = LootFeedOverlay.Ensure();
            try
            {
                LootFeedOverlay.ResetForTests();
                ov.SetCollapsed(false);
                var longName = "Mochila Médica Nível 2 (50 espaços) de Couro Reforçado do Koor";
                var e = LootFeedFactory.FromItem("eq_backpack_t2", 1, EquipmentRarityTier.Epic);
                e.DisplayName = longName;
                LootFeedOverlay.Present(new List<LootFeedEntry> { e, LootFeedFactory.Experience(80) });
                var row = ov.RowRootAt(0);
                var name = ov.RowNameAt(0);
                Assert.IsNotNull(row);
                Assert.AreEqual(longName, name.text, "nome inteiro, sem cortar");
                Assert.AreEqual(WhiteSpace.Normal, name.style.whiteSpace.value, "quebra em 2 linhas");
                Assert.AreNotEqual(TextOverflow.Ellipsis, name.style.textOverflow.value, "nunca reticências");
                Assert.AreEqual(LootFeedLayout.MaxRowWidth, row.style.maxWidth.value.value, 0.01f);
                Assert.AreEqual(StyleKeyword.Auto, row.style.left.keyword, "largura sob medida, ancorada à direita");
                Assert.Greater(ov.RowEstimatedHeightAt(0), LootFeedLayout.RowHeight, "nome longo: linha mais alta");
                Assert.AreEqual(LootFeedLayout.RowHeight, ov.RowEstimatedHeightAt(1), 0.01f);
                Assert.IsNotNull(row.Q<LootFeedOverlay.ChamferRowGraphic>(), "fundo chanfrado com glow da raridade");
            }
            finally
            {
                LootFeedOverlay.ResetForTests();
                Object.DestroyImmediate(ov.gameObject);
            }
        }

        [Test]
        public void ChamferClip_KeepsSweepInsideTheBevel()
        {
            var poly = new List<Vector2>(); var outp = new List<Vector2>(); var tmp = new List<Vector2>();
            LootFeedOverlay.ChamferRowGraphic.ChamferPoly(poly, 200f, 50f, 8f, 0f);
            var band = new List<Vector2> { new Vector2(-20, 0), new Vector2(20, 0), new Vector2(10, 50), new Vector2(-30, 50) };
            LootFeedOverlay.ChamferRowGraphic.Clip(band, poly, outp, tmp);
            Assert.GreaterOrEqual(outp.Count, 3);
            foreach (var p in outp)
            {
                Assert.GreaterOrEqual(p.x, -0.01f);
                Assert.GreaterOrEqual(p.x + p.y, 8f - 0.05f, "nada no triângulo do chanfro superior-esquerdo");
                Assert.GreaterOrEqual(p.x + (50f - p.y), 8f - 0.05f, "nem no inferior-esquerdo");
            }
        }
    }
}
