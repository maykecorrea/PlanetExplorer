using System;
using System.Collections.Generic;
using System.Reflection;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Mounts
{
    /// <summary>
    /// Compact obsidian (#000000) uGUI HUD overlay for the Dual-Mode ANU Mount system.
    /// Scene-owned and tied to <see cref="HeroMountRigController"/> so it auto-destroys on scene unload
    /// and hides cleanly on disallowed scenes.
    /// Popover uses a responsive ScrollRect built dynamically from <see cref="MountCatalog.All"/>.
    /// Uses real transparent PNG icons from Resources/Textures/UI/Mounts/ with zero emojis or icon glyphs.
    /// </summary>
    public sealed class MountHudOverlay : MonoBehaviour
    {
        public const string IconMountToggleResource = "Textures/UI/Mounts/icon_mount_toggle";
        public const string IconMountModeResource = "Textures/UI/Mounts/icon_mount_mode";
        public const string IconCombatLockResource = "Textures/UI/AureaNexo/icon_aurea_lock";

        private const string IconWingTraitPrimaryResource = "Textures/Mounts/Vfx/vfx_feather_energy";
        private const string IconTrailTraitPrimaryResource = "Textures/Mounts/Vfx/vfx_arcane_rune_ring";
        private const string IconTrailTraitFallbackResource = "Textures/UI/Tutorial/icon_tut_action_spark";

        private const int CanvasSortingOrder = 135;
        private const float PillRightOffset = 104f;
        private const float PillBottomOffset = 74f;
        private const float PillWidth = 224f;
        private const float PillHeight = 54f;

        private const float PopoverGapAbovePill = 8f;
        private const float PopoverWidth = 420f;
        private const float PopoverMinHeight = 260f;
        private const float PopoverMaxHeight = 560f;
        private const float PopoverTopSafeMargin = 36f;
        private const float PopoverSideSafeMargin = 12f;
        private const float PopoverHeaderHeight = 46f;
        private const float PopoverPartyRowHeight = 30f;
        private const int MaxPartySelectorChips = 5;
        private const float PopoverFooterHeight = 20f;
        private const float PopoverCardHeight = 86f;
        private const float PopoverCardGap = 6f;
        private const float PopoverContentPadTop = 6f;
        private const float PopoverContentPadBottom = 6f;
        private const float ScrollbarWidth = 6f;
        private const float ScrollbarGutter = 6f;
        private const float PopoverFadeSeconds = 0.14f;

        // Strict Obsidian zero-blue surfaces (b - r <= 0 on all dark fills/neutrals).
        private static readonly Color ObsidianFillTop = new Color(0.024f, 0.024f, 0.024f, 0.97f);
        private static readonly Color ObsidianFillBottom = new Color(0.000f, 0.000f, 0.000f, 0.98f);
        private static readonly Color ObsidianCardTop = new Color(0.035f, 0.035f, 0.035f, 0.96f);
        private static readonly Color ObsidianCardBottom = new Color(0.008f, 0.008f, 0.008f, 0.98f);
        private static readonly Color ObsidianCardEquippedTop = new Color(0.055f, 0.055f, 0.055f, 0.98f);
        private static readonly Color ObsidianCardEquippedBottom = new Color(0.012f, 0.012f, 0.012f, 0.98f);
        private static readonly Color ObsidianWellTop = new Color(0.020f, 0.020f, 0.020f, 0.98f);
        private static readonly Color ObsidianWellBottom = new Color(0.000f, 0.000f, 0.000f, 1.00f);
        private static readonly Color ObsidianBadgeFill = new Color(0.032f, 0.032f, 0.032f, 0.98f);

        private static readonly Color CyanAccent = CosmicTheme.Cyan;
        private static readonly Color FlightTintTop = new Color(0.045f, 0.045f, 0.045f, 0.96f);
        private static readonly Color FlightTintBottom = new Color(0.008f, 0.008f, 0.008f, 0.98f);

        private static readonly Color GoldAccent = CosmicTheme.Gold;
        private static readonly Color GoldTintTop = new Color(0.115f, 0.088f, 0.024f, 0.96f);
        private static readonly Color GoldTintBottom = new Color(0.032f, 0.024f, 0.006f, 0.98f);

        private static readonly Color MutedRim = new Color(0.34f, 0.34f, 0.34f, 0.72f);
        private static readonly Color SubtleDivider = new Color(0.28f, 0.28f, 0.28f, 0.65f);
        private static readonly Color ButtonIdleFillTop = new Color(0.048f, 0.048f, 0.048f, 0.96f);
        private static readonly Color ButtonIdleFillBottom = new Color(0.012f, 0.012f, 0.012f, 0.98f);
        private static readonly Color IconDimTint = new Color(0.76f, 0.76f, 0.76f, 0.82f);

        private static readonly Color ScrollbarTrackColor = new Color(0.020f, 0.020f, 0.020f, 0.92f);
        private static readonly Color ScrollbarHandleTop = new Color(0.36f, 0.36f, 0.36f, 0.92f);
        private static readonly Color ScrollbarHandleBottom = new Color(0.22f, 0.22f, 0.22f, 0.92f);
        private static readonly Color ScrollbarHandleRim = new Color(0.54f, 0.54f, 0.54f, 0.82f);

        private static readonly Color CombatLockAccent = new Color(0.95f, 0.28f, 0.28f, 0.98f);
        private static readonly Color CombatLockTintTop = new Color(0.24f, 0.045f, 0.045f, 0.98f);
        private static readonly Color CombatLockTintBottom = new Color(0.08f, 0.014f, 0.014f, 0.99f);

        private static readonly Color TextBright = CosmicTheme.TextTitle;
        private static readonly Color TextBody = new Color(0.90f, 0.90f, 0.90f, 0.96f);
        private static readonly Color TextMuted = new Color(0.64f, 0.64f, 0.64f, 0.95f);
        private static readonly Color TextGoldSoft = new Color(1.00f, 0.92f, 0.70f, 0.98f);
        private static readonly Color TextCyanSoft = new Color(0.74f, 0.95f, 1.00f, 0.98f);
        private static readonly Color TextCrimsonSoft = new Color(1.00f, 0.72f, 0.70f, 0.98f);
        private static readonly Color TextOnAccentDark = new Color(0.06f, 0.04f, 0.01f, 0.98f);

        private static readonly PropertyInfo MountHasWingsProperty =
            typeof(MountDefinition).GetProperty("HasWings", BindingFlags.Public | BindingFlags.Instance)
            ?? typeof(MountDefinition).GetProperty("IsWinged", BindingFlags.Public | BindingFlags.Instance);

        private static Font _cachedCjkFont;
        private static Font _cachedArabicFont;

        private HeroMountRigController _rig;
        private GameSession _session;
        private string _sceneName = string.Empty;
        private bool _isSceneAllowed;
        private bool _isPopoverOpen;
        private float _popoverAlpha;

        private GameLanguage _lastLanguage = (GameLanguage)(-1);
        private bool _lastMounted;
        private MountTravelMode _lastMode = MountTravelMode.GroundHover;
        private string _lastEquippedId = string.Empty;
        private float _lastSpeed = -1f;
        private float _lastCanvasWidth = -1f;
        private float _lastCanvasHeight = -1f;
        private bool _lastScrollNeeded;
        private bool _lastCombatBlocked;
        private int _lastCombatLockWholeSec = -1;

        private Texture2D _toggleIconTex;
        private Texture2D _modeIconTex;
        private Texture2D _combatLockIconTex;
        private Sprite _toggleIconSprite;
        private Sprite _modeIconSprite;
        private Sprite _wingTraitSprite;
        private Sprite _trailTraitSprite;
        private readonly Dictionary<string, Texture2D> _iconCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly List<Sprite> _createdSprites = new List<Sprite>();
        private readonly Dictionary<string, bool> _wingedCache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        private Sprite _pillNeutralSprite;
        private Sprite _pillGroundSprite;
        private Sprite _pillFlightSprite;
        private Sprite _btnNeutralSprite;
        private Sprite _btnGroundSprite;
        private Sprite _btnFlightSprite;
        private Sprite _btnCombatLockedSprite;
        private Sprite _cardNeutralSprite;
        private Sprite _cardGroundEquippedSprite;
        private Sprite _cardFlightEquippedSprite;
        private Sprite _wellGroundSprite;
        private Sprite _wellFlightSprite;
        private Sprite _badgeGroundSprite;
        private Sprite _badgeFlightSprite;
        private Sprite _traitWingedBadgeSprite;
        private Sprite _traitTrailBadgeSprite;
        private Sprite _popoverBgSprite;
        private Sprite _equipReadyGroundSprite;
        private Sprite _equipReadyFlightSprite;
        private Sprite _equipActiveGoldSprite;
        private Sprite _equipActiveCyanSprite;
        private Sprite _partyChipIdleSprite;
        private Sprite _partyChipActiveSprite;
        private Sprite _scrollTrackSprite;
        private Sprite _scrollHandleSprite;

        private Canvas _canvas;
        private GraphicRaycaster _raycaster;
        private RectTransform _canvasRect;
        private GameObject _pillGo;
        private Image _pillBg;
        private Image _pillBottomAccent;

        private Button _mountBtn;
        private Image _mountBtnBg;
        private RawImage _mountBtnIcon;
        private Text _mountBtnKeyText;
        private Text _mountBtnActionText;

        private Button _modeBtn;
        private Image _modeBtnBg;
        private RawImage _modeBtnIcon;
        private Text _modeBtnTopText;
        private Text _modeBtnSpeedText;

        private Button _pickerBtn;
        private Image _pickerBtnBg;
        private Text _pickerBtnLabel;

        private GameObject _popoverGo;
        private RectTransform _popoverRect;
        private CanvasGroup _popoverGroup;
        private Text _popoverTitleText;
        private Text _popoverCountText;
        private Button _popoverCloseBtn;
        private string _selectedCharacterUnitId = string.Empty;
        private string _lastPartyRosterSignature = string.Empty;
        private GameObject _partySelectorGo;
        private RectTransform _partySelectorRect;
        private readonly List<PartyChipRefs> _partyChipRefs = new List<PartyChipRefs>(MaxPartySelectorChips);
        private ScrollRect _scrollRect;
        private RectTransform _scrollRectTransform;
        private RectTransform _viewportRect;
        private RectTransform _contentRect;
        private GameObject _scrollbarGo;
        private GameObject _footerHintGo;
        private Text _footerHintText;
        private readonly List<MountCardRefs> _cardRefs = new List<MountCardRefs>();

        private sealed class PartyChipRefs
        {
            public string UnitId;
            public int SquadIndex;
            public Button Btn;
            public Image Bg;
            public Text Label;
        }

        private sealed class MountCardRefs
        {
            public MountDefinition Def;
            public Image CardBg;
            public Image SpecialtyBar;
            public Image IconWellBg;
            public Image IconImg;
            public Text NameText;
            public Image BadgeBg;
            public Text BadgeText;
            public Image TraitBg;
            public Image TraitIcon;
            public Text TraitText;
            public Text RoleText;
            public Text GroundSpeedText;
            public Text FlightSpeedText;
            public Button EquipBtn;
            public Image EquipBtnBg;
            public Text EquipBtnText;
        }

        private sealed class RightClickTrigger : MonoBehaviour, IPointerClickHandler
        {
            public Action OnRightClick;

            public void OnPointerClick(PointerEventData eventData)
            {
                if (eventData != null && eventData.button == PointerEventData.InputButton.Right)
                {
                    OnRightClick?.Invoke();
                }
            }
        }

        /// <summary>
        /// Ensures a scene-owned <see cref="MountHudOverlay"/> is attached to <paramref name="rig"/>.
        /// Returns null only if <paramref name="rig"/> is null.
        /// </summary>
        public static MountHudOverlay EnsureOn(HeroMountRigController rig, GameSession session, string sceneName)
        {
            if (rig == null)
            {
                return null;
            }

            MountHudOverlay overlay;
            if (!rig.gameObject.TryGetComponent(out overlay))
            {
                overlay = rig.gameObject.AddComponent<MountHudOverlay>();
            }

            string resolvedScene = !string.IsNullOrEmpty(sceneName)
                ? sceneName
                : SceneManager.GetActiveScene().name;

            overlay.Bind(rig, session, resolvedScene);
            return overlay;
        }

        private void Bind(HeroMountRigController rig, GameSession session, string sceneName)
        {
            _rig = rig;
            _sceneName = sceneName ?? string.Empty;
            _isSceneAllowed = MountCatalog.IsMountAllowedInScene(_sceneName);

            if (!ReferenceEquals(_session, session))
            {
                UnsubscribeSession();
                _session = session;
                if (_session != null)
                {
                    _session.OnStateChanged += HandleSessionStateChanged;
                }
            }

            EnsureUi();
            SyncOverlayVisibility(out bool show);
            if (!show)
            {
                return;
            }

            RefreshVisuals();
        }

        private void OnDestroy()
        {
            UnsubscribeSession();
            for (int i = 0; i < _createdSprites.Count; i++)
            {
                if (_createdSprites[i] != null)
                {
                    Destroy(_createdSprites[i]);
                }
            }
            _createdSprites.Clear();
            _spriteCache.Clear();
        }

        private void UnsubscribeSession()
        {
            if (_session != null)
            {
                _session.OnStateChanged -= HandleSessionStateChanged;
            }
        }

        private void HandleSessionStateChanged()
        {
            if (this == null || _canvas == null)
            {
                return;
            }

            RefreshVisuals();
        }

        private bool ShouldDisplayOverlay() =>
            _isSceneAllowed && !MenuOpenState.IsAnyFullMenuOpen && !UIInputBlocker.IsSoftMenuOpen;

        private bool SyncOverlayVisibility(out bool show)
        {
            show = ShouldDisplayOverlay();
            bool wasVisible = _canvas != null && _canvas.enabled;
            if (_canvas != null && _canvas.enabled != show)
            {
                _canvas.enabled = show;
            }
            if (_raycaster != null && _raycaster.enabled != show)
            {
                _raycaster.enabled = show;
            }
            if (!show && (_isPopoverOpen || (_popoverGo != null && _popoverGo.activeSelf)))
            {
                SetPopoverOpen(false, instant: true);
            }
            return show && !wasVisible;
        }

        private void Update()
        {
            if (_canvas == null)
            {
                return;
            }

            bool becameVisible = SyncOverlayVisibility(out bool show);
            if (!show)
            {
                return;
            }

            if (becameVisible)
            {
                RefreshVisuals();
                return;
            }

            if (_isPopoverOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SetPopoverOpen(false, instant: false);
            }

            if (_canvasRect != null
                && (Mathf.Abs(_canvasRect.rect.width - _lastCanvasWidth) > 1f
                    || Mathf.Abs(_canvasRect.rect.height - _lastCanvasHeight) > 1f))
            {
                UpdatePopoverLayout();
            }

            UpdatePopoverFade();

            GameLanguage currentLang = LocalizationCatalog.ActiveLanguage;
            bool mounted = ResolveIsMounted();
            MountTravelMode mode = ResolveTravelMode();
            string partySig = BuildPartyRosterSignature();
            string equippedId = ResolveEquippedMountId();
            float speed = ResolveDisplaySpeed(mounted, mode, equippedId);
            bool combatBlocked = ResolveIsCombatBlocked(mounted);
            int combatLockWholeSec = ResolveCombatLockWholeSeconds(combatBlocked);

            if (currentLang != _lastLanguage
                || mounted != _lastMounted
                || mode != _lastMode
                || combatBlocked != _lastCombatBlocked
                || combatLockWholeSec != _lastCombatLockWholeSec
                || !string.Equals(partySig, _lastPartyRosterSignature, StringComparison.Ordinal)
                || !string.Equals(equippedId, _lastEquippedId, StringComparison.Ordinal)
                || Mathf.Abs(speed - _lastSpeed) > 0.05f
                || _cardRefs.Count != MountCatalog.All.Count)
            {
                RefreshVisuals();
            }
        }

        private void LateUpdate()
        {
            if (_canvas == null)
            {
                return;
            }

            bool becameVisible = SyncOverlayVisibility(out _);
            if (becameVisible)
            {
                RefreshVisuals();
            }
        }

        /// <summary>
        /// Refreshes all icons, colors, speeds, and localized strings across all 7 languages.
        /// </summary>
        public void RefreshVisuals()
        {
            EnsureUi();
            if (_canvas == null)
            {
                return;
            }

            _isSceneAllowed = MountCatalog.IsMountAllowedInScene(_sceneName);
            SyncOverlayVisibility(out bool show);
            if (!show)
            {
                return;
            }

            EnsureTexturesLoaded();

            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            bool mounted = ResolveIsMounted();
            MountTravelMode mode = ResolveTravelMode();
            bool isFlight = mounted && mode == MountTravelMode.Flight;
            Font bodyFont = ResolveFontForLanguage(lang);
            EnsurePartySelectorRow(bodyFont);
            string equippedId = ResolveEquippedMountId();
            float speed = ResolveDisplaySpeed(mounted, mode, equippedId);
            bool combatBlocked = ResolveIsCombatBlocked(mounted);
            int combatLockWholeSec = ResolveCombatLockWholeSeconds(combatBlocked);

            _lastLanguage = lang;
            _lastMounted = mounted;
            _lastMode = mode;
            _lastEquippedId = equippedId;
            _lastSpeed = speed;
            _lastCombatBlocked = combatBlocked;
            _lastCombatLockWholeSec = combatLockWholeSec;

            UpdatePartyChipVisuals(bodyFont);
            EnsureCardsMatchCatalog(bodyFont);
            UpdatePopoverLayout();

            if (_pillBg != null)
            {
                if (!mounted) _pillBg.sprite = _pillNeutralSprite;
                else _pillBg.sprite = isFlight ? _pillFlightSprite : _pillGroundSprite;
            }

            if (_pillBottomAccent != null)
            {
                if (combatBlocked)
                    _pillBottomAccent.color = new Color(CombatLockAccent.r, CombatLockAccent.g, CombatLockAccent.b, 0.78f);
                else if (!mounted)
                    _pillBottomAccent.color = new Color(0.32f, 0.32f, 0.32f, 0.50f);
                else
                    _pillBottomAccent.color = isFlight
                        ? new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.90f)
                        : new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.90f);
            }

            // [F7] Mount / Dismount button (remains interactive when combat-locked so click triggers Blocked SFX + toast)
            if (_mountBtn != null)
            {
                _mountBtn.interactable = true;
            }
            if (_mountBtnBg != null)
            {
                if (combatBlocked) _mountBtnBg.sprite = _btnCombatLockedSprite;
                else if (!mounted) _mountBtnBg.sprite = _btnNeutralSprite;
                else _mountBtnBg.sprite = isFlight ? _btnFlightSprite : _btnGroundSprite;
                _mountBtnBg.color = Color.white;
            }
            if (_mountBtnIcon != null)
            {
                if (combatBlocked)
                {
                    Texture2D lockTex = _combatLockIconTex != null ? _combatLockIconTex : _toggleIconTex;
                    _mountBtnIcon.texture = lockTex;
                    _mountBtnIcon.enabled = lockTex != null;
                    _mountBtnIcon.color = _combatLockIconTex != null ? TextCrimsonSoft : CombatLockAccent;
                }
                else
                {
                    _mountBtnIcon.texture = _toggleIconTex;
                    _mountBtnIcon.enabled = _toggleIconTex != null;
                    if (!mounted) _mountBtnIcon.color = IconDimTint;
                    else _mountBtnIcon.color = isFlight ? TextCyanSoft : TextGoldSoft;
                }
            }
            if (_mountBtnKeyText != null)
            {
                _mountBtnKeyText.font = bodyFont;
                _mountBtnKeyText.text = "[F7]";
                if (combatBlocked) _mountBtnKeyText.color = CombatLockAccent;
                else _mountBtnKeyText.color = mounted ? (isFlight ? CyanAccent : GoldAccent) : TextMuted;
            }
            if (_mountBtnActionText != null)
            {
                _mountBtnActionText.font = bodyFont;
                if (combatBlocked)
                {
                    string combatLabel = MountLocalization.Get(lang, "mount.hud.combat_locked", "COMBATE", "COMBAT");
                    _mountBtnActionText.text = combatLockWholeSec > 0
                        ? string.Concat(combatLabel, " ", combatLockWholeSec.ToString(), "s")
                        : combatLabel;
                    _mountBtnActionText.color = TextCrimsonSoft;
                }
                else
                {
                    _mountBtnActionText.text = mounted
                        ? MountLocalization.Get(lang, "mount.hud.dismount", "Desmontar", "Dismount")
                        : MountLocalization.Get(lang, "mount.hud.mount", "Montar", "Mount");
                    _mountBtnActionText.color = mounted ? TextBright : TextBody;
                }
            }

            // [F8] Ground / Flight mode button
            if (_modeBtnBg != null)
            {
                if (!mounted) _modeBtnBg.sprite = _btnNeutralSprite;
                else _modeBtnBg.sprite = isFlight ? _btnFlightSprite : _btnGroundSprite;
            }
            if (_modeBtnIcon != null)
            {
                _modeBtnIcon.texture = _modeIconTex;
                _modeBtnIcon.enabled = _modeIconTex != null;
                if (!mounted) _modeBtnIcon.color = new Color(0.68f, 0.68f, 0.68f, 0.68f);
                else _modeBtnIcon.color = isFlight ? new Color(0.84f, 0.98f, 1.00f, 1.0f) : TextGoldSoft;
            }
            if (_modeBtnTopText != null)
            {
                _modeBtnTopText.font = bodyFont;
                string modeLabel = mode == MountTravelMode.Flight
                    ? MountLocalization.Get(lang, "mount.hud.flight", "Voo", "Flight")
                    : MountLocalization.Get(lang, "mount.hud.ground", "Terra", "Ground");
                _modeBtnTopText.text = "[F8] " + modeLabel;
                if (!mounted) _modeBtnTopText.color = TextMuted;
                else _modeBtnTopText.color = isFlight ? CyanAccent : GoldAccent;
            }
            if (_modeBtnSpeedText != null)
            {
                _modeBtnSpeedText.font = bodyFont;
                _modeBtnSpeedText.text = MountLocalization.FormatLang(
                    lang, "mount.hud.speed_fmt", "{0:0} m/s", "{0:0} m/s", speed);
                if (!mounted) _modeBtnSpeedText.color = new Color(0.82f, 0.82f, 0.82f, 0.88f);
                else _modeBtnSpeedText.color = isFlight ? TextCyanSoft : TextGoldSoft;
            }

            // Picker toggle button
            if (_pickerBtnBg != null)
            {
                _pickerBtnBg.sprite = _isPopoverOpen ? _btnFlightSprite : _btnNeutralSprite;
            }
            if (_pickerBtnLabel != null)
            {
                _pickerBtnLabel.font = bodyFont;
                _pickerBtnLabel.text = _isPopoverOpen ? "X" : "...";
                _pickerBtnLabel.color = _isPopoverOpen ? CyanAccent : TextBody;
            }

            // Popover header & scroll footer
            int totalCount = MountCatalog.All.Count;
            if (_popoverTitleText != null)
            {
                _popoverTitleText.font = bodyFont;
                _popoverTitleText.text = MountLocalization.Get(lang, "mount.hud.select_title", "Montarias ANU", "ANU Mounts");
            }
            if (_popoverCountText != null)
            {
                _popoverCountText.font = bodyFont;
                _popoverCountText.text = totalCount.ToString();
            }
            if (_footerHintText != null)
            {
                _footerHintText.font = bodyFont;
                _footerHintText.text = MountLocalization.FormatLang(
                    lang,
                    "mount.hud.scroll_hint_fmt",
                    "Role para ver todas ({0})",
                    "Scroll to view all ({0})",
                    totalCount);
            }

            string groundStatLabel = MountLocalization.Get(lang, "mount.hud.ground_stat", "Vel. Terra", "Ground Speed");
            string airStatLabel = MountLocalization.Get(lang, "mount.hud.air_stat", "Vel. Ar", "Flight Speed");
            string tagGround = MountLocalization.Get(lang, "mount.tag.ground_spec", "TERRA", "GROUND");
            string tagAir = MountLocalization.Get(lang, "mount.tag.air_spec", "AR", "AIR");
            string tagWinged = MountLocalization.Get(lang, "mount.tag.winged", "ALADA", "WINGED");
            string tagMagicTrail = MountLocalization.Get(lang, "mount.tag.magic_trail", "TRILHA MAGICA", "MAGIC TRAIL");
            string equipLabel = MountLocalization.Get(lang, "mount.hud.equip", "Equipar", "Equip");
            string equippedLabel = MountLocalization.Get(lang, "mount.hud.equipped", "Equipada", "Equipped");

            for (int i = 0; i < _cardRefs.Count; i++)
            {
                MountCardRefs card = _cardRefs[i];
                MountDefinition def = card.Def;
                bool isEquipped = string.Equals(def.Id, equippedId, StringComparison.OrdinalIgnoreCase);
                bool isWinged = ResolveIsWingedMount(def);

                if (card.CardBg != null)
                {
                    if (!isEquipped) card.CardBg.sprite = _cardNeutralSprite;
                    else card.CardBg.sprite = def.IsAirSpecialist ? _cardFlightEquippedSprite : _cardGroundEquippedSprite;
                }

                if (card.SpecialtyBar != null)
                {
                    Color accent = def.IsAirSpecialist ? CyanAccent : GoldAccent;
                    card.SpecialtyBar.color = new Color(accent.r, accent.g, accent.b, isEquipped ? 0.96f : 0.40f);
                }

                bool isFallbackIcon;
                Sprite iconSprite = ResolveMountCardSprite(def, out isFallbackIcon);
                if (card.IconImg != null)
                {
                    card.IconImg.sprite = iconSprite;
                    card.IconImg.enabled = iconSprite != null;
                    card.IconImg.color = isFallbackIcon
                        ? (def.IsAirSpecialist ? new Color(0.92f, 0.98f, 1.00f, 0.95f) : new Color(1.00f, 0.96f, 0.88f, 0.95f))
                        : Color.white;
                }
                if (card.IconWellBg != null)
                {
                    card.IconWellBg.sprite = def.IsAirSpecialist ? _wellFlightSprite : _wellGroundSprite;
                }

                if (card.NameText != null)
                {
                    card.NameText.font = bodyFont;
                    card.NameText.text = MountLocalization.Get(lang, def.NameKey, def.FallbackNamePt, def.FallbackNameEn);
                    card.NameText.color = isEquipped
                        ? (def.IsAirSpecialist ? TextCyanSoft : TextGoldSoft)
                        : TextBright;
                }

                if (card.BadgeBg != null)
                {
                    card.BadgeBg.sprite = def.IsAirSpecialist ? _badgeFlightSprite : _badgeGroundSprite;
                }
                if (card.BadgeText != null)
                {
                    card.BadgeText.font = bodyFont;
                    card.BadgeText.text = def.IsAirSpecialist ? tagAir : tagGround;
                    card.BadgeText.color = def.IsAirSpecialist ? CyanAccent : GoldAccent;
                }

                if (card.TraitBg != null)
                {
                    card.TraitBg.sprite = isWinged ? _traitWingedBadgeSprite : _traitTrailBadgeSprite;
                }
                if (card.TraitIcon != null)
                {
                    Sprite traitSprite = isWinged ? _wingTraitSprite : _trailTraitSprite;
                    card.TraitIcon.sprite = traitSprite;
                    card.TraitIcon.enabled = traitSprite != null;
                    card.TraitIcon.color = isWinged ? TextCyanSoft : TextGoldSoft;
                }
                if (card.TraitText != null)
                {
                    card.TraitText.font = bodyFont;
                    card.TraitText.text = isWinged ? tagWinged : tagMagicTrail;
                    card.TraitText.color = isWinged ? TextCyanSoft : TextGoldSoft;
                }

                if (card.RoleText != null)
                {
                    card.RoleText.font = bodyFont;
                    card.RoleText.text = MountLocalization.Get(
                        lang,
                        def.RoleKey,
                        def.Archetype == MountArchetype.HoverVehicle ? "Veiculo Antigravidade" : "Criatura BioTech ANU",
                        def.Archetype == MountArchetype.HoverVehicle ? "Anti-Gravity Vehicle" : "ANU BioTech Creature");
                }

                string gSpeedStr = MountLocalization.FormatLang(
                    lang, "mount.hud.speed_fmt", "{0:0} m/s", "{0:0} m/s", def.GroundSpeedMetersPerSec);
                string fSpeedStr = MountLocalization.FormatLang(
                    lang, "mount.hud.speed_fmt", "{0:0} m/s", "{0:0} m/s", def.FlightSpeedMetersPerSec);

                if (card.GroundSpeedText != null)
                {
                    card.GroundSpeedText.font = bodyFont;
                    card.GroundSpeedText.text = groundStatLabel + ": " + gSpeedStr;
                    card.GroundSpeedText.color = def.IsAirSpecialist ? TextMuted : GoldAccent;
                }
                if (card.FlightSpeedText != null)
                {
                    card.FlightSpeedText.font = bodyFont;
                    card.FlightSpeedText.text = airStatLabel + ": " + fSpeedStr;
                    card.FlightSpeedText.color = def.IsAirSpecialist ? CyanAccent : TextMuted;
                }

                if (card.EquipBtnBg != null)
                {
                    if (!isEquipped)
                        card.EquipBtnBg.sprite = def.IsAirSpecialist ? _equipReadyFlightSprite : _equipReadyGroundSprite;
                    else
                        card.EquipBtnBg.sprite = def.IsAirSpecialist ? _equipActiveCyanSprite : _equipActiveGoldSprite;
                }
                if (card.EquipBtnText != null)
                {
                    card.EquipBtnText.font = bodyFont;
                    card.EquipBtnText.text = isEquipped ? equippedLabel : equipLabel;
                    card.EquipBtnText.color = isEquipped ? TextOnAccentDark : TextBright;
                }
            }
        }

        private bool ResolveIsMounted()
        {
            if (_rig != null) return _rig.IsMounted;
            return _session != null && _session.IsMounted;
        }

        private bool ResolveIsCombatBlocked(bool mounted)
        {
            return !mounted && _session != null && _session.IsMountBlockedByCombat;
        }

        private int ResolveCombatLockWholeSeconds(bool combatBlocked)
        {
            if (!combatBlocked || _session == null)
            {
                return 0;
            }

            float remaining = _session.MountCombatLockRemainingSeconds;
            if (float.IsNaN(remaining) || float.IsInfinity(remaining) || remaining <= 0f)
            {
                return 0;
            }

            return Mathf.CeilToInt(remaining);
        }

        private MountTravelMode ResolveTravelMode()
        {
            if (_rig != null) return _rig.ActiveMode;
            return _session != null ? _session.ActiveMountMode : MountTravelMode.GroundHover;
        }

        private CombatUnitState ResolveSelectedUnit(out int squadIndex)
        {
            squadIndex = 0;
            if (_session == null || _session.PlayerSquad == null || _session.PlayerSquad.Count == 0)
            {
                return null;
            }

            List<CombatUnitState> squad = _session.PlayerSquad;
            int maxCount = Mathf.Min(squad.Count, MaxPartySelectorChips);
            if (!string.IsNullOrWhiteSpace(_selectedCharacterUnitId))
            {
                string targetId = _selectedCharacterUnitId.Trim();
                for (int i = 0; i < maxCount; i++)
                {
                    CombatUnitState unit = squad[i];
                    if (unit != null
                        && !string.IsNullOrWhiteSpace(unit.UnitId)
                        && string.Equals(unit.UnitId.Trim(), targetId, StringComparison.OrdinalIgnoreCase))
                    {
                        squadIndex = i;
                        return unit;
                    }
                }
            }

            for (int i = 0; i < maxCount; i++)
            {
                if (squad[i] != null)
                {
                    squadIndex = i;
                    return squad[i];
                }
            }

            return null;
        }

        private string BuildPartyRosterSignature()
        {
            if (_session == null || _session.PlayerSquad == null || _session.PlayerSquad.Count == 0)
            {
                return string.Empty;
            }

            List<CombatUnitState> squad = _session.PlayerSquad;
            int maxCount = Mathf.Min(squad.Count, MaxPartySelectorChips);
            var sb = new System.Text.StringBuilder(96);
            sb.Append(maxCount).Append('|');
            for (int i = 0; i < maxCount; i++)
            {
                CombatUnitState unit = squad[i];
                if (unit == null)
                {
                    continue;
                }
                sb.Append(i)
                    .Append(':')
                    .Append(unit.UnitId ?? string.Empty)
                    .Append(':')
                    .Append(FormatShortPartyMemberName(unit, i))
                    .Append('|');
            }
            return sb.ToString();
        }

        private static string FormatShortPartyMemberName(CombatUnitState unit, int squadIndex)
        {
            string raw = unit != null ? unit.Name : null;
            if (string.IsNullOrWhiteSpace(raw))
            {
                raw = (unit != null && !string.IsNullOrWhiteSpace(unit.UnitId))
                    ? unit.UnitId
                    : ("P" + (squadIndex + 1).ToString());
            }

            string clean = raw.Trim();
            if (string.Equals(clean, "Koor", StringComparison.OrdinalIgnoreCase))
            {
                clean = "Korr";
            }
            else if (clean.Contains("Valerius Koor"))
            {
                clean = clean.Replace("Valerius Koor", "Valerius Korr");
            }

            if (clean.Length > 10)
            {
                int spaceIdx = clean.IndexOf(' ');
                if (spaceIdx > 0)
                {
                    clean = clean.Substring(0, spaceIdx);
                }
            }

            return clean;
        }

        private string ResolveEquippedMountId()
        {
            if (_session != null)
            {
                CombatUnitState selectedUnit = ResolveSelectedUnit(out int squadIndex);
                return PartyMountAssignmentRules.ResolveMountIdForUnit(
                    _session.Inventory,
                    selectedUnit != null ? selectedUnit.UnitId : null,
                    squadIndex,
                    _session.EquippedMountId);
            }
            return MountCatalog.DefaultStarterMountId;
        }

        private float ResolveDisplaySpeed(bool mounted, MountTravelMode mode, string equippedId)
        {
            if (mounted && _rig != null && _rig.CurrentSpeedMetersPerSec > 0.01f)
            {
                return _rig.CurrentSpeedMetersPerSec;
            }
            if (mounted && _session != null && _session.ActiveMountSpeedMetersPerSec > 0.01f)
            {
                return _session.ActiveMountSpeedMetersPerSec;
            }

            MountDefinition def = MountCatalog.GetOrDefault(equippedId);
            return MountCatalog.ResolveSpeedMetersPerSec(def, mode);
        }

        private void EnsureUi()
        {
            if (_canvas != null)
            {
                return;
            }

            EnsureSpritesCreated();
            EnsureTexturesLoaded();

            var canvasGo = new GameObject("PD_MountHudCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = CanvasSortingOrder;
            _canvasRect = (RectTransform)canvasGo.transform;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _raycaster = canvasGo.AddComponent<GraphicRaycaster>();

            BuildCompactPill(canvasGo.transform);
            BuildPickerPopover(canvasGo.transform);
            SetPopoverOpen(false, instant: true);
        }

        private void EnsureSpritesCreated()
        {
            if (_pillNeutralSprite != null)
            {
                return;
            }

            _pillNeutralSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_pill_neutral", 64, 10f, 4f, 1.25f,
                ObsidianFillTop, ObsidianFillBottom,
                MutedRim, new Color(0.24f, 0.24f, 0.24f, 0.14f), new Color(0f, 0f, 0f, 0f));

            _pillGroundSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_pill_ground", 64, 10f, 4f, 1.35f,
                ObsidianFillTop, ObsidianFillBottom,
                GoldAccent, new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.24f),
                new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.12f));

            _pillFlightSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_pill_flight", 64, 10f, 4f, 1.35f,
                ObsidianFillTop, ObsidianFillBottom,
                CyanAccent, new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.24f),
                new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.12f));

            _btnNeutralSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_btn_neutral", 48, 7f, 0f, 1.0f,
                ButtonIdleFillTop, ButtonIdleFillBottom,
                new Color(0.32f, 0.32f, 0.32f, 0.68f), new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _btnGroundSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_btn_ground", 48, 7f, 0f, 1.15f,
                GoldTintTop, GoldTintBottom,
                GoldAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _btnFlightSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_btn_flight", 48, 7f, 0f, 1.15f,
                FlightTintTop, FlightTintBottom,
                CyanAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _btnCombatLockedSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_btn_combat_locked", 48, 7f, 0f, 1.25f,
                CombatLockTintTop, CombatLockTintBottom,
                CombatLockAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _cardNeutralSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_card_neutral", 48, 8f, 0f, 1.0f,
                ObsidianCardTop, ObsidianCardBottom,
                new Color(0.24f, 0.24f, 0.24f, 0.68f), new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _cardGroundEquippedSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_card_ground_eq", 48, 8f, 0f, 1.35f,
                ObsidianCardEquippedTop, ObsidianCardEquippedBottom,
                GoldAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _cardFlightEquippedSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_card_flight_eq", 48, 8f, 0f, 1.35f,
                ObsidianCardEquippedTop, ObsidianCardEquippedBottom,
                CyanAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _wellGroundSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_well_ground", 32, 6f, 0f, 1.0f,
                ObsidianWellTop, ObsidianWellBottom,
                new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.72f),
                new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _wellFlightSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_well_flight", 32, 6f, 0f, 1.0f,
                ObsidianWellTop, ObsidianWellBottom,
                new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.72f),
                new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _badgeGroundSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_badge_ground", 32, 5f, 0f, 1.0f,
                ObsidianBadgeFill, ObsidianWellBottom,
                GoldAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _badgeFlightSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_badge_flight", 32, 5f, 0f, 1.0f,
                ObsidianBadgeFill, ObsidianWellBottom,
                CyanAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _traitWingedBadgeSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_trait_winged", 32, 5f, 0f, 1.0f,
                ObsidianBadgeFill, ObsidianWellBottom,
                new Color(0.72f, 0.90f, 0.98f, 0.85f), new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _traitTrailBadgeSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_trait_trail", 32, 5f, 0f, 1.0f,
                ObsidianBadgeFill, ObsidianWellBottom,
                new Color(0.86f, 0.68f, 0.34f, 0.85f), new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _popoverBgSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_popover_bg", 64, 12f, 5f, 1.35f,
                ObsidianFillTop, ObsidianFillBottom,
                new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.72f),
                new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.14f),
                new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.12f));

            _equipReadyGroundSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_equip_ready_ground", 32, 6f, 0f, 1.1f,
                ButtonIdleFillTop, ButtonIdleFillBottom,
                new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.72f),
                new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _equipReadyFlightSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_equip_ready_flight", 32, 6f, 0f, 1.1f,
                ButtonIdleFillTop, ButtonIdleFillBottom,
                new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.72f),
                new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _equipActiveGoldSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_equip_gold", 32, 6f, 0f, 1.0f,
                new Color(1.00f, 0.87f, 0.46f, 0.98f), new Color(0.84f, 0.63f, 0.20f, 0.98f),
                new Color(1.00f, 0.94f, 0.72f, 0.95f),
                new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _equipActiveCyanSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_equip_cyan", 32, 6f, 0f, 1.0f,
                new Color(0.36f, 0.91f, 1.00f, 0.98f), new Color(0.14f, 0.66f, 0.86f, 0.98f),
                new Color(0.80f, 0.98f, 1.00f, 0.95f),
                new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _partyChipIdleSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_party_chip_idle", 24, 6f, 0f, 1.0f,
                ObsidianCardTop, ObsidianCardBottom,
                new Color(0.28f, 0.28f, 0.28f, 0.78f),
                new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _partyChipActiveSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_party_chip_active", 24, 6f, 0f, 1.2f,
                GoldTintTop, GoldTintBottom,
                GoldAccent,
                new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _scrollTrackSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_scroll_track", 16, 3f, 0f, 0f,
                ScrollbarTrackColor, ScrollbarTrackColor,
                new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _scrollHandleSprite = HudRightRailStyle.Rounded(
                "mount_hud_v2_scroll_handle", 16, 3f, 0f, 0.8f,
                ScrollbarHandleTop, ScrollbarHandleBottom,
                ScrollbarHandleRim, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));
        }

        private void EnsureTexturesLoaded()
        {
            if (_toggleIconTex == null)
            {
                _toggleIconTex = LoadCachedTexture(IconMountToggleResource);
            }
            if (_modeIconTex == null)
            {
                _modeIconTex = LoadCachedTexture(IconMountModeResource);
            }
            if (_combatLockIconTex == null)
            {
                _combatLockIconTex = LoadCachedTexture(IconCombatLockResource);
            }
            if (_toggleIconSprite == null)
            {
                _toggleIconSprite = LoadCachedSprite(IconMountToggleResource);
            }
            if (_modeIconSprite == null)
            {
                _modeIconSprite = LoadCachedSprite(IconMountModeResource);
            }
            if (_wingTraitSprite == null)
            {
                _wingTraitSprite = LoadCachedSprite(IconWingTraitPrimaryResource) ?? _modeIconSprite;
            }
            if (_trailTraitSprite == null)
            {
                _trailTraitSprite = LoadCachedSprite(IconTrailTraitPrimaryResource)
                    ?? LoadCachedSprite(IconTrailTraitFallbackResource)
                    ?? _toggleIconSprite;
            }
        }

        private Texture2D LoadCachedTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
            {
                return null;
            }

            Texture2D cached;
            if (_iconCache.TryGetValue(resourcePath, out cached) && cached != null)
            {
                return cached;
            }

            Texture2D loaded = Resources.Load<Texture2D>(resourcePath);
            _iconCache[resourcePath] = loaded;
            return loaded;
        }

        private Sprite LoadCachedSprite(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
            {
                return null;
            }

            Sprite cached;
            if (_spriteCache.TryGetValue(resourcePath, out cached) && cached != null)
            {
                return cached;
            }

            Sprite loaded = Resources.Load<Sprite>(resourcePath);
            if (loaded == null)
            {
                Texture2D tex = LoadCachedTexture(resourcePath);
                if (tex != null)
                {
                    loaded = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        100f);
                    loaded.name = "PD_MountIcon_" + tex.name;
                    _createdSprites.Add(loaded);
                }
            }

            _spriteCache[resourcePath] = loaded;
            return loaded;
        }

        private Sprite ResolveMountCardSprite(MountDefinition def, out bool isFallback)
        {
            if (def != null && !string.IsNullOrEmpty(def.IconResourcePath))
            {
                Sprite direct = LoadCachedSprite(def.IconResourcePath);
                if (direct != null)
                {
                    isFallback = string.Equals(def.IconResourcePath, IconMountToggleResource, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(def.IconResourcePath, IconMountModeResource, StringComparison.OrdinalIgnoreCase);
                    return direct;
                }
            }

            isFallback = true;
            return (def != null && def.IsAirSpecialist) ? _modeIconSprite : _toggleIconSprite;
        }

        private bool ResolveIsWingedMount(MountDefinition def)
        {
            if (def == null)
            {
                return false;
            }

            string key = def.Id ?? string.Empty;
            bool cached;
            if (key.Length > 0 && _wingedCache.TryGetValue(key, out cached))
            {
                return cached;
            }

            bool result;
            if (MountHasWingsProperty != null && MountHasWingsProperty.PropertyType == typeof(bool))
            {
                try
                {
                    result = (bool)MountHasWingsProperty.GetValue(def, null);
                }
                catch
                {
                    result = InferWingedFromMetadata(def);
                }
            }
            else
            {
                result = InferWingedFromMetadata(def);
            }

            if (key.Length > 0)
            {
                _wingedCache[key] = result;
            }
            return result;
        }

        private static bool InferWingedFromMetadata(MountDefinition def)
        {
            string combined = ((def.Id ?? string.Empty) + " "
                + (def.RoleKey ?? string.Empty) + " "
                + (def.FallbackNameEn ?? string.Empty) + " "
                + (def.FallbackNamePt ?? string.Empty)).ToLowerInvariant();

            if (combined.Contains("wingless") || combined.Contains("sem_asas") || combined.Contains("no_wing"))
            {
                return false;
            }

            if (def.Archetype == MountArchetype.HoverVehicle)
            {
                return combined.Contains("wing") || combined.Contains("alad")
                    || combined.Contains("seraph") || combined.Contains("serafim");
            }

            if (combined.Contains("air_creature") || combined.Contains("wing") || combined.Contains("alad")
                || combined.Contains("draco") || combined.Contains("dragao") || combined.Contains("dragon")
                || combined.Contains("seraph") || combined.Contains("serafim")
                || combined.Contains("gryph") || combined.Contains("grifo")
                || combined.Contains("pegas") || combined.Contains("phoenix") || combined.Contains("fenix")
                || combined.Contains("wyvern") || combined.Contains("valkyr") || combined.Contains("valquir")
                || combined.Contains("raven") || combined.Contains("corvo")
                || combined.Contains("falcon") || combined.Contains("falcao")
                || combined.Contains("eagle") || combined.Contains("aguia")
                || combined.Contains("hawk") || combined.Contains("gaviao")
                || combined.Contains("owl") || combined.Contains("coruja")
                || combined.Contains("moth") || combined.Contains("mariposa")
                || combined.Contains("harpy") || combined.Contains("harpia")
                || combined.Contains("bat") || combined.Contains("morcego")
                || combined.Contains("roc") || combined.Contains("garuda")
                || combined.Contains("angel") || combined.Contains("anjo")
                || combined.Contains("wasp") || combined.Contains("vespa")
                || combined.Contains("butterfl") || combined.Contains("borbolet")
                || combined.Contains("hippogriff") || combined.Contains("hipogrif")
                || combined.Contains("alicorn") || combined.Contains("feather") || combined.Contains("pena"))
            {
                return true;
            }

            return false;
        }

        private void BuildCompactPill(Transform canvasTransform)
        {
            _pillGo = new GameObject("MountHudCompactPill", typeof(RectTransform), typeof(Image));
            _pillGo.transform.SetParent(canvasTransform, false);
            var pillRt = (RectTransform)_pillGo.transform;
            pillRt.anchorMin = new Vector2(1f, 0f);
            pillRt.anchorMax = new Vector2(1f, 0f);
            pillRt.pivot = new Vector2(1f, 0f);
            pillRt.anchoredPosition = new Vector2(-PillRightOffset, PillBottomOffset);
            pillRt.sizeDelta = new Vector2(PillWidth, PillHeight);

            _pillBg = _pillGo.GetComponent<Image>();
            _pillBg.sprite = _pillNeutralSprite;
            _pillBg.type = Image.Type.Sliced;
            _pillBg.color = Color.white;
            _pillBg.raycastTarget = true;

            var pillRightClick = _pillGo.AddComponent<RightClickTrigger>();
            pillRightClick.OnRightClick = TogglePopover;

            // Subtle bottom accent stripe inside pill frame
            var accentGo = new GameObject("BottomAccent", typeof(RectTransform), typeof(Image));
            accentGo.transform.SetParent(_pillGo.transform, false);
            var accentRt = (RectTransform)accentGo.transform;
            accentRt.anchorMin = new Vector2(0f, 0f);
            accentRt.anchorMax = new Vector2(1f, 0f);
            accentRt.pivot = new Vector2(0.5f, 0f);
            accentRt.offsetMin = new Vector2(12f, 2.5f);
            accentRt.offsetMax = new Vector2(-12f, 4.5f);
            _pillBottomAccent = accentGo.GetComponent<Image>();
            _pillBottomAccent.color = MutedRim;
            _pillBottomAccent.raycastTarget = false;

            Font initFont = ResolveFontForLanguage(LocalizationCatalog.ActiveLanguage);

            // [F7] Mount / Dismount button: x=5, w=88, h=42
            _mountBtn = CreatePillButton(_pillGo.transform, "MountToggleBtn", 5f, 88f, _btnNeutralSprite, OnMountButtonClicked, out _mountBtnBg);
            _mountBtnIcon = CreateRawIcon(_mountBtn.transform, "MountToggleIcon", _toggleIconTex, 4f, 0f, 26f, 26f);
            _mountBtnKeyText = CreateLabel(_mountBtn.transform, "MountKeyLabel", "[F7]", initFont, 10, FontStyle.Bold, TextMuted, TextAnchor.MiddleLeft, 7, 10);
            PositionRect(_mountBtnKeyText.rectTransform, 32f, 5f, 53f, 14f, topAnchored: true);
            _mountBtnActionText = CreateLabel(_mountBtn.transform, "MountActionLabel", "Mount", initFont, 10, FontStyle.Bold, TextBody, TextAnchor.MiddleLeft, 6, 10);
            PositionRect(_mountBtnActionText.rectTransform, 32f, 19f, 53f, 18f, topAnchored: true);

            // [F8] Ground / Flight mode button: x=97, w=92, h=42
            _modeBtn = CreatePillButton(_pillGo.transform, "MountModeBtn", 97f, 92f, _btnNeutralSprite, OnModeButtonClicked, out _modeBtnBg);
            _modeBtnIcon = CreateRawIcon(_modeBtn.transform, "MountModeIcon", _modeIconTex, 4f, 0f, 26f, 26f);
            _modeBtnTopText = CreateLabel(_modeBtn.transform, "ModeTopLabel", "[F8]", initFont, 9, FontStyle.Bold, TextMuted, TextAnchor.MiddleLeft, 6, 9);
            PositionRect(_modeBtnTopText.rectTransform, 33f, 5f, 55f, 14f, topAnchored: true);
            _modeBtnSpeedText = CreateLabel(_modeBtn.transform, "ModeSpeedLabel", "24 m/s", initFont, 12, FontStyle.Bold, TextBright, TextAnchor.MiddleLeft, 8, 12);
            PositionRect(_modeBtnSpeedText.rectTransform, 33f, 19f, 55f, 18f, topAnchored: true);

            // Picker button "...": x=193, w=26, h=42
            _pickerBtn = CreatePillButton(_pillGo.transform, "MountPickerToggleBtn", 193f, 26f, _btnNeutralSprite, TogglePopover, out _pickerBtnBg);
            _pickerBtnLabel = CreateLabel(_pickerBtn.transform, "PickerGlyph", "...", initFont, 12, FontStyle.Bold, TextBody, TextAnchor.MiddleCenter, 8, 12);
            Stretch(_pickerBtnLabel.rectTransform, 1f, 0f, 1f, 2f);
        }

        private void BuildPickerPopover(Transform canvasTransform)
        {
            _popoverGo = new GameObject("MountPickerPopover", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            _popoverGo.transform.SetParent(canvasTransform, false);
            _popoverRect = (RectTransform)_popoverGo.transform;
            _popoverRect.anchorMin = new Vector2(1f, 0f);
            _popoverRect.anchorMax = new Vector2(1f, 0f);
            _popoverRect.pivot = new Vector2(1f, 0f);
            _popoverRect.anchoredPosition = new Vector2(-PillRightOffset, PillBottomOffset + PillHeight + PopoverGapAbovePill);
            _popoverRect.sizeDelta = new Vector2(PopoverWidth, PopoverMaxHeight);

            var bg = _popoverGo.GetComponent<Image>();
            bg.sprite = _popoverBgSprite;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
            bg.raycastTarget = true;

            _popoverGroup = _popoverGo.GetComponent<CanvasGroup>();
            _popoverGroup.alpha = 0f;
            _popoverGroup.interactable = false;
            _popoverGroup.blocksRaycasts = false;

            Font initFont = ResolveFontForLanguage(LocalizationCatalog.ActiveLanguage);

            // Header bar (46px)
            _popoverTitleText = CreateLabel(_popoverGo.transform, "PopoverTitle", "ANU Mounts", initFont, 15, FontStyle.Bold, GoldAccent, TextAnchor.MiddleLeft, 11, 15);
            PositionRect(_popoverTitleText.rectTransform, 14f, 9f, 296f, 28f, topAnchored: true);

            // Count chip beside close button (sized for 2-3 digit counts such as 16+)
            var countBgGo = new GameObject("CountBadge", typeof(RectTransform), typeof(Image));
            countBgGo.transform.SetParent(_popoverGo.transform, false);
            var countBgRt = (RectTransform)countBgGo.transform;
            countBgRt.anchorMin = new Vector2(1f, 1f);
            countBgRt.anchorMax = new Vector2(1f, 1f);
            countBgRt.pivot = new Vector2(1f, 1f);
            countBgRt.anchoredPosition = new Vector2(-46f, -12f);
            countBgRt.sizeDelta = new Vector2(36f, 22f);
            var countImg = countBgGo.GetComponent<Image>();
            countImg.sprite = _badgeFlightSprite;
            countImg.type = Image.Type.Sliced;
            countImg.raycastTarget = false;
            _popoverCountText = CreateLabel(countBgGo.transform, "CountText", MountCatalog.All.Count.ToString(), initFont, 10, FontStyle.Bold, CyanAccent, TextAnchor.MiddleCenter, 8, 10);
            Stretch(_popoverCountText.rectTransform, 2f, 0f, 2f, 0f);

            // Close button ("X", pure ASCII)
            var closeGo = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(_popoverGo.transform, false);
            var closeRt = (RectTransform)closeGo.transform;
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-12f, -9f);
            closeRt.sizeDelta = new Vector2(26f, 26f);
            var closeImg = closeGo.GetComponent<Image>();
            closeImg.sprite = _btnNeutralSprite;
            closeImg.type = Image.Type.Sliced;
            _popoverCloseBtn = closeGo.GetComponent<Button>();
            ConfigureButtonTint(_popoverCloseBtn, closeImg);
            _popoverCloseBtn.onClick.AddListener(() => SetPopoverOpen(false, instant: false));
            var closeLbl = CreateLabel(closeGo.transform, "CloseLabel", "X", initFont, 11, FontStyle.Bold, TextBody, TextAnchor.MiddleCenter, 9, 11);
            Stretch(closeLbl.rectTransform, 0f, 0f, 0f, 0f);

            // Hairline divider (y = 45..46)
            var divGo = new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
            divGo.transform.SetParent(_popoverGo.transform, false);
            var divRt = (RectTransform)divGo.transform;
            divRt.anchorMin = new Vector2(0f, 1f);
            divRt.anchorMax = new Vector2(1f, 1f);
            divRt.pivot = new Vector2(0.5f, 1f);
            divRt.offsetMin = new Vector2(12f, -(PopoverHeaderHeight - 1f));
            divRt.offsetMax = new Vector2(-12f, -(PopoverHeaderHeight - 2f));
            var divImg = divGo.GetComponent<Image>();
            divImg.color = SubtleDivider;
            divImg.raycastTarget = false;

            // Compact horizontal party member selector row directly below the header
            _partySelectorGo = new GameObject("PartySelectorRow", typeof(RectTransform));
            _partySelectorGo.transform.SetParent(_popoverGo.transform, false);
            _partySelectorRect = (RectTransform)_partySelectorGo.transform;
            _partySelectorRect.anchorMin = new Vector2(0f, 1f);
            _partySelectorRect.anchorMax = new Vector2(1f, 1f);
            _partySelectorRect.pivot = new Vector2(0.5f, 1f);
            _partySelectorRect.offsetMin = new Vector2(10f, -(PopoverHeaderHeight + PopoverPartyRowHeight));
            _partySelectorRect.offsetMax = new Vector2(-10f, -(PopoverHeaderHeight + 4f));
            _partySelectorGo.SetActive(false);

            // ScrollRect container (transparent raycast surface for wheel input)
            var scrollGo = new GameObject("MountScrollRect", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_popoverGo.transform, false);
            _scrollRectTransform = (RectTransform)scrollGo.transform;
            Stretch(_scrollRectTransform, 8f, 10f, 8f, PopoverHeaderHeight + 4f);
            var scrollHitImg = scrollGo.GetComponent<Image>();
            scrollHitImg.color = new Color(0f, 0f, 0f, 0f);
            scrollHitImg.raycastTarget = true;

            // Viewport with RectMask2D for crisp GPU-clipped scrolling
            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            _viewportRect = (RectTransform)viewportGo.transform;
            Stretch(_viewportRect, 0f, 0f, ScrollbarWidth + ScrollbarGutter, 0f);
            var viewportImg = viewportGo.GetComponent<Image>();
            viewportImg.color = new Color(0f, 0f, 0f, 0f);
            viewportImg.raycastTarget = true;
            var rectMask = viewportGo.GetComponent<RectMask2D>();
            rectMask.softness = new Vector2Int(0, 4);

            // Vertical Content root (explicit card offsets + dynamic total height)
            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewportGo.transform, false);
            _contentRect = (RectTransform)contentGo.transform;
            _contentRect.anchorMin = new Vector2(0f, 1f);
            _contentRect.anchorMax = new Vector2(1f, 1f);
            _contentRect.pivot = new Vector2(0.5f, 1f);
            _contentRect.anchoredPosition = Vector2.zero;
            _contentRect.sizeDelta = Vector2.zero;

            // Sleek vertical obsidian scrollbar
            _scrollbarGo = new GameObject("VerticalScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            _scrollbarGo.transform.SetParent(scrollGo.transform, false);
            var sbRt = (RectTransform)_scrollbarGo.transform;
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-ScrollbarWidth, 2f);
            sbRt.offsetMax = new Vector2(0f, -2f);
            var trackImg = _scrollbarGo.GetComponent<Image>();
            trackImg.sprite = _scrollTrackSprite;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = Color.white;
            trackImg.raycastTarget = true;

            var slidingAreaGo = new GameObject("SlidingArea", typeof(RectTransform));
            slidingAreaGo.transform.SetParent(_scrollbarGo.transform, false);
            var slidingRt = (RectTransform)slidingAreaGo.transform;
            Stretch(slidingRt, 0f, 0f, 0f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(slidingAreaGo.transform, false);
            var handleRt = (RectTransform)handleGo.transform;
            Stretch(handleRt, 0f, 0f, 0f, 0f);
            handleRt.sizeDelta = Vector2.zero;
            var handleImg = handleGo.GetComponent<Image>();
            handleImg.sprite = _scrollHandleSprite;
            handleImg.type = Image.Type.Sliced;
            handleImg.color = Color.white;
            handleImg.raycastTarget = true;

            var scrollbar = _scrollbarGo.GetComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handleRt;
            scrollbar.targetGraphic = handleImg;
            ColorBlock sbColors = scrollbar.colors;
            sbColors.normalColor = Color.white;
            sbColors.highlightedColor = new Color(1.22f, 1.22f, 1.22f, 1f);
            sbColors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            sbColors.selectedColor = Color.white;
            sbColors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            sbColors.fadeDuration = 0.08f;
            scrollbar.colors = sbColors;

            _scrollRect = scrollGo.GetComponent<ScrollRect>();
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Elastic;
            _scrollRect.elasticity = 0.08f;
            _scrollRect.inertia = true;
            _scrollRect.decelerationRate = 0.135f;
            _scrollRect.scrollSensitivity = 36f;
            _scrollRect.viewport = _viewportRect;
            _scrollRect.content = _contentRect;
            _scrollRect.verticalScrollbar = scrollbar;
            _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            // Optional slim footer hint displayed only when list overflows viewport
            _footerHintGo = new GameObject("FooterScrollHint", typeof(RectTransform));
            _footerHintGo.transform.SetParent(_popoverGo.transform, false);
            var footerRt = (RectTransform)_footerHintGo.transform;
            footerRt.anchorMin = new Vector2(0f, 0f);
            footerRt.anchorMax = new Vector2(1f, 0f);
            footerRt.pivot = new Vector2(0.5f, 0f);
            footerRt.offsetMin = new Vector2(14f, 6f);
            footerRt.offsetMax = new Vector2(-14f, 22f);
            _footerHintText = CreateLabel(_footerHintGo.transform, "ScrollHintLabel", string.Empty, initFont, 9, FontStyle.Normal, TextMuted, TextAnchor.MiddleCenter, 7, 9);
            Stretch(_footerHintText.rectTransform, 0f, 0f, 0f, 0f);
            _footerHintGo.SetActive(false);

            EnsurePartySelectorRow(initFont, forceRebuild: true);
            EnsureCardsMatchCatalog(initFont, forceRebuild: true);
            UpdatePopoverLayout();
            _scrollRect.verticalNormalizedPosition = 1f;
        }

        private void EnsurePartySelectorRow(Font font, bool forceRebuild = false)
        {
            if (_partySelectorGo == null || _partySelectorRect == null)
            {
                return;
            }

            string signature = BuildPartyRosterSignature();
            if (!forceRebuild && string.Equals(signature, _lastPartyRosterSignature, StringComparison.Ordinal))
            {
                return;
            }

            _lastPartyRosterSignature = signature;

            for (int i = _partySelectorGo.transform.childCount - 1; i >= 0; i--)
            {
                Destroy(_partySelectorGo.transform.GetChild(i).gameObject);
            }
            _partyChipRefs.Clear();

            if (_session == null || _session.PlayerSquad == null || _session.PlayerSquad.Count == 0)
            {
                _partySelectorGo.SetActive(false);
                return;
            }

            List<CombatUnitState> squad = _session.PlayerSquad;
            int maxCount = Mathf.Min(squad.Count, MaxPartySelectorChips);
            var activeMembers = new List<KeyValuePair<int, CombatUnitState>>(maxCount);
            for (int i = 0; i < maxCount; i++)
            {
                if (squad[i] != null)
                {
                    activeMembers.Add(new KeyValuePair<int, CombatUnitState>(i, squad[i]));
                }
            }

            if (activeMembers.Count == 0)
            {
                _partySelectorGo.SetActive(false);
                return;
            }

            CombatUnitState selected = ResolveSelectedUnit(out _);
            if (selected != null && !string.IsNullOrWhiteSpace(selected.UnitId))
            {
                _selectedCharacterUnitId = selected.UnitId.Trim();
            }

            float countF = activeMembers.Count;
            const float chipGap = 4f;
            float halfGap = chipGap * 0.5f;

            for (int idx = 0; idx < activeMembers.Count; idx++)
            {
                int squadIndex = activeMembers[idx].Key;
                CombatUnitState unit = activeMembers[idx].Value;
                string unitId = !string.IsNullOrWhiteSpace(unit.UnitId) ? unit.UnitId.Trim() : string.Empty;
                string shortName = FormatShortPartyMemberName(unit, squadIndex);

                var chipGo = new GameObject("PartyChip_" + squadIndex.ToString() + "_" + unitId, typeof(RectTransform), typeof(Image), typeof(Button));
                chipGo.transform.SetParent(_partySelectorGo.transform, false);
                var chipRt = (RectTransform)chipGo.transform;
                float minX = idx / countF;
                float maxX = (idx + 1) / countF;
                chipRt.anchorMin = new Vector2(minX, 0f);
                chipRt.anchorMax = new Vector2(maxX, 1f);
                chipRt.pivot = new Vector2(0.5f, 0.5f);
                chipRt.offsetMin = new Vector2(idx == 0 ? 0f : halfGap, 0f);
                chipRt.offsetMax = new Vector2(idx == activeMembers.Count - 1 ? 0f : -halfGap, 0f);

                var bg = chipGo.GetComponent<Image>();
                bg.sprite = _partyChipIdleSprite;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;

                var btn = chipGo.GetComponent<Button>();
                ConfigureButtonTint(btn, bg);

                string capturedId = unitId;
                btn.onClick.AddListener(() =>
                {
                    if (!string.IsNullOrEmpty(capturedId))
                    {
                        _selectedCharacterUnitId = capturedId;
                        RefreshVisuals();
                    }
                });

                Text lbl = CreateLabel(chipGo.transform, "Label", shortName, font, 9, FontStyle.Bold, TextMuted, TextAnchor.MiddleCenter, 7, 9);
                lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
                Stretch(lbl.rectTransform, 3f, 0f, 3f, 0f);

                _partyChipRefs.Add(new PartyChipRefs
                {
                    UnitId = unitId,
                    SquadIndex = squadIndex,
                    Btn = btn,
                    Bg = bg,
                    Label = lbl
                });
            }

            _partySelectorGo.SetActive(true);
            UpdatePartyChipVisuals(font);
        }

        private void UpdatePartyChipVisuals(Font font)
        {
            if (_partyChipRefs.Count == 0)
            {
                return;
            }

            ResolveSelectedUnit(out int selectedSquadIdx);
            for (int i = 0; i < _partyChipRefs.Count; i++)
            {
                PartyChipRefs chip = _partyChipRefs[i];
                bool isSelected = chip.SquadIndex == selectedSquadIdx;
                if (chip.Bg != null)
                {
                    chip.Bg.sprite = isSelected ? _partyChipActiveSprite : _partyChipIdleSprite;
                }
                if (chip.Label != null)
                {
                    chip.Label.font = font;
                    chip.Label.color = isSelected ? GoldAccent : TextMuted;
                }
            }
        }

        private void EnsureCardsMatchCatalog(Font font, bool forceRebuild = false)
        {
            if (_contentRect == null)
            {
                return;
            }

            IReadOnlyList<MountDefinition> allMounts = MountCatalog.All;
            bool matches = !forceRebuild && _cardRefs.Count == allMounts.Count;
            if (matches)
            {
                for (int i = 0; i < allMounts.Count; i++)
                {
                    MountDefinition def = allMounts[i];
                    string expectedId = def != null ? def.Id : string.Empty;
                    if (_cardRefs[i].Def == null || !string.Equals(_cardRefs[i].Def.Id, expectedId, StringComparison.Ordinal))
                    {
                        matches = false;
                        break;
                    }
                }
            }

            if (matches)
            {
                return;
            }

            for (int i = _contentRect.childCount - 1; i >= 0; i--)
            {
                Destroy(_contentRect.GetChild(i).gameObject);
            }
            _cardRefs.Clear();

            float y = PopoverContentPadTop;
            for (int i = 0; i < allMounts.Count; i++)
            {
                MountDefinition def = allMounts[i];
                if (def == null)
                {
                    continue;
                }

                MountCardRefs card = BuildMountCard(_contentRect, def, y, PopoverCardHeight, font);
                _cardRefs.Add(card);
                y += PopoverCardHeight + PopoverCardGap;
            }

            float contentHeight = _cardRefs.Count > 0
                ? (y - PopoverCardGap + PopoverContentPadBottom)
                : (PopoverContentPadTop + PopoverContentPadBottom);

            _contentRect.sizeDelta = new Vector2(0f, contentHeight);
            UpdatePopoverLayout();
            if (_scrollRect != null)
            {
                _scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void UpdatePopoverLayout()
        {
            if (_popoverRect == null || _scrollRectTransform == null || _viewportRect == null || _contentRect == null)
            {
                return;
            }

            float canvasWidth = _canvasRect != null && _canvasRect.rect.width > 1f ? _canvasRect.rect.width : 1920f;
            float canvasHeight = _canvasRect != null && _canvasRect.rect.height > 1f ? _canvasRect.rect.height : 1080f;
            _lastCanvasWidth = canvasWidth;
            _lastCanvasHeight = canvasHeight;

            float bottomOffset = PillBottomOffset + PillHeight + PopoverGapAbovePill;
            float availableHeight = Mathf.Max(PopoverMinHeight, canvasHeight - bottomOffset - PopoverTopSafeMargin);
            float maxHeight = Mathf.Min(PopoverMaxHeight, availableHeight);

            bool showPartyRow = _partySelectorGo != null && _partyChipRefs.Count > 0;
            if (_partySelectorGo != null && _partySelectorGo.activeSelf != showPartyRow)
            {
                _partySelectorGo.SetActive(showPartyRow);
            }

            float partyRowOffset = showPartyRow ? (PopoverPartyRowHeight + 2f) : 0f;
            float chromeTop = PopoverHeaderHeight + 4f + partyRowOffset;

            float contentHeight = _contentRect.sizeDelta.y;
            float chromeWithoutFooter = chromeTop + 10f;
            bool needsScroll = (chromeWithoutFooter + contentHeight) > (maxHeight + 0.5f);
            float targetHeight = needsScroll
                ? maxHeight
                : Mathf.Clamp(chromeWithoutFooter + contentHeight, Mathf.Min(PopoverMinHeight, maxHeight), maxHeight);

            float maxRightWidth = Mathf.Max(280f, canvasWidth - PopoverSideSafeMargin * 2f);
            float targetWidth = Mathf.Min(PopoverWidth, maxRightWidth);
            float maxRightOffset = Mathf.Max(PopoverSideSafeMargin, canvasWidth - targetWidth - PopoverSideSafeMargin);
            float targetRightOffset = Mathf.Clamp(PillRightOffset, PopoverSideSafeMargin, maxRightOffset);

            _popoverRect.anchoredPosition = new Vector2(-targetRightOffset, bottomOffset);
            _popoverRect.sizeDelta = new Vector2(targetWidth, targetHeight);

            float scrollBottom = needsScroll ? (PopoverFooterHeight + 8f) : 10f;
            Stretch(_scrollRectTransform, 8f, scrollBottom, 8f, chromeTop);

            float viewportRightInset = needsScroll ? (ScrollbarWidth + ScrollbarGutter) : 0f;
            Stretch(_viewportRect, 0f, 0f, viewportRightInset, 0f);

            if (_scrollbarGo != null && _scrollbarGo.activeSelf != needsScroll)
            {
                _scrollbarGo.SetActive(needsScroll);
            }
            if (_footerHintGo != null && _footerHintGo.activeSelf != needsScroll)
            {
                _footerHintGo.SetActive(needsScroll);
            }

            _lastScrollNeeded = needsScroll;
        }

        private MountCardRefs BuildMountCard(Transform parent, MountDefinition def, float topY, float height, Font font)
        {
            var cardGo = new GameObject("MountCard_" + def.Id, typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(parent, false);
            var cardRt = (RectTransform)cardGo.transform;
            cardRt.anchorMin = new Vector2(0f, 1f);
            cardRt.anchorMax = new Vector2(1f, 1f);
            cardRt.pivot = new Vector2(0.5f, 1f);
            cardRt.offsetMin = new Vector2(2f, -(topY + height));
            cardRt.offsetMax = new Vector2(-2f, -topY);

            var cardBg = cardGo.GetComponent<Image>();
            cardBg.sprite = _cardNeutralSprite;
            cardBg.type = Image.Type.Sliced;
            cardBg.raycastTarget = true;

            // Left vertical specialty accent strip
            var stripGo = new GameObject("SpecialtyBar", typeof(RectTransform), typeof(Image));
            stripGo.transform.SetParent(cardGo.transform, false);
            var stripRt = (RectTransform)stripGo.transform;
            stripRt.anchorMin = new Vector2(0f, 0f);
            stripRt.anchorMax = new Vector2(0f, 1f);
            stripRt.pivot = new Vector2(0f, 0.5f);
            stripRt.offsetMin = new Vector2(3f, 8f);
            stripRt.offsetMax = new Vector2(6f, -8f);
            var stripImg = stripGo.GetComponent<Image>();
            stripImg.color = def.IsAirSpecialist
                ? new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.42f)
                : new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.42f);
            stripImg.raycastTarget = false;

            // Icon well (52x52 obsidian zero-blue frame)
            var wellGo = new GameObject("IconWell", typeof(RectTransform), typeof(Image));
            wellGo.transform.SetParent(cardGo.transform, false);
            var wellRt = (RectTransform)wellGo.transform;
            wellRt.anchorMin = new Vector2(0f, 0.5f);
            wellRt.anchorMax = new Vector2(0f, 0.5f);
            wellRt.pivot = new Vector2(0f, 0.5f);
            wellRt.anchoredPosition = new Vector2(11f, 0f);
            wellRt.sizeDelta = new Vector2(52f, 52f);
            var wellBg = wellGo.GetComponent<Image>();
            wellBg.sprite = def.IsAirSpecialist ? _wellFlightSprite : _wellGroundSprite;
            wellBg.type = Image.Type.Sliced;
            wellBg.raycastTarget = false;

            bool isFallbackIcon;
            Sprite initialIcon = ResolveMountCardSprite(def, out isFallbackIcon);
            Image iconImg = CreateSpriteImage(wellGo.transform, "Icon", initialIcon, 0f, 0f, 44f, 44f, centered: true);
            iconImg.color = Color.white;

            // Row 1: Full-width Mount Name (avoids collision with badges on long names)
            Text nameText = CreateLabel(cardGo.transform, "Name", def.FallbackNameEn, font, 13, FontStyle.Bold, TextBright, TextAnchor.MiddleLeft, 9, 13);
            StretchTopRow(nameText.rectTransform, 70f, 100f, 7f, 19f);

            // Row 2: Ground/Air specialty badge + Winged vs Magic-Ground-Trail indicator chip
            var badgeGo = new GameObject("SpecialtyBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(cardGo.transform, false);
            var badgeRt = (RectTransform)badgeGo.transform;
            badgeRt.anchorMin = new Vector2(0f, 1f);
            badgeRt.anchorMax = new Vector2(0f, 1f);
            badgeRt.pivot = new Vector2(0f, 1f);
            badgeRt.anchoredPosition = new Vector2(70f, -28f);
            badgeRt.sizeDelta = new Vector2(58f, 17f);
            var badgeBg = badgeGo.GetComponent<Image>();
            badgeBg.sprite = def.IsAirSpecialist ? _badgeFlightSprite : _badgeGroundSprite;
            badgeBg.type = Image.Type.Sliced;
            badgeBg.raycastTarget = false;

            Text badgeText = CreateLabel(badgeGo.transform, "BadgeLabel", def.IsAirSpecialist ? "AIR" : "GROUND", font, 8, FontStyle.Bold, def.IsAirSpecialist ? CyanAccent : GoldAccent, TextAnchor.MiddleCenter, 6, 9);
            Stretch(badgeText.rectTransform, 2f, 0f, 2f, 0f);

            bool isWinged = ResolveIsWingedMount(def);
            var traitGo = new GameObject("TraitBadge", typeof(RectTransform), typeof(Image));
            traitGo.transform.SetParent(cardGo.transform, false);
            var traitRt = (RectTransform)traitGo.transform;
            traitRt.anchorMin = new Vector2(0f, 1f);
            traitRt.anchorMax = new Vector2(0f, 1f);
            traitRt.pivot = new Vector2(0f, 1f);
            traitRt.anchoredPosition = new Vector2(133f, -28f);
            traitRt.sizeDelta = new Vector2(114f, 17f);
            var traitBg = traitGo.GetComponent<Image>();
            traitBg.sprite = isWinged ? _traitWingedBadgeSprite : _traitTrailBadgeSprite;
            traitBg.type = Image.Type.Sliced;
            traitBg.raycastTarget = false;

            Sprite traitSprite = isWinged ? _wingTraitSprite : _trailTraitSprite;
            Image traitIcon = CreateSpriteImage(traitGo.transform, "TraitIcon", traitSprite, 4f, 0f, 11f, 11f, centered: false);
            traitIcon.color = isWinged ? TextCyanSoft : TextGoldSoft;

            Text traitText = CreateLabel(traitGo.transform, "TraitLabel", isWinged ? "WINGED" : "MAGIC TRAIL", font, 8, FontStyle.Bold, isWinged ? TextCyanSoft : TextGoldSoft, TextAnchor.MiddleLeft, 6, 8);
            PositionRect(traitText.rectTransform, 18f, 0f, 92f, 17f, topAnchored: true);

            // Row 3: Archetype / role subtitle
            Text roleText = CreateLabel(cardGo.transform, "Role", string.Empty, font, 9, FontStyle.Normal, TextMuted, TextAnchor.MiddleLeft, 7, 10);
            StretchTopRow(roleText.rectTransform, 70f, 100f, 47f, 14f);

            // Row 4: Ground vs Flight speed comparison
            Text groundSpeedText = CreateLabel(cardGo.transform, "GroundSpeed", string.Empty, font, 9, FontStyle.Bold, GoldAccent, TextAnchor.MiddleLeft, 6, 10);
            PositionRect(groundSpeedText.rectTransform, 70f, 63f, 104f, 16f, topAnchored: true);

            Text flightSpeedText = CreateLabel(cardGo.transform, "FlightSpeed", string.Empty, font, 9, FontStyle.Bold, CyanAccent, TextAnchor.MiddleLeft, 6, 10);
            PositionRect(flightSpeedText.rectTransform, 178f, 63f, 104f, 16f, topAnchored: true);

            // Right Equip button (82x32)
            var equipGo = new GameObject("EquipBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            equipGo.transform.SetParent(cardGo.transform, false);
            var equipRt = (RectTransform)equipGo.transform;
            equipRt.anchorMin = new Vector2(1f, 0.5f);
            equipRt.anchorMax = new Vector2(1f, 0.5f);
            equipRt.pivot = new Vector2(1f, 0.5f);
            equipRt.anchoredPosition = new Vector2(-10f, 0f);
            equipRt.sizeDelta = new Vector2(82f, 32f);

            var equipBg = equipGo.GetComponent<Image>();
            equipBg.sprite = def.IsAirSpecialist ? _equipReadyFlightSprite : _equipReadyGroundSprite;
            equipBg.type = Image.Type.Sliced;

            var equipBtn = equipGo.GetComponent<Button>();
            ConfigureButtonTint(equipBtn, equipBg);

            string mountId = def.Id;
            equipBtn.onClick.AddListener(() => OnEquipMountClicked(mountId));

            Text equipText = CreateLabel(equipGo.transform, "EquipLabel", "Equip", font, 11, FontStyle.Bold, TextBright, TextAnchor.MiddleCenter, 8, 11);
            Stretch(equipText.rectTransform, 4f, 1f, 4f, 1f);

            return new MountCardRefs
            {
                Def = def,
                CardBg = cardBg,
                SpecialtyBar = stripImg,
                IconWellBg = wellBg,
                IconImg = iconImg,
                NameText = nameText,
                BadgeBg = badgeBg,
                BadgeText = badgeText,
                TraitBg = traitBg,
                TraitIcon = traitIcon,
                TraitText = traitText,
                RoleText = roleText,
                GroundSpeedText = groundSpeedText,
                FlightSpeedText = flightSpeedText,
                EquipBtn = equipBtn,
                EquipBtnBg = equipBg,
                EquipBtnText = equipText
            };
        }

        private static Image CreateSpriteImage(Transform parent, string name, Sprite sprite, float x, float y, float width, float height, bool centered)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            if (centered)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(x, y);
            }
            else
            {
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(x, y);
            }
            rt.sizeDelta = new Vector2(width, height);

            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.enabled = sprite != null;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        private static void StretchTopRow(RectTransform rt, float left, float right, float yFromTop, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, -(yFromTop + height));
            rt.offsetMax = new Vector2(-right, -yFromTop);
        }

        private Button CreatePillButton(Transform parent, string name, float x, float width, Sprite bgSprite, Action onClick, out Image bgImage)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(width, 42f);

            bgImage = go.GetComponent<Image>();
            bgImage.sprite = bgSprite;
            bgImage.type = Image.Type.Sliced;
            bgImage.color = Color.white;

            var btn = go.GetComponent<Button>();
            ConfigureButtonTint(btn, bgImage);
            btn.onClick.AddListener(() => onClick?.Invoke());

            var rc = go.AddComponent<RightClickTrigger>();
            rc.OnRightClick = TogglePopover;

            return btn;
        }

        private static void ConfigureButtonTint(Button btn, Graphic target)
        {
            btn.targetGraphic = target;
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.75f);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
        }

        private static RawImage CreateRawIcon(Transform parent, string name, Texture2D tex, float x, float y, float width, float height, bool centered = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            if (centered)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(x, y);
            }
            else
            {
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(x, y);
            }
            rt.sizeDelta = new Vector2(width, height);

            var raw = go.GetComponent<RawImage>();
            raw.texture = tex;
            raw.enabled = tex != null;
            raw.color = Color.white;
            raw.raycastTarget = false;
            return raw;
        }

        private static Text CreateLabel(Transform parent, string name, string text, Font font, int fontSize, FontStyle style, Color color, TextAnchor alignment, int minBestFit, int maxBestFit)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var lbl = go.GetComponent<Text>();
            lbl.text = text ?? string.Empty;
            lbl.font = font;
            lbl.fontSize = fontSize;
            lbl.fontStyle = style;
            lbl.color = color;
            lbl.alignment = alignment;
            lbl.supportRichText = false;
            lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            lbl.verticalOverflow = VerticalWrapMode.Truncate;
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = minBestFit;
            lbl.resizeTextMaxSize = maxBestFit;
            lbl.raycastTarget = false;
            return lbl;
        }

        private static void PositionRect(RectTransform rt, float x, float yFromTop, float width, float height, bool topAnchored)
        {
            if (topAnchored)
            {
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(x, -yFromTop);
            }
            else
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(x, yFromTop);
            }
            rt.sizeDelta = new Vector2(width, height);
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private void OnMountButtonClicked()
        {
            if (!ShouldDisplayOverlay())
            {
                SetPopoverOpen(false, instant: true);
                return;
            }

            if (_rig != null)
            {
                _rig.ToggleMount();
            }
            else if (_session != null)
            {
                _session.ToggleMount(_sceneName);
            }

            RefreshVisuals();
        }

        private void OnModeButtonClicked()
        {
            if (!ShouldDisplayOverlay())
            {
                SetPopoverOpen(false, instant: true);
                return;
            }

            if (_rig != null)
            {
                _rig.ToggleTravelMode();
            }
            else if (_session != null)
            {
                _session.ToggleMountTravelMode();
            }

            RefreshVisuals();
        }

        private void OnEquipMountClicked(string mountId)
        {
            if (!ShouldDisplayOverlay())
            {
                SetPopoverOpen(false, instant: true);
                return;
            }

            if (string.IsNullOrEmpty(mountId))
            {
                return;
            }

            CombatUnitState selectedUnit = ResolveSelectedUnit(out int squadIndex);
            if (_rig != null)
            {
                _rig.EquipForUnit(selectedUnit, mountId);
            }
            else if (_session != null)
            {
                if (selectedUnit == null || squadIndex == 0)
                {
                    _session.EquipMount(mountId);
                    PartyMountAssignmentRules.AssignMountToUnit(
                        _session.Inventory,
                        selectedUnit != null ? selectedUnit.UnitId : null,
                        mountId,
                        syncLegacyLeaderField: true);
                }
                else
                {
                    _session.EnsureStarterMountsOwned();
                    PartyMountAssignmentRules.AssignMountToUnit(
                        _session.Inventory,
                        selectedUnit.UnitId,
                        mountId,
                        syncLegacyLeaderField: false);
                }
            }

            RefreshVisuals();
        }

        private void TogglePopover()
        {
            if (!ShouldDisplayOverlay())
            {
                SetPopoverOpen(false, instant: true);
                return;
            }

            SetPopoverOpen(!_isPopoverOpen, instant: false);
            RefreshVisuals();
        }

        private void SetPopoverOpen(bool open, bool instant)
        {
            _isPopoverOpen = open;
            if (_popoverGo == null || _popoverGroup == null)
            {
                return;
            }

            if (open)
            {
                _popoverGo.SetActive(true);
            }

            if (instant)
            {
                _popoverAlpha = open ? 1f : 0f;
                _popoverGroup.alpha = _popoverAlpha;
                _popoverGroup.interactable = open;
                _popoverGroup.blocksRaycasts = open;
                _popoverGo.SetActive(open);
            }
            else
            {
                _popoverGroup.interactable = open;
                _popoverGroup.blocksRaycasts = open;
            }
        }

        private void UpdatePopoverFade()
        {
            if (_popoverGo == null || _popoverGroup == null)
            {
                return;
            }

            float target = _isPopoverOpen ? 1f : 0f;
            if (Mathf.Abs(_popoverAlpha - target) <= 0.005f)
            {
                if (_popoverAlpha != target)
                {
                    _popoverAlpha = target;
                    _popoverGroup.alpha = target;
                }
                if (!_isPopoverOpen && _popoverGo.activeSelf)
                {
                    _popoverGo.SetActive(false);
                }
                return;
            }

            float step = Time.unscaledDeltaTime / Mathf.Max(0.04f, PopoverFadeSeconds);
            _popoverAlpha = Mathf.MoveTowards(_popoverAlpha, target, step);
            _popoverGroup.alpha = _popoverAlpha;
            if (!_isPopoverOpen && _popoverAlpha <= 0.01f && _popoverGo.activeSelf)
            {
                _popoverGo.SetActive(false);
            }
        }

        private static Font ResolveFontForLanguage(GameLanguage lang)
        {
            if (lang == GameLanguage.CH)
            {
                if (_cachedCjkFont == null)
                {
                    _cachedCjkFont = TryCreateOsFont(
                        new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" },
                        20);
                }
                return _cachedCjkFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            if (lang == GameLanguage.AR)
            {
                if (_cachedArabicFont == null)
                {
                    _cachedArabicFont = TryCreateOsFont(
                        new[] { "Segoe UI", "Tahoma", "Noto Sans Arabic", "DejaVu Sans", "Arial" },
                        20);
                }
                return _cachedArabicFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            Font latin = PartyUiKit.BodyFont;
            return latin != null ? latin : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Font TryCreateOsFont(string[] candidates, int size)
        {
            try
            {
                Font font = Font.CreateDynamicFontFromOSFont(candidates, size);
                if (font != null)
                {
                    return font;
                }
            }
            catch
            {
                // Headless or minimal OS font environments fall back safely to LegacyRuntime.ttf.
            }

            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }
}
