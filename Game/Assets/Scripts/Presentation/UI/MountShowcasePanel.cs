using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Presentation.Mounts;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Tela Obsidian dedicada de vitrine 3D de Montarias no Menu Principal.
    /// Carrega o catalogo dinamicamente de <see cref="MountCatalog.All"/> (4, 16+ montarias),
    /// exibe palco 3D interativo (<see cref="MountShowcase3DStage"/>), filtros, assinatura VFX,
    /// barras comparativas e acoes de equipar e testar em campo.
    /// Zero emojis ou glifos Unicode proibidos; superficies 100% obsidiana (b - r &lt;= 3).
    /// </summary>
    public sealed class MountShowcasePanel : MonoBehaviour
    {
        private const string StyleSheetResource = "UI/MountShowcaseModal";
        private const string IconFallbackGround = "Textures/UI/Mounts/icon_mount_toggle";
        private const string IconFallbackAir = "Textures/UI/Mounts/icon_mount_mode";
        private const string StyledGuardClass = "pd-settings-styled";

        private const float PreviewSpeedIdle = 0.0f;
        private const float PreviewSpeedGallop = 0.58f;
        private const float PreviewSpeedTurbo = 1.0f;

        private const string PreviewAudioChildName = "MountShowcaseAudioSource";
        private const float SignaturePreviewVolumeScale = 0.36f;
        private const float ModePreviewVolumeScale = 0.38f;
        private const float EquipPreviewVolumeScale = 0.48f;
        private const float SignaturePreviewCooldownSeconds = 0.45f;
        private const float ModePreviewCooldownSeconds = 0.30f;
        private const float EquipPreviewCooldownSeconds = 0.25f;

        private enum ShowcaseFilter
        {
            All = 0,
            Ground = 1,
            Air = 2,
            Wings = 3,
            MagicGround = 4
        }

        private sealed class StatBarRefs
        {
            public Label TitleLabel;
            public VisualElement FillElement;
            public Label ValueLabel;
        }

        private sealed class CardRefs
        {
            public string MountId;
            public Button RootButton;
            public Label NameLabel;
            public Label MetaLabel;
            public Label EquippedLabel;
        }

        public event Action OnCloseRequested;
        public event Action<string, bool> OnTestInFieldRequested;
        public event Action<string> OnMountEquipped;

        private UIThemeAndPanelManager _themeManager;
        private MountShowcase3DStage _stage;
        private GameSession _session;

        private VisualElement _root;
        private Label _titleLabel;
        private Label _countBadgeLabel;
        private Button _backButton;

        private readonly Dictionary<ShowcaseFilter, Button> _filterButtons = new Dictionary<ShowcaseFilter, Button>(5);
        private ScrollView _catalogScroll;
        private readonly List<CardRefs> _cardRefs = new List<CardRefs>(16);

        private VisualElement _viewport;
        private Image _stageImage;
        private Label _stageHintLabel;
        private Button _modeGroundBtn;
        private Button _modeFlightBtn;
        private Button _speedIdleBtn;
        private Button _speedGallopBtn;
        private Button _speedTurboBtn;
        private Button _spinToggleBtn;
        private Button _resetCamBtn;

        private Label _inspNameLabel;
        private Label _inspRoleLabel;
        private VisualElement _inspTagsRow;
        private Label _inspArchetypeChip;
        private Label _inspSpecialtyChip;
        private Label _inspWingOrMagicChip;
        private VisualElement _vfxBox;
        private Label _vfxTitleLabel;
        private Label _vfxDescLabel;

        private StatBarRefs _statGroundSpeed;
        private StatBarRefs _statFlightSpeed;
        private StatBarRefs _statFlightAltitude;
        private StatBarRefs _statMaxTilt;
        private StatBarRefs _statTransition;

        private Button _equipBtn;
        private Button _testBtn;

        private static readonly Dictionary<string, AudioClip> PreviewSfxCache =
            new Dictionary<string, AudioClip>(StringComparer.Ordinal);

        private readonly Dictionary<string, Texture2D> _iconCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private readonly List<MountDefinition> _filteredMounts = new List<MountDefinition>(16);

        private AudioSource _previewAudioSource;
        private float _nextSignaturePreviewTime = -10f;
        private float _nextModePreviewTime = -10f;
        private float _nextEquipPreviewTime = -10f;

        private ShowcaseFilter _activeFilter = ShowcaseFilter.All;
        private string _selectedMountId = string.Empty;
        private string _selectedCharacterUnitId = string.Empty;
        private VisualElement _characterSelectorRow;
        private readonly Dictionary<string, Button> _characterChipButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private string _lastCharacterRosterKey = string.Empty;
        private bool _isFlightPreview;
        private float _previewSpeedNorm = PreviewSpeedGallop;

        private bool _isDraggingStage;
        private Vector2 _lastPointerPos;

        private GameLanguage _lastLanguage = (GameLanguage)(-1);
        private int _lastCatalogCount = -1;
        private string _lastEquippedId = string.Empty;
        private bool _lastAutoSpinState;
        private bool _hasObservedSpinState;
        private int _lastStageViewportWidth;
        private int _lastStageViewportHeight;
        private bool _isInitialized;

        public void Initialize(UIThemeAndPanelManager themeManager, MountShowcase3DStage stage, GameSession session = null, bool deferBuild = false)
        {
            _themeManager = themeManager;
            if (_stage != stage)
            {
                _lastStageViewportWidth = 0;
                _lastStageViewportHeight = 0;
            }
            _stage = stage;
            _session = session;
            _lastEquippedId = ResolveEquippedMountId();

            if (deferBuild)
                return;

            EnsurePanelBuiltCore(refreshState: true);
        }

        public void EnsurePanelBuilt()
        {
            EnsurePanelBuiltCore(refreshState: true);
        }

        private void EnsurePanelBuiltCore(bool refreshState)
        {
            if (!_isInitialized)
            {
                BuildUi();
                _isInitialized = true;
            }
            else if (_stageImage != null)
            {
                _stageImage.image = _stage != null ? _stage.OutputTexture : null;
            }

            if (_themeManager != null && _root != null)
            {
                _themeManager.RegisterPanel(ExclusivePanelId.MountShowcase, _root);
            }

            if (refreshState)
            {
                RefreshLocalizedStaticText();
                RefreshCharacterSelectorRow();
                RefreshCatalog();
                SyncControlButtonStates();
                SyncInspector();
            }
        }

        public void SetSession(GameSession session)
        {
            _session = session;
            _lastCharacterRosterKey = string.Empty;
            _lastEquippedId = ResolveEquippedMountId();
            if (!_isInitialized)
                return;

            RefreshLocalizedStaticText();
            RefreshCharacterSelectorRow();
            RefreshCatalog();
            SyncInspector();
        }

        public void RefreshCatalog()
        {
            if (_catalogScroll == null)
                return;

            IReadOnlyList<MountDefinition> allMounts = MountCatalog.All;
            int totalCount = allMounts != null ? allMounts.Count : 0;
            _lastCatalogCount = totalCount;

            _filteredMounts.Clear();
            for (int i = 0; i < totalCount; i++)
            {
                MountDefinition def = allMounts[i];
                if (def == null || string.IsNullOrEmpty(def.Id))
                    continue;

                if (MatchesFilter(def, _activeFilter))
                    _filteredMounts.Add(def);
            }

            if (_countBadgeLabel != null)
            {
                _countBadgeLabel.text = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}/{1}",
                    _filteredMounts.Count,
                    totalCount);
            }

            string equippedId = ResolveEquippedMountId();
            _lastEquippedId = equippedId;

            if (string.IsNullOrEmpty(_selectedMountId) || MountCatalog.Get(_selectedMountId) == null)
            {
                if (!string.IsNullOrEmpty(equippedId) && MountCatalog.Get(equippedId) != null)
                    _selectedMountId = equippedId;
                else if (_filteredMounts.Count > 0)
                    _selectedMountId = _filteredMounts[0].Id;
                else if (totalCount > 0 && allMounts[0] != null)
                    _selectedMountId = allMounts[0].Id;
            }

            _catalogScroll.Clear();
            _cardRefs.Clear();

            GameLanguage lang = ResolveLanguage();
            for (int i = 0; i < _filteredMounts.Count; i++)
            {
                MountDefinition def = _filteredMounts[i];
                MountVfxProfile profile = MountVfxProfileCatalog.GetForMount(def.Id);
                CardRefs card = CreateMountCard(def, profile, lang, equippedId);
                _cardRefs.Add(card);
                _catalogScroll.Add(card.RootButton);
            }

            UpdateCardSelectionVisuals();
            UpdateFilterButtonVisuals();
        }

        public void OpenShowcase(string initialMountId = null)
        {
            EnsurePanelBuiltCore(refreshState: false);
            RefreshCharacterSelectorRow();

            MountDefinition resolved = ResolveInitialMount(initialMountId);
            if (resolved != null)
            {
                if (!MatchesFilter(resolved, _activeFilter))
                    _activeFilter = ShowcaseFilter.All;

                _selectedMountId = resolved.Id;
                _isFlightPreview = resolved.IsAirSpecialist;
            }

            if (_stage != null)
            {
                _stage.Initialize();
                SyncStageViewportSize();
                if (!string.IsNullOrEmpty(_selectedMountId))
                    _stage.SelectMount(_selectedMountId, _isFlightPreview, _previewSpeedNorm, snapCameraAndMode: true);
                _stage.SetStageVisible(true);
                if (_stageImage != null)
                    _stageImage.image = _stage.OutputTexture;
                _lastAutoSpinState = _stage.IsAutoSpinning;
                _hasObservedSpinState = true;
            }

            RefreshLocalizedStaticText();
            RefreshCatalog();
            SyncControlButtonStates();
            SyncInspector();

            _themeManager?.OpenExclusive(ExclusivePanelId.MountShowcase);
        }

        private void Update()
        {
            if (!_isInitialized || _root == null)
                return;

            bool isOpen = _themeManager == null || _themeManager.IsPanelOpen(ExclusivePanelId.MountShowcase);
            if (!isOpen)
                return;

            if (_stage != null)
            {
                SyncStageViewportSize();

                bool spinning = _stage.IsAutoSpinning;
                if (!_hasObservedSpinState || spinning != _lastAutoSpinState)
                {
                    _lastAutoSpinState = spinning;
                    _hasObservedSpinState = true;
                    UpdateSpinToggleVisual(spinning);
                }
            }

            GameLanguage lang = ResolveLanguage();
            if (lang != _lastLanguage)
            {
                RefreshLocalizedStaticText();
                RefreshCharacterSelectorRow();
                RefreshCatalog();
                SyncInspector();
                return;
            }

            string rosterKey = BuildCharacterRosterKey();
            if (!string.Equals(rosterKey, _lastCharacterRosterKey, StringComparison.Ordinal))
            {
                RefreshCharacterSelectorRow();
            }

            int catalogCount = MountCatalog.All != null ? MountCatalog.All.Count : 0;
            string equippedId = ResolveEquippedMountId();
            if (catalogCount != _lastCatalogCount)
            {
                RefreshCatalog();
                SyncInspector();
            }
            else if (!string.Equals(equippedId, _lastEquippedId, StringComparison.OrdinalIgnoreCase))
            {
                _lastEquippedId = equippedId;
                UpdateCardEquippedBadges(equippedId);
                UpdateEquipButtonState(equippedId);
            }
        }

        private void BuildUi()
        {
            _root = new VisualElement { name = "MountShowcaseRoot" };
            _root.AddToClassList("mount-showcase-root");

            StyleSheet sheet = Resources.Load<StyleSheet>(StyleSheetResource);
            if (sheet != null && !_root.styleSheets.Contains(sheet))
                _root.styleSheets.Add(sheet);

            BuildHeader(_root);
            BuildCharacterSelectorRow(_root);

            var body = new VisualElement { name = "MountShowcaseBody" };
            body.AddToClassList("mount-showcase-body");
            _root.Add(body);

            BuildLeftRail(body);
            BuildCenterStage(body);
            BuildRightInspector(body);
        }

        private void BuildHeader(VisualElement parent)
        {
            var header = new VisualElement { name = "MountShowcaseHeader" };
            header.AddToClassList("mount-showcase-header");
            parent.Add(header);

            var titleGroup = new VisualElement { name = "MountShowcaseTitleGroup" };
            titleGroup.style.flexDirection = FlexDirection.Row;
            titleGroup.style.alignItems = Align.Center;
            titleGroup.style.flexShrink = 0;
            header.Add(titleGroup);

            _titleLabel = CreateGuardedLabel("MONTARIAS", "mount-showcase-title", "MountShowcaseTitle");
            titleGroup.Add(_titleLabel);

            _countBadgeLabel = CreateGuardedLabel("0/0", "mount-showcase-count-badge", "MountShowcaseCountBadge");
            titleGroup.Add(_countBadgeLabel);

            var filterRow = new VisualElement { name = "MountShowcaseFilterRow" };
            filterRow.AddToClassList("mount-showcase-filter-row");
            header.Add(filterRow);

            _filterButtons.Clear();
            AddFilterButton(filterRow, ShowcaseFilter.All, "MountShowcaseFilterAll");
            AddFilterButton(filterRow, ShowcaseFilter.Ground, "MountShowcaseFilterGround");
            AddFilterButton(filterRow, ShowcaseFilter.Air, "MountShowcaseFilterAir");
            AddFilterButton(filterRow, ShowcaseFilter.Wings, "MountShowcaseFilterWings");
            AddFilterButton(filterRow, ShowcaseFilter.MagicGround, "MountShowcaseFilterMagicGround");

            _backButton = CreateGuardedButton("Voltar ao Menu", "mount-showcase-back-btn", "MountShowcaseBackBtn", () =>
            {
                OnCloseRequested?.Invoke();
            });
            header.Add(_backButton);
        }

        private void BuildCharacterSelectorRow(VisualElement parent)
        {
            _characterSelectorRow = new VisualElement { name = "MountShowcaseCharacterRow" };
            _characterSelectorRow.style.flexDirection = FlexDirection.Row;
            _characterSelectorRow.style.alignItems = Align.Center;
            _characterSelectorRow.style.justifyContent = Justify.FlexStart;
            _characterSelectorRow.style.flexWrap = Wrap.Wrap;
            _characterSelectorRow.style.flexShrink = 0f;
            _characterSelectorRow.style.width = Length.Percent(100f);
            _characterSelectorRow.style.minHeight = 36f;
            _characterSelectorRow.style.paddingLeft = 22f;
            _characterSelectorRow.style.paddingRight = 22f;
            _characterSelectorRow.style.paddingTop = 4f;
            _characterSelectorRow.style.paddingBottom = 4f;
            _characterSelectorRow.style.backgroundColor = new Color(0.031f, 0.031f, 0.031f, 1f);
            _characterSelectorRow.style.borderBottomWidth = 1f;
            _characterSelectorRow.style.borderBottomColor = new Color(0.133f, 0.133f, 0.133f, 1f);
            _characterSelectorRow.style.display = DisplayStyle.None;
            parent.Add(_characterSelectorRow);
        }

        private void RefreshCharacterSelectorRow()
        {
            if (_characterSelectorRow == null)
                return;

            List<CombatUnitState> roster = CollectRosterUnits();
            _lastCharacterRosterKey = BuildCharacterRosterKey(roster);
            _characterSelectorRow.Clear();
            _characterChipButtons.Clear();

            if (roster.Count == 0)
            {
                _characterSelectorRow.style.display = DisplayStyle.None;
                return;
            }

            _characterSelectorRow.style.display = DisplayStyle.Flex;

            CombatUnitState selected = ResolveSelectedUnit(out _);
            if (selected != null && !string.IsNullOrWhiteSpace(selected.UnitId))
                _selectedCharacterUnitId = selected.UnitId.Trim();

            GameLanguage lang = ResolveLanguage();
            string labelText = MountLocalization.Get(lang, "mount.showcase.party_label", "PERSONAGEM:", "CHARACTER:");
            Label rowLabel = CreateGuardedLabel(labelText, "mount-showcase-card-meta", "MountShowcaseCharacterLabel");
            rowLabel.style.fontSize = 10f;
            rowLabel.style.color = new Color(0.65f, 0.635f, 0.604f, 1f);
            rowLabel.style.marginRight = 8f;
            rowLabel.style.flexShrink = 0f;
            rowLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _characterSelectorRow.Add(rowLabel);

            int activeCount = (_session != null && _session.PlayerSquad != null) ? _session.PlayerSquad.Count : 0;
            for (int i = 0; i < roster.Count; i++)
            {
                CombatUnitState unit = roster[i];
                if (unit == null)
                    continue;

                string unitId = !string.IsNullOrWhiteSpace(unit.UnitId) ? unit.UnitId.Trim() : string.Empty;
                if (string.IsNullOrEmpty(unitId))
                    continue;

                bool isActiveSquad = IsUnitInPlayerSquad(unitId, activeCount);
                string shortName = FormatCharacterDisplayName(unit, i);
                string chipText = isActiveSquad ? shortName : (shortName + " [R]");

                string capturedId = unitId;
                Button chip = CreateGuardedButton(
                    chipText,
                    "mount-showcase-filter-btn",
                    "MountShowcaseCharChip_" + unitId,
                    () => SelectCharacterUnit(capturedId));
                chip.style.height = 24f;
                chip.style.minHeight = 22f;
                chip.style.paddingLeft = 10f;
                chip.style.paddingRight = 10f;
                chip.style.marginRight = 6f;
                chip.style.marginTop = 2f;
                chip.style.marginBottom = 2f;
                chip.style.fontSize = 10f;
                chip.style.borderTopLeftRadius = 12f;
                chip.style.borderTopRightRadius = 12f;
                chip.style.borderBottomLeftRadius = 12f;
                chip.style.borderBottomRightRadius = 12f;
                chip.style.borderTopWidth = 1f;
                chip.style.borderBottomWidth = 1f;
                chip.style.borderLeftWidth = 1f;
                chip.style.borderRightWidth = 1f;
                _characterChipButtons[unitId] = chip;
                _characterSelectorRow.Add(chip);
            }

            UpdateCharacterChipVisuals();
        }

        private void SelectCharacterUnit(string unitId)
        {
            if (string.IsNullOrWhiteSpace(unitId))
                return;

            _selectedCharacterUnitId = unitId.Trim();
            UpdateCharacterChipVisuals();

            string currentId = ResolveEquippedMountId();
            _lastEquippedId = currentId;
            UpdateCardEquippedBadges(currentId);
            UpdateEquipButtonState(currentId);

            if (!string.IsNullOrEmpty(currentId) && MountCatalog.Get(currentId) != null)
            {
                SelectMount(currentId);
            }
            else
            {
                SyncInspector();
            }
        }

        private void UpdateCharacterChipVisuals()
        {
            CombatUnitState selected = ResolveSelectedUnit(out _);
            string selectedId = selected != null && !string.IsNullOrWhiteSpace(selected.UnitId)
                ? selected.UnitId.Trim()
                : _selectedCharacterUnitId;

            Color activeBg = new Color(0.094f, 0.082f, 0.047f, 1f);
            Color idleBg = new Color(0.071f, 0.071f, 0.071f, 1f);
            Color activeBorder = new Color(0.831f, 0.686f, 0.216f, 1f);
            Color idleBorder = new Color(0.165f, 0.165f, 0.165f, 1f);
            Color activeText = new Color(0.898f, 0.773f, 0.392f, 1f);
            Color idleText = new Color(0.651f, 0.635f, 0.604f, 1f);

            foreach (KeyValuePair<string, Button> kv in _characterChipButtons)
            {
                Button chip = kv.Value;
                if (chip == null)
                    continue;

                bool isSelected = !string.IsNullOrEmpty(selectedId)
                    && string.Equals(kv.Key, selectedId, StringComparison.OrdinalIgnoreCase);
                SetClassEnabled(chip, "mount-showcase-filter-btn--active", isSelected);
                chip.style.backgroundColor = isSelected ? activeBg : idleBg;
                Color border = isSelected ? activeBorder : idleBorder;
                chip.style.borderTopColor = border;
                chip.style.borderBottomColor = border;
                chip.style.borderLeftColor = border;
                chip.style.borderRightColor = border;
                chip.style.color = isSelected ? activeText : idleText;
            }
        }

        private List<CombatUnitState> CollectRosterUnits()
        {
            var result = new List<CombatUnitState>(8);
            if (_session == null)
                return result;

            AppendUniqueUnits(result, _session.PlayerSquad);
            AppendUniqueUnits(result, _session.ReserveSquad);
            return result;
        }

        private static void AppendUniqueUnits(List<CombatUnitState> target, List<CombatUnitState> source)
        {
            if (source == null)
                return;

            for (int i = 0; i < source.Count; i++)
            {
                CombatUnitState unit = source[i];
                if (unit == null)
                    continue;

                bool duplicate = false;
                for (int j = 0; j < target.Count; j++)
                {
                    CombatUnitState existing = target[j];
                    if (ReferenceEquals(existing, unit))
                    {
                        duplicate = true;
                        break;
                    }
                    if (!string.IsNullOrWhiteSpace(unit.UnitId)
                        && !string.IsNullOrWhiteSpace(existing.UnitId)
                        && string.Equals(existing.UnitId.Trim(), unit.UnitId.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (!duplicate)
                    target.Add(unit);
            }
        }

        private CombatUnitState ResolveSelectedUnit(out int squadIndex)
        {
            squadIndex = 0;
            if (_session == null)
                return null;

            List<CombatUnitState> roster = CollectRosterUnits();
            if (roster.Count == 0)
                return null;

            if (!string.IsNullOrWhiteSpace(_selectedCharacterUnitId))
            {
                string targetId = _selectedCharacterUnitId.Trim();
                for (int i = 0; i < roster.Count; i++)
                {
                    CombatUnitState u = roster[i];
                    if (u != null && !string.IsNullOrWhiteSpace(u.UnitId)
                        && string.Equals(u.UnitId.Trim(), targetId, StringComparison.OrdinalIgnoreCase))
                    {
                        squadIndex = ResolveSquadIndex(u, i);
                        return u;
                    }
                }
            }

            if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
            {
                squadIndex = 0;
                return _session.PlayerSquad[0];
            }

            squadIndex = ResolveSquadIndex(roster[0], 0);
            return roster[0];
        }

        private int ResolveSquadIndex(CombatUnitState unit, int fallbackRosterIndex)
        {
            if (_session != null && _session.PlayerSquad != null && unit != null)
            {
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    CombatUnitState active = _session.PlayerSquad[i];
                    if (active == null)
                        continue;
                    if (ReferenceEquals(active, unit))
                        return i;
                    if (!string.IsNullOrWhiteSpace(unit.UnitId)
                        && !string.IsNullOrWhiteSpace(active.UnitId)
                        && string.Equals(active.UnitId.Trim(), unit.UnitId.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return i;
                    }
                }
            }

            return fallbackRosterIndex;
        }

        private bool IsUnitInPlayerSquad(string unitId, int playerSquadCount)
        {
            if (_session == null || _session.PlayerSquad == null || playerSquadCount <= 0 || string.IsNullOrEmpty(unitId))
                return false;

            for (int i = 0; i < playerSquadCount; i++)
            {
                CombatUnitState u = _session.PlayerSquad[i];
                if (u != null && !string.IsNullOrWhiteSpace(u.UnitId)
                    && string.Equals(u.UnitId.Trim(), unitId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private string BuildCharacterRosterKey()
        {
            return BuildCharacterRosterKey(CollectRosterUnits());
        }

        private string BuildCharacterRosterKey(List<CombatUnitState> roster)
        {
            if (roster == null || roster.Count == 0)
                return string.Empty;

            int activeCount = (_session != null && _session.PlayerSquad != null) ? _session.PlayerSquad.Count : 0;
            var sb = new System.Text.StringBuilder(128);
            sb.Append(activeCount).Append('|');
            for (int i = 0; i < roster.Count; i++)
            {
                CombatUnitState u = roster[i];
                if (u == null)
                    continue;
                sb.Append(u.UnitId ?? string.Empty).Append(':').Append(u.Name ?? string.Empty).Append('|');
            }
            return sb.ToString();
        }

        private static string FormatCharacterDisplayName(CombatUnitState unit, int index)
        {
            string raw = unit != null ? unit.Name : null;
            if (string.IsNullOrWhiteSpace(raw))
                raw = (unit != null && !string.IsNullOrWhiteSpace(unit.UnitId)) ? unit.UnitId : ("Hero " + (index + 1));

            string clean = raw.Trim();
            if (string.Equals(clean, "Koor", StringComparison.OrdinalIgnoreCase))
                clean = "Korr";
            else if (clean.Contains("Valerius Koor"))
                clean = clean.Replace("Valerius Koor", "Valerius Korr");
            return clean;
        }

        private void AddFilterButton(VisualElement parent, ShowcaseFilter filter, string elementName)
        {
            Button btn = CreateGuardedButton(string.Empty, "mount-showcase-filter-btn", elementName, () =>
            {
                if (_activeFilter == filter)
                    return;
                _activeFilter = filter;
                RefreshCatalog();
                EnsureSelectedMountInFilteredList();
            });
            _filterButtons[filter] = btn;
            parent.Add(btn);
        }

        private void BuildLeftRail(VisualElement parent)
        {
            var rail = new VisualElement { name = "MountShowcaseRail" };
            rail.AddToClassList("mount-showcase-rail");
            parent.Add(rail);

            _catalogScroll = new ScrollView(ScrollViewMode.Vertical) { name = "MountShowcaseScroll" };
            _catalogScroll.AddToClassList("mount-showcase-scroll");
            _catalogScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            rail.Add(_catalogScroll);
        }

        private void BuildCenterStage(VisualElement parent)
        {
            var stageCol = new VisualElement { name = "MountShowcaseStageCol" };
            stageCol.AddToClassList("mount-showcase-stage-col");
            parent.Add(stageCol);

            _viewport = new VisualElement { name = "MountShowcaseViewport" };
            _viewport.AddToClassList("mount-showcase-viewport");
            _viewport.pickingMode = PickingMode.Position;
            _viewport.RegisterCallback<GeometryChangedEvent>(_ => SyncStageViewportSize());
            stageCol.Add(_viewport);

            _stageImage = new Image
            {
                name = "MountShowcaseStageImage",
                image = _stage != null ? _stage.OutputTexture : null,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Position
            };
            _stageImage.AddToClassList("mount-showcase-stage-image");
            RegisterStageInputCallbacks(_stageImage);
            _viewport.Add(_stageImage);

            _stageHintLabel = CreateGuardedLabel(string.Empty, "mount-showcase-stage-hint", "MountShowcaseStageHint");
            _stageHintLabel.pickingMode = PickingMode.Ignore;
            _viewport.Add(_stageHintLabel);

            var controlsBar = new VisualElement { name = "MountShowcaseControlsBar" };
            controlsBar.AddToClassList("mount-showcase-controls-bar");
            stageCol.Add(controlsBar);

            _modeGroundBtn = CreateGuardedButton("TERRA", "mount-showcase-ctrl-btn", "MountShowcaseModeGroundBtn", () =>
            {
                SetPreviewFlightMode(false);
            });
            _modeFlightBtn = CreateGuardedButton("VOO", "mount-showcase-ctrl-btn", "MountShowcaseModeFlightBtn", () =>
            {
                SetPreviewFlightMode(true);
            });
            controlsBar.Add(_modeGroundBtn);
            controlsBar.Add(_modeFlightBtn);

            controlsBar.Add(CreateControlDivider());

            _speedIdleBtn = CreateGuardedButton("PARADO", "mount-showcase-ctrl-btn", "MountShowcaseSpeedIdleBtn", () =>
            {
                SetPreviewSpeed(PreviewSpeedIdle);
            });
            _speedGallopBtn = CreateGuardedButton("GALOPE", "mount-showcase-ctrl-btn", "MountShowcaseSpeedGallopBtn", () =>
            {
                SetPreviewSpeed(PreviewSpeedGallop);
            });
            _speedTurboBtn = CreateGuardedButton("TURBO", "mount-showcase-ctrl-btn", "MountShowcaseSpeedTurboBtn", () =>
            {
                SetPreviewSpeed(PreviewSpeedTurbo);
            });
            controlsBar.Add(_speedIdleBtn);
            controlsBar.Add(_speedGallopBtn);
            controlsBar.Add(_speedTurboBtn);

            controlsBar.Add(CreateControlDivider());

            _spinToggleBtn = CreateGuardedButton("GIRAR 360", "mount-showcase-ctrl-btn", "MountShowcaseSpinToggleBtn", () =>
            {
                if (_stage == null)
                    return;
                _stage.ToggleAutoSpin();
                _lastAutoSpinState = _stage.IsAutoSpinning;
                _hasObservedSpinState = true;
                UpdateSpinToggleVisual(_lastAutoSpinState);
            });
            controlsBar.Add(_spinToggleBtn);

            _resetCamBtn = CreateGuardedButton("RESET", "mount-showcase-ctrl-btn", "MountShowcaseResetCamBtn", () =>
            {
                _stage?.ResetCamera(snapImmediately: false, pauseSpinSeconds: 1.0f);
            });
            controlsBar.Add(_resetCamBtn);
        }

        private void BuildRightInspector(VisualElement parent)
        {
            var inspector = new VisualElement { name = "MountShowcaseInspector" };
            inspector.AddToClassList("mount-showcase-inspector");
            parent.Add(inspector);

            var detailsWrap = new VisualElement { name = "MountShowcaseInspectorDetails" };
            detailsWrap.style.flexDirection = FlexDirection.Column;
            detailsWrap.style.alignItems = Align.Stretch;
            detailsWrap.style.flexShrink = 1;
            inspector.Add(detailsWrap);

            _inspNameLabel = CreateGuardedLabel(string.Empty, "mount-showcase-insp-name", "MountShowcaseInspName");
            detailsWrap.Add(_inspNameLabel);

            _inspRoleLabel = CreateGuardedLabel(string.Empty, "mount-showcase-insp-role", "MountShowcaseInspRole");
            detailsWrap.Add(_inspRoleLabel);

            _inspTagsRow = new VisualElement { name = "MountShowcaseInspTags" };
            _inspTagsRow.AddToClassList("mount-showcase-insp-tags");
            detailsWrap.Add(_inspTagsRow);

            _inspArchetypeChip = CreateGuardedLabel(string.Empty, "mount-showcase-card-badge", "MountShowcaseChipArchetype");
            _inspSpecialtyChip = CreateGuardedLabel(string.Empty, "mount-showcase-card-badge", "MountShowcaseChipSpecialty");
            _inspWingOrMagicChip = CreateGuardedLabel(string.Empty, "mount-showcase-card-badge", "MountShowcaseChipWingOrMagic");
            _inspTagsRow.Add(_inspArchetypeChip);
            _inspTagsRow.Add(_inspSpecialtyChip);
            _inspTagsRow.Add(_inspWingOrMagicChip);

            _vfxBox = new VisualElement { name = "MountShowcaseVfxBox" };
            _vfxBox.AddToClassList("mount-showcase-vfx-box");
            detailsWrap.Add(_vfxBox);

            _vfxTitleLabel = CreateGuardedLabel(string.Empty, "mount-showcase-vfx-title", "MountShowcaseVfxTitle");
            _vfxDescLabel = CreateGuardedLabel(string.Empty, "mount-showcase-vfx-desc", "MountShowcaseVfxDesc");
            _vfxBox.Add(_vfxTitleLabel);
            _vfxBox.Add(_vfxDescLabel);

            _statGroundSpeed = CreateStatRow(detailsWrap, "MountShowcaseStatGround", false);
            _statFlightSpeed = CreateStatRow(detailsWrap, "MountShowcaseStatFlight", false);
            _statFlightAltitude = CreateStatRow(detailsWrap, "MountShowcaseStatAltitude", false);
            _statMaxTilt = CreateStatRow(detailsWrap, "MountShowcaseStatTilt", false);
            _statTransition = CreateStatRow(detailsWrap, "MountShowcaseStatTransition", false);

            var ctaCol = new VisualElement { name = "MountShowcaseCtaCol" };
            ctaCol.AddToClassList("mount-showcase-cta-col");
            inspector.Add(ctaCol);

            _equipBtn = CreateGuardedButton("EQUIPAR", "mount-showcase-btn-equip", "MountShowcaseEquipBtn", HandleEquipClicked);
            _testBtn = CreateGuardedButton("TESTAR EM CAMPO", "mount-showcase-btn-test", "MountShowcaseTestBtn", HandleTestInFieldClicked);
            ctaCol.Add(_equipBtn);
            ctaCol.Add(_testBtn);
        }

        private StatBarRefs CreateStatRow(VisualElement parent, string namePrefix, bool goldFill)
        {
            var row = new VisualElement { name = namePrefix + "Row" };
            row.AddToClassList("mount-showcase-stat-row");

            Label label = CreateGuardedLabel(string.Empty, "mount-showcase-stat-label", namePrefix + "Label");
            row.Add(label);

            var track = new VisualElement { name = namePrefix + "Track" };
            track.AddToClassList("mount-showcase-stat-track");
            var fill = new VisualElement { name = namePrefix + "Fill" };
            fill.AddToClassList("mount-showcase-stat-fill");
            if (goldFill)
                fill.AddToClassList("mount-showcase-stat-fill--gold");
            fill.style.width = Length.Percent(0f);
            track.Add(fill);
            row.Add(track);

            Label val = CreateGuardedLabel("0", "mount-showcase-stat-val", namePrefix + "Value");
            row.Add(val);

            parent.Add(row);
            return new StatBarRefs
            {
                TitleLabel = label,
                FillElement = fill,
                ValueLabel = val
            };
        }

        private CardRefs CreateMountCard(MountDefinition def, MountVfxProfile profile, GameLanguage lang, string equippedId)
        {
            string mountId = def.Id;
            var btn = new Button(() => SelectMount(mountId))
            {
                name = "MountCard_" + mountId,
                text = string.Empty
            };
            btn.AddToClassList("mount-showcase-card");
            btn.AddToClassList(StyledGuardClass);

            var iconBox = new VisualElement { pickingMode = PickingMode.Ignore };
            iconBox.AddToClassList("mount-showcase-card-icon");
            Texture2D iconTex = LoadMountIcon(def);
            if (iconTex != null)
            {
                var iconImg = new Image
                {
                    image = iconTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                iconBox.Add(iconImg);
            }
            btn.Add(iconBox);

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("mount-showcase-card-info");
            btn.Add(info);

            Label nameLbl = CreateGuardedLabel(ResolveMountName(def, lang), "mount-showcase-card-name", "MountCardName_" + mountId);
            nameLbl.pickingMode = PickingMode.Ignore;
            info.Add(nameLbl);

            string groundTag = MountLocalization.Get(lang, "mount.tag.ground_spec", "TERRA", "GROUND");
            string airTag = MountLocalization.Get(lang, "mount.tag.air_spec", "AR", "AIR");
            string metaText = string.Format(
                CultureInfo.InvariantCulture,
                "{0} {1:0} | {2} {3:0} m/s",
                groundTag,
                def.GroundSpeedMetersPerSec,
                airTag,
                def.FlightSpeedMetersPerSec);
            Label metaLbl = CreateGuardedLabel(metaText, "mount-showcase-card-meta", "MountCardMeta_" + mountId);
            metaLbl.pickingMode = PickingMode.Ignore;
            info.Add(metaLbl);

            var badgeRow = new VisualElement { pickingMode = PickingMode.Ignore };
            badgeRow.style.flexDirection = FlexDirection.Row;
            badgeRow.style.flexWrap = Wrap.Wrap;
            badgeRow.style.alignItems = Align.Center;
            info.Add(badgeRow);

            string specBadgeText = def.IsAirSpecialist ? airTag : groundTag;
            Label specBadge = CreateGuardedLabel(specBadgeText, "mount-showcase-card-badge", "MountCardSpec_" + mountId);
            if (def.IsAirSpecialist)
                specBadge.AddToClassList("mount-showcase-card-badge--air");
            specBadge.style.marginRight = 5f;
            specBadge.style.marginBottom = 2f;
            specBadge.pickingMode = PickingMode.Ignore;
            badgeRow.Add(specBadge);

            bool hasWings = profile != null && profile.HasWings;
            string traitText = hasWings
                ? MountLocalization.Get(lang, "mount.tag.winged", "ASAS", "WINGS")
                : MountLocalization.Get(lang, "mount.tag.magic_ground", "CHÃO MÁGICO", "MAGIC GROUND");
            Label traitBadge = CreateGuardedLabel(traitText, "mount-showcase-card-badge", "MountCardTrait_" + mountId);
            traitBadge.AddToClassList(hasWings ? "mount-showcase-card-badge--air" : "mount-showcase-card-badge--magic");
            traitBadge.style.marginRight = 5f;
            traitBadge.style.marginBottom = 2f;
            traitBadge.pickingMode = PickingMode.Ignore;
            badgeRow.Add(traitBadge);

            bool isEquipped = string.Equals(mountId, equippedId, StringComparison.OrdinalIgnoreCase);
            string eqText = MountLocalization.Get(lang, "mount.hud.equipped", "Equipada", "Equipped").ToUpperInvariant();
            Label eqBadge = CreateGuardedLabel(eqText, "mount-showcase-card-badge", "MountCardEquipped_" + mountId);
            eqBadge.style.marginBottom = 2f;
            Color eqBorder = new Color(0.83f, 0.69f, 0.22f, 0.65f);
            eqBadge.style.borderTopColor = eqBorder;
            eqBadge.style.borderBottomColor = eqBorder;
            eqBadge.style.borderLeftColor = eqBorder;
            eqBadge.style.borderRightColor = eqBorder;
            eqBadge.style.color = new Color(0.90f, 0.77f, 0.39f, 1f);
            eqBadge.style.display = isEquipped ? DisplayStyle.Flex : DisplayStyle.None;
            eqBadge.pickingMode = PickingMode.Ignore;
            badgeRow.Add(eqBadge);

            return new CardRefs
            {
                MountId = mountId,
                RootButton = btn,
                NameLabel = nameLbl,
                MetaLabel = metaLbl,
                EquippedLabel = eqBadge
            };
        }

        private void RegisterStageInputCallbacks(Image target)
        {
            target.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 && evt.button != 1)
                    return;
                _isDraggingStage = true;
                _lastPointerPos = evt.position;
                target.CapturePointer(evt.pointerId);
                evt.StopPropagation();
            });

            target.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_isDraggingStage)
                    return;
                Vector2 cur = evt.position;
                Vector2 delta = cur - _lastPointerPos;
                _lastPointerPos = cur;
                _stage?.AddOrbitDelta(delta.x, delta.y);
                evt.StopPropagation();
            });

            target.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!_isDraggingStage)
                    return;
                _isDraggingStage = false;
                if (target.HasPointerCapture(evt.pointerId))
                    target.ReleasePointer(evt.pointerId);
                evt.StopPropagation();
            });

            target.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                _isDraggingStage = false;
            });

            target.RegisterCallback<WheelEvent>(evt =>
            {
                _stage?.AddZoomDelta(evt.delta.y);
                evt.StopPropagation();
            });
        }

        private void SyncStageViewportSize()
        {
            if (_stage == null)
                return;

            if (_viewport != null && _stage.OutputTexture != null)
            {
                Rect rect = _viewport.contentRect;
                if (!float.IsNaN(rect.width) && !float.IsNaN(rect.height)
                    && !float.IsInfinity(rect.width) && !float.IsInfinity(rect.height))
                {
                    int w = Mathf.RoundToInt(rect.width);
                    int h = Mathf.RoundToInt(rect.height);
                    if (w > 64 && h > 64 && (w != _lastStageViewportWidth || h != _lastStageViewportHeight))
                    {
                        _lastStageViewportWidth = w;
                        _lastStageViewportHeight = h;
                        _stage.UpdateViewportSize(w, h);
                    }
                }
            }

            if (_stageImage != null && _stageImage.image != _stage.OutputTexture)
                _stageImage.image = _stage.OutputTexture;
        }

        private void SelectMount(string mountId)
        {
            MountDefinition def = MountCatalog.Get(mountId);
            if (def == null)
                return;

            _selectedMountId = def.Id;
            if (_stage != null)
            {
                _stage.SelectMount(def.Id, _isFlightPreview, _previewSpeedNorm);
                if (_stageImage != null && _stageImage.image != _stage.OutputTexture)
                    _stageImage.image = _stage.OutputTexture;
            }

            UpdateCardSelectionVisuals();
            SyncInspector();
            PlayPreviewSfx(
                MountAudioCatalog.GetSignaturePath(def.Id),
                SignaturePreviewVolumeScale,
                SignaturePreviewCooldownSeconds,
                ref _nextSignaturePreviewTime);
        }

        private void EnsureSelectedMountInFilteredList()
        {
            if (_filteredMounts.Count == 0)
                return;

            for (int i = 0; i < _filteredMounts.Count; i++)
            {
                if (string.Equals(_filteredMounts[i].Id, _selectedMountId, StringComparison.OrdinalIgnoreCase))
                    return;
            }

            SelectMount(_filteredMounts[0].Id);
        }

        private void SetPreviewFlightMode(bool flightMode)
        {
            bool changed = _isFlightPreview != flightMode;
            _isFlightPreview = flightMode;
            _stage?.SetTravelMode(flightMode);
            SyncControlButtonStates();
            SyncInspector();
            if (changed)
            {
                PlayPreviewSfx(
                    flightMode ? MountAudioCatalog.ModeToAir : MountAudioCatalog.ModeToGround,
                    ModePreviewVolumeScale,
                    ModePreviewCooldownSeconds,
                    ref _nextModePreviewTime);
            }
        }

        private void SetPreviewSpeed(float speed01)
        {
            _previewSpeedNorm = Mathf.Clamp01(speed01);
            _stage?.SetPreviewSpeed(_previewSpeedNorm);
            SyncControlButtonStates();
        }

        private void HandleEquipClicked()
        {
            if (string.IsNullOrEmpty(_selectedMountId))
                return;

            if (_session == null)
                return;

            CombatUnitState selectedUnit = ResolveSelectedUnit(out int squadIndex);
            bool equipped;
            if (selectedUnit == null || squadIndex == 0)
            {
                equipped = _session.EquipMount(_selectedMountId);
                if (!equipped)
                    return;
                PartyMountAssignmentRules.AssignMountToUnit(
                    _session.Inventory,
                    selectedUnit != null ? selectedUnit.UnitId : null,
                    _selectedMountId,
                    syncLegacyLeaderField: true);
            }
            else
            {
                _session.EnsureStarterMountsOwned();
                equipped = PartyMountAssignmentRules.AssignMountToUnit(
                    _session.Inventory,
                    selectedUnit.UnitId,
                    _selectedMountId,
                    syncLegacyLeaderField: false);
                if (!equipped)
                    return;
            }

            HeroMountRigController liveRig = FindFirstObjectByType<HeroMountRigController>();
            if (liveRig != null)
            {
                liveRig.EquipForUnit(selectedUnit, _selectedMountId);
            }

            string currentId = ResolveEquippedMountId();
            _lastEquippedId = currentId;
            UpdateCardEquippedBadges(currentId);
            UpdateEquipButtonState(currentId);
            PlayPreviewSfx(
                MountAudioCatalog.Equip,
                EquipPreviewVolumeScale,
                EquipPreviewCooldownSeconds,
                ref _nextEquipPreviewTime);
            OnMountEquipped?.Invoke(_selectedMountId);
        }

        private void HandleTestInFieldClicked()
        {
            string mountId = !string.IsNullOrEmpty(_selectedMountId)
                ? _selectedMountId
                : ResolveEquippedMountId();
            if (string.IsNullOrEmpty(mountId))
                return;

            OnTestInFieldRequested?.Invoke(mountId, _isFlightPreview);
        }

        private void RefreshLocalizedStaticText()
        {
            GameLanguage lang = ResolveLanguage();
            _lastLanguage = lang;

            if (_titleLabel != null)
                _titleLabel.text = MountLocalization.Get(lang, "mount.showcase.title", "MONTARIAS", "MOUNTS");

            if (_backButton != null)
                _backButton.text = MountLocalization.Get(lang, "mount.showcase.back_menu", "Voltar ao Menu", "Back to Menu");

            SetFilterButtonText(ShowcaseFilter.All, MountLocalization.Get(lang, "mount.showcase.filter_all", "Todas", "All"));
            SetFilterButtonText(ShowcaseFilter.Ground, MountLocalization.Get(lang, "mount.showcase.filter_ground", "Terra", "Ground"));
            SetFilterButtonText(ShowcaseFilter.Air, MountLocalization.Get(lang, "mount.showcase.filter_air", "Voo", "Air"));
            SetFilterButtonText(ShowcaseFilter.Wings, MountLocalization.Get(lang, "mount.showcase.filter_wings", "Asas", "Wings"));
            SetFilterButtonText(ShowcaseFilter.MagicGround, MountLocalization.Get(lang, "mount.showcase.filter_magic", "Chão Mágico", "Magic Ground"));

            if (_stageHintLabel != null)
            {
                _stageHintLabel.text = MountLocalization.Get(
                    lang,
                    "mount.showcase.stage_hint",
                    "Arraste para girar 360  |  Scroll para zoom",
                    "Drag to orbit 360  |  Scroll to zoom");
            }

            if (_modeGroundBtn != null)
                _modeGroundBtn.text = MountLocalization.Get(lang, "mount.tag.ground_spec", "TERRA", "GROUND");
            if (_modeFlightBtn != null)
                _modeFlightBtn.text = MountLocalization.Get(lang, "mount.hud.flight", "VOO", "FLIGHT").ToUpperInvariant();
            if (_speedIdleBtn != null)
                _speedIdleBtn.text = MountLocalization.Get(lang, "mount.showcase.speed_idle", "PARADO", "IDLE");
            if (_speedGallopBtn != null)
                _speedGallopBtn.text = MountLocalization.Get(lang, "mount.showcase.speed_gallop", "GALOPE", "GALLOP");
            if (_speedTurboBtn != null)
                _speedTurboBtn.text = MountLocalization.Get(lang, "mount.showcase.speed_turbo", "TURBO", "TURBO");

            if (_spinToggleBtn != null)
            {
                string spinLabel = MountLocalization.Get(lang, "mount.showcase.spin_360", "GIRAR 360", "SPIN 360");
                CosmicUi.SetButtonIconAndText(_spinToggleBtn, CosmicUi.IconUiOrbitSpin, spinLabel, 13f, 5f);
            }

            if (_resetCamBtn != null)
                _resetCamBtn.text = MountLocalization.Get(lang, "mount.showcase.reset_cam", "RESET", "RESET");

            if (_statGroundSpeed != null && _statGroundSpeed.TitleLabel != null)
                _statGroundSpeed.TitleLabel.text = MountLocalization.Get(lang, "mount.hud.ground_stat", "Vel. Terra", "Ground Speed");
            if (_statFlightSpeed != null && _statFlightSpeed.TitleLabel != null)
                _statFlightSpeed.TitleLabel.text = MountLocalization.Get(lang, "mount.hud.air_stat", "Vel. Ar", "Flight Speed");
            if (_statFlightAltitude != null && _statFlightAltitude.TitleLabel != null)
                _statFlightAltitude.TitleLabel.text = MountLocalization.Get(lang, "mount.showcase.stat_altitude", "Altitude Voo", "Flight Altitude");
            if (_statMaxTilt != null && _statMaxTilt.TitleLabel != null)
                _statMaxTilt.TitleLabel.text = MountLocalization.Get(lang, "mount.showcase.stat_tilt", "Inclinação", "Max Tilt");
            if (_statTransition != null && _statTransition.TitleLabel != null)
                _statTransition.TitleLabel.text = MountLocalization.Get(lang, "mount.showcase.stat_transition", "Transição", "Transition");

            if (_testBtn != null)
                _testBtn.text = MountLocalization.Get(lang, "mount.showcase.test_in_field", "TESTAR EM CAMPO", "TEST IN FIELD");

            UpdateEquipButtonState(ResolveEquippedMountId());
        }

        private void SyncInspector()
        {
            MountDefinition def = MountCatalog.Get(_selectedMountId)
                ?? (_filteredMounts.Count > 0 ? _filteredMounts[0] : null)
                ?? (MountCatalog.All != null && MountCatalog.All.Count > 0 ? MountCatalog.All[0] : null);

            if (def == null)
            {
                if (_inspNameLabel != null) _inspNameLabel.text = "-";
                if (_inspRoleLabel != null) _inspRoleLabel.text = string.Empty;
                if (_vfxTitleLabel != null) _vfxTitleLabel.text = string.Empty;
                if (_vfxDescLabel != null) _vfxDescLabel.text = string.Empty;
                UpdateEquipButtonState(string.Empty);
                return;
            }

            _selectedMountId = def.Id;
            GameLanguage lang = ResolveLanguage();
            MountVfxProfile profile = MountVfxProfileCatalog.GetForMount(def.Id);

            if (_inspNameLabel != null)
                _inspNameLabel.text = ResolveMountName(def, lang);
            if (_inspRoleLabel != null)
                _inspRoleLabel.text = ResolveMountRole(def, lang);

            if (_inspArchetypeChip != null)
            {
                _inspArchetypeChip.text = def.Archetype == MountArchetype.HoverVehicle
                    ? MountLocalization.Get(lang, "mount.tag.no_wheels_antigrav", "ANTIGRAVIDADE", "ANTI-GRAVITY")
                    : MountLocalization.Get(lang, "mount.tag.biotech_anu", "BIOTECH ANU", "ANU BIOTECH");
            }

            if (_inspSpecialtyChip != null)
            {
                _inspSpecialtyChip.text = def.IsAirSpecialist
                    ? MountLocalization.Get(lang, "mount.tag.air_spec", "AR", "AIR")
                    : MountLocalization.Get(lang, "mount.tag.ground_spec", "TERRA", "GROUND");
                SetClassEnabled(_inspSpecialtyChip, "mount-showcase-card-badge--air", def.IsAirSpecialist);
            }

            bool hasWings = profile != null && profile.HasWings;
            if (_inspWingOrMagicChip != null)
            {
                _inspWingOrMagicChip.text = hasWings
                    ? MountLocalization.Get(lang, "mount.tag.winged", "ASAS", "WINGS")
                    : MountLocalization.Get(lang, "mount.tag.magic_ground", "CHÃO MÁGICO", "MAGIC GROUND");
                SetClassEnabled(_inspWingOrMagicChip, "mount-showcase-card-badge--air", hasWings);
                SetClassEnabled(_inspWingOrMagicChip, "mount-showcase-card-badge--magic", !hasWings);
            }

            if (_vfxBox != null && profile != null)
            {
                Color accent = ComputeReadableObsidianAccent(profile.PrimaryColor);
                _vfxBox.style.borderLeftColor = accent;
                _vfxBox.style.borderTopColor = new Color(accent.r * 0.45f, accent.g * 0.45f, accent.b * 0.45f, 0.55f);
            }

            if (_vfxTitleLabel != null)
            {
                string trailTitle = ResolveGroundTrailTitle(profile != null ? profile.GroundTrailKind : MountGroundTrailKind.None, lang);
                string prefix = MountLocalization.Get(lang, "mount.showcase.vfx_title", "ASSINATURA VFX", "VFX SIGNATURE");
                _vfxTitleLabel.text = string.IsNullOrEmpty(trailTitle) ? prefix : (prefix + "  |  " + trailTitle);
            }

            if (_vfxDescLabel != null)
                _vfxDescLabel.text = ResolveVfxSummary(profile, lang);

            ComputeCatalogStatBounds(out float maxGround, out float maxFlight, out float maxAltitude, out float maxTilt, out float minTrans, out float maxTrans);

            UpdateStatBar(
                _statGroundSpeed,
                def.GroundSpeedMetersPerSec / maxGround,
                string.Format(CultureInfo.InvariantCulture, "{0:0} m/s", def.GroundSpeedMetersPerSec),
                !def.IsAirSpecialist || !_isFlightPreview);

            UpdateStatBar(
                _statFlightSpeed,
                def.FlightSpeedMetersPerSec / maxFlight,
                string.Format(CultureInfo.InvariantCulture, "{0:0} m/s", def.FlightSpeedMetersPerSec),
                def.IsAirSpecialist || _isFlightPreview);

            UpdateStatBar(
                _statFlightAltitude,
                def.FlightAltitudeMeters / maxAltitude,
                string.Format(CultureInfo.InvariantCulture, "{0:0.0} m", def.FlightAltitudeMeters),
                def.IsAirSpecialist);

            UpdateStatBar(
                _statMaxTilt,
                def.MaxTiltDegrees / maxTilt,
                string.Format(CultureInfo.InvariantCulture, "{0:0} deg", def.MaxTiltDegrees),
                false);

            float transSpan = Mathf.Max(0.25f, maxTrans - minTrans);
            float responsiveness = Mathf.Lerp(1.0f, 0.30f, Mathf.Clamp01((def.TransitionSeconds - minTrans) / transSpan));
            UpdateStatBar(
                _statTransition,
                responsiveness,
                string.Format(CultureInfo.InvariantCulture, "{0:0.00} s", def.TransitionSeconds),
                false);

            UpdateEquipButtonState(ResolveEquippedMountId());
        }

        private void SyncControlButtonStates()
        {
            SetClassEnabled(_modeGroundBtn, "mount-showcase-ctrl-btn--active", !_isFlightPreview);
            SetClassEnabled(_modeFlightBtn, "mount-showcase-ctrl-btn--active", _isFlightPreview);

            bool isIdle = _previewSpeedNorm < 0.15f;
            bool isTurbo = _previewSpeedNorm > 0.85f;
            bool isGallop = !isIdle && !isTurbo;

            SetClassEnabled(_speedIdleBtn, "mount-showcase-ctrl-btn--active", isIdle);
            SetClassEnabled(_speedGallopBtn, "mount-showcase-ctrl-btn--active", isGallop);
            SetClassEnabled(_speedTurboBtn, "mount-showcase-ctrl-btn--active", isTurbo);

            bool isSpinning = _stage != null && _stage.IsAutoSpinning;
            UpdateSpinToggleVisual(isSpinning);
        }

        private void UpdateSpinToggleVisual(bool isSpinning)
        {
            SetClassEnabled(_spinToggleBtn, "mount-showcase-ctrl-btn--active", isSpinning);
        }

        private void UpdateFilterButtonVisuals()
        {
            foreach (KeyValuePair<ShowcaseFilter, Button> kv in _filterButtons)
            {
                SetClassEnabled(kv.Value, "mount-showcase-filter-btn--active", kv.Key == _activeFilter);
            }
        }

        private void UpdateCardSelectionVisuals()
        {
            for (int i = 0; i < _cardRefs.Count; i++)
            {
                CardRefs card = _cardRefs[i];
                bool selected = string.Equals(card.MountId, _selectedMountId, StringComparison.OrdinalIgnoreCase);
                SetClassEnabled(card.RootButton, "mount-showcase-card--selected", selected);
            }
        }

        private void UpdateCardEquippedBadges(string equippedId)
        {
            for (int i = 0; i < _cardRefs.Count; i++)
            {
                CardRefs card = _cardRefs[i];
                bool equipped = string.Equals(card.MountId, equippedId, StringComparison.OrdinalIgnoreCase);
                if (card.EquippedLabel != null)
                    card.EquippedLabel.style.display = equipped ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void UpdateEquipButtonState(string equippedId)
        {
            if (_equipBtn == null)
                return;

            GameLanguage lang = ResolveLanguage();
            bool hasSelection = !string.IsNullOrEmpty(_selectedMountId);
            bool isEquipped = hasSelection && string.Equals(_selectedMountId, equippedId, StringComparison.OrdinalIgnoreCase);

            if (isEquipped)
            {
                _equipBtn.text = MountLocalization.Get(lang, "mount.hud.equipped", "EQUIPADA", "EQUIPPED").ToUpperInvariant();
                _equipBtn.SetEnabled(false);
            }
            else
            {
                _equipBtn.text = MountLocalization.Get(lang, "mount.hud.equip", "EQUIPAR", "EQUIP").ToUpperInvariant();
                _equipBtn.SetEnabled(hasSelection && _session != null);
            }
        }

        private void SetFilterButtonText(ShowcaseFilter filter, string label)
        {
            if (_filterButtons.TryGetValue(filter, out Button btn) && btn != null)
                btn.text = label;
        }

        private MountDefinition ResolveInitialMount(string initialMountId)
        {
            if (!string.IsNullOrWhiteSpace(initialMountId))
            {
                MountDefinition explicitDef = MountCatalog.Get(initialMountId);
                if (explicitDef != null)
                    return explicitDef;
            }

            string equipped = ResolveEquippedMountId();
            if (!string.IsNullOrEmpty(equipped))
            {
                MountDefinition eqDef = MountCatalog.Get(equipped);
                if (eqDef != null)
                    return eqDef;
            }

            if (!string.IsNullOrEmpty(_selectedMountId))
            {
                MountDefinition selDef = MountCatalog.Get(_selectedMountId);
                if (selDef != null)
                    return selDef;
            }

            if (MountCatalog.All != null && MountCatalog.All.Count > 0)
                return MountCatalog.All[0];

            return null;
        }

        private string ResolveEquippedMountId()
        {
            if (_session == null)
                return string.Empty;
            CombatUnitState selectedUnit = ResolveSelectedUnit(out int squadIndex);
            return PartyMountAssignmentRules.ResolveMountIdForUnit(
                _session.Inventory,
                selectedUnit != null ? selectedUnit.UnitId : null,
                squadIndex,
                _session.EquippedMountId) ?? string.Empty;
        }

        private GameLanguage ResolveLanguage()
        {
            return _session != null ? _session.ActiveLanguage : LocalizationCatalog.ActiveLanguage;
        }

        private Texture2D LoadMountIcon(MountDefinition def)
        {
            if (def == null)
                return null;

            Texture2D tex = LoadTextureSafe(def.IconResourcePath);
            if (tex != null)
                return tex;

            string fallbackPath = def.IsAirSpecialist ? IconFallbackAir : IconFallbackGround;
            return LoadTextureSafe(fallbackPath);
        }

        private Texture2D LoadTextureSafe(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath))
                return null;

            if (_iconCache.TryGetValue(resourcePath, out Texture2D cached) && cached != null)
                return cached;

            Texture2D loaded = Resources.Load<Texture2D>(resourcePath);
            if (loaded == null)
            {
                Sprite sprite = Resources.Load<Sprite>(resourcePath);
                if (sprite != null)
                    loaded = sprite.texture;
            }

            _iconCache[resourcePath] = loaded;
            return loaded;
        }

        private static bool MatchesFilter(MountDefinition def, ShowcaseFilter filter)
        {
            if (def == null)
                return false;

            switch (filter)
            {
                case ShowcaseFilter.Ground:
                    return !def.IsAirSpecialist;
                case ShowcaseFilter.Air:
                    return def.IsAirSpecialist;
                case ShowcaseFilter.Wings:
                {
                    MountVfxProfile profile = MountVfxProfileCatalog.GetForMount(def.Id);
                    return profile != null && profile.HasWings;
                }
                case ShowcaseFilter.MagicGround:
                {
                    MountVfxProfile profile = MountVfxProfileCatalog.GetForMount(def.Id);
                    return profile == null || !profile.HasWings;
                }
                case ShowcaseFilter.All:
                default:
                    return true;
            }
        }

        private static void ComputeCatalogStatBounds(
            out float maxGround,
            out float maxFlight,
            out float maxAltitude,
            out float maxTilt,
            out float minTrans,
            out float maxTrans)
        {
            maxGround = 28f;
            maxFlight = 28f;
            maxAltitude = 12f;
            maxTilt = 25f;
            minTrans = 0.55f;
            maxTrans = 1.0f;

            IReadOnlyList<MountDefinition> all = MountCatalog.All;
            if (all == null || all.Count == 0)
                return;

            float observedMinTrans = float.MaxValue;
            float observedMaxTrans = 0f;

            for (int i = 0; i < all.Count; i++)
            {
                MountDefinition d = all[i];
                if (d == null)
                    continue;
                if (d.GroundSpeedMetersPerSec > maxGround) maxGround = d.GroundSpeedMetersPerSec;
                if (d.FlightSpeedMetersPerSec > maxFlight) maxFlight = d.FlightSpeedMetersPerSec;
                if (d.FlightAltitudeMeters > maxAltitude) maxAltitude = d.FlightAltitudeMeters;
                if (d.MaxTiltDegrees > maxTilt) maxTilt = d.MaxTiltDegrees;
                if (d.TransitionSeconds > 0f && d.TransitionSeconds < observedMinTrans) observedMinTrans = d.TransitionSeconds;
                if (d.TransitionSeconds > observedMaxTrans) observedMaxTrans = d.TransitionSeconds;
            }

            if (observedMinTrans < float.MaxValue)
                minTrans = observedMinTrans;
            if (observedMaxTrans > minTrans)
                maxTrans = observedMaxTrans;
        }

        private static void UpdateStatBar(StatBarRefs bar, float normalized01, string formattedValue, bool useGold)
        {
            if (bar == null)
                return;
            if (bar.FillElement != null)
            {
                float pct = Mathf.Clamp01(normalized01) * 100f;
                bar.FillElement.style.width = Length.Percent(pct);
                SetClassEnabled(bar.FillElement, "mount-showcase-stat-fill--gold", useGold);
            }
            if (bar.ValueLabel != null)
                bar.ValueLabel.text = formattedValue;
        }

        private static string ResolveMountName(MountDefinition def, GameLanguage lang)
        {
            string fallbackPt = !string.IsNullOrEmpty(def.FallbackNamePt) ? def.FallbackNamePt : def.Id;
            string fallbackEn = !string.IsNullOrEmpty(def.FallbackNameEn) ? def.FallbackNameEn : fallbackPt;
            return MountLocalization.Get(lang, def.NameKey, fallbackPt, fallbackEn);
        }

        private static string ResolveMountRole(MountDefinition def, GameLanguage lang)
        {
            string fallbackPt;
            string fallbackEn;
            if (def.Archetype == MountArchetype.HoverVehicle)
            {
                fallbackPt = def.IsAirSpecialist ? "Nave Skiff Aérea" : "Veículo Antigravidade";
                fallbackEn = def.IsAirSpecialist ? "Aerial Hover Skiff" : "Ground Hover Vehicle";
            }
            else
            {
                fallbackPt = def.IsAirSpecialist ? "Criatura BioTech Alada" : "Criatura BioTech Terrestre";
                fallbackEn = def.IsAirSpecialist ? "BioTech Winged Mount" : "BioTech Ground Strider";
            }
            return MountLocalization.Get(lang, def.RoleKey, fallbackPt, fallbackEn);
        }

        private static string ResolveGroundTrailTitle(MountGroundTrailKind kind, GameLanguage lang)
        {
            switch (kind)
            {
                case MountGroundTrailKind.HexCircuitPad:
                    return MountLocalization.Get(lang, "mount.vfx.trail.hex", "Circuito Hex", "Hex Circuit");
                case MountGroundTrailKind.RunicSteppingDiscs:
                    return MountLocalization.Get(lang, "mount.vfx.trail.runic", "Discos Rúnicos", "Runic Discs");
                case MountGroundTrailKind.ClockworkGearWake:
                    return MountLocalization.Get(lang, "mount.vfx.trail.clockwork", "Engrenagem Solar", "Clockwork Wake");
                case MountGroundTrailKind.FrostCrystalWake:
                    return MountLocalization.Get(lang, "mount.vfx.trail.frost", "Cristal Glacial", "Frost Wake");
                case MountGroundTrailKind.NebulaMistRipple:
                    return MountLocalization.Get(lang, "mount.vfx.trail.nebula", "Bruma Nebular", "Nebula Ripple");
                case MountGroundTrailKind.AstrolabeTimeRings:
                    return MountLocalization.Get(lang, "mount.vfx.trail.astrolabe", "Anéis de Astrolábio", "Astrolabe Rings");
                case MountGroundTrailKind.BioluminescentSporeBloom:
                    return MountLocalization.Get(lang, "mount.vfx.trail.spore", "Esporos Biolum.", "Spore Bloom");
                case MountGroundTrailKind.MoltenMagmaFootprints:
                    return MountLocalization.Get(lang, "mount.vfx.trail.magma", "Pegadas de Magma", "Magma Wake");
                case MountGroundTrailKind.VoidPrismShards:
                    return MountLocalization.Get(lang, "mount.vfx.trail.void", "Prismas do Vazio", "Void Shards");
                case MountGroundTrailKind.SolarEclipseRings:
                    return MountLocalization.Get(lang, "mount.vfx.trail.eclipse", "Anéis de Eclipse", "Eclipse Rings");
                case MountGroundTrailKind.AuroraRibbonStream:
                    return MountLocalization.Get(lang, "mount.vfx.trail.aurora", "Fita de Aurora", "Aurora Ribbon");
                case MountGroundTrailKind.StarlightWaterRipples:
                    return MountLocalization.Get(lang, "mount.vfx.trail.starlight", "Ondas Estelares", "Starlight Ripples");
                case MountGroundTrailKind.FeatherGoldWake:
                    return MountLocalization.Get(lang, "mount.vfx.trail.feather", "Penas Douradas", "Golden Feathers");
                case MountGroundTrailKind.CyberSlipstream:
                    return MountLocalization.Get(lang, "mount.vfx.trail.cyber", "Fluxo Ciber", "Cyber Slipstream");
                case MountGroundTrailKind.AmethystWingSparks:
                    return MountLocalization.Get(lang, "mount.vfx.trail.amethyst_wyvern", "Centelhas Ametista", "Amethyst Sparks");
                case MountGroundTrailKind.CrystalGeoRunes:
                    return MountLocalization.Get(lang, "mount.vfx.trail.crystal_rhino", "Runas Cristalinas", "Crystal Runes");
                case MountGroundTrailKind.AbyssalTideGlyphs:
                    return MountLocalization.Get(lang, "mount.vfx.trail.abyssal_eel_serpent", "Glifos da Maré", "Tide Glyphs");
                case MountGroundTrailKind.OpalStarlightWake:
                    return MountLocalization.Get(lang, "mount.vfx.trail.celestial_quadwing_dragon", "Rastro de Opala", "Opal Starlight");
                case MountGroundTrailKind.ChitinVenomTrack:
                    return MountLocalization.Get(lang, "mount.vfx.trail.chitin_stalker", "Trilha Quitina", "Chitin Track");
                case MountGroundTrailKind.CrimsonRiftEmbers:
                    return MountLocalization.Get(lang, "mount.vfx.trail.crimson_void_drake", "Brasas Carmesins", "Crimson Embers");
                case MountGroundTrailKind.SeraphicHaloFeathers:
                    return MountLocalization.Get(lang, "mount.vfx.trail.seraphic_sixwing_griffin", "Penas Serafins", "Seraph Feathers");
                case MountGroundTrailKind.AstralTentacleMist:
                    return MountLocalization.Get(lang, "mount.vfx.trail.astral_kraken_glider", "Bruma Astral", "Astral Mist");
                case MountGroundTrailKind.ObsidianWebRunes:
                    return MountLocalization.Get(lang, "mount.vfx.trail.obsidian_arachnid", "Runas Obsidiana", "Obsidian Runes");
                case MountGroundTrailKind.GlacialAegisSeals:
                    return MountLocalization.Get(lang, "mount.vfx.trail.glacial_aegis_bear", "Selos Glaciais", "Glacial Seals");
                default:
                    return string.Empty;
            }
        }

        private static string ResolveVfxSummary(MountVfxProfile profile, GameLanguage lang)
        {
            if (profile == null)
            {
                return MountLocalization.Get(
                    lang,
                    "mount.vfx.default",
                    "Projeção energética adaptativa para terra e voo.",
                    "Adaptive energy projection for ground and flight.");
            }

            string fallbackPt;
            string fallbackEn;
            if (profile.HasWings)
            {
                fallbackPt = profile.IsHoverVehicle
                    ? "Propulsão com asas estabilizadoras, rastro luminoso nas pontas e halo orbital durante o voo."
                    : "Voo com asas energizadas, fitas de corrente aérea nas extremidades e pulso áurico dinâmico.";
                fallbackEn = profile.IsHoverVehicle
                    ? "Stabilizing wing propulsion with wingtip light ribbons and an orbiting flight halo."
                    : "Winged flight powered by luminous wingtip slipstream ribbons and a dynamic aura pulse.";
            }
            else
            {
                fallbackPt = profile.IsHoverVehicle
                    ? "Sem asas: sustenta-se sobre selos mágicos antigravidade e trilha de plasma abaixo do chassi."
                    : "Sem asas: conjura plataformas mágicas de partículas sob cada passada em terra e no céu.";
                fallbackEn = profile.IsHoverVehicle
                    ? "Wingless: glides over anti-gravity magic sigils and plasma ground wake beneath the hull."
                    : "Wingless: conjures glowing particle stepping platforms beneath every stride on land and sky.";
            }

            return MountLocalization.Get(lang, profile.SummaryKey, fallbackPt, fallbackEn);
        }

        private static Color ComputeReadableObsidianAccent(MountRgbColor rgb)
        {
            float r = rgb.R;
            float g = rgb.G;
            float b = rgb.B;
            float lum = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            if (lum < 0.35f)
            {
                float boost = 0.35f / Mathf.Max(0.05f, lum);
                r = Mathf.Clamp01(r * boost + 0.14f);
                g = Mathf.Clamp01(g * boost + 0.12f);
                b = Mathf.Clamp01(b * boost + 0.08f);
            }
            return new Color(r, g, b, 0.92f);
        }

        private static VisualElement CreateControlDivider()
        {
            var sep = new VisualElement();
            sep.style.width = 1f;
            sep.style.height = 18f;
            sep.style.marginLeft = 5f;
            sep.style.marginRight = 5f;
            sep.style.backgroundColor = new Color(0.16f, 0.16f, 0.16f, 1f);
            sep.style.flexShrink = 0f;
            sep.pickingMode = PickingMode.Ignore;
            return sep;
        }

        private static Label CreateGuardedLabel(string text, string className, string elementName)
        {
            var lbl = new Label(text ?? string.Empty) { name = elementName };
            lbl.AddToClassList(className);
            lbl.AddToClassList(StyledGuardClass);
            return lbl;
        }

        private static Button CreateGuardedButton(string text, string className, string elementName, Action onClick)
        {
            var btn = new Button(onClick)
            {
                name = elementName,
                text = text ?? string.Empty
            };
            btn.AddToClassList(className);
            btn.AddToClassList(StyledGuardClass);
            return btn;
        }

        private void PlayPreviewSfx(string resourcePath, float clipScale, float cooldownSeconds, ref float nextAllowedTime)
        {
            if (string.IsNullOrEmpty(resourcePath))
                return;

            float now = Time.unscaledTime;
            if (now < nextAllowedTime)
                return;

            GameSettingsManager.EnsureLoaded();
            float volume = Mathf.Clamp01(GameSettingsManager.SfxVolume) * clipScale;
            if (volume <= 0.001f)
                return;

            AudioClip clip = LoadPreviewSfxCached(resourcePath);
            if (clip == null)
                return;

            AudioSource source = EnsurePreviewAudioSource();
            if (source == null)
                return;

            source.PlayOneShot(clip, volume);
            nextAllowedTime = now + Mathf.Max(0.05f, cooldownSeconds);
        }

        private AudioSource EnsurePreviewAudioSource()
        {
            if (_previewAudioSource != null)
                return _previewAudioSource;

            Transform existing = transform.Find(PreviewAudioChildName);
            GameObject audioGo;
            if (existing != null)
            {
                audioGo = existing.gameObject;
            }
            else
            {
                audioGo = new GameObject(PreviewAudioChildName);
                audioGo.transform.SetParent(transform, false);
                audioGo.transform.localPosition = Vector3.zero;
            }

            _previewAudioSource = audioGo.GetComponent<AudioSource>();
            if (_previewAudioSource == null)
                _previewAudioSource = audioGo.AddComponent<AudioSource>();

            _previewAudioSource.playOnAwake = false;
            _previewAudioSource.loop = false;
            _previewAudioSource.spatialBlend = 0f;
            return _previewAudioSource;
        }

        private static AudioClip LoadPreviewSfxCached(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
                return null;

            if (PreviewSfxCache.TryGetValue(resourcePath, out AudioClip cached))
                return cached;

            AudioClip loaded = Resources.Load<AudioClip>(resourcePath);
            PreviewSfxCache[resourcePath] = loaded;
            return loaded;
        }

        private static void SetClassEnabled(VisualElement el, string className, bool enabled)
        {
            if (el == null)
                return;
            if (enabled)
                el.AddToClassList(className);
            else
                el.RemoveFromClassList(className);
        }
    }
}
