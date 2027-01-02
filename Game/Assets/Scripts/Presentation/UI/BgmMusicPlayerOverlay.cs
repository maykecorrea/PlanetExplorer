using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Rádio Cósmica / Music Player in-game estilo Cosmic Neon com suporte plug-and-play às artes do Google Flow:
    /// - Exibe a capa animada quadrada 1:1 do vídeo `.mp4` rodando ao vivo no card "Tocando Agora" ao iniciar cada música.
    /// - Cada ambiente tem seu pool oficial de músicas (modo `AUTO`), e o jogador pode trocar de faixa a qualquer
    ///   momento (`◄`, `❚❚`, `►`, `ALEAT` ou pela gaveta `LISTA` com abas por estação cobrindo todas as 27+ faixas).
    /// - Slots plug-and-play para artes 2D do Google Flow em `Resources/Textures/UI/Radio/`:
    ///     * `radio_card_frame`    — moldura do card principal (392×116)
    ///     * `radio_pill_frame`    — moldura da pílula recolhida (244×38)
    ///     * `radio_drawer_frame`  — moldura da gaveta da playlist (392×356)
    ///     * `radio_album_frame`   — moldura quadrada da capa do vídeo (92×92)
    ///     * `radio_icon_prev`, `radio_icon_play`, `radio_icon_pause`, `radio_icon_next`,
    ///       `radio_icon_auto`, `radio_icon_shuffle`, `radio_icon_list` — ícones RGBA32 transparentes dos botões.
    ///   Enquanto as artes do Flow não estiverem na pasta, renderiza automaticamente com `CosmicNeonGraphic`.
    /// </summary>
    public sealed class BgmMusicPlayerOverlay : MonoBehaviour
    {
        public static BgmMusicPlayerOverlay Instance { get; private set; }

        public const string RadioArtResourcesFolder = "Textures/UI/Radio/";
        private const float AutoCollapseSeconds = 6.0f;
        private const float DefaultRightOffsetX = -18f;
        private const float DefaultBottomOffsetY = 18f;
        private const float DefaultDrawerBottomOffsetY = 146f;
        private const float DefaultPillWidth = 256f;
        private const float DefaultPillHeight = 44f;
        private const float DiscreetPillWidth = 204f;
        private const float DiscreetPillHeight = 32f;
        private const float DefaultCardWidth = 408f;
        private const float DefaultCardHeight = 122f;
        private const float DefaultDrawerWidth = 408f;
        private const float DefaultDrawerHeight = 320f;
        private const float SpaceRailRightOffsetX = -18f;
        private const float SpaceRailPillMinWidth = 240f;
        private const float SpaceRailPillMaxWidth = 326f;
        private const float SpaceRailPillHeight = 42f;
        private const float SpaceRailCardMinWidth = 240f;
        private const float SpaceRailCardMaxWidth = 408f;
        private const float SpaceRailDrawerTopFromTopPx = 58f;

        private static bool _pendingSpaceFlightRightRailMode;
        private static float _pendingSpaceFlightTopFromTopPx = 478f;
        private static float _pendingSpaceFlightCardWidthPx = 326f;
        private static bool _pendingSpaceStarMapSuppressed;

        private static readonly (BgmRadioCategory Cat, string Label)[] StationTabs =
        {
            (BgmRadioCategory.All, "TODAS"),
            (BgmRadioCategory.Combat, "COMBATE"),
            (BgmRadioCategory.Calm, "CALMA"),
            (BgmRadioCategory.Dark, "CAVERNA"),
            (BgmRadioCategory.ShipAndSpace, "NAVE"),
            (BgmRadioCategory.Nature, "NATUREZA")
        };

        private GameAudioManager _audio;
        private Canvas _canvas;
        private Font _font;

        private GameObject _expandedCardGo;
        private GameObject _collapsedPillGo;
        private GameObject _playlistDrawerGo;
        private Transform _playlistItemsRoot;

        private RawImage _videoPreview;
        private GameObject _audioOnlyBadge;
        private Text _modeBadgeText;
        private Text _titleText;
        private Text _subtitleText;
        private Text _pauseBtnText;
        private RawImage _pauseBtnIcon;
        private Texture2D _playIconTex;
        private Texture2D _pauseIconTex;
        private Text _autoBtnText;
        private CosmicNeonGraphic _autoBtnNeon;
        private RawImage _autoBtnIcon;
        private Text _shuffleBtnText;
        private CosmicNeonGraphic _shuffleBtnNeon;
        private RawImage _shuffleBtnIcon;
        private Text _pillTitleText;
        private readonly Image[] _eqBars = new Image[4];

        private BgmRadioCategory _selectedCategory = BgmRadioCategory.All;
        private readonly List<(BgmRadioCategory Cat, CosmicNeonGraphic Neon, Text Label)> _tabButtons = new List<(BgmRadioCategory, CosmicNeonGraphic, Text)>();
        private readonly List<GameObject> _playlistRows = new List<GameObject>();

        private bool _isExpanded;
        private bool _isPlaylistOpen;
        private bool _isHovered;
        private bool _discreetModalMode;
        private bool _externalSuppressed;
        private bool _spaceStarMapSuppressed;
        private bool _spaceFlightRightRailMode;
        private float _spaceFlightTopFromTopPx = 478f;
        private float _spaceFlightCardWidthPx = 326f;
        private bool _layoutAppliedOnce;
        private int _lastDrawerScreenWidth = -1;
        private int _lastDrawerScreenHeight = -1;
        private float _lastDrawerCanvasWidth = -1f;
        private CanvasGroup _pillCanvasGroup;
        private CanvasGroup _menuFadeGroup;
        private float _menuFade = 1f;
        private GameLanguage _shownLanguage = GameLanguage.BR;
        private const float MenuFadeSeconds = 0.16f;
        private const float DockCheckIntervalSeconds = 2.0f;
        private const float PillPulseDuration = 1.6f;
        private float _collapseTimer;
        private float _eqPhase;
        private float _pillPulseTimer;
        private bool _hasShownTrack;
        private string _lastEntryId = string.Empty;
        private float _appliedRightOffsetX = DefaultRightOffsetX;
        private float _dockCheckTimer;
        private HudSideItemsDock _cachedSideDock;

        public bool IsExpanded => _isExpanded;
        public bool IsPlaylistOpen => _isPlaylistOpen;
        public bool IsDiscreetModalMode => _discreetModalMode;
        public bool IsExternallySuppressed => _externalSuppressed;
        public bool IsSpaceStarMapSuppressed => _spaceStarMapSuppressed;
        public bool IsSpaceFlightRightRailMode => _spaceFlightRightRailMode;
        public float SpaceFlightTopFromTopPx => _spaceFlightTopFromTopPx;
        public float SpaceFlightCardWidthPx => _spaceFlightCardWidthPx;
        public BgmRadioCategory SelectedCategory => _selectedCategory;
        /// <summary>Opacidade atual do widget por causa de menus abertos (1 = visível, 0 = escondido).</summary>
        public float MenuFadeAlpha => _menuFade;
        /// <summary>true quando o rádio está totalmente escondido porque um menu/modal está aberto.</summary>
        public bool IsHiddenForMenu => _menuFade <= 0.001f;

        /// <summary>
        /// Esconde (fade) o rádio sempre que QUALQUER menu/modal em tela cheia estiver aberto (<see cref="MenuOpenState"/>)
        /// e restaura ao fechar. <paramref name="dt"/> &lt; 0 aplica instantaneamente.
        /// </summary>
        public void TickMenuFade(float dt)
        {
            bool hide = MenuOpenState.IsAnyFullMenuOpen;
            float target = hide ? 0f : 1f;
            _menuFade = dt < 0f ? target : Mathf.MoveTowards(_menuFade, target, dt / MenuFadeSeconds);
            if (_menuFadeGroup == null) return;
            _menuFadeGroup.alpha = _menuFade;
            bool interactive = _menuFade > 0.5f && !hide;
            _menuFadeGroup.interactable = interactive;
            _menuFadeGroup.blocksRaycasts = interactive; // escondido não rouba clique de botões do menu (ex.: LEARN)
        }

        public string DisplayedTitle => _titleText != null ? _titleText.text : string.Empty;

        /// <summary>
        /// Oculta completamente o player da rádio durante telas de frontend (Idioma, Login, Menu, Prólogo)
        /// e transições de cena / loading, impedindo que apareça acima da tela de entrada.
        /// </summary>
        public void SetExternalSuppressed(bool suppressed)
        {
            if (_externalSuppressed == suppressed) return;
            _externalSuppressed = suppressed;
            ApplyVisibilityState();
            if (!suppressed)
            {
                TickMenuFade(-1f);
                UpdateRightDockClearance(forceImmediate: true);
            }
        }

        /// <summary>
        /// Oculta o player da rádio enquanto o Mapa Estelar expandido de voo espacial estiver aberto,
        /// sem sobrescrever <see cref="_externalSuppressed"/> (frontend/cutscenes/loading).
        /// Seguro mesmo se <see cref="Instance"/> ainda for nulo.
        /// </summary>
        public static void SetSpaceStarMapSuppressed(bool suppressed)
        {
            _pendingSpaceStarMapSuppressed = suppressed;
            if (Instance != null)
                Instance.ApplySpaceStarMapSuppressed(suppressed);
        }

        public void ApplySpaceStarMapSuppressed(bool suppressed)
        {
            if (_spaceStarMapSuppressed == suppressed) return;
            _spaceStarMapSuppressed = suppressed;
            ApplyVisibilityState();
        }

        /// <summary>
        /// Modo minimalista discreto quando modais em tela cheia (ex.: Ficha / Equipamentos) estão abertos:
        /// recolhe imediatamente para uma pílula compacta e só expande se o jogador clicar nela.
        /// </summary>
        public void SetDiscreetModalMode(bool discreet)
        {
            if (_discreetModalMode == discreet) return;
            _discreetModalMode = discreet;
            if (discreet)
                CollapseToPill();
            ApplyPillDiscreetStyle();
        }

        /// <summary>
        /// Ativa ou desativa a ancoragem na coluna direita do HUD de voo espacial (logo abaixo do Atlas),
        /// evitando colisão com o dock inferior direito de armas/skills. Seguro mesmo se <see cref="Instance"/>
        /// ainda for nulo: o estado fica em cache e é aplicado automaticamente em <see cref="EnsureUi"/>.
        /// </summary>
        public static void SetSpaceFlightRightRailMode(bool active, float topFromTopPx = 478f, float cardWidthPx = 326f)
        {
            float clampedTop = Mathf.Max(0f, topFromTopPx);
            float clampedWidth = Mathf.Clamp(cardWidthPx, SpaceRailCardMinWidth, SpaceRailCardMaxWidth);
            _pendingSpaceFlightRightRailMode = active;
            _pendingSpaceFlightTopFromTopPx = clampedTop;
            _pendingSpaceFlightCardWidthPx = clampedWidth;
            if (!active)
                _pendingSpaceStarMapSuppressed = false;

            if (Instance != null)
                Instance.ApplySpaceFlightRightRailMode(active, clampedTop, clampedWidth);
        }

        /// <summary>
        /// Atualiza a âncora vertical e largura da coluna direita durante o voo espacial (ex.: mudanças de resolução
        /// ou altura do Atlas) sem ativar o modo caso esteja desligado. Seguro se <see cref="Instance"/> for nulo.
        /// </summary>
        public static void UpdateSpaceFlightRightRailAnchor(float topFromTopPx, float cardWidthPx = 326f)
        {
            float clampedTop = Mathf.Max(0f, topFromTopPx);
            float clampedWidth = Mathf.Clamp(cardWidthPx, SpaceRailCardMinWidth, SpaceRailCardMaxWidth);
            _pendingSpaceFlightTopFromTopPx = clampedTop;
            _pendingSpaceFlightCardWidthPx = clampedWidth;

            if (Instance != null)
                Instance.ApplySpaceFlightRightRailAnchor(clampedTop, clampedWidth);
        }

        public void ApplySpaceFlightRightRailMode(bool active, float topFromTopPx = 478f, float cardWidthPx = 326f)
        {
            float clampedTop = Mathf.Max(0f, topFromTopPx);
            float clampedWidth = Mathf.Clamp(cardWidthPx, SpaceRailCardMinWidth, SpaceRailCardMaxWidth);
            bool clearedStarMapSuppression = false;
            if (!active)
            {
                if (_pendingSpaceStarMapSuppressed || _spaceStarMapSuppressed)
                    clearedStarMapSuppression = true;
                _pendingSpaceStarMapSuppressed = false;
                _spaceStarMapSuppressed = false;
            }

            if (_layoutAppliedOnce &&
                _spaceFlightRightRailMode == active &&
                Mathf.Abs(_spaceFlightTopFromTopPx - clampedTop) < 0.5f &&
                Mathf.Abs(_spaceFlightCardWidthPx - clampedWidth) < 0.5f)
            {
                if (clearedStarMapSuppression)
                    ApplyVisibilityState();
                return;
            }

            _spaceFlightRightRailMode = active;
            _spaceFlightTopFromTopPx = clampedTop;
            _spaceFlightCardWidthPx = clampedWidth;

            ApplyLayoutMode();
            if (clearedStarMapSuppression)
                ApplyVisibilityState();
            if (!active)
                UpdateRightDockClearance(forceImmediate: true);
        }

        public void ApplySpaceFlightRightRailAnchor(float topFromTopPx, float cardWidthPx = 326f)
        {
            float clampedTop = Mathf.Max(0f, topFromTopPx);
            float clampedWidth = Mathf.Clamp(cardWidthPx, SpaceRailCardMinWidth, SpaceRailCardMaxWidth);
            if (Mathf.Abs(_spaceFlightTopFromTopPx - clampedTop) < 0.5f &&
                Mathf.Abs(_spaceFlightCardWidthPx - clampedWidth) < 0.5f)
            {
                return;
            }

            _spaceFlightTopFromTopPx = clampedTop;
            _spaceFlightCardWidthPx = clampedWidth;

            if (_spaceFlightRightRailMode)
                ApplyLayoutMode();
        }

        private void ApplyLayoutMode()
        {
            if (_collapsedPillGo == null && _expandedCardGo == null && _playlistDrawerGo == null)
                return;

            _layoutAppliedOnce = true;

            if (_spaceFlightRightRailMode)
            {
                var topRight = new Vector2(1f, 1f);
                float cardScale = _spaceFlightCardWidthPx / DefaultCardWidth;

                if (_collapsedPillGo != null)
                {
                    var rt = (RectTransform)_collapsedPillGo.transform;
                    rt.anchorMin = topRight;
                    rt.anchorMax = topRight;
                    rt.pivot = topRight;
                    rt.localScale = Vector3.one;
                    rt.anchoredPosition = new Vector2(SpaceRailRightOffsetX, -_spaceFlightTopFromTopPx);
                }

                if (_expandedCardGo != null)
                {
                    // Mantém sizeDelta nativo (408×122) e escala proporcionalmente pelo pivot (1,1)
                    // para enquadrar em cardWidthPx (~326×98) sem cortar textos, capa ou botões internos.
                    var rt = (RectTransform)_expandedCardGo.transform;
                    rt.anchorMin = topRight;
                    rt.anchorMax = topRight;
                    rt.pivot = topRight;
                    rt.sizeDelta = new Vector2(DefaultCardWidth, DefaultCardHeight);
                    rt.localScale = new Vector3(cardScale, cardScale, 1f);
                    rt.anchoredPosition = new Vector2(SpaceRailRightOffsetX, -_spaceFlightTopFromTopPx);
                }

                ApplyPlaylistDrawerSpacePlacement(cardScale);
            }
            else
            {
                var bottomRight = new Vector2(1f, 0f);
                _appliedRightOffsetX = DefaultRightOffsetX;
                _lastDrawerScreenWidth = -1;
                _lastDrawerScreenHeight = -1;
                _lastDrawerCanvasWidth = -1f;

                if (_collapsedPillGo != null)
                {
                    var rt = (RectTransform)_collapsedPillGo.transform;
                    rt.anchorMin = bottomRight;
                    rt.anchorMax = bottomRight;
                    rt.pivot = bottomRight;
                    rt.localScale = Vector3.one;
                    rt.anchoredPosition = new Vector2(DefaultRightOffsetX, DefaultBottomOffsetY);
                }

                if (_expandedCardGo != null)
                {
                    var rt = (RectTransform)_expandedCardGo.transform;
                    rt.anchorMin = bottomRight;
                    rt.anchorMax = bottomRight;
                    rt.pivot = bottomRight;
                    rt.sizeDelta = new Vector2(DefaultCardWidth, DefaultCardHeight);
                    rt.localScale = Vector3.one;
                    rt.anchoredPosition = new Vector2(DefaultRightOffsetX, DefaultBottomOffsetY);
                }

                if (_playlistDrawerGo != null)
                {
                    var rt = (RectTransform)_playlistDrawerGo.transform;
                    rt.anchorMin = bottomRight;
                    rt.anchorMax = bottomRight;
                    rt.pivot = bottomRight;
                    rt.sizeDelta = new Vector2(DefaultDrawerWidth, DefaultDrawerHeight);
                    rt.localScale = Vector3.one;
                    rt.anchoredPosition = new Vector2(DefaultRightOffsetX, DefaultDrawerBottomOffsetY);
                }
            }

            ApplyPillDiscreetStyle();
        }

        private void ApplyPlaylistDrawerSpacePlacement(float cardScale)
        {
            if (_playlistDrawerGo == null) return;
            var topRight = new Vector2(1f, 1f);
            float canvasWidth = GetCanvasLogicalWidth(out bool hasValidCanvasRect);
            float drawerScale = cardScale;
            if (hasValidCanvasRect)
            {
                float maxDrawerWidth = Mathf.Max(200f, canvasWidth - Mathf.Abs(SpaceRailRightOffsetX) - 18f);
                if (DefaultDrawerWidth * drawerScale > maxDrawerWidth)
                    drawerScale = Mathf.Min(drawerScale, maxDrawerWidth / DefaultDrawerWidth);
            }

            var rt = (RectTransform)_playlistDrawerGo.transform;
            rt.anchorMin = topRight;
            rt.anchorMax = topRight;
            rt.pivot = topRight;
            rt.sizeDelta = new Vector2(DefaultDrawerWidth, DefaultDrawerHeight);
            rt.localScale = new Vector3(drawerScale, drawerScale, 1f);
            rt.anchoredPosition = new Vector2(SpaceRailRightOffsetX, -SpaceRailDrawerTopFromTopPx);

            _lastDrawerScreenWidth = Screen.width;
            _lastDrawerScreenHeight = Screen.height;
            _lastDrawerCanvasWidth = hasValidCanvasRect ? canvasWidth : -1f;
        }

        private float GetCanvasLogicalWidth(out bool hasValidRect)
        {
            if (_canvas != null)
            {
                var crt = _canvas.transform as RectTransform;
                if (crt != null && crt.rect.width > 0f)
                {
                    hasValidRect = true;
                    return crt.rect.width;
                }
            }
            hasValidRect = false;
            return 0f;
        }

        private void ApplyPillDiscreetStyle()
        {
            if (_collapsedPillGo == null) return;
            var rt = (RectTransform)_collapsedPillGo.transform;
            if (_spaceFlightRightRailMode)
            {
                float pillW = Mathf.Clamp(_spaceFlightCardWidthPx, SpaceRailPillMinWidth, SpaceRailPillMaxWidth);
                rt.sizeDelta = _discreetModalMode
                    ? new Vector2(Mathf.Min(DiscreetPillWidth, pillW), DiscreetPillHeight)
                    : new Vector2(pillW, SpaceRailPillHeight);
            }
            else
            {
                rt.sizeDelta = _discreetModalMode
                    ? new Vector2(DiscreetPillWidth, DiscreetPillHeight)
                    : new Vector2(DefaultPillWidth, DefaultPillHeight);
            }
            if (_pillCanvasGroup != null)
                _pillCanvasGroup.alpha = _discreetModalMode ? 0.72f : 1.0f;
            if (_pillTitleText != null)
                _pillTitleText.fontSize = _discreetModalMode ? 11 : 13;
        }

        public static BgmMusicPlayerOverlay Ensure(GameAudioManager audio)
        {
            if (audio == null) return null;
            if (Instance != null)
            {
                Instance.Bind(audio);
                return Instance;
            }

            var existing = audio.GetComponent<BgmMusicPlayerOverlay>();
            if (existing == null) existing = audio.gameObject.AddComponent<BgmMusicPlayerOverlay>();
            existing.Bind(audio);
            return existing;
        }

        public static Texture2D LoadRadioArt(string artKey)
        {
            if (string.IsNullOrEmpty(artKey)) return null;
            return Resources.Load<Texture2D>(RadioArtResourcesFolder + artKey);
        }

        public void Bind(GameAudioManager audio)
        {
            if (_audio != null)
                _audio.OnTrackChanged -= HandleTrackChanged;

            Instance = this;
            _audio = audio;
            EnsureUi();

            if (_audio != null)
            {
                _audio.OnTrackChanged -= HandleTrackChanged;
                _audio.OnTrackChanged += HandleTrackChanged;
                bool hasTrack = _audio.CurrentBgm != GameBgmTrack.None && !string.IsNullOrEmpty(_audio.CurrentEntryId);
                if (hasTrack)
                {
                    _hasShownTrack = true;
                    _lastEntryId = _audio.CurrentEntryId;
                }
                RefreshContent(popCard: hasTrack && _audio.IsManualTrackOverrideActive);
            }
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (_audio != null)
                _audio.OnTrackChanged -= HandleTrackChanged;
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!scene.IsValid() || string.Equals(scene.name, "PlanetDiscover", System.StringComparison.OrdinalIgnoreCase))
                return;

            _pendingSpaceStarMapSuppressed = false;
            _spaceStarMapSuppressed = false;
            _pendingSpaceFlightRightRailMode = false;
            if (_spaceFlightRightRailMode)
            {
                if (Instance == this)
                    SetSpaceFlightRightRailMode(false);
                else
                    ApplySpaceFlightRightRailMode(false);
            }
            ApplyVisibilityState();
        }

        private void HandleTrackChanged()
        {
            if (_audio == null) return;
            bool hasTrack = _audio.CurrentBgm != GameBgmTrack.None && !string.IsNullOrEmpty(_audio.CurrentEntryId);
            string entryId = _audio.CurrentEntryId ?? string.Empty;
            bool entryChanged = !string.Equals(entryId, _lastEntryId, System.StringComparison.OrdinalIgnoreCase);
            bool isInitialTrack = hasTrack && !_hasShownTrack;
            // Evita abrir o card 408x122 no meio do combate em trocas automáticas de trilha;
            // mantém abertura na faixa inicial ou seleção manual do jogador e pulsa a pílula nas demais trocas.
            bool shouldPop = hasTrack && (isInitialTrack || (_audio.IsManualTrackOverrideActive && entryChanged));
            if (hasTrack)
            {
                if (!isInitialTrack && entryChanged && !_audio.IsManualTrackOverrideActive)
                    _pillPulseTimer = PillPulseDuration;
                _hasShownTrack = true;
                _lastEntryId = entryId;
            }
            else
            {
                _lastEntryId = string.Empty;
            }
            RefreshContent(popCard: shouldPop);
            if (_isPlaylistOpen)
                RebuildPlaylistRows();
        }

        public void ExpandCard(bool resetTimer = true)
        {
            _isExpanded = true;
            _pillPulseTimer = 0f;
            ResetPillPulseVisual();
            if (resetTimer) _collapseTimer = AutoCollapseSeconds;
            ApplyVisibilityState();
        }

        public void CollapseToPill()
        {
            _isExpanded = false;
            _isPlaylistOpen = false;
            ApplyVisibilityState();
        }

        public void TogglePlaylistDrawer()
        {
            _isExpanded = true;
            _isPlaylistOpen = !_isPlaylistOpen;
            if (_isPlaylistOpen)
            {
                RefreshStationTabs();
                RebuildPlaylistRows();
            }
            _collapseTimer = AutoCollapseSeconds;
            ApplyVisibilityState();
        }

        public void SelectStationCategory(BgmRadioCategory category)
        {
            _selectedCategory = category;
            RefreshStationTabs();
            RebuildPlaylistRows();
            _collapseTimer = AutoCollapseSeconds;
        }

        private void RefreshContent(bool popCard)
        {
            if (_audio == null || _titleText == null) return;

            bool hasTrack = _audio.CurrentBgm != GameBgmTrack.None && !string.IsNullOrEmpty(_audio.CurrentEntryId);
            string title = hasTrack ? _audio.CurrentTrackTitle : "Sem Música";
            string sub = hasTrack ? _audio.CurrentTrackSubtitle : "Selecione uma faixa";

            title = LocalizeRadioText(title);
            sub = LocalizeRadioText(sub);
            _titleText.text = title;
            _subtitleText.text = sub;
            if (_pillTitleText != null)
                _pillTitleText.text = $"{title}";

            if (_modeBadgeText != null)
            {
                if (_audio.IsPlayerPaused)
                {
                    _modeBadgeText.text = "RÁDIO · PAUSADO";
                    _modeBadgeText.color = CosmicTheme.TextMuted;
                }
                else if (_audio.IsManualTrackOverrideActive)
                {
                    _modeBadgeText.text = _audio.IsShuffleEnabled ? "RÁDIO · MANUAL · ALEATÓRIO" : "RÁDIO · MANUAL";
                    _modeBadgeText.color = CosmicTheme.Gold;
                }
                else
                {
                    _modeBadgeText.text = "RÁDIO · AMBIENTE";
                    _modeBadgeText.color = CosmicTheme.Cyan;
                }
            }

            if (_pauseBtnIcon != null && _playIconTex != null && _pauseIconTex != null)
            {
                _pauseBtnIcon.texture = _audio.IsPlayerPaused ? _playIconTex : _pauseIconTex;
                if (_pauseBtnText != null) _pauseBtnText.enabled = false;
            }
            else if (_pauseBtnText != null)
            {
                _pauseBtnText.enabled = true;
                _pauseBtnText.text = _audio.IsPlayerPaused ? "▶" : "||";
            }

            if (_autoBtnText != null || _autoBtnIcon != null)
            {
                bool isAuto = !_audio.IsManualTrackOverrideActive;
                if (_autoBtnText != null) _autoBtnText.color = isAuto ? CosmicTheme.Cyan : CosmicTheme.Gold;
                if (_autoBtnIcon != null) _autoBtnIcon.color = isAuto ? Color.white : new Color(0.58f, 0.62f, 0.72f, 0.62f);
                if (_autoBtnNeon != null)
                    _autoBtnNeon.State = isAuto ? CosmicNeonState.Selected : CosmicNeonState.Normal;
            }

            if (_shuffleBtnText != null || _shuffleBtnIcon != null)
            {
                bool sh = _audio.IsShuffleEnabled;
                if (_shuffleBtnText != null) _shuffleBtnText.color = sh ? CosmicTheme.Gold : CosmicTheme.TextMuted;
                if (_shuffleBtnIcon != null) _shuffleBtnIcon.color = sh ? Color.white : new Color(0.58f, 0.62f, 0.72f, 0.55f);
                if (_shuffleBtnNeon != null)
                    _shuffleBtnNeon.State = sh ? CosmicNeonState.Selected : CosmicNeonState.Normal;
            }

            UpdateVideoPreviewBinding();

            if (popCard && hasTrack && !_discreetModalMode)
            {
                _isExpanded = true;
                _collapseTimer = AutoCollapseSeconds;
            }
            ApplyPillDiscreetStyle();
            ApplyVisibilityState();
        }

        private void UpdateVideoPreviewBinding()
        {
            if (_videoPreview == null) return;
            Texture vidTex = _audio != null && _audio.IsVideoFrameReady ? _audio.CurrentVideoTexture : null;
            bool showVideo = vidTex != null;
            _videoPreview.texture = vidTex;
            _videoPreview.color = showVideo ? Color.white : new Color(0.05f, 0.09f, 0.17f, 1f);
            if (_audioOnlyBadge != null)
                _audioOnlyBadge.SetActive(!showVideo);
        }

        /// <summary>
        /// Títulos/subtítulos oficiais vêm em PT-BR do catálogo; em inglês usa o dicionário EXATO (frase inteira) em vez
        /// da tradução palavra a palavra ("Catedral do Vazio" → "Cathedral of the Void", nunca "Catedral do Empty").
        /// Nomes que já são em inglês (ex.: "Throne of the Colossus") passam intactos.
        /// </summary>
        public static string LocalizeRadioText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
            return LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage)
                ? text
                : EnglishTextCatalog.Translate(text);
        }

        private void ApplyVisibilityState()
        {
            if (_canvas == null) return;
            bool blockedByCutscene = _externalSuppressed ||
                                     _spaceStarMapSuppressed ||
                                     CutsceneVideoOverlayController.AnyPlaying ||
                                     _audio == null ||
                                     (_audio.CurrentBgm == GameBgmTrack.None && string.IsNullOrEmpty(_audio.CurrentEntryId));

            _canvas.enabled = !blockedByCutscene;
            if (blockedByCutscene) return;

            if (_expandedCardGo != null) _expandedCardGo.SetActive(_isExpanded);
            if (_collapsedPillGo != null) _collapsedPillGo.SetActive(!_isExpanded);
            if (_playlistDrawerGo != null) _playlistDrawerGo.SetActive(_isExpanded && _isPlaylistOpen);
        }

        private void UpdateRightDockClearance(bool forceImmediate = false)
        {
            if (_spaceFlightRightRailMode) return;

            _dockCheckTimer -= Time.unscaledDeltaTime;
            if (forceImmediate || _dockCheckTimer <= 0f)
            {
                _dockCheckTimer = DockCheckIntervalSeconds;
                if (_cachedSideDock == null)
                    _cachedSideDock = FindFirstObjectByType<HudSideItemsDock>();
            }

            float targetX = DefaultRightOffsetX;
            if (_cachedSideDock != null && _cachedSideDock.isActiveAndEnabled && _cachedSideDock.IsShown &&
                !_cachedSideDock.IsUnifiedBottomDocked)
            {
                targetX = _cachedSideDock.IsCollapsed
                    ? -(HudRightRailStyle.DockTabWidth + 24f)
                    : -(HudRightRailStyle.RightMargin + HudRightRailStyle.DockWidth + HudRightRailStyle.DockTabWidth + 16f);
            }
            else if (HudSafeArea.RightInset > 0.5f)
            {
                targetX = -(HudSafeArea.RightInset + 18f);
            }

            if (Mathf.Abs(targetX - _appliedRightOffsetX) < 0.5f) return;
            _appliedRightOffsetX = targetX;

            if (_collapsedPillGo != null)
            {
                var rt = (RectTransform)_collapsedPillGo.transform;
                rt.anchoredPosition = new Vector2(targetX, rt.anchoredPosition.y);
            }
            if (_expandedCardGo != null)
            {
                var rt = (RectTransform)_expandedCardGo.transform;
                rt.anchoredPosition = new Vector2(targetX, rt.anchoredPosition.y);
            }
            if (_playlistDrawerGo != null)
            {
                var rt = (RectTransform)_playlistDrawerGo.transform;
                rt.anchoredPosition = new Vector2(targetX, rt.anchoredPosition.y);
            }
        }

        private void ResetPillPulseVisual()
        {
            if (_collapsedPillGo != null)
                _collapsedPillGo.transform.localScale = Vector3.one;
            if (_pillTitleText != null)
                _pillTitleText.color = CosmicTheme.TextTitle;
        }

        private void Update()
        {
            if (_canvas == null || _audio == null) return;
            TickMenuFade(Time.unscaledDeltaTime);
            if (_shownLanguage != GameSettingsManager.CurrentLanguage)
            {
                _shownLanguage = GameSettingsManager.CurrentLanguage;
                RefreshContent(popCard: false);
                if (_isPlaylistOpen) RebuildPlaylistRows();
            }

            bool blocked = _externalSuppressed ||
                           _spaceStarMapSuppressed ||
                           CutsceneVideoOverlayController.AnyPlaying ||
                           (_audio.CurrentBgm == GameBgmTrack.None && string.IsNullOrEmpty(_audio.CurrentEntryId));
            if (_canvas.enabled == blocked)
                ApplyVisibilityState();
            if (blocked) return;

            UpdateVideoPreviewBinding();
            UpdateRightDockClearance();
            if (_spaceFlightRightRailMode)
            {
                float currentCanvasWidth = GetCanvasLogicalWidth(out bool hasCanvasRect);
                bool screenChanged = Screen.width != _lastDrawerScreenWidth || Screen.height != _lastDrawerScreenHeight;
                bool canvasReadyOrChanged = hasCanvasRect && Mathf.Abs(currentCanvasWidth - _lastDrawerCanvasWidth) > 0.5f;
                if (screenChanged || canvasReadyOrChanged)
                    ApplyPlaylistDrawerSpacePlacement(_spaceFlightCardWidthPx / DefaultCardWidth);
            }

            if (_pillPulseTimer > 0f)
            {
                _pillPulseTimer = Mathf.Max(0f, _pillPulseTimer - Time.unscaledDeltaTime);
                if (_pillPulseTimer <= 0f || _isExpanded || _discreetModalMode || _collapsedPillGo == null)
                {
                    ResetPillPulseVisual();
                }
                else
                {
                    float norm = _pillPulseTimer / PillPulseDuration;
                    float wave = Mathf.Abs(Mathf.Sin((1f - norm) * Mathf.PI * 3f)) * norm;
                    float s = 1f + wave * 0.032f;
                    _collapsedPillGo.transform.localScale = new Vector3(s, s, 1f);
                    if (_pillTitleText != null)
                        _pillTitleText.color = Color.Lerp(CosmicTheme.TextTitle, CosmicTheme.Cyan, wave * 0.85f);
                }
            }

            if (_isExpanded && !_isHovered && !_isPlaylistOpen)
            {
                _collapseTimer -= Time.unscaledDeltaTime;
                if (_collapseTimer <= 0f)
                    CollapseToPill();
            }

            bool playing = !_audio.IsPlayerPaused && !_audio.IsBgmSuspended && GameSettingsManager.MusicVolume > 0.001f;
            if (playing) _eqPhase += Time.unscaledDeltaTime * 5.2f;
            for (int i = 0; i < _eqBars.Length; i++)
            {
                var bar = _eqBars[i];
                if (bar == null) continue;
                float h = playing
                    ? 8f + 22f * Mathf.Abs(Mathf.Sin(_eqPhase + i * 1.35f))
                    : 4f;
                bar.rectTransform.sizeDelta = new Vector2(5f, h);
            }
        }

        private void EnsureUi()
        {
            if (_canvas != null) return;

            _font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            _playIconTex = LoadRadioArt("radio_icon_play");
            _pauseIconTex = LoadRadioArt("radio_icon_pause");

            var canvasGo = new GameObject("PD_BgmMusicPlayerCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 1850;
            _canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            _menuFadeGroup = canvasGo.AddComponent<CanvasGroup>();
            _menuFadeGroup.alpha = _menuFade;

            BuildCollapsedPill(canvasGo.transform);
            BuildExpandedCard(canvasGo.transform);
            BuildPlaylistDrawer(canvasGo.transform);

            _spaceFlightRightRailMode = _pendingSpaceFlightRightRailMode;
            _spaceFlightTopFromTopPx = _pendingSpaceFlightTopFromTopPx;
            _spaceFlightCardWidthPx = _pendingSpaceFlightCardWidthPx;
            _spaceStarMapSuppressed = _pendingSpaceFlightRightRailMode && _pendingSpaceStarMapSuppressed;
            ApplyLayoutMode();

            ApplyVisibilityState();
        }

        private static void ApplyFlowFrameOrNeon(Transform parent, string artKey, CosmicNeonStyle fallbackStyle, float seed)
        {
            var tex = LoadRadioArt(artKey);
            if (tex != null)
            {
                var artGo = new GameObject("FlowFrame_" + artKey, typeof(RectTransform));
                artGo.transform.SetParent(parent, false);
                var artRt = (RectTransform)artGo.transform;
                artRt.anchorMin = Vector2.zero;
                artRt.anchorMax = Vector2.one;
                artRt.offsetMin = Vector2.zero;
                artRt.offsetMax = Vector2.zero;
                var raw = artGo.AddComponent<RawImage>();
                raw.texture = tex;
                raw.color = Color.white;
                raw.raycastTarget = false;
                return;
            }

            CosmicNeonGraphic.Create(parent, "CosmicFrame_" + artKey, fallbackStyle, seed);
        }

        private void BuildCollapsedPill(Transform parent)
        {
            _collapsedPillGo = new GameObject("BgmPlayerCollapsedPill", typeof(RectTransform));
            _collapsedPillGo.transform.SetParent(parent, false);
            _pillCanvasGroup = _collapsedPillGo.AddComponent<CanvasGroup>();
            var rt = (RectTransform)_collapsedPillGo.transform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-18f, 18f);
            rt.sizeDelta = new Vector2(256f, 44f);

            ApplyFlowFrameOrNeon(_collapsedPillGo.transform, "radio_pill_frame", CosmicNeonStyle.Button, 0.37f);

            var hitImg = _collapsedPillGo.AddComponent<Image>();
            var btn = _collapsedPillGo.AddComponent<Button>();
            ApplyHoverTint(btn, hitImg, new Color(0.21f, 0.88f, 1f, 0.14f), new Color(1f, 0.83f, 0.42f, 0.22f), new Color(0.21f, 0.88f, 1f, 0.08f));
            btn.onClick.AddListener(() => ExpandCard(resetTimer: true));

            _pillTitleText = CreateText(_collapsedPillGo.transform, "PillTitle", "Ecos de ANU", 13, FontStyle.Bold, CosmicTheme.TextTitle, TextAnchor.MiddleLeft);
            var trt = _pillTitleText.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(24f, 0f);
            trt.offsetMax = new Vector2(-30f, 0f);

            var chevron = CreateText(_collapsedPillGo.transform, "PillChevron", "▴", 13, FontStyle.Bold, CosmicTheme.Cyan, TextAnchor.MiddleCenter);
            var crt = chevron.rectTransform;
            crt.anchorMin = new Vector2(1f, 0f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(1f, 0.5f);
            crt.anchoredPosition = new Vector2(-12f, 0f);
            crt.sizeDelta = new Vector2(18f, 0f);
        }

        private void BuildExpandedCard(Transform parent)
        {
            _expandedCardGo = new GameObject("BgmPlayerExpandedCard", typeof(RectTransform));
            _expandedCardGo.transform.SetParent(parent, false);
            var rt = (RectTransform)_expandedCardGo.transform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-18f, 18f);
            rt.sizeDelta = new Vector2(408f, 122f);

            ApplyFlowFrameOrNeon(_expandedCardGo.transform, "radio_card_frame", CosmicNeonStyle.Panel, 0.71f);

            var bg = _expandedCardGo.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.04f, 0.09f, 0.01f);
            AttachHoverTracker(_expandedCardGo);

            // Capa quadrada 1:1 do vídeo `.mp4` (esquerda · 86x86 encaixada dentro do radio_card_frame!)
            var thumbBox = new GameObject("VideoAlbumCoverBox", typeof(RectTransform));
            thumbBox.transform.SetParent(_expandedCardGo.transform, false);
            var trt = (RectTransform)thumbBox.transform;
            trt.anchorMin = new Vector2(0f, 0.5f);
            trt.anchorMax = new Vector2(0f, 0.5f);
            trt.pivot = new Vector2(0f, 0.5f);
            trt.anchoredPosition = new Vector2(18f, 0f);
            trt.sizeDelta = new Vector2(86f, 86f);

            var albumFrameTex = LoadRadioArt("radio_album_frame");
            float coverInset = albumFrameTex != null ? 11f : 3f;

            var videoGo = new GameObject("VideoRawImage", typeof(RectTransform));
            videoGo.transform.SetParent(thumbBox.transform, false);
            var vrt = (RectTransform)videoGo.transform;
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = new Vector2(coverInset, coverInset);
            vrt.offsetMax = new Vector2(-coverInset, -coverInset);
            _videoPreview = videoGo.AddComponent<RawImage>();
            _videoPreview.color = new Color(0.05f, 0.09f, 0.17f, 1f);
            _videoPreview.raycastTarget = false;

            // Equalizador fallback dentro da janela central antes da moldura Flow
            _audioOnlyBadge = new GameObject("AudioOnlyEqualizer", typeof(RectTransform));
            _audioOnlyBadge.transform.SetParent(thumbBox.transform, false);
            var art = (RectTransform)_audioOnlyBadge.transform;
            art.anchorMin = Vector2.zero;
            art.anchorMax = Vector2.one;
            art.offsetMin = new Vector2(coverInset + 2f, coverInset + 2f);
            art.offsetMax = new Vector2(-(coverInset + 2f), -(coverInset + 2f));

            var noteLbl = CreateText(_audioOnlyBadge.transform, "NoteGlyph", "BGM", 11, FontStyle.Bold, CosmicTheme.Gold, TextAnchor.UpperCenter);
            var nrt = noteLbl.rectTransform;
            nrt.anchorMin = new Vector2(0f, 0.48f);
            nrt.anchorMax = new Vector2(1f, 1f);
            nrt.offsetMin = Vector2.zero;
            nrt.offsetMax = new Vector2(0f, -2f);

            for (int i = 0; i < _eqBars.Length; i++)
            {
                var barGo = new GameObject($"EqBar_{i}", typeof(RectTransform));
                barGo.transform.SetParent(_audioOnlyBadge.transform, false);
                var brt = (RectTransform)barGo.transform;
                brt.anchorMin = new Vector2(0.5f, 0f);
                brt.anchorMax = new Vector2(0.5f, 0f);
                brt.pivot = new Vector2(0.5f, 0f);
                brt.anchoredPosition = new Vector2((i - 1.5f) * 9f, 6f);
                brt.sizeDelta = new Vector2(4.5f, 10f);
                var img = barGo.AddComponent<Image>();
                img.color = i % 2 == 0 ? CosmicTheme.Cyan : CosmicTheme.Gold;
                img.raycastTarget = false;
                _eqBars[i] = img;
            }

            // Moldura quadrada da capa (Flow `radio_album_frame` vazada por cima ou CosmicNeon Card atrás)
            if (albumFrameTex != null)
            {
                var afGo = new GameObject("FlowAlbumFrame", typeof(RectTransform));
                afGo.transform.SetParent(thumbBox.transform, false);
                var afRt = (RectTransform)afGo.transform;
                afRt.anchorMin = Vector2.zero;
                afRt.anchorMax = Vector2.one;
                afRt.offsetMin = Vector2.zero;
                afRt.offsetMax = Vector2.zero;
                var afImg = afGo.AddComponent<RawImage>();
                afImg.texture = albumFrameTex;
                afImg.color = Color.white;
                afImg.raycastTarget = false;
            }
            else
            {
                var thumbNeon = CosmicNeonGraphic.Create(thumbBox.transform, "ThumbFrame", CosmicNeonStyle.Card, 0.19f);
                thumbNeon.State = CosmicNeonState.Selected;
                thumbNeon.transform.SetAsFirstSibling();
            }

            // Metadados (direita superior · margem limpa dentro das bordas douradas do card)
            _modeBadgeText = CreateText(_expandedCardGo.transform, "ModeBadge", "RÁDIO · AMBIENTE", 10, FontStyle.Bold, CosmicTheme.Cyan, TextAnchor.MiddleLeft);
            SetRect(_modeBadgeText.rectTransform, 114f, 89f, 232f, 18f);

            // Botão recolher (topo direito dentro da moldura)
            var minBtn = CreateCompactButton(_expandedCardGo.transform, "BtnCollapse", "—", null, 24f, 20f, CosmicTheme.TextMuted, CollapseToPill, out _, out _, out _);
            var mrt = (RectTransform)minBtn.transform;
            mrt.anchorMin = new Vector2(1f, 1f);
            mrt.anchorMax = new Vector2(1f, 1f);
            mrt.pivot = new Vector2(1f, 1f);
            mrt.anchoredPosition = new Vector2(-18f, -14f);

            _titleText = CreateText(_expandedCardGo.transform, "TrackTitle", "Ecos de ANU", 15, FontStyle.Bold, CosmicTheme.TextTitle, TextAnchor.MiddleLeft);
            SetRect(_titleText.rectTransform, 114f, 67f, 272f, 22f);

            _subtitleText = CreateText(_expandedCardGo.transform, "TrackSubtitle", "Login & Menu Principal", 11, FontStyle.Normal, CosmicTheme.TextMuted, TextAnchor.MiddleLeft);
            SetRect(_subtitleText.rectTransform, 114f, 49f, 272f, 18f);

            // Controles de reprodução com ícones Flow (linha inferior direita · x=114..382)
            float bx = 114f;
            float by = 15f;
            bool hasFlowIcons = LoadRadioArt("radio_icon_auto") != null;
            float btnH = 30f;

            var prevBtn = CreateCompactButton(_expandedCardGo.transform, "BtnPrev", "◄", "radio_icon_prev", 34f, btnH, CosmicTheme.TextTitle, () => _audio?.PreviousPlayerTrack(), out _, out _, out _);
            SetRect((RectTransform)prevBtn.transform, bx, by, 34f, btnH);
            bx += 38f;

            var pauseBtn = CreateCompactButton(_expandedCardGo.transform, "BtnPause", "||", "radio_icon_pause", 36f, btnH, CosmicTheme.Gold, () => _audio?.TogglePlayerPause(), out _pauseBtnText, out _, out _pauseBtnIcon);
            SetRect((RectTransform)pauseBtn.transform, bx, by, 36f, btnH);
            bx += 40f;

            var nextBtn = CreateCompactButton(_expandedCardGo.transform, "BtnNext", "►", "radio_icon_next", 34f, btnH, CosmicTheme.TextTitle, () => _audio?.NextPlayerTrack(), out _, out _, out _);
            SetRect((RectTransform)nextBtn.transform, bx, by, 34f, btnH);
            bx += 42f;

            float autoW = hasFlowIcons ? 38f : 50f;
            var autoBtn = CreateCompactButton(_expandedCardGo.transform, "BtnAuto", "AUTO", "radio_icon_auto", autoW, btnH, CosmicTheme.Cyan, () => _audio?.SetAutoEnvironmentMode(), out _autoBtnText, out _autoBtnNeon, out _autoBtnIcon);
            SetRect((RectTransform)autoBtn.transform, bx, by, autoW, btnH);
            bx += autoW + 6f;

            float shufW = hasFlowIcons ? 38f : 48f;
            var shufBtn = CreateCompactButton(_expandedCardGo.transform, "BtnShuffle", "ALEAT", "radio_icon_shuffle", shufW, btnH, CosmicTheme.TextMuted, () => _audio?.ToggleShuffle(), out _shuffleBtnText, out _shuffleBtnNeon, out _shuffleBtnIcon);
            SetRect((RectTransform)shufBtn.transform, bx, by, shufW, btnH);
            bx += shufW + 6f;

            float listW = hasFlowIcons ? 38f : 52f;
            var listBtn = CreateCompactButton(_expandedCardGo.transform, "BtnList", "LISTA", "radio_icon_list", listW, btnH, CosmicTheme.Gold, TogglePlaylistDrawer, out _, out _, out _);
            SetRect((RectTransform)listBtn.transform, bx, by, listW, btnH);
        }

        private void BuildPlaylistDrawer(Transform parent)
        {
            _playlistDrawerGo = new GameObject("BgmPlaylistDrawer", typeof(RectTransform));
            _playlistDrawerGo.transform.SetParent(parent, false);
            var rt = (RectTransform)_playlistDrawerGo.transform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(DefaultRightOffsetX, DefaultDrawerBottomOffsetY);
            rt.sizeDelta = new Vector2(DefaultDrawerWidth, DefaultDrawerHeight);

            ApplyFlowFrameOrNeon(_playlistDrawerGo.transform, "radio_drawer_frame", CosmicNeonStyle.Panel, 0.53f);
            var bg = _playlistDrawerGo.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.04f, 0.09f, 0.01f);
            AttachHoverTracker(_playlistDrawerGo);

            var header = CreateText(_playlistDrawerGo.transform, "PlaylistHeader", "RÁDIO CÓSMICA  ·  ESCOLHA QUALQUER MÚSICA", 11, FontStyle.Bold, CosmicTheme.Gold, TextAnchor.MiddleCenter);
            var hrt = header.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = new Vector2(0f, -26f);
            hrt.sizeDelta = new Vector2(-40f, 20f);

            // Barra de estações / categorias (margens seguras dentro do chanfro da moldura Flow)
            var tabsRow = new GameObject("StationTabsRow", typeof(RectTransform));
            tabsRow.transform.SetParent(_playlistDrawerGo.transform, false);
            var trt = (RectTransform)tabsRow.transform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -50f);
            trt.sizeDelta = new Vector2(-40f, 24f);

            var hlg = tabsRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 4f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _tabButtons.Clear();
            for (int i = 0; i < StationTabs.Length; i++)
            {
                var (cat, lblTxt) = StationTabs[i];
                var capturedCat = cat;
                var tabGo = new GameObject("StationTab_" + cat, typeof(RectTransform));
                tabGo.transform.SetParent(tabsRow.transform, false);
                var neon = CosmicNeonGraphic.Create(tabGo.transform, "TabNeon", CosmicNeonStyle.Tab, 0.13f * i);
                var hit = tabGo.AddComponent<Image>();
                var btn = tabGo.AddComponent<Button>();
                ApplyHoverTint(btn, hit, new Color(0.21f, 0.88f, 1f, 0.18f), new Color(1f, 0.83f, 0.42f, 0.28f), new Color(0.21f, 0.88f, 1f, 0.10f));
                btn.onClick.AddListener(() => SelectStationCategory(capturedCat));

                var lbl = CreateText(tabGo.transform, "TabLabel", lblTxt, 9, FontStyle.Bold, CosmicTheme.TextBody, TextAnchor.MiddleCenter);
                var lrt = lbl.rectTransform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = Vector2.zero;
                lrt.offsetMax = Vector2.zero;

                _tabButtons.Add((cat, neon, lbl));
            }
            RefreshStationTabs();

            // ScrollRect da lista completa de músicas (margens limpas dentro do vidro Flow)
            var scrollGo = new GameObject("PlaylistScroll", typeof(RectTransform));
            scrollGo.transform.SetParent(_playlistDrawerGo.transform, false);
            var srt = (RectTransform)scrollGo.transform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(20f, 20f);
            srt.offsetMax = new Vector2(-20f, -80f);

            var maskImg = scrollGo.AddComponent<Image>();
            maskImg.color = new Color(0f, 0f, 0f, 0.01f);
            scrollGo.AddComponent<RectMask2D>();
            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 32f;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var crt = (RectTransform)contentGo.transform;
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(0f, 0f);

            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = srt;
            scroll.content = crt;
            _playlistItemsRoot = contentGo.transform;
        }

        private void RefreshStationTabs()
        {
            for (int i = 0; i < _tabButtons.Count; i++)
            {
                var (cat, neon, lbl) = _tabButtons[i];
                bool active = cat == _selectedCategory;
                if (neon != null) neon.State = active ? CosmicNeonState.Selected : CosmicNeonState.Normal;
                if (lbl != null) lbl.color = active ? CosmicTheme.Gold : CosmicTheme.TextMuted;
            }
        }

        private void RebuildPlaylistRows()
        {
            if (_playlistItemsRoot == null || _audio == null) return;
            for (int i = 0; i < _playlistRows.Count; i++)
            {
                if (_playlistRows[i] != null)
                {
                    if (Application.isPlaying) Destroy(_playlistRows[i]);
                    else DestroyImmediate(_playlistRows[i]);
                }
            }
            _playlistRows.Clear();

            var entries = _audio.GetAvailablePlaylist(_selectedCategory);
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                bool isActive = string.Equals(entry.Id, _audio.CurrentEntryId, System.StringComparison.OrdinalIgnoreCase);

                var rowGo = new GameObject($"PlaylistRow_{i}", typeof(RectTransform));
                rowGo.transform.SetParent(_playlistItemsRoot, false);
                var rrt = (RectTransform)rowGo.transform;
                rrt.sizeDelta = new Vector2(0f, 30f);

                var neon = CosmicNeonGraphic.Create(rowGo.transform, "RowNeon", CosmicNeonStyle.Tile, 0.1f * i);
                neon.State = isActive ? CosmicNeonState.Selected : CosmicNeonState.Normal;

                var hit = rowGo.AddComponent<Image>();
                var btn = rowGo.AddComponent<Button>();
                ApplyHoverTint(btn, hit, new Color(0.21f, 0.88f, 1f, 0.16f), new Color(1f, 0.83f, 0.42f, 0.26f), new Color(0.21f, 0.88f, 1f, 0.08f));
                var captured = entry;
                btn.onClick.AddListener(() =>
                {
                    _audio?.SelectPlayerTrack(captured);
                    RebuildPlaylistRows();
                });

                string prefix = isActive ? "▶ " : "• ";
                var lbl = CreateText(
                    rowGo.transform,
                    "RowLabel",
                    $"{prefix}{LocalizeRadioText(entry.Title)}  ·  {LocalizeRadioText(entry.Subtitle)}",
                    11,
                    isActive ? FontStyle.Bold : FontStyle.Normal,
                    isActive ? CosmicTheme.Gold : CosmicTheme.TextBody,
                    TextAnchor.MiddleLeft);
                var lrt = lbl.rectTransform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(10f, 0f);
                lrt.offsetMax = new Vector2(-10f, 0f);

                _playlistRows.Add(rowGo);
            }
        }

        private Button CreateCompactButton(
            Transform parent,
            string name,
            string label,
            string iconArtKey,
            float width,
            float height,
            Color textColor,
            UnityEngine.Events.UnityAction onClick,
            out Text labelComp,
            out CosmicNeonGraphic neonComp,
            out RawImage iconComp)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, height);

            neonComp = CosmicNeonGraphic.Create(go.transform, "Neon", CosmicNeonStyle.Keycap, 0.25f);
            var img = go.AddComponent<Image>();

            var btn = go.AddComponent<Button>();
            ApplyHoverTint(btn, img, new Color(0.21f, 0.88f, 1f, 0.20f), new Color(1f, 0.83f, 0.42f, 0.32f), new Color(0.21f, 0.88f, 1f, 0.10f));
            btn.onClick.AddListener(() =>
            {
                _collapseTimer = AutoCollapseSeconds;
                onClick?.Invoke();
            });

            iconComp = null;
            var iconTex = LoadRadioArt(iconArtKey);
            if (iconTex != null)
            {
                var iconGo = new GameObject("Icon", typeof(RectTransform));
                iconGo.transform.SetParent(go.transform, false);
                var irt = (RectTransform)iconGo.transform;
                irt.anchorMin = new Vector2(0.5f, 0.5f);
                irt.anchorMax = new Vector2(0.5f, 0.5f);
                irt.pivot = new Vector2(0.5f, 0.5f);
                float sz = Mathf.Min(width, height) - 8f;
                irt.sizeDelta = new Vector2(sz, sz);
                iconComp = iconGo.AddComponent<RawImage>();
                iconComp.texture = iconTex;
                iconComp.color = Color.white;
                iconComp.raycastTarget = false;
            }

            labelComp = CreateText(go.transform, "Label", label, 10, FontStyle.Bold, textColor, TextAnchor.MiddleCenter);
            var lrt = labelComp.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            if (iconComp != null) labelComp.enabled = false;
            return btn;
        }

        private Text CreateText(Transform parent, string name, string value, int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = value;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            txt.raycastTarget = false;
            return txt;
        }

        private static void SetRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void ApplyHoverTint(Button btn, Image hitImg, Color highlight, Color pressed, Color selected)
        {
            if (btn == null || hitImg == null) return;
            var normal = new Color(0f, 0f, 0f, 0.01f);
            hitImg.color = Color.white;
            hitImg.canvasRenderer.SetColor(normal);
            btn.targetGraphic = hitImg;
            btn.transition = Selectable.Transition.ColorTint;
            var cb = btn.colors;
            cb.normalColor = normal;
            cb.highlightedColor = highlight;
            cb.pressedColor = pressed;
            cb.selectedColor = selected;
            cb.disabledColor = new Color(0f, 0f, 0f, 0f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
        }

        private void AttachHoverTracker(GameObject target)
        {
            var trigger = target.AddComponent<EventTrigger>();

            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ =>
            {
                _isHovered = true;
                _collapseTimer = AutoCollapseSeconds;
            });
            trigger.triggers.Add(enter);

            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ =>
            {
                _isHovered = false;
                _collapseTimer = AutoCollapseSeconds;
            });
            trigger.triggers.Add(exit);
        }
    }
}
