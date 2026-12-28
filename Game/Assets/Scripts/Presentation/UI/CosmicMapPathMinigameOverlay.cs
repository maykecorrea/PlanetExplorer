using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Overlay AAA (UI Toolkit, Obsidian/Gold/Violeta Cósmico, bilíngue PT/EN) do Minigame
    /// "Caminho do Mapa Cósmico" (evento especial de 5% ao abrir qualquer Baú do Tesouro):
    /// - Assina automaticamente <see cref="GameSession.OnTreasureChestOpened"/> sem modificar <c>GameSession.cs</c>;
    /// - Aguarda o fechamento do <see cref="TreasureChestLootModalPanel"/> antes de abrir o tabuleiro 4×8;
    /// - Grade vertical 8 fileiras (fileira 7 no TOPO até fileira 0 na BASE) × 4 colunas;
    /// - Ao atingir 5/5 pedaços, persiste no <see cref="GameSession"/>, registra <c>planet_secret_aether</c> no
    ///   <see cref="StarGalaxySystem"/> / <see cref="StarMapSecretDiscovery"/> / <see cref="SpaceFlightWorld3DController"/> /
    ///   <see cref="StarMapRenderer"/>, tenta reproduzir a cutscene cinematográfica via
    ///   <see cref="CutsceneVideoOverlayController.TryPlayStoryCutscene"/> e exibe o modal narrativo de desbloqueio.
    /// </summary>
    public sealed class CosmicMapPathMinigameOverlay : MonoBehaviour
    {
        public const int ModalSortingOrder = 9986;
        public const string ModalOwnerKey = "CosmicMapPathMinigameOverlay";
        public const string CursorSourceKey = "cosmic-map-minigame";
        public const string SecretPlanetUnlockVideoRelativePath = "Videos/secret_planet_aether_unlock.mp4";

        private static CosmicMapPathMinigameOverlay _instance;

        private GameSession _session;
        private SpaceFlightWorld3DController _spaceFlight;
        private CosmicMapPathMinigameSession _activeBoard;
        private System.Random _fallbackRng;

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private VisualElement _root;
        private VisualElement _scrim;
        private VisualElement _minigameCard;
        private VisualElement _unlockModalCard;

        private Label _headerKickerLabel;
        private Label _titleLabel;
        private Label _attemptsPillLabel;
        private Label _piecesPillLabel;
        private VisualElement _piecesBarFill;
        private Label _statusBannerLabel;
        private Button _closeActionButton;
        private VisualElement[] _rowContainers;
        private Label[] _rowIndexLabels;
        private Button[,] _cellButtons;

        private Label _unlockKickerLabel;
        private Label _unlockTitleLabel;
        private Label _unlockBodyLabel;
        private Label _unlockRewardLabel;
        private Button _unlockConfirmButton;

        private bool _built;
        private bool _isOpen;
        private bool _isUnlockModalOpen;
        private bool _pendingTriggerAfterLootModal;
        private int _pendingTriggerFrame = -1;
        private bool _isSingletonOwner;
        private int? _pendingSeedOverride;
        private int _openedFrame = -999;
        private float _sessionPollTimer;
        private float _pulseClock;

        public static CosmicMapPathMinigameOverlay Instance => _instance;
        public bool IsOpen => _isOpen;
        public bool IsUnlockNarrativeModalOpen => _isUnlockModalOpen;
        public bool PendingTriggerAfterLootModal => _pendingTriggerAfterLootModal;
        public bool LastUnlockCutsceneAttempted { get; private set; }
        public CosmicMapPathMinigameSession CurrentMinigameSession => _activeBoard;
        public VisualElement ModalCard => _minigameCard;
        public VisualElement RootVisualElement => _root;

        public event Action<int, bool> OnCosmicMapPieceAwarded;
        public event Action OnSecretPlanetUnlocked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureGlobalBootstrapListener()
        {
            if (!Application.isPlaying) return;
            EnsureInstance();
        }

        public static CosmicMapPathMinigameOverlay EnsureInstance()
        {
            if (_instance != null) return _instance;
            var existing = FindFirstObjectByType<CosmicMapPathMinigameOverlay>();
            if (existing != null)
            {
                _instance = existing;
                existing._isSingletonOwner = true;
                return _instance;
            }

            var host = new GameObject("CosmicMapPathMinigameOverlay");
            if (Application.isPlaying)
                DontDestroyOnLoad(host);
            _instance = host.AddComponent<CosmicMapPathMinigameOverlay>();
            return _instance;
        }

        public static CosmicMapPathMinigameOverlay EnsureAttached(GameSession session, SpaceFlightWorld3DController spaceFlight = null)
        {
            var inst = EnsureInstance();
            if (inst != null)
                inst.BindSession(session, spaceFlight);
            return inst;
        }

        /// <summary>Limpa completamente o singleton e a UI em testes EditMode (zero vazamento entre testes).</summary>
        public static void ResetForTests()
        {
            if (_instance != null)
            {
                var go = _instance.gameObject;
                _instance.UnbindSession();
                _instance.CloseOverlayImmediate();
                _instance.DestroyUiObjects();
                _instance = null;
                if (go != null)
                {
                    if (Application.isPlaying) Destroy(go);
                    else DestroyImmediate(go);
                }
            }
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            GameCursorTheme.SetUiPointerRequired(CursorSourceKey, false);
        }

        public void BindSession(GameSession session, SpaceFlightWorld3DController spaceFlight = null)
        {
            if (spaceFlight != null)
                _spaceFlight = spaceFlight;

            if (ReferenceEquals(_session, session))
                return;

            UnbindSession();
            _session = session;
            if (_session != null)
                _session.OnTreasureChestOpened += HandleTreasureChestOpened;
        }

        public void UnbindSession()
        {
            if (_session != null)
            {
                _session.OnTreasureChestOpened -= HandleTreasureChestOpened;
                _session = null;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                _isSingletonOwner = false;
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }
            _instance = this;
            _isSingletonOwner = true;
        }

        private void OnDestroy()
        {
            if (!_isSingletonOwner)
                return;

            UnbindSession();
            CloseOverlayImmediate();
            DestroyUiObjects();
            if (_instance == this)
                _instance = null;
            _isSingletonOwner = false;
        }

        private void Update()
        {
            if (Application.isPlaying)
            {
                _sessionPollTimer -= Time.unscaledDeltaTime;
                if (_sessionPollTimer <= 0f)
                {
                    _sessionPollTimer = 0.45f;
                    var discovered = ResolveActiveSession();
                    if (discovered != null && !ReferenceEquals(discovered, _session))
                        BindSession(discovered, _spaceFlight);
                }
            }

            if (_pendingTriggerAfterLootModal && !_isOpen && !_isUnlockModalOpen && Time.frameCount > _pendingTriggerFrame)
            {
                var lootModal = FindFirstObjectByType<TreasureChestLootModalPanel>();
                bool lootBusy = lootModal != null && lootModal.IsVisibleOrClosing;
                if (!lootBusy)
                {
                    int? seed = _pendingSeedOverride;
                    _pendingTriggerAfterLootModal = false;
                    _pendingTriggerFrame = -1;
                    _pendingSeedOverride = null;
                    OpenMinigame(seed);
                }
            }

            if (_isOpen || _isUnlockModalOpen)
            {
                _pulseClock += Time.unscaledDeltaTime;
                UpdateActiveRowPulse();

                if (Time.frameCount > _openedFrame && DesktopInputRouter.WasCloseModalPressed())
                {
                    if (_isUnlockModalOpen)
                        CloseUnlockNarrativeModal();
                    else
                        CloseOverlay();
                }
            }
        }

        private void HandleTreasureChestOpened(TreasureChestOpenResult chestResult)
        {
            TryTriggerAfterChestOpen(chestResult, deterministicRoll01: null, boardSeedOverride: null);
        }

        /// <summary>
        /// Avalia o gatilho de 5% ao abrir um Baú do Tesouro.
        /// Aceita <paramref name="deterministicRoll01"/> para testes unitários 100% reproduzíveis.
        /// </summary>
        public bool TryTriggerAfterChestOpen(
            TreasureChestOpenResult chestResult,
            double? deterministicRoll01 = null,
            int? boardSeedOverride = null)
        {
            if (_isOpen || _isUnlockModalOpen || _pendingTriggerAfterLootModal)
                return false;

            if (chestResult != null && !chestResult.Ok)
                return false;

            if (_session == null)
            {
                var discovered = ResolveActiveSession();
                if (discovered != null) BindSession(discovered, _spaceFlight);
            }

            int pieces = _session != null ? _session.CosmicMapMinigamePiecesCollected : 0;
            bool alreadyUnlocked = _session != null && _session.SecretPlanetAetherUnlocked;
            if (alreadyUnlocked || CosmicMapPathMinigameSystem.IsSecretPlanetUnlocked(pieces))
                return false;

            bool triggered;
            if (deterministicRoll01.HasValue)
            {
                triggered = CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(pieces, deterministicRoll01.Value);
            }
            else
            {
                System.Random rng = _session != null ? _session.Rng : (_fallbackRng ?? (_fallbackRng = new System.Random()));
                triggered = CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(pieces, rng);
            }

            if (!triggered)
                return false;

            var lootModal = FindFirstObjectByType<TreasureChestLootModalPanel>();
            bool shouldDeferForLootModal = (Application.isPlaying && lootModal != null)
                || (lootModal != null && lootModal.IsVisibleOrClosing);
            if (shouldDeferForLootModal)
            {
                _pendingTriggerAfterLootModal = true;
                _pendingTriggerFrame = Time.frameCount;
                _pendingSeedOverride = boardSeedOverride;
                return true;
            }

            OpenMinigame(boardSeedOverride);
            return true;
        }

        /// <summary>Abre o tabuleiro 4×8 do Minigame "Caminho do Mapa Cósmico".</summary>
        public void OpenMinigame(int? seedOverride = null)
        {
            EnsureUi();

            int initialPieces = _session != null ? _session.CosmicMapMinigamePiecesCollected : 0;
            int seed = seedOverride ?? ((_session != null && _session.Rng != null)
                ? _session.Rng.Next(1, int.MaxValue)
                : System.Environment.TickCount);

            _activeBoard = CosmicMapPathMinigameSystem.StartSession(
                seed,
                initialPiecesCollected: initialPieces,
                maxAttempts: CosmicMapPathMinigameSystem.DefaultMaxAttempts);

            _isOpen = true;
            _isUnlockModalOpen = false;
            _openedFrame = Time.frameCount;
            _pulseClock = 0f;

            if (_scrim != null) _scrim.style.display = DisplayStyle.Flex;
            if (_minigameCard != null) _minigameCard.style.display = DisplayStyle.Flex;
            if (_unlockModalCard != null) _unlockModalCard.style.display = DisplayStyle.None;

            UIInputBlocker.SetModalOpen(ModalOwnerKey, true);
            GameCursorTheme.SetUiPointerRequired(CursorSourceKey, true);
            SfxBus.RaisePanel(CursorSourceKey, true);
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiOpenModal, 0.85f);

            RefreshBoardVisuals();
        }

        /// <summary>Processa a escolha de uma célula (row, col) no tabuleiro ativo (usado pela UI e testes EditMode).</summary>
        public bool SimulateCellClick(int row, int col)
        {
            return HandleCellClicked(row, col);
        }

        private bool HandleCellClicked(int row, int col)
        {
            if (!_isOpen || _activeBoard == null || _activeBoard.IsFinished)
                return false;

            bool accepted = _activeBoard.SelectCell(row, col);
            if (!accepted)
                return false;

            CosmicMapStepOutcome outcome = _activeBoard.LastStepOutcome;
            if (outcome == CosmicMapStepOutcome.SafeAdvance)
            {
                GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiClick, 0.9f);
            }
            else if (outcome == CosmicMapStepOutcome.TrapHit)
            {
                GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiCloseModal, 0.85f);
            }
            else if (outcome == CosmicMapStepOutcome.BoardDefeated)
            {
                GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiCloseModal, 0.95f);
            }
            else if (outcome == CosmicMapStepOutcome.BoardWon)
            {
                GameAudioManager.Instance?.PlaySfx(GameSfxKind.LevelUp, 0.95f);
                HandleMinigameVictory();
            }

            RefreshBoardVisuals();
            return true;
        }

        private void HandleMinigameVictory()
        {
            bool newlyUnlockedSecretPlanet = false;
            int totalPieces = _activeBoard != null ? _activeBoard.PiecesCollected : 1;

            if (_session != null)
            {
                totalPieces = _session.RecordCosmicMapPieceCollected(out newlyUnlockedSecretPlanet);
            }
            else if (_activeBoard != null && _activeBoard.SecretPlanetAetherUnlocked)
            {
                newlyUnlockedSecretPlanet = true;
            }

            OnCosmicMapPieceAwarded?.Invoke(totalPieces, newlyUnlockedSecretPlanet);

            if (newlyUnlockedSecretPlanet)
            {
                TriggerSecretPlanetUnlockSequence();
            }
        }

        private void TriggerSecretPlanetUnlockSequence()
        {
            LastUnlockCutsceneAttempted = true;

            // 1. Registra no StarGalaxySystem, StarMapSecretDiscovery, SpaceFlight3D e StarMapRenderer
            _session?.Galaxy?.EnsureSecretPlanetAetherUnlocked();
            StarMapSecretDiscovery.MarkDiscovered(SecretPlanetBiomeRegistry.SecretPlanetId);

            var spaceFlight = _spaceFlight != null ? _spaceFlight : FindFirstObjectByType<SpaceFlightWorld3DController>();
            if (spaceFlight != null)
                spaceFlight.SyncSecretPlanetAetherSpawnState();

            var starMap = FindFirstObjectByType<StarMapRenderer>();
            if (starMap != null)
                starMap.SetSecretPlanetUnlocked(true);

            OnSecretPlanetUnlocked?.Invoke();

            // 2. Fecha a grade do minigame e tenta reproduzir a cutscene de desbloqueio (ou segue direto para o modal narrativo se ausente/ocupada)
            _isOpen = false;
            if (_minigameCard != null)
                _minigameCard.style.display = DisplayStyle.None;
            if (_scrim != null)
                _scrim.style.display = DisplayStyle.None;

            if (Application.isPlaying)
            {
                var cutscene = FindFirstObjectByType<CutsceneVideoOverlayController>();
                if (cutscene == null)
                {
                    var cutGo = new GameObject("SecretPlanetUnlockCutsceneHost");
                    cutscene = cutGo.AddComponent<CutsceneVideoOverlayController>();
                }

                if (cutscene == null || cutscene.IsPlaying)
                {
                    ShowSecretPlanetUnlockedModal();
                }
                else
                {
                    cutscene.TryPlayStoryCutscene(
                        SecretPlanetUnlockVideoRelativePath,
                        onCompleted: _ => ShowSecretPlanetUnlockedModal(),
                        hideHud: true,
                        playVideoAudio: true);
                }
            }
            else
            {
                ShowSecretPlanetUnlockedModal();
            }
        }

        public void ShowSecretPlanetUnlockedModal()
        {
            EnsureUi();
            _isOpen = false;
            _isUnlockModalOpen = true;
            _openedFrame = Time.frameCount;

            if (_scrim != null) _scrim.style.display = DisplayStyle.Flex;
            if (_minigameCard != null) _minigameCard.style.display = DisplayStyle.None;
            if (_unlockModalCard != null) _unlockModalCard.style.display = DisplayStyle.Flex;

            UIInputBlocker.SetModalOpen(ModalOwnerKey, true);
            GameCursorTheme.SetUiPointerRequired(CursorSourceKey, true);
            RefreshUnlockModalTexts();
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.LevelUp, 1.0f);
        }

        public void CloseUnlockNarrativeModal()
        {
            _isUnlockModalOpen = false;
            SfxBus.RaisePanel(CursorSourceKey, false);
            CloseOverlayImmediate();
        }

        public void CloseOverlay()
        {
            if (!_isOpen && !_isUnlockModalOpen) return;
            SfxBus.RaisePanel(CursorSourceKey, false);
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiCloseModal, 0.75f);
            CloseOverlayImmediate();
        }

        private void CloseOverlayImmediate()
        {
            _isOpen = false;
            _isUnlockModalOpen = false;
            _pendingTriggerAfterLootModal = false;
            _pendingTriggerFrame = -1;
            if (_scrim != null) _scrim.style.display = DisplayStyle.None;
            if (_minigameCard != null) _minigameCard.style.display = DisplayStyle.None;
            if (_unlockModalCard != null) _unlockModalCard.style.display = DisplayStyle.None;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            GameCursorTheme.SetUiPointerRequired(CursorSourceKey, false);
        }

        private void DestroyUiObjects()
        {
            if (_scrim != null)
                UIInputBlocker.UnregisterPickArea(_scrim);
            if (_root != null)
                UIInputBlocker.UnregisterPanelRoot(_root);

            if (_docGo != null)
            {
                if (Application.isPlaying) Destroy(_docGo);
                else DestroyImmediate(_docGo);
                _docGo = null;
            }
            if (_panelSettings != null)
            {
                if (Application.isPlaying) Destroy(_panelSettings);
                else DestroyImmediate(_panelSettings);
                _panelSettings = null;
            }
            _document = null;
            _root = null;
            _scrim = null;
            _minigameCard = null;
            _unlockModalCard = null;
            _built = false;
        }

        // =========================================================================
        // CONSTRUÇÃO DA INTERFACE UI TOOLKIT (COSMIC OBSIDIAN / GOLD / VIOLET AAA)
        // =========================================================================

        private void EnsureUi()
        {
            if (_built && _scrim != null && _docGo != null)
                return;

            UguiEventSystemBootstrap.Ensure();

            _docGo = new GameObject("CosmicMapPathMinigameOverlay_UIDoc");
            if (Application.isPlaying)
                DontDestroyOnLoad(_docGo);
            else if (gameObject.scene.IsValid())
                SceneManager.MoveGameObjectToScene(_docGo, gameObject.scene);

            _docGo.SetActive(false);
            _document = _docGo.AddComponent<UIDocument>();

            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _panelSettings = sharedPs != null
                ? Instantiate(sharedPs)
                : ScriptableObject.CreateInstance<PanelSettings>();
            if (_panelSettings.themeStyleSheet == null)
            {
                var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defaultTheme != null) _panelSettings.themeStyleSheet = defaultTheme;
            }
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = ModalSortingOrder;
            _document.panelSettings = _panelSettings;
            _docGo.SetActive(true);

            _root = _document.rootVisualElement;
            _root.Clear();
            _root.pickingMode = PickingMode.Ignore;
            UIInputBlocker.RegisterPanelRoot(_root);

            _scrim = new VisualElement { name = "CosmicMapMinigameScrim", pickingMode = PickingMode.Position };
            _scrim.style.position = Position.Absolute;
            _scrim.style.left = 0;
            _scrim.style.right = 0;
            _scrim.style.top = 0;
            _scrim.style.bottom = 0;
            _scrim.style.backgroundColor = new Color(0.02f, 0.03f, 0.08f, 0.84f);
            _scrim.style.justifyContent = Justify.Center;
            _scrim.style.alignItems = Align.Center;
            _scrim.style.display = DisplayStyle.None;
            UIInputBlocker.RegisterPickArea(_scrim);
            _root.Add(_scrim);

            BuildMinigameCard(_scrim);
            BuildUnlockNarrativeCard(_scrim);

            UIInputBlocker.AllowFreeCursorModifierClicksInHierarchy(_root, disableFocusable: true);
            _built = true;
        }

        private const string BgMinigamePath = "Textures/UI/SpaceCombat/bg_cosmic_map_minigame";
        private const string FrameMinigamePath = "Textures/UI/SpaceCombat/frame_cosmic_map_minigame";
        private const string IconCmapHiddenPath = "Textures/UI/SpaceCombat/Minigame/icon_cmap_hidden";
        private const string IconCmapSafePath = "Textures/UI/SpaceCombat/Minigame/icon_cmap_safe";
        private const string IconCmapTrapPath = "Textures/UI/SpaceCombat/Minigame/icon_cmap_trap";
        private const string IconCmapPiecePath = "Textures/UI/SpaceCombat/Minigame/icon_cmap_map_piece";
        private const string IconCloseFallbackPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_close";

        private void BuildMinigameCard(VisualElement parent)
        {
            _minigameCard = new VisualElement { name = "CosmicMapMinigameCard" };
            _minigameCard.style.width = 640;
            _minigameCard.style.paddingLeft = 30;
            _minigameCard.style.paddingRight = 30;
            _minigameCard.style.paddingTop = 26;
            _minigameCard.style.paddingBottom = 26;
            _minigameCard.style.backgroundColor = new Color(0.035f, 0.045f, 0.105f, 0.96f);
            _minigameCard.style.overflow = Overflow.Hidden;
            SetBorder(_minigameCard, 2f, CosmicTheme.Gold, 12f);
            CosmicSkin.Attach(_minigameCard, CosmicSurface.Panel, CosmicTheme.Gold);

            var bgTex = Resources.Load<Texture2D>(BgMinigamePath);
            if (bgTex != null)
            {
                var bgEl = new VisualElement { pickingMode = PickingMode.Ignore };
                bgEl.style.position = Position.Absolute;
                bgEl.style.left = 0; bgEl.style.right = 0; bgEl.style.top = 0; bgEl.style.bottom = 0;
                bgEl.style.backgroundImage = new StyleBackground(bgTex);
                bgEl.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                bgEl.style.opacity = 0.34f;
                _minigameCard.Add(bgEl);
            }
            parent.Add(_minigameCard);

            _headerKickerLabel = new Label();
            _headerKickerLabel.style.fontSize = 12;
            _headerKickerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _headerKickerLabel.style.color = CosmicTheme.Gold;
            _headerKickerLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _headerKickerLabel.style.marginBottom = 4;
            _minigameCard.Add(_headerKickerLabel);

            _titleLabel = new Label();
            _titleLabel.style.fontSize = 24;
            _titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _titleLabel.style.color = Color.white;
            _titleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _titleLabel.style.marginBottom = 12;
            _minigameCard.Add(_titleLabel);

            // Barra superior: Tentativas X/5 + Pedaços do Mapa Y/5
            var hudRow = new VisualElement();
            hudRow.style.flexDirection = FlexDirection.Row;
            hudRow.style.justifyContent = Justify.SpaceBetween;
            hudRow.style.alignItems = Align.Center;
            hudRow.style.marginBottom = 8;
            _minigameCard.Add(hudRow);

            _attemptsPillLabel = CreatePillLabel(new Color(0.24f, 0.14f, 0.04f, 0.94f), CosmicTheme.Gold);
            _piecesPillLabel = CreatePillLabel(new Color(0.14f, 0.08f, 0.24f, 0.94f), CosmicTheme.Magenta);
            var pieceWrap = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var pieceIcon = CosmicUi.CreateInlineImageIcon(IconCmapPiecePath, 20f, "cmap_piece_hdr_icon");
            if (pieceIcon != null) { pieceIcon.style.marginRight = 6; pieceWrap.Add(pieceIcon); }
            pieceWrap.Add(_piecesPillLabel);
            hudRow.Add(_attemptsPillLabel);
            hudRow.Add(pieceWrap);

            var barTrack = new VisualElement();
            barTrack.style.height = 8;
            barTrack.style.width = Length.Percent(100);
            barTrack.style.backgroundColor = new Color(0.08f, 0.10f, 0.18f, 0.95f);
            SetBorder(barTrack, 1f, new Color(0.76f, 0.56f, 0.22f, 0.65f), 4f);
            barTrack.style.marginBottom = 14;
            barTrack.style.overflow = Overflow.Hidden;
            _minigameCard.Add(barTrack);

            _piecesBarFill = new VisualElement();
            _piecesBarFill.style.height = Length.Percent(100);
            _piecesBarFill.style.width = Length.Percent(0);
            _piecesBarFill.style.backgroundColor = CosmicTheme.Gold;
            barTrack.Add(_piecesBarFill);

            // Grade 8 fileiras × 4 colunas (renderizada de fileira 7 no TOPO até fileira 0 na BASE!)
            var gridBox = new VisualElement { name = "CosmicMapGridBox" };
            gridBox.style.paddingLeft = 10;
            gridBox.style.paddingRight = 10;
            gridBox.style.paddingTop = 10;
            gridBox.style.paddingBottom = 10;
            gridBox.style.backgroundColor = new Color(0.02f, 0.028f, 0.068f, 0.92f);
            SetBorder(gridBox, 1.5f, new Color(0.55f, 0.36f, 0.92f, 0.58f), 10f);
            gridBox.style.marginBottom = 12;
            _minigameCard.Add(gridBox);

            _rowContainers = new VisualElement[CosmicMapPathMinigameSystem.Rows];
            _rowIndexLabels = new Label[CosmicMapPathMinigameSystem.Rows];
            _cellButtons = new Button[CosmicMapPathMinigameSystem.Rows, CosmicMapPathMinigameSystem.Cols];

            for (int r = CosmicMapPathMinigameSystem.Rows - 1; r >= 0; r--)
            {
                var rowEl = new VisualElement { name = $"CosmicMapRow_{r}" };
                rowEl.style.flexDirection = FlexDirection.Row;
                rowEl.style.alignItems = Align.Center;
                rowEl.style.justifyContent = Justify.SpaceBetween;
                rowEl.style.paddingLeft = 6;
                rowEl.style.paddingRight = 6;
                rowEl.style.paddingTop = 4;
                rowEl.style.paddingBottom = 4;
                rowEl.style.marginBottom = r > 0 ? 5 : 0;
                SetBorder(rowEl, 1f, new Color(0.25f, 0.30f, 0.45f, 0.35f), 7f);
                gridBox.Add(rowEl);
                _rowContainers[r] = rowEl;

                var idxLabel = new Label($"R{r + 1}");
                idxLabel.style.width = 36;
                idxLabel.style.fontSize = 12;
                idxLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
                idxLabel.style.color = new Color(0.75f, 0.80f, 0.92f);
                idxLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
                rowEl.Add(idxLabel);
                _rowIndexLabels[r] = idxLabel;

                for (int c = 0; c < CosmicMapPathMinigameSystem.Cols; c++)
                {
                    int capturedRow = r;
                    int capturedCol = c;
                    var btn = new Button(() => HandleCellClicked(capturedRow, capturedCol))
                    {
                        name = $"CosmicMapCell_{r}_{c}",
                        text = "?"
                    };
                    btn.style.width = 112;
                    btn.style.height = 46;
                    btn.style.marginLeft = 4;
                    btn.style.marginRight = 4;
                    btn.style.fontSize = 18;
                    btn.style.unityFontStyleAndWeight = FontStyle.Bold;
                    SetBorder(btn, 1.5f, new Color(0.32f, 0.42f, 0.62f, 0.55f), 6f);
                    rowEl.Add(btn);
                    _cellButtons[r, c] = btn;
                }
            }

            _statusBannerLabel = new Label();
            _statusBannerLabel.style.fontSize = 14;
            _statusBannerLabel.style.whiteSpace = WhiteSpace.Normal;
            _statusBannerLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _statusBannerLabel.style.color = CosmicTheme.TextBody;
            _statusBannerLabel.style.marginBottom = 14;
            _minigameCard.Add(_statusBannerLabel);

            var footerRow = new VisualElement();
            footerRow.style.flexDirection = FlexDirection.Row;
            footerRow.style.justifyContent = Justify.Center;
            _minigameCard.Add(footerRow);

            _closeActionButton = new Button(CloseOverlay);
            _closeActionButton.style.height = 40;
            _closeActionButton.style.minWidth = 220;
            _closeActionButton.style.fontSize = 14;
            _closeActionButton.style.unityFontStyleAndWeight = FontStyle.Bold;
            _closeActionButton.style.color = Color.white;
            _closeActionButton.style.backgroundColor = new Color(0.16f, 0.24f, 0.44f, 0.96f);
            SetBorder(_closeActionButton, 1.5f, CosmicTheme.Gold, 8f);
            footerRow.Add(_closeActionButton);

            var frameTex = Resources.Load<Texture2D>(FrameMinigamePath);
            if (frameTex != null)
            {
                var frameEl = new VisualElement { pickingMode = PickingMode.Ignore };
                frameEl.style.position = Position.Absolute;
                frameEl.style.left = 0; frameEl.style.right = 0; frameEl.style.top = 0; frameEl.style.bottom = 0;
                frameEl.style.backgroundImage = new StyleBackground(frameTex);
                frameEl.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                frameEl.style.unitySliceLeft = 268;
                frameEl.style.unitySliceRight = 268;
                frameEl.style.unitySliceTop = 268;
                frameEl.style.unitySliceBottom = 268;
                frameEl.style.unitySliceScale = 0.24f;
                _minigameCard.Add(frameEl);
            }
        }

        private void BuildUnlockNarrativeCard(VisualElement parent)
        {
            _unlockModalCard = new VisualElement { name = "SecretPlanetUnlockNarrativeCard" };
            _unlockModalCard.style.width = 680;
            _unlockModalCard.style.paddingLeft = 32;
            _unlockModalCard.style.paddingRight = 32;
            _unlockModalCard.style.paddingTop = 28;
            _unlockModalCard.style.paddingBottom = 28;
            _unlockModalCard.style.backgroundColor = new Color(0.04f, 0.03f, 0.11f, 0.97f);
            _unlockModalCard.style.overflow = Overflow.Hidden;
            SetBorder(_unlockModalCard, 2.5f, CosmicTheme.Magenta, 14f);
            CosmicSkin.Attach(_unlockModalCard, CosmicSurface.Panel, CosmicTheme.Magenta);
            _unlockModalCard.style.display = DisplayStyle.None;

            var bgTex = Resources.Load<Texture2D>(BgMinigamePath);
            if (bgTex != null)
            {
                var bgEl = new VisualElement { pickingMode = PickingMode.Ignore };
                bgEl.style.position = Position.Absolute;
                bgEl.style.left = 0; bgEl.style.right = 0; bgEl.style.top = 0; bgEl.style.bottom = 0;
                bgEl.style.backgroundImage = new StyleBackground(bgTex);
                bgEl.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                bgEl.style.opacity = 0.32f;
                _unlockModalCard.Add(bgEl);
            }
            parent.Add(_unlockModalCard);

            var pieceHeroIcon = CosmicUi.CreateInlineImageIcon(IconCmapPiecePath, 54f, "cmap_unlock_piece_icon");
            if (pieceHeroIcon != null)
            {
                pieceHeroIcon.style.alignSelf = Align.Center;
                pieceHeroIcon.style.marginBottom = 8;
                _unlockModalCard.Add(pieceHeroIcon);
            }

            _unlockKickerLabel = new Label();
            _unlockKickerLabel.style.fontSize = 13;
            _unlockKickerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _unlockKickerLabel.style.color = CosmicTheme.Gold;
            _unlockKickerLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _unlockKickerLabel.style.marginBottom = 6;
            _unlockModalCard.Add(_unlockKickerLabel);

            _unlockTitleLabel = new Label();
            _unlockTitleLabel.style.fontSize = 26;
            _unlockTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _unlockTitleLabel.style.color = Color.white;
            _unlockTitleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _unlockTitleLabel.style.marginBottom = 14;
            _unlockModalCard.Add(_unlockTitleLabel);

            _unlockBodyLabel = new Label();
            _unlockBodyLabel.style.fontSize = 15;
            _unlockBodyLabel.style.whiteSpace = WhiteSpace.Normal;
            _unlockBodyLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _unlockBodyLabel.style.color = new Color(0.86f, 0.91f, 0.99f);
            _unlockBodyLabel.style.marginBottom = 14;
            _unlockModalCard.Add(_unlockBodyLabel);

            _unlockRewardLabel = new Label();
            _unlockRewardLabel.style.fontSize = 14;
            _unlockRewardLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _unlockRewardLabel.style.whiteSpace = WhiteSpace.Normal;
            _unlockRewardLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _unlockRewardLabel.style.color = CosmicTheme.Gold;
            _unlockRewardLabel.style.backgroundColor = new Color(0.18f, 0.09f, 0.28f, 0.92f);
            _unlockRewardLabel.style.paddingLeft = 14;
            _unlockRewardLabel.style.paddingRight = 14;
            _unlockRewardLabel.style.paddingTop = 10;
            _unlockRewardLabel.style.paddingBottom = 10;
            SetBorder(_unlockRewardLabel, 1.5f, CosmicTheme.Gold, 8f);
            _unlockRewardLabel.style.marginBottom = 18;
            _unlockModalCard.Add(_unlockRewardLabel);

            var btnHost = new VisualElement();
            btnHost.style.flexDirection = FlexDirection.Row;
            btnHost.style.justifyContent = Justify.Center;
            _unlockModalCard.Add(btnHost);

            _unlockConfirmButton = new Button(CloseUnlockNarrativeModal);
            _unlockConfirmButton.style.height = 44;
            _unlockConfirmButton.style.minWidth = 280;
            _unlockConfirmButton.style.fontSize = 15;
            _unlockConfirmButton.style.unityFontStyleAndWeight = FontStyle.Bold;
            _unlockConfirmButton.style.color = CosmicTheme.TextOnGold;
            _unlockConfirmButton.style.backgroundColor = CosmicTheme.Gold;
            SetBorder(_unlockConfirmButton, 1.5f, Color.white, 8f);
            btnHost.Add(_unlockConfirmButton);

            var frameTex = Resources.Load<Texture2D>(FrameMinigamePath);
            if (frameTex != null)
            {
                var frameEl = new VisualElement { pickingMode = PickingMode.Ignore };
                frameEl.style.position = Position.Absolute;
                frameEl.style.left = 0; frameEl.style.right = 0; frameEl.style.top = 0; frameEl.style.bottom = 0;
                frameEl.style.backgroundImage = new StyleBackground(frameTex);
                frameEl.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                frameEl.style.unitySliceLeft = 268;
                frameEl.style.unitySliceRight = 268;
                frameEl.style.unitySliceTop = 268;
                frameEl.style.unitySliceBottom = 268;
                frameEl.style.unitySliceScale = 0.24f;
                _unlockModalCard.Add(frameEl);
            }
        }

        private void RefreshBoardVisuals()
        {
            if (!_built || _activeBoard == null) return;

            int shownPieces = _session != null ? _session.CosmicMapMinigamePiecesCollected : _activeBoard.PiecesCollected;
            _headerKickerLabel.text = T("✦ EVENTO ESPECIAL DE BAÚ (5%) · MAPA ESTELAR SECRETO ✦", "✦ SPECIAL CHEST EVENT (5%) · SECRET STAR MAP ✦");
            _titleLabel.text = T("CAMINHO DO MAPA CÓSMICO", "COSMIC MAP PATH");
            _attemptsPillLabel.text = T(
                $"TENTATIVAS: {_activeBoard.RemainingAttempts}/{_activeBoard.MaxAttempts}",
                $"ATTEMPTS: {_activeBoard.RemainingAttempts}/{_activeBoard.MaxAttempts}");
            _piecesPillLabel.text = T(
                $"PEDAÇOS DO MAPA: {shownPieces}/{CosmicMapPathMinigameSystem.PiecesRequired}",
                $"MAP PIECES: {shownPieces}/{CosmicMapPathMinigameSystem.PiecesRequired}");

            float pct = Mathf.Clamp01(shownPieces / (float)CosmicMapPathMinigameSystem.PiecesRequired) * 100f;
            _piecesBarFill.style.width = Length.Percent(pct);

            for (int r = 0; r < CosmicMapPathMinigameSystem.Rows; r++)
            {
                bool isCurrent = !_activeBoard.IsFinished && r == _activeBoard.CurrentRow;
                bool isCleared = r < _activeBoard.CurrentRow;
                bool isFuture = r > _activeBoard.CurrentRow;
                bool trapsRevealed = _activeBoard.IsRowRevealed(r);

                var rowEl = _rowContainers[r];
                if (rowEl != null)
                {
                    if (isCurrent)
                    {
                        rowEl.style.backgroundColor = new Color(0.22f, 0.16f, 0.04f, 0.55f);
                        SetBorderColor(rowEl, CosmicTheme.Gold);
                    }
                    else if (isCleared)
                    {
                        rowEl.style.backgroundColor = new Color(0.05f, 0.18f, 0.16f, 0.48f);
                        SetBorderColor(rowEl, new Color(0.22f, 0.88f, 0.72f, 0.65f));
                    }
                    else
                    {
                        rowEl.style.backgroundColor = new Color(0.04f, 0.05f, 0.10f, 0.35f);
                        SetBorderColor(rowEl, new Color(0.22f, 0.26f, 0.40f, 0.30f));
                    }
                }

                if (_rowIndexLabels[r] != null)
                {
                    _rowIndexLabels[r].text = r == CosmicMapPathMinigameSystem.Rows - 1 ? "★8" : $"{r + 1}";
                    _rowIndexLabels[r].style.color = isCurrent
                        ? CosmicTheme.Gold
                        : (isCleared ? new Color(0.32f, 0.96f, 0.78f) : new Color(0.55f, 0.60f, 0.75f));
                }

                var safeIconTex = Resources.Load<Texture2D>(IconCmapSafePath);
                var trapIconTex = Resources.Load<Texture2D>(IconCmapTrapPath);
                var hiddenIconTex = Resources.Load<Texture2D>(IconCmapHiddenPath);

                for (int c = 0; c < CosmicMapPathMinigameSystem.Cols; c++)
                {
                    var btn = _cellButtons[r, c];
                    var cell = _activeBoard.GetCell(r, c);
                    if (btn == null || cell == null) continue;

                    btn.SetEnabled(isCurrent);
                    if (cell.IsSelected && cell.IsSafe)
                    {
                        ApplyCellIconOrText(btn, safeIconTex, "✦");
                        btn.style.backgroundColor = new Color(0.10f, 0.46f, 0.34f, 0.95f);
                        btn.style.color = CosmicTheme.Gold;
                        SetBorderColor(btn, new Color(0.30f, 0.98f, 0.76f, 0.95f));
                    }
                    else if (cell.IsRevealed && cell.IsTrap)
                    {
                        ApplyCellIconOrText(btn, trapIconTex, "✕");
                        btn.style.backgroundColor = new Color(0.46f, 0.08f, 0.12f, 0.95f);
                        btn.style.color = new Color(1.00f, 0.42f, 0.48f);
                        SetBorderColor(btn, new Color(0.96f, 0.24f, 0.30f, 0.95f));
                    }
                    else if (isCurrent)
                    {
                        ApplyCellIconOrText(btn, hiddenIconTex, trapsRevealed ? "◆" : "◇");
                        btn.style.backgroundColor = new Color(0.14f, 0.17f, 0.30f, 0.96f);
                        btn.style.color = CosmicTheme.Gold;
                        SetBorderColor(btn, CosmicTheme.Gold);
                    }
                    else if (isCleared)
                    {
                        ApplyCellIconOrText(btn, null, "·");
                        btn.style.backgroundColor = new Color(0.05f, 0.09f, 0.14f, 0.70f);
                        btn.style.color = new Color(0.42f, 0.56f, 0.66f);
                        SetBorderColor(btn, new Color(0.20f, 0.34f, 0.44f, 0.45f));
                    }
                    else if (isFuture)
                    {
                        ApplyCellIconOrText(btn, hiddenIconTex, "·");
                        btn.style.backgroundColor = new Color(0.04f, 0.05f, 0.11f, 0.78f);
                        btn.style.color = new Color(0.36f, 0.40f, 0.56f);
                        SetBorderColor(btn, new Color(0.22f, 0.26f, 0.42f, 0.40f));
                    }
                }
            }

            if (_activeBoard.IsWon)
            {
                _statusBannerLabel.style.color = new Color(0.36f, 1.00f, 0.76f);
                _statusBannerLabel.text = T(
                    $"VITÓRIA! +1 Pedaço do Mapa Cósmico obtido! ({shownPieces}/{CosmicMapPathMinigameSystem.PiecesRequired})",
                    $"VICTORY! +1 Cosmic Map Piece earned! ({shownPieces}/{CosmicMapPathMinigameSystem.PiecesRequired})");
                CosmicUi.SetButtonIconAndText(_closeActionButton, "Textures/UI/PlanetaryConquest/Icons/icon_pc_check", T("CONTINUAR", "CONTINUE"), 15f, 6f);
            }
            else if (_activeBoard.IsFailed)
            {
                _statusBannerLabel.style.color = new Color(1.00f, 0.46f, 0.50f);
                _statusBannerLabel.text = T(
                    "Tentativas esgotadas! Tente novamente ao abrir outro Baú do Tesouro.",
                    "Out of attempts! Try again the next time a Treasure Chest triggers the map.");
                CosmicUi.SetButtonIconAndText(_closeActionButton, IconCloseFallbackPath, T("FECHAR [ESC]", "CLOSE [ESC]"), 15f, 6f);
            }
            else if (_activeBoard.LastStepOutcome == CosmicMapStepOutcome.TrapHit)
            {
                _statusBannerLabel.style.color = new Color(1.00f, 0.68f, 0.36f);
                _statusBannerLabel.text = T(
                    $"Armadilha atingida! Todas as armadilhas desta fileira foram reveladas — tente novamente ({_activeBoard.RemainingAttempts}/{_activeBoard.MaxAttempts}).",
                    $"Trap triggered! All traps on this row are now revealed — try again ({_activeBoard.RemainingAttempts}/{_activeBoard.MaxAttempts}).");
                CosmicUi.SetButtonIconAndText(_closeActionButton, IconCloseFallbackPath, T("ABANDONAR [ESC]", "LEAVE [ESC]"), 15f, 6f);
            }
            else
            {
                _statusBannerLabel.style.color = CosmicTheme.TextBody;
                _statusBannerLabel.text = T(
                    "Suba da fileira 1 até o topo (8). Cada fileira possui 2 casas seguras e 2 armadilhas.",
                    "Climb from row 1 to the summit (8). Each row holds 2 safe runes and 2 traps.");
                CosmicUi.SetButtonIconAndText(_closeActionButton, IconCloseFallbackPath, T("FECHAR [ESC]", "CLOSE [ESC]"), 15f, 6f);
            }
        }

        private static void ApplyCellIconOrText(Button btn, Texture2D iconTex, string fallbackText)
        {
            var oldIcon = btn.Q<VisualElement>("cmap_cell_png");
            if (iconTex != null)
            {
                btn.text = "";
                if (oldIcon == null)
                {
                    oldIcon = new VisualElement { name = "cmap_cell_png", pickingMode = PickingMode.Ignore };
                    oldIcon.style.width = 30;
                    oldIcon.style.height = 30;
                    oldIcon.style.alignSelf = Align.Center;
                    oldIcon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                    btn.style.alignItems = Align.Center;
                    btn.style.justifyContent = Justify.Center;
                    btn.Add(oldIcon);
                }
                oldIcon.style.display = DisplayStyle.Flex;
                oldIcon.style.backgroundImage = new StyleBackground(iconTex);
            }
            else
            {
                if (oldIcon != null) oldIcon.style.display = DisplayStyle.None;
                btn.text = fallbackText;
            }
        }

        private void RefreshUnlockModalTexts()
        {
            if (!_built) return;
            _unlockKickerLabel.text = T("★ 5/5 PEDAÇOS DO MAPA CÓSMICO REUNIDOS ★", "★ 5/5 COSMIC MAP PIECES ASSEMBLED ★");
            _unlockTitleLabel.text = T(
                "PLANETA SECRETO DESBLOQUEADO: SANTUÁRIO DO ÉTER",
                "SECRET PLANET UNLOCKED: AETHER SANCTUARY");
            _unlockBodyLabel.text = T(
                "Os 5 fragmentos do Mapa Cósmico ressoaram em uníssono e revelaram as coordenadas ocultas do Planeta Secreto Santuário do Éter (planet_secret_aether) no Mapa Estelar do Voo Espacial 3D!\n\nVoe até o Santuário do Éter, enfrente o Guardião do Éter e sintonize o Altar para despertar uma linhagem arcana lendária.",
                "All 5 Cosmic Map fragments resonated together and revealed the hidden coordinates of the Secret Planet Aether Sanctuary (planet_secret_aether) on the 3D Space Flight Star Map!\n\nFly to Aether Sanctuary, overcome the Aether Guardian, and attune the Sanctum Altar to awaken a legendary arcane lineage.");
            _unlockRewardLabel.text = T(
                $"RECOMPENSA DO SANTUÁRIO: Classe Especial Secreta {SpecialCosmicMageClassSystem.ClassDisplayNamePt} ({SpecialCosmicMageClassSystem.ClassId})",
                $"SANCTUARY REWARD: Secret Special Class {SpecialCosmicMageClassSystem.ClassDisplayNameEn} ({SpecialCosmicMageClassSystem.ClassId})");
            _unlockConfirmButton.text = T("VER NO MAPA ESTELAR [ESC]", "EXPLORE THE STAR MAP [ESC]");
        }

        private void UpdateActiveRowPulse()
        {
            if (!_isOpen || _activeBoard == null || _activeBoard.IsFinished || _rowContainers == null)
                return;
            int r = _activeBoard.CurrentRow;
            if (r < 0 || r >= _rowContainers.Length || _rowContainers[r] == null)
                return;

            float pulse = 0.65f + 0.35f * Mathf.Sin(_pulseClock * 5.2f);
            Color glowGold = Color.Lerp(CosmicTheme.GoldDeep, CosmicTheme.Gold, pulse);
            SetBorderColor(_rowContainers[r], glowGold);
        }

        private static GameSession ResolveActiveSession()
        {
            if (KharDunSceneRuntimeController.SharedPhase1Session != null)
                return KharDunSceneRuntimeController.SharedPhase1Session;
            var khar = FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (khar != null && khar.Session != null) return khar.Session;
            var boot = FindFirstObjectByType<GameBootstrapController>();
            if (boot != null && boot.Session != null) return boot.Session;
            return null;
        }

        private static Label CreatePillLabel(Color bg, Color borderColor)
        {
            var lbl = new Label();
            lbl.style.fontSize = 13;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = borderColor;
            lbl.style.backgroundColor = bg;
            lbl.style.paddingLeft = 12;
            lbl.style.paddingRight = 12;
            lbl.style.paddingTop = 5;
            lbl.style.paddingBottom = 5;
            SetBorder(lbl, 1.2f, borderColor, 6f);
            return lbl;
        }

        private static void SetBorder(VisualElement el, float width, Color color, float radius)
        {
            el.style.borderTopWidth = width;
            el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width;
            el.style.borderRightWidth = width;
            SetBorderColor(el, color);
            el.style.borderTopLeftRadius = radius;
            el.style.borderTopRightRadius = radius;
            el.style.borderBottomLeftRadius = radius;
            el.style.borderBottomRightRadius = radius;
        }

        private static void SetBorderColor(VisualElement el, Color color)
        {
            el.style.borderTopColor = color;
            el.style.borderBottomColor = color;
            el.style.borderLeftColor = color;
            el.style.borderRightColor = color;
        }

        private static string T(string pt, string en)
        {
            return LocalizationCatalog.T(pt, en, GameSettingsManager.CurrentLanguage);
        }
    }
}
