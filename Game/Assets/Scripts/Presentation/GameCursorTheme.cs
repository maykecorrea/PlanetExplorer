using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Cursor de espada (gancho pronto, arte pendente do Google Flow).
    /// - Arte esperada: <c>Resources/Textures/UI/panels/icon_cursor_sword.png</c> (ainda NÃO existe no projeto).
    /// - Enquanto ela não existir, tudo cai no cursor atual (<c>icon_cursor_arrow</c>) e nada muda.
    /// - Combate (Khar-Dûn): o cursor por software do KharDunWorldCombatController usa <see cref="LoadSoftwareCursorTexture"/>.
    /// - Menus e cenas com cursor do sistema: <see cref="ApplyHardwareCursor"/> troca o cursor do SO pela espada.
    ///   Para isso o PNG precisa ser importado como Texture Type = Cursor (fica legível, RGBA32, sem mipmap).
    /// </summary>
    public static class GameCursorTheme
    {
        public const string SwordCursorPath = "Textures/UI/panels/icon_cursor_sword";
        public const string ArrowCursorPath = "Textures/UI/panels/icon_cursor_arrow";

        /// <summary>Hotspot em pixels do cursor do SO (origem no canto superior esquerdo, como o Cursor.SetCursor espera). Ponta da espada no PNG 128×128.</summary>
        public static readonly Vector2 SwordHotspot = new Vector2(4f, 4f);
        /// <summary>Ponta da espada na arte (fração da textura 128×128, origem no canto superior esquerdo).</summary>
        public static readonly Vector2 SwordTipUv = new Vector2(4f / 128f, 4f / 128f);
        /// <summary>Pivô do RectTransform do cursor por software (origem embaixo à esquerda, como no uGUI).</summary>
        public static readonly Vector2 ArrowSoftwarePivot = new Vector2(0.12f, 0.88f);

        private static bool _hardwareApplied;
        private static bool _warnedNotReadable;

        public static bool HasSwordArt => Resources.Load<Texture2D>(SwordCursorPath) != null;

        /// <summary>Espada se a arte existir, senão a seta atual (mesmo comportamento de antes).</summary>
        public static Texture2D LoadSoftwareCursorTexture()
        {
            var sword = Resources.Load<Texture2D>(SwordCursorPath);
            return sword != null ? sword : Resources.Load<Texture2D>(ArrowCursorPath);
        }

        /// <summary>Pivô certo para a textura devolvida por <see cref="LoadSoftwareCursorTexture"/>.</summary>
        public static Vector2 SoftwarePivotFor(Texture2D tex)
        {
            if (tex != null && tex.name == "icon_cursor_sword")
                return new Vector2(SwordTipUv.x, 1f - SwordTipUv.y);
            return ArrowSoftwarePivot;
        }

        /// <summary>Hotspot em pixels (origem no canto superior esquerdo, como o Cursor.SetCursor espera). Puro, testável.</summary>
        public static Vector2 HotspotPixels(int width, int height, Vector2 tipUv)
        {
            float x = Mathf.Clamp(tipUv.x, 0f, 1f) * Mathf.Max(0, width - 1);
            float y = Mathf.Clamp(tipUv.y, 0f, 1f) * Mathf.Max(0, height - 1);
            return new Vector2(Mathf.Round(x), Mathf.Round(y));
        }

        /// <summary>Troca o cursor do SO pela espada (no-op sem a arte, fora do Play ou se a textura não estiver como Cursor).</summary>
        public static void ApplyHardwareCursor()
        {
            if (_hardwareApplied || !Application.isPlaying) return;
            var sword = Resources.Load<Texture2D>(SwordCursorPath);
            if (sword == null) return;
            if (!sword.isReadable)
            {
                if (!_warnedNotReadable)
                {
                    _warnedNotReadable = true;
                    Debug.LogWarning("[GameCursorTheme] icon_cursor_sword precisa de Texture Type = Cursor no import para virar cursor do sistema.");
                }
                return;
            }
            Cursor.SetCursor(sword, SwordHotspot, CursorMode.Auto);
            _hardwareApplied = true;
        }
    }
}
