using System;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Slot selecionado no painel de saves (pura, testável): setas movem, Enter/F salva no selecionado.</summary>
    public sealed class SaveSlotSelection
    {
        public int Count { get; private set; }
        public int Index { get; private set; }

        public SaveSlotSelection(int count = 4)
        {
            Count = Math.Max(1, count);
        }

        /// <summary>Move com limite nas pontas (sem dar a volta: evita sobrescrever o slot errado sem querer).</summary>
        public void Move(int delta)
        {
            Index = Math.Max(0, Math.Min(Count - 1, Index + delta));
        }

        public void Select(int index)
        {
            Index = Math.Max(0, Math.Min(Count - 1, index));
        }

        /// <summary>Padrão ao abrir: o 1º slot vazio (não sobrescreve nada por engano); se todos têm save, o 1º.</summary>
        public void PickDefault(bool[] exists)
        {
            Count = exists != null && exists.Length > 0 ? exists.Length : Count;
            Index = 0;
            if (exists == null) return;
            for (int i = 0; i < exists.Length; i++)
            {
                if (!exists[i]) { Index = i; return; }
            }
        }
    }
}
