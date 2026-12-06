using System;
using PlanetDiscover.Presentation.Input;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Ponte entre a barra de habilidades (HUD) e o combate: o clique num slot dispara exatamente o mesmo
    /// caminho da tecla de atalho (KharDunWorldCombatController.TryCastHotbarSlot → TryUseSlot).
    /// O combate registra o executor ao ligar a cena e remove ao desligar.
    /// </summary>
    public static class SkillHotbarInput
    {
        public static readonly GameInputAction[] SlotActions =
        {
            GameInputAction.Skill1, GameInputAction.Skill2, GameInputAction.Skill3, GameInputAction.Skill4,
            GameInputAction.Skill5, GameInputAction.Skill6, GameInputAction.Skill7, GameInputAction.Skill8
        };

        private static Func<int, bool> _caster;

        public static bool HasCaster => _caster != null;

        public static void Register(Func<int, bool> caster) => _caster = caster;

        public static void Unregister(Func<int, bool> caster)
        {
            if (_caster == caster) _caster = null;
        }

        /// <summary>Lança o slot 0..7 como se a hotkey tivesse sido apertada. false = ninguém ouviu / bloqueado.</summary>
        public static bool TryCast(int slotIndex) => _caster != null && _caster(slotIndex);

        public static void ResetForTests() => _caster = null;

        /// <summary>Linha de hotkey do slot (1..8) para tooltips e rótulos.</summary>
        public static string KeyLabel(int slotIndex) => (slotIndex + 1).ToString();

        public static GameInputAction ActionForSlot(int slotIndex) =>
            slotIndex >= 0 && slotIndex < SlotActions.Length ? SlotActions[slotIndex] : GameInputAction.Skill1;

        /// <summary>Slot 0..7 se uma tecla 1–8 foi apertada neste frame; senão -1. Só a primeira tecla conta.</summary>
        public static int TryReadPressedSlot()
        {
            for (int i = 0; i < SlotActions.Length; i++)
            {
                if (GameInputBindings.WasPressed(SlotActions[i])) return i;
            }
            return -1;
        }
    }
}
