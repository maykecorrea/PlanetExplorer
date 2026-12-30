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
    public enum HudQuestTrackerPlacement
    {
        TopRightWide = 0,
        RightRailBelowMinimap = 1
    }

    /// <summary>
    /// Rastreador Cósmico AAA "Crônicas de ANU" (Nave-Mãe no topo-direito ou trilho direito logo abaixo do minimapa):
    /// - Moldura 9-slice exclusiva em obsidiana translúcida + ouro envelhecido + filigrana astrolábio
    ///   (<c>hud_frame_chronicles_tracker.png</c>) e faixa de cabeçalho esculpida (<c>hud_header_chronicles_bar.png</c>);
    /// - Todos os botões ([J] Diário e recolher/expandir) 100% contidos dentro da área segura do cabeçalho;
    /// - Tipografia de altíssimo contraste (fonte cósmica estilizada no cabeçalho, corpo limpo sem neon borrado);
    /// - Sub-cartões individuais de vidro obsidiana por missão com tag de categoria, barra de progresso,
    ///   prévia de recompensas (+Pó / +SOB) e botão interativo <b>✦ RESGATAR</b> em missões prontas;
    /// - Assinatura automática em <see cref="GameSession.OnStateChanged"/> e cessão automática ao abrir a sidebar do inventário.
    /// </summary>
    public sealed class HudQuestTrackerCard : MonoBehaviour
    {
        public const string DefaultRootName = "AionQuestTrackerPanel";
        public const string RightRailRootName = "RightRailQuestTrackerPanel";
        private const string CosmicOurosEmblemResource = "Textures/UI/panels/icon_cosmic_ouros_emblem";

        public const float DefaultWidth = InventorySidebarLayout.QuestCardWidth;
        public const float CollapsedHeight = 66f;
        public const float ExpandedMinHeight = 196f;
        public const float ExpandedMaxHeight = 540f;
        public const float TopOffset = InventorySidebarLayout.QuestCardTopOffset;

        private const int MaxPooledRows = 10;
        private const float SceneObjectivePollInterval = 0.6f;

        private static Sprite _cachedFrameSprite;
        private static Sprite _cachedHeaderSprite;
        private static Sprite _cachedOurosSprite;

        private HudQuestTrackerPlacement _placement = HudQuestTrackerPlacement.TopRightWide;
        private CanvasGroup _canvasGroup;
        private ScrollRect _scrollRect;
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
        private GameObject _scrollHintGo;
        private Text _scrollHintText;
        private GameObject _inlineToastGo;
        private Text _inlineToastText;
        private float _inlineToastTimer;

        private readonly List<RowUi> _rows = new List<RowUi>(MaxPooledRows);
        private bool _expanded = true;
        private float _lastBodyHeight = 140f;
        private int _lastEntryCount;
        private float _pulseTime;
        private float _scenePollTimer;
        private string _lastSceneObjectiveText;

        private GameSession _boundSession;
        private Action _onOpenJournal;
        private Action<string> _onClaimFeedback;
        private Func<string> _sceneObjectiveFallbackProvider;

        private bool IsRightRail => _placement == HudQuestTrackerPlacement.RightRailBelowMinimap;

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
        public HudQuestTrackerPlacement Placement => _placement;
        public bool IsExpanded => _expanded;
        public bool IsShown => _canvasGroup == null || _canvasGroup.alpha > 0.5f;
        public float CardWidth => IsRightRail ? HudRightRailStyle.QuestRailWidth : DefaultWidth;
        public float CardTopOffset => IsRightRail ? HudRightRailStyle.QuestRailTop : TopOffset;
        public bool HasScrollHintVisible => _scrollHintGo != null && _scrollHintGo.activeSelf;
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
            var go = new GameObject(DefaultRootName, typeof(RectTransform), typeof(HudQuestTrackerCard));
            go.transform.SetParent(canvasRoot, false);
            var card = go.GetComponent<HudQuestTrackerCard>();
            card.Initialize(font, onOpenJournal, onClaimFeedback, HudQuestTrackerPlacement.TopRightWide);
            return card;
        }

        /// <summary>
        /// Monta (ou reutiliza e atualiza) o Rastreador Cósmico AAA "Crônicas de ANU" no trilho direito,
        /// logo abaixo do minimapa ampliado (336 px de largura, topo em 388 px, máx. 216 px de altura —
        /// zero sobreposição com o Minimapa acima ou AutoAttackToggleButton / HudSideItemsDock abaixo).
        /// </summary>
        public static HudQuestTrackerCard MountBelowMinimapRightRail(
            Transform canvasRoot,
            GameSession session,
            Font font,
            Action onOpenJournal = null,
            Action<string> onClaimFeedback = null,
            Func<string> sceneObjectiveFallbackProvider = null)
        {
            if (canvasRoot == null) return null;

            var existingTr = canvasRoot.Find(RightRailRootName);
            HudQuestTrackerCard card = existingTr != null ? existingTr.GetComponent<HudQuestTrackerCard>() : null;
            if (card == null)
            {
                var go = new GameObject(RightRailRootName, typeof(RectTransform), typeof(CanvasGroup), typeof(HudQuestTrackerCard));
                go.transform.SetParent(canvasRoot, false);
                card = go.GetComponent<HudQuestTrackerCard>();
                card.Initialize(font, onOpenJournal, onClaimFeedback, HudQuestTrackerPlacement.RightRailBelowMinimap);
            }
            else
            {
                if (onOpenJournal != null) card.SetJournalCallback(onOpenJournal);
                if (onClaimFeedback != null) card.SetClaimFeedbackCallback(onClaimFeedback);
            }

            card.SetSceneObjectiveFallbackProvider(sceneObjectiveFallbackProvider);
            card.Refresh(session);
            card.ApplyRightInset();
            return card;
        }

        public void Initialize(
            Font font,
            Action onOpenJournal,
            Action<string> onClaimFeedback = null,
            HudQuestTrackerPlacement placement = HudQuestTrackerPlacement.TopRightWide)
        {
            _placement = placement;
            _bodyFont = PartyUiKit.BodyFont ?? font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _displayFont = CosmicNameStyle.DisplayFont ?? _bodyFont;
            _onOpenJournal = onOpenJournal;
            _onClaimFeedback = onClaimFeedback;

            _rt = (RectTransform)transform;
            _rt.anchorMin = _rt.anchorMax = _rt.pivot = new Vector2(1f, 1f);
            _canvasGroup = GetComponent<CanvasGroup>();
            if (IsRightRail && _canvasGroup == null)
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();

            float initW = IsRightRail ? HudRightRailStyle.QuestRailWidth : DefaultWidth;
            float initH = IsRightRail ? HudRightRailStyle.QuestRailMinHeight : ExpandedMinHeight;
            _rt.sizeDelta = new Vector2(initW, initH);

            BuildCosmicBackdrop();
            BuildScrollableBody();
            BuildCosmicFrameOverlay();
            BuildHeaderBar();
            BuildScrollHintBar();
            BuildInlineToastBanner();

            for (int i = 0; i < MaxPooledRows; i++)
                _rows.Add(BuildRow(_listRt));

            ApplyRightInset();
            HudSafeArea.Changed -= ApplyRightInset;
            HudSafeArea.Changed += ApplyRightInset;
        }

        public void SetJournalCallback(Action onOpenJournal)
        {
            _onOpenJournal = onOpenJournal;
        }

        public void SetClaimFeedbackCallback(Action<string> onClaimFeedback)
        {
            _onClaimFeedback = onClaimFeedback;
        }

        public void SetSceneObjectiveFallbackProvider(Func<string> provider)
        {
            _sceneObjectiveFallbackProvider = provider;
            _lastSceneObjectiveText = provider != null ? provider.Invoke() : null;
        }

        public void ToggleExpanded() => SetExpanded(!_expanded);

        public void SetExpanded(bool expanded)
        {
            _expanded = expanded;
            if (_chevron != null) _chevron.text = _expanded ? "▾" : "▸";
            if (_bodyRt != null) _bodyRt.gameObject.SetActive(_expanded);
            ApplyHeight(_lastBodyHeight);
            UpdateScrollHintVisibility();
        }

        public void Refresh(GameSession session)
        {
            BindSession(session);

            string fallbackObj = _sceneObjectiveFallbackProvider != null ? _sceneObjectiveFallbackProvider.Invoke() : null;
            _lastSceneObjectiveText = fallbackObj;

            var entries = HudQuestTrackerModel.Build(session, fallbackObj);
            _lastEntryCount = entries.Count;
            bool any = entries.Count > 0;
            if (_emptyText != null) _emptyText.gameObject.SetActive(_expanded && !any);
            if (_listRt != null) _listRt.gameObject.SetActive(any);

            if (_headerTitle != null)
                _headerTitle.text = "CRÔNICAS DE ANU";

            UpdateHeaderStatusBadge(session, entries);

            if (any && _rows.Count > 0)
                _mainTitleMirror = _rows[0].Title;
            else
                _mainTitleMirror = null;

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

            float scrollHintReserve = (IsRightRail && _expanded && _lastEntryCount > 2) ? 21f : 0f;
            float chromeH = (IsRightRail ? 62f : 74f) + scrollHintReserve;
            float maxBody = (IsRightRail ? HudRightRailStyle.QuestRailMaxHeight : ExpandedMaxHeight) - chromeH;
            float minBody = IsRightRail ? 86f : 92f;

            float body = 0f;
            if (any && _listRt != null)
            {
                float measured = _listRt.rect.height > 1f ? _listRt.rect.height : EstimateRowsHeight();
                body = Mathf.Clamp(measured, minBody, Mathf.Max(minBody, maxBody));
            }
            _lastBodyHeight = body;
            ApplyHeight(body);
            LockListWidth();
            FitRowsToContent();
            UpdateScrollHintVisibility();
        }

        public void ApplyRightInset()
        {
            if (this == null || _rt == null)
            {
                HudSafeArea.Changed -= ApplyRightInset;
                return;
            }

            float inset = HudSafeArea.RightInset;
            if (IsRightRail)
            {
                _rt.anchoredPosition = new Vector2(-(HudRightRailStyle.RightMargin + inset), -HudRightRailStyle.QuestRailTop);
                if (_canvasGroup != null)
                {
                    bool yield = HudRightRailStyle.YieldsToSidebar(inset);
                    _canvasGroup.alpha = yield ? 0f : 1f;
                    _canvasGroup.blocksRaycasts = !yield;
                    _canvasGroup.interactable = !yield;
                }
            }
            else
            {
                _rt.anchoredPosition = new Vector2(-12f - inset, -TopOffset);
            }
        }

        private void OnEnable()
        {
            HudSafeArea.Changed -= ApplyRightInset;
            HudSafeArea.Changed += ApplyRightInset;
            if (_rt != null) ApplyRightInset();
        }

        private void OnDisable()
        {
            HudSafeArea.Changed -= ApplyRightInset;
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
            HudSafeArea.Changed -= ApplyRightInset;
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

            if (_sceneObjectiveFallbackProvider != null && _boundSession != null)
            {
                _scenePollTimer -= Time.unscaledDeltaTime;
                if (_scenePollTimer <= 0f)
                {
                    _scenePollTimer = SceneObjectivePollInterval;
                    string nextObj = _sceneObjectiveFallbackProvider.Invoke();
                    if (!string.Equals(nextObj, _lastSceneObjectiveText, StringComparison.Ordinal))
                        Refresh(_boundSession);
                }
            }

            if (HudUiKit.CheapMotion || !_expanded) return;
            if (IsRightRail && !IsShown) return;

            _pulseTime += Time.unscaledDeltaTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_pulseTime * 3.6f);

            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (r == null || r.Root == null || !r.Root.activeSelf || !r.Entry.Ready) continue;
                if (r.ClaimButtonBg != null && r.ClaimButton.gameObject.activeSelf)
                {
                    r.ClaimButtonBg.color = Color.Lerp(
                        new Color(0.05f, 0.36f, 0.26f, 0.98f),
                        new Color(0.07f, 0.44f, 0.31f, 1.00f),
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

        private void BuildCosmicBackdrop()
        {
            float insetX = IsRightRail ? 4f : 6f;
            float insetBot = IsRightRail ? 4f : 6f;
            float insetTop = IsRightRail ? 5f : 6f;

            // 1) Base de vidro obsidiana translúcida profunda AAA (limpa, sem véu amarelado!)
            var bgGo = CreateStretch("ObsidianBackdrop", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var bgRt = (RectTransform)bgGo.transform;
            bgRt.offsetMin = new Vector2(insetX, insetBot);
            bgRt.offsetMax = new Vector2(-insetX, -insetTop);
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = IsRightRail
                ? new Color(0.016f, 0.036f, 0.082f, 0.91f)
                : new Color(0.018f, 0.042f, 0.094f, 0.92f);
            bgImg.raycastTarget = true;

            // 1b) Brilho atmosférico estelar sutil no topo interno
            var auraGo = CreateStretch("TopCosmicAura", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            var auraRt = (RectTransform)auraGo.transform;
            auraRt.offsetMin = new Vector2(insetX + 2f, -(IsRightRail ? 46f : 58f));
            auraRt.offsetMax = new Vector2(-(insetX + 2f), -(insetTop + 2f));
            var auraImg = auraGo.AddComponent<Image>();
            auraImg.color = new Color(0.08f, 0.28f, 0.54f, 0.16f);
            auraImg.raycastTarget = false;

            // 1c) Filete ciano-dourado fino na base interna
            var sheenGo = CreateStretch("BottomGoldSheen", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            var sheenRt = (RectTransform)sheenGo.transform;
            sheenRt.offsetMin = new Vector2(insetX + 14f, insetBot + 2f);
            sheenRt.offsetMax = new Vector2(-(insetX + 14f), insetBot + 3.5f);
            var sheenImg = sheenGo.AddComponent<Image>();
            sheenImg.color = new Color(0.32f, 0.80f, 0.98f, 0.28f);
            sheenImg.raycastTarget = false;
        }

        private void BuildCosmicFrameOverlay()
        {
            // 2) Moldura 9-slice exclusiva AAA (obsidiana + ouro escovado + fechos astrolábio ciano)
            var frameGo = CreateStretch("ChroniclesCosmicFrame", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var frameImg = frameGo.AddComponent<Image>();
            frameImg.raycastTarget = false;
            var frameSprite = LoadSlicedSprite(HudUiKit.TexChroniclesTrackerFrame, new Vector4(68f, 68f, 68f, 68f), ref _cachedFrameSprite);
            if (frameSprite != null)
            {
                frameImg.sprite = frameSprite;
                frameImg.type = Image.Type.Sliced;
                frameImg.pixelsPerUnitMultiplier = IsRightRail ? 2.15f : 1.75f;
                frameImg.color = Color.white;
            }
            else
            {
                // NUNCA desenhar retângulo preenchido sobre o texto! Fallback = 4 bordas metálicas finas + cantos ciano AAA.
                frameImg.enabled = false;
                BuildCrispPerimeterBorder(frameGo.transform, new Color(0.86f, 0.70f, 0.34f, 0.82f), new Color(0.34f, 0.86f, 1.00f, 0.85f));
            }
        }

        private static void BuildCrispPerimeterBorder(Transform parent, Color goldCol, Color cyanCol)
        {
            void AddEdge(string n, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color c)
            {
                var g = new GameObject(n, typeof(RectTransform), typeof(Image));
                g.transform.SetParent(parent, false);
                var rt = (RectTransform)g.transform;
                rt.anchorMin = aMin; rt.anchorMax = aMax;
                rt.offsetMin = oMin; rt.offsetMax = oMax;
                var img = g.GetComponent<Image>();
                img.color = c;
                img.raycastTarget = false;
            }
            // 4 filetes externos dourados (1.5px)
            AddEdge("BorderTop",    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(2f, -3.5f), new Vector2(-2f, -2f), goldCol);
            AddEdge("BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(2f, 2f),    new Vector2(-2f, 3.5f), goldCol);
            AddEdge("BorderLeft",   new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(2f, 2f),    new Vector2(3.5f, -2f), goldCol);
            AddEdge("BorderRight",  new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-3.5f, 2f), new Vector2(-2f, -2f), goldCol);
            // Núcleo energético ciano no topo e cantos
            AddEdge("TopCyanCrest", new Vector2(0.28f, 1f), new Vector2(0.72f, 1f), new Vector2(0f, -3.5f), new Vector2(0f, -1.5f), cyanCol);
            AddEdge("BotCyanCrest", new Vector2(0.34f, 0f), new Vector2(0.66f, 0f), new Vector2(0f, 1.5f),  new Vector2(0f, 3.5f), cyanCol);
        }

        private void BuildHeaderBar()
        {
            var header = CreateStretch("Header", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            var headerRt = (RectTransform)header.transform;
            if (IsRightRail)
            {
                headerRt.offsetMin = new Vector2(10f, -44f);
                headerRt.offsetMax = new Vector2(-10f, -9f);
            }
            else
            {
                headerRt.offsetMin = new Vector2(12f, -58f);
                headerRt.offsetMax = new Vector2(-12f, -10f);
            }

            // Faixa esculpida de cabeçalho AAA (obsidiana profunda + frisos dourados + pontas ciano)
            var barGo = new GameObject("HeaderRibbonArt", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(header.transform, false);
            var barRt = (RectTransform)barGo.transform;
            barRt.anchorMin = Vector2.zero;
            barRt.anchorMax = Vector2.one;
            barRt.offsetMin = Vector2.zero;
            barRt.offsetMax = Vector2.zero;
            var barImg = barGo.GetComponent<Image>();
            barImg.raycastTarget = false;
            var headerSprite = LoadSlicedSprite(HudUiKit.TexChroniclesHeaderBar, new Vector4(96f, 28f, 96f, 28f), ref _cachedHeaderSprite);
            if (headerSprite != null)
            {
                barImg.sprite = headerSprite;
                barImg.type = Image.Type.Sliced;
                barImg.pixelsPerUnitMultiplier = IsRightRail ? 2.40f : 1.85f;
                barImg.color = Color.white;
            }
            else
            {
                barImg.color = new Color(0.035f, 0.082f, 0.168f, 0.96f);
                var barOut = barGo.AddComponent<Outline>();
                barOut.effectColor = new Color(0.42f, 0.78f, 0.96f, 0.35f);
                barOut.effectDistance = new Vector2(1f, -1f);
            }

            // Área clicável no título para recolher/expandir
            var headerHitGo = new GameObject("HeaderCollapseHit", typeof(RectTransform), typeof(Image), typeof(Button));
            headerHitGo.transform.SetParent(header.transform, false);
            var hitRt = (RectTransform)headerHitGo.transform;
            hitRt.anchorMin = Vector2.zero;
            hitRt.anchorMax = Vector2.one;
            hitRt.offsetMin = Vector2.zero;
            hitRt.offsetMax = new Vector2(IsRightRail ? -60f : -72f, 0f);
            var hitImg = headerHitGo.GetComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0f);
            hitImg.raycastTarget = true;
            var hitBtn = headerHitGo.GetComponent<Button>();
            hitBtn.targetGraphic = hitImg;
            hitBtn.onClick.AddListener(ToggleExpanded);

            // Emblema Cósmico de Ouros à esquerda do título
            float titleLeftInset = IsRightRail ? 12f : 16f;
            var ourosSprite = LoadSimpleSprite(CosmicOurosEmblemResource, ref _cachedOurosSprite);
            if (ourosSprite != null)
            {
                float emblemSz = IsRightRail ? 16f : 18f;
                var embGo = new GameObject("HeaderCosmicEmblem", typeof(RectTransform), typeof(Image));
                embGo.transform.SetParent(header.transform, false);
                var embRt = (RectTransform)embGo.transform;
                embRt.anchorMin = new Vector2(0f, 0.5f);
                embRt.anchorMax = new Vector2(0f, 0.5f);
                embRt.pivot = new Vector2(0f, 0.5f);
                embRt.anchoredPosition = new Vector2(IsRightRail ? 10f : 13f, 0f);
                embRt.sizeDelta = new Vector2(emblemSz, emblemSz);
                var embImg = embGo.GetComponent<Image>();
                embImg.sprite = ourosSprite;
                embImg.preserveAspect = true;
                embImg.raycastTarget = false;
                titleLeftInset = (IsRightRail ? 10f : 13f) + emblemSz + 6f;
            }

            // Título principal em fonte cósmica estilizada AAA
            _headerTitle = CreateLabel(
                header.transform, "HeaderTitle", "CRÔNICAS DE ANU",
                IsRightRail ? 11 : 13, FontStyle.Bold, new Color(0.99f, 0.91f, 0.66f, 1f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(titleLeftInset, -10f),
                new Vector2(IsRightRail ? -128f : -150f, 10f),
                useDisplayFont: true);
            _headerTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            _headerTitle.verticalOverflow = VerticalWrapMode.Truncate;
            _headerTitle.resizeTextForBestFit = true;
            _headerTitle.resizeTextMinSize = 10;
            _headerTitle.resizeTextMaxSize = 13;

            // Pílula de status ao vivo ("1 PRONTA!" em esmeralda vibrante ou "2/5" em ouro)
            var badgeGo = new GameObject("HeaderStatusBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(header.transform, false);
            var bRt = (RectTransform)badgeGo.transform;
            bRt.anchorMin = new Vector2(1f, 0.5f);
            bRt.anchorMax = new Vector2(1f, 0.5f);
            bRt.pivot = new Vector2(1f, 0.5f);
            bRt.anchoredPosition = new Vector2(IsRightRail ? -62f : -76f, 0f);
            bRt.sizeDelta = new Vector2(IsRightRail ? 62f : 70f, IsRightRail ? 18f : 21f);
            _headerBadgeBg = badgeGo.GetComponent<Image>();
            _headerBadgeBg.color = new Color(0.06f, 0.30f, 0.24f, 0.96f);
            _headerBadgeBg.raycastTarget = false;
            var bOut = badgeGo.AddComponent<Outline>();
            bOut.effectColor = new Color(0.36f, 0.96f, 0.74f, 0.72f);
            bOut.effectDistance = new Vector2(1f, -1f);
            _headerBadgeText = CreateLabel(
                badgeGo.transform, "BadgeTxt", "", 10, FontStyle.Bold,
                new Color(0.92f, 1.00f, 0.96f, 1f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f));
            _headerBadgeText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _headerBadgeText.verticalOverflow = VerticalWrapMode.Truncate;
            _headerBadgeText.resizeTextForBestFit = true;
            _headerBadgeText.resizeTextMinSize = 8;
            _headerBadgeText.resizeTextMaxSize = 10;
            badgeGo.SetActive(false);

            // Botão [J] Diário completo
            var journalBtn = CreateHeaderPillButton(
                header.transform, "JournalBtn", "J",
                new Vector2(IsRightRail ? -34f : -44f, 0f),
                new Vector2(IsRightRail ? 23f : 26f, IsRightRail ? 21f : 24f),
                new Color(0.05f, 0.16f, 0.30f, 0.98f),
                new Color(0.38f, 0.86f, 1.00f, 0.86f),
                new Color(0.88f, 0.98f, 1.00f, 1f),
                IsRightRail ? 11 : 12,
                () =>
                {
                    if (_onOpenJournal != null) _onOpenJournal.Invoke();
                    else PlanetDiscover.Presentation.Input.GameplayUiRuntime.Instance?.ToggleJournal(_boundSession, "");
                });
            journalBtn.GetComponent<RectTransform>().SetAsLastSibling();

            // Botão Recolher/Expandir (▾ / ▸)
            var collapseBtn = CreateHeaderPillButton(
                header.transform, "CollapseBtn", "▾",
                new Vector2(IsRightRail ? -9f : -14f, 0f),
                new Vector2(IsRightRail ? 21f : 24f, IsRightRail ? 21f : 24f),
                new Color(0.06f, 0.11f, 0.20f, 0.98f),
                new Color(0.92f, 0.76f, 0.36f, 0.80f),
                new Color(0.99f, 0.91f, 0.66f, 1f),
                IsRightRail ? 12 : 14,
                ToggleExpanded);
            _chevron = collapseBtn.transform.Find("Lbl")?.GetComponent<Text>();

            // Linha divisória dourada com núcleo ciano abaixo do cabeçalho
            float divY = IsRightRail ? -47f : -62f;
            float divInsetX = IsRightRail ? 12f : 16f;
            var divGo = CreateStretch("HeaderDivider", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            var divRt = (RectTransform)divGo.transform;
            divRt.offsetMin = new Vector2(divInsetX, divY - 1f);
            divRt.offsetMax = new Vector2(-divInsetX, divY);
            var divImg = divGo.AddComponent<Image>();
            divImg.color = new Color(0.88f, 0.72f, 0.34f, 0.42f);
            divImg.raycastTarget = false;

            var divCoreGo = new GameObject("HeaderDividerCyanCore", typeof(RectTransform), typeof(Image));
            divCoreGo.transform.SetParent(divGo.transform, false);
            var divCoreRt = (RectTransform)divCoreGo.transform;
            divCoreRt.anchorMin = new Vector2(0.28f, 0f);
            divCoreRt.anchorMax = new Vector2(0.72f, 1f);
            divCoreRt.offsetMin = Vector2.zero;
            divCoreRt.offsetMax = Vector2.zero;
            var divCoreImg = divCoreGo.GetComponent<Image>();
            divCoreImg.color = new Color(0.36f, 0.90f, 1.00f, 0.75f);
            divCoreImg.raycastTarget = false;
        }

        private void BuildScrollableBody()
        {
            _bodyRt = (RectTransform)CreateStretch("Body", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f)).transform;
            if (IsRightRail)
            {
                _bodyRt.offsetMin = new Vector2(11f, 10f);
                _bodyRt.offsetMax = new Vector2(-11f, -50f);
            }
            else
            {
                _bodyRt.offsetMin = new Vector2(14f, 14f);
                _bodyRt.offsetMax = new Vector2(-14f, -68f);
            }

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

            _scrollRect = scrollGo.AddComponent<ScrollRect>();
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 32f;
            _scrollRect.onValueChanged.AddListener(_ => UpdateScrollHintVisibility());

            var listGo = new GameObject("List", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            listGo.transform.SetParent(scrollGo.transform, false);
            _listRt = (RectTransform)listGo.transform;
            _listRt.anchorMin = new Vector2(0f, 1f);
            _listRt.anchorMax = new Vector2(1f, 1f);
            _listRt.pivot = new Vector2(0f, 1f);
            _listRt.anchoredPosition = Vector2.zero;
            _listRt.sizeDelta = Vector2.zero;

            var vlg = listGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = IsRightRail ? 6f : 8f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.padding = IsRightRail ? new RectOffset(1, 1, 2, 4) : new RectOffset(2, 2, 2, 6);

            var fit = listGo.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scrollRect.content = _listRt;
            _scrollRect.viewport = srt;

            _emptyText = CreateLabel(_bodyRt, "EmptyState", "Nenhuma missão ativa no momento.", IsRightRail ? 11 : 12, FontStyle.Italic,
                HudQuestChrome.MutedText, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f));
            _emptyText.gameObject.SetActive(false);
        }

        private void BuildScrollHintBar()
        {
            if (!IsRightRail) return;
            // Rodapé dedicado e ancorado na base (NUNCA flutua por cima do texto/barra de progresso do último cartão!)
            _scrollHintGo = CreateStretch("ScrollHintPill", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            var hrt = (RectTransform)_scrollHintGo.transform;
            hrt.offsetMin = new Vector2(11f, 8f);
            hrt.offsetMax = new Vector2(-11f, 27f);
            var hbg = _scrollHintGo.AddComponent<Image>();
            hbg.color = new Color(0.032f, 0.086f, 0.180f, 0.96f);
            hbg.raycastTarget = true;
            var hout = _scrollHintGo.AddComponent<Outline>();
            hout.effectColor = new Color(0.36f, 0.84f, 1.00f, 0.55f);
            hout.effectDistance = new Vector2(1f, -1f);
            var hbtn = _scrollHintGo.AddComponent<Button>();
            hbtn.targetGraphic = hbg;
            hbtn.onClick.AddListener(() =>
            {
                if (_onOpenJournal != null) _onOpenJournal.Invoke();
                else PlanetDiscover.Presentation.Input.GameplayUiRuntime.Instance?.ToggleJournal(_boundSession, "");
            });
            _scrollHintText = CreateLabel(
                _scrollHintGo.transform, "ScrollHintTxt", "", 9, FontStyle.Bold,
                new Color(0.82f, 0.95f, 1.00f, 0.98f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f));
            _scrollHintGo.SetActive(false);
        }

        private void UpdateScrollHintVisibility()
        {
            if (_scrollHintGo == null || _scrollHintText == null) return;
            bool shouldShow = IsRightRail && _expanded && _lastEntryCount > 2;
            if (shouldShow && _scrollRect != null && _listRt != null && _bodyRt != null)
            {
                bool atBottom = _scrollRect.verticalNormalizedPosition <= 0.06f
                    && _listRt.rect.height > _bodyRt.rect.height + 6f;
                if (atBottom) shouldShow = false;
            }

            _scrollHintGo.SetActive(shouldShow);
            // Reserva faixa inferior limpa abaixo da ScrollView quando o rodapé está visível (0% sobreposição!)
            if (IsRightRail && _bodyRt != null)
            {
                float targetBottom = shouldShow ? 31f : 10f;
                if (Mathf.Abs(_bodyRt.offsetMin.y - targetBottom) > 0.5f)
                    _bodyRt.offsetMin = new Vector2(_bodyRt.offsetMin.x, targetBottom);
            }
            if (!shouldShow) return;

            int extra = Mathf.Max(1, _lastEntryCount - 2);
            _scrollHintText.text = extra == 1
                ? "▾ +1 missão · role ou clique [J]"
                : $"▾ +{extra} missões · role ou clique [J]";
        }

        private void BuildInlineToastBanner()
        {
            _inlineToastGo = CreateStretch("InlineClaimToast", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            var trt = (RectTransform)_inlineToastGo.transform;
            trt.offsetMin = new Vector2(IsRightRail ? 12f : 16f, IsRightRail ? 9f : 12f);
            trt.offsetMax = new Vector2(IsRightRail ? -12f : -16f, IsRightRail ? 37f : 44f);
            var bg = _inlineToastGo.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.24f, 0.18f, 0.96f);
            bg.raycastTarget = false;
            var outl = _inlineToastGo.AddComponent<Outline>();
            outl.effectColor = new Color(0.36f, 0.96f, 0.74f, 0.80f);
            outl.effectDistance = new Vector2(1f, -1f);
            _inlineToastText = CreateLabel(
                _inlineToastGo.transform, "ToastTxt", "", IsRightRail ? 10 : 11, FontStyle.Bold,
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
            le.minHeight = IsRightRail ? 62f : 84f;
            le.preferredHeight = IsRightRail ? 70f : 92f;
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
            tagRt.anchoredPosition = new Vector2(IsRightRail ? 9f : 12f, IsRightRail ? -5f : -7f);
            tagRt.sizeDelta = new Vector2(IsRightRail ? 128f : 142f, IsRightRail ? 15f : 18f);
            var tagBg = tagGo.GetComponent<Image>();
            tagBg.color = new Color(0.08f, 0.16f, 0.28f, 0.90f);
            tagBg.raycastTarget = false;
            var tagLbl = CreateLabel(
                tagGo.transform, "TagLbl", "DIÁRIA", IsRightRail ? 9 : 10, FontStyle.Bold,
                HudQuestChrome.SecondaryTitle, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(5f, 0f), new Vector2(-4f, 0f));

            // 2a) Pílula de Progresso (topo-direito, quando ainda não é resgate direto)
            var progBgGo = new GameObject("ProgressPill", typeof(RectTransform), typeof(Image));
            progBgGo.transform.SetParent(go.transform, false);
            var pRt = (RectTransform)progBgGo.transform;
            pRt.anchorMin = new Vector2(1f, 1f);
            pRt.anchorMax = new Vector2(1f, 1f);
            pRt.pivot = new Vector2(1f, 1f);
            pRt.anchoredPosition = new Vector2(IsRightRail ? -7f : -9f, IsRightRail ? -4f : -6f);
            pRt.sizeDelta = new Vector2(IsRightRail ? 52f : 64f, IsRightRail ? 17f : 20f);
            var progBg = progBgGo.GetComponent<Image>();
            progBg.color = new Color(0.04f, 0.10f, 0.20f, 0.94f);
            progBg.raycastTarget = false;
            var progLbl = CreateLabel(
                progBgGo.transform, "Progress", "0/1", IsRightRail ? 10 : 11, FontStyle.Bold,
                HudQuestChrome.MainTitle, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // 2b) Botão Interativo "✦ RESGATAR" (topo-direito, quando missão pronta!)
            var claimGo = new GameObject("ClaimBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            claimGo.transform.SetParent(go.transform, false);
            var cRt = (RectTransform)claimGo.transform;
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(IsRightRail ? -6f : -8f, IsRightRail ? -4f : -5f);
            cRt.sizeDelta = new Vector2(IsRightRail ? 88f : 98f, IsRightRail ? 19f : 22f);
            var claimBg = claimGo.GetComponent<Image>();
            claimBg.color = new Color(0.07f, 0.44f, 0.31f, 0.98f);
            claimBg.raycastTarget = true;
            var claimOut = claimGo.AddComponent<Outline>();
            claimOut.effectColor = new Color(0.48f, 1.00f, 0.80f, 0.85f);
            claimOut.effectDistance = new Vector2(1f, -1f);
            var claimBtn = claimGo.GetComponent<Button>();
            claimBtn.targetGraphic = claimBg;
            var claimLbl = CreateLabel(
                claimGo.transform, "ClaimLbl", "✦ RESGATAR", 10, FontStyle.Bold,
                new Color(0.96f, 1.00f, 0.96f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(2f, -8.5f), new Vector2(-2f, 8.5f));
            claimLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            claimLbl.verticalOverflow = VerticalWrapMode.Truncate;
            claimLbl.resizeTextForBestFit = true;
            claimLbl.resizeTextMinSize = 8;
            claimLbl.resizeTextMaxSize = 10;
            claimGo.SetActive(false);

            // 3) Título da Missão (limpo, legível, sem reticências)
            var title = CreateLabel(
                go.transform, "Title", "", IsRightRail ? 11 : 13, FontStyle.Bold, HudQuestChrome.MainTitle, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(IsRightRail ? 9f : 12f, -46f),
                new Vector2(IsRightRail ? -8f : -10f, -24f));
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.lineSpacing = IsRightRail ? 1.04f : 1.08f;
            ((RectTransform)title.transform).pivot = new Vector2(0f, 1f);

            // 4) Descrição do Objetivo (cor prata-azulada de altíssima leitura)
            var obj = CreateLabel(
                go.transform, "Objective", "", IsRightRail ? 10 : 12, FontStyle.Normal, HudQuestChrome.BodyText, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(IsRightRail ? 9f : 12f, -80f),
                new Vector2(IsRightRail ? -8f : -10f, -42f));
            obj.horizontalOverflow = HorizontalWrapMode.Wrap;
            obj.verticalOverflow = VerticalWrapMode.Overflow;
            obj.lineSpacing = IsRightRail ? 1.08f : 1.15f;
            ((RectTransform)obj.transform).pivot = new Vector2(0f, 1f);

            // 5) Rodapé do Cartão: Barra de Progresso fina + Prévia de Recompensa
            var footerGo = new GameObject("Footer", typeof(RectTransform));
            footerGo.transform.SetParent(go.transform, false);
            var fRt = (RectTransform)footerGo.transform;
            fRt.anchorMin = new Vector2(0f, 1f);
            fRt.anchorMax = new Vector2(1f, 1f);
            fRt.pivot = new Vector2(0f, 1f);
            fRt.offsetMin = new Vector2(IsRightRail ? 9f : 12f, -96f);
            fRt.offsetMax = new Vector2(IsRightRail ? -8f : -10f, -78f);

            var railGo = new GameObject("BarRail", typeof(RectTransform), typeof(Image));
            railGo.transform.SetParent(footerGo.transform, false);
            var railRt = (RectTransform)railGo.transform;
            railRt.anchorMin = new Vector2(0f, 0.5f);
            railRt.anchorMax = new Vector2(0.50f, 0.5f);
            railRt.pivot = new Vector2(0f, 0.5f);
            railRt.sizeDelta = new Vector2(0f, IsRightRail ? 4f : 5f);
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
                footerGo.transform, "RewardHint", "", IsRightRail ? 9 : 10, FontStyle.Bold,
                HudQuestChrome.RewardText, TextAnchor.MiddleRight,
                new Vector2(0.50f, 0f), new Vector2(1f, 1f), new Vector2(4f, 0f), Vector2.zero);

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
            float maxTagW = IsRightRail ? 166f : 176f;
            float tagH = IsRightRail ? 15f : 17f;
            tagRt.sizeDelta = new Vector2(Mathf.Clamp(row.TagLabel.preferredWidth + 14f, 68f, maxTagW), tagH);

            bool showClaimBtn = isReady && (entry.CanDirectClaim || entry.Category == HudQuestCategory.MainStory);
            row.ClaimButton.gameObject.SetActive(showClaimBtn);
            if (showClaimBtn)
            {
                row.ClaimButtonLabel.text = entry.CanDirectClaim ? "✦ RESGATAR" : "✦ CONCLUIR";
                row.ClaimButtonBg.color = entry.CanDirectClaim
                    ? new Color(0.07f, 0.44f, 0.31f, 0.98f)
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
            string rewardText = IsRightRail
                ? HudQuestTrackerModel.FormatCompactRewardHint(entry.RewardHint)
                : entry.RewardHint;
            bool hasReward = !string.IsNullOrWhiteSpace(rewardText);
            row.FooterGo.SetActive(hasBar || hasReward);
            if (hasBar || hasReward)
            {
                row.BarRail.gameObject.SetActive(hasBar);
                if (hasBar)
                {
                    row.BarFill.fillAmount = entry.ProgressRatio;
                    row.BarFill.color = accentCol;
                    var railRt = (RectTransform)row.BarRail.transform;
                    float split = IsRightRail ? 0.44f : 0.52f;
                    railRt.anchorMax = new Vector2(hasReward ? split : 1.0f, 0.5f);
                }
                row.RewardLabel.gameObject.SetActive(hasReward);
                if (hasReward)
                {
                    row.RewardLabel.text = $"✦ {rewardText}";
                    var rewRt = (RectTransform)row.RewardLabel.transform;
                    float rewMin = IsRightRail ? 0.46f : 0.53f;
                    rewRt.anchorMin = new Vector2(hasBar ? rewMin : 0f, 0f);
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
            float badgeH = IsRightRail ? 17f : 18f;
            int readyCount = HudQuestTrackerModel.CountReadyToClaim(entries);
            if (readyCount > 0)
            {
                _headerBadgeBg.gameObject.SetActive(true);
                _headerBadgeBg.color = new Color(0.07f, 0.44f, 0.32f, 0.96f);
                _headerBadgeText.color = new Color(0.86f, 1.00f, 0.94f, 1f);
                _headerBadgeText.text = readyCount == 1 ? "1 PRONTA!" : $"{readyCount} PRONTAS";
                ((RectTransform)_headerBadgeBg.transform).sizeDelta = new Vector2(IsRightRail ? 62f : 70f, badgeH);
                return;
            }

            if (session?.DailyMissions != null && session.DailyMissions.TodayMissions != null && session.DailyMissions.TodayMissions.Count > 0)
            {
                _headerBadgeBg.gameObject.SetActive(true);
                _headerBadgeBg.color = new Color(0.08f, 0.14f, 0.25f, 0.92f);
                _headerBadgeText.color = new Color(0.95f, 0.85f, 0.56f, 1f);
                _headerBadgeText.text = $"{session.DailyMissions.ClaimedCountToday}/{session.DailyMissions.TodayMissions.Count}";
                ((RectTransform)_headerBadgeBg.transform).sizeDelta = new Vector2(IsRightRail ? 34f : 36f, badgeH);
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
            float padL = IsRightRail ? 9f : 11f;
            float padR = IsRightRail ? -8f : -10f;
            float topRowH = IsRightRail ? 23f : 28f;
            float titleGap = IsRightRail ? 2f : 4f;
            float objGap = IsRightRail ? 4f : 6f;
            float footerH = IsRightRail ? 13f : 14f;
            float footerStep = IsRightRail ? 14f : 16f;
            float bottomPad = IsRightRail ? 5f : 7f;

            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                if (row == null || row.Root == null || !row.Root.activeSelf) continue;

                float y = topRowH;

                var titleRt = (RectTransform)row.Title.transform;
                titleRt.anchorMin = new Vector2(0f, 1f);
                titleRt.anchorMax = new Vector2(1f, 1f);
                titleRt.pivot = new Vector2(0f, 1f);
                titleRt.offsetMin = new Vector2(padL, titleRt.offsetMin.y);
                titleRt.offsetMax = new Vector2(padR, -y);
                float titleH = Mathf.Max(IsRightRail ? 14f : 16f, row.Title.preferredHeight);
                titleRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, titleH);
                y += titleH + titleGap;

                var objRt = (RectTransform)row.Objective.transform;
                objRt.anchorMin = new Vector2(0f, 1f);
                objRt.anchorMax = new Vector2(1f, 1f);
                objRt.pivot = new Vector2(0f, 1f);
                objRt.offsetMin = new Vector2(padL, objRt.offsetMin.y);
                objRt.offsetMax = new Vector2(padR, -y);
                float objH = string.IsNullOrEmpty(row.Objective.text) ? 0f : Mathf.Max(IsRightRail ? 12f : 14f, row.Objective.preferredHeight);
                objRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, objH);
                if (objH > 0f) y += objH + objGap;

                if (row.FooterGo.activeSelf)
                {
                    var fRt = (RectTransform)row.FooterGo.transform;
                    fRt.offsetMin = new Vector2(padL, -(y + footerH));
                    fRt.offsetMax = new Vector2(padR, -y);
                    y += footerStep;
                }

                float totalH = y + bottomPad;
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
            float sum = IsRightRail ? 16f : 8f;
            float gap = IsRightRail ? 5f : 7f;
            float fallback = IsRightRail ? 68f : 82f;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Root != null && _rows[i].Root.activeSelf)
                {
                    var le = _rows[i].Root.GetComponent<LayoutElement>();
                    sum += (le != null ? le.preferredHeight : fallback) + gap;
                }
            }
            return sum;
        }

        private void ApplyHeight(float bodyHeight)
        {
            if (_rt == null) return;
            if (IsRightRail)
            {
                float scrollHintReserve = (_expanded && _lastEntryCount > 2) ? 21f : 0f;
                float h = _expanded
                    ? Mathf.Clamp(bodyHeight + 62f + scrollHintReserve, HudRightRailStyle.QuestRailMinHeight, HudRightRailStyle.QuestRailMaxHeight)
                    : HudRightRailStyle.QuestRailCollapsedHeight;
                _rt.sizeDelta = new Vector2(HudRightRailStyle.QuestRailWidth, h);
            }
            else
            {
                float h = _expanded
                    ? Mathf.Clamp(bodyHeight + 80f, ExpandedMinHeight, ExpandedMaxHeight)
                    : CollapsedHeight;
                _rt.sizeDelta = new Vector2(DefaultWidth, h);
            }
        }

        private static Sprite LoadSimpleSprite(string resourcePath, ref Sprite cache)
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
            cache = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            return cache;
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
