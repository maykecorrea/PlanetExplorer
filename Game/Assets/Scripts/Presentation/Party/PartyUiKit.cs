using System;
using System.Collections.Generic;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>
    /// Peças uGUI do modal de party, do painel da IA, do diálogo e do tutorial, todas com as molduras 2D do Mayke
    /// (as mesmas do login/HUD, via <see cref="OrnateUiFrames.Load"/>). As molduras são 9-slice (Image.Sliced com
    /// bordas em pixels da textura) para os ornamentos dos cantos não esmagarem quando o retângulo muda de proporção.
    /// </summary>
    public static class PartyUiKit
    {
        public const string TexDeityGold = HudUiKit.TexDeityGold;           // 512×241
        public const string TexPanelMain = HudUiKit.TexPanelMain;           // 512×243
        public const string TexGlassCard = "Textures/UI/Login/frame_login_glass_card";   // 806×1094
        public const string TexGoldButton = "Textures/UI/Login/btn_login_gold_primary";  // 1176×332
        public const string TexGhostRow = OrnateUiFrames.SlimRowResourcePath;            // 1301×200
        public const string TexCardSlot = HudUiKit.TexCardSlot;            // 512×512
        public const string TexDialogueBox = "Textures/UI/panels/bg_dialogue_box";       // 1024×216
        public const string TexBanner = HudUiKit.TexBanner;
        public const string TexCrest = HudUiKit.TexCrest;
        public const string TexAiPanel = "Textures/UI/party/frame_ai_control_panel";           // 1306×694
        public const string TexAiPanelHeader = "Textures/UI/party/frame_ai_control_panel_header";
        public const string TexAiModeBtnNormal = "Textures/UI/party/btn_ai_mode_normal";      // 439×443
        public const string TexAiModeBtnSelected = "Textures/UI/party/btn_ai_mode_selected";

        // Bordas 9-slice (px da textura): L, B, R, T
        public static readonly Vector4 BorderDeity = new Vector4(40, 40, 40, 40);
        public static readonly Vector4 BorderPanel = new Vector4(44, 44, 44, 44);
        public static readonly Vector4 BorderGlass = new Vector4(88, 80, 88, 96);   // = PdOrnateFrameStyle.CardSlice*
        public static readonly Vector4 BorderGoldBtn = new Vector4(160, 80, 160, 80);
        public static readonly Vector4 BorderGhost = new Vector4(90, 40, 90, 40);
        public static readonly Vector4 BorderSlot = new Vector4(48, 48, 48, 48);    // = PdOrnateFrameStyle.KeycapSlice
        public static readonly Vector4 BorderDialogue = new Vector4(60, 50, 60, 50);
        // Medidas na arte do Flow (cantos com gemas + placa do título no topo).
        public static readonly Vector4 BorderAiPanel = new Vector4(112, 120, 112, 118);
        public static readonly Vector4 BorderAiModeBtn = new Vector4(72, 76, 72, 88);
        public const float AiPanelNativeWidth = 1306f;
        public const float AiPanelNativeHeight = 694f;

        public static readonly Color Gold = new Color(1f, 0.86f, 0.46f);
        public static readonly Color GoldDim = new Color(0.86f, 0.72f, 0.40f);
        public static readonly Color Cyan = new Color(0.45f, 0.96f, 1f);
        public static readonly Color TextMain = new Color(0.93f, 0.95f, 0.98f);
        public static readonly Color TextSoft = new Color(0.74f, 0.80f, 0.88f);
        public static readonly Color HpGreen = new Color(0.36f, 0.86f, 0.42f);
        public static readonly Color HpRed = new Color(0.90f, 0.26f, 0.22f);

        private static Font _title, _body, _legacy;
        public static Font TitleFont => _title != null ? _title : (_title = Resources.Load<Font>("Fonts/PlanetDiscoverCosmicTitle") ?? LegacyFont);
        public static Font BodyFont => _body != null ? _body : (_body = Resources.Load<Font>("Fonts/PlanetDiscoverRunic") ?? LegacyFont);
        public static Font LegacyFont => _legacy != null ? _legacy : (_legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        private static readonly Dictionary<string, Sprite> SlicedCache = new Dictionary<string, Sprite>();

        /// <summary>Sprite 9-slice criado da textura (sem precisar mexer no importador). Null se a arte não existir.</summary>
        public static Sprite SlicedSprite(string path, Vector4 borderPx)
        {
            string key = path + "|" + borderPx;
            if (SlicedCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var tex = OrnateUiFrames.Load(path);
            if (tex == null) return null;
            var b = new Vector4(
                Mathf.Min(borderPx.x, tex.width * 0.45f), Mathf.Min(borderPx.y, tex.height * 0.45f),
                Mathf.Min(borderPx.z, tex.width * 0.45f), Mathf.Min(borderPx.w, tex.height * 0.45f));
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, b);
            sp.name = "PD_Party_" + tex.name;
            SlicedCache[key] = sp;
            return sp;
        }

        public static void ResetCacheForTests() => SlicedCache.Clear();

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        /// <summary>Moldura 9-slice no retângulo inteiro do pai (fica atrás dos irmãos).</summary>
        public static Image Frame(Transform parent, string path, Vector4 borderPx, float pixelsPerUnitMultiplier = 1f)
        {
            var rt = Stretch(Rect(parent, "Frame"));
            rt.SetAsFirstSibling();
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            var sp = SlicedSprite(path, borderPx);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
                img.fillCenter = true;
            }
            else
            {
                // Sem a arte no projeto: painel escuro neutro (nunca quadrado branco).
                img.color = new Color(0.04f, 0.07f, 0.11f, 0.94f);
            }
            return img;
        }

        public static Image Solid(Transform parent, string name, Color c)
        {
            var rt = Stretch(Rect(parent, name));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = HudUiKit.WhiteSprite;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string name, string text, Font font, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal, bool shadow = true)
        {
            var rt = Rect(parent, name);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Min(11, size);
            t.resizeTextMaxSize = Mathf.Max(11, size);
            t.supportRichText = true;
            if (shadow)
            {
                var sh = rt.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
                sh.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return t;
        }

        public enum ButtonStyle { Gold, Ghost }

        /// <summary>Botão com moldura (dourado = ação principal, faixa fina = secundária).</summary>
        public static Button Button(Transform parent, string name, string label, ButtonStyle style, Action onClick, out Text labelText)
        {
            var rt = Rect(parent, name);
            var bg = Frame(rt, style == ButtonStyle.Gold ? TexGoldButton : TexGhostRow,
                style == ButtonStyle.Gold ? BorderGoldBtn : BorderGhost, style == ButtonStyle.Gold ? 4f : 3.2f);
            bg.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.08f, 0.96f, 1f);
            colors.pressedColor = new Color(0.82f, 0.78f, 0.70f, 1f);
            colors.selectedColor = Color.white;
            colors.colorMultiplier = 1.25f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            labelText = Label(rt, "Label", label, BodyFont, 18,
                style == ButtonStyle.Gold ? new Color(0.17f, 0.11f, 0.03f) : Gold, TextAnchor.MiddleCenter, FontStyle.Bold,
                shadow: style != ButtonStyle.Gold);
            Stretch((RectTransform)labelText.transform, 16, 4, 16, 4);
            labelText.resizeTextForBestFit = true;
            labelText.resizeTextMinSize = 11;
            labelText.resizeTextMaxSize = 18;
            return btn;
        }

        /// <summary>Tecla desenhada no slot de carta (mesmo visual do pd-frame-keycap do tutorial).</summary>
        public static RectTransform Keycap(Transform parent, string key, float size = 44f)
        {
            var rt = Rect(parent, "Key_" + key);
            rt.sizeDelta = new Vector2(Mathf.Max(size, 18f + key.Length * 11f), size);
            Frame(rt, TexCardSlot, BorderSlot, 48f / Mathf.Max(12f, size * 0.42f));
            var t = Label(rt, "K", key, BodyFont, Mathf.RoundToInt(size * 0.40f), Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch((RectTransform)t.transform, 4, 2, 4, 2);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = rt.sizeDelta.x;
            le.preferredHeight = size;
            return rt;
        }

        /// <summary>
        /// Keycap no estilo do menu Atalhos: moldura de slot, fundo escuro e texto legível
        /// (ex.: "Esc", "Y", "1-4"), com largura sob medida.
        /// </summary>
        public static RectTransform MenuKeycap(Transform parent, string key, float height = 26f)
        {
            if (string.IsNullOrEmpty(key)) key = "?";
            float w = Mathf.Max(44f, 18f + key.Length * 8.5f);
            var rt = Rect(parent, "Key_" + key);
            rt.sizeDelta = new Vector2(w, height);
            Frame(rt, TexCardSlot, BorderSlot, 2.6f);
            var fill = Solid(rt, "Fill", new Color(0.08f, 0.07f, 0.05f, 0.92f));
            fill.raycastTarget = false;
            Stretch((RectTransform)fill.transform, 5, 5, 5, 5);
            var t = Label(rt, "K", key, BodyFont, 12, new Color(1f, 0.93f, 0.72f), TextAnchor.MiddleCenter, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = false;
            Stretch((RectTransform)t.transform, 6, 2, 6, 2);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = w;
            le.preferredHeight = height;
            le.minWidth = w;
            le.minHeight = height;
            le.flexibleWidth = 0f;
            return rt;
        }

        /// <summary>Keycap da tecla do Controle da IA que acompanha o rebind (menu Atalhos / aba Controles).</summary>
        public static RectTransform AiPanelKeycap(Transform parent, float size)
        {
            var rt = MenuKeycap(parent, PartyCompanionDirector.AiPanelKeyLabel, size);
            rt.gameObject.AddComponent<PartyAiKeycapLive>();
            return rt;
        }

        /// <summary>Canvas próprio (Overlay em jogo; Camera nas capturas em batch).</summary>
        public static Canvas CreateCanvas(Transform host, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(host, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        /// <summary>Barra de HP (fundo escuro + preenchimento) dentro de <paramref name="parent"/>.</summary>
        public static Image HpBar(Transform parent, out Text label)
        {
            var bg = Solid(parent, "HpBg", new Color(0.03f, 0.04f, 0.06f, 0.92f));
            var fillRt = Stretch(Rect(bg.transform, "HpFill"), 2, 2, 2, 2);
            var fill = fillRt.gameObject.AddComponent<Image>();
            fill.sprite = HudUiKit.WhiteSprite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 1f;
            fill.color = HpGreen;
            fill.raycastTarget = false;
            var gloss = Solid(fillRt, "Gloss", new Color(1f, 1f, 1f, 0.12f));
            var grt = (RectTransform)gloss.transform;
            grt.anchorMin = new Vector2(0f, 0.55f);
            label = Label(bg.transform, "HpTxt", "", LegacyFont, 12, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch((RectTransform)label.transform);
            return fill;
        }

        public static void SetHp(Image fill, Text label, int hp, int max)
        {
            float f = max > 0 ? Mathf.Clamp01(hp / (float)max) : 0f;
            if (fill != null)
            {
                fill.fillAmount = f;
                fill.color = Color.Lerp(HpRed, HpGreen, Mathf.InverseLerp(0.15f, 0.6f, f));
            }
            if (label != null) label.text = $"{Mathf.Max(0, hp)} / {Mathf.Max(0, max)}";
        }

        public static Color ModeColor(PlanetDiscover.Core.Story.PartnerAiMode m)
        {
            switch (m)
            {
                case PlanetDiscover.Core.Story.PartnerAiMode.Aggressive: return new Color(1f, 0.42f, 0.30f);
                case PlanetDiscover.Core.Story.PartnerAiMode.Defensive: return new Color(0.40f, 0.78f, 1f);
                case PlanetDiscover.Core.Story.PartnerAiMode.Passive: return new Color(0.70f, 0.86f, 0.62f);
                default: return new Color(1f, 0.86f, 0.46f);
            }
        }

        public const string ModeIconFolder = "Textures/UI/party/";
        public static string ModeIconPath(PlanetDiscover.Core.Story.PartnerAiMode m)
        {
            switch (m)
            {
                case PlanetDiscover.Core.Story.PartnerAiMode.Aggressive: return ModeIconFolder + "icon_ai_mode_aggressive";
                case PlanetDiscover.Core.Story.PartnerAiMode.Defensive: return ModeIconFolder + "icon_ai_mode_defensive";
                case PlanetDiscover.Core.Story.PartnerAiMode.Passive: return ModeIconFolder + "icon_ai_mode_passive";
                default: return ModeIconFolder + "icon_ai_mode_follow";
            }
        }
    }

    /// <summary>
    /// Um único lugar que diz se alguma tela da party está segurando o input do herói
    /// (KharDunSceneRuntimeController checa junto com os outros modais).
    /// </summary>
    public static class PartyUiInputGate
    {
        private static readonly HashSet<string> Owners = new HashSet<string>();
        private static bool _sceneHooked;

        public static bool IsBlocking => Owners.Count > 0;
        /// <summary>Esse dono (ex.: "dialogue", "join-modal") está segurando o input agora?</summary>
        public static bool Has(string owner) => !string.IsNullOrEmpty(owner) && Owners.Contains(owner);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InitOnPlay()
        {
            _sceneHooked = false;
            ResetAll();
            EnsureSceneHook();
        }

        private static void EnsureSceneHook()
        {
            if (_sceneHooked) return;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            _sceneHooked = true;
        }

        private static void OnSceneUnloaded(Scene _) => ResetAll();

        public static void Set(string owner, bool blocking)
        {
            if (string.IsNullOrEmpty(owner)) return;
            if (blocking) EnsureSceneHook();
            bool changed = blocking ? Owners.Add(owner) : Owners.Remove(owner);
            if (changed) GameCursorTheme.SetUiPointerRequired("party-" + owner, blocking);
        }

        public static void ClearOwner(string owner) => Set(owner, false);

        public static void ResetAll()
        {
            if (Owners.Count == 0) return;
            foreach (var o in Owners) GameCursorTheme.SetUiPointerRequired("party-" + o, false);
            Owners.Clear();
        }

        public static void ResetForTests() => ResetAll();
    }

    /// <summary>Atualiza o texto do keycap quando GameInputBindings muda (rebind de PartyAI).</summary>
    public sealed class PartyAiKeycapLive : MonoBehaviour
    {
        private void OnEnable()
        {
            PlanetDiscover.Presentation.Input.GameInputBindings.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => PlanetDiscover.Presentation.Input.GameInputBindings.Changed -= Refresh;

        private void Refresh()
        {
            var t = GetComponentInChildren<Text>(true);
            if (t != null) t.text = PartyCompanionDirector.AiPanelKeyLabel;
        }
    }
}
