using NUnit.Framework;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Painel de 4 slots: seleção por teclado e EventSystem garantido (sem ele nenhum botão uGUI recebe clique).</summary>
    public class HudSaveSlotsInputTests
    {
        [Test]
        public void Selection_DefaultsToFirstEmptySlot_OrFirstWhenAllFull()
        {
            var sel = new SaveSlotSelection(4);
            sel.PickDefault(new[] { true, false, false, true });
            Assert.AreEqual(1, sel.Index, "1º vazio: não sobrescreve nada por engano.");
            sel.PickDefault(new[] { true, true, true, true });
            Assert.AreEqual(0, sel.Index);
            sel.PickDefault(new[] { false, false, false, false });
            Assert.AreEqual(0, sel.Index);
            sel.PickDefault(null);
            Assert.AreEqual(0, sel.Index);
        }

        [Test]
        public void Selection_MovesAndClampsAtTheEdges_NoWrap()
        {
            var sel = new SaveSlotSelection(4);
            sel.Move(-1);
            Assert.AreEqual(0, sel.Index);
            sel.Move(1); sel.Move(1); sel.Move(1);
            Assert.AreEqual(3, sel.Index);
            sel.Move(1);
            Assert.AreEqual(3, sel.Index, "Sem dar a volta.");
            sel.Select(2);
            Assert.AreEqual(2, sel.Index);
            sel.Select(99);
            Assert.AreEqual(3, sel.Index);
            sel.Select(-5);
            Assert.AreEqual(0, sel.Index);
        }

        [Test]
        public void Selection_CountIsNeverZero()
        {
            var sel = new SaveSlotSelection(0);
            Assert.AreEqual(1, sel.Count);
            sel.Move(5);
            Assert.AreEqual(0, sel.Index);
        }

        [Test]
        public void EnsureEventSystem_CreatesOneWithInputSystemModule_AndIsIdempotent()
        {
            bool existedBefore = GameObject.Find("EventSystem") != null;
            GameObject created = null;
            try
            {
                var a = UguiEventSystemBootstrap.Ensure();
                var b = UguiEventSystemBootstrap.Ensure();
                Assert.IsNotNull(a);
                Assert.AreSame(a, b, "Chamar de novo não cria outro EventSystem.");
                Assert.IsNotNull(a.GetComponent("EventSystem"));
                Assert.IsNotNull(a.GetComponent("InputSystemUIInputModule"), "Módulo do Input System (o projeto só usa o Input System novo).");
                int countAfterFirst = UguiEventSystemBootstrap.CountAll();
                Assert.GreaterOrEqual(countAfterFirst, 1);
                UguiEventSystemBootstrap.Ensure();
                Assert.AreEqual(countAfterFirst, UguiEventSystemBootstrap.CountAll(), "Chamar de novo não aumenta o número de EventSystems.");
                if (!existedBefore) created = a;
            }
            finally
            {
                if (created != null) Object.DestroyImmediate(created);
            }
        }

        [Test]
        public void EnsureEventSystem_ReusesInactiveExisting_AndDoesNotCreateASecond()
        {
            bool existedBefore = UguiEventSystemBootstrap.CountAll() > 0;
            GameObject created = null;
            try
            {
                var a = UguiEventSystemBootstrap.Ensure();
                if (!existedBefore) created = a;
                int count = UguiEventSystemBootstrap.CountAll();
                a.SetActive(false); // simula um EventSystem desligado na cena
                var b = UguiEventSystemBootstrap.Ensure();
                Assert.AreSame(a, b, "Reaproveita o EventSystem inativo em vez de criar outro.");
                Assert.IsTrue(a.activeSelf, "O EventSystem reaproveitado é religado.");
                Assert.AreEqual(count, UguiEventSystemBootstrap.CountAll(), "Continua havendo um só.");
            }
            finally
            {
                if (created != null) Object.DestroyImmediate(created);
            }
        }

        [Test]
        public void Overwrite_OnlyOccupiedSlotsNeedConfirmation()
        {
            Assert.IsFalse(SaveOverwritePrompt.RequiresConfirmation(false), "Slot vazio grava direto.");
            Assert.IsTrue(SaveOverwritePrompt.RequiresConfirmation(true), "Slot ocupado pede confirmação.");
        }

        [Test]
        public void Overwrite_ConfirmCommitsOnce_CancelDoesNot()
        {
            var p = new SaveOverwritePrompt();
            Assert.IsFalse(p.IsOpen);
            Assert.IsFalse(p.TryConfirm(out int none));
            Assert.AreEqual(0, none);

            p.Ask(2);
            Assert.IsTrue(p.IsOpen);
            Assert.AreEqual(2, p.SlotIndex);
            Assert.IsTrue(p.TryConfirm(out int slot));
            Assert.AreEqual(2, slot);
            Assert.IsFalse(p.IsOpen, "Depois de confirmar o diálogo fecha.");
            Assert.IsFalse(p.TryConfirm(out _), "Confirmar de novo não grava outra vez.");
        }

        [Test]
        public void Overwrite_CancelClosesPrompt_WithoutConfirming_AndPanelWouldStayOpen()
        {
            var p = new SaveOverwritePrompt();
            p.Ask(3);
            p.Cancel();
            Assert.IsFalse(p.IsOpen);
            Assert.IsFalse(p.TryConfirm(out int slot), "ESC cancela só a confirmação, não grava.");
            Assert.AreEqual(3, slot, "O índice permanece no último slot perguntado (o painel não é este objeto).");
        }

        [Test]
        public void Overwrite_AskReplacesPreviousPendingSlot()
        {
            var p = new SaveOverwritePrompt();
            p.Ask(1);
            p.Ask(4);
            Assert.AreEqual(4, p.SlotIndex);
            Assert.IsTrue(p.TryConfirm(out int slot));
            Assert.AreEqual(4, slot);
        }

        [Test]
        public void Formatter_HumanizesInternalCheckpointTokens_AndIsoTimestamps()
        {
            string loc = SaveSlotTextFormatter.FormatLocation("CenarioA_CrateraDaNave · Socket_Checkpoint_B");
            Assert.IsTrue(loc.Contains("Cratera da Nave"), "Cenário A deve virar título legível: " + loc);
            Assert.IsTrue(loc.Contains("Checkpoint Sul"), "Socket_Checkpoint_B deve virar Checkpoint Sul: " + loc);
            Assert.IsFalse(loc.Contains("Socket_"), "Não pode vazar prefixo técnico Socket_: " + loc);
            Assert.IsFalse(loc.Contains("CenarioA_"), "Não pode vazar prefixo técnico CenarioA_: " + loc);

            string tsUtc = SaveSlotTextFormatter.FormatTimestamp("2026-12-11T11:42:20Z", convertToLocalTime: false);
            Assert.AreEqual("11/12/2026  ·  11:42", tsUtc, "Timestamp ISO deve virar data/hora limpa.");

            Assert.AreEqual("I", SaveSlotTextFormatter.ToRoman(1));
            Assert.AreEqual("IV", SaveSlotTextFormatter.ToRoman(4));
            Assert.AreEqual("SLOT 03", SaveSlotTextFormatter.FormatSlotCode(3));

            string status = SaveSlotTextFormatter.FormatStatusMessage("Slot 1 carregado (CenarioA_CrateraDaNave · Socket_Checkpoint_B).");
            Assert.IsFalse(status.Contains("Socket_Checkpoint_B"), "Status também deve sanitizar tokens técnicos: " + status);
        }

        [Test]
        public void Formatter_FormatSaveSourceTag_CoversManualAutoAndBossSlots()
        {
            Assert.AreEqual("SLOT 01", SaveSlotTextFormatter.FormatSaveSourceTag("save_slot_1", 1));
            Assert.AreEqual("SLOT 04", SaveSlotTextFormatter.FormatSaveSourceTag("save_slot_4", 4));
            Assert.AreEqual("AUTO-SAVE", SaveSlotTextFormatter.FormatSaveSourceTag("cp_abc123", 0));
            Assert.AreEqual("AUTO-SAVE", SaveSlotTextFormatter.FormatSaveSourceTag("checkpoint_slot_1", 0));
            Assert.AreEqual("BOSS", SaveSlotTextFormatter.FormatSaveSourceTag("boss_autocheckpoint", 0));
            Assert.AreEqual("SAVE", SaveSlotTextFormatter.FormatSaveSourceTag("custom_backup", 0));
        }

        [Test]
        public void SaveSlotsModal_AaaAssetsAndSortingOrder_AreValid()
        {
            Assert.Less(SaveSlotsModalPanel.ModalSortingOrder, CheckpointBannerUI.OverlaySortingOrder,
                "Modal de saves deve ficar abaixo do CheckpointBannerUI.");
            Assert.IsNotNull(Resources.Load<UnityEngine.UIElements.StyleSheet>(SaveSlotsModalPanel.StyleSheetResource),
                "SaveSlotsModal.uss deve existir em Resources/UI/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveSlotsModalPanel.BackdropArtResource), "Fundo do cofre ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveSlotsModalPanel.ModalFrameArtResource), "Moldura do modal ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveSlotsModalPanel.ConfirmFrameArtResource), "Moldura de confirmação ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveSlotsModalPanel.CardSelectedFrameArtResource), "Moldura do cartão selecionado ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveSlotsModalPanel.CardIdleFrameArtResource), "Moldura do cartão idle ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveSlotsModalPanel.PortraitMedallionArtResource), "Medalhão de retrato ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveSlotsModalPanel.ChronicleEmblemArtResource), "Emblema astrolábio ausente.");
        }

        [Test]
        public void SaveLoadAlertModal_AaaAssets_SortingOrder_AndPayloads_AreValid()
        {
            Assert.Greater(SaveLoadAlertModal.ModalSortingOrder, CheckpointBannerUI.OverlaySortingOrder,
                "Modal Alert AAA de Save/Load deve ficar acima do CheckpointBannerUI e do SaveSlotsModalPanel.");
            Assert.IsNotNull(Resources.Load<UnityEngine.UIElements.StyleSheet>(SaveLoadAlertModal.StyleSheetResource),
                "SaveLoadAlertModal.uss deve existir em Resources/UI/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveLoadAlertModal.SuccessFrameArtResource), "Moldura AAA de sucesso ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveLoadAlertModal.ErrorFrameArtResource), "Moldura AAA de erro ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveLoadAlertModal.SuccessCrestArtResource), "Brasão AAA de sucesso ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveLoadAlertModal.ErrorCrestArtResource), "Brasão AAA de erro ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveLoadAlertModal.SuccessAuraArtResource), "Nebulosa volumétrica AAA de sucesso ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveLoadAlertModal.ErrorAuraArtResource), "Nebulosa volumétrica AAA de erro ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveLoadAlertModal.ParticleOrbArtResource), "Sprite AAA de partícula bokeh/brasa ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveLoadAlertModal.ParticleStarArtResource), "Sprite AAA de partícula estrela 4 pontas ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SaveLoadAlertModal.ParticleStreakArtResource), "Sprite AAA de partícula faísca-cometa ausente.");

            var summary = new PlanetDiscover.Backend.SaveSlotSummary
            {
                SlotIndex = 2,
                Exists = true,
                HeroName = "Aelira",
                HeroLevel = 6,
                LocationLabel = "CenarioA_CrateraDaNave · Socket_Checkpoint_B",
                SavedAtIso = "2026-12-11T11:42:20Z"
            };

            var saveOk = SaveLoadAlertModal.BuildPayload(SaveLoadOperation.Save, true, 2, "Slot 2 salvo (CenarioA_CrateraDaNave · Socket_Checkpoint_B).", summary, null, portugueseOverride: true);
            Assert.IsTrue(saveOk.Success);
            Assert.AreEqual("JOGO SALVO COM SUCESSO!", saveOk.Title);
            Assert.IsTrue(saveOk.HeroLine.Contains("Aelira") && saveOk.HeroLine.Contains("6"));
            Assert.IsFalse(saveOk.DetailLine.Contains("Socket_Checkpoint_B"), "Detalhes devem sanitizar tokens técnicos.");
            Assert.IsFalse(saveOk.Message.Contains("CenarioA_"), "Mensagem deve sanitizar tokens técnicos.");

            var loadOk = SaveLoadAlertModal.BuildPayload(SaveLoadOperation.Load, true, 2, "Slot 2 carregado (Nave-Mãe (Sala de Máquinas)).", summary, null, portugueseOverride: true);
            Assert.IsTrue(loadOk.Success);
            Assert.AreEqual("JOGO CARREGADO COM SUCESSO!", loadOk.Title);

            var saveErr = SaveLoadAlertModal.BuildPayload(SaveLoadOperation.Save, false, 3, "Disco cheio.", null, null, portugueseOverride: true);
            Assert.IsFalse(saveErr.Success);
            Assert.AreEqual("NÃO FOI POSSÍVEL SALVAR", saveErr.Title);
            Assert.IsTrue(saveErr.Message.Contains("Disco cheio"));

            var loadErr = SaveLoadAlertModal.BuildPayload(SaveLoadOperation.Load, false, 4, "Slot 4 vazio.", null, null, portugueseOverride: false);
            Assert.IsFalse(loadErr.Success);
            Assert.AreEqual("FAILED TO LOAD GAME", loadErr.Title);
        }

        [Test]
        public void CampaignCheckpointSlot_IsSyncableAndMarkedAutoCheckpoint()
        {
            string cpSlot = PlanetDiscover.Backend.LocalJsonSaveRepository.GetCampaignCheckpointSlotName("CampAlpha_2026");
            Assert.IsTrue(cpSlot.StartsWith("cp_"));
            Assert.IsTrue(PlanetDiscover.Backend.VpsSaveSync.IsSyncableSlot(cpSlot), "Auto-checkpoint isolado cp_* deve sincronizar na VPS.");
            Assert.IsTrue(PlanetDiscover.Backend.VpsSaveSync.IsAutoCheckpointSlot(cpSlot));
            Assert.IsFalse(PlanetDiscover.Backend.VpsSaveSync.IsAutoCheckpointSlot("save_slot_1"), "Save manual não é auto-checkpoint.");
        }
    }
}
