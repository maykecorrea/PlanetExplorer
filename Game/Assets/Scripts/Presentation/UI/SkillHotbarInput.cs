using System;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Ponte entre a barra de habilidades (HUD) e o combate: o clique num slot dispara exatamente o mesmo
    /// caminho da tecla de atalho (KharDunWorldCombatController.TryCastHotbarSlot → TryUseSlot).
    /// O combate registra o executor ao ligar a cena e remove ao desligar.
    /// </summary>
    public static class SkillHotbarInput
    {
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
    }
}
