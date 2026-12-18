using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Estado global do modo ATAQUE AUTOMÁTICO (botão da espada cósmica no trilho direito do HUD).
    /// Persistido em PlayerPrefs; sobrevive à troca de líder do grupo e à morte (o novo líder mantém o toggle).
    /// </summary>
    public static class AutoAttackToggleState
    {
        private static int _cached = -1;

        public static bool Enabled
        {
            get
            {
                if (_cached < 0) _cached = PlayerPrefs.GetInt(AutoAttackToggleRules.PrefKey, 0);
                return _cached == 1;
            }
            set
            {
                if (_cached < 0) _cached = PlayerPrefs.GetInt(AutoAttackToggleRules.PrefKey, 0);
                int v = value ? 1 : 0;
                if (_cached == v) return;
                _cached = v;
                PlayerPrefs.SetInt(AutoAttackToggleRules.PrefKey, v);
                PlayerPrefs.Save();
                Changed?.Invoke(value);
            }
        }

        public static event System.Action<bool> Changed;

        public static bool Toggle()
        {
            Enabled = !Enabled;
            return Enabled;
        }

        /// <summary>
        /// Reinicia o cache em memória para testes EditMode isolados (recarrega na próxima leitura).
        /// </summary>
        public static void ResetCacheForTests()
        {
            _cached = -1;
        }
    }
}
