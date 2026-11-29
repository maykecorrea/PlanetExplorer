using System;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>Texto do modal de entrada na party (vem dos catálogos de história; nada inventado aqui).</summary>
    public struct PartyJoinModalContent
    {
        public string Name;
        public string Title;
        public string SlotLabel;
        public string LoreLine;
        public string NextObjective;
        public bool LoreFromStoryData;
    }

    /// <summary>
    /// Modal AAA "entrou no grupo": cartão com a moldura frame_deity_gold sobre um painel frame_panel_main,
    /// retrato 3D vivo (RenderTexture do <see cref="PartnerPortraitRig"/>) num slot de carta, nome, título,
    /// "1º Parceiro", uma linha de lore dos catálogos e o próximo objetivo. Botões Continuar (dourado) e
    /// Ver Controle da IA. Pausa o input do herói e mostra o cursor.
    /// </summary>
    public sealed class PartyJoinModalPanel : MonoBehaviour
    {
        public const int SortingOrder = 280;
        public Canvas Canvas { get; private set; }
        public bool IsOpen { get; private set; }

        public event Action ContinueClicked;
        public event Action OpenAiPanelClicked;

        private RectTransform _card;
        private CanvasGroup _group;
        private RawImage _portrait;
        private Text _portraitFallback, _name, _title, _slot, _lore, _objective, _banner;
        private Image _glow;
        private float _anim;

        public void Build(Transform host)
        {
            if (Canvas != null) return;
            Canvas = PartyUiKit.CreateCanvas(host, "PartyJoinModalCanvas", SortingOrder);
            var root = PartyUiKit.Stretch(PartyUiKit.Rect(Canvas.transform, "JoinRoot"));
            _group = root.gameObject.AddComponent<CanvasGroup>();

            var dim = PartyUiKit.Solid(root, "Backdrop", new Color(0.01f, 0.015f, 0.03f, 0.72f));
            dim.raycastTarget = true; // bloqueia clique no mundo

            _card = PartyUiKit.Place(PartyUiKit.Rect(root, "JoinCard"), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 10f), new Vector2(1060f, 520f));
            // painel azul por baixo + moldura dourada por cima (dois frames do Mayke empilhados)
            var panel = PartyUiKit.Rect(_card, "PanelMain");
            PartyUiKit.Stretch(panel, 10, 10, 10, 10);
            PartyUiKit.Frame(panel, PartyUiKit.TexPanelMain, PartyUiKit.BorderPanel, 0.9f);
            var gold = PartyUiKit.Rect(_card, "GoldFrame");
            PartyUiKit.Stretch(gold);
            var goldImg = PartyUiKit.Frame(gold, PartyUiKit.TexDeityGold, PartyUiKit.BorderDeity, 0.8f);
            goldImg.fillCenter = false;

            // Faixa do topo: "NOVO PARCEIRO"
            var bannerRt = PartyUiKit.Place(PartyUiKit.Rect(_card, "Banner"), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 4f), new Vector2(460f, 64f));
            PartyUiKit.Frame(bannerRt, PartyUiKit.TexGoldButton, PartyUiKit.BorderGoldBtn, 4.4f);
            _banner = PartyUiKit.Label(bannerRt, "BannerTxt", "NOVO PARCEIRO NO GRUPO", PartyUiKit.TitleFont, 21,
                new Color(0.18f, 0.11f, 0.03f), TextAnchor.MiddleCenter, FontStyle.Bold, shadow: false);
            PartyUiKit.Stretch((RectTransform)_banner.transform, 24, 2, 24, 2);

            // Retrato
            var slot = PartyUiKit.Place(PartyUiKit.Rect(_card, "PortraitSlot"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(54f, -6f), new Vector2(344f, 344f));
            var glowRt = PartyUiKit.Stretch(PartyUiKit.Rect(slot, "Glow"), -10, -10, -10, -10);
            _glow = PartyUiKit.Frame(glowRt, PartyUiKit.TexDeityGold, PartyUiKit.BorderDeity, 1.6f);
            _glow.fillCenter = false;
            var inner = PartyUiKit.Stretch(PartyUiKit.Rect(slot, "Inner"), 26, 26, 26, 26);
            _portrait = inner.gameObject.AddComponent<RawImage>();
            _portrait.raycastTarget = false;
            _portraitFallback = PartyUiKit.Label(inner, "Initial", "", PartyUiKit.TitleFont, 110, PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)_portraitFallback.transform);
            var slotFrame = PartyUiKit.Stretch(PartyUiKit.Rect(slot, "SlotFrame"));
            var sf = PartyUiKit.Frame(slotFrame, PartyUiKit.TexCardSlot, PartyUiKit.BorderSlot, 1.3f);
            sf.fillCenter = false;
            slotFrame.SetAsLastSibling();

            // Coluna de texto
            var col = PartyUiKit.Place(PartyUiKit.Rect(_card, "TextColumn"), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                Vector2.zero, Vector2.zero);
            col.offsetMin = new Vector2(430f, 140f);
            col.offsetMax = new Vector2(-60f, -64f);

            _slot = PartyUiKit.Label(col, "Slot", "", PartyUiKit.BodyFont, 18, PartyUiKit.Cyan, TextAnchor.UpperLeft, FontStyle.Bold);
            TopRow((RectTransform)_slot.transform, 0f, 28f);
            _name = PartyUiKit.Label(col, "Name", "", PartyUiKit.TitleFont, 46, PartyUiKit.Gold, TextAnchor.UpperLeft, FontStyle.Bold);
            TopRow((RectTransform)_name.transform, 30f, 62f);
            _title = PartyUiKit.Label(col, "Title", "", PartyUiKit.BodyFont, 21, new Color(0.96f, 0.80f, 0.52f), TextAnchor.UpperLeft);
            TopRow((RectTransform)_title.transform, 94f, 30f);

            var divider = PartyUiKit.Solid(col, "Divider", new Color(1f, 0.82f, 0.45f, 0.45f));
            TopRow((RectTransform)divider.transform, 134f, 2f);

            _lore = PartyUiKit.Label(col, "Lore", "", PartyUiKit.BodyFont, 19, PartyUiKit.TextMain, TextAnchor.UpperLeft, FontStyle.Italic);
            TopRow((RectTransform)_lore.transform, 146f, 84f);
            _lore.lineSpacing = 1.1f;

            var objHdr = PartyUiKit.Label(col, "ObjHdr", "PRÓXIMO OBJETIVO", PartyUiKit.BodyFont, 15, PartyUiKit.GoldDim, TextAnchor.UpperLeft, FontStyle.Bold);
            TopRow((RectTransform)objHdr.transform, 236f, 22f);
            _objective = PartyUiKit.Label(col, "Objective", "", PartyUiKit.BodyFont, 18, PartyUiKit.Cyan, TextAnchor.UpperLeft);
            TopRow((RectTransform)_objective.transform, 260f, 56f);

            // Botões
            var btnAi = PartyUiKit.Button(_card, "BtnAi", "Ver Controle da IA", PartyUiKit.ButtonStyle.Ghost, () => OpenAiPanelClicked?.Invoke(), out _);
            PartyUiKit.Place((RectTransform)btnAi.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-370f, 50f), new Vector2(320f, 70f));
            var btnGo = PartyUiKit.Button(_card, "BtnContinue", "Continuar", PartyUiKit.ButtonStyle.Gold, () => ContinueClicked?.Invoke(), out _);
            PartyUiKit.Place((RectTransform)btnGo.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-56f, 46f), new Vector2(300f, 78f));

            var hints = PartyUiKit.Place(PartyUiKit.Rect(_card, "KeyHints"), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(-60f, 40f), new Vector2(640f, 34f));
            var hl = hints.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childAlignment = TextAnchor.MiddleRight; hl.childControlWidth = false; hl.childControlHeight = false;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            PartyUiKit.Keycap(hints, PartyCompanionDirector.AiPanelKeyLabel, 30f);
            HintText(hints, "Controle da IA");
            PartyUiKit.Keycap(hints, "Enter", 30f);
            HintText(hints, "Continuar");

            Canvas.gameObject.SetActive(false);
        }

        private static void HintText(Transform p, string s)
        {
            var t = PartyUiKit.Label(p, "H", s, PartyUiKit.BodyFont, 14, PartyUiKit.TextSoft, TextAnchor.MiddleLeft);
            ((RectTransform)t.transform).sizeDelta = new Vector2(16 + s.Length * 8.4f, 30);
        }

        private static void TopRow(RectTransform rt, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(0f, -top);
            rt.sizeDelta = new Vector2(0f, height);
        }

        public void Show(PartyJoinModalContent c, Texture portrait)
        {
            _name.text = c.Name;
            _title.text = c.Title;
            _slot.text = $"{c.SlotLabel.ToUpperInvariant()}  ·  ENTROU NO GRUPO";
            _lore.text = string.IsNullOrEmpty(c.LoreLine) ? "" : $"“{c.LoreLine}”";
            _objective.text = c.NextObjective;
            _portrait.texture = portrait;
            _portrait.color = portrait != null ? Color.white : new Color(0.06f, 0.09f, 0.14f, 1f);
            _portraitFallback.text = portrait != null ? "" : (string.IsNullOrEmpty(c.Name) ? "?" : c.Name.Substring(0, 1));
            IsOpen = true;
            _anim = 0f;
            Canvas.gameObject.SetActive(true);
            ApplyAnim(0f);
            PartyUiInputGate.Set("join-modal", true);
            PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel("party_join", true);
        }

        public void Hide()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Canvas.gameObject.SetActive(false);
            PartyUiInputGate.Set("join-modal", false);
        }

        /// <summary>Entrada: fade + escala 0,92→1 (0,28 s) e brilho pulsando atrás do retrato.</summary>
        public void ApplyAnim(float dt)
        {
            _anim += dt;
            float t = Mathf.Clamp01(_anim / 0.28f);
            float e = 1f - Mathf.Pow(1f - t, 3f);
            if (_group != null) _group.alpha = e;
            if (_card != null) _card.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, e);
            if (_glow != null) _glow.color = new Color(1f, 0.92f, 0.70f, 0.55f + 0.35f * (0.5f + 0.5f * Mathf.Sin(_anim * 2.4f)));
        }

        private void Update()
        {
            if (!IsOpen) return;
            ApplyAnim(Time.unscaledDeltaTime);
            if (_anim < 0.2f) return; // evita que o mesmo Enter que fechou o diálogo feche o modal
            if (PartyCompanionDirector.WasAiPanelKeyPressed()) { OpenAiPanelClicked?.Invoke(); return; }
            if (DesktopInputRouter.WasInteractOrConfirmPressed() || DesktopInputRouter.WasCloseModalPressed())
                ContinueClicked?.Invoke();
        }

        private void OnDisable()
        {
            if (IsOpen) PartyUiInputGate.Set("join-modal", false);
        }
    }
}
