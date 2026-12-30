using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Mounts;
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
    /// Uses real transparent PNG icons from Resources/Textures/UI/Mounts/ with zero emojis or icon glyphs.
    /// </summary>
    public sealed class MountHudOverlay : MonoBehaviour
    {
        public const string IconMountToggleResource = "Textures/UI/Mounts/icon_mount_toggle";
        public const string IconMountModeResource = "Textures/UI/Mounts/icon_mount_mode";

        private const int CanvasSortingOrder = 1860;
        private const float PillRightOffset = 104f;
        private const float PillBottomOffset = 74f;
        private const float PillWidth = 224f;
        private const float PillHeight = 54f;

        private const float PopoverGapAbovePill = 8f;
        private const float PopoverWidth = 376f;
        private const float PopoverHeight = 366f;
        private const float PopoverFadeSeconds = 0.14f;

        private static readonly Color ObsidianFillTop = new Color(0.030f, 0.034f, 0.044f, 0.96f);
        private static readonly Color ObsidianFillBottom = new Color(0.000f, 0.000f, 0.000f, 0.96f);
        private static readonly Color ObsidianCardTop = new Color(0.040f, 0.045f, 0.056f, 0.96f);
        private static readonly Color ObsidianCardBottom = new Color(0.012f, 0.014f, 0.018f, 0.98f);

        private static readonly Color CyanAccent = CosmicTheme.Cyan;
        private static readonly Color CyanTintTop = new Color(0.055f, 0.175f, 0.250f, 0.95f);
        private static readonly Color CyanTintBottom = new Color(0.018f, 0.068f, 0.110f, 0.96f);
        private static readonly Color CyanBadgeFill = new Color(0.050f, 0.160f, 0.230f, 0.96f);

        private static readonly Color GoldAccent = CosmicTheme.Gold;
        private static readonly Color GoldTintTop = new Color(0.210f, 0.155f, 0.045f, 0.95f);
        private static readonly Color GoldTintBottom = new Color(0.085f, 0.058f, 0.014f, 0.96f);
        private static readonly Color GoldBadgeFill = new Color(0.200f, 0.145f, 0.038f, 0.96f);

        private static readonly Color MutedRim = new Color(0.32f, 0.39f, 0.48f, 0.72f);
        private static readonly Color SubtleDivider = new Color(0.36f, 0.80f, 1.00f, 0.26f);
        private static readonly Color ButtonIdleFillTop = new Color(0.050f, 0.056f, 0.070f, 0.94f);
        private static readonly Color ButtonIdleFillBottom = new Color(0.012f, 0.014f, 0.018f, 0.96f);
        private static readonly Color IconDimTint = new Color(0.70f, 0.76f, 0.84f, 0.78f);

        private static readonly Color TextBright = CosmicTheme.TextTitle;
        private static readonly Color TextBody = new Color(0.84f, 0.90f, 0.95f, 0.96f);
        private static readonly Color TextMuted = new Color(0.58f, 0.67f, 0.77f, 0.95f);
        private static readonly Color TextGoldSoft = new Color(1.00f, 0.92f, 0.70f, 0.98f);
        private static readonly Color TextCyanSoft = new Color(0.74f, 0.95f, 1.00f, 0.98f);
        private static readonly Color TextOnAccentDark = new Color(0.06f, 0.04f, 0.01f, 0.98f);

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

        private Texture2D _toggleIconTex;
        private Texture2D _modeIconTex;
        private readonly Dictionary<string, Texture2D> _iconCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private Sprite _pillNeutralSprite;
        private Sprite _pillGroundSprite;
        private Sprite _pillFlightSprite;
        private Sprite _btnNeutralSprite;
        private Sprite _btnGroundSprite;
        private Sprite _btnFlightSprite;
        private Sprite _cardNeutralSprite;
        private Sprite _cardGroundEquippedSprite;
        private Sprite _cardFlightEquippedSprite;
        private Sprite _badgeGroundSprite;
        private Sprite _badgeFlightSprite;
        private Sprite _popoverBgSprite;
        private Sprite _equipReadySprite;
        private Sprite _equipActiveGoldSprite;
        private Sprite _equipActiveCyanSprite;

        private Canvas _canvas;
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
        private CanvasGroup _popoverGroup;
        private Text _popoverTitleText;
        private Text _popoverCountText;
        private Button _popoverCloseBtn;
        private readonly List<MountCardRefs> _cardRefs = new List<MountCardRefs>(4);

        private sealed class MountCardRefs
        {
            public MountDefinition Def;
            public Image CardBg;
            public Image IconWellBg;
            public RawImage IconImg;
            public Text NameText;
            public Image BadgeBg;
            public Text BadgeText;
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

            if (!_isSceneAllowed)
            {
                SetPopoverOpen(false, instant: true);
                if (_canvas != null)
                {
                    _canvas.enabled = false;
                }
                return;
            }

            if (_canvas != null)
            {
                _canvas.enabled = true;
            }

            RefreshVisuals();
        }

        private void OnDestroy()
        {
            UnsubscribeSession();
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

        private void Update()
        {
            if (_canvas == null || !_isSceneAllowed)
            {
                return;
            }

            if (_isPopoverOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SetPopoverOpen(false, instant: false);
            }

            UpdatePopoverFade();

            GameLanguage currentLang = LocalizationCatalog.ActiveLanguage;
            bool mounted = ResolveIsMounted();
            MountTravelMode mode = ResolveTravelMode();
            string equippedId = ResolveEquippedMountId();
            float speed = ResolveDisplaySpeed(mounted, mode, equippedId);

            if (currentLang != _lastLanguage
                || mounted != _lastMounted
                || mode != _lastMode
                || !string.Equals(equippedId, _lastEquippedId, StringComparison.Ordinal)
                || Mathf.Abs(speed - _lastSpeed) > 0.05f)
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
            _canvas.enabled = _isSceneAllowed;
            if (!_isSceneAllowed)
            {
                SetPopoverOpen(false, instant: true);
                return;
            }

            EnsureTexturesLoaded();

            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            bool mounted = ResolveIsMounted();
            MountTravelMode mode = ResolveTravelMode();
            bool isFlight = mounted && mode == MountTravelMode.Flight;
            string equippedId = ResolveEquippedMountId();
            float speed = ResolveDisplaySpeed(mounted, mode, equippedId);

            _lastLanguage = lang;
            _lastMounted = mounted;
            _lastMode = mode;
            _lastEquippedId = equippedId;
            _lastSpeed = speed;

            Font bodyFont = ResolveFontForLanguage(lang);

            if (_pillBg != null)
            {
                if (!mounted) _pillBg.sprite = _pillNeutralSprite;
                else _pillBg.sprite = isFlight ? _pillFlightSprite : _pillGroundSprite;
            }

            if (_pillBottomAccent != null)
            {
                if (!mounted) _pillBottomAccent.color = new Color(0.32f, 0.39f, 0.48f, 0.45f);
                else _pillBottomAccent.color = isFlight
                    ? new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.90f)
                    : new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.90f);
            }

            // [F7] Mount / Dismount button
            if (_mountBtnBg != null)
            {
                if (!mounted) _mountBtnBg.sprite = _btnNeutralSprite;
                else _mountBtnBg.sprite = isFlight ? _btnFlightSprite : _btnGroundSprite;
            }
            if (_mountBtnIcon != null)
            {
                _mountBtnIcon.texture = _toggleIconTex;
                _mountBtnIcon.enabled = _toggleIconTex != null;
                if (!mounted) _mountBtnIcon.color = IconDimTint;
                else _mountBtnIcon.color = isFlight ? TextCyanSoft : TextGoldSoft;
            }
            if (_mountBtnKeyText != null)
            {
                _mountBtnKeyText.font = bodyFont;
                _mountBtnKeyText.text = "[F7]";
                _mountBtnKeyText.color = mounted ? (isFlight ? CyanAccent : GoldAccent) : TextMuted;
            }
            if (_mountBtnActionText != null)
            {
                _mountBtnActionText.font = bodyFont;
                _mountBtnActionText.text = mounted
                    ? MountLocalization.Get(lang, "mount.hud.dismount", "Desmontar", "Dismount")
                    : MountLocalization.Get(lang, "mount.hud.mount", "Montar", "Mount");
                _mountBtnActionText.color = mounted ? TextBright : TextBody;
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
                if (!mounted) _modeBtnIcon.color = new Color(0.55f, 0.62f, 0.72f, 0.60f);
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
                if (!mounted) _modeBtnSpeedText.color = new Color(0.72f, 0.79f, 0.88f, 0.85f);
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

            // Popover header & cards
            if (_popoverTitleText != null)
            {
                _popoverTitleText.font = bodyFont;
                _popoverTitleText.text = MountLocalization.Get(lang, "mount.hud.select_title", "Montarias ANU", "ANU Mounts");
            }
            if (_popoverCountText != null)
            {
                _popoverCountText.font = bodyFont;
                _popoverCountText.text = MountCatalog.All.Count.ToString();
            }

            string groundStatLabel = MountLocalization.Get(lang, "mount.hud.ground_stat", "Vel. Terra", "Ground Speed");
            string airStatLabel = MountLocalization.Get(lang, "mount.hud.air_stat", "Vel. Ar", "Flight Speed");
            string tagGround = MountLocalization.Get(lang, "mount.tag.ground_spec", "TERRA", "GROUND");
            string tagAir = MountLocalization.Get(lang, "mount.tag.air_spec", "AR", "AIR");
            string equipLabel = MountLocalization.Get(lang, "mount.hud.equip", "Equipar", "Equip");
            string equippedLabel = MountLocalization.Get(lang, "mount.hud.equipped", "Equipada", "Equipped");

            for (int i = 0; i < _cardRefs.Count; i++)
            {
                MountCardRefs card = _cardRefs[i];
                MountDefinition def = card.Def;
                bool isEquipped = string.Equals(def.Id, equippedId, StringComparison.OrdinalIgnoreCase);

                if (card.CardBg != null)
                {
                    if (!isEquipped) card.CardBg.sprite = _cardNeutralSprite;
                    else card.CardBg.sprite = def.IsAirSpecialist ? _cardFlightEquippedSprite : _cardGroundEquippedSprite;
                }

                Texture2D iconTex = LoadCachedTexture(def.IconResourcePath)
                    ?? (def.IsAirSpecialist ? _modeIconTex : _toggleIconTex);
                if (card.IconImg != null)
                {
                    card.IconImg.texture = iconTex;
                    card.IconImg.enabled = iconTex != null;
                    card.IconImg.color = def.IsAirSpecialist ? TextCyanSoft : TextGoldSoft;
                }
                if (card.IconWellBg != null)
                {
                    card.IconWellBg.sprite = def.IsAirSpecialist ? _badgeFlightSprite : _badgeGroundSprite;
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
                    if (!isEquipped) card.EquipBtnBg.sprite = _equipReadySprite;
                    else card.EquipBtnBg.sprite = def.IsAirSpecialist ? _equipActiveCyanSprite : _equipActiveGoldSprite;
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

        private MountTravelMode ResolveTravelMode()
        {
            if (_rig != null) return _rig.ActiveMode;
            return _session != null ? _session.ActiveMountMode : MountTravelMode.GroundHover;
        }

        private string ResolveEquippedMountId()
        {
            if (_session != null && !string.IsNullOrEmpty(_session.EquippedMountId))
            {
                return _session.EquippedMountId;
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

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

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
                "mount_hud_pill_neutral", 64, 10f, 4f, 1.25f,
                ObsidianFillTop, ObsidianFillBottom,
                MutedRim, new Color(0.24f, 0.36f, 0.48f, 0.14f), new Color(0f, 0f, 0f, 0f));

            _pillGroundSprite = HudRightRailStyle.Rounded(
                "mount_hud_pill_ground", 64, 10f, 4f, 1.35f,
                ObsidianFillTop, ObsidianFillBottom,
                GoldAccent, new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.24f),
                new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.12f));

            _pillFlightSprite = HudRightRailStyle.Rounded(
                "mount_hud_pill_flight", 64, 10f, 4f, 1.35f,
                ObsidianFillTop, ObsidianFillBottom,
                CyanAccent, new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.26f),
                new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.14f));

            _btnNeutralSprite = HudRightRailStyle.Rounded(
                "mount_hud_btn_neutral", 48, 7f, 0f, 1.0f,
                ButtonIdleFillTop, ButtonIdleFillBottom,
                new Color(0.32f, 0.40f, 0.50f, 0.65f), new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _btnGroundSprite = HudRightRailStyle.Rounded(
                "mount_hud_btn_ground", 48, 7f, 0f, 1.15f,
                GoldTintTop, GoldTintBottom,
                GoldAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _btnFlightSprite = HudRightRailStyle.Rounded(
                "mount_hud_btn_flight", 48, 7f, 0f, 1.15f,
                CyanTintTop, CyanTintBottom,
                CyanAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _cardNeutralSprite = HudRightRailStyle.Rounded(
                "mount_hud_card_neutral", 48, 8f, 0f, 1.0f,
                ObsidianCardTop, ObsidianCardBottom,
                new Color(0.28f, 0.35f, 0.44f, 0.56f), new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _cardGroundEquippedSprite = HudRightRailStyle.Rounded(
                "mount_hud_card_ground_eq", 48, 8f, 0f, 1.35f,
                new Color(0.115f, 0.088f, 0.028f, 0.96f), new Color(0.036f, 0.026f, 0.008f, 0.98f),
                GoldAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _cardFlightEquippedSprite = HudRightRailStyle.Rounded(
                "mount_hud_card_flight_eq", 48, 8f, 0f, 1.35f,
                new Color(0.032f, 0.105f, 0.155f, 0.96f), new Color(0.010f, 0.036f, 0.060f, 0.98f),
                CyanAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _badgeGroundSprite = HudRightRailStyle.Rounded(
                "mount_hud_badge_ground", 32, 5f, 0f, 1.0f,
                GoldBadgeFill, new Color(0.10f, 0.072f, 0.018f, 0.96f),
                GoldAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _badgeFlightSprite = HudRightRailStyle.Rounded(
                "mount_hud_badge_flight", 32, 5f, 0f, 1.0f,
                CyanBadgeFill, new Color(0.020f, 0.075f, 0.120f, 0.96f),
                CyanAccent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _popoverBgSprite = HudRightRailStyle.Rounded(
                "mount_hud_popover_bg", 64, 12f, 5f, 1.35f,
                ObsidianFillTop, ObsidianFillBottom,
                new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.78f),
                new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.16f),
                new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.14f));

            _equipReadySprite = HudRightRailStyle.Rounded(
                "mount_hud_equip_ready", 32, 6f, 0f, 1.1f,
                new Color(0.065f, 0.076f, 0.098f, 0.96f), new Color(0.018f, 0.022f, 0.030f, 0.98f),
                new Color(CyanAccent.r, CyanAccent.g, CyanAccent.b, 0.72f),
                new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _equipActiveGoldSprite = HudRightRailStyle.Rounded(
                "mount_hud_equip_gold", 32, 6f, 0f, 1.0f,
                new Color(1.00f, 0.87f, 0.46f, 0.98f), new Color(0.84f, 0.63f, 0.20f, 0.98f),
                new Color(1.00f, 0.94f, 0.72f, 0.95f),
                new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));

            _equipActiveCyanSprite = HudRightRailStyle.Rounded(
                "mount_hud_equip_cyan", 32, 6f, 0f, 1.0f,
                new Color(0.36f, 0.91f, 1.00f, 0.98f), new Color(0.14f, 0.66f, 0.86f, 0.98f),
                new Color(0.80f, 0.98f, 1.00f, 0.95f),
                new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f));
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
            PositionRect(_mountBtnKeyText.rectTransform, 33f, 5f, 51f, 14f, topAnchored: true);
            _mountBtnActionText = CreateLabel(_mountBtn.transform, "MountActionLabel", "Mount", initFont, 10, FontStyle.Bold, TextBody, TextAnchor.MiddleLeft, 7, 10);
            PositionRect(_mountBtnActionText.rectTransform, 33f, 19f, 51f, 18f, topAnchored: true);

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
            var popRt = (RectTransform)_popoverGo.transform;
            popRt.anchorMin = new Vector2(1f, 0f);
            popRt.anchorMax = new Vector2(1f, 0f);
            popRt.pivot = new Vector2(1f, 0f);
            popRt.anchoredPosition = new Vector2(-PillRightOffset, PillBottomOffset + PillHeight + PopoverGapAbovePill);
            popRt.sizeDelta = new Vector2(PopoverWidth, PopoverHeight);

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

            // Header bar (42px)
            _popoverTitleText = CreateLabel(_popoverGo.transform, "PopoverTitle", "ANU Mounts", initFont, 15, FontStyle.Bold, GoldAccent, TextAnchor.MiddleLeft, 11, 15);
            PositionRect(_popoverTitleText.rectTransform, 14f, 8f, 270f, 26f, topAnchored: true);

            // Subtle count chip beside close button
            var countBgGo = new GameObject("CountBadge", typeof(RectTransform), typeof(Image));
            countBgGo.transform.SetParent(_popoverGo.transform, false);
            var countBgRt = (RectTransform)countBgGo.transform;
            countBgRt.anchorMin = new Vector2(1f, 1f);
            countBgRt.anchorMax = new Vector2(1f, 1f);
            countBgRt.pivot = new Vector2(1f, 1f);
            countBgRt.anchoredPosition = new Vector2(-46f, -11f);
            countBgRt.sizeDelta = new Vector2(24f, 20f);
            var countImg = countBgGo.GetComponent<Image>();
            countImg.sprite = _badgeFlightSprite;
            countImg.type = Image.Type.Sliced;
            countImg.raycastTarget = false;
            _popoverCountText = CreateLabel(countBgGo.transform, "CountText", "4", initFont, 10, FontStyle.Bold, CyanAccent, TextAnchor.MiddleCenter, 8, 10);
            Stretch(_popoverCountText.rectTransform, 0f, 0f, 0f, 0f);

            // Close button ("X", pure ASCII)
            var closeGo = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(_popoverGo.transform, false);
            var closeRt = (RectTransform)closeGo.transform;
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-12f, -8f);
            closeRt.sizeDelta = new Vector2(26f, 26f);
            var closeImg = closeGo.GetComponent<Image>();
            closeImg.sprite = _btnNeutralSprite;
            closeImg.type = Image.Type.Sliced;
            _popoverCloseBtn = closeGo.GetComponent<Button>();
            ConfigureButtonTint(_popoverCloseBtn, closeImg);
            _popoverCloseBtn.onClick.AddListener(() => SetPopoverOpen(false, instant: false));
            var closeLbl = CreateLabel(closeGo.transform, "CloseLabel", "X", initFont, 11, FontStyle.Bold, TextBody, TextAnchor.MiddleCenter, 9, 11);
            Stretch(closeLbl.rectTransform, 0f, 0f, 0f, 0f);

            // Hairline divider (y = 42)
            var divGo = new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
            divGo.transform.SetParent(_popoverGo.transform, false);
            var divRt = (RectTransform)divGo.transform;
            divRt.anchorMin = new Vector2(0f, 1f);
            divRt.anchorMax = new Vector2(1f, 1f);
            divRt.pivot = new Vector2(0.5f, 1f);
            divRt.offsetMin = new Vector2(12f, -43f);
            divRt.offsetMax = new Vector2(-12f, -42f);
            var divImg = divGo.GetComponent<Image>();
            divImg.color = SubtleDivider;
            divImg.raycastTarget = false;

            // Build cards for all catalog mounts (4 ANU dual-mode mounts)
            _cardRefs.Clear();
            IReadOnlyList<MountDefinition> allMounts = MountCatalog.All;
            float y = 53f;
            const float cardHeight = 72f;
            const float cardGap = 6f;

            for (int i = 0; i < allMounts.Count; i++)
            {
                MountDefinition def = allMounts[i];
                MountCardRefs card = BuildMountCard(_popoverGo.transform, def, y, cardHeight, initFont);
                _cardRefs.Add(card);
                y += cardHeight + cardGap;
            }
        }

        private MountCardRefs BuildMountCard(Transform parent, MountDefinition def, float topY, float height, Font font)
        {
            var cardGo = new GameObject("MountCard_" + def.Id, typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(parent, false);
            var cardRt = (RectTransform)cardGo.transform;
            cardRt.anchorMin = new Vector2(0f, 1f);
            cardRt.anchorMax = new Vector2(1f, 1f);
            cardRt.pivot = new Vector2(0.5f, 1f);
            cardRt.offsetMin = new Vector2(10f, -(topY + height));
            cardRt.offsetMax = new Vector2(-10f, -topY);

            var cardBg = cardGo.GetComponent<Image>();
            cardBg.sprite = _cardNeutralSprite;
            cardBg.type = Image.Type.Sliced;
            cardBg.raycastTarget = true;

            // Icon well (46x46)
            var wellGo = new GameObject("IconWell", typeof(RectTransform), typeof(Image));
            wellGo.transform.SetParent(cardGo.transform, false);
            var wellRt = (RectTransform)wellGo.transform;
            wellRt.anchorMin = new Vector2(0f, 0.5f);
            wellRt.anchorMax = new Vector2(0f, 0.5f);
            wellRt.pivot = new Vector2(0f, 0.5f);
            wellRt.anchoredPosition = new Vector2(9f, 0f);
            wellRt.sizeDelta = new Vector2(46f, 46f);
            var wellBg = wellGo.GetComponent<Image>();
            wellBg.sprite = def.IsAirSpecialist ? _badgeFlightSprite : _badgeGroundSprite;
            wellBg.type = Image.Type.Sliced;
            wellBg.raycastTarget = false;

            RawImage iconImg = CreateRawIcon(wellGo.transform, "Icon", LoadCachedTexture(def.IconResourcePath), 0f, 0f, 36f, 36f, centered: true);

            // Row 1: Name + Specialty badge
            Text nameText = CreateLabel(cardGo.transform, "Name", def.FallbackNameEn, font, 13, FontStyle.Bold, TextBright, TextAnchor.MiddleLeft, 9, 13);
            PositionRect(nameText.rectTransform, 63f, 8f, 134f, 19f, topAnchored: true);

            var badgeGo = new GameObject("SpecialtyBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(cardGo.transform, false);
            var badgeRt = (RectTransform)badgeGo.transform;
            badgeRt.anchorMin = new Vector2(0f, 1f);
            badgeRt.anchorMax = new Vector2(0f, 1f);
            badgeRt.pivot = new Vector2(0f, 1f);
            badgeRt.anchoredPosition = new Vector2(200f, -9f);
            badgeRt.sizeDelta = new Vector2(58f, 17f);
            var badgeBg = badgeGo.GetComponent<Image>();
            badgeBg.sprite = def.IsAirSpecialist ? _badgeFlightSprite : _badgeGroundSprite;
            badgeBg.type = Image.Type.Sliced;
            badgeBg.raycastTarget = false;

            Text badgeText = CreateLabel(badgeGo.transform, "BadgeLabel", def.IsAirSpecialist ? "AIR" : "GROUND", font, 9, FontStyle.Bold, def.IsAirSpecialist ? CyanAccent : GoldAccent, TextAnchor.MiddleCenter, 6, 9);
            Stretch(badgeText.rectTransform, 2f, 0f, 2f, 0f);

            // Row 2: Archetype / role
            Text roleText = CreateLabel(cardGo.transform, "Role", "", font, 10, FontStyle.Normal, TextMuted, TextAnchor.MiddleLeft, 7, 10);
            PositionRect(roleText.rectTransform, 63f, 29f, 196f, 15f, topAnchored: true);

            // Row 3: Ground vs Flight speed comparison
            Text groundSpeedText = CreateLabel(cardGo.transform, "GroundSpeed", "", font, 10, FontStyle.Bold, GoldAccent, TextAnchor.MiddleLeft, 6, 10);
            PositionRect(groundSpeedText.rectTransform, 63f, 47f, 97f, 17f, topAnchored: true);

            Text flightSpeedText = CreateLabel(cardGo.transform, "FlightSpeed", "", font, 10, FontStyle.Bold, CyanAccent, TextAnchor.MiddleLeft, 6, 10);
            PositionRect(flightSpeedText.rectTransform, 162f, 47f, 97f, 17f, topAnchored: true);

            // Right Equip button (82x32)
            var equipGo = new GameObject("EquipBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            equipGo.transform.SetParent(cardGo.transform, false);
            var equipRt = (RectTransform)equipGo.transform;
            equipRt.anchorMin = new Vector2(1f, 0.5f);
            equipRt.anchorMax = new Vector2(1f, 0.5f);
            equipRt.pivot = new Vector2(1f, 0.5f);
            equipRt.anchoredPosition = new Vector2(-9f, 0f);
            equipRt.sizeDelta = new Vector2(82f, 32f);

            var equipBg = equipGo.GetComponent<Image>();
            equipBg.sprite = _equipReadySprite;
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
                IconWellBg = wellBg,
                IconImg = iconImg,
                NameText = nameText,
                BadgeBg = badgeBg,
                BadgeText = badgeText,
                RoleText = roleText,
                GroundSpeedText = groundSpeedText,
                FlightSpeedText = flightSpeedText,
                EquipBtn = equipBtn,
                EquipBtnBg = equipBg,
                EquipBtnText = equipText
            };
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
            cb.pressedColor = new Color(0.84f, 0.88f, 0.94f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.75f, 0.78f, 0.82f, 0.80f);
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
            if (!_isSceneAllowed)
            {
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
            if (!_isSceneAllowed)
            {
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
            if (string.IsNullOrEmpty(mountId))
            {
                return;
            }

            if (_rig != null)
            {
                _rig.EquipAndRefresh(mountId);
            }
            else if (_session != null)
            {
                _session.EquipMount(mountId);
            }

            RefreshVisuals();
        }

        private void TogglePopover()
        {
            if (!_isSceneAllowed)
            {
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
