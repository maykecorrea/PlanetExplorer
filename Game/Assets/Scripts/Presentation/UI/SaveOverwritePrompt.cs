namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Confirmação ao salvar em um slot já ocupado: "Sobrescrever Slot N?".
    /// Slot vazio grava direto (sem perguntar). Pura e testável.
    /// ESC cancela só este diálogo (não fecha o painel); Enter confirma.
    /// </summary>
    public sealed class SaveOverwritePrompt
    {
        public bool IsOpen { get; private set; }
        public int SlotIndex { get; private set; }

        public static bool RequiresConfirmation(bool slotExists) => slotExists;

        public void Ask(int slotIndex)
        {
            IsOpen = true;
            SlotIndex = slotIndex;
        }

        /// <summary>Fecha o diálogo e devolve o slot. False se o diálogo não estava aberto.</summary>
        public bool TryConfirm(out int slotIndex)
        {
            slotIndex = SlotIndex;
            if (!IsOpen) return false;
            IsOpen = false;
            return true;
        }

        /// <summary>Fecha o diálogo sem gravar. O painel de 4 slots continua aberto.</summary>
        public void Cancel()
        {
            IsOpen = false;
        }
    }
}
