using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Utilidades compartilhadas do HUD uGUI.
    /// - <see cref="WhiteSprite"/>: Image do tipo Filled só respeita fillAmount quando tem sprite (sem sprite o uGUI desenha
    ///   o retângulo inteiro). Usa a textura branca embutida do Unity — nenhuma arte nova.
    /// - <see cref="CheapMotion"/>: modo leve (PD_LOWSPEC=1 / -pd-lowspec / render por software) → animações mais baratas.
    /// - Molduras 2D já importadas em Resources/Textures/UI: sempre via RawImage + Texture2D (as texturas não são
    ///   readable e não têm spriteBorder; Sprite.Create é inseguro). Nenhuma arte gerada aqui.
    /// - O carregamento de textura e as molduras de linha/slot (login bar, loot_slot_tier1–4, classes
    ///   <c>pd-ornate-*</c>) passam por <see cref="OrnateUiFrames"/> — o mesmo helper do loot feed.
    /// </summary>
    public static class HudUiKit
    {
        /// <summary>Opacidade dos efeitos UI/UX de combate e habilidades gerais (10% de transparência = alpha 0,9).</summary>
        public const float CombatUiAlpha = 0.9f;

        /// <summary>Aplica <see cref="CombatUiAlpha"/> a um painel uGUI (CanvasGroup; não mexe em raycast).</summary>
        public static void ApplyCombatUiAlpha(GameObject go)
        {
            if (go == null) return;
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            cg.alpha = Mathf.Min(cg.alpha, CombatUiAlpha);
        }

        /// <summary>Aplica <see cref="CombatUiAlpha"/> a um elemento UI Toolkit.</summary>
        public static void ApplyCombatUiAlpha(UnityEngine.UIElements.VisualElement ve)
        {
            if (ve == null) return;
            ve.style.opacity = CombatUiAlpha;
        }

        public const string TexWing = "Textures/UI/hud_header/hud_action_wing_frame";
        public const string TexOrb = "Textures/UI/hud_header/hud_side_orb_frame";
        public const string TexCrest = "Textures/UI/hud_header/hud_center_diamond_crest";
        public const string TexBossHp = "Textures/UI/hud_header/hud_boss_hp_frame";
        public const string TexMonsterHp = "Textures/UI/hud_header/hud_monster_hp_frame";
        public const string TexTargetHpModern = "Textures/UI/hud_header/hud_target_hp_frame_modern";
        public const string TexTargetLevelCrest = "Textures/UI/hud_header/hud_target_level_crest";
        public const string TexCosmicExpBar = "Textures/UI/hud_header/hud_cosmic_exp_bar_frame";
        public const string TexPanelMain = "Textures/UI/panels/frame_panel_main";
        public const string TexDeityGold = "Textures/UI/panels/frame_deity_gold";
        public const string TexChroniclesTrackerFrame = "Textures/UI/Hud/hud_frame_chronicles_tracker";
        public const string TexChroniclesHeaderBar = "Textures/UI/Hud/hud_header_chronicles_bar";
        public const string TexCardSlot = "Textures/UI/panels/frame_card_slot";
        public const string TexBanner = "Textures/UI/panels/banner_checkpoint_saved";
        public const string TexRuneSocket = "Textures/UI/panels/icon_rune_socket_slot";
        // Arte do login (as mesmas do cartão / campos / CTA). Load via OrnateUiFrames.Load.
        public const string TexLoginFieldBar = "Textures/UI/Login/input_login_field_bar";
        public const string TexLoginGoldButton = "Textures/UI/Login/btn_login_gold_primary";
        public const string TexLoginGlassCard = "Textures/UI/Login/frame_login_glass_card";
        public const string TexPrimary9Slice = "Textures/UI/panels/btn_primary_9slice";
        // Slots de item/skill: mesma arte e path do loot feed (não duplicar o nome do helper).
        /// <summary>Tamanho visual compartilhado dos slots de skill e de consumível (loot_slot legado).</summary>
        public const float ActionSlotSize = 58f;
        /// <summary>Tamanhos harmoniosos e limpos do novo Dock Unificado Galáctico (skills 62px embaixo, poções 54px acima).</summary>
        public const float UnifiedSkillSlotSize = 62f;
        public const float UnifiedPotionSlotSize = 54f;

        public const string TexActionSlotSkill = "Textures/UI/Hud/ActionDock/hud_action_slot_skill";
        public const string TexActionSlotPotion = "Textures/UI/Hud/ActionDock/hud_action_slot_potion";
        public const string TexActionDockShelf = "Textures/UI/Hud/ActionDock/hud_action_dock_shelf";
        public const string TexVitalHexHpFrame = "Textures/UI/Hud/ActionDock/hud_vital_hex_hp_frame";
        public const string TexVitalHexMpFrame = "Textures/UI/Hud/ActionDock/hud_vital_hex_mp_frame";
        public const string TexActionDockTrapezoid = "Textures/UI/Hud/ActionDock/hud_action_dock_trapezoid";
        public const string TexActionCollapseWing = "Textures/UI/Hud/ActionDock/hud_action_collapse_wing";
        public const string TexAutoAttackBridge = "Textures/UI/Hud/ActionDock/hud_auto_attack_bridge";
        public const string TexExpCenterClasp = "Textures/UI/Hud/ActionDock/hud_exp_center_clasp";

        public const string TexLootSlotCommon = OrnateUiFrames.ItemSlotCommonPath;
        public const string TexSlimRow = OrnateUiFrames.SlimRowResourcePath;

        /// <summary>Padding normalizado L, B, R, T da janela interna da moldura (frações do retângulo).</summary>
        public static readonly Vector4 InsetMonsterHp = new Vector4(0.175f, 0.349f, 0.175f, 0.462f);
        public static readonly Vector4 InsetBossHp = new Vector4(0.179f, 0.252f, 0.170f, 0.430f);
        public static readonly Vector4 InsetCardSlot = new Vector4(0.090f, 0.090f, 0.088f, 0.090f);
        /// <summary>Janela interna limpa (~86% livre) das molduras finas do novo Dock Unificado Galáctico.</summary>
        public static readonly Vector4 InsetActionSlot = new Vector4(0.068f, 0.068f, 0.068f, 0.068f);
        /// <summary>Janela interna da barra de campo do login (1301×200), L,B,R,T em frações.</summary>
        public static readonly Vector4 InsetLoginFieldBar = new Vector4(0.06f, 0.16f, 0.06f, 0.16f);
        public static readonly Vector4 InsetOrb = new Vector4(0.282f, 0.283f, 0.283f, 0.284f);
        public static readonly Vector4 InsetCrest = new Vector4(0.354f, 0.352f, 0.352f, 0.355f);
        public static readonly Vector4 InsetBanner = new Vector4(0.156f, 0.361f, 0.158f, 0.356f);
        public static readonly Vector4 InsetDeity = new Vector4(0.055f, 0.10f, 0.055f, 0.10f);
        public static readonly Vector4 InsetPanelMain = new Vector4(0.055f, 0.11f, 0.055f, 0.11f);
        public static readonly Vector4 InsetSlimRow = new Vector4(0.08f, 0.18f, 0.08f, 0.18f);
        public static readonly Vector4 InsetLootSlot = new Vector4(
            OrnateUiFrames.ItemSlotIconInset / OrnateUiFrames.ItemSlotSize,
            OrnateUiFrames.ItemSlotIconInset / OrnateUiFrames.ItemSlotSize,
            OrnateUiFrames.ItemSlotIconInset / OrnateUiFrames.ItemSlotSize,
            OrnateUiFrames.ItemSlotIconInset / OrnateUiFrames.ItemSlotSize);

        private static Sprite _whiteSprite;
        public static Sprite WhiteSprite
        {
            get
            {
                if (_whiteSprite == null)
                {
                    var tex = Texture2D.whiteTexture;
                    _whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                    _whiteSprite.name = "PD_HudWhiteSprite";
                }
                return _whiteSprite;
            }
        }

        private static Sprite _lockSprite;
        /// <summary>
        /// Cadeado desenhado (forma UI, não glifo de fonte). Usado no slot travado da barra.
        /// Não depende do atlas de frames (o checkout/esparso pode não trazer um ícone de trava).
        /// </summary>
        public static Sprite LockSprite
        {
            get
            {
                if (_lockSprite == null) _lockSprite = CreateLockSprite();
                return _lockSprite;
            }
        }

        public static Sprite CreateLockSprite(int size = 32)
        {
            size = Math.Max(16, size);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var clear = new Color(0f, 0f, 0f, 0f);
            var body = new Color(0.78f, 0.84f, 0.95f, 1f);
            var shade = new Color(0.18f, 0.22f, 0.32f, 1f);
            var ring = new Color(0.07f, 0.10f, 0.18f, 0.92f);
            var px = new Color[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = clear;

            void Plot(int x, int y, Color c)
            {
                if ((uint)x >= (uint)size || (uint)y >= (uint)size) return;
                px[y * size + x] = c;
            }

            void FillCircle(float cx, float cy, float r, Color c, bool ringOnly = false, float inner = 0f)
            {
                int x0 = (int)(cx - r - 1), x1 = (int)(cx + r + 1);
                int y0 = (int)(cy - r - 1), y1 = (int)(cy + r + 1);
                float r2 = r * r, i2 = inner * inner;
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = dx * dx + dy * dy;
                    if (d > r2) continue;
                    if (ringOnly && d < i2) continue;
                    Plot(x, y, c);
                }
            }

            float s = size / 32f;
            // Fundo circular escuro (mesmo recorte do cadeado da árvore)
            FillCircle(size * 0.5f, size * 0.5f, size * 0.48f, ring);
            // Arco do cadeado (parte de cima)
            float shackleCx = size * 0.5f, shackleCy = size * 0.62f;
            FillCircle(shackleCx, shackleCy, 7.2f * s, body, ringOnly: true, inner: 4.4f * s);
            // Corta a parte de baixo do anel (fica só o arco)
            int cutY = (int)(size * 0.52f);
            for (int y = 0; y < cutY; y++)
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                if (px[i].a > 0.5f && px[i].r > 0.5f) px[i] = ring;
            }
            // Corpo
            int bx0 = (int)(size * 0.28f), bx1 = (int)(size * 0.72f);
            int by0 = (int)(size * 0.18f), by1 = (int)(size * 0.55f);
            for (int y = by0; y <= by1; y++)
            for (int x = bx0; x <= bx1; x++)
                Plot(x, y, body);
            // Buraco da chave
            FillCircle(size * 0.5f, size * 0.38f, 2.1f * s, shade);

            tex.SetPixels(px);
            tex.Apply(false, false);
            tex.name = "PD_HudLockIcon";
            var sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = "PD_HudLockSprite";
            return sprite;
        }

        public static bool CheapMotion => PerformanceProfile.IsLowSpec;

        public static Texture2D LoadTexture(string resourcePath)
        {
            return OrnateUiFrames.Load(resourcePath);
        }

        public static void ResetTextureCacheForTests()
        {
            OrnateUiFrames.ResetTextureCacheForTests();
        }

        /// <summary>
        /// Aplica a moldura como RawImage em tela cheia do pai. Não usa Sprite.Create.
        /// Devolve null se a textura ainda não estiver no projeto.
        /// </summary>
        public static RawImage AddFrame(Transform parent, string resourcePath)
        {
            if (parent == null) return null;
            var tex = LoadTexture(resourcePath);
            var go = new GameObject("FrameArt", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.transform.SetAsFirstSibling();
            var le = go.GetComponent<LayoutElement>();
            le.ignoreLayout = true;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var raw = go.GetComponent<RawImage>();
            raw.texture = tex;
            raw.color = tex != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            raw.raycastTarget = false;
            return raw;
        }

        /// <summary>Cria um retângulo só com a moldura 2D — sem caixa plana por baixo.</summary>
        public static GameObject CreateFramedRect(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta, string framePath)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            AddFrame(go.transform, framePath);
            return go;
        }

        /// <summary>
        /// Ancora o filho na janela interna da moldura (L,B,R,T em frações). Independente do tamanho do pai.
        /// </summary>
        public static void PadWithNormalizedInsets(RectTransform rt, Vector4 insetLbrt)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(insetLbrt.x, insetLbrt.y);
            rt.anchorMax = new Vector2(1f - insetLbrt.z, 1f - insetLbrt.w);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }

        public static RectTransform CreateInsetHost(Transform parent, string name, Vector4 insetLbrt)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            PadWithNormalizedInsets(rt, insetLbrt);
            return rt;
        }

        /// <summary>
        /// Largura em pixels do canvas (espaço do CanvasScaler, tipicamente 1920 de referência).
        /// </summary>
        public static float CanvasWidth(RectTransform rt)
        {
            if (rt == null) return 1920f;
            var canvas = rt.GetComponentInParent<Canvas>();
            if (canvas == null) return 1920f;
            // Largura lógica do canvas raiz (as âncoras usam estas unidades): igual a pixelRect/scaleFactor nos
            // canvases de tela, e o tamanho do RectTransform num canvas em espaço de mundo/câmera de captura.
            var rootRt = canvas.rootCanvas != null ? canvas.rootCanvas.transform as RectTransform : null;
            if (rootRt != null && rootRt.rect.width > 1f)
                return rootRt.rect.width;
            if (canvas.scaleFactor > 0.01f && canvas.pixelRect.width > 1f)
                return canvas.pixelRect.width / canvas.scaleFactor;
            return 1920f;
        }

        /// <summary>
        /// Centraliza um card no topo e recua/encolhe para não invadir o cartão de identidade à esquerda
        /// nem o minimapa (já recuado por <see cref="HudSafeArea.RightInset"/>).
        /// </summary>
        public static void ApplyTopCenterSafeArea(RectTransform rt, float preferredWidth, float height, float topOffset,
            float identityRight = 464f, float minimapWidth = 212f, float minimapRightMargin = 12f)
        {
            if (rt == null) return;
            float inset = HudSafeArea.RightInset;
            float canvasW = CanvasWidth(rt);
            float mapLeft = canvasW - minimapRightMargin - minimapWidth - inset;
            float maxW = Mathf.Max(280f, mapLeft - identityRight - 16f);
            float width = Mathf.Min(preferredWidth, maxW);
            float center = canvasW * 0.5f;
            float right = center + width * 0.5f;
            float x = 0f;
            if (right > mapLeft - 8f)
                x = (mapLeft - 8f) - right;
            float left = center - width * 0.5f + x;
            if (left < identityRight)
                x += identityRight - left;
            rt.anchoredPosition = new Vector2(x, topOffset);
            rt.sizeDelta = new Vector2(width, height);
        }

        public static void HideImageIfPresent(GameObject go)
        {
            if (go == null) return;
            var img = go.GetComponent<Image>();
            if (img == null) return;
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = img.raycastTarget; // mantém o clique se já era alvo
        }
    }
}
