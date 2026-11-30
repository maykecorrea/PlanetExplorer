using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>Estado de hover do cursor de espada (tinta do combate).</summary>
    public enum CursorHoverKind
    {
        Default = 0,
        Attack = 1,
        Interact = 2
    }

    /// <summary>
    /// Cursor de espada com aura de mana celestial (overlay em tela, não cursor do SO).
    /// - Arte: <c>Resources/Textures/UI/panels/icon_cursor_sword</c> (cai na seta se faltar).
    /// - Combate: <see cref="SetSoftwareCursorDesired"/> + <see cref="SetHoverKind"/>.
    /// - Menus e modais: <see cref="ApplyHardwareCursor"/> / <see cref="SetUiPointerRequired"/>
    ///   só pedem o ponteiro visível e destrancado; o overlay esconde o cursor do SO em Play.
    /// </summary>
    public static class GameCursorTheme
    {
        public const string SwordCursorPath = "Textures/UI/panels/icon_cursor_sword";
        public const string ArrowCursorPath = "Textures/UI/panels/icon_cursor_arrow";
        public const string AuraShaderPath = "Shaders/UI/UI_CelestialManaCursor";
        public const string AuraShaderName = "UI/CelestialManaCursor";

        /// <summary>Hotspot em pixels do cursor do SO (origem no canto superior esquerdo). Ponta da espada no PNG 128×128.</summary>
        public static readonly Vector2 SwordHotspot = new Vector2(4f, 4f);
        /// <summary>Ponta da espada na arte (fração da textura 128×128, origem no canto superior esquerdo).</summary>
        public static readonly Vector2 SwordTipUv = new Vector2(4f / 128f, 4f / 128f);
        /// <summary>Pivô do RectTransform do cursor por software (origem embaixo à esquerda, como no uGUI).</summary>
        public static readonly Vector2 ArrowSoftwarePivot = new Vector2(0.12f, 0.88f);

        /// <summary>Tamanho da arte da espada, em pixels de tela (1080p). Sob medida, não enorme.</summary>
        public const float SwordDisplaySize = 52f;
        /// <summary>Folga de cada lado para o halo, os fios e as estrelinhas.</summary>
        public const float AuraPadding = 44f;
        /// <summary>
        /// Canvas do cursor por software / aura: o mesmo 32000 de
        /// <c>KharDunWorldCombatController.SoftwareCursorSortingOrder</c> (fix/modal-input-block).
        /// Acima do HUD uGUI (100), UI Toolkit (200), save (9960) e cutscene (9990). Máx. Unity: 32767.
        /// </summary>
        public const int SoftwareCursorSortingOrder = 32000;
        public const int OverlaySortingOrder = SoftwareCursorSortingOrder;

        public static readonly Color AttackTint = new Color(1f, 0.38f, 0.10f, 1f);
        public static readonly Color InteractTint = new Color(0.45f, 0.95f, 1f, 1f);
        public static readonly Color DefaultTint = Color.white;
        public static readonly Color CoreMana = new Color(0x4F / 255f, 0xC3 / 255f, 0xFF / 255f, 1f);
        public static readonly Color AccentMana = new Color(0x7A / 255f, 0x5C / 255f, 0xFF / 255f, 1f);

        private static bool _hardwareApplied;
        private static bool _warnedNotReadable;
        private static readonly System.Collections.Generic.HashSet<string> _uiPointerSources = new System.Collections.Generic.HashSet<string>();
        private static bool _hasSavedPointer;
        private static bool _savedVisible;
        private static CursorLockMode _savedLock;
        private static bool _softwareCursorDesired;
        private static CursorHoverKind _hoverKind;

        public static bool HasSwordArt => Resources.Load<Texture2D>(SwordCursorPath) != null;

        /// <summary>Algum modal clicável pediu o cursor visível e destrancado.</summary>
        public static bool IsUiPointerRequired => _uiPointerSources.Count > 0;

        /// <summary>O combate (ou outro sistema) quer o cursor por software mesmo com o cursor do SO escondido.</summary>
        public static bool SoftwareCursorDesired => _softwareCursorDesired;

        public static CursorHoverKind HoverKind => _hoverKind;

        public static void SetSoftwareCursorDesired(bool desired)
        {
            _softwareCursorDesired = desired;
        }

        public static void SetHoverKind(CursorHoverKind kind)
        {
            _hoverKind = kind;
        }

        /// <summary>Tamanho total do quad do overlay (espada + folga da aura).</summary>
        public static float OverlaySize(float displaySize, float padding)
        {
            return Mathf.Max(1f, displaySize) + Mathf.Max(0f, padding) * 2f;
        }

        /// <summary>Fração da textura (0–0,49) que vira folga da aura no shader.</summary>
        public static float OverlayPadUv(float displaySize, float padding)
        {
            float size = OverlaySize(displaySize, padding);
            return Mathf.Clamp(padding / size, 0f, 0.49f);
        }

        /// <summary>
        /// Pivô uGUI (origem embaixo à esquerda) para a ponta da espada ficar no ponto do mouse.
        /// <paramref name="tipUvTopLeft"/> é a ponta na arte, origem no canto superior esquerdo.
        /// </summary>
        public static Vector2 OverlayPivot(float displaySize, float padding, Vector2 tipUvTopLeft)
        {
            float size = OverlaySize(displaySize, padding);
            float tipX = padding + Mathf.Clamp01(tipUvTopLeft.x) * displaySize;
            float tipYFromTop = padding + Mathf.Clamp01(tipUvTopLeft.y) * displaySize;
            return new Vector2(tipX / size, 1f - tipYFromTop / size);
        }

        public static Color TintFor(CursorHoverKind kind)
        {
            switch (kind)
            {
                case CursorHoverKind.Attack: return AttackTint;
                case CursorHoverKind.Interact: return InteractTint;
                default: return DefaultTint;
            }
        }

        /// <summary>Espada se a arte existir, senão a seta atual (mesmo comportamento de antes).</summary>
        public static Texture2D LoadSoftwareCursorTexture()
        {
            var sword = Resources.Load<Texture2D>(SwordCursorPath);
            return sword != null ? sword : Resources.Load<Texture2D>(ArrowCursorPath);
        }

        /// <summary>
        /// Shader da aura: Resources (entra no player) e Shader.Find. Sem isto o overlay
        /// cairia no RawImage estático e a mana desapareceria.
        /// </summary>
        public static Shader LoadAuraShader()
        {
            var found = Shader.Find(AuraShaderName);
            if (found != null) return found;
            return Resources.Load<Shader>(AuraShaderPath);
        }

        public static bool IsAuraShader(Shader shader)
        {
            return shader != null && shader.name == AuraShaderName;
        }

        /// <summary>Pivô certo para a textura devolvida por <see cref="LoadSoftwareCursorTexture"/> (quad justo, sem folga de aura).</summary>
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

        /// <summary>
        /// Garante o overlay animado em Play. Sem Play (testes EditMode) não altera o cursor do SO,
        /// para não quebrar os testes de modal.
        /// </summary>
        public static void ApplyHardwareCursor()
        {
            if (!Application.isPlaying) return;
            CelestialManaCursorOverlay.Ensure();
            var sword = Resources.Load<Texture2D>(SwordCursorPath);
            if (sword == null) return;
            if (!sword.isReadable)
            {
                if (!_warnedNotReadable)
                {
                    _warnedNotReadable = true;
                    Debug.LogWarning("[GameCursorTheme] icon_cursor_sword precisa de Texture Type = Cursor no import para virar cursor do sistema (fallback).");
                }
                return;
            }
            if (!_hardwareApplied)
            {
                Cursor.SetCursor(sword, SwordHotspot, CursorMode.Auto);
                _hardwareApplied = true;
            }
        }

        /// <summary>
        /// Liga ou desliga o cursor de UI para um dono (painel exclusivo, baú, save, ficha, loja…).
        /// Na primeira liga, guarda o estado atual (visível/lock) e mostra o cursor destrancado.
        /// Quando o último dono sai, restaura o estado anterior (no combate, some de novo o cursor do SO).
        /// </summary>
        public static void SetUiPointerRequired(string source, bool required)
        {
            if (string.IsNullOrEmpty(source)) return;
            bool wasRequired = _uiPointerSources.Count > 0;
            if (required) _uiPointerSources.Add(source);
            else _uiPointerSources.Remove(source);
            bool nowRequired = _uiPointerSources.Count > 0;
            if (nowRequired == wasRequired) return;

            if (nowRequired)
            {
                _savedVisible = Cursor.visible;
                _savedLock = Cursor.lockState;
                _hasSavedPointer = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                ApplyHardwareCursor();
            }
            else if (_hasSavedPointer)
            {
                Cursor.visible = _savedVisible;
                Cursor.lockState = _savedLock;
                _hasSavedPointer = false;
            }
        }

        public static void ResetUiPointerForTests()
        {
            _uiPointerSources.Clear();
            _hasSavedPointer = false;
            _savedVisible = true;
            _savedLock = CursorLockMode.None;
            _softwareCursorDesired = false;
            _hoverKind = CursorHoverKind.Default;
            _hardwareApplied = false;
        }
    }
}
