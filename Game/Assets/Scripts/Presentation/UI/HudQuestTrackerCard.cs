using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Rastreador Cósmico AAA "Crônicas de ANU" (abaixo do minimapa):
    /// - Moldura 9-slice exclusiva em obsidiana translúcida + ouro envelhecido + filigrana astrolábio
    ///   (<c>hud_frame_chronicles_tracker.png</c>) e faixa de cabeçalho esculpida (<c>hud_header_chronicles_bar.png</c>);
    /// - Todos os botões ([J] Diário e recolher/expandir) 100% contidos dentro da área segura do cabeçalho;
    /// - Tipografia de altíssimo contraste (Cinzel Decorative no cabeçalho, corpo limpo sem neon borrado);
    /// - Sub-cartões individuais de vidro obsidiana por missão com tag de categoria, barra de progresso,
    ///   prévia de recompensas (+Pó de Estrela / +SOB) e botão interativo <b>✦ RESGATAR</b> em missões prontas;
    /// - Assinatura automática em <see cref="GameSession.OnStateChanged"/> para atualização ao vivo.
    /// </summary>
    public sealed class HudQuestTrackerCard : MonoBehaviour
    {
        public const float DefaultWidth = InventorySidebarLayout.QuestCardWidth;
        public const float CollapsedHeight = 66f;
        public const float ExpandedMinHeight = 196f;
        public const float ExpandedMaxHeight = 540f;
        public const float TopOffset = InventorySidebarLayout.QuestCardTopOffset;

        private const int MaxPooledRows = 10;

        private static Sprite _cachedFrameSprite;
        private static Sprite _cachedHeaderSprite;

        private Font _bodyFont;
        private Font _displayFont;
        private RectTransform _rt;
        private RectTransform _bodyRt;
        private RectTransform _listRt;
        private Text _headerTitle;
        private Image _headerBadgeBg;
        private Text _headerBadgeText;
        private Text _chevron;
        private Text _emptyText;
        private Text _mainTitleMirror;
        private GameObject _inlineToastGo;
        private Text _inlineToastText;
        private float _inlineToastTimer;

        private readonly List<RowUi> _rows = new List<RowUi>(MaxPooledRows);
        private bool _expanded = true;
        private float _lastBodyHeight = 140f;
        private float _pulseTime;

        private GameSession _boundSession;
        private Action _onOpenJournal;
        private Action<string> _onClaimFeedback;

        private sealed class RowUi
        {
            public GameObject Root;
            public Image CardBg;
            public Image TopBorder;
            public Image BottomBorder;
            public Image AccentBar;
            public Image TagBg;
            public Text TagLabel;
            public Image ProgressPillBg;
            public Text ProgressLabel;
            public Button ClaimButton;
            public Image ClaimButtonBg;
            public Text ClaimButtonLabel;
            public Text Title;
            public Text Objective;
            public GameObject FooterGo;
            public Image BarRail;
            public Image BarFill;
            public Text RewardLabel;
            public HudQuestEntry Entry;
        }

        public GameObject Root => gameObject;
        public RectTransform Rect => _rt;
        public bool IsExpanded => _expanded;
        public string DisplayedTitle => _headerTitle != null ? _headerTitle.text : "";
        public string DisplayedMainTitle => _mainTitleMirror != null ? _mainTitleMirror.text : "";
        public int VisibleRowCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _rows.Count; i++)
                    if (_rows[i].Root != null && _rows[i].Root.activeSelf) n++;
                return n;
            }
        }

        public static HudQuestTrackerCard Build(
            Transform canvasRoot,
            Font font,
            Action onOpenJournal = null,
            Action<string> onClaimFeedback = null)
        {
            var go = new GameObject("AionQuestTrackerPanel", typeof(RectTransform), typeof(HudQuestTrackerCard));
            go.transform.SetParent(canvasRoot, false);
            var card = go.GetComponent<HudQuestTrackerCard>();
            card.Initialize(font, onOpenJournal, onClaimFeedback);
            return card;
        }

        public void Initialize(Font font, Action onOpenJournal, Action<string> onClaimFeedback = null)
        {
            _bodyFont = PartyUiKit.BodyFont ?? font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _displayFont = CosmicNameStyle.DisplayFont ?? _bodyFont;
            _onOpenJournal = onOpenJournal;
            _onClaimFeedback = onClaimFeedback;

            _rt = (RectTransform)transform;
            _rt.anchorMin = _rt.anchorMax = _rt.pivot = new Vector2(1f, 1f);
            _rt.anchoredPosition = new Vector2(-12f - HudSafeArea.RightInset, -TopOffset);
            _rt.sizeDelta = new Vector2(DefaultWidth, ExpandedMinHeight);

            BuildCosmicShell();
            BuildHeaderBar();
            BuildScrollableBody();
            BuildInlineToastBanner();

            for (int i = 0; i < MaxPooledRows; i++)
                _rows.Add(BuildRow(_listRt));
        }

        public void SetJournalCallback(Action onOpenJournal)
        {
            _onOpenJournal = onOpenJournal;
        }

        public void ToggleExpanded() => SetExpanded(!_expanded);

        public void SetExpanded(bool expanded)
        {
            _expanded = expanded;
            if (_chevron != null) _chevron.text = _expanded ? "▾" : "▸";
            if (_bodyRt != null) _bodyRt.gameObject.SetActive(_expanded);
            ApplyHeight(_lastBodyHeight);
        }

        public void Refresh(GameSession session)
        {
            BindSession(session);

            var entries = HudQuestTrackerModel.Build(session);
            bool any = entries.Count > 0;
            if (_emptyText != null) _emptyText.gameObject.SetActive(_expanded && !any);
            if (_listRt != null) _listRt.gameObject.SetActive(any);

            if (_headerTitle != null)
                _headerTitle.text = "CRÔNICAS DE ANU";

            UpdateHeaderStatusBadge(session, entries);

            if (any && _rows.Count > 0)
                _mainTitleMirror = _rows[0].Title;

            for (int i = 0; i < _rows.Count; i++)
            {
                if (i >= entries.Count)
                {
                    _rows[i].Root.SetActive(false);
                    continue;
                }
                BindRow(_rows[i], entries[i]);
            }

            Canvas.ForceUpdateCanvases();
            LockListWidth();
            Canvas.ForceUpdateCanvases();
            FitRowsToContent();
            Canvas.ForceUpdateCanvases();

            float body = 0f;
            if (any && _listRt != null)
            {
                float measured = _listRt.rect.height > 1f ? _listRt.rect.height : EstimateRowsHeight();
                body = Mathf.Clamp(measured, 92f, ExpandedMaxHeight - 74f);
            }
            _lastBodyHeight = body;
            ApplyHeight(body);
            LockListWidth();
            FitRowsToContent();
        }

        public void ApplyRightInset()
        {
            if (_rt == null) return;
            _rt.anchoredPosition = new Vector2(-12f - HudSafeArea.RightInset, -TopOffset);
        }

        private void BindSession(GameSession session)
        {
            if (ReferenceEquals(_boundSession, session)) return;
            if (_boundSession != null)
                _boundSession.OnStateChanged -= HandleBoundSessionStateChanged;
            _boundSession = session;
            if (_boundSession != null)
                _boundSession.OnStateChanged += HandleBoundSessionStateChanged;
        }

        private void HandleBoundSessionStateChanged()
        {
            if (this == null || !gameObject.activeInHierarchy || _boundSession == null) return;
            Refresh(_boundSession);
        }

        private void OnDestroy()
        {
            if (_boundSession != null)
            {
                _boundSession.OnStateChanged -= HandleBoundSessionStateChanged;
                _boundSession = null;
            }
        }

        private void Update()
        {
            if (_inlineToastTimer > 0f)
            {
                _inlineToastTimer -= Time.unscaledDeltaTime;
                if (_inlineToastTimer <= 0f && _inlineToastGo != null)
                    _inlineToastGo.SetActive(false);
            }

            if (HudUiKit.CheapMotion || !_expanded) return;
            _pulseTime += Time.unscaledDeltaTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_pulseTime * 3.6f);

            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (r == null || r.Root == null || !r.Root.activeSelf || !r.Entry.Ready) continue;
                if (r.ClaimButtonBg != null && r.ClaimButton.gameObject.activeSelf)
                {
                    r.ClaimButtonBg.color = Color.Lerp(
                        new Color(0.06f, 0.42f, 0.31f, 0.96f),
                        new Color(0.11f, 0.62f, 0.45f, 1.00f),
                        pulse);
                }
                if (r.AccentBar != null)
                {
                    r.AccentBar.color = Color.Lerp(
                        new Color(0.22f, 0.86f, 0.62f, 1f),
                        new Color(0.98f, 0.88f, 0.46f, 1f),
                        pulse * 0.65f);
                }
            }
        }

        // =========================================================================
        // CONSTRUÇÃO DA MOLDURA CÓSMICA AAA & CABEÇALHO SEGURO
        // =========================================================================

        private void BuildCosmicShell()
        {
            // 1) Base de vidro obsidiana profundo 100% contida dentro da moldura (sem wash amarelado)
            var bgGo = CreateStretch("ObsidianBackdrop", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var bgRt = (RectTransform)bgGo.transform;
            bgRt.offsetMin = new Vector2(8f, 8f);
            bgRt.offsetMax = new Vector2(-8f, -8f);
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.020f, 0.044f, 0.095f, 0.94f);
            bgImg.raycastTarget = true;

            // 2) Moldura 9-slice exclusiva AAA (obsidiana + ouro escovado + fechos astrolábio ciano)
            var frameGo = CreateStretch("ChroniclesCosmicFrame", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var frameImg = frameGo.AddComponent<Image>();
            frameImg.raycastTarget = false;
            var frameSprite = LoadSlicedSprite(HudUiKit.TexChroniclesTrackerFrame, new Vector4(112f, 112f, 112f, 112f), ref _cachedFrameSprite);
            if (frameSprite != null)
            {
                frameImg.sprite = frameSprite;
                frameImg.type = Image.Type.Sliced;
                frameImg.pixelsPerUnitMultiplier = 2.60f;
                frameImg.color = Color.white;
            }
            else
            {
                frameImg.color = new Color(0.72f, 0.58f, 0.24f, 0.55f);
            }
        }

        private void BuildHeaderBar()
        {
            var header = CreateStretch("Header", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            var headerRt = (RectTransform)header.transform;
            headerRt.offsetMin = new Vector2(14f, -60f);
            headerRt.offsetMax = new Vector2(-14f, -12f);

            // Faixa esculpida de cabeçalho AAA (obsidiana limpa + frisos dourados + pontas ciano)
            var barGo = new GameObject("HeaderRibbonArt", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(header.transform, false);
            var barRt = (RectTransform)barGo.transform;
            barRt.anchorMin = Vector2.zero;
            barRt.anchorMax = Vector2.one;
            barRt.offsetMin = Vector2.zero;
            barRt.offsetMax = Vector2.zero;
            var barImg = barGo.GetComponent<Image>();
            barImg.raycastTarget = false;
            var headerSprite = LoadSlicedSprite(HudUiKit.TexChroniclesHeaderBar, new Vector4(96f, 36f, 96f, 36f), ref _cachedHeaderSprite);
            if (headerSprite != null)
            {
                barImg.sprite = headerSprite;
                barImg.type = Image.Type.Sliced;
                barImg.pixelsPerUnitMultiplier = 2.40f;
                barImg.color = Color.white;
            }
            else
            {
                barImg.color = new Color(0.05f, 0.11f, 0.22f, 0.96f);
            }

            // Área clicável no título para recolher/expandir
            var headerHitGo = new GameObject("HeaderCollapseHit", typeof(RectTransform), typeof(Image), typeof(Button));
            headerHitGo.transform.SetParent(header.transform, false);
            var hitRt = (RectTransform)headerHitGo.transform;
            hitRt.anchorMin = Vector2.zero;
            hitRt.anchorMax = Vector2.one;
            hitRt.offsetMin = Vector2.zero;
            hitRt.offsetMax = new Vector2(-72f, 0f);
            var hitImg = headerHitGo.GetComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0f);
            hitImg.raycastTarget = true;
            var hitBtn = headerHitGo.GetComponent<Button>();
            hitBtn.targetGraphic = hitImg;
            hitBtn.onClick.AddListener(ToggleExpanded);

            // Título principal em fonte cósmica estilizada AAA (amplo e nítido)
            _headerTitle = CreateLabel(
                header.transform, "HeaderTitle", "CRÔNICAS DE ANU",
                14, FontStyle.Bold, HudQuestChrome.HeaderText, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-132f, 0f),
                useDisplayFont: true);
            _headerTitle.horizontalOverflow = HorizontalWrapMode.Overflow;

            // Pílula de status ao vivo (ex.: "1 PRONTA" em esmeralda ou "2/5" em ouro) — 100% dentro da faixa
            var badgeGo = new GameObject("HeaderStatusBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(header.transform, false);
            var bRt = (RectTransform)badgeGo.transform;
            bRt.anchorMin = new Vector2(1f, 0.5f);
            bRt.anchorMax = new Vector2(1f, 0.5f);
            bRt.pivot = new Vector2(1f, 0.5f);
            bRt.anchoredPosition = new Vector2(-76f, 0f);
            bRt.sizeDelta = new Vector2(64f, 20f);
            _headerBadgeBg = badgeGo.GetComponent<Image>();
            _headerBadgeBg.color = new Color(0.10f, 0.20f, 0.32f, 0.92f);
            _headerBadgeBg.raycastTarget = false;
            var bOut = badgeGo.AddComponent<Outline>();
            bOut.effectColor = new Color(0.92f, 0.76f, 0.34f, 0.55f);
            bOut.effectDistance = new Vector2(1f, -1f);
            _headerBadgeText = CreateLabel(
                badgeGo.transform, "BadgeTxt", "", 10, FontStyle.Bold,
                new Color(1.00f, 0.92f, 0.66f, 1f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            badgeGo.SetActive(false);

            // Botão [J] Diário completo — estritamente DENTRO da área segura direita (sem encostar na borda!)
            var journalBtn = CreateHeaderPillButton(
                header.transform, "JournalBtn", "J",
                new Vector2(-44f, 0f), new Vector2(26f, 24f),
                new Color(0.08f, 0.18f, 0.34f, 0.96f),
                new Color(0.42f, 0.84f, 1.00f, 0.72f),
                new Color(0.84f, 0.96f, 1.00f, 1f),
                12,
                () =>
                {
                    if (_onOpenJournal != null) _onOpenJournal.Invoke();
                    else PlanetDiscover.Presentation.Input.GameplayUiRuntime.Instance?.ToggleJournal(_boundSession, "");
                });
            journalBtn.GetComponent<RectTransform>().SetAsLastSibling();

            // Botão Recolher/Expandir (▾ / ▸) — alinhado à esquerda da ponta direita da faixa
            var collapseBtn = CreateHeaderPillButton(
                header.transform, "CollapseBtn", "▾",
                new Vector2(-14f, 0f), new Vector2(24f, 24f),
                new Color(0.07f, 0.12f, 0.22f, 0.96f),
                new Color(0.90f, 0.74f, 0.34f, 0.65f),
                HudQuestChrome.HeaderText,
                14,
                ToggleExpanded);
            _chevron = collapseBtn.transform.Find("Lbl")?.GetComponent<Text>();

            // Linha divisória dourada sutil abaixo do cabeçalho
            var divGo = CreateStretch("HeaderDivider", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            var divRt = (RectTransform)divGo.transform;
            divRt.offsetMin = new Vector2(18f, -65f);
            divRt.offsetMax = new Vector2(-18f, -64f);
            var divImg = divGo.AddComponent<Image>();
            divImg.color = new Color(0.88f, 0.72f, 0.34f, 0.42f);
            divImg.raycastTarget = false;
        }

        private void BuildScrollableBody()
        {
            _bodyRt = (RectTransform)CreateStretch("Body", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f)).transform;
            _bodyRt.offsetMin = new Vector2(16f, 16f);
            _bodyRt.offsetMax = new Vector2(-16f, -70f);

            var scrollGo = new GameObject("ListScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            scrollGo.transform.SetParent(_bodyRt, false);
            var srt = (RectTransform)scrollGo.transform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            var maskImg = scrollGo.GetComponent<Image>();
            maskImg.color = new Color(0f, 0f, 0f, 0f);
            maskImg.raycastTarget = true;

            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;

            var listGo = new GameObject("List", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            listGo.transform.SetParent(scrollGo.transform, false);
            _listRt = (RectTransform)listGo.transform;
            _listRt.anchorMin = new Vector2(0f, 1f);
            _listRt.anchorMax = new Vector2(1f, 1f);
            _listRt.pivot = new Vector2(0f, 1f);
            _listRt.anchoredPosition = Vector2.zero;
            _listRt.sizeDelta = Vector2.zero;

            var vlg = listGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.padding = new RectOffset(2, 2, 2, 4);

            var fit = listGo.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = _listRt;
            scroll.viewport = srt;

            _emptyText = CreateLabel(_bodyRt, "EmptyState", "Nenhuma missão ativa no momento.", 12, FontStyle.Italic,
                HudQuestChrome.MutedText, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f));
            _emptyText.gameObject.SetActive(false);
        }

        private void BuildInlineToastBanner()
        {
            _inlineToastGo = CreateStretch("InlineClaimToast", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            var trt = (RectTransform)_inlineToastGo.transform;
            trt.offsetMin = new Vector2(16f, 12f);
            trt.offsetMax = new Vector2(-16f, 44f);
            var bg = _inlineToastGo.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.24f, 0.18f, 0.96f);
            bg.raycastTarget = false;
            var outl = _inlineToastGo.AddComponent<Outline>();
            outl.effectColor = new Color(0.36f, 0.96f, 0.74f, 0.80f);
            outl.effectDistance = new Vector2(1f, -1f);
            _inlineToastText = CreateLabel(
                _inlineToastGo.transform, "ToastTxt", "", 11, FontStyle.Bold,
                new Color(0.88f, 1.00f, 0.94f, 1f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(8f, 2f), new Vector2(-8f, -2f));
            _inlineToastText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _inlineToastGo.SetActive(false);
        }

        // =========================================================================
        // CONSTRUÇÃO E BINDING DOS SUB-CARTÕES DE MISSÃO
        // =========================================================================

        private RowUi BuildRow(Transform parent)
        {
            var go = new GameObject("QuestRow", typeof(RectTransform), typeof(LayoutElement), typeof(Image));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            le.minHeight = 84f;
            le.preferredHeight = 92f;
            le.flexibleWidth = 1f;

            var cardBg = go.GetComponent<Image>();
            cardBg.color = HudQuestChrome.NormalCardBg;
            cardBg.raycastTarget = false;

            // Filetes finos superior e inferior do cartão
            var topLine = CreateEdgeLine(go.transform, "TopLine", top: true);
            var botLine = CreateEdgeLine(go.transform, "BottomLine", top: false);

            // Barra energética lateral esquerda (limpa, 3px, sem borrão)
            var accentGo = new GameObject("Accent", typeof(RectTransform), typeof(Image));
            accentGo.transform.SetParent(go.transform, false);
            var art = (RectTransform)accentGo.transform;
            art.anchorMin = new Vector2(0f, 0f);
            art.anchorMax = new Vector2(0f, 1f);
            art.pivot = new Vector2(0f, 0.5f);
            art.offsetMin = new Vector2(0f, 1f);
            art.offsetMax = new Vector2(3f, -1f);
            var accentImg = accentGo.GetComponent<Image>();
            accentImg.raycastTarget = false;

            // 1) Tag de Categoria (topo-esquerdo)
            var tagGo = new GameObject("CategoryTag", typeof(RectTransform), typeof(Image));
            tagGo.transform.SetParent(go.transform, false);
            var tagRt = (RectTransform)tagGo.transform;
            tagRt.anchorMin = new Vector2(0f, 1f);
            tagRt.anchorMax = new Vector2(0f, 1f);
            tagRt.pivot = new Vector2(0f, 1f);
            tagRt.anchoredPosition = new Vector2(12f, -7f);
            tagRt.sizeDelta = new Vector2(142f, 18f);
            var tagBg = tagGo.GetComponent<Image>();
            tagBg.color = new Color(0.08f, 0.16f, 0.28f, 0.90f);
            tagBg.raycastTarget = false;
            var tagLbl = CreateLabel(
                tagGo.transform, "TagLbl", "DIÁRIA", 10, FontStyle.Bold,
                HudQuestChrome.SecondaryTitle, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-4f, 0f));

            // 2a) Pílula de Progresso (topo-direito, quando ainda não é resgate direto)
            var progBgGo = new GameObject("ProgressPill", typeof(RectTransform), typeof(Image));
            progBgGo.transform.SetParent(go.transform, false);
            var pRt = (RectTransform)progBgGo.transform;
            pRt.anchorMin = new Vector2(1f, 1f);
            pRt.anchorMax = new Vector2(1f, 1f);
            pRt.pivot = new Vector2(1f, 1f);
            pRt.anchoredPosition = new Vector2(-9f, -6f);
            pRt.sizeDelta = new Vector2(64f, 20f);
            var progBg = progBgGo.GetComponent<Image>();
            progBg.color = new Color(0.04f, 0.10f, 0.20f, 0.94f);
            progBg.raycastTarget = false;
            var progLbl = CreateLabel(
                progBgGo.transform, "Progress", "0/1", 11, FontStyle.Bold,
                HudQuestChrome.MainTitle, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // 2b) Botão Interativo "✦ RESGATAR" (topo-direito, quando missão pronta!)
            var claimGo = new GameObject("ClaimBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            claimGo.transform.SetParent(go.transform, false);
            var cRt = (RectTransform)claimGo.transform;
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-8f, -5f);
            cRt.sizeDelta = new Vector2(98f, 22f);
            var claimBg = claimGo.GetComponent<Image>();
            claimBg.color = new Color(0.07f, 0.48f, 0.35f, 0.98f);
            claimBg.raycastTarget = true;
            var claimOut = claimGo.AddComponent<Outline>();
            claimOut.effectColor = new Color(0.48f, 1.00f, 0.80f, 0.85f);
            claimOut.effectDistance = new Vector2(1f, -1f);
            var claimBtn = claimGo.GetComponent<Button>();
            claimBtn.targetGraphic = claimBg;
            var claimLbl = CreateLabel(
                claimGo.transform, "ClaimLbl", "✦ RESGATAR", 10, FontStyle.Bold,
                new Color(0.96f, 1.00f, 0.96f, 1f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            claimGo.SetActive(false);

            // 3) Título da Missão (limpo, legível, fonte maior AAA!)
            var title = CreateLabel(
                go.transform, "Title", "", 13, FontStyle.Bold, HudQuestChrome.MainTitle, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -46f), new Vector2(-10f, -29f));
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.lineSpacing = 1.08f;
            ((RectTransform)title.transform).pivot = new Vector2(0f, 1f);

            // 4) Descrição do Objetivo (cor prata-azulada de altíssima leitura)
            var obj = CreateLabel(
                go.transform, "Objective", "", 12, FontStyle.Normal, HudQuestChrome.BodyText, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -80f), new Vector2(-10f, -50f));
            obj.horizontalOverflow = HorizontalWrapMode.Wrap;
            obj.verticalOverflow = VerticalWrapMode.Overflow;
            obj.lineSpacing = 1.15f;
            ((RectTransform)obj.transform).pivot = new Vector2(0f, 1f);

            // 5) Rodapé do Cartão: Barra de Progresso fina + Prévia de Recompensa
            var footerGo = new GameObject("Footer", typeof(RectTransform));
            footerGo.transform.SetParent(go.transform, false);
            var fRt = (RectTransform)footerGo.transform;
            fRt.anchorMin = new Vector2(0f, 1f);
            fRt.anchorMax = new Vector2(1f, 1f);
            fRt.pivot = new Vector2(0f, 1f);
            fRt.offsetMin = new Vector2(12f, -96f);
            fRt.offsetMax = new Vector2(-10f, -78f);

            var railGo = new GameObject("BarRail", typeof(RectTransform), typeof(Image));
            railGo.transform.SetParent(footerGo.transform, false);
            var railRt = (RectTransform)railGo.transform;
            railRt.anchorMin = new Vector2(0f, 0.5f);
            railRt.anchorMax = new Vector2(0.56f, 0.5f);
            railRt.pivot = new Vector2(0f, 0.5f);
            railRt.sizeDelta = new Vector2(0f, 5f);
            var railImg = railGo.GetComponent<Image>();
            railImg.color = HudQuestChrome.ProgressRailBg;
            railImg.raycastTarget = false;

            var fillGo = new GameObject("BarFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(railGo.transform, false);
            var fillRt = (RectTransform)fillGo.transform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = HudUiKit.WhiteSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 0f;
            fillImg.raycastTarget = false;

            var rewardLbl = CreateLabel(
                footerGo.transform, "RewardHint", "", 10, FontStyle.Bold,
                HudQuestChrome.RewardText, TextAnchor.MiddleRight,
                new Vector2(0.56f, 0f), new Vector2(1f, 1f), new Vector2(6f, 0f), Vector2.zero);

            var row = new RowUi
            {
                Root = go,
                CardBg = cardBg,
                TopBorder = topLine,
                BottomBorder = botLine,
                AccentBar = accentImg,
                TagBg = tagBg,
                TagLabel = tagLbl,
                ProgressPillBg = progBg,
                ProgressLabel = progLbl,
                ClaimButton = claimBtn,
                ClaimButtonBg = claimBg,
                ClaimButtonLabel = claimLbl,
                Title = title,
                Objective = obj,
                FooterGo = footerGo,
                BarRail = railImg,
                BarFill = fillImg,
                RewardLabel = rewardLbl
            };

            claimBtn.onClick.AddListener(() => HandleClaimRowClicked(row));
            go.SetActive(false);
            return row;
        }

        private void BindRow(RowUi row, HudQuestEntry entry)
        {
            row.Entry = entry;
            row.Root.SetActive(true);

            bool isMain = entry.Kind == HudQuestKind.Main;
            bool isReady = entry.Ready;

            Color titleCol = isReady ? HudQuestChrome.ReadyTitle : HudQuestChrome.Title(entry.Kind);
            Color accentCol = isReady ? HudQuestChrome.ReadyAccent : HudQuestChrome.Accent(entry.Kind);
            Color cardBg = isReady
                ? HudQuestChrome.ReadyCardBg
                : (isMain ? HudQuestChrome.MainCardBg : HudQuestChrome.NormalCardBg);
            Color borderCol = isReady
                ? HudQuestChrome.ReadyCardBorder
                : (isMain ? HudQuestChrome.MainCardBorder : HudQuestChrome.NormalCardBorder);

            row.CardBg.color = cardBg;
            row.TopBorder.color = borderCol;
            row.BottomBorder.color = new Color(borderCol.r, borderCol.g, borderCol.b, borderCol.a * 0.65f);
            row.AccentBar.color = accentCol;

            string iconGlyph = entry.Category == HudQuestCategory.DailyChest ? "★" : HudQuestChrome.Icon(entry.Kind);
            string tagText = string.IsNullOrWhiteSpace(entry.CategoryTag)
                ? (isMain ? "HISTÓRIA" : "MISSÃO")
                : entry.CategoryTag;
            row.TagLabel.text = $"{iconGlyph}  {tagText}";
            row.TagLabel.color = titleCol;
            row.TagBg.color = new Color(accentCol.r * 0.22f, accentCol.g * 0.22f, accentCol.b * 0.22f, 0.88f);
            var tagRt = (RectTransform)row.TagBg.transform;
            tagRt.sizeDelta = new Vector2(Mathf.Clamp(row.TagLabel.preferredWidth + 16f, 76f, 176f), 17f);

            bool showClaimBtn = isReady && (entry.CanDirectClaim || entry.Category == HudQuestCategory.MainStory);
            row.ClaimButton.gameObject.SetActive(showClaimBtn);
            if (showClaimBtn)
            {
                row.ClaimButtonLabel.text = entry.CanDirectClaim ? "✦ RESGATAR" : "✦ CONCLUIR";
                row.ClaimButtonBg.color = entry.CanDirectClaim
                    ? new Color(0.07f, 0.50f, 0.36f, 0.98f)
                    : new Color(0.46f, 0.34f, 0.08f, 0.98f);
            }

            row.ProgressPillBg.gameObject.SetActive(!showClaimBtn && entry.HasProgress);
            if (!showClaimBtn && entry.HasProgress)
            {
                row.ProgressLabel.text = entry.CompactCounter;
                row.ProgressLabel.color = titleCol;
                row.ProgressPillBg.color = new Color(accentCol.r * 0.16f, accentCol.g * 0.16f, accentCol.b * 0.16f, 0.94f);
            }

            row.Title.text = entry.Title ?? "";
            row.Title.color = titleCol;

            row.Objective.text = entry.Objective ?? "";
            row.Objective.color = isReady ? new Color(0.88f, 0.97f, 0.93f, 0.98f) : HudQuestChrome.BodyText;

            bool hasBar = entry.HasProgress;
            bool hasReward = !string.IsNullOrWhiteSpace(entry.RewardHint);
            row.FooterGo.SetActive(hasBar || hasReward);
            if (hasBar || hasReward)
            {
                row.BarRail.gameObject.SetActive(hasBar);
                if (hasBar)
                {
                    row.BarFill.fillAmount = entry.ProgressRatio;
                    row.BarFill.color = accentCol;
                    var railRt = (RectTransform)row.BarRail.transform;
                    railRt.anchorMax = new Vector2(hasReward ? 0.52f : 1.0f, 0.5f);
                }
                row.RewardLabel.gameObject.SetActive(hasReward);
                if (hasReward)
                {
                    row.RewardLabel.text = $"✦ {entry.RewardHint}";
                    var rewRt = (RectTransform)row.RewardLabel.transform;
                    rewRt.anchorMin = new Vector2(hasBar ? 0.53f : 0f, 0f);
                    rewRt.alignmentOrDefaultFix(hasBar ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, row.RewardLabel);
                }
            }
        }

        private void HandleClaimRowClicked(RowUi row)
        {
            if (row == null || _boundSession == null) return;
            bool claimed = HudQuestTrackerModel.TryClaimEntry(_boundSession, row.Entry, out string msg, out bool openJournal);
            if (openJournal)
            {
                if (_onOpenJournal != null) _onOpenJournal.Invoke();
                else PlanetDiscover.Presentation.Input.GameplayUiRuntime.Instance?.ToggleJournal(_boundSession, "");
                if (!string.IsNullOrEmpty(msg)) ShowClaimNotice(msg);
                return;
            }

            if (claimed)
            {
                SfxBus.RaisePickup();
                if (!string.IsNullOrEmpty(msg))
                {
                    if (_onClaimFeedback != null) _onClaimFeedback.Invoke(msg);
                    ShowClaimNotice(msg);
                }
                Refresh(_boundSession);
            }
            else if (!string.IsNullOrEmpty(msg))
            {
                ShowClaimNotice(msg);
            }
        }

        private void ShowClaimNotice(string message)
        {
            if (_inlineToastGo == null || _inlineToastText == null || string.IsNullOrWhiteSpace(message)) return;
            _inlineToastText.text = message;
            _inlineToastGo.SetActive(true);
            _inlineToastGo.transform.SetAsLastSibling();
            _inlineToastTimer = 3.2f;
        }

        private void UpdateHeaderStatusBadge(GameSession session, List<HudQuestEntry> entries)
        {
            if (_headerBadgeBg == null || _headerBadgeText == null) return;
            int readyCount = HudQuestTrackerModel.CountReadyToClaim(entries);
            if (readyCount > 0)
            {
                _headerBadgeBg.gameObject.SetActive(true);
                _headerBadgeBg.color = new Color(0.07f, 0.44f, 0.32f, 0.96f);
                _headerBadgeText.color = new Color(0.86f, 1.00f, 0.94f, 1f);
                _headerBadgeText.text = readyCount == 1 ? "1 PRONTA!" : $"{readyCount} PRONTAS";
                ((RectTransform)_headerBadgeBg.transform).sizeDelta = new Vector2(64f, 18f);
                return;
            }

            if (session?.DailyMissions != null && session.DailyMissions.TodayMissions != null && session.DailyMissions.TodayMissions.Count > 0)
            {
                _headerBadgeBg.gameObject.SetActive(true);
                _headerBadgeBg.color = new Color(0.08f, 0.14f, 0.25f, 0.92f);
                _headerBadgeText.color = new Color(0.95f, 0.85f, 0.56f, 1f);
                _headerBadgeText.text = $"{session.DailyMissions.ClaimedCountToday}/{session.DailyMissions.TodayMissions.Count}";
                ((RectTransform)_headerBadgeBg.transform).sizeDelta = new Vector2(36f, 18f);
                return;
            }

            _headerBadgeBg.gameObject.SetActive(false);
        }

        // =========================================================================
        // CÁLCULO DINÂMICO DE ALTURA (ZERO CORTE DE TÍTULO OU OBJETIVO)
        // =========================================================================

        private void FitRowsToContent()
        {
            if (_listRt == null) return;
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                if (row == null || row.Root == null || !row.Root.activeSelf) continue;

                float y = 28f; // espaço da linha superior (CategoryTag + Progress/Claim)

                var titleRt = (RectTransform)row.Title.transform;
                titleRt.anchorMin = new Vector2(0f, 1f);
                titleRt.anchorMax = new Vector2(1f, 1f);
                titleRt.pivot = new Vector2(0f, 1f);
                titleRt.offsetMin = new Vector2(11f, titleRt.offsetMin.y);
                titleRt.offsetMax = new Vector2(-10f, -y);
                float titleH = Mathf.Max(16f, row.Title.preferredHeight);
                titleRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, titleH);
                y += titleH + 4f;

                var objRt = (RectTransform)row.Objective.transform;
                objRt.anchorMin = new Vector2(0f, 1f);
                objRt.anchorMax = new Vector2(1f, 1f);
                objRt.pivot = new Vector2(0f, 1f);
                objRt.offsetMin = new Vector2(11f, objRt.offsetMin.y);
                objRt.offsetMax = new Vector2(-10f, -y);
                float objH = string.IsNullOrEmpty(row.Objective.text) ? 0f : Mathf.Max(14f, row.Objective.preferredHeight);
                objRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, objH);
                if (objH > 0f) y += objH + 6f;

                if (row.FooterGo.activeSelf)
                {
                    var fRt = (RectTransform)row.FooterGo.transform;
                    fRt.offsetMin = new Vector2(11f, -(y + 14f));
                    fRt.offsetMax = new Vector2(-10f, -y);
                    y += 16f;
                }

                float totalH = y + 7f;
                var le = row.Root.GetComponent<LayoutElement>();
                if (le != null)
                {
                    le.minHeight = totalH;
                    le.preferredHeight = totalH;
                    le.flexibleHeight = 0f;
                }
            }
        }

        private float EstimateRowsHeight()
        {
            float sum = 8f;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Root != null && _rows[i].Root.activeSelf)
                {
                    var le = _rows[i].Root.GetComponent<LayoutElement>();
                    sum += (le != null ? le.preferredHeight : 82f) + 7f;
                }
            }
            return sum;
        }

        private void ApplyHeight(float bodyHeight)
        {
            if (_rt == null) return;
            float h = _expanded
                ? Mathf.Clamp(bodyHeight + 80f, ExpandedMinHeight, ExpandedMaxHeight)
                : CollapsedHeight;
            _rt.sizeDelta = new Vector2(DefaultWidth, h);
        }

        private void LockListWidth()
        {
            if (_listRt == null) return;
            _listRt.anchorMin = new Vector2(0f, 1f);
            _listRt.anchorMax = new Vector2(1f, 1f);
            _listRt.pivot = new Vector2(0f, 1f);
            float h = _listRt.sizeDelta.y;
            _listRt.anchoredPosition = Vector2.zero;
            _listRt.sizeDelta = new Vector2(0f, h);
            _listRt.offsetMin = new Vector2(0f, _listRt.offsetMin.y);
            _listRt.offsetMax = new Vector2(0f, _listRt.offsetMax.y);
        }

        // =========================================================================
        // FÁBRICAS DE COMPONENTES uGUI
        // =========================================================================

        private static Sprite LoadSlicedSprite(string resourcePath, Vector4 borderPx, ref Sprite cache)
        {
            if (cache != null) return cache;
            var pre = Resources.Load<Sprite>(resourcePath);
            if (pre != null)
            {
                cache = pre;
                return cache;
            }
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            cache = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                borderPx);
            return cache;
        }

        private GameObject CreateHeaderPillButton(
            Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size,
            Color bgCol, Color borderCol, Color textCol, int fontSize, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.color = bgCol;
            img.raycastTarget = true;

            var outl = go.AddComponent<Outline>();
            outl.effectColor = borderCol;
            outl.effectDistance = new Vector2(1f, -1f);

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.22f, 1.22f, 1.22f, 1f);
            colors.pressedColor = new Color(0.82f, 0.88f, 0.96f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateLabel(go.transform, "Lbl", label, fontSize, FontStyle.Bold, textCol,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return go;
        }

        private static Image CreateEdgeLine(Transform parent, string name, bool top)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.offsetMin = new Vector2(3f, top ? -1f : 0f);
            rt.offsetMax = new Vector2(0f, top ? 0f : 1f);
            var img = go.GetComponent<Image>();
            img.color = HudQuestChrome.NormalCardBorder;
            img.raycastTarget = false;
            return img;
        }

        private GameObject CreateStretch(string name, Vector2 aMin, Vector2 aMax, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        private Text CreateLabel(
            Transform parent, string name, string text, int size, FontStyle style, Color col,
            TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax,
            bool useDisplayFont = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            var t = go.AddComponent<Text>();
            t.font = useDisplayFont ? _displayFont : _bodyFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.01f, 0.02f, 0.05f, 0.92f);
            sh.effectDistance = new Vector2(1f, -1f);
            return t;
        }
    }

    internal static class HudQuestRectExtensions
    {
        public static void alignmentOrDefaultFix(this RectTransform _, TextAnchor align, Text label)
        {
            if (label != null) label.alignment = align;
        }
    }
}
