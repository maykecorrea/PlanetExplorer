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

        private static readonly Color GlassBgRail = new Color(0.031f, 0.031f, 0.035f, 0.72f);
        private static readonly Color GlassBgWide = new Color(0.031f, 0.031f, 0.035f, 0.80f);
        private static readonly Color HairlineNeutral = new Color(1f, 1f, 1f, 0.08f);
        private static readonly Color HairlineSubtle = new Color(1f, 1f, 1f, 0.14f);
        private static readonly Color HairlineTopGold = new Color(1f, 0.859f, 0.478f, 0.34f);
        private static readonly Color HeaderTitleIvory = new Color(0.961f, 0.949f, 0.918f, 1f);
        private static readonly Color HeaderPillBg = new Color(0.055f, 0.055f, 0.059f, 0.88f);
        private static readonly Color RowNormalBg = new Color(0.055f, 0.055f, 0.063f, 0.42f);
        private static readonly Color RowReadyBg = new Color(0.059f, 0.090f, 0.067f, 0.62f);
        private static readonly Color ChipNeutralBg = new Color(0.06f, 0.06f, 0.07f, 0.85f);
        private static readonly Color MintText = new Color(0.431f, 0.906f, 0.718f, 1f);
        private static readonly Color MintHairline = new Color(0.431f, 0.906f, 0.718f, 0.45f);
        private static readonly Color ClaimMintBorder = new Color(0.431f, 0.906f, 0.718f, 0.78f);
        private static readonly Color ClaimMintText = new Color(0.910f, 1.000f, 0.961f, 1f);
        private static readonly Color ClaimEmeraldBg = new Color(0.062f, 0.098f, 0.071f, 0.94f);
        private static readonly Color ClaimEmeraldBgPulse = new Color(0.078f, 0.132f, 0.086f, 0.98f);
        private static readonly Color ClaimGoldBg = new Color(0.14f, 0.11f, 0.05f, 0.94f);
        private static readonly Color ClaimGoldBgPulse = new Color(0.19f, 0.15f, 0.06f, 0.98f);
        private static readonly Color ClaimGoldBorder = new Color(1f, 0.859f, 0.478f, 0.72f);

        private static Sprite _cachedFrameSprite;
        private static Sprite _cachedHeaderSprite;
        private static Sprite _cachedOurosSprite;

        private HudQuestTrackerPlacement _placement = HudQuestTrackerPlacement.TopRightWide;
        private CanvasGroup _canvasGroup;
        private ScrollRect _scrollRect;
        private Font _bodyFont;
        private Font _displayFont;
        private RectTransform _rt;
        private RectTransform _headerRt;
        private GameObject _headerDividerGo;
        private RectTransform _bodyRt;
        private RectTransform _listRt;
        private Text _headerTitle;
        private Image _headerBadgeBg;
        private Outline _headerBadgeOutline;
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
        private bool _isClaiming;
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
            public Outline ClaimButtonOutline;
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
            if (_headerDividerGo != null) _headerDividerGo.SetActive(_expanded);
            if (_headerRt != null)
            {
                if (IsRightRail)
                {
                    float top = _expanded ? 0f : -10f;
                    _headerRt.offsetMin = new Vector2(0f, top - 32f);
                    _headerRt.offsetMax = new Vector2(0f, top);
                }
                else
                {
                    float top = _expanded ? 0f : -13f;
                    _headerRt.offsetMin = new Vector2(0f, top - 40f);
                    _headerRt.offsetMax = new Vector2(0f, top);
                }
            }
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

            float scrollHintReserve = (IsRightRail && _expanded && _lastEntryCount > 2) ? 14f : 0f;
            float chromeH = (IsRightRail ? 42f : 56f) + scrollHintReserve;
            float maxBody = (IsRightRail ? HudRightRailStyle.QuestRailMaxHeight : ExpandedMaxHeight) - chromeH;
            float minBody = IsRightRail ? Mathf.Max(80f, HudRightRailStyle.QuestRailMinHeight - chromeH) : 92f;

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
                    r.ClaimButtonBg.color = r.Entry.CanDirectClaim
                        ? Color.Lerp(ClaimEmeraldBg, ClaimEmeraldBgPulse, pulse)
                        : Color.Lerp(ClaimGoldBg, ClaimGoldBgPulse, pulse);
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
        // CONSTRUÇÃO DA MOLDURA OBSIDIANA LIMPA & CABEÇALHO SEGURO
        // =========================================================================

        private void BuildCosmicBackdrop()
        {
            // 1) Vidro obsidiana neutro translúcido (zero tom azulado!)
            var bgGo = CreateStretch("ObsidianBackdrop", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = IsRightRail ? GlassBgRail : GlassBgWide;
            bgImg.raycastTarget = true;

            // 1b) Mantém filho nomeado TopCosmicAura neutro/invisível para compatibilidade (zero brilho azul)
            var auraGo = CreateStretch("TopCosmicAura", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            var auraRt = (RectTransform)auraGo.transform;
            auraRt.offsetMin = new Vector2(0f, -(IsRightRail ? 32f : 40f));
            auraRt.offsetMax = Vector2.zero;
            var auraImg = auraGo.AddComponent<Image>();
            auraImg.color = new Color(0.031f, 0.031f, 0.035f, 0f);
            auraImg.enabled = false;
            auraImg.raycastTarget = false;

            // 1c) Filete inferior desativado para manter o painel leve e limpo
            var sheenGo = CreateStretch("BottomGoldSheen", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            var sheenRt = (RectTransform)sheenGo.transform;
            sheenRt.offsetMin = new Vector2(8f, 1f);
            sheenRt.offsetMax = new Vector2(-8f, 2f);
            var sheenImg = sheenGo.AddComponent<Image>();
            sheenImg.color = new Color(1f, 0.859f, 0.478f, 0f);
            sheenImg.enabled = false;
            sheenImg.raycastTarget = false;
        }

        private void BuildCosmicFrameOverlay()
        {
            // 2) Mantém referência à textura 9-slice, mas desativa pixels pesados azul/ouro em prol de hairline 1px limpa
            var frameGo = CreateStretch("ChroniclesCosmicFrame", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var frameImg = frameGo.AddComponent<Image>();
            frameImg.raycastTarget = false;
            var frameSprite = LoadSlicedSprite(HudUiKit.TexChroniclesTrackerFrame, new Vector4(68f, 68f, 68f, 68f), ref _cachedFrameSprite);
            if (frameSprite != null)
            {
                frameImg.sprite = frameSprite;
                frameImg.type = Image.Type.Sliced;
                frameImg.pixelsPerUnitMultiplier = IsRightRail ? 2.15f : 1.75f;
            }
            frameImg.color = new Color(1f, 1f, 1f, 0f);
            frameImg.enabled = false;

            BuildHairlinePerimeterBorder(frameGo.transform, HairlineNeutral, HairlineTopGold);
        }

        private static void BuildHairlinePerimeterBorder(Transform parent, Color neutralHairline, Color topGoldHairline)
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
            AddEdge("BorderTop",    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1f), new Vector2(0f, 0f), topGoldHairline);
            AddEdge("BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),  new Vector2(0f, 1f), neutralHairline);
            AddEdge("BorderLeft",   new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 1f),  new Vector2(1f, -1f), neutralHairline);
            AddEdge("BorderRight",  new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-1f, 1f), new Vector2(0f, -1f), neutralHairline);
        }

        private void BuildHeaderBar()
        {
            var header = CreateStretch("Header", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            _headerRt = (RectTransform)header.transform;
            if (IsRightRail)
            {
                _headerRt.offsetMin = new Vector2(0f, -32f);
                _headerRt.offsetMax = Vector2.zero;
            }
            else
            {
                _headerRt.offsetMin = new Vector2(0f, -40f);
                _headerRt.offsetMax = Vector2.zero;
            }

            // Mantém referência à textura do cabeçalho, mas desativa o fundo azul-escuro para glass minimalista limpo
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
            }
            barImg.color = new Color(0.031f, 0.031f, 0.035f, 0f);
            barImg.enabled = false;

            // Área clicável no título para recolher/expandir
            var headerHitGo = new GameObject("HeaderCollapseHit", typeof(RectTransform), typeof(Image), typeof(Button));
            headerHitGo.transform.SetParent(header.transform, false);
            var hitRt = (RectTransform)headerHitGo.transform;
            hitRt.anchorMin = Vector2.zero;
            hitRt.anchorMax = Vector2.one;
            hitRt.offsetMin = Vector2.zero;
            hitRt.offsetMax = new Vector2(IsRightRail ? -56f : -68f, 0f);
            var hitImg = headerHitGo.GetComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0f);
            hitImg.raycastTarget = true;
            var hitBtn = headerHitGo.GetComponent<Button>();
            hitBtn.targetGraphic = hitImg;
            hitBtn.onClick.AddListener(ToggleExpanded);

            // Emblema Cósmico de Ouros discreto (14px) à esquerda do título
            float titleLeftInset = IsRightRail ? 10f : 12f;
            var ourosSprite = LoadSimpleSprite(CosmicOurosEmblemResource, ref _cachedOurosSprite);
            if (ourosSprite != null)
            {
                float emblemSz = IsRightRail ? 14f : 16f;
                var embGo = new GameObject("HeaderCosmicEmblem", typeof(RectTransform), typeof(Image));
                embGo.transform.SetParent(header.transform, false);
                var embRt = (RectTransform)embGo.transform;
                embRt.anchorMin = new Vector2(0f, 0.5f);
                embRt.anchorMax = new Vector2(0f, 0.5f);
                embRt.pivot = new Vector2(0f, 0.5f);
                embRt.anchoredPosition = new Vector2(IsRightRail ? 10f : 12f, 0f);
                embRt.sizeDelta = new Vector2(emblemSz, emblemSz);
                var embImg = embGo.GetComponent<Image>();
                embImg.sprite = ourosSprite;
                embImg.preserveAspect = true;
                embImg.raycastTarget = false;
                titleLeftInset = (IsRightRail ? 10f : 12f) + emblemSz + 6f;
            }

            // Título principal limpo em marfim quente (#F5F2EA)
            _headerTitle = CreateLabel(
                header.transform, "HeaderTitle", "CRÔNICAS DE ANU",
                IsRightRail ? 11 : 12, FontStyle.Bold, HeaderTitleIvory, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(titleLeftInset, -10f),
                new Vector2(IsRightRail ? -122f : -144f, 10f),
                useDisplayFont: true);
            _headerTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            _headerTitle.verticalOverflow = VerticalWrapMode.Truncate;
            _headerTitle.resizeTextForBestFit = true;
            _headerTitle.resizeTextMinSize = 9;
            _headerTitle.resizeTextMaxSize = 12;

            // Badge discreto de status ("1 PRONTA" em menta sobre obsidiana, ou "0/5" em ouro suave)
            var badgeGo = new GameObject("HeaderStatusBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(header.transform, false);
            var bRt = (RectTransform)badgeGo.transform;
            bRt.anchorMin = new Vector2(1f, 0.5f);
            bRt.anchorMax = new Vector2(1f, 0.5f);
            bRt.pivot = new Vector2(1f, 0.5f);
            bRt.anchoredPosition = new Vector2(IsRightRail ? -60f : -72f, 0f);
            bRt.sizeDelta = new Vector2(IsRightRail ? 58f : 66f, IsRightRail ? 17f : 19f);
            _headerBadgeBg = badgeGo.GetComponent<Image>();
            _headerBadgeBg.color = GlassBgRail;
            _headerBadgeBg.raycastTarget = false;
            _headerBadgeOutline = badgeGo.AddComponent<Outline>();
            _headerBadgeOutline.effectColor = MintHairline;
            _headerBadgeOutline.effectDistance = new Vector2(1f, -1f);
            _headerBadgeText = CreateLabel(
                badgeGo.transform, "BadgeTxt", "", 9, FontStyle.Bold,
                MintText, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f));
            _headerBadgeText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _headerBadgeText.verticalOverflow = VerticalWrapMode.Truncate;
            _headerBadgeText.resizeTextForBestFit = true;
            _headerBadgeText.resizeTextMinSize = 8;
            _headerBadgeText.resizeTextMaxSize = 9;
            badgeGo.SetActive(false);

            // Botão [J] Diário completo (obsidiana limpa + hairline dourada suave)
            var journalBtn = CreateHeaderPillButton(
                header.transform, "JournalBtn", "J",
                new Vector2(IsRightRail ? -33f : -40f, 0f),
                new Vector2(IsRightRail ? 22f : 26f, IsRightRail ? 20f : 22f),
                HeaderPillBg,
                HairlineTopGold,
                HeaderTitleIvory,
                IsRightRail ? 10 : 11,
                () =>
                {
                    if (_onOpenJournal != null) _onOpenJournal.Invoke();
                    else PlanetDiscover.Presentation.Input.GameplayUiRuntime.Instance?.ToggleJournal(_boundSession, "");
                });
            journalBtn.GetComponent<RectTransform>().SetAsLastSibling();

            // Botão Recolher/Expandir (▾ / ▸) em obsidiana limpa
            var collapseBtn = CreateHeaderPillButton(
                header.transform, "CollapseBtn", "▾",
                new Vector2(IsRightRail ? -9f : -12f, 0f),
                new Vector2(IsRightRail ? 20f : 24f, IsRightRail ? 20f : 22f),
                HeaderPillBg,
                HairlineSubtle,
                HeaderTitleIvory,
                IsRightRail ? 11 : 12,
                ToggleExpanded);
            _chevron = collapseBtn.transform.Find("Lbl")?.GetComponent<Text>();

            // Linha divisória 1px neutra sutil abaixo do cabeçalho
            float divY = IsRightRail ? -32f : -40f;
            float divInsetX = IsRightRail ? 8f : 10f;
            _headerDividerGo = CreateStretch("HeaderDivider", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            var divRt = (RectTransform)_headerDividerGo.transform;
            divRt.offsetMin = new Vector2(divInsetX, divY - 1f);
            divRt.offsetMax = new Vector2(-divInsetX, divY);
            var divImg = _headerDividerGo.AddComponent<Image>();
            divImg.color = new Color(1f, 1f, 1f, 0.07f);
            divImg.raycastTarget = false;

            var divCoreGo = new GameObject("HeaderDividerCyanCore", typeof(RectTransform), typeof(Image));
            divCoreGo.transform.SetParent(_headerDividerGo.transform, false);
            var divCoreRt = (RectTransform)divCoreGo.transform;
            divCoreRt.anchorMin = new Vector2(0.28f, 0f);
            divCoreRt.anchorMax = new Vector2(0.72f, 1f);
            divCoreRt.offsetMin = Vector2.zero;
            divCoreRt.offsetMax = Vector2.zero;
            var divCoreImg = divCoreGo.GetComponent<Image>();
            divCoreImg.color = new Color(1f, 1f, 1f, 0f);
            divCoreImg.enabled = false;
            divCoreImg.raycastTarget = false;
        }

        private void BuildScrollableBody()
        {
            _bodyRt = (RectTransform)CreateStretch("Body", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f)).transform;
            if (IsRightRail)
            {
                _bodyRt.offsetMin = new Vector2(6f, 6f);
                _bodyRt.offsetMax = new Vector2(-6f, -36f);
            }
            else
            {
                _bodyRt.offsetMin = new Vector2(10f, 10f);
                _bodyRt.offsetMax = new Vector2(-10f, -46f);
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
            vlg.spacing = IsRightRail ? 4f : 6f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.padding = IsRightRail ? new RectOffset(0, 0, 2, 2) : new RectOffset(0, 0, 2, 4);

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
            // Rodapé fino (18px), translúcido e sem borda para máxima leveza e zero corte nos cartões
            _scrollHintGo = CreateStretch("ScrollHintPill", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            var hrt = (RectTransform)_scrollHintGo.transform;
            hrt.offsetMin = new Vector2(0f, 0f);
            hrt.offsetMax = new Vector2(0f, 18f);
            var hbg = _scrollHintGo.AddComponent<Image>();
            hbg.color = new Color(0.031f, 0.031f, 0.035f, 0.28f);
            hbg.raycastTarget = true;
            var hbtn = _scrollHintGo.AddComponent<Button>();
            hbtn.targetGraphic = hbg;
            var hColors = hbtn.colors;
            hColors.normalColor = Color.white;
            hColors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            hColors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            hbtn.colors = hColors;
            hbtn.onClick.AddListener(() =>
            {
                if (_onOpenJournal != null) _onOpenJournal.Invoke();
                else PlanetDiscover.Presentation.Input.GameplayUiRuntime.Instance?.ToggleJournal(_boundSession, "");
            });
            _scrollHintText = CreateLabel(
                _scrollHintGo.transform, "ScrollHintTxt", "", 9, FontStyle.Normal,
                new Color(0.82f, 0.81f, 0.78f, 0.82f), TextAnchor.MiddleCenter,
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
            // Reserva faixa inferior exata (18px rodapé + 2px folga) abaixo da ScrollView
            if (IsRightRail && _bodyRt != null)
            {
                float targetBottom = shouldShow ? 20f : 6f;
                if (Mathf.Abs(_bodyRt.offsetMin.y - targetBottom) > 0.5f)
                    _bodyRt.offsetMin = new Vector2(_bodyRt.offsetMin.x, targetBottom);
            }
            if (!shouldShow) return;

            int extra = Mathf.Max(1, _lastEntryCount - 2);
            _scrollHintText.text = extra == 1
                ? "▾ +1 missão · role ou [J]"
                : $"▾ +{extra} missões · role ou [J]";
        }

        private void BuildInlineToastBanner()
        {
            _inlineToastGo = CreateStretch("InlineClaimToast", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            var trt = (RectTransform)_inlineToastGo.transform;
            trt.offsetMin = new Vector2(IsRightRail ? 8f : 12f, IsRightRail ? 6f : 10f);
            trt.offsetMax = new Vector2(IsRightRail ? -8f : -12f, IsRightRail ? 30f : 38f);
            var bg = _inlineToastGo.AddComponent<Image>();
            bg.color = new Color(0.055f, 0.086f, 0.065f, 0.96f);
            bg.raycastTarget = false;
            var outl = _inlineToastGo.AddComponent<Outline>();
            outl.effectColor = new Color(0.431f, 0.906f, 0.718f, 0.55f);
            outl.effectDistance = new Vector2(1f, -1f);
            _inlineToastText = CreateLabel(
                _inlineToastGo.transform, "ToastTxt", "", IsRightRail ? 10 : 11, FontStyle.Bold,
                ClaimMintText, TextAnchor.MiddleCenter,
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
            le.minHeight = IsRightRail ? 52f : 72f;
            le.preferredHeight = IsRightRail ? 64f : 80f;
            le.flexibleWidth = 1f;

            var cardBg = go.GetComponent<Image>();
            cardBg.color = RowNormalBg;
            cardBg.raycastTarget = false;

            // Bordas superior/inferior desativadas para linhas limpas e respiráveis (mantém referências nulas/limpas)
            var topLine = CreateEdgeLine(go.transform, "TopLine", top: true);
            topLine.color = Color.clear;
            topLine.enabled = false;
            var botLine = CreateEdgeLine(go.transform, "BottomLine", top: false);
            botLine.color = Color.clear;
            botLine.enabled = false;

            // Única barra lateral esquerda fina e nítida (2px)
            var accentGo = new GameObject("Accent", typeof(RectTransform), typeof(Image));
            accentGo.transform.SetParent(go.transform, false);
            var art = (RectTransform)accentGo.transform;
            art.anchorMin = new Vector2(0f, 0f);
            art.anchorMax = new Vector2(0f, 1f);
            art.pivot = new Vector2(0f, 0.5f);
            art.offsetMin = Vector2.zero;
            art.offsetMax = new Vector2(2f, 0f);
            var accentImg = accentGo.GetComponent<Image>();
            accentImg.raycastTarget = false;

            // 1) Tag de Categoria (topo-esquerdo, obsidiana neutra + acento no texto)
            var tagGo = new GameObject("CategoryTag", typeof(RectTransform), typeof(Image));
            tagGo.transform.SetParent(go.transform, false);
            var tagRt = (RectTransform)tagGo.transform;
            tagRt.anchorMin = new Vector2(0f, 1f);
            tagRt.anchorMax = new Vector2(0f, 1f);
            tagRt.pivot = new Vector2(0f, 1f);
            tagRt.anchoredPosition = new Vector2(IsRightRail ? 8f : 11f, -4f);
            tagRt.sizeDelta = new Vector2(IsRightRail ? 128f : 142f, IsRightRail ? 15f : 17f);
            var tagBg = tagGo.GetComponent<Image>();
            tagBg.color = ChipNeutralBg;
            tagBg.raycastTarget = false;
            var tagLbl = CreateLabel(
                tagGo.transform, "TagLbl", "DIÁRIA", IsRightRail ? 9 : 10, FontStyle.Bold,
                HudQuestChrome.SecondaryTitle, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(5f, 0f), new Vector2(-4f, 0f));

            // 2a) Pílula de Progresso (topo-direito, obsidiana neutra)
            var progBgGo = new GameObject("ProgressPill", typeof(RectTransform), typeof(Image));
            progBgGo.transform.SetParent(go.transform, false);
            var pRt = (RectTransform)progBgGo.transform;
            pRt.anchorMin = new Vector2(1f, 1f);
            pRt.anchorMax = new Vector2(1f, 1f);
            pRt.pivot = new Vector2(1f, 1f);
            pRt.anchoredPosition = new Vector2(IsRightRail ? -6f : -8f, -4f);
            pRt.sizeDelta = new Vector2(IsRightRail ? 48f : 58f, IsRightRail ? 15f : 18f);
            var progBg = progBgGo.GetComponent<Image>();
            progBg.color = ChipNeutralBg;
            progBg.raycastTarget = false;
            var progLbl = CreateLabel(
                progBgGo.transform, "Progress", "0/1", IsRightRail ? 9 : 10, FontStyle.Bold,
                HudQuestChrome.MainTitle, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // 2b) Botão Interativo "RESGATAR" (topo-direito, pílula esmeralda-obsidiana limpa 86x22px)
            var claimGo = new GameObject("ClaimBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            claimGo.transform.SetParent(go.transform, false);
            var cRt = (RectTransform)claimGo.transform;
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(IsRightRail ? -6f : -8f, -4f);
            cRt.sizeDelta = new Vector2(IsRightRail ? 86f : 94f, IsRightRail ? 22f : 23f);
            var claimBg = claimGo.GetComponent<Image>();
            claimBg.color = ClaimEmeraldBg;
            claimBg.raycastTarget = true;
            var claimOut = claimGo.AddComponent<Outline>();
            claimOut.effectColor = ClaimMintBorder;
            claimOut.effectDistance = new Vector2(1f, -1f);
            var claimBtn = claimGo.GetComponent<Button>();
            claimBtn.targetGraphic = claimBg;
            var claimColors = claimBtn.colors;
            claimColors.normalColor = Color.white;
            claimColors.highlightedColor = new Color(1.30f, 1.38f, 1.30f, 1f);
            claimColors.pressedColor = new Color(0.84f, 0.92f, 0.86f, 1f);
            claimColors.selectedColor = new Color(1.10f, 1.16f, 1.10f, 1f);
            claimBtn.colors = claimColors;
            var claimLbl = CreateLabel(
                claimGo.transform, "ClaimLbl", "RESGATAR", 10, FontStyle.Bold,
                ClaimMintText, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f));
            claimLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            claimLbl.verticalOverflow = VerticalWrapMode.Truncate;
            claimLbl.resizeTextForBestFit = true;
            claimLbl.resizeTextMinSize = 8;
            claimLbl.resizeTextMaxSize = 10;
            claimGo.transform.SetAsLastSibling();
            claimGo.SetActive(false);

            // 3) Título da Missão (limpo, legível, sem reticências)
            var title = CreateLabel(
                go.transform, "Title", "", IsRightRail ? 11 : 12, FontStyle.Bold, HudQuestChrome.MainTitle, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(IsRightRail ? 8f : 11f, -38f),
                new Vector2(IsRightRail ? -8f : -10f, -21f));
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.lineSpacing = IsRightRail ? 1.02f : 1.06f;
            ((RectTransform)title.transform).pivot = new Vector2(0f, 1f);

            // 4) Descrição do Objetivo
            var obj = CreateLabel(
                go.transform, "Objective", "", IsRightRail ? 10 : 11, FontStyle.Normal, HudQuestChrome.BodyText, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(IsRightRail ? 8f : 11f, -66f),
                new Vector2(IsRightRail ? -8f : -10f, -38f));
            obj.horizontalOverflow = HorizontalWrapMode.Wrap;
            obj.verticalOverflow = VerticalWrapMode.Overflow;
            obj.lineSpacing = IsRightRail ? 1.04f : 1.10f;
            ((RectTransform)obj.transform).pivot = new Vector2(0f, 1f);

            // 5) Rodapé do Cartão: Barra de Progresso fina + Prévia de Recompensa
            var footerGo = new GameObject("Footer", typeof(RectTransform));
            footerGo.transform.SetParent(go.transform, false);
            var fRt = (RectTransform)footerGo.transform;
            fRt.anchorMin = new Vector2(0f, 1f);
            fRt.anchorMax = new Vector2(1f, 1f);
            fRt.pivot = new Vector2(0f, 1f);
            fRt.offsetMin = new Vector2(IsRightRail ? 8f : 11f, -80f);
            fRt.offsetMax = new Vector2(IsRightRail ? -8f : -10f, -66f);

            var railGo = new GameObject("BarRail", typeof(RectTransform), typeof(Image));
            railGo.transform.SetParent(footerGo.transform, false);
            var railRt = (RectTransform)railGo.transform;
            railRt.anchorMin = new Vector2(0f, 0.5f);
            railRt.anchorMax = new Vector2(0.50f, 0.5f);
            railRt.pivot = new Vector2(0f, 0.5f);
            railRt.sizeDelta = new Vector2(0f, IsRightRail ? 3f : 4f);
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
                ClaimButtonOutline = claimOut,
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

            row.CardBg.color = isReady ? RowReadyBg : RowNormalBg;
            row.TopBorder.color = Color.clear;
            row.TopBorder.enabled = false;
            row.BottomBorder.color = Color.clear;
            row.BottomBorder.enabled = false;
            row.AccentBar.color = accentCol;

            string iconGlyph = entry.Category == HudQuestCategory.DailyChest ? "★" : HudQuestChrome.Icon(entry.Kind);
            string tagText = string.IsNullOrWhiteSpace(entry.CategoryTag)
                ? (isMain ? "HISTÓRIA" : "MISSÃO")
                : entry.CategoryTag;
            row.TagLabel.text = $"{iconGlyph}  {tagText}";
            row.TagLabel.color = accentCol;
            row.TagBg.color = ChipNeutralBg;
            var tagRt = (RectTransform)row.TagBg.transform;
            float maxTagW = IsRightRail ? 166f : 176f;
            float tagH = IsRightRail ? 15f : 17f;
            tagRt.sizeDelta = new Vector2(Mathf.Clamp(row.TagLabel.preferredWidth + 14f, 68f, maxTagW), tagH);

            bool showClaimBtn = isReady && (entry.CanDirectClaim || entry.Category == HudQuestCategory.MainStory);
            row.ClaimButton.gameObject.SetActive(showClaimBtn);
            if (showClaimBtn)
            {
                row.ClaimButtonLabel.text = entry.CanDirectClaim ? "RESGATAR" : "CONCLUIR";
                row.ClaimButtonLabel.color = entry.CanDirectClaim ? ClaimMintText : HeaderTitleIvory;
                row.ClaimButtonBg.color = entry.CanDirectClaim ? ClaimEmeraldBg : ClaimGoldBg;
                if (row.ClaimButtonOutline != null)
                    row.ClaimButtonOutline.effectColor = entry.CanDirectClaim ? ClaimMintBorder : ClaimGoldBorder;
                row.ClaimButton.transform.SetAsLastSibling();
            }

            row.ProgressPillBg.gameObject.SetActive(!showClaimBtn && entry.HasProgress);
            if (!showClaimBtn && entry.HasProgress)
            {
                row.ProgressLabel.text = entry.CompactCounter;
                row.ProgressLabel.color = titleCol;
                row.ProgressPillBg.color = ChipNeutralBg;
            }

            row.Title.text = entry.Title ?? "";
            row.Title.color = titleCol;

            row.Objective.text = entry.Objective ?? "";
            row.Objective.color = isReady ? new Color(0.910f, 0.980f, 0.945f, 0.96f) : HudQuestChrome.BodyText;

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
            if (row == null || _isClaiming) return;
            _isClaiming = true;
            try
            {
                var session = _boundSession;
                if (session == null)
                {
                    session = FindFirstObjectByType<GameBootstrapController>()?.Session;
                    if (session != null) BindSession(session);
                }
                if (session == null)
                {
                    const string noSessionMsg = "Sessão ativa não encontrada para resgatar esta missão.";
                    _onClaimFeedback?.Invoke(noSessionMsg);
                    ShowClaimNotice(noSessionMsg);
                    return;
                }

                var entry = row.Entry;
                bool claimed = HudQuestTrackerModel.TryClaimEntry(session, entry, out string msg, out bool openJournal);
                if (openJournal)
                {
                    if (_onOpenJournal != null) _onOpenJournal.Invoke();
                    else PlanetDiscover.Presentation.Input.GameplayUiRuntime.Instance?.ToggleJournal(session, "");
                    string journalMsg = string.IsNullOrWhiteSpace(msg)
                        ? "Abra o Diário [J] para concluir esta etapa."
                        : msg;
                    _onClaimFeedback?.Invoke(journalMsg);
                    ShowClaimNotice(journalMsg);
                    return;
                }

                if (claimed)
                {
                    SfxBus.RaisePickup();
                    string okMsg = string.IsNullOrWhiteSpace(msg) ? "Recompensa resgatada!" : msg;
                    _onClaimFeedback?.Invoke(okMsg);
                    ShowClaimNotice(okMsg);
                    Refresh(session);
                }
                else
                {
                    string failMsg = string.IsNullOrWhiteSpace(msg)
                        ? "Não foi possível resgatar esta missão agora."
                        : msg;
                    _onClaimFeedback?.Invoke(failMsg);
                    ShowClaimNotice(failMsg);
                    Refresh(session);
                }
            }
            finally
            {
                _isClaiming = false;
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
            float badgeH = IsRightRail ? 17f : 19f;
            int readyCount = HudQuestTrackerModel.CountReadyToClaim(entries);
            if (readyCount > 0)
            {
                _headerBadgeBg.gameObject.SetActive(true);
                _headerBadgeBg.color = GlassBgRail;
                if (_headerBadgeOutline != null) _headerBadgeOutline.effectColor = MintHairline;
                _headerBadgeText.color = MintText;
                _headerBadgeText.text = readyCount == 1 ? "1 PRONTA" : $"{readyCount} PRONTAS";
                ((RectTransform)_headerBadgeBg.transform).sizeDelta = new Vector2(IsRightRail ? 58f : 66f, badgeH);
                return;
            }

            if (session?.DailyMissions != null && session.DailyMissions.TodayMissions != null && session.DailyMissions.TodayMissions.Count > 0)
            {
                _headerBadgeBg.gameObject.SetActive(true);
                _headerBadgeBg.color = GlassBgRail;
                if (_headerBadgeOutline != null) _headerBadgeOutline.effectColor = HairlineSubtle;
                _headerBadgeText.color = new Color(0.92f, 0.84f, 0.58f, 0.92f);
                _headerBadgeText.text = $"{session.DailyMissions.ClaimedCountToday}/{session.DailyMissions.TodayMissions.Count}";
                ((RectTransform)_headerBadgeBg.transform).sizeDelta = new Vector2(IsRightRail ? 32f : 36f, badgeH);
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
            float padL = IsRightRail ? 8f : 11f;
            float padR = IsRightRail ? -8f : -10f;
            float titleGap = IsRightRail ? 1f : 3f;
            float objGap = IsRightRail ? 3f : 5f;
            float footerH = IsRightRail ? 12f : 14f;
            float footerStep = IsRightRail ? 12f : 15f;
            float bottomPad = IsRightRail ? 4f : 6f;

            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                if (row == null || row.Root == null || !row.Root.activeSelf) continue;

                bool hasClaimBtn = row.ClaimButton != null && row.ClaimButton.gameObject.activeSelf;
                float topRowH = IsRightRail
                    ? (hasClaimBtn ? 28f : 21f)
                    : (hasClaimBtn ? 30f : 24f);
                float y = topRowH;

                var titleRt = (RectTransform)row.Title.transform;
                titleRt.anchorMin = new Vector2(0f, 1f);
                titleRt.anchorMax = new Vector2(1f, 1f);
                titleRt.pivot = new Vector2(0f, 1f);
                titleRt.offsetMin = new Vector2(padL, titleRt.offsetMin.y);
                titleRt.offsetMax = new Vector2(padR, -y);
                float titleH = Mathf.Max(IsRightRail ? 14f : 15f, row.Title.preferredHeight);
                titleRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, titleH);
                y += titleH + titleGap;

                var objRt = (RectTransform)row.Objective.transform;
                objRt.anchorMin = new Vector2(0f, 1f);
                objRt.anchorMax = new Vector2(1f, 1f);
                objRt.pivot = new Vector2(0f, 1f);
                objRt.offsetMin = new Vector2(padL, objRt.offsetMin.y);
                objRt.offsetMax = new Vector2(padR, -y);
                float objH = string.IsNullOrEmpty(row.Objective.text) ? 0f : Mathf.Max(IsRightRail ? 11f : 13f, row.Objective.preferredHeight);
                objRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, objH);
                if (objH > 0f) y += objH + (row.FooterGo.activeSelf ? objGap : 0f);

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
            float sum = 4f;
            float gap = IsRightRail ? 4f : 6f;
            float fallback = IsRightRail ? 64f : 76f;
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
                float scrollHintReserve = (_expanded && _lastEntryCount > 2) ? 14f : 0f;
                float h = _expanded
                    ? Mathf.Clamp(bodyHeight + 42f + scrollHintReserve, HudRightRailStyle.QuestRailMinHeight, HudRightRailStyle.QuestRailMaxHeight)
                    : HudRightRailStyle.QuestRailCollapsedHeight;
                _rt.sizeDelta = new Vector2(HudRightRailStyle.QuestRailWidth, h);
            }
            else
            {
                float h = _expanded
                    ? Mathf.Clamp(bodyHeight + 56f, ExpandedMinHeight, ExpandedMaxHeight)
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
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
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
            sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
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
