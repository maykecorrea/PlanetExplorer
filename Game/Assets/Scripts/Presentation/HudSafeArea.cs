using System;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Recuo do HUD quando um painel de borda (inventário na lateral direita) está aberto,
    /// para o minimapa, o rastreador de missão e o medidor de DPS não ficarem por baixo.
    /// </summary>
    public static class HudSafeArea
    {
        public static float RightInset { get; private set; }

        public static event Action Changed;

        public static void SetRightInset(float pixels)
        {
            float v = Mathf.Max(0f, pixels);
            if (Mathf.Abs(v - RightInset) < 0.5f) return;
            RightInset = v;
            Changed?.Invoke();
        }

        public static void ResetForTests()
        {
            RightInset = 0f;
            Changed = null;
        }
    }
}
