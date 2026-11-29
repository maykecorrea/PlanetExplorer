using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation.Input
{
    /// <summary>
    /// Liga os rótulos do tutorial (Core.Story) ao serviço de atalhos rebindáveis:
    /// <c>TutorialKeyLabels.Resolver = a =&gt; GameInputBindings.KeycapOf((GameInputAction)(int)a);</c>
    /// As ações só de exibição (&gt;= 100: mouse / controle) não existem em GameInputAction e caem no padrão.
    /// </summary>
    public static class TutorialKeyLabelsBridge
    {
        private static bool _hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Install()
        {
            TutorialKeyLabels.Resolver = a => TutorialKeyLabels.IsRebindable(a)
                ? GameInputBindings.KeycapOf((GameInputAction)(int)a)
                : null;
            if (_hooked) return;
            GameInputBindings.Changed += TutorialKeyLabels.RaiseChanged;
            _hooked = true;
        }
    }
}
