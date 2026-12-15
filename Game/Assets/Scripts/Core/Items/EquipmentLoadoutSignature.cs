using System;
using System.Text;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Regra pura (sem UnityEngine): "assinatura" do que uma unidade tem equipado em todos os slots de aparência.
    /// A apresentação 3D (arma na mão, armadura, escudo) guarda a assinatura que desenhou e re-sincroniza o modelo SEMPRE que ela
    /// diferir da real — qualquer caminho que mude o equipamento (equipar/desequipar/trocar, troca de set, rewind da morte que
    /// restaura o save do checkpoint) passa a refletir no personagem, sem depender de cada tela lembrar de avisar.
    /// </summary>
    public static class EquipmentLoadoutSignature
    {
        /// <summary>Assinatura estável: um trecho "slot=itemId" por slot de equipamento (vazio = "-"). Unidade nula = "".</summary>
        public static string Compute(CombatUnitState unit)
        {
            if (unit == null) return string.Empty;
            var slots = EquipmentManager.CharacterArmorAndAccessorySlots;
            var sb = new StringBuilder(slots.Length * 22);
            for (int i = 0; i < slots.Length; i++)
            {
                string id = EquipmentManager.GetEquippedItemId(unit, slots[i]);
                sb.Append((int)slots[i]).Append('=').Append(string.IsNullOrEmpty(id) ? "-" : id).Append(';');
            }
            return sb.ToString();
        }

        /// <summary>true = o 3D mostra algo diferente do equipamento real e precisa ser refeito.</summary>
        public static bool NeedsVisualResync(string shownSignature, CombatUnitState currentUnit)
            => !string.Equals(shownSignature ?? string.Empty, Compute(currentUnit), StringComparison.Ordinal);
    }
}
