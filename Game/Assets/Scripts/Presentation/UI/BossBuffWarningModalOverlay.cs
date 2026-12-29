using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal AAA de aviso e preparacao de buffs pre-chefe construido em UI Toolkit isolado + Painter2D.
    /// Vive em DontDestroyOnLoad com <see cref="ModalSortingOrder"/> 9989, protege o heroi com
    /// <see cref="InvulnerabilityGuard"/> enquanto aberto, suporta os 7 idiomas (com fallback de fonte
    /// dinamica para CH/AR e modo RTL para AR), consumo instantaneo individual ou em lote de pocoes de
    /// buff, comida solida e bebida, e contagem regressiva MM:SS em tempo real.
    /// </summary>
    public sealed class BossBuffWarningModalOverlay : MonoBehaviour
    {
        public const int ModalSortingOrder = 9989;
        public const string ModalOwnerId = "boss-buff-warning-modal";
        public const string LayerName = "BossBuffWarningModalLayer";

        private const string StyleSheetResource = "UI/BossBuffWarningModal";
        private const string DefaultRuntimeThemeResource = "UI/UnityDefaultRuntimeTheme";
        private const string RuntimePanelSettingsResource = "UI/RuntimePanelSettings";

        // Texturas exclusivas em Textures/UI/BossWarning/ (frame 9s aplicado via Sprite/Texture border 112)
        private const string FrameResource = "Textures/UI/BossWarning/frame_boss_warn_modal_9s";
        private const string ElixirIconResource = "Textures/UI/BossWarning/icon_boss_warn_elixir";
        private const string SkullSigilResource = "Textures/UI/BossWarning/icon_boss_warn_skull_sigil";

        // Audio keys em MysticAudioCatalog
        private const string SfxWarningHorn = "rts_warning_horn";
        private const string SfxModalOpen = "ui_modal_open";
        private const string SfxModalClose = "ui_modal_close";
        private const string SfxConfirmChime = "ui_confirm_chime";
        private const string SfxBuffShimmer = "buff_astral_shimmer";
        private const string SfxAetherBloom = "shield_aether_bloom";
        private const string SfxErrorSoft = "ui_error_soft";
        private const string SfxClickCrystal = "ui_click_crystal";

        private const float KeyboardGraceSeconds = 0.45f;
        private const int CloseDestroyDelayMs = 220;
        private const float CountdownRefreshIntervalSeconds = 0.25f;
        private const float ToastDurationSeconds = 2.6f;

        // Medidas calibradas no PNG frame_boss_warn_modal_9s (512x512, spriteBorder 112, scale 0.42 -> ~47px bevel; compacto 0.34 -> ~38px)
        private const int FrameSliceBorderPx = 112;
        private const float FrameSliceScale = 0.42f;
        private const float CompactFrameSliceScale = 0.34f;
        private const float RimInsetPx = 14.5f;
        private const float CompactRimInsetPx = 11.7f;
        private const float RimCornerClearPx = 48.0f;
        private const float CompactRimCornerClearPx = 39.0f;

        private const int EmberParticleCount = 28;

        // Paleta ouro-carmesim obsidiana (sem depender de PlanetDiscoverDesignSystem)
        private static readonly Color CrimsonGlow = new Color(0.95f, 0.24f, 0.22f, 1f);
        private static readonly Color AmberGold = new Color(0.98f, 0.76f, 0.28f, 1f);
        private static readonly Color BrightGold = new Color(1.00f, 0.90f, 0.58f, 1f);
        private static readonly Color IvoryCore = new Color(1.00f, 0.97f, 0.90f, 1f);
        private static readonly Color ErrorToastBg = new Color(0.24f, 0.06f, 0.08f, 0.96f);
        private static readonly Color ErrorToastText = new Color(1.00f, 0.85f, 0.81f, 1f);

        private struct EmberParticle
        {
            public float X;
            public float Y;
            public float SpeedY;
            public float DriftAmp;
            public float DriftFreq;
            public float Phase;
            public float Size;
            public byte Tone;
        }

        private sealed class SlotViewRef
        {
            public BossBuffCategorySlotState State;
            public Label StatusLabel;
            public float LiveRemaining;
        }

        private sealed class BonusViewRef
        {
            public BossBuffConsumableBonus Bonus;
            public Label StatusLabel;
            public float LiveRemaining;
        }

        private enum ToastKind
        {
            None,
            SingleUsed,
            BatchUsed,
            BatchPartial,
            Error
        }

        private struct ToastState
        {
            public ToastKind Kind;
            public int DrunkCount;
            public int FailedCount;
            public string ItemId;
            public string FallbackName;
            public string RawReason;
            public GameLanguage RawReasonLang;
            public bool IsError;
        }

        private static BossBuffWarningModalOverlay _instance;
        private static Font _cachedCjkFont;
        private static Font _cachedArabicFont;

        // Cache leve de assets Resources (nao devem ser destruidos no teardown)
        private static StyleSheet _cachedSheet;
        private static Sprite _cachedFrameSprite;
        private static Texture2D _cachedFrameTex;
        private static Texture2D _cachedElixirTex;
        private static Texture2D _cachedSkullSigilTex;
        private static readonly Dictionary<string, Texture2D> CachedTexturesByPath =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private readonly EmberParticle[] _embers = new EmberParticle[EmberParticleCount];
        private readonly List<SlotViewRef> _slotRefs = new List<SlotViewRef>(10);
        private readonly List<BonusViewRef> _bonusRefs = new List<BonusViewRef>(2);
        private readonly Action _tickVfxDelegate;
        private readonly Action _tickLowSpecCountdownDelegate;
        private readonly Action _clearEnteringDelegate;
        private readonly Action _destroyAfterCloseDelegate;

        private GameObject _docGo;
        private PanelSettings _panelSettings;

        private VisualElement _root;
        private VisualElement _scrim;
        private VisualElement _vignetteEl;
        private VisualElement _auraBackEl;
        private VisualElement _stage;
        private VisualElement _card;
        private VisualElement _rimFxEl;
        private VisualElement _crestWrap;
        private VisualElement _astrolabeOuterEl;
        private VisualElement _astrolabeInnerEl;
        private Image _portraitImg;
        private Button _closeBtn;

        private Label _kickerLbl;
        private Label _levelPillLbl;
        private Label _headlineLbl;
        private Label _bossNameLbl;
        private Label _warningBodyLbl;

        private Label _meterLbl;
        private VisualElement _meterFill;
        private Label _meterCountLbl;

        private Label _sectionPotionsLbl;
        private VisualElement _gridContainer;
        private VisualElement _emptyBanner;
        private Label _emptyTextLbl;

        private Label _sectionBonusLbl;
        private VisualElement _bonusRow;

        private Label _quickHintLbl;

        private Button _toggleDontShowBtn;
        private Label _toggleLbl;

        private Button _invBtn;
        private Label _invBtnLbl;
        private Button _useAllBtn;
        private Label _useAllBtnLbl;
        private Button _proceedBtn;
        private Label _proceedBtnLbl;

        private Label _toastLbl;

        private IVisualElementScheduledItem _enterSchedule;
        private IVisualElementScheduledItem _vfxSchedule;
        private IVisualElementScheduledItem _lowSpecCountdownSchedule;
        private IVisualElementScheduledItem _closeSchedule;

        private GameSession _session;
        private string _bossId;
        private string _fallbackDisplayName;
        private int _fallbackLevel;
        private bool _isFinalBoss;
        private string _requestedUnitId;
        private bool _isKoorCenarioC;
        private Action _onProceed;
        private Action _onOpenInventory;
        private Action _onCancel;

        private BossBuffWarningEntry _bossEntry;
        private BossBuffPreparationSnapshot _snapshot;
        private GameLanguage _activeLang = GameLanguage.BR;

        private bool _isOpen;
        private bool _isClosing;
        private bool _isTearingDown;
        private bool _ownsGates;
        private bool _settingsSubscribed;
        private bool _dontShowChecked;
        private bool _embersInitialized;
        private bool _isCompact;
        private float _openRealtime;
        private float _lastAnimRealtime;
        private float _animTime;
        private float _lastCountdownRefreshTime;
        private float _toastHideAtRealtime = -1f;
        private ToastState _toastState;
        private int _openedFrame = -999;

        public BossBuffWarningModalOverlay()
        {
            _tickVfxDelegate = TickVfx;
            _tickLowSpecCountdownDelegate = TickLowSpecCountdowns;
            _clearEnteringDelegate = ClearEnteringState;
            _destroyAfterCloseDelegate = CompleteCloseAndDestroy;
            InitEmbers();
        }

        public static bool IsAnyOpen => _instance != null && _instance._isOpen;

        public static bool CanTriggerForBoss(GameSession session, string bossId, bool isBossDefeated = false)
        {
            return CanTriggerForBossInternal(session, bossId, isBossDefeated, ignoreAlreadyShown: false);
        }

        private static bool CanTriggerForBossInternal(
            GameSession session,
            string bossId,
            bool isBossDefeated,
            bool ignoreAlreadyShown)
        {
            GameSettingsManager.EnsureLoaded();
            if (!GameSettingsManager.ShowBossBuffWarning)
                return false;
            if (isBossDefeated || session == null)
                return false;

            bool hasShown = !ignoreAlreadyShown && session.HasShownBossBuffWarning(bossId);
            bool modalBlocked = IsAnyOpen || UIInputBlocker.IsModalOpen;
            bool cutsceneOrTutorial = CutsceneVideoOverlayController.AnyPlaying
                || MapTransitionLoadingController.IsAnyTransitioning
                || MapTransitionLoadingController.OverlayVisible
                || InvulnerabilityGuard.HasActiveReason(InvulnerabilityReason.VideoCutscene)
                || InvulnerabilityGuard.HasActiveReason(InvulnerabilityReason.Tutorial);

            return BossBuffWarningRules.ShouldShowWarning(
                GameSettingsManager.ShowBossBuffWarning,
                hasShown,
                isBossDefeated,
                modalBlocked,
                cutsceneOrTutorial);
        }

        public static bool TryShowForBoss(
            GameSession session,
            string bossId,
            string fallbackDisplayName = null,
            int fallbackLevel = 0,
            bool isFinalBoss = true,
            string unitId = null,
            Action onProceed = null,
            Action onOpenInventory = null,
            bool isBossDefeated = false,
            bool isKoorCenarioC = false,
            bool markShownBeforeInvoke = true,
            Action onCancel = null)
        {
            if (!CanTriggerForBossInternal(session, bossId, isBossDefeated, ignoreAlreadyShown: !markShownBeforeInvoke))
                return false;

            if (markShownBeforeInvoke)
                session.MarkBossBuffWarningShown(bossId);

            var inst = EnsureInstance();
            if (inst == null)
                return false;

            inst.OpenInternal(
                session,
                bossId,
                fallbackDisplayName,
                fallbackLevel,
                isFinalBoss,
                unitId,
                onProceed,
                onOpenInventory,
                isKoorCenarioC,
                onCancel);
            return true;
        }

        public static void DismissIfOpen()
        {
            if (_instance != null && _instance._isOpen)
                _instance.CloseInternal(invokeProceed: false, invokeInventory: false, playCloseSfx: true);
        }

        public static void ResetForTests()
        {
            if (_instance != null)
            {
                var inst = _instance;
                _instance = null;
                inst.ForceImmediateTeardown();
                var go = inst.gameObject;
                if (go != null)
                {
                    if (Application.isPlaying) Destroy(go);
                    else DestroyImmediate(go);
                }
            }
            InvulnerabilityGuard.Release(ModalOwnerId);
            UIInputBlocker.SetModalOpen(ModalOwnerId, false);
            GameCursorTheme.SetUiPointerRequired(ModalOwnerId, false);
        }

        private static BossBuffWarningModalOverlay EnsureInstance()
        {
            if (_instance != null)
                return _instance;

            var existing = FindFirstObjectByType<BossBuffWarningModalOverlay>(FindObjectsInactive.Include);
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }

            var host = new GameObject("BossBuffWarningModal_Host");
            if (Application.isPlaying)
                DontDestroyOnLoad(host);
            _instance = host.AddComponent<BossBuffWarningModalOverlay>();
            return _instance;
        }

        private void OpenInternal(
            GameSession session,
            string bossId,
            string fallbackDisplayName,
            int fallbackLevel,
            bool isFinalBoss,
            string unitId,
            Action onProceed,
            Action onOpenInventory,
            bool isKoorCenarioC,
            Action onCancel)
        {
            DestroyUiObjects();

            _session = session;
            _bossId = bossId;
            _fallbackDisplayName = fallbackDisplayName;
            _fallbackLevel = fallbackLevel;
            _isFinalBoss = isFinalBoss;
            _requestedUnitId = unitId;
            _isKoorCenarioC = isKoorCenarioC;
            _onProceed = onProceed;
            _onOpenInventory = onOpenInventory;
            _onCancel = onCancel;

            _bossEntry = BossBuffWarningCatalog.ResolveOrFallback(bossId, fallbackDisplayName, fallbackLevel, isFinalBoss);
            _activeLang = GameSettingsManager.CurrentLanguage;
            _dontShowChecked = !GameSettingsManager.ShowBossBuffWarning;

            _isOpen = true;
            _isClosing = false;
            _openedFrame = Time.frameCount;
            _openRealtime = Time.realtimeSinceStartup;
            _lastAnimRealtime = _openRealtime;
            _animTime = 0f;
            _lastCountdownRefreshTime = _openRealtime;
            _toastHideAtRealtime = -1f;
            _toastState = default;

            EnsureAssetsLoaded();
            BuildUiTree();
            RebuildSnapshotAndBindUi();
            ApplyLocalizedContent(_activeLang);

            if (_scrim != null)
                _scrim.style.display = DisplayStyle.Flex;

            if (_root != null)
            {
                ComputeInitialLogicalPanelSize(out float w, out float h);
                UpdateResponsiveClasses(w, h);
                _root.AddToClassList("pd-bbw-root--entering");
                _enterSchedule = _root.schedule.Execute(_clearEnteringDelegate).StartingIn(20);
            }

            StartSchedulers();
            AcquireGatesAndListeners();
            PlayOpenAudio();
        }

        private void CloseInternal(bool invokeProceed, bool invokeInventory, bool playCloseSfx)
        {
            if (!_isOpen || _isClosing)
                return;

            _isOpen = false;
            _isClosing = true;

            Action proceedCb = invokeProceed ? _onProceed : null;
            Action invCb = invokeInventory ? _onOpenInventory : null;
            Action cancelCb = !invokeProceed ? _onCancel : null;
            _onProceed = null;
            _onOpenInventory = null;
            _onCancel = null;

            ReleaseGatesAndListeners();
            PauseScheduledItems();

            if (playCloseSfx)
                PlayGeneralOrFallback(invokeProceed ? SfxConfirmChime : SfxModalClose, invokeProceed ? 0.78f : 0.70f);

            if (_root != null && _docGo != null && _docGo.activeInHierarchy && Application.isPlaying && !_isTearingDown)
            {
                _root.pickingMode = PickingMode.Ignore;
                if (_scrim != null) _scrim.pickingMode = PickingMode.Ignore;
                if (_card != null) _card.pickingMode = PickingMode.Ignore;
                _closeBtn?.SetEnabled(false);
                _invBtn?.SetEnabled(false);
                _useAllBtn?.SetEnabled(false);
                _proceedBtn?.SetEnabled(false);
                _toggleDontShowBtn?.SetEnabled(false);

                _root.RemoveFromClassList("pd-bbw-root--entering");
                _root.AddToClassList("pd-bbw-root--closing");
                _closeSchedule = _root.schedule.Execute(_destroyAfterCloseDelegate).StartingIn(CloseDestroyDelayMs);
            }
            else
            {
                CompleteCloseAndDestroy();
            }

            if (invokeInventory)
            {
                cancelCb?.Invoke();
                if (invCb != null)
                {
                    invCb.Invoke();
                }
                else
                {
                    var panel = FindFirstObjectByType<SplitCharacterModalPanel>(FindObjectsInactive.Include);
                    if (panel != null)
                        panel.Open(CharacterModalTab.Inventory);
                }
            }
            else if (invokeProceed)
            {
                proceedCb?.Invoke();
            }
            else
            {
                cancelCb?.Invoke();
            }
        }

        private void CompleteCloseAndDestroy()
        {
            _closeSchedule = null;
            _isClosing = false;
            DestroyUiObjects();
        }

        private void ForceImmediateTeardown()
        {
            if (_isTearingDown)
                return;

            _isOpen = false;
            _isClosing = false;
            _onProceed = null;
            _onOpenInventory = null;
            _onCancel = null;
            ReleaseGatesAndListeners();
            DestroyUiObjects();
        }

        private void Update()
        {
            if (!_isOpen || _isClosing)
                return;

            if (_toastLbl != null && _toastHideAtRealtime > 0f && Time.realtimeSinceStartup >= _toastHideAtRealtime)
            {
                _toastHideAtRealtime = -1f;
                _toastState = default;
                _toastLbl.RemoveFromClassList("pd-bbw-toast--visible");
            }

            if (Time.frameCount <= _openedFrame)
                return;

            if (Time.realtimeSinceStartup - _openRealtime < KeyboardGraceSeconds)
                return;

            var kb = Keyboard.current;
            bool escPressed = (kb != null && kb.escapeKey.wasPressedThisFrame)
                || DesktopInputRouter.WasCloseModalPressed();
            if (escPressed)
            {
                UIInputBlocker.SwallowPointer();
                CloseInternal(invokeProceed: false, invokeInventory: false, playCloseSfx: true);
                return;
            }

            if (kb != null && kb.iKey.wasPressedThisFrame)
            {
                UIInputBlocker.SwallowPointer();
                CloseInternal(invokeProceed: false, invokeInventory: true, playCloseSfx: true);
            }
        }

        private void OnDisable()
        {
            if (_isTearingDown)
                return;
            ForceImmediateTeardown();
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
            ForceImmediateTeardown();
        }

        private void AcquireGatesAndListeners()
        {
            if (!_settingsSubscribed)
            {
                GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
                GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
                _settingsSubscribed = true;
            }

            if (!_ownsGates)
            {
                _ownsGates = true;
                UIInputBlocker.SetModalOpen(ModalOwnerId, true);
                GameCursorTheme.SetUiPointerRequired(ModalOwnerId, true);
                InvulnerabilityGuard.SetActive(ModalOwnerId, true, InvulnerabilityReason.IntroDialogue);
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;
            }
        }

        private void ReleaseGatesAndListeners()
        {
            if (_settingsSubscribed)
            {
                GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
                _settingsSubscribed = false;
            }

            if (_root != null)
            {
                _root.UnregisterCallback<KeyDownEvent>(HandleKeyDown, TrickleDown.TrickleDown);
                _root.UnregisterCallback<GeometryChangedEvent>(HandleRootGeometryChanged);
                _root.UnregisterCallback<DetachFromPanelEvent>(HandleRootDetached);
                UIInputBlocker.UnregisterPanelRoot(_root);
            }

            if (_ownsGates)
            {
                _ownsGates = false;
                UIInputBlocker.SetModalOpen(ModalOwnerId, false);
                UIInputBlocker.SwallowPointer();
                GameCursorTheme.SetUiPointerRequired(ModalOwnerId, false);
                InvulnerabilityGuard.Release(ModalOwnerId);
            }
        }

        private void HandleSettingsChanged()
        {
            if (!_isOpen || _isClosing)
                return;

            _dontShowChecked = !GameSettingsManager.ShowBossBuffWarning;
            UpdateToggleVisualState();

            GameLanguage liveLang = GameSettingsManager.CurrentLanguage;
            if (liveLang != _activeLang)
            {
                _activeLang = liveLang;
                RebuildSnapshotAndBindUi();
                ApplyLocalizedContent(liveLang);
            }
        }

        private void HandleKeyDown(KeyDownEvent evt)
        {
            if (!_isOpen || _isClosing)
                return;

            if (evt.keyCode == KeyCode.Escape)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                if (Time.realtimeSinceStartup - _openRealtime >= KeyboardGraceSeconds)
                {
                    UIInputBlocker.SwallowPointer();
                    CloseInternal(invokeProceed: false, invokeInventory: false, playCloseSfx: true);
                }
            }
        }

        private void HandleRootGeometryChanged(GeometryChangedEvent evt)
        {
            UpdateResponsiveClasses(evt.newRect.width, evt.newRect.height);
        }

        private void HandleRootDetached(DetachFromPanelEvent evt)
        {
            if (_isTearingDown)
                return;

            if (_isOpen || _isClosing)
            {
                _isOpen = false;
                _isClosing = false;
                ReleaseGatesAndListeners();
                PauseScheduledItems();
            }
        }

        private void ComputeInitialLogicalPanelSize(out float width, out float height)
        {
            if (_root != null)
            {
                float rw = _root.resolvedStyle.width;
                float rh = _root.resolvedStyle.height;
                if (rw > 1f && rh > 1f)
                {
                    width = rw;
                    height = rh;
                    return;
                }
            }

            float sw = Screen.width;
            float sh = Screen.height;
            if (!(sw > 1f) || !(sh > 1f))
            {
                width = 1920f;
                height = 1080f;
                return;
            }

            float refW = _panelSettings != null && _panelSettings.referenceResolution.x > 0
                ? _panelSettings.referenceResolution.x
                : 1920f;
            float refH = _panelSettings != null && _panelSettings.referenceResolution.y > 0
                ? _panelSettings.referenceResolution.y
                : 1080f;
            float match = _panelSettings != null ? Mathf.Clamp01(_panelSettings.match) : 0.5f;

            float logW = Mathf.Log(sw / refW, 2f);
            float logH = Mathf.Log(sh / refH, 2f);
            float scale = Mathf.Pow(2f, Mathf.Lerp(logW, logH, match));
            if (scale > 0.001f)
            {
                width = sw / scale;
                height = sh / scale;
            }
            else
            {
                width = sw;
                height = sh;
            }
        }

        private void UpdateResponsiveClasses(float width, float height)
        {
            if (_root == null || !(width > 1f) || !(height > 1f))
                return;

            bool compact = width <= 1360f || height <= 780f;
            _isCompact = compact;
            if (compact) _root.AddToClassList("pd-bbw-compact");
            else _root.RemoveFromClassList("pd-bbw-compact");

            if (_card != null)
                _card.style.unitySliceScale = compact ? CompactFrameSliceScale : FrameSliceScale;
        }

        private void ClearEnteringState()
        {
            _enterSchedule = null;
            _root?.RemoveFromClassList("pd-bbw-root--entering");
        }

        private void StartSchedulers()
        {
            PauseScheduledItems();
            if (_scrim == null || !Application.isPlaying)
                return;

            if (!PerformanceProfile.IsLowSpec)
            {
                _vfxSchedule = _scrim.schedule.Execute(_tickVfxDelegate).Every(33);
            }
            else
            {
                _lowSpecCountdownSchedule = _scrim.schedule.Execute(_tickLowSpecCountdownDelegate).Every(500);
            }
        }

        private void PauseScheduledItems()
        {
            if (_enterSchedule != null)
            {
                _enterSchedule.Pause();
                _enterSchedule = null;
            }
            if (_vfxSchedule != null)
            {
                _vfxSchedule.Pause();
                _vfxSchedule = null;
            }
            if (_lowSpecCountdownSchedule != null)
            {
                _lowSpecCountdownSchedule.Pause();
                _lowSpecCountdownSchedule = null;
            }
            if (_closeSchedule != null)
            {
                _closeSchedule.Pause();
                _closeSchedule = null;
            }
        }

        private void DestroyUiObjects()
        {
            if (_isTearingDown)
                return;

            _isTearingDown = true;
            PauseScheduledItems();

            if (_root != null)
            {
                _root.UnregisterCallback<KeyDownEvent>(HandleKeyDown, TrickleDown.TrickleDown);
                _root.UnregisterCallback<GeometryChangedEvent>(HandleRootGeometryChanged);
                _root.UnregisterCallback<DetachFromPanelEvent>(HandleRootDetached);
                UIInputBlocker.UnregisterPanelRoot(_root);
            }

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

            _slotRefs.Clear();
            _bonusRefs.Clear();

            _root = null;
            _scrim = null;
            _vignetteEl = null;
            _auraBackEl = null;
            _stage = null;
            _card = null;
            _rimFxEl = null;
            _crestWrap = null;
            _astrolabeOuterEl = null;
            _astrolabeInnerEl = null;
            _portraitImg = null;
            _closeBtn = null;
            _kickerLbl = null;
            _levelPillLbl = null;
            _headlineLbl = null;
            _bossNameLbl = null;
            _warningBodyLbl = null;
            _meterLbl = null;
            _meterFill = null;
            _meterCountLbl = null;
            _sectionPotionsLbl = null;
            _gridContainer = null;
            _emptyBanner = null;
            _emptyTextLbl = null;
            _sectionBonusLbl = null;
            _bonusRow = null;
            _quickHintLbl = null;
            _toggleDontShowBtn = null;
            _toggleLbl = null;
            _invBtn = null;
            _invBtnLbl = null;
            _useAllBtn = null;
            _useAllBtnLbl = null;
            _proceedBtn = null;
            _proceedBtnLbl = null;
            _toastLbl = null;
            _toastHideAtRealtime = -1f;
            _toastState = default;

            _isTearingDown = false;
        }

        // =========================================================================
        // ASSETS & UI BUILD
        // =========================================================================

        private static void EnsureAssetsLoaded()
        {
            if (_cachedSheet == null) _cachedSheet = Resources.Load<StyleSheet>(StyleSheetResource);
            if (_cachedFrameSprite == null) _cachedFrameSprite = Resources.Load<Sprite>(FrameResource);
            if (_cachedFrameTex == null) _cachedFrameTex = Resources.Load<Texture2D>(FrameResource);
            if (_cachedElixirTex == null) _cachedElixirTex = Resources.Load<Texture2D>(ElixirIconResource);
            if (_cachedSkullSigilTex == null) _cachedSkullSigilTex = Resources.Load<Texture2D>(SkullSigilResource);
        }

        private void BuildUiTree()
        {
            UguiEventSystemBootstrap.Ensure();

            _docGo = new GameObject("BossBuffWarningModal_UIDoc");
            if (Application.isPlaying)
                DontDestroyOnLoad(_docGo);
            _docGo.SetActive(false);

            var doc = _docGo.AddComponent<UIDocument>();

            var sharedPs = Resources.Load<PanelSettings>(RuntimePanelSettingsResource);
            _panelSettings = sharedPs != null
                ? Instantiate(sharedPs)
                : ScriptableObject.CreateInstance<PanelSettings>();
            var defaultTheme = Resources.Load<ThemeStyleSheet>(DefaultRuntimeThemeResource);
            if (defaultTheme != null)
                _panelSettings.themeStyleSheet = defaultTheme;
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = ModalSortingOrder;
            doc.panelSettings = _panelSettings;
            _docGo.SetActive(true);

            _root = doc.rootVisualElement;
            _root.Clear();
            _root.pickingMode = PickingMode.Position;
            _root.AddToClassList(CosmicThemeApplier.SkipClass);
            _root.AddToClassList(SolidTextBackdrop.SkipClass);
            _root.AddToClassList("pd-bbw-root");
            if (_cachedSheet != null)
                _root.styleSheets.Add(_cachedSheet);

            _root.RegisterCallback<KeyDownEvent>(HandleKeyDown, TrickleDown.TrickleDown);
            _root.RegisterCallback<GeometryChangedEvent>(HandleRootGeometryChanged);
            _root.RegisterCallback<DetachFromPanelEvent>(HandleRootDetached);
            UIInputBlocker.RegisterPanelRoot(_root);

            _scrim = new VisualElement { name = LayerName, pickingMode = PickingMode.Position };
            _scrim.AddToClassList("pd-bbw-scrim");
            _scrim.style.display = DisplayStyle.None;
            _root.Add(_scrim);

            // Fundo atmosferico (texturas providas pelo USS sem desenho duplo)
            _vignetteEl = new VisualElement { name = "BossWarnVignette", pickingMode = PickingMode.Ignore };
            _vignetteEl.AddToClassList("pd-bbw-vignette");
            _scrim.Add(_vignetteEl);

            _auraBackEl = new VisualElement { name = "BossWarnAuraBack", pickingMode = PickingMode.Ignore };
            _auraBackEl.AddToClassList("pd-bbw-aura-back");
            _scrim.Add(_auraBackEl);

            // Palco column-reverse: card primeiro, brasao alado por cima da borda superior
            _stage = new VisualElement { name = "BossWarnStage", pickingMode = PickingMode.Ignore };
            _stage.AddToClassList("pd-bbw-stage");
            _scrim.Add(_stage);

            _card = new VisualElement { name = "BossWarnCard", pickingMode = PickingMode.Position };
            _card.AddToClassList("pd-bbw-card");
            _card.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            ApplyCardFrameSlice(_card);
            _stage.Add(_card);

            // Camada Painter2D: brilho de borda pulsante + brasas dourado-carmesim ascendentes
            _rimFxEl = new VisualElement { name = "BossWarnRimFx", pickingMode = PickingMode.Ignore };
            _rimFxEl.AddToClassList("pd-bbw-rim-fx");
            _rimFxEl.generateVisualContent += PaintRimAndEmbers;
            _card.Add(_rimFxEl);

            // Botao fechar X (PNG real provido pelo USS)
            _closeBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                CloseInternal(invokeProceed: false, invokeInventory: false, playCloseSfx: true);
            })
            {
                name = "BossWarnCloseBtn",
                text = string.Empty,
                focusable = false,
                pickingMode = PickingMode.Position,
                userData = PreLocalizedText.Marker
            };
            _closeBtn.AddToClassList("pd-bbw-close-btn");
            UIInputBlocker.AllowFreeCursorModifierClicks(_closeBtn);
            _card.Add(_closeBtn);

            // Header: medalhao do chefe + textos de alerta
            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.AddToClassList("pd-bbw-header");

            var portraitWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            portraitWrap.AddToClassList("pd-bbw-portrait-wrap");

            _astrolabeOuterEl = new VisualElement { pickingMode = PickingMode.Ignore };
            _astrolabeOuterEl.AddToClassList("pd-bbw-astrolabe");
            portraitWrap.Add(_astrolabeOuterEl);

            _astrolabeInnerEl = new VisualElement { pickingMode = PickingMode.Ignore };
            _astrolabeInnerEl.AddToClassList("pd-bbw-astrolabe-inner");
            portraitWrap.Add(_astrolabeInnerEl);

            var portraitBezel = new VisualElement { pickingMode = PickingMode.Ignore };
            portraitBezel.AddToClassList("pd-bbw-portrait-bezel");
            _portraitImg = new Image
            {
                name = "BossWarnPortrait",
                scaleMode = ScaleMode.ScaleAndCrop,
                pickingMode = PickingMode.Ignore
            };
            _portraitImg.AddToClassList("pd-bbw-portrait-img");
            var portraitTex = ResolveBossPortraitTexture(_bossId);
            if (portraitTex != null)
                _portraitImg.image = portraitTex;
            portraitBezel.Add(_portraitImg);
            portraitWrap.Add(portraitBezel);
            header.Add(portraitWrap);

            var headerCopy = new VisualElement { pickingMode = PickingMode.Ignore };
            headerCopy.AddToClassList("pd-bbw-header-copy");

            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("pd-bbw-kicker-row");
            _kickerLbl = CreatePreLocalizedLabel("pd-bbw-kicker-pill");
            _levelPillLbl = CreatePreLocalizedLabel("pd-bbw-level-pill");
            kickerRow.Add(_kickerLbl);
            kickerRow.Add(_levelPillLbl);
            headerCopy.Add(kickerRow);

            _headlineLbl = CreatePreLocalizedLabel("pd-bbw-headline");
            headerCopy.Add(_headlineLbl);

            _bossNameLbl = CreatePreLocalizedLabel("pd-bbw-boss-name");
            headerCopy.Add(_bossNameLbl);

            _warningBodyLbl = CreatePreLocalizedLabel("pd-bbw-warning-body");
            headerCopy.Add(_warningBodyLbl);

            header.Add(headerCopy);
            _card.Add(header);

            // Medidor de buffs ativos (icone PNG real via USS + barra de progresso)
            var meterRow = new VisualElement { pickingMode = PickingMode.Ignore };
            meterRow.AddToClassList("pd-bbw-meter-row");
            var meterIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            meterIcon.AddToClassList("pd-bbw-meter-icon");
            meterRow.Add(meterIcon);
            _meterLbl = CreatePreLocalizedLabel("pd-bbw-meter-label");
            meterRow.Add(_meterLbl);

            var meterTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            meterTrack.AddToClassList("pd-bbw-meter-track");
            _meterFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _meterFill.AddToClassList("pd-bbw-meter-fill");
            meterTrack.Add(_meterFill);
            meterRow.Add(meterTrack);

            _meterCountLbl = CreatePreLocalizedLabel("pd-bbw-meter-count");
            meterRow.Add(_meterCountLbl);
            _card.Add(meterRow);

            // Divisor alado com diamante carmesim-ouro
            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.AddToClassList("pd-bbw-divider");
            var divWingL = new VisualElement { pickingMode = PickingMode.Ignore };
            divWingL.AddToClassList("pd-bbw-divider-wing");
            var divGem = new VisualElement { pickingMode = PickingMode.Ignore };
            divGem.AddToClassList("pd-bbw-divider-gem");
            var divWingR = new VisualElement { pickingMode = PickingMode.Ignore };
            divWingR.AddToClassList("pd-bbw-divider-wing");
            divider.Add(divWingL);
            divider.Add(divGem);
            divider.Add(divWingR);
            _card.Add(divider);

            // Secao das 10 categorias de pocoes
            _sectionPotionsLbl = CreatePreLocalizedLabel("pd-bbw-section-title");
            _card.Add(_sectionPotionsLbl);

            _gridContainer = new VisualElement { name = "BossWarnPotionGrid", pickingMode = PickingMode.Position };
            _gridContainer.AddToClassList("pd-bbw-grid");
            _card.Add(_gridContainer);

            // Banner de mochila vazia (exibido apenas se 0 pocoes de buff possuidas)
            _emptyBanner = new VisualElement { name = "BossWarnEmptyBanner", pickingMode = PickingMode.Ignore };
            _emptyBanner.AddToClassList("pd-bbw-empty-banner");
            _emptyBanner.style.display = DisplayStyle.None;
            var emptyIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            emptyIcon.AddToClassList("pd-bbw-empty-icon");
            _emptyBanner.Add(emptyIcon);
            _emptyTextLbl = CreatePreLocalizedLabel("pd-bbw-empty-text");
            _emptyBanner.Add(_emptyTextLbl);
            _card.Add(_emptyBanner);

            // Secao opcional: melhor comida solida + melhor bebida
            _sectionBonusLbl = CreatePreLocalizedLabel("pd-bbw-section-title");
            _card.Add(_sectionBonusLbl);

            _bonusRow = new VisualElement { name = "BossWarnBonusRow", pickingMode = PickingMode.Position };
            _bonusRow.AddToClassList("pd-bbw-bonus-row");
            _card.Add(_bonusRow);

            // Dica de atalhos rapidos R / T / G / V / F4
            var quickHintWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            quickHintWrap.AddToClassList("pd-bbw-quick-hint");
            _quickHintLbl = CreatePreLocalizedLabel("pd-bbw-quick-hint-text");
            quickHintWrap.Add(_quickHintLbl);
            _card.Add(quickHintWrap);

            // Rodape: toggle "Nao mostrar novamente" + 3 CTAs
            var footer = new VisualElement { pickingMode = PickingMode.Position };
            footer.AddToClassList("pd-bbw-footer");

            _toggleDontShowBtn = new Button(HandleToggleDontShow)
            {
                name = "BossWarnDontShowToggle",
                text = string.Empty,
                focusable = false,
                pickingMode = PickingMode.Position,
                userData = PreLocalizedText.Marker
            };
            _toggleDontShowBtn.AddToClassList("pd-bbw-toggle-btn");
            UIInputBlocker.AllowFreeCursorModifierClicks(_toggleDontShowBtn);

            var toggleBox = new VisualElement { pickingMode = PickingMode.Ignore };
            toggleBox.AddToClassList("pd-bbw-toggle-box");
            var toggleCheck = new VisualElement { pickingMode = PickingMode.Ignore };
            toggleCheck.AddToClassList("pd-bbw-toggle-check");
            toggleBox.Add(toggleCheck);
            _toggleDontShowBtn.Add(toggleBox);

            _toggleLbl = CreatePreLocalizedLabel("pd-bbw-toggle-label");
            _toggleDontShowBtn.Add(_toggleLbl);
            footer.Add(_toggleDontShowBtn);

            var btnGroup = new VisualElement { pickingMode = PickingMode.Position };
            btnGroup.AddToClassList("pd-bbw-footer-actions");

            _invBtn = CreatePlateButton(
                "BossWarnBtnInventory",
                "pd-bbw-btn-inv",
                null,
                out _invBtnLbl,
                () =>
                {
                    UIInputBlocker.SwallowPointer();
                    CloseInternal(invokeProceed: false, invokeInventory: true, playCloseSfx: true);
                });
            btnGroup.Add(_invBtn);

            _useAllBtn = CreatePlateButton(
                "BossWarnBtnUseAll",
                "pd-bbw-btn-useall",
                _cachedElixirTex,
                out _useAllBtnLbl,
                HandleUseAllBuffs);
            btnGroup.Add(_useAllBtn);

            _proceedBtn = CreatePlateButton(
                "BossWarnBtnProceed",
                "pd-bbw-btn-proceed",
                null,
                out _proceedBtnLbl,
                () =>
                {
                    UIInputBlocker.SwallowPointer();
                    CloseInternal(invokeProceed: true, invokeInventory: false, playCloseSfx: true);
                });
            btnGroup.Add(_proceedBtn);

            footer.Add(btnGroup);
            _card.Add(footer);

            // Toast inline sutil ao beber pocao/comida/bebida
            _toastLbl = CreatePreLocalizedLabel("pd-bbw-toast");
            _toastLbl.name = "BossWarnToast";
            _card.Add(_toastLbl);

            // Brasao alado adicionado POR ULTIMO em column-reverse -> renderiza acima e na frente da borda do card
            _crestWrap = new VisualElement { name = "BossWarnCrestWrap", pickingMode = PickingMode.Ignore };
            _crestWrap.AddToClassList("pd-bbw-crest-wrap");
            var crestImg = new VisualElement { pickingMode = PickingMode.Ignore };
            crestImg.AddToClassList("pd-bbw-crest-img");
            _crestWrap.Add(crestImg);
            _stage.Add(_crestWrap);
        }

        private static Button CreatePlateButton(
            string objName,
            string className,
            Texture2D iconTex,
            out Label labelRef,
            Action onClick)
        {
            var btn = new Button(onClick)
            {
                name = objName,
                text = string.Empty,
                focusable = false,
                pickingMode = PickingMode.Position,
                userData = PreLocalizedText.Marker
            };
            btn.AddToClassList(className);
            UIInputBlocker.AllowFreeCursorModifierClicks(btn);

            if (iconTex != null)
            {
                var icon = new Image
                {
                    image = iconTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                icon.AddToClassList("pd-bbw-btn-icon");
                btn.Add(icon);
            }

            labelRef = CreatePreLocalizedLabel("pd-bbw-btn-label");
            btn.Add(labelRef);
            return btn;
        }

        private static void ApplyCardFrameSlice(VisualElement card)
        {
            if (card == null)
                return;

            if (_cachedFrameSprite != null)
            {
                card.style.backgroundImage = new StyleBackground(_cachedFrameSprite);
                card.style.unitySliceLeft = FrameSliceBorderPx;
                card.style.unitySliceTop = FrameSliceBorderPx;
                card.style.unitySliceRight = FrameSliceBorderPx;
                card.style.unitySliceBottom = FrameSliceBorderPx;
                card.style.unitySliceScale = FrameSliceScale;
            }
            else if (_cachedFrameTex != null)
            {
                card.style.backgroundImage = new StyleBackground(_cachedFrameTex);
                card.style.unitySliceLeft = FrameSliceBorderPx;
                card.style.unitySliceTop = FrameSliceBorderPx;
                card.style.unitySliceRight = FrameSliceBorderPx;
                card.style.unitySliceBottom = FrameSliceBorderPx;
                card.style.unitySliceScale = FrameSliceScale;
            }
        }

        // =========================================================================
        // SNAPSHOT, REBIND & ACOES DE CONSUMO
        // =========================================================================

        private string ResolveTargetUnitId()
        {
            if (_session == null)
                return _requestedUnitId;

            if (!string.IsNullOrWhiteSpace(_requestedUnitId))
            {
                var explicitUnit = _session.FindRosterUnit(_requestedUnitId);
                if (explicitUnit != null)
                    return explicitUnit.UnitId;
            }

            if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0)
            {
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    var u = _session.PlayerSquad[i];
                    if (u != null && !string.IsNullOrWhiteSpace(u.UnitId))
                        return u.UnitId;
                }
            }

            return _requestedUnitId;
        }

        private CombatUnitState ResolveTargetUnit()
        {
            if (_session == null)
                return null;
            string id = ResolveTargetUnitId();
            var unit = _session.FindRosterUnit(id);
            if (unit != null)
                return unit;
            return (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0) ? _session.PlayerSquad[0] : null;
        }

        private static bool RequiresMedicalBackpackOnly(GameSession session)
        {
            if (session == null)
                return false;

            bool inCombat = session.CurrentMode == GameModeState.TacticalCombat
                || session.CurrentMode == GameModeState.PvPArena;
            bool offBaseExpedition = session.ActivePlanet != null
                && session.ActivePlanet.PlanetId != BarracksAndFleetSystem.MainBasePlanetId;
            return offBaseExpedition || inCombat;
        }

        private void RebuildSnapshotAndBindUi()
        {
            var unit = ResolveTargetUnit();
            bool requireMedicalBackpackOnly = RequiresMedicalBackpackOnly(_session);
            _snapshot = BossBuffWarningRules.BuildSnapshot(
                unit,
                _session != null ? _session.MedicalBackpack : null,
                _session != null ? _session.Inventory : null,
                _activeLang,
                requireMedicalBackpackOnly);

            _slotRefs.Clear();
            _bonusRefs.Clear();

            if (_gridContainer != null)
            {
                _gridContainer.Clear();
                if (_snapshot != null && _snapshot.Categories != null)
                {
                    for (int i = 0; i < _snapshot.Categories.Count; i++)
                    {
                        var slotState = _snapshot.Categories[i];
                        _gridContainer.Add(BuildCategorySlotElement(slotState));
                    }
                }
            }

            bool hasAnyBuffPotion = _snapshot != null && _snapshot.HasAnyOwnedBuffPotion;
            if (_emptyBanner != null)
                _emptyBanner.style.display = hasAnyBuffPotion ? DisplayStyle.None : DisplayStyle.Flex;

            bool hasFood = _snapshot != null && _snapshot.BestSolidFood != null;
            bool hasDrink = _snapshot != null && _snapshot.BestDrink != null;
            bool showBonusSection = hasFood || hasDrink;

            if (_sectionBonusLbl != null)
                _sectionBonusLbl.style.display = showBonusSection ? DisplayStyle.Flex : DisplayStyle.None;

            if (_bonusRow != null)
            {
                _bonusRow.Clear();
                _bonusRow.style.display = showBonusSection ? DisplayStyle.Flex : DisplayStyle.None;
                if (hasFood)
                    _bonusRow.Add(BuildBonusCardElement(_snapshot.BestSolidFood));
                if (hasDrink)
                    _bonusRow.Add(BuildBonusCardElement(_snapshot.BestDrink));
            }

            UpdateMeterAndBatchButton();
            UpdateToggleVisualState();
            ApplyTypographyForLanguage(_activeLang);
        }

        private VisualElement BuildCategorySlotElement(BossBuffCategorySlotState state)
        {
            var cardBtn = new Button(() => HandleSlotClicked(state))
            {
                text = string.Empty,
                focusable = false,
                pickingMode = PickingMode.Position,
                userData = PreLocalizedText.Marker
            };
            cardBtn.AddToClassList("pd-bbw-slot");
            UIInputBlocker.AllowFreeCursorModifierClicks(cardBtn);

            bool clickable = state != null && state.CanDrinkBestOwned;
            if (state != null && state.IsActive)
                cardBtn.AddToClassList("pd-bbw-slot--active");
            else if (state != null && state.CanDrinkBestOwned && state.IsOptionalProgression)
                cardBtn.AddToClassList("pd-bbw-slot--optional");
            else if (state != null && state.CanDrinkBestOwned)
                cardBtn.AddToClassList("pd-bbw-slot--ready");
            else if (state != null && state.IsOptionalProgression)
                cardBtn.AddToClassList("pd-bbw-slot--optional");
            else
                cardBtn.AddToClassList("pd-bbw-slot--missing");

            cardBtn.SetEnabled(clickable);

            // Contagem absoluta apenas quando inativo (evita confundir substituto ex.: x2 Soro Fenix com pot_heal ativo)
            if (state != null && !state.IsActive && state.BestOwnedCount > 0)
            {
                var qtyLbl = CreatePreLocalizedLabel("pd-bbw-slot-qty");
                qtyLbl.text = $"x{state.BestOwnedCount}";
                cardBtn.Add(qtyLbl);
            }

            var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            iconWrap.AddToClassList("pd-bbw-slot-icon-wrap");

            string iconItemId = state != null && state.IsActive && !string.IsNullOrEmpty(state.ActiveItemId)
                ? state.ActiveItemId
                : (state != null ? state.BestOwnedItemId : null);
            string iconPath = null;
            if (state != null)
            {
                if (state.IsActive && !string.IsNullOrEmpty(state.ActiveItemId))
                {
                    var activeDef = ItemCatalog.Get(state.ActiveItemId);
                    iconPath = activeDef != null ? activeDef.GetThumbnailResourcePath() : null;
                }
                else
                {
                    iconPath = state.BestOwnedIconPath;
                }
            }
            var tex = ResolveItemIconTexture(iconItemId, iconPath);
            if (tex != null)
            {
                var iconImg = new Image
                {
                    image = tex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                iconImg.AddToClassList("pd-bbw-slot-icon");
                iconWrap.Add(iconImg);
            }

            if (state != null && state.IsActive)
            {
                var checkBadge = new VisualElement { pickingMode = PickingMode.Ignore };
                checkBadge.AddToClassList("pd-bbw-slot-check");
                iconWrap.Add(checkBadge);
            }
            cardBtn.Add(iconWrap);

            var catLbl = CreatePreLocalizedLabel("pd-bbw-slot-cat");
            catLbl.text = state != null
                ? BossBuffWarningLocalizationCatalog.GetCategoryLabel(_activeLang, state.Category)
                : string.Empty;
            cardBtn.Add(catLbl);

            var nameLbl = CreatePreLocalizedLabel("pd-bbw-slot-name");
            if (state != null)
            {
                nameLbl.text = state.IsActive && !string.IsNullOrWhiteSpace(state.ActiveItemName)
                    ? state.ActiveItemName
                    : (!string.IsNullOrWhiteSpace(state.BestOwnedName) ? state.BestOwnedName : "-");
            }
            cardBtn.Add(nameLbl);

            var effectLbl = CreatePreLocalizedLabel("pd-bbw-slot-effect");
            if (state != null)
            {
                string summary = state.IsActive ? state.ActiveEffectSummary : state.BestOwnedEffectSummary;
                effectLbl.text = !string.IsNullOrWhiteSpace(summary) ? summary : string.Empty;
            }
            cardBtn.Add(effectLbl);

            var statusLbl = CreatePreLocalizedLabel("pd-bbw-slot-status");
            statusLbl.text = BuildSlotStatusText(state);
            cardBtn.Add(statusLbl);

            if (state != null && state.IsActive)
            {
                _slotRefs.Add(new SlotViewRef
                {
                    State = state,
                    StatusLabel = statusLbl,
                    LiveRemaining = state.ActiveRemainingSeconds
                });
            }

            return cardBtn;
        }

        private VisualElement BuildBonusCardElement(BossBuffConsumableBonus bonus)
        {
            var cardBtn = new Button(() => HandleBonusClicked(bonus))
            {
                text = string.Empty,
                focusable = false,
                pickingMode = PickingMode.Position,
                userData = PreLocalizedText.Marker
            };
            cardBtn.AddToClassList("pd-bbw-bonus-card");
            UIInputBlocker.AllowFreeCursorModifierClicks(cardBtn);

            bool clickable = bonus != null && !bonus.IsAlreadyActive && bonus.Count > 0;
            if (bonus != null && bonus.IsAlreadyActive)
                cardBtn.AddToClassList("pd-bbw-bonus-card--active");
            else if (clickable)
                cardBtn.AddToClassList("pd-bbw-bonus-card--ready");
            else
                cardBtn.AddToClassList("pd-bbw-bonus-card--missing");
            cardBtn.SetEnabled(clickable);

            var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            iconWrap.AddToClassList("pd-bbw-bonus-icon-wrap");

            var tex = bonus != null ? ResolveItemIconTexture(bonus.ItemId, bonus.IconPath) : null;
            if (tex != null)
            {
                var img = new Image
                {
                    image = tex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                img.AddToClassList("pd-bbw-bonus-icon");
                iconWrap.Add(img);
            }

            if (bonus != null && bonus.IsAlreadyActive)
            {
                var checkBadge = new VisualElement { pickingMode = PickingMode.Ignore };
                checkBadge.AddToClassList("pd-bbw-slot-check");
                iconWrap.Add(checkBadge);
            }
            cardBtn.Add(iconWrap);

            var copy = new VisualElement { pickingMode = PickingMode.Ignore };
            copy.AddToClassList("pd-bbw-bonus-copy");

            var tagLbl = CreatePreLocalizedLabel("pd-bbw-bonus-title");
            if (bonus != null)
            {
                tagLbl.text = bonus.IsDrink
                    ? BossBuffWarningLocalizationCatalog.GetDrinkTag(_activeLang)
                    : BossBuffWarningLocalizationCatalog.GetSolidFoodTag(_activeLang);
            }
            copy.Add(tagLbl);

            var nameLbl = CreatePreLocalizedLabel("pd-bbw-bonus-name");
            nameLbl.text = bonus != null ? bonus.DisplayName : string.Empty;
            copy.Add(nameLbl);

            var effLbl = CreatePreLocalizedLabel("pd-bbw-bonus-effect");
            effLbl.text = bonus != null ? bonus.EffectSummary : string.Empty;
            copy.Add(effLbl);
            cardBtn.Add(copy);

            var meta = new VisualElement { pickingMode = PickingMode.Ignore };
            meta.AddToClassList("pd-bbw-bonus-meta");

            if (bonus != null && bonus.Count > 0)
            {
                var qtyLbl = CreatePreLocalizedLabel("pd-bbw-slot-qty");
                qtyLbl.style.position = Position.Relative;
                qtyLbl.style.right = new StyleLength(StyleKeyword.Auto);
                qtyLbl.style.top = new StyleLength(StyleKeyword.Auto);
                qtyLbl.style.marginBottom = 4f;
                qtyLbl.text = $"x{bonus.Count}";
                meta.Add(qtyLbl);
            }

            var statusLbl = CreatePreLocalizedLabel("pd-bbw-bonus-status");
            statusLbl.text = BuildBonusStatusText(bonus);
            meta.Add(statusLbl);
            cardBtn.Add(meta);

            if (bonus != null && bonus.IsAlreadyActive)
            {
                _bonusRefs.Add(new BonusViewRef
                {
                    Bonus = bonus,
                    StatusLabel = statusLbl,
                    LiveRemaining = bonus.ActiveRemainingSeconds
                });
            }

            return cardBtn;
        }

        private string BuildSlotStatusText(BossBuffCategorySlotState state)
        {
            if (state == null)
                return BossBuffWarningLocalizationCatalog.GetStatusMissing(_activeLang);
            if (state.IsActive)
                return $"{BossBuffWarningLocalizationCatalog.GetStatusActive(_activeLang)} {BossBuffWarningRules.FormatCountdown(state.ActiveRemainingSeconds)}";
            if (state.CanDrinkBestOwned && state.IsOptionalProgression)
                return BossBuffWarningLocalizationCatalog.GetStatusOptional(_activeLang);
            if (state.CanDrinkBestOwned)
                return BossBuffWarningLocalizationCatalog.GetStatusReady(_activeLang);
            return BossBuffWarningLocalizationCatalog.GetStatusMissing(_activeLang);
        }

        private string BuildBonusStatusText(BossBuffConsumableBonus bonus)
        {
            if (bonus == null)
                return BossBuffWarningLocalizationCatalog.GetStatusMissing(_activeLang);
            if (bonus.IsAlreadyActive)
                return $"{BossBuffWarningLocalizationCatalog.GetStatusActive(_activeLang)} {BossBuffWarningRules.FormatCountdown(bonus.ActiveRemainingSeconds)}";
            return BossBuffWarningLocalizationCatalog.GetStatusOptional(_activeLang);
        }

        private void HandleSlotClicked(BossBuffCategorySlotState state)
        {
            if (!_isOpen || _isClosing || _session == null || state == null || !state.CanDrinkBestOwned)
                return;

            string unitId = ResolveTargetUnitId();
            GameLanguage callLang = LocalizationCatalog.ActiveLanguage;
            bool ok = TryConsumePotion(_session, unitId, state.BestOwnedItemId, out string reason);
            if (ok)
            {
                PotionLiquidAuraController.PlayPotionDrinkSfxOncePerFrame();
                PlayGeneralOrFallback(SfxBuffShimmer, 0.78f);
                ShowSingleUsedToast(state.BestOwnedItemId, state.BestOwnedName);
                RebuildSnapshotAndBindUi();
            }
            else
            {
                PlayGeneralOrFallback(SfxErrorSoft, 0.65f);
                ShowErrorToast(reason, callLang);
                RebuildSnapshotAndBindUi();
            }
        }

        private void HandleBonusClicked(BossBuffConsumableBonus bonus)
        {
            if (!_isOpen || _isClosing || _session == null || bonus == null || bonus.IsAlreadyActive || bonus.Count <= 0)
                return;

            string unitId = ResolveTargetUnitId();
            GameLanguage callLang = LocalizationCatalog.ActiveLanguage;
            ActionResult res = bonus.IsDrink
                ? _session.DrinkBeverage(unitId, bonus.ItemId)
                : _session.EatFoodBuff(unitId, bonus.ItemId);
            PotionActivationAlertModal.DismissIfOpen();

            if (res != null && res.Ok)
            {
                PotionLiquidAuraController.PlayPotionDrinkSfxOncePerFrame();
                PlayGeneralOrFallback(SfxBuffShimmer, 0.62f);
                ShowSingleUsedToast(bonus.ItemId, bonus.DisplayName);
                RebuildSnapshotAndBindUi();
            }
            else
            {
                PlayGeneralOrFallback(SfxErrorSoft, 0.65f);
                ShowErrorToast(res != null ? res.Message : null, callLang);
                RebuildSnapshotAndBindUi();
            }
        }

        private void HandleUseAllBuffs()
        {
            if (!_isOpen || _isClosing || _session == null || _snapshot == null || _snapshot.RecommendedBatchDrinkIds == null)
                return;

            if (_snapshot.RecommendedBatchDrinkIds.Count == 0)
                return;

            string unitId = ResolveTargetUnitId();
            var batch = new List<string>(_snapshot.RecommendedBatchDrinkIds);
            int drunkCount = 0;
            int failedCount = 0;
            string lastFail = null;
            GameLanguage lastFailLang = LocalizationCatalog.ActiveLanguage;

            for (int i = 0; i < batch.Count; i++)
            {
                string itemId = batch[i];
                if (string.IsNullOrEmpty(itemId))
                    continue;

                GameLanguage callLang = LocalizationCatalog.ActiveLanguage;
                if (TryConsumePotion(_session, unitId, itemId, out string msg))
                {
                    drunkCount++;
                }
                else
                {
                    failedCount++;
                    if (!string.IsNullOrWhiteSpace(msg))
                    {
                        lastFail = msg;
                        lastFailLang = callLang;
                    }
                }
            }

            PotionActivationAlertModal.DismissIfOpen();

            if (drunkCount > 0)
            {
                PotionLiquidAuraController.PlayPotionDrinkSfxOncePerFrame();
                PlayGeneralOrFallback(SfxBuffShimmer, 0.85f);
                PlayGeneralOrFallback(SfxAetherBloom, 0.55f);
                if (failedCount > 0)
                    ShowBatchPartialToast(drunkCount, failedCount, lastFail, lastFailLang);
                else
                    ShowBatchUsedToast(drunkCount);
                RebuildSnapshotAndBindUi();
            }
            else if (failedCount > 0 || !string.IsNullOrWhiteSpace(lastFail))
            {
                PlayGeneralOrFallback(SfxErrorSoft, 0.65f);
                ShowErrorToast(lastFail, lastFailLang);
                RebuildSnapshotAndBindUi();
            }
        }

        private static bool TryConsumePotion(GameSession session, string unitId, string itemId, out string message)
        {
            bool isBuff = PotionBuffSystem.IsBuffPotion(itemId);
            ActionResult res = isBuff
                ? session.DrinkBuffPotion(unitId, itemId)
                : session.UseMedicalItem(unitId, itemId);
            PotionActivationAlertModal.DismissIfOpen();
            message = res != null ? res.Message : string.Empty;
            return res != null && res.Ok;
        }

        private static bool LooksLikeAlreadyEnglishFeedback(string text)
        {
            return text.IndexOf("is already under a ", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf(" left).", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string LocalizeFeedbackReason(string rawMessage, GameLanguage rawSourceLang, GameLanguage targetLang)
        {
            if (string.IsNullOrWhiteSpace(rawMessage))
                return BossBuffWarningLocalizationCatalog.GetStatusMissing(targetLang);

            string trimmed = rawMessage.Trim();
            if (LooksLikeAlreadyEnglishFeedback(trimmed))
                return trimmed;

            // Evita re-traduzir mensagens ja emitidas em FR/AL/CH/AR por LocalizationCatalog.T(...).
            if (rawSourceLang != GameLanguage.BR && rawSourceLang != GameLanguage.EN && targetLang == rawSourceLang)
            {
                bool looksPtBr = trimmed.IndexOf("já está", StringComparison.OrdinalIgnoreCase) >= 0
                    || trimmed.IndexOf("Sem ", StringComparison.Ordinal) >= 0
                    || trimmed.IndexOf("Você não possui", StringComparison.OrdinalIgnoreCase) >= 0
                    || trimmed.IndexOf("não pode receber", StringComparison.OrdinalIgnoreCase) >= 0
                    || trimmed.IndexOf("está caído", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!looksPtBr)
                    return trimmed;
            }

            return targetLang == GameLanguage.BR
                ? trimmed
                : LocalizationCatalog.TranslateText(trimmed, targetLang);
        }

        private static string ResolveToastItemName(string itemId, string fallbackName, GameLanguage lang)
        {
            var def = !string.IsNullOrEmpty(itemId) ? ItemCatalog.Get(itemId) : null;
            if (def != null && !string.IsNullOrWhiteSpace(def.Name))
            {
                string canonical = def.Name.Trim();
                return lang == GameLanguage.BR
                    ? canonical
                    : LocalizationCatalog.TranslateText(canonical, lang);
            }
            return fallbackName ?? string.Empty;
        }

        private static string FormatBatchPartialToast(GameLanguage lang, int drunkCount, int failedCount, string localizedReason)
        {
            string baseMsg = BossBuffWarningLocalizationCatalog.GetBatchUsedToast(lang, drunkCount);
            string suffix;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    suffix = failedCount == 1 ? "1 não usada" : $"{failedCount} não usadas";
                    break;
                case GameLanguage.EN:
                    suffix = failedCount == 1 ? "1 skipped" : $"{failedCount} skipped";
                    break;
                case GameLanguage.FR:
                    suffix = failedCount == 1 ? "1 ignorée" : $"{failedCount} ignorées";
                    break;
                case GameLanguage.AL:
                    suffix = failedCount == 1 ? "1 übersprungen" : $"{failedCount} übersprungen";
                    break;
                case GameLanguage.CH:
                    suffix = $"跳过 {failedCount} 瓶";
                    break;
                case GameLanguage.AR:
                    suffix = $"تم تخطي {failedCount}";
                    break;
                default:
                    suffix = $"{failedCount} skipped";
                    break;
            }

            return !string.IsNullOrWhiteSpace(localizedReason)
                ? $"{baseMsg} ({suffix}: {localizedReason})"
                : $"{baseMsg} ({suffix})";
        }

        private void HandleToggleDontShow()
        {
            if (!_isOpen || _isClosing)
                return;

            _dontShowChecked = !_dontShowChecked;
            GameSettingsManager.SetShowBossBuffWarning(!_dontShowChecked);
            UpdateToggleVisualState();
            PlayGeneralOrFallback(SfxClickCrystal, 0.55f);
        }

        private void UpdateToggleVisualState()
        {
            if (_toggleDontShowBtn == null)
                return;

            if (_dontShowChecked) _toggleDontShowBtn.AddToClassList("pd-bbw-toggle-btn--checked");
            else _toggleDontShowBtn.RemoveFromClassList("pd-bbw-toggle-btn--checked");
        }

        private void UpdateMeterAndBatchButton()
        {
            int activeCount = _snapshot != null ? _snapshot.ActivePotionBuffCount : 0;
            int total = _snapshot != null ? Math.Max(1, _snapshot.TotalCategories) : 10;
            int readyCount = (_snapshot != null && _snapshot.RecommendedBatchDrinkIds != null)
                ? _snapshot.RecommendedBatchDrinkIds.Count
                : 0;

            if (_meterLbl != null)
                _meterLbl.text = BossBuffWarningLocalizationCatalog.GetBuffMeterLabel(_activeLang, activeCount, total);
            if (_meterCountLbl != null)
                _meterCountLbl.text = $"{activeCount}/{total}";
            if (_meterFill != null)
                _meterFill.style.width = Length.Percent(Mathf.Clamp01(activeCount / (float)total) * 100f);

            if (_useAllBtn != null && _useAllBtnLbl != null)
            {
                if (readyCount > 0)
                {
                    _useAllBtn.SetEnabled(true);
                    _useAllBtn.RemoveFromClassList("pd-bbw-btn-useall--all-active");
                    _useAllBtnLbl.text = BossBuffWarningLocalizationCatalog.GetUseAllButtonLabel(_activeLang, readyCount);
                }
                else if (activeCount > 0 && readyCount == 0)
                {
                    _useAllBtn.SetEnabled(false);
                    _useAllBtn.AddToClassList("pd-bbw-btn-useall--all-active");
                    _useAllBtnLbl.text = BossBuffWarningLocalizationCatalog.GetAllBuffsActiveButtonLabel(_activeLang);
                }
                else
                {
                    _useAllBtn.SetEnabled(false);
                    _useAllBtn.RemoveFromClassList("pd-bbw-btn-useall--all-active");
                    _useAllBtnLbl.text = BossBuffWarningLocalizationCatalog.GetUseAllButtonLabel(_activeLang, 0);
                }
            }
        }

        private void ShowSingleUsedToast(string itemId, string fallbackName)
        {
            _toastState = new ToastState
            {
                Kind = ToastKind.SingleUsed,
                ItemId = itemId,
                FallbackName = fallbackName,
                IsError = false
            };
            RenderActiveToast(_activeLang, resetTimer: true);
        }

        private void ShowBatchUsedToast(int drunkCount)
        {
            _toastState = new ToastState
            {
                Kind = ToastKind.BatchUsed,
                DrunkCount = drunkCount,
                IsError = false
            };
            RenderActiveToast(_activeLang, resetTimer: true);
        }

        private void ShowBatchPartialToast(int drunkCount, int failedCount, string rawReason, GameLanguage rawReasonLang)
        {
            _toastState = new ToastState
            {
                Kind = ToastKind.BatchPartial,
                DrunkCount = drunkCount,
                FailedCount = failedCount,
                RawReason = rawReason,
                RawReasonLang = rawReasonLang,
                IsError = true
            };
            RenderActiveToast(_activeLang, resetTimer: true);
        }

        private void ShowErrorToast(string rawReason, GameLanguage rawReasonLang)
        {
            _toastState = new ToastState
            {
                Kind = ToastKind.Error,
                RawReason = rawReason,
                RawReasonLang = rawReasonLang,
                IsError = true
            };
            RenderActiveToast(_activeLang, resetTimer: true);
        }

        private void RenderActiveToast(GameLanguage lang, bool resetTimer)
        {
            string message;
            switch (_toastState.Kind)
            {
                case ToastKind.SingleUsed:
                    message = BossBuffWarningLocalizationCatalog.GetSingleUsedToast(
                        lang,
                        ResolveToastItemName(_toastState.ItemId, _toastState.FallbackName, lang));
                    break;
                case ToastKind.BatchUsed:
                    message = BossBuffWarningLocalizationCatalog.GetBatchUsedToast(lang, _toastState.DrunkCount);
                    break;
                case ToastKind.BatchPartial:
                    string partialReason = string.IsNullOrWhiteSpace(_toastState.RawReason)
                        ? null
                        : LocalizeFeedbackReason(_toastState.RawReason, _toastState.RawReasonLang, lang);
                    message = FormatBatchPartialToast(lang, _toastState.DrunkCount, _toastState.FailedCount, partialReason);
                    break;
                case ToastKind.Error:
                    message = LocalizeFeedbackReason(_toastState.RawReason, _toastState.RawReasonLang, lang);
                    break;
                default:
                    return;
            }

            ApplyToastVisuals(message, _toastState.IsError, resetTimer);
        }

        private void ApplyToastVisuals(string message, bool isError, bool resetTimer)
        {
            if (_toastLbl == null || string.IsNullOrWhiteSpace(message))
                return;

            _toastLbl.text = message;
            if (isError)
            {
                _toastLbl.style.backgroundColor = ErrorToastBg;
                _toastLbl.style.borderTopColor = CrimsonGlow;
                _toastLbl.style.borderRightColor = CrimsonGlow;
                _toastLbl.style.borderBottomColor = CrimsonGlow;
                _toastLbl.style.borderLeftColor = CrimsonGlow;
                _toastLbl.style.color = ErrorToastText;
            }
            else
            {
                _toastLbl.style.backgroundColor = new StyleColor(StyleKeyword.Null);
                _toastLbl.style.borderTopColor = new StyleColor(StyleKeyword.Null);
                _toastLbl.style.borderRightColor = new StyleColor(StyleKeyword.Null);
                _toastLbl.style.borderBottomColor = new StyleColor(StyleKeyword.Null);
                _toastLbl.style.borderLeftColor = new StyleColor(StyleKeyword.Null);
                _toastLbl.style.color = new StyleColor(StyleKeyword.Null);
            }
            _toastLbl.AddToClassList("pd-bbw-toast--visible");
            if (resetTimer)
                _toastHideAtRealtime = Time.realtimeSinceStartup + ToastDurationSeconds;
        }

        // =========================================================================
        // LOCALIZACAO (7 IDIOMAS + CH/AR FONTE DINAMICA + AR RTL)
        // =========================================================================

        private void ApplyLocalizedContent(GameLanguage lang)
        {
            _activeLang = lang;
            if (_bossEntry == null)
                _bossEntry = BossBuffWarningCatalog.ResolveOrFallback(_bossId, _fallbackDisplayName, _fallbackLevel, _isFinalBoss);

            bool isFinal = _bossEntry != null ? _bossEntry.IsFinalBoss : _isFinalBoss;
            int level = _bossEntry != null ? _bossEntry.Level : _fallbackLevel;
            string bossName = _bossEntry != null ? _bossEntry.GetDisplayName(lang) : (_fallbackDisplayName ?? _bossId ?? string.Empty);

            if (_root != null)
            {
                if (BossBuffWarningLocalizationCatalog.IsRightToLeft(lang))
                    _root.AddToClassList("pd-bbw-rtl");
                else
                    _root.RemoveFromClassList("pd-bbw-rtl");
            }

            if (_kickerLbl != null)
                _kickerLbl.text = BossBuffWarningLocalizationCatalog.GetKicker(lang, isFinal);
            if (_levelPillLbl != null)
            {
                string badge = BossBuffWarningLocalizationCatalog.GetLevelBadge(lang, level);
                _levelPillLbl.text = badge;
                _levelPillLbl.style.display = string.IsNullOrEmpty(badge) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (_headlineLbl != null)
                _headlineLbl.text = BossBuffWarningLocalizationCatalog.GetHeadline(lang);
            if (_bossNameLbl != null)
                _bossNameLbl.text = bossName;
            if (_warningBodyLbl != null)
                _warningBodyLbl.text = BossBuffWarningLocalizationCatalog.GetWarningBody(lang, bossName, level, isFinal);
            if (_sectionPotionsLbl != null)
                _sectionPotionsLbl.text = BossBuffWarningLocalizationCatalog.GetSectionReadyTitle(lang);
            if (_sectionBonusLbl != null)
                _sectionBonusLbl.text = BossBuffWarningLocalizationCatalog.GetSectionBonusFoodTitle(lang);
            if (_emptyTextLbl != null)
            {
                string title = BossBuffWarningLocalizationCatalog.GetNoPotionsTitle(lang);
                string hint = BossBuffWarningLocalizationCatalog.GetNoPotionsHint(lang, _isKoorCenarioC);
                _emptyTextLbl.text = string.IsNullOrEmpty(hint) ? title : $"{title}\n{hint}";
            }
            if (_quickHintLbl != null)
                _quickHintLbl.text = BossBuffWarningLocalizationCatalog.GetQuickSlotsHint(lang);
            if (_toggleLbl != null)
                _toggleLbl.text = BossBuffWarningLocalizationCatalog.GetDontShowAgainLabel(lang);
            if (_invBtnLbl != null)
                _invBtnLbl.text = BossBuffWarningLocalizationCatalog.GetOpenInventoryButtonLabel(lang);
            if (_proceedBtnLbl != null)
                _proceedBtnLbl.text = BossBuffWarningLocalizationCatalog.GetProceedButtonLabel(lang);
            if (_closeBtn != null)
                _closeBtn.tooltip = BossBuffWarningLocalizationCatalog.GetCloseAriaLabel(lang);

            UpdateMeterAndBatchButton();
            if (_toastState.Kind != ToastKind.None && _toastHideAtRealtime > 0f && Time.realtimeSinceStartup < _toastHideAtRealtime)
                RenderActiveToast(lang, resetTimer: false);
            ApplyTypographyForLanguage(lang);
        }

        private void ApplyTypographyForLanguage(GameLanguage lang)
        {
            if (_root == null)
                return;

            bool needsFallback = BossBuffWarningLocalizationCatalog.RequiresUnicodeFallbackFont(lang);
            bool isArabic = lang == GameLanguage.AR;
            Font fallbackFont = needsFallback ? GetOrCreateOsFallbackFont(lang) : null;

            _root.Query<Label>().ForEach(lbl =>
            {
                if (lbl == null)
                    return;

                lbl.userData = PreLocalizedText.Marker;
                if (needsFallback)
                {
                    if (fallbackFont != null)
                    {
                        lbl.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(fallbackFont));
                        lbl.style.unityFont = new StyleFont(fallbackFont);
                    }
                    else
                    {
                        lbl.style.unityFontDefinition = new StyleFontDefinition(StyleKeyword.Null);
                        lbl.style.unityFont = new StyleFont(StyleKeyword.Null);
                    }
                    lbl.style.letterSpacing = isArabic ? 0f : 0.4f;
                }
                else
                {
                    lbl.style.unityFontDefinition = new StyleFontDefinition(StyleKeyword.Null);
                    lbl.style.unityFont = new StyleFont(StyleKeyword.Null);
                    lbl.style.letterSpacing = new StyleLength(StyleKeyword.Null);
                }
            });
        }

        private static Font GetOrCreateOsFallbackFont(GameLanguage lang)
        {
            if (lang == GameLanguage.CH)
            {
                if (_cachedCjkFont == null)
                    _cachedCjkFont = TryCreateOsFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" });
                return _cachedCjkFont;
            }
            if (lang == GameLanguage.AR)
            {
                if (_cachedArabicFont == null)
                    _cachedArabicFont = TryCreateOsFont(new[] { "Segoe UI", "Tahoma", "Arial", "Noto Sans Arabic", "DejaVu Sans" });
                return _cachedArabicFont;
            }
            return null;
        }

        private static Font TryCreateOsFont(string[] candidates)
        {
            try
            {
                var font = Font.CreateDynamicFontFromOSFont(candidates, 16);
                if (font != null)
                    return font;
            }
            catch
            {
                // Sem fonte de sistema disponivel (ex.: runner headless); StyleKeyword.Null faz fallback.
            }
            return null;
        }

        private static Label CreatePreLocalizedLabel(string className)
        {
            var lbl = new Label(string.Empty)
            {
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            if (!string.IsNullOrEmpty(className))
                lbl.AddToClassList(className);
            return lbl;
        }

        // =========================================================================
        // VFX 30 FPS + CONTAGEM REGRESSIVA AO VIVO + PAINTER2D
        // =========================================================================

        private void InitEmbers()
        {
            if (_embersInitialized)
                return;
            _embersInitialized = true;

            var rng = new System.Random(998907);
            for (int i = 0; i < EmberParticleCount; i++)
            {
                double r = rng.NextDouble();
                _embers[i] = new EmberParticle
                {
                    X = (float)rng.NextDouble(),
                    Y = (float)rng.NextDouble(),
                    SpeedY = 0.045f + (float)rng.NextDouble() * 0.085f,
                    DriftAmp = 0.008f + (float)rng.NextDouble() * 0.018f,
                    DriftFreq = 0.8f + (float)rng.NextDouble() * 1.4f,
                    Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    Size = 1.2f + (float)rng.NextDouble() * 2.2f,
                    Tone = r < 0.45 ? (byte)0 : (r < 0.82 ? (byte)1 : (byte)2)
                };
            }
        }

        private void TickVfx()
        {
            if (!_isOpen || _isClosing || _scrim == null)
                return;

            float now = Time.realtimeSinceStartup;
            float dt = Mathf.Clamp(now - _lastAnimRealtime, 0f, 0.08f);
            _lastAnimRealtime = now;
            _animTime += dt;

            if (_astrolabeOuterEl != null)
                _astrolabeOuterEl.style.rotate = new StyleRotate(new Rotate(Angle.Degrees(_animTime * 12f)));
            if (_astrolabeInnerEl != null)
                _astrolabeInnerEl.style.rotate = new StyleRotate(new Rotate(Angle.Degrees(-_animTime * 18f)));

            if (_vignetteEl != null)
                _vignetteEl.style.opacity = 0.34f + 0.14f * Mathf.Sin(_animTime * 2.1f);
            if (_auraBackEl != null)
                _auraBackEl.style.opacity = 0.56f + 0.14f * Mathf.Sin(_animTime * 1.4f + 0.8f);

            for (int i = 0; i < EmberParticleCount; i++)
            {
                _embers[i].Y -= _embers[i].SpeedY * dt;
                if (_embers[i].Y < -0.05f)
                    _embers[i].Y += 1.10f;
            }

            _rimFxEl?.MarkDirtyRepaint();

            if (now - _lastCountdownRefreshTime >= CountdownRefreshIntervalSeconds)
            {
                float elapsed = now - _lastCountdownRefreshTime;
                _lastCountdownRefreshTime = now;
                RefreshLiveCountdowns(elapsed);
            }
        }

        private void TickLowSpecCountdowns()
        {
            if (!_isOpen || _isClosing)
                return;

            float now = Time.realtimeSinceStartup;
            float elapsed = Mathf.Max(0f, now - _lastCountdownRefreshTime);
            _lastCountdownRefreshTime = now;
            RefreshLiveCountdowns(elapsed);
        }

        private void RefreshLiveCountdowns(float elapsedSeconds)
        {
            bool anyExpired = false;
            var unit = ResolveTargetUnit();

            for (int i = 0; i < _slotRefs.Count; i++)
            {
                var r = _slotRefs[i];
                if (r == null || r.State == null || r.StatusLabel == null)
                    continue;

                float liveRem = FindLivePotionRemainingSeconds(unit, r.State.Category);
                if (liveRem < 0f)
                {
                    r.LiveRemaining = Mathf.Max(0f, r.LiveRemaining - elapsedSeconds);
                    liveRem = r.LiveRemaining;
                }
                else
                {
                    r.LiveRemaining = liveRem;
                }

                if (liveRem <= 0f)
                {
                    anyExpired = true;
                }
                else
                {
                    r.StatusLabel.text = $"{BossBuffWarningLocalizationCatalog.GetStatusActive(_activeLang)} {BossBuffWarningRules.FormatCountdown(liveRem)}";
                }
            }

            for (int i = 0; i < _bonusRefs.Count; i++)
            {
                var b = _bonusRefs[i];
                if (b == null || b.Bonus == null || b.StatusLabel == null)
                    continue;

                float liveRem = FindLiveFoodRemainingSeconds(unit, b.Bonus.ItemId, b.Bonus.IsDrink);
                if (liveRem < 0f)
                {
                    b.LiveRemaining = Mathf.Max(0f, b.LiveRemaining - elapsedSeconds);
                    liveRem = b.LiveRemaining;
                }
                else
                {
                    b.LiveRemaining = liveRem;
                }

                if (liveRem <= 0f)
                {
                    anyExpired = true;
                }
                else
                {
                    b.StatusLabel.text = $"{BossBuffWarningLocalizationCatalog.GetStatusActive(_activeLang)} {BossBuffWarningRules.FormatCountdown(liveRem)}";
                }
            }

            if (anyExpired)
                RebuildSnapshotAndBindUi();
        }

        private static float FindLivePotionRemainingSeconds(CombatUnitState unit, PotionBuffCategory category)
        {
            if (unit == null || unit.ActivePotionBuffs == null)
                return -1f;

            float best = 0f;
            bool found = false;
            for (int i = 0; i < unit.ActivePotionBuffs.Count; i++)
            {
                var buff = unit.ActivePotionBuffs[i];
                if (buff == null || buff.Category != category || buff.RemainingSeconds <= 0f)
                    continue;
                if (!found || buff.RemainingSeconds > best)
                {
                    best = buff.RemainingSeconds;
                    found = true;
                }
            }
            return found ? best : 0f;
        }

        private static float FindLiveFoodRemainingSeconds(CombatUnitState unit, string itemId, bool isDrink)
        {
            if (unit == null || unit.ActiveFoodBuffs == null || string.IsNullOrEmpty(itemId))
                return -1f;

            var def = ItemCatalog.Get(itemId);
            bool isSpecialFood = def != null && def.IsSpecialFood;
            string family = ItemCatalog.GetBaseFoodFamilyId(itemId);
            float best = 0f;
            bool found = false;
            for (int i = 0; i < unit.ActiveFoodBuffs.Count; i++)
            {
                var buff = unit.ActiveFoodBuffs[i];
                if (buff == null || buff.RemainingSeconds <= 0f || buff.IsDrink != isDrink)
                    continue;

                bool sameFamily = string.Equals(ItemCatalog.GetBaseFoodFamilyId(buff.FoodId), family, StringComparison.OrdinalIgnoreCase);
                bool sameSpecialChannel = isSpecialFood && buff.IsSpecialFood;
                if (!sameFamily && !sameSpecialChannel)
                    continue;

                if (!found || buff.RemainingSeconds > best)
                {
                    best = buff.RemainingSeconds;
                    found = true;
                }
            }
            return found ? best : 0f;
        }

        private void PaintRimAndEmbers(MeshGenerationContext mgc)
        {
            if (_rimFxEl == null)
                return;

            float w = _rimFxEl.contentRect.width;
            float h = _rimFxEl.contentRect.height;
            if (w <= 120f || h <= 120f)
                return;

            var p = mgc.painter2D;

            // 1. Brilho animado carmesim-ouro alinhado ao trilho interno da moldura 9-slice
            float mix = 0.5f + 0.5f * Mathf.Sin(_animTime * 1.6f);
            float pulse = 0.48f + 0.52f * (0.5f + 0.5f * Mathf.Sin(_animTime * 2.4f));
            Color railColor = Color.Lerp(CrimsonGlow, AmberGold, mix * 0.45f);

            float rimInset = _isCompact ? CompactRimInsetPx : RimInsetPx;
            float rimCornerClear = _isCompact ? CompactRimCornerClearPx : RimCornerClearPx;

            float x0 = rimCornerClear;
            float x1 = w - rimCornerClear;
            float y0 = rimCornerClear;
            float y1 = h - rimCornerClear;

            p.strokeColor = new Color(railColor.r, railColor.g, railColor.b, 0.34f * pulse);
            p.lineWidth = 2.0f;
            p.BeginPath();
            p.MoveTo(new Vector2(x0, rimInset));
            p.LineTo(new Vector2(x1, rimInset));
            p.MoveTo(new Vector2(x0, h - rimInset));
            p.LineTo(new Vector2(x1, h - rimInset));
            p.MoveTo(new Vector2(rimInset, y0));
            p.LineTo(new Vector2(rimInset, y1));
            p.MoveTo(new Vector2(w - rimInset, y0));
            p.LineTo(new Vector2(w - rimInset, y1));
            p.Stroke();

            // Faiscas douradas percorrendo os trilhos superior e inferior em sentidos opostos
            float span = x1 - x0;
            if (span > 120f)
            {
                float sparkLen = Mathf.Min(110f, span * 0.18f);
                float uTop = Mathf.Repeat(_animTime * 0.15f, 1f);
                float uBot = 1f - uTop;

                float topCx = x0 + uTop * span;
                p.strokeColor = new Color(BrightGold.r, BrightGold.g, BrightGold.b, 0.52f * Mathf.Sin(uTop * Mathf.PI));
                p.lineWidth = 1.6f;
                p.BeginPath();
                p.MoveTo(new Vector2(Mathf.Max(x0, topCx - sparkLen * 0.5f), rimInset));
                p.LineTo(new Vector2(Mathf.Min(x1, topCx + sparkLen * 0.5f), rimInset));
                p.Stroke();

                float botCx = x0 + uBot * span;
                p.strokeColor = new Color(CrimsonGlow.r, CrimsonGlow.g, CrimsonGlow.b, 0.52f * Mathf.Sin(uBot * Mathf.PI));
                p.lineWidth = 1.6f;
                p.BeginPath();
                p.MoveTo(new Vector2(Mathf.Max(x0, botCx - sparkLen * 0.5f), h - rimInset));
                p.LineTo(new Vector2(Mathf.Min(x1, botCx + sparkLen * 0.5f), h - rimInset));
                p.Stroke();
            }

            // 2. Brasas dourado-carmesim ascendentes com deriva senoidal zero-GC
            for (int i = 0; i < EmberParticleCount; i++)
            {
                var e = _embers[i];
                float ex = (e.X + Mathf.Sin(_animTime * e.DriftFreq + e.Phase) * e.DriftAmp) * w;
                float ey = e.Y * h;
                if (ex < rimInset || ex > w - rimInset || ey < rimInset || ey > h - rimInset)
                    continue;

                float lifeFade = Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01(e.Y) * Mathf.PI));
                float twinkle = 0.65f + 0.35f * Mathf.Sin(_animTime * 3.1f + e.Phase);
                float alpha = 0.42f * lifeFade * twinkle;
                Color c = e.Tone == 0 ? AmberGold : (e.Tone == 1 ? CrimsonGlow : IvoryCore);

                p.fillColor = new Color(c.r, c.g, c.b, alpha * 0.35f);
                p.BeginPath();
                p.Arc(new Vector2(ex, ey), e.Size * 2.1f, 0f, 360f);
                p.Fill();

                p.fillColor = new Color(c.r, c.g, c.b, alpha);
                p.BeginPath();
                p.Arc(new Vector2(ex, ey), e.Size, 0f, 360f);
                p.Fill();
            }
        }

        // =========================================================================
        // HELPERS DE AUDIO E TEXTURAS
        // =========================================================================

        private static void PlayOpenAudio()
        {
            PlayGeneralOrFallback(SfxWarningHorn, 0.48f);
            PlayGeneralOrFallback(SfxModalOpen, 0.72f);
        }

        private static void PlayGeneralOrFallback(string generalKey, float volumeScale)
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(generalKey))
                return;

            var src = MysticAudioRuntimeService.PlayGeneral(generalKey, Vector3.zero, volumeScale, true, 0f);
            if (src == null)
                GameAudioManager.PlaySfxResourceGlobal(MysticAudioCatalog.GeneralResourcePath(generalKey), volumeScale);
        }

        private static Texture2D ResolveBossPortraitTexture(string bossId)
        {
            string path = BossBuffWarningCatalog.ResolvePortraitPath(bossId);
            var tex = LoadTextureCached(path);
            if (tex != null)
                return tex;
            return _cachedSkullSigilTex ?? LoadTextureCached(BossBuffWarningCatalog.DefaultFallbackPortraitPath);
        }

        private static Texture2D ResolveItemIconTexture(string itemId, string fallbackPath)
        {
            if (!string.IsNullOrEmpty(itemId))
            {
                var fromPanel = SplitCharacterModalPanel.ResolveItemIconTexture(itemId);
                if (fromPanel != null)
                    return fromPanel;
            }

            if (!string.IsNullOrEmpty(fallbackPath))
            {
                var fromPath = LoadTextureCached(fallbackPath);
                if (fromPath != null)
                    return fromPath;
            }

            return _cachedElixirTex;
        }

        private static Texture2D LoadTextureCached(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
                return null;

            if (CachedTexturesByPath.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;

            var loaded = Resources.Load<Texture2D>(resourcePath);
            if (loaded != null)
                CachedTexturesByPath[resourcePath] = loaded;
            return loaded;
        }
    }
}
