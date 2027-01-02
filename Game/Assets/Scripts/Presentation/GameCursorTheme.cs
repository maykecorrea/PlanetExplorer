using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>Estado de hover do cursor no mundo 3D.</summary>
    public enum CursorHoverKind
    {
        Default = 0,
        Attack = 1,
        Interact = 2
    }

    /// <summary>
    /// Modo visual contextual do cursor do jogo:
    /// - Move: andar/explorar no mapa 3D
    /// - Combat: atacar inimigo/chefe (espada)
    /// - UiHand: mexer em menus, inventário e botões do HUD (mãozinha aberta)
    /// - UiHandGrab: arrastar item ou segurar clique na UI (mãozinha fechada)
    /// - Interact: interagir com baús, NPCs, checkpoints e portas no 3D (mãozinha brilhante)
    /// </summary>
    public enum CursorVisualMode
    {
        Move = 0,
        Combat = 1,
        UiHand = 2,
        UiHandGrab = 3,
        Interact = 4
    }

    /// <summary>
    /// Sistema contextual de cursor com aura de mana celestial (overlay em tela, acima de toda a UI).
    /// Alterna automaticamente entre Mãozinha (UI/menus/interação), Movimento (chão 3D) e Espada (combate).
    /// Plug-and-play para as artes Google Flow em <c>Resources/Textures/UI/panels/icon_cursor_*</c>.
    /// </summary>
    public static class GameCursorTheme
    {
        public const string SwordCursorPath = "Textures/UI/panels/icon_cursor_sword";
        public const string ArrowCursorPath = "Textures/UI/panels/icon_cursor_arrow";
        public const string MoveCursorPath = "Textures/UI/panels/icon_cursor_arrow";
        public const string HandCursorPath = "Textures/UI/panels/icon_cursor_hand";
        public const string HandGrabCursorPath = "Textures/UI/panels/icon_cursor_hand_grab";
        public const string InteractCursorPath = "Textures/UI/panels/icon_cursor_hand";
        public const string AuraShaderPath = "Shaders/UI/UI_CelestialManaCursor";
        public const string AuraShaderName = "UI/CelestialManaCursor";

        private static readonly List<ResourceRequest> CursorPrewarm = new List<ResourceRequest>();

        /// <summary>
        /// Pede (assíncrono) todas as texturas de cursor e as mantém vivas (t564u). Sem isso a 1ª troca de modo do
        /// cursor durante um loading fazia Resources.Load síncrono — que espera a fila de carregamento em segundo plano
        /// (18–20 ms de IntegrateAllThreadedObjects com o vídeo na tela) — e o UnloadUnusedAssets da troca de cena
        /// descarregava as não usadas.
        /// </summary>
        public static void PrewarmCursorTextures()
        {
            if (CursorPrewarm.Count > 0 || !Application.isPlaying) return;
            foreach (var path in new[] { SwordCursorPath, ArrowCursorPath, HandCursorPath, HandGrabCursorPath })
                CursorPrewarm.Add(Resources.LoadAsync<Texture2D>(path));
        }

        /// <summary>Hotspot em pixels do cursor do SO (origem no canto superior esquerdo). Ponta da espada no PNG 128×128.</summary>
        public static readonly Vector2 SwordHotspot = new Vector2(4f, 4f);
        /// <summary>Ponta da espada na arte (fração da textura 128×128, origem no canto superior esquerdo).</summary>
        public static readonly Vector2 SwordTipUv = new Vector2(4f / 128f, 4f / 128f);
        /// <summary>Ponta do dedo indicador na mãozinha (fração da textura 128×128, origem no canto superior esquerdo — medido em (6,7)).</summary>
        public static readonly Vector2 HandTipUv = new Vector2(6f / 128f, 7f / 128f);
        /// <summary>Ponta de pegada na mãozinha fechada (origem no canto superior esquerdo — medido em (10,14) p/ não saltar ao clicar).</summary>
        public static readonly Vector2 HandGrabTipUv = new Vector2(10f / 128f, 14f / 128f);
        /// <summary>Ponta do cursor de movimento diagonal (canto superior esquerdo).</summary>
        public static readonly Vector2 MoveTipUv = new Vector2(10f / 128f, 10f / 128f);
        /// <summary>Pivô do RectTransform do cursor por software (origem embaixo à esquerda, como no uGUI).</summary>
        public static readonly Vector2 ArrowSoftwarePivot = new Vector2(0.12f, 0.88f);

        /// <summary>Tamanho da arte da espada, em pixels de tela (1080p). Sob medida, não enorme.</summary>
        public const float SwordDisplaySize = 52f;
        public const float HandDisplaySize = 48f;
        public const float MoveDisplaySize = 46f;
        /// <summary>Folga de cada lado para o halo, os fios e as estrelinhas.</summary>
        public const float AuraPadding = 44f;
        /// <summary>
        /// Folga expandida de cada lado para ampliar o quad das partículas de luz azul ascendentes
        /// que flutuam acima e em torno das manoplas de cursor nos menus (<see cref="CursorVisualMode.UiHand"/> e
        /// <see cref="CursorVisualMode.UiHandGrab"/>), mantendo <see cref="AuraPadding"/> intacta
        /// para o cursor de espada no mundo.
        /// </summary>
        public const float MenuAuraPadding = 76f;
        public static bool IsMenuParticleMode(CursorVisualMode mode) => mode == CursorVisualMode.UiHand || mode == CursorVisualMode.UiHandGrab;
        public static float PaddingForMode(CursorVisualMode mode) => IsMenuParticleMode(mode) ? MenuAuraPadding : AuraPadding;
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
        private static bool _isUiDragging;
        private static Texture2D _fallbackHandTex;
        private static Texture2D _fallbackHandGrabTex;
        private static Texture2D _fallbackMoveTex;

        public static bool HasSwordArt => Resources.Load<Texture2D>(SwordCursorPath) != null;
        public static bool HasHandArt => Resources.Load<Texture2D>(HandCursorPath) != null;
        public static bool HasMoveArt => Resources.Load<Texture2D>(MoveCursorPath) != null;

        /// <summary>Algum modal clicável pediu o cursor visível e destrancado.</summary>
        public static bool IsUiPointerRequired => _uiPointerSources.Count > 0;

        /// <summary>O combate (ou outro sistema) quer o cursor por software mesmo com o cursor do SO escondido.</summary>
        public static bool SoftwareCursorDesired => _softwareCursorDesired;

        public static CursorHoverKind HoverKind => _hoverKind;
        public static bool IsUiDragging => _isUiDragging;

        public static void SetSoftwareCursorDesired(bool desired)
        {
            _softwareCursorDesired = desired;
        }

        public static void SetHoverKind(CursorHoverKind kind)
        {
            _hoverKind = kind;
        }

        public static void SetUiDragging(bool dragging)
        {
            _isUiDragging = dragging;
        }

        /// <summary>
        /// Resolve qual cursor visual deve aparecer agora:
        /// - Arrastando item ou segurando clique na UI -> Mãozinha fechada (UiHandGrab)
        /// - Sobre menu, modal ou botão do HUD -> Mãozinha aberta (UiHand)
        /// - Sobre inimigo/boss -> Espada de combate (Combat)
        /// - Sobre baú, NPC, monólito ou porta no 3D -> Mãozinha de interação brilhante (Interact)
        /// - Sobre o chão 3D explorável -> Cursor de movimento (Move)
        /// - Telas de frontend sem mundo 3D -> Mãozinha aberta (UiHand)
        /// </summary>
        public static CursorVisualMode ResolveVisualMode(
            bool isUiPointerRequired,
            bool pointerOverUi,
            bool softwareCursorDesired,
            CursorHoverKind hoverKind,
            bool isUiDragging,
            bool mouseLeftHeld)
        {
            if (isUiDragging)
                return CursorVisualMode.UiHandGrab;

            if (isUiPointerRequired || pointerOverUi)
                return mouseLeftHeld ? CursorVisualMode.UiHandGrab : CursorVisualMode.UiHand;

            if (hoverKind == CursorHoverKind.Attack)
                return CursorVisualMode.Combat;

            if (hoverKind == CursorHoverKind.Interact)
                return CursorVisualMode.Interact;

            return softwareCursorDesired ? CursorVisualMode.Move : CursorVisualMode.UiHand;
        }

        public static Vector2 TipUvForMode(CursorVisualMode mode)
        {
            switch (mode)
            {
                case CursorVisualMode.Combat:
                case CursorVisualMode.Move: return SwordTipUv;
                case CursorVisualMode.UiHand:
                case CursorVisualMode.Interact: return HandTipUv;
                case CursorVisualMode.UiHandGrab: return HandGrabTipUv;
                default: return SwordTipUv;
            }
        }

        public static float DisplaySizeForMode(CursorVisualMode mode)
        {
            switch (mode)
            {
                case CursorVisualMode.Combat:
                case CursorVisualMode.Move: return SwordDisplaySize;
                default: return HandDisplaySize;
            }
        }

        /// <summary>
        /// Carrega a arte oficial do Flow para cada modo:
        /// - Move &amp; Combat: Espada oficial (<c>icon_cursor_sword</c>)
        /// - UiHand / UiHandGrab / Interact: Mãozinha (<c>icon_cursor_hand</c> / <c>icon_cursor_hand_grab</c>),
        ///   com fallback procedural elegante até as artes do Flow chegarem.
        /// </summary>
        public static Texture2D LoadCursorTextureForMode(CursorVisualMode mode)
        {
            switch (mode)
            {
                case CursorVisualMode.Combat:
                case CursorVisualMode.Move:
                    return LoadSoftwareCursorTexture();

                case CursorVisualMode.UiHand:
                {
                    var hand = Resources.Load<Texture2D>(HandCursorPath);
                    return hand != null ? hand : GetOrCreateFallbackHandTexture(closedGrab: false);
                }

                case CursorVisualMode.UiHandGrab:
                {
                    var grab = Resources.Load<Texture2D>(HandGrabCursorPath);
                    if (grab != null) return grab;
                    var hand = Resources.Load<Texture2D>(HandCursorPath);
                    return hand != null ? hand : GetOrCreateFallbackHandTexture(closedGrab: true);
                }

                case CursorVisualMode.Interact:
                {
                    var interact = Resources.Load<Texture2D>(InteractCursorPath);
                    if (interact != null) return interact;
                    var hand = Resources.Load<Texture2D>(HandCursorPath);
                    return hand != null ? hand : GetOrCreateFallbackHandTexture(closedGrab: false);
                }

                default:
                    return LoadSoftwareCursorTexture();
            }
        }

        private static Texture2D GetOrCreateFallbackHandTexture(bool closedGrab)
        {
            if (!closedGrab && _fallbackHandTex != null) return _fallbackHandTex;
            if (closedGrab && _fallbackHandGrabTex != null) return _fallbackHandGrabTex;

            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = closedGrab ? "PD_FallbackCursorHandGrab" : "PD_FallbackCursorHand",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[n * n];

            Color goldRim = new Color(0.86f, 0.72f, 0.36f, 1f);
            Color silverPlate = new Color(0.84f, 0.91f, 0.97f, 1f);
            Color darkTrim = new Color(0.14f, 0.18f, 0.28f, 1f);
            Color cyanGem = new Color(0.32f, 0.92f, 1.00f, 1f);

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // Coordenadas com origem no topo-esquerda (0..128)
                float fx = x + 0.5f;
                float fy = (n - 1 - y) + 0.5f;

                float d;
                if (!closedGrab)
                {
                    // Manopla aberta apontando para o canto superior esquerdo (ponta do indicador em ~24,10)
                    float indexFinger = SdCapsule(fx, fy, 24f, 12f, 44f, 54f, 9.5f);
                    float midFinger   = SdCapsule(fx, fy, 52f, 34f, 60f, 58f, 8.8f);
                    float ringFinger  = SdCapsule(fx, fy, 68f, 44f, 72f, 66f, 8.4f);
                    float pinky       = SdCapsule(fx, fy, 82f, 56f, 82f, 76f, 7.6f);
                    float thumb       = SdCapsule(fx, fy, 24f, 58f, 46f, 76f, 9.0f);
                    float palm        = SdCircle(fx, fy, 62f, 76f, 26f);
                    float cuff        = SdCapsule(fx, fy, 74f, 96f, 92f, 110f, 16f);
                    d = Mathf.Min(indexFinger, Mathf.Min(midFinger, Mathf.Min(ringFinger, Mathf.Min(pinky, Mathf.Min(thumb, Mathf.Min(palm, cuff))))));
                }
                else
                {
                    // Manopla fechada segurando item (centro ~54,42)
                    float f1   = SdCapsule(fx, fy, 34f, 34f, 42f, 52f, 9.5f);
                    float f2   = SdCapsule(fx, fy, 50f, 28f, 54f, 50f, 9.5f);
                    float f3   = SdCapsule(fx, fy, 66f, 32f, 66f, 54f, 9.2f);
                    float f4   = SdCapsule(fx, fy, 80f, 42f, 78f, 62f, 8.2f);
                    float thumb= SdCapsule(fx, fy, 28f, 58f, 50f, 68f, 9.5f);
                    float palm = SdCircle(fx, fy, 58f, 68f, 27f);
                    float cuff = SdCapsule(fx, fy, 68f, 92f, 86f, 108f, 16f);
                    d = Mathf.Min(f1, Mathf.Min(f2, Mathf.Min(f3, Mathf.Min(f4, Mathf.Min(thumb, Mathf.Min(palm, cuff))))));
                }

                Color c = Color.clear;
                if (d < 2.2f)
                {
                    float alpha = Mathf.Clamp01((2.2f - d) / 2.2f);
                    float shade = Mathf.Clamp01(1f - ((fx - 26f) * 0.005f + (fy - 20f) * 0.004f));
                    Color body = Color.Lerp(silverPlate * 0.72f, silverPlate, shade);
                    if (d > -3.2f) body = Color.Lerp(body, goldRim, 0.85f);
                    if (d > -0.6f) body = Color.Lerp(body, darkTrim, 0.70f);
                    // Gema ciano na palma da manopla
                    float gemD = SdCircle(fx, fy, 62f, 76f, 7.5f);
                    if (gemD < 0f)
                        body = Color.Lerp(cyanGem, Color.white, Mathf.Clamp01(-gemD / 6f) * 0.6f);
                    else if (gemD < 2.5f)
                        body = goldRim;
                    c = new Color(body.r, body.g, body.b, alpha);
                }
                px[y * n + x] = c;
            }

            tex.SetPixels(px);
            tex.Apply(false, false);
            if (closedGrab) _fallbackHandGrabTex = tex;
            else _fallbackHandTex = tex;
            return tex;
        }

        private static Texture2D GetOrCreateFallbackMoveTexture()
        {
            if (_fallbackMoveTex != null) return _fallbackMoveTex;

            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "PD_FallbackCursorMove",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[n * n];

            // Seta de navegação celeste diagonal apontando exatamente para (10, 10) no topo-esquerda
            Vector2 tip = new Vector2(10f, 10f);
            Vector2 rightWing = new Vector2(96f, 42f);
            Vector2 notch = new Vector2(54f, 54f);
            Vector2 leftWing = new Vector2(42f, 96f);

            Color goldRim = new Color(0.92f, 0.76f, 0.36f, 1f);
            Color cyanCore = new Color(0.24f, 0.90f, 1.00f, 1f);
            Color deepNavy = new Color(0.08f, 0.16f, 0.30f, 1f);

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, (n - 1 - y) + 0.5f);
                float d1 = SdTriangle(p, tip, rightWing, notch);
                float d2 = SdTriangle(p, tip, notch, leftWing);
                float d = Mathf.Min(d1, d2);

                Color c = Color.clear;
                if (d < 2.0f)
                {
                    float alpha = Mathf.Clamp01((2.0f - d) / 2.0f);
                    float distTip = Vector2.Distance(p, tip) / 86f;
                    Color body = Color.Lerp(cyanCore, deepNavy, Mathf.Clamp01(distTip * 1.15f));
                    if (d < -7f)
                        body = Color.Lerp(body, Color.white, 0.35f * Mathf.Clamp01(1f - distTip));
                    if (d > -4.2f)
                        body = goldRim;
                    if (d > -0.8f)
                        body = Color.Lerp(goldRim, new Color(0.10f, 0.12f, 0.20f, 1f), 0.72f);
                    c = new Color(body.r, body.g, body.b, alpha);
                }
                px[y * n + x] = c;
            }

            tex.SetPixels(px);
            tex.Apply(false, false);
            _fallbackMoveTex = tex;
            return tex;
        }

        private static float SdCircle(float x, float y, float cx, float cy, float r)
        {
            float dx = x - cx, dy = y - cy;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        private static float SdCapsule(float x, float y, float ax, float ay, float bx, float by, float r)
        {
            float pax = x - ax, pay = y - ay;
            float bax = bx - ax, bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / Mathf.Max(1e-4f, bax * bax + bay * bay));
            float dx = pax - bax * h, dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        private static float SdTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Mathf.Max(1e-4f, Vector2.Dot(e0, e0)));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Mathf.Max(1e-4f, Vector2.Dot(e1, e1)));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Mathf.Max(1e-4f, Vector2.Dot(e2, e2)));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(
                Vector2.Min(
                    new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                    new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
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
            return shader != null && shader.name == AuraShaderName && shader.isSupported;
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
            if (nowRequired == wasRequired)
            {
                if (nowRequired && required)
                {
                    if (Cursor.lockState != CursorLockMode.None)
                        Cursor.lockState = CursorLockMode.None;
                    bool overlayDrawing = CelestialManaCursorOverlay.Instance != null
                        && CelestialManaCursorOverlay.Instance.IsShown
                        && CelestialManaCursorOverlay.Instance.IsHidingOsCursor;
                    if (!overlayDrawing && !Cursor.visible)
                        Cursor.visible = true;
                }
                return;
            }

            if (nowRequired)
            {
                bool overlayHidingUnlocked = Cursor.lockState == CursorLockMode.None
                    && CelestialManaCursorOverlay.Instance != null
                    && CelestialManaCursorOverlay.Instance.IsHidingOsCursor;
                _savedVisible = Cursor.visible || overlayHidingUnlocked;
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

        /// <summary>
        /// Forca o cursor visivel e destrancado imediatamente (ex.: entrada no RTS ou recuperacao de estado).
        /// Quando ha donos ativos (ou <paramref name="owner"/> e informado), atualiza o estado salvo para
        /// que o fechamento do ultimo dono nao volte a travar/ocultar o cursor com valores obsoletos.
        /// </summary>
        public static void ForceUnlockAndShow(string owner = null)
        {
            if (!string.IsNullOrEmpty(owner))
            {
                _uiPointerSources.Add(owner);
                _hasSavedPointer = true;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (_hasSavedPointer || _uiPointerSources.Count > 0)
            {
                _savedVisible = true;
                _savedLock = CursorLockMode.None;
                _hasSavedPointer = true;
            }
        }

        /// <summary>
        /// Seguranca de foco (Alt-Tab): evita cursor preso ou invisivel ao perder ou recuperar foco da janela.
        /// </summary>
        public static void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                if (IsUiPointerRequired || Cursor.lockState != CursorLockMode.Locked)
                {
                    if (Cursor.lockState != CursorLockMode.None)
                        Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                return;
            }

            if (IsUiPointerRequired)
            {
                Cursor.lockState = CursorLockMode.None;
                bool overlayDrawing = CelestialManaCursorOverlay.Instance != null
                    && CelestialManaCursorOverlay.Instance.IsShown
                    && CelestialManaCursorOverlay.Instance.IsHidingOsCursor;
                if (!overlayDrawing)
                    Cursor.visible = true;
                CelestialManaCursorOverlay.EnsureCursorCanvasEnabled();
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
            _isUiDragging = false;
            _hardwareApplied = false;
        }
    }
}
