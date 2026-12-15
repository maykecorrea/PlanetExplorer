using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat.FFXI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// HP mostrado na UI da Arena 360°: o motor tira o HP no início do golpe básico de ciclo cheio, mas barras e
    /// números só caem no quadro do impacto do clip. Guarda o dano "a caminho" por alvo até o impacto.
    /// </summary>
    public static class ArenaHpDisplay
    {
        private static readonly Dictionary<string, int> Pending = new Dictionary<string, int>();

        public static void AddPending(string unitId, int amount)
        {
            if (string.IsNullOrEmpty(unitId) || amount <= 0) return;
            Pending.TryGetValue(unitId, out var cur);
            Pending[unitId] = cur + amount;
        }

        public static void ReleasePending(string unitId, int amount)
        {
            if (string.IsNullOrEmpty(unitId) || amount <= 0) return;
            if (!Pending.TryGetValue(unitId, out var cur)) return;
            cur -= amount;
            if (cur <= 0) Pending.Remove(unitId); else Pending[unitId] = cur;
        }

        /// <summary>Fim de luta / nova arena: nada de dano segurado passa para a próxima.</summary>
        public static void Clear() => Pending.Clear();

        /// <summary>Vivo para a UI/visual: o motor já matou, mas o golpe ainda não conectou (morte sai no impacto).</summary>
        public static bool IsDisplayedAlive(FFXICombatant c) =>
            c != null && (c.IsAlive || PendingOf(c.UnitId) > 0);

        public static int PendingOf(string unitId) =>
            !string.IsNullOrEmpty(unitId) && Pending.TryGetValue(unitId, out var v) ? v : 0;

        /// <summary>HP a exibir: HP do motor + dano ainda não "conectado" na animação (limitado ao máximo).</summary>
        public static int Displayed(FFXICombatant c)
        {
            if (c == null) return 0;
            return Math.Max(0, Math.Min(c.MaxHp, c.CurrentHp + PendingOf(c.UnitId)));
        }
    }
}
