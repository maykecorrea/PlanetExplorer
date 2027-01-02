using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public enum WorldPromptDockMode
    {
        WorldProjected = 0,
        RightRailBelowQuest = 1
    }

    public readonly struct NearbyLootPromptEntry
    {
        public readonly string Label;
        public readonly Color Accent;
        public readonly Action OnClick;

        public NearbyLootPromptEntry(string label, Color accent, Action onClick)
        {
            Label = label;
            Accent = accent;
            OnClick = onClick;
        }
    }

    /// <summary>
    /// Modal flutuante AAA personalizado world-to-screen sobre o interativo mais próximo
    /// (Nave-Mãe, Khar-Dûn, Vael-Mora, Mundo dos Sonhos e Planetas).
    /// Substitui a antiga barra esticada de login por:
    /// - Moldura metálica cósmica exclusiva com gema superior e ponta-guia inferior (hud_frame_interact_prompt);
    /// - Medalhão octogonal vetorial 60fps animado em Painter2D para a tecla [F] / Gamepad;
    /// - Parsing inteligente em 2 níveis (Título em fonte Display + chips estruturados, ex.: "Dormir", "100% HP/MP", "Mundo dos Sonhos");
    /// - 6 paletas temáticas automáticas (Sonhos, Descanso/Cozinha, Baú/Loot, Portal/Nave, Forja/Loja, Perigo);
    /// - Margem direita segura para NUNCA colidir com o Quest Tracker nem vazar texto fora da moldura;
    /// - Modo lateral opcional (<see cref="WorldPromptDockMode.RightRailBelowQuest"/>) ancorado abaixo de HudQuestTrackerCard.
    /// </summary>
    public sealed class WorldInteractPromptView
    {
        public const float FadeSeconds = 0.18f;
        public const float BobPixels = 5.0f;
        public const float BobHz = 1.05f;
        public const float WorldHeightOffset = 1.85f;
        public const int ModalSortingOrder = 190;

        public const string StyleSheetResource = "UI/WorldInteractPromptModal";
        public const string FrameArtResource = "Textures/UI/Hud/hud_frame_interact_prompt";
        public const string AuraGlowArtResource = "Textures/UI/SaveSlots/vfx_saveload_particle_orb";

        private const float SceneWidgetLookupInterval = 0.5f;

        private static readonly string[] ThemeModifierClasses =
        {
            "pd-wip-card--dream",
            "pd-wip-card--rest",
            "pd-wip-card--loot",
            "pd-wip-card--portal",
            "pd-wip-card--forge",
            "pd-wip-card--danger"
        };

        private static readonly List<WorldInteractPromptView> ActiveLateralInstances = new List<WorldInteractPromptView>(4);
        private static Font _cachedCjkFallbackFont;
        private static Font _cachedArabicFallbackFont;
        private static bool _triedCjkFallbackFont;
        private static bool _triedArabicFallbackFont;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveLateralInstances.Clear();
            _cachedCjkFallbackFont = null;
            _cachedArabicFallbackFont = null;
            _triedCjkFallbackFont = false;
            _triedArabicFallbackFont = false;
        }

        private sealed class LifecycleWatcher : MonoBehaviour
        {
            private readonly List<WorldInteractPromptView> _owners = new List<WorldInteractPromptView>(2);
            private bool _destroying;

            public void Register(WorldInteractPromptView owner)
            {
                if (owner == null || _destroying) return;
                if (!_owners.Contains(owner))
                    _owners.Add(owner);
            }

            public void Unregister(WorldInteractPromptView owner)
            {
                if (owner == null || _destroying) return;
                _owners.Remove(owner);
            }

            private void OnDestroy()
            {
                _destroying = true;
                for (int i = _owners.Count - 1; i >= 0; i--)
                    _owners[i]?.Dispose();
                _owners.Clear();
            }
        }

        private sealed class SecondaryRowUi
        {
            public VisualElement Row;
            public VisualElement Dot;
            public Label Label;
            public string LastLabel;
            public Color LastAccent;
            public bool HasCachedAccent;
            public bool IsVisible;
        }

        private GameObject _docGo;
        private LifecycleWatcher _watcher;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private StyleSheet _sheet;
        private Texture2D _frameTex;
        private Texture2D _auraTex;

        private VisualElement _root;
        private VisualElement _anchor;
        private VisualElement _aura;
        private VisualElement _card;
        private VisualElement _cardFx;
        private VisualElement _frameArt;
        private VisualElement _mainRow;
        private VisualElement _keycapCanvas;
        private Label _keycapLbl;
        private Label _titleLbl;
        private VisualElement _chipsRow;

        private VisualElement _lootHeader;
        private Label _lootHeaderLbl;
        private Label _lootCountBadge;
        private VisualElement _lateralMetaRow;
        private Label _lateralVacuumChip;
        private Label _lateralHintLbl;
        private VisualElement _lootList;
        private Label _lootOverflowLbl;
        private readonly SecondaryRowUi[] _secondaryRows = new SecondaryRowUi[GroundLootLateralLayoutRules.MaxSecondaryRows];
        private readonly Action[] _secondaryActions = new Action[GroundLootLateralLayoutRules.MaxSecondaryRows];
        private readonly string[] _secondaryLabels = new string[GroundLootLateralLayoutRules.MaxSecondaryRows];
        private readonly Color[] _secondaryAccents = new Color[GroundLootLateralLayoutRules.MaxSecondaryRows];
        private int _secondaryActiveCount;

        private string _lateralHeaderText;
        private string _lateralCountBadgeText;
        private string _lateralVacuumText;
        private string _lateralHintText;
        private string _lateralOverflowText;
        private bool _lateralHeaderVisible;
        private bool _lateralOverflowVisible;
        private bool _lateralContextDirty = true;
        private bool _lateralUseUnicodeFallback;
        private bool _appliedUnicodeFallback;
        private GameLanguage? _lastFallbackLang;
        private int _lateralLayoutDirtyFrames;
        private float _currentLateralHeight = GroundLootLateralLayoutRules.SingleCardHeight;
        private float _lastLateralStackOffsetY;

        private HudQuestTrackerCard _cachedQuestCard;
        private float _questLookupCooldown;
        private HudSideItemsDock _cachedSideDock;
        private float _sideDockLookupCooldown;

        private Action _onClick;
        private float _alpha;
        private float _animTime;
        private bool _wantVisible;
        private string _rawText = "";
        private string _lastDisplayedText = "";
        private bool _lastTextAlreadyLocalized;
        private string _currentThemeClass = "";
        private Color _themePrimary = new Color(0.24f, 0.90f, 1.00f, 1f);
        private Color _themeGold = new Color(0.96f, 0.80f, 0.38f, 1f);
        private VisualElement _bg;
        private Color? _accentOverride;
        private float _estimatedWidth = 310f;
        private float _estimatedHeight = 90f;

        public WorldPromptDockMode DockMode { get; private set; } = WorldPromptDockMode.WorldProjected;
        public static int ActiveLateralCount => ActiveLateralInstances.Count;
        public float CurrentLateralHeight => _currentLateralHeight;
        public bool IsVisible => _wantVisible && _alpha > 0.05f;
        public bool HasCustomModalBuilt => _document != null && _card != null && _frameArt != null;
        public string CurrentParsedKeycap { get; private set; } = "F";
        public string CurrentParsedTitle { get; private set; } = "";
        public int CurrentParsedChipCount { get; private set; }

        public void Ensure(Transform canvasRoot, Font font, Action onClick)
        {
            _onClick = onClick;
            if (_document != null && _docGo != null && _card != null) return;
            if (canvasRoot == null) return;

            _sheet = Resources.Load<StyleSheet>(StyleSheetResource);
            _frameTex = Resources.Load<Texture2D>(FrameArtResource);
            _auraTex = Resources.Load<Texture2D>(AuraGlowArtResource);

            _docGo = new GameObject("WorldInteractPromptModal_UIDoc");
            if (canvasRoot.gameObject.scene.IsValid())
                SceneManager.MoveGameObjectToScene(_docGo, canvasRoot.gameObject.scene);

            // Garante destruição automática se a cena/canvas pai for destruído (zero vazamento entre cenas!)
            var watcher = canvasRoot.gameObject.GetComponent<LifecycleWatcher>();
            if (watcher == null)
                watcher = canvasRoot.gameObject.AddComponent<LifecycleWatcher>();
            _watcher = watcher;
            _watcher.Register(this);

            _docGo.SetActive(false);
            _document = _docGo.AddComponent<UIDocument>();

            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _panelSettings = sharedPs != null
                ? UnityEngine.Object.Instantiate(sharedPs)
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
            _root.AddToClassList("pd-wip-root");
            if (_sheet != null) _root.styleSheets.Add(_sheet);

            _anchor = new VisualElement { name = "WorldInteractPromptAnchor", pickingMode = PickingMode.Ignore };
            _anchor.AddToClassList("pd-wip-anchor");
            _anchor.style.display = DisplayStyle.None;
            _anchor.style.opacity = 0f;
            _root.Add(_anchor);

            // Aura suave temática atrás do modal
            _aura = new VisualElement { name = "WorldInteractPromptAura", pickingMode = PickingMode.Ignore };
            _aura.AddToClassList("pd-wip-aura");
            if (_auraTex != null)
                _aura.style.backgroundImage = new StyleBackground(_auraTex);
            _anchor.Add(_aura);

            // Cartão principal clicável
            _card = new VisualElement { name = "WorldInteractPrompt", pickingMode = PickingMode.Position };
            _card.AddToClassList("pd-wip-card");
            _card.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 0 && _alpha > 0.55f && _anchor != null && _anchor.style.display != DisplayStyle.None)
                {
                    evt.StopPropagation();
                    _onClick?.Invoke();
                }
            });
            _anchor.Add(_card);

            var bg = new VisualElement { pickingMode = PickingMode.Ignore };
            bg.AddToClassList("pd-wip-bg");
            _bg = bg;
            _card.Add(bg);

            // Varredura suave de brilho + cantos sutis em Painter2D
            _cardFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _cardFx.AddToClassList("pd-wip-card-fx");
            _cardFx.generateVisualContent += PaintCardAmbientFx;
            _card.Add(_cardFx);

            // Cabeçalho opcional do modo lateral ("SAQUE PRÓXIMO" + badge de contagem)
            _lootHeader = new VisualElement { name = "PromptLootHeader", pickingMode = PickingMode.Ignore };
            _lootHeader.AddToClassList("pd-wip-loot-header");
            _lootHeader.style.display = DisplayStyle.None;

            _lootHeaderLbl = new Label("") { name = "PromptLootHeaderLabel", pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
            _lootHeaderLbl.AddToClassList("pd-wip-loot-header-lbl");
            ApplyBodyFont(_lootHeaderLbl);
            _lootHeader.Add(_lootHeaderLbl);

            _lootCountBadge = new Label("") { name = "PromptLootCountBadge", pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
            _lootCountBadge.AddToClassList("pd-wip-loot-count-badge");
            ApplyBodyFont(_lootCountBadge);
            _lootHeader.Add(_lootCountBadge);
            _card.Add(_lootHeader);

            // Linha principal (medalhão [F] + coluna de texto); compartilhada entre WorldProjected e lateral
            _mainRow = new VisualElement { name = "PromptMainRow", pickingMode = PickingMode.Ignore };
            _mainRow.style.flexDirection = FlexDirection.Row;
            _mainRow.style.alignItems = Align.Center;
            _mainRow.style.minWidth = 0f;
            _card.Add(_mainRow);

            // Medalhão octogonal animado [F] à esquerda
            var keycapWrap = new VisualElement { name = "PromptKeycapMedallion", pickingMode = PickingMode.Ignore };
            keycapWrap.AddToClassList("pd-wip-keycap-wrap");

            _keycapCanvas = new VisualElement { pickingMode = PickingMode.Ignore };
            _keycapCanvas.AddToClassList("pd-wip-keycap-canvas");
            _keycapCanvas.generateVisualContent += PaintOctagonalKeycap;
            keycapWrap.Add(_keycapCanvas);

            _keycapLbl = new Label("F") { name = "PromptKeycapLabel", pickingMode = PickingMode.Ignore };
            _keycapLbl.AddToClassList("pd-wip-keycap-lbl");
            ApplyTitleFont(_keycapLbl);
            keycapWrap.Add(_keycapLbl);
            _mainRow.Add(keycapWrap);

            // Coluna estruturada de textos (Título + Chips sem sobreposição nem vazamento!)
            var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            textCol.AddToClassList("pd-wip-text-col");

            var titleRow = new VisualElement { pickingMode = PickingMode.Ignore };
            titleRow.AddToClassList("pd-wip-title-row");
            _titleLbl = new Label("") { name = "PromptTitleLabel", pickingMode = PickingMode.Ignore };
            _titleLbl.AddToClassList("pd-wip-title");
            ApplyTitleFont(_titleLbl);
            titleRow.Add(_titleLbl);
            textCol.Add(titleRow);

            _chipsRow = new VisualElement { name = "PromptDetailChipsRow", pickingMode = PickingMode.Ignore };
            _chipsRow.AddToClassList("pd-wip-chips-row");
            textCol.Add(_chipsRow);

            // Linha persistente de metadados do modo lateral (chip de alcance/vácuo + dica localizada sem alocar GC)
            _lateralMetaRow = new VisualElement { name = "PromptLateralMetaRow", pickingMode = PickingMode.Ignore };
            _lateralMetaRow.AddToClassList("pd-wip-chips-row");
            _lateralMetaRow.style.display = DisplayStyle.None;

            _lateralVacuumChip = new Label("") { name = "PromptVacuumChip", pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
            _lateralVacuumChip.AddToClassList("pd-wip-loot-vacuum-chip");
            _lateralVacuumChip.style.display = DisplayStyle.None;
            ApplyBodyFont(_lateralVacuumChip);
            _lateralMetaRow.Add(_lateralVacuumChip);

            _lateralHintLbl = new Label("") { name = "PromptLateralHintLabel", pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
            _lateralHintLbl.AddToClassList("pd-wip-hint-lbl");
            _lateralHintLbl.style.display = DisplayStyle.None;
            ApplyBodyFont(_lateralHintLbl);
            _lateralMetaRow.Add(_lateralHintLbl);
            textCol.Add(_lateralMetaRow);

            _mainRow.Add(textCol);

            // Lista secundária reutilizável (até 3 itens clicáveis + overflow) do modo lateral
            _lootList = new VisualElement { name = "PromptLootSecondaryList", pickingMode = PickingMode.Ignore };
            _lootList.AddToClassList("pd-wip-loot-list");
            _lootList.style.display = DisplayStyle.None;
            for (int i = 0; i < GroundLootLateralLayoutRules.MaxSecondaryRows; i++)
            {
                int rowIndex = i;
                var row = new VisualElement { name = "PromptLootRow_" + i, pickingMode = PickingMode.Position };
                row.AddToClassList("pd-wip-loot-row");
                row.style.display = DisplayStyle.None;
                row.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == 0 && _alpha > 0.55f)
                    {
                        evt.StopPropagation();
                        _secondaryActions[rowIndex]?.Invoke();
                    }
                });

                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList("pd-wip-loot-row-dot");
                row.Add(dot);

                var lbl = new Label("") { pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
                lbl.AddToClassList("pd-wip-loot-row-lbl");
                ApplyBodyFont(lbl);
                row.Add(lbl);

                _lootList.Add(row);
                _secondaryRows[i] = new SecondaryRowUi { Row = row, Dot = dot, Label = lbl };
            }

            _lootOverflowLbl = new Label("") { name = "PromptLootOverflowLabel", pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
            _lootOverflowLbl.AddToClassList("pd-wip-loot-overflow");
            _lootOverflowLbl.style.display = DisplayStyle.None;
            ApplyBodyFont(_lootOverflowLbl);
            _lootList.Add(_lootOverflowLbl);
            _card.Add(_lootList);

            // Moldura metálica AAA esculpida sobreposta ao contorno (pickingMode = Ignore)
            _frameArt = new VisualElement { name = "WorldInteractPromptFrameArt", pickingMode = PickingMode.Ignore };
            _frameArt.AddToClassList("pd-wip-frame-art");
            if (_frameTex != null)
                _frameArt.style.backgroundImage = new StyleBackground(_frameTex);
            _card.Add(_frameArt);

            _lateralContextDirty = true;
            _lateralLayoutDirtyFrames = 2;
            ApplyDockModeVisualState();
            ApplyLateralContextToUi();
            ApplyAccentStyles();
        }

        public void SetDockMode(WorldPromptDockMode mode)
        {
            if (DockMode == mode) return;
            DockMode = mode;

            if (mode == WorldPromptDockMode.WorldProjected)
            {
                UnregisterLateral();
                ClearLateralContextState();
                _accentOverride = null;
                _lastDisplayedText = "";
                _lastTextAlreadyLocalized = false;
                _lateralUseUnicodeFallback = false;
                _lastFallbackLang = null;
                _lastLateralStackOffsetY = 0f;
                _currentLateralHeight = GroundLootLateralLayoutRules.SingleCardHeight;

                if (_anchor != null)
                {
                    _anchor.style.width = StyleKeyword.Null;
                    _anchor.style.maxHeight = StyleKeyword.Null;
                }
                if (_card != null)
                {
                    _card.style.width = StyleKeyword.Null;
                    _card.style.minWidth = StyleKeyword.Null;
                    _card.style.maxWidth = StyleKeyword.Null;
                }
            }
            else
            {
                _lateralContextDirty = true;
                _lateralLayoutDirtyFrames = 2;
                _lastDisplayedText = "";
            }

            ApplyDockModeVisualState();
            ApplyLateralContextToUi();
            ApplyAccentStyles();
            ApplyTypographyForMode();
        }

        public void SetLateralLootContext(
            string headerText,
            string countBadgeText,
            string vacuumBonusText,
            string hintText,
            IReadOnlyList<NearbyLootPromptEntry> secondaryEntries,
            string overflowText,
            bool useUnicodeFallbackFont)
        {
            bool changed = false;
            bool layoutChanged = false;

            if (!string.Equals(_lateralHeaderText, headerText, StringComparison.Ordinal))
            {
                bool prevVis = !string.IsNullOrEmpty(_lateralHeaderText) || !string.IsNullOrEmpty(_lateralCountBadgeText);
                _lateralHeaderText = headerText;
                bool nextVis = !string.IsNullOrEmpty(_lateralHeaderText) || !string.IsNullOrEmpty(_lateralCountBadgeText);
                changed = true;
                if (prevVis != nextVis) layoutChanged = true;
            }
            if (!string.Equals(_lateralCountBadgeText, countBadgeText, StringComparison.Ordinal))
            {
                bool prevVis = !string.IsNullOrEmpty(_lateralHeaderText) || !string.IsNullOrEmpty(_lateralCountBadgeText);
                _lateralCountBadgeText = countBadgeText;
                bool nextVis = !string.IsNullOrEmpty(_lateralHeaderText) || !string.IsNullOrEmpty(_lateralCountBadgeText);
                changed = true;
                if (prevVis != nextVis) layoutChanged = true;
            }
            if (!string.Equals(_lateralVacuumText, vacuumBonusText, StringComparison.Ordinal))
            {
                _lateralVacuumText = vacuumBonusText;
                changed = true;
            }
            if (!string.Equals(_lateralHintText, hintText, StringComparison.Ordinal))
            {
                _lateralHintText = hintText;
                changed = true;
            }
            if (!string.Equals(_lateralOverflowText, overflowText, StringComparison.Ordinal))
            {
                bool prevOv = !string.IsNullOrEmpty(_lateralOverflowText);
                _lateralOverflowText = overflowText;
                bool nextOv = !string.IsNullOrEmpty(_lateralOverflowText);
                changed = true;
                if (prevOv != nextOv) layoutChanged = true;
            }
            bool fallbackLangChanged = useUnicodeFallbackFont
                && (!_lastFallbackLang.HasValue || _lastFallbackLang.Value != GameSettingsManager.CurrentLanguage);
            if (_lateralUseUnicodeFallback != useUnicodeFallbackFont || fallbackLangChanged)
            {
                _lateralUseUnicodeFallback = useUnicodeFallbackFont;
                if (!useUnicodeFallbackFont) _lastFallbackLang = null;
                changed = true;
                layoutChanged = true;
            }

            int maxRows = GroundLootLateralLayoutRules.MaxSecondaryRows;
            int rawCount = secondaryEntries != null ? secondaryEntries.Count : 0;
            int clampedCount = rawCount > maxRows ? maxRows : (rawCount < 0 ? 0 : rawCount);

            if (_secondaryActiveCount != clampedCount)
            {
                _secondaryActiveCount = clampedCount;
                changed = true;
                layoutChanged = true;
            }

            for (int i = 0; i < maxRows; i++)
            {
                if (i < clampedCount)
                {
                    NearbyLootPromptEntry entry = secondaryEntries[i];
                    _secondaryActions[i] = entry.OnClick;
                    string label = entry.Label ?? "";
                    if (!string.Equals(_secondaryLabels[i], label, StringComparison.Ordinal))
                    {
                        _secondaryLabels[i] = label;
                        changed = true;
                    }
                    if (!ColorsEqual(_secondaryAccents[i], entry.Accent))
                    {
                        _secondaryAccents[i] = entry.Accent;
                        changed = true;
                    }
                }
                else
                {
                    _secondaryActions[i] = null;
                    if (_secondaryLabels[i] != null)
                    {
                        _secondaryLabels[i] = null;
                        changed = true;
                    }
                }
            }

            _lateralHeaderVisible = !string.IsNullOrEmpty(_lateralHeaderText) || !string.IsNullOrEmpty(_lateralCountBadgeText);
            _lateralOverflowVisible = !string.IsNullOrEmpty(_lateralOverflowText);

            if (changed)
            {
                _lateralContextDirty = true;
                if (layoutChanged) _lateralLayoutDirtyFrames = 2;
                ApplyLateralContextToUi();
            }
        }

        private void ClearLateralContextState()
        {
            _lateralHeaderText = null;
            _lateralCountBadgeText = null;
            _lateralVacuumText = null;
            _lateralHintText = null;
            _lateralOverflowText = null;
            _lateralHeaderVisible = false;
            _lateralOverflowVisible = false;
            _secondaryActiveCount = 0;
            for (int i = 0; i < _secondaryActions.Length; i++)
            {
                _secondaryActions[i] = null;
                _secondaryLabels[i] = null;
                _secondaryAccents[i] = default;
            }
            _lateralContextDirty = true;
            _lateralLayoutDirtyFrames = 0;
        }

        private void ApplyDockModeVisualState()
        {
            bool isLateral = DockMode == WorldPromptDockMode.RightRailBelowQuest;
            _anchor?.EnableInClassList("pd-wip-anchor--lateral", isLateral);
            _card?.EnableInClassList("pd-wip-card--lateral", isLateral);
            if (_mainRow != null)
            {
                _mainRow.EnableInClassList("pd-wip-lateral-main", isLateral);
                if (isLateral)
                {
                    _mainRow.style.flexGrow = StyleKeyword.Null;
                    _mainRow.style.flexShrink = StyleKeyword.Null;
                }
                else
                {
                    _mainRow.style.flexGrow = 1f;
                    _mainRow.style.flexShrink = 1f;
                }
            }
            if (isLateral && _aura != null)
                _aura.style.opacity = 0f;
        }

        private void ApplyLateralContextToUi()
        {
            if (_card == null) return;

            bool isLateral = DockMode == WorldPromptDockMode.RightRailBelowQuest;
            if (!isLateral)
            {
                if (_lootHeader != null && _lootHeader.style.display != DisplayStyle.None)
                    _lootHeader.style.display = DisplayStyle.None;
                if (_lateralMetaRow != null && _lateralMetaRow.style.display != DisplayStyle.None)
                    _lateralMetaRow.style.display = DisplayStyle.None;
                if (_lootList != null && _lootList.style.display != DisplayStyle.None)
                    _lootList.style.display = DisplayStyle.None;
                _lateralContextDirty = false;
                if (_appliedUnicodeFallback || _lastFallbackLang.HasValue) ApplyTypographyForMode();
                return;
            }

            if (!_lateralContextDirty) return;
            _lateralContextDirty = false;

            if (_lootHeader != null)
            {
                DisplayStyle headerDisp = _lateralHeaderVisible ? DisplayStyle.Flex : DisplayStyle.None;
                if (_lootHeader.style.display != headerDisp)
                    _lootHeader.style.display = headerDisp;
            }
            if (_lootHeaderLbl != null)
            {
                bool hasHdr = !string.IsNullOrEmpty(_lateralHeaderText);
                DisplayStyle d = hasHdr ? DisplayStyle.Flex : DisplayStyle.None;
                if (_lootHeaderLbl.style.display != d) _lootHeaderLbl.style.display = d;
                string want = hasHdr ? _lateralHeaderText : "";
                if (!string.Equals(_lootHeaderLbl.text, want, StringComparison.Ordinal))
                    _lootHeaderLbl.text = want;
            }
            if (_lootCountBadge != null)
            {
                bool hasBadge = !string.IsNullOrEmpty(_lateralCountBadgeText);
                DisplayStyle d = hasBadge ? DisplayStyle.Flex : DisplayStyle.None;
                if (_lootCountBadge.style.display != d) _lootCountBadge.style.display = d;
                string want = hasBadge ? _lateralCountBadgeText : "";
                if (!string.Equals(_lootCountBadge.text, want, StringComparison.Ordinal))
                    _lootCountBadge.text = want;
            }

            bool hasVacuum = !string.IsNullOrEmpty(_lateralVacuumText);
            bool hasHint = !string.IsNullOrEmpty(_lateralHintText);
            if (_lateralMetaRow != null)
            {
                DisplayStyle metaDisp = (hasVacuum || hasHint) ? DisplayStyle.Flex : DisplayStyle.None;
                if (_lateralMetaRow.style.display != metaDisp) _lateralMetaRow.style.display = metaDisp;
            }
            if (_lateralVacuumChip != null)
            {
                DisplayStyle d = hasVacuum ? DisplayStyle.Flex : DisplayStyle.None;
                if (_lateralVacuumChip.style.display != d) _lateralVacuumChip.style.display = d;
                string want = hasVacuum ? _lateralVacuumText : "";
                if (!string.Equals(_lateralVacuumChip.text, want, StringComparison.Ordinal))
                    _lateralVacuumChip.text = want;
            }
            if (_lateralHintLbl != null)
            {
                DisplayStyle d = hasHint ? DisplayStyle.Flex : DisplayStyle.None;
                if (_lateralHintLbl.style.display != d) _lateralHintLbl.style.display = d;
                string want = hasHint ? _lateralHintText : "";
                if (!string.Equals(_lateralHintLbl.text, want, StringComparison.Ordinal))
                    _lateralHintLbl.text = want;
            }

            bool showList = _secondaryActiveCount > 0 || _lateralOverflowVisible;
            if (_lootList != null)
            {
                DisplayStyle listDisp = showList ? DisplayStyle.Flex : DisplayStyle.None;
                if (_lootList.style.display != listDisp) _lootList.style.display = listDisp;
            }

            for (int i = 0; i < _secondaryRows.Length; i++)
            {
                SecondaryRowUi ui = _secondaryRows[i];
                if (ui == null || ui.Row == null) continue;
                bool vis = i < _secondaryActiveCount;
                if (ui.IsVisible != vis)
                {
                    ui.IsVisible = vis;
                    ui.Row.style.display = vis ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (!vis) continue;

                string label = _secondaryLabels[i] ?? "";
                if (!string.Equals(ui.LastLabel, label, StringComparison.Ordinal))
                {
                    ui.LastLabel = label;
                    ui.Label.text = label;
                }
                Color accent = _secondaryAccents[i];
                if (!ui.HasCachedAccent || !ColorsEqual(ui.LastAccent, accent))
                {
                    ui.HasCachedAccent = true;
                    ui.LastAccent = accent;
                    ui.Dot.style.backgroundColor = accent;
                }
            }

            if (_lootOverflowLbl != null)
            {
                DisplayStyle d = _lateralOverflowVisible ? DisplayStyle.Flex : DisplayStyle.None;
                if (_lootOverflowLbl.style.display != d) _lootOverflowLbl.style.display = d;
                string want = _lateralOverflowVisible ? _lateralOverflowText : "";
                if (!string.Equals(_lootOverflowLbl.text, want, StringComparison.Ordinal))
                    _lootOverflowLbl.text = want;
            }

            bool needFallbackRefresh = _appliedUnicodeFallback != _lateralUseUnicodeFallback
                || (_lateralUseUnicodeFallback && (!_lastFallbackLang.HasValue || _lastFallbackLang.Value != GameSettingsManager.CurrentLanguage));
            if (needFallbackRefresh)
                ApplyTypographyForMode();
        }

        /// <summary>
        /// Cor de raridade do item no chão: borda, glow, anel do medalhão [F], nome e chips seguem essa cor.
        /// null volta ao tema padrão (dourado para loot/moedas).
        /// </summary>
        public void SetAccentOverride(Color? accent)
        {
            if (_accentOverride.HasValue == accent.HasValue
                && (!accent.HasValue || ColorsEqual(_accentOverride.Value, accent.Value)))
                return;
            _accentOverride = accent;
            ApplyAccentStyles();
        }

        public Color? AccentOverride => _accentOverride;

        private void ApplyAccentStyles()
        {
            if (_card == null) return;
            bool isLateral = DockMode == WorldPromptDockMode.RightRailBelowQuest;
            if (_accentOverride.HasValue)
            {
                Color c = _accentOverride.Value;
                _themePrimary = c;
                _themeGold = Color.Lerp(c, Color.white, 0.28f);
                var border = new Color(c.r, c.g, c.b, 0.95f);

                if (isLateral)
                {
                    _card.style.borderTopColor = border;
                    _card.style.borderRightColor = border;
                    _card.style.borderBottomColor = border;
                    _card.style.borderLeftColor = border;
                    _card.style.borderTopWidth = 1.5f;
                    _card.style.borderRightWidth = 1.5f;
                    _card.style.borderBottomWidth = 1.5f;
                    _card.style.borderLeftWidth = 1.5f;
                    if (_bg != null)
                    {
                        _bg.style.borderTopColor = StyleKeyword.Null;
                        _bg.style.borderRightColor = StyleKeyword.Null;
                        _bg.style.borderBottomColor = StyleKeyword.Null;
                        _bg.style.borderLeftColor = StyleKeyword.Null;
                        _bg.style.borderTopWidth = StyleKeyword.Null;
                        _bg.style.borderRightWidth = StyleKeyword.Null;
                        _bg.style.borderBottomWidth = StyleKeyword.Null;
                        _bg.style.borderLeftWidth = StyleKeyword.Null;
                        _bg.style.backgroundColor = new Color(c.r * 0.06f + 0.02f, c.g * 0.06f + 0.02f, c.b * 0.06f + 0.02f, 0.985f);
                    }
                }
                else
                {
                    ClearCardBorderOverrides();
                    if (_bg != null)
                    {
                        _bg.style.borderTopColor = border;
                        _bg.style.borderRightColor = border;
                        _bg.style.borderBottomColor = border;
                        _bg.style.borderLeftColor = border;
                        _bg.style.borderTopWidth = 1.5f;
                        _bg.style.borderRightWidth = 1.5f;
                        _bg.style.borderBottomWidth = 1.5f;
                        _bg.style.borderLeftWidth = 1.5f;
                        _bg.style.backgroundColor = new Color(c.r * 0.07f + 0.02f, c.g * 0.07f + 0.02f, c.b * 0.07f + 0.02f, 0.975f);
                    }
                }
                if (_frameArt != null) _frameArt.style.unityBackgroundImageTintColor = Color.Lerp(Color.white, c, 0.6f);
                if (_aura != null) _aura.style.unityBackgroundImageTintColor = c;
                if (_titleLbl != null) _titleLbl.style.color = c;
                if (_keycapLbl != null) _keycapLbl.style.color = _themeGold;
            }
            else
            {
                ResolveThemeColors(_currentThemeClass, out _themePrimary, out _themeGold);
                ClearCardBorderOverrides();
                if (_bg != null)
                {
                    _bg.style.borderTopColor = StyleKeyword.Null;
                    _bg.style.borderRightColor = StyleKeyword.Null;
                    _bg.style.borderBottomColor = StyleKeyword.Null;
                    _bg.style.borderLeftColor = StyleKeyword.Null;
                    _bg.style.borderTopWidth = StyleKeyword.Null;
                    _bg.style.borderRightWidth = StyleKeyword.Null;
                    _bg.style.borderBottomWidth = StyleKeyword.Null;
                    _bg.style.borderLeftWidth = StyleKeyword.Null;
                    _bg.style.backgroundColor = StyleKeyword.Null;
                }
                if (_frameArt != null) _frameArt.style.unityBackgroundImageTintColor = StyleKeyword.Null;
                if (_aura != null) _aura.style.unityBackgroundImageTintColor = _themePrimary;
                if (_titleLbl != null) _titleLbl.style.color = StyleKeyword.Null;
                if (_keycapLbl != null) _keycapLbl.style.color = StyleKeyword.Null;
            }
            if (_chipsRow != null)
                foreach (var ch in _chipsRow.Children())
                    ch.style.color = _accentOverride.HasValue ? (StyleColor)Color.Lerp(_accentOverride.Value, Color.white, 0.45f) : StyleKeyword.Null;
            _keycapCanvas?.MarkDirtyRepaint();
            _cardFx?.MarkDirtyRepaint();
        }

        private void ClearCardBorderOverrides()
        {
            if (_card == null) return;
            _card.style.borderTopColor = StyleKeyword.Null;
            _card.style.borderRightColor = StyleKeyword.Null;
            _card.style.borderBottomColor = StyleKeyword.Null;
            _card.style.borderLeftColor = StyleKeyword.Null;
            _card.style.borderTopWidth = StyleKeyword.Null;
            _card.style.borderRightWidth = StyleKeyword.Null;
            _card.style.borderBottomWidth = StyleKeyword.Null;
            _card.style.borderLeftWidth = StyleKeyword.Null;
        }

        public void Tick(Camera cam, Vector3 worldPos, string text, bool visible, float dt)
        {
            Tick(cam, worldPos, text, visible, dt, false);
        }

        public void Tick(Camera cam, Vector3 worldPos, string text, bool visible, float dt, bool textAlreadyLocalized)
        {
            if (_anchor == null || _card == null) return;

            float safeDt = Mathf.Clamp(dt, 0f, 0.1f);
            if (DockMode == WorldPromptDockMode.RightRailBelowQuest)
            {
                TickLateral(text, visible, safeDt, textAlreadyLocalized);
                return;
            }

            bool blockedByModal = UIInputBlocker.IsModalOpen;
            _wantVisible = visible && !blockedByModal && cam != null && !string.IsNullOrEmpty(text);
            if (_wantVisible)
            {
                _rawText = text;
                string localized = textAlreadyLocalized ? _rawText : LocalizationCatalog.TranslateText(_rawText);
                if (!string.Equals(_lastDisplayedText, localized, StringComparison.Ordinal) || _lastTextAlreadyLocalized != textAlreadyLocalized)
                {
                    _lastDisplayedText = localized;
                    _lastTextAlreadyLocalized = textAlreadyLocalized;
                    ApplyParsedContent(localized, textAlreadyLocalized);
                }
            }

            float target = _wantVisible ? 1f : 0f;
            float step = FadeSeconds > 0.001f ? safeDt / FadeSeconds : 1f;
            _alpha = Mathf.MoveTowards(_alpha, target, step);

            bool show = _alpha > 0.01f;
            DisplayStyle wantDisplay = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (_anchor.style.display != wantDisplay)
                _anchor.style.display = wantDisplay;
            if (!show) return;

            if (cam == null)
            {
                _alpha = 0f;
                _anchor.style.opacity = 0f;
                if (_anchor.style.display != DisplayStyle.None)
                    _anchor.style.display = DisplayStyle.None;
                return;
            }

            Vector3 screen = cam.WorldToScreenPoint(worldPos);
            if (screen.z < 0.05f)
            {
                _alpha = 0f;
                _anchor.style.opacity = 0f;
                if (_anchor.style.display != DisplayStyle.None)
                    _anchor.style.display = DisplayStyle.None;
                return;
            }

            _animTime += safeDt > 0.0001f ? safeDt : 0.016f;

            // Suavização elástica na entrada/saída
            float smoothA = _alpha * _alpha * (3f - 2f * _alpha);
            float popScale = Mathf.Lerp(0.88f, 1.0f, smoothA);
            _anchor.style.opacity = smoothA;
            _anchor.style.scale = new Scale(new Vector3(popScale, popScale, 1f));

            // Mapeia coordenada de tela -> painel UI Toolkit (1920x1080 escalado)
            float panelW = (_root != null && _root.layout.width > 64f) ? _root.layout.width : 1920f;
            float panelH = (_root != null && _root.layout.height > 64f) ? _root.layout.height : 1080f;
            float screenW = Mathf.Max(1f, Screen.width);
            float screenH = Mathf.Max(1f, Screen.height);

            float px = (screen.x / screenW) * panelW;
            float py = panelH - (screen.y / screenH) * panelH;

            float cardW = (_card.layout.width > 80f) ? _card.layout.width : _estimatedWidth;
            float cardH = (_card.layout.height > 40f) ? _card.layout.height : _estimatedHeight;

            float bob = Mathf.Sin(_animTime * (Mathf.PI * 2f * BobHz)) * BobPixels;

            // Posiciona o modal flutuando logo acima do ponto 3D + margem segura direita (nunca colide no Quest Tracker!)
            float leftX = px - cardW * 0.5f;
            float topY = py - cardH - 12f + bob;

            float marginLeft = 28f;
            float marginRight = panelW >= 1200f ? Mathf.Min(355f, panelW * 0.24f) : 28f;
            float marginTop = 90f;
            float marginBottom = 110f;

            float maxLeft = Mathf.Max(marginLeft, panelW - cardW - marginRight);
            float maxTop = Mathf.Max(marginTop, panelH - cardH - marginBottom);

            leftX = Mathf.Clamp(leftX, marginLeft, maxLeft);
            topY = Mathf.Clamp(topY, marginTop, maxTop);

            _anchor.style.left = leftX;
            _anchor.style.top = topY;

            // Pulso sutil na aura e medalhão octogonal
            if (_aura != null)
            {
                float pulse = 0.24f + 0.10f * Mathf.Sin(_animTime * 2.8f);
                _aura.style.opacity = pulse * smoothA;
            }
            _keycapCanvas?.MarkDirtyRepaint();
            _cardFx?.MarkDirtyRepaint();
        }

        private void TickLateral(string text, bool visible, float safeDt, bool textAlreadyLocalized)
        {
            if (IsBgmPlaylistOpenAtBottomRight())
            {
                UnregisterLateral();
                _wantVisible = false;
                _alpha = 0f;
                _currentLateralHeight = 0f;
                _lastLateralStackOffsetY = 0f;
                if (_anchor.style.display != DisplayStyle.None)
                    _anchor.style.display = DisplayStyle.None;
                _anchor.style.opacity = 0f;
                _anchor.style.maxHeight = 0f;
                if (_aura != null) _aura.style.opacity = 0f;
                return;
            }

            bool hasLoot = visible && !string.IsNullOrEmpty(text);
            _wantVisible = GroundLootLateralLayoutRules.ShouldShowLateralLootDock(
                hasLoot,
                UIInputBlocker.IsModalOpen,
                MenuOpenState.BigMapOpen,
                HudSafeArea.RightInset);

            if (_wantVisible)
            {
                RegisterLateral();
                _rawText = text;
                string display = textAlreadyLocalized ? _rawText : LocalizationCatalog.TranslateText(_rawText);
                if (!string.Equals(_lastDisplayedText, display, StringComparison.Ordinal) || _lastTextAlreadyLocalized != textAlreadyLocalized)
                {
                    _lastDisplayedText = display;
                    _lastTextAlreadyLocalized = textAlreadyLocalized;
                    ApplyParsedContent(display, textAlreadyLocalized);
                    _lateralLayoutDirtyFrames = 2;
                }
                if (_lateralContextDirty)
                    ApplyLateralContextToUi();
                else if (_lateralUseUnicodeFallback && (!_lastFallbackLang.HasValue || _lastFallbackLang.Value != GameSettingsManager.CurrentLanguage))
                    ApplyTypographyForMode();
            }
            else
            {
                UnregisterLateral();
            }

            float target = _wantVisible ? 1f : 0f;
            float step = FadeSeconds > 0.001f ? safeDt / FadeSeconds : 1f;
            _alpha = Mathf.MoveTowards(_alpha, target, step);

            bool show = _alpha > 0.01f;
            if (!show)
            {
                if (_anchor.style.display != DisplayStyle.None)
                    _anchor.style.display = DisplayStyle.None;
                _lastLateralStackOffsetY = 0f;
                return;
            }

            _animTime += safeDt > 0.0001f ? safeDt : 0.016f;
            float smoothA = _alpha * _alpha * (3f - 2f * _alpha);

            float panelW = (_root != null && _root.layout.width > 64f) ? _root.layout.width : GroundLootLateralLayoutRules.ReferenceWidth;
            float panelH = (_root != null && _root.layout.height > 64f) ? _root.layout.height : GroundLootLateralLayoutRules.ReferenceHeight;

            QueryQuestTracker(safeDt, out float questBottomY, out bool questVisible);
            bool hasFallbackDock = DetectFallbackRightRailDock(safeDt);
            bool bgmExpanded = IsBgmExpandedAtBottomRight();

            float desiredH = ComputeDesiredLateralHeight();
            float stackOffsetY = _wantVisible ? ComputeLateralStackOffsetY() : _lastLateralStackOffsetY;
            if (_wantVisible)
                _lastLateralStackOffsetY = stackOffsetY;

            GroundLootLateralLayoutRules.DockRect rect = GroundLootLateralLayoutRules.ComputeDockRect(
                panelW,
                panelH,
                questBottomY,
                questVisible,
                hasFallbackDock,
                bgmExpanded,
                stackOffsetY,
                desiredH);

            _anchor.style.left = rect.Left;
            _anchor.style.top = rect.Top;
            _anchor.style.width = rect.Width;

            if (rect.Height <= 1f)
            {
                _currentLateralHeight = 0f;
                _anchor.style.maxHeight = 0f;
                _anchor.style.opacity = 0f;
                if (_anchor.style.display != DisplayStyle.None)
                    _anchor.style.display = DisplayStyle.None;
                if (_aura != null) _aura.style.opacity = 0f;
                return;
            }

            if (_anchor.style.display != DisplayStyle.Flex)
                _anchor.style.display = DisplayStyle.Flex;
            _anchor.style.opacity = smoothA;
            _anchor.style.scale = new Scale(Vector3.one);

            _currentLateralHeight = rect.Height;
            if (rect.Height + 0.5f < desiredH)
                _anchor.style.maxHeight = rect.Height;
            else
                _anchor.style.maxHeight = StyleKeyword.Null;

            if (rect.Width < GroundLootLateralLayoutRules.RailWidth - 0.5f && rect.Width > 1f)
            {
                _card.style.width = rect.Width;
                _card.style.minWidth = rect.Width;
                _card.style.maxWidth = rect.Width;
            }
            else
            {
                _card.style.width = StyleKeyword.Null;
                _card.style.minWidth = StyleKeyword.Null;
                _card.style.maxWidth = StyleKeyword.Null;
            }

            if (_aura != null) _aura.style.opacity = 0f;
            _keycapCanvas?.MarkDirtyRepaint();
            _cardFx?.MarkDirtyRepaint();
        }

        private float ComputeDesiredLateralHeight()
        {
            int overflowSlot = _lateralOverflowVisible ? 1 : 0;
            int totalCount = Math.Max(1, 1 + _secondaryActiveCount + overflowSlot);
            float baseEst = GroundLootLateralLayoutRules.ComputeEstimatedPanelHeight(totalCount, out _, out _);
            if (_secondaryActiveCount == 0 && _lateralHeaderVisible)
                baseEst = Mathf.Max(baseEst, GroundLootLateralLayoutRules.SingleCardHeight + GroundLootLateralLayoutRules.HeaderHeight + GroundLootLateralLayoutRules.RowGap);
            if (_chipsRow != null && _chipsRow.style.display == DisplayStyle.Flex)
                baseEst += 22f;

            if (_lateralLayoutDirtyFrames > 0)
            {
                _lateralLayoutDirtyFrames--;
                return baseEst;
            }
            if (_card != null && _card.layout.height > 40f && Mathf.Abs(_card.layout.height - baseEst) <= 44f)
                return _card.layout.height;
            return baseEst;
        }

        private void RegisterLateral()
        {
            if (!ActiveLateralInstances.Contains(this))
                ActiveLateralInstances.Add(this);
        }

        private void UnregisterLateral()
        {
            ActiveLateralInstances.Remove(this);
        }

        private float ComputeLateralStackOffsetY()
        {
            float offset = 0f;
            for (int i = 0; i < ActiveLateralInstances.Count; i++)
            {
                var other = ActiveLateralInstances[i];
                if (other == null || other._docGo == null)
                {
                    ActiveLateralInstances.RemoveAt(i);
                    i--;
                    continue;
                }
                if (ReferenceEquals(other, this)) break;
                if (!other._wantVisible || other._alpha <= 0.01f) continue;
                float h = other._currentLateralHeight > 1f
                    ? other._currentLateralHeight
                    : GroundLootLateralLayoutRules.SingleCardHeight;
                offset += h + GroundLootLateralLayoutRules.Gap;
            }
            return offset;
        }

        private void QueryQuestTracker(float safeDt, out float questBottomY, out bool questVisible)
        {
            if (_cachedQuestCard == null)
            {
                _questLookupCooldown -= safeDt;
                if (_questLookupCooldown <= 0f)
                {
                    _questLookupCooldown = SceneWidgetLookupInterval;
                    _cachedQuestCard = UnityEngine.Object.FindFirstObjectByType<HudQuestTrackerCard>();
                }
            }
            if (_cachedQuestCard != null && _cachedQuestCard.gameObject.activeInHierarchy && _cachedQuestCard.IsShown)
            {
                float h = 0f;
                var rt = _cachedQuestCard.Rect;
                if (rt != null)
                    h = rt.sizeDelta.y > 1f ? rt.sizeDelta.y : rt.rect.height;
                questBottomY = _cachedQuestCard.CardTopOffset + Mathf.Max(0f, h);
                questVisible = true;
                return;
            }
            questBottomY = GroundLootLateralLayoutRules.QuestFallbackBottomY;
            questVisible = false;
        }

        private bool DetectFallbackRightRailDock(float safeDt)
        {
            if (_cachedSideDock == null)
            {
                _sideDockLookupCooldown -= safeDt;
                if (_sideDockLookupCooldown <= 0f)
                {
                    _sideDockLookupCooldown = SceneWidgetLookupInterval;
                    _cachedSideDock = UnityEngine.Object.FindFirstObjectByType<HudSideItemsDock>();
                }
            }
            if (_cachedSideDock == null || !_cachedSideDock.gameObject.activeInHierarchy)
                return false;
            if (_cachedSideDock.IsUnifiedBottomDocked || !_cachedSideDock.IsShown || _cachedSideDock.IsCollapsed)
                return false;
            var rt = _cachedSideDock.Root;
            if (rt != null && rt.anchorMax.x < 0.9f)
                return false;
            return true;
        }

        private static bool IsBgmExpandedAtBottomRight()
        {
            var bgm = BgmMusicPlayerOverlay.Instance;
            if (bgm == null || !bgm.gameObject.activeInHierarchy) return false;
            if (bgm.IsHiddenForMenu || bgm.IsExternallySuppressed || bgm.IsSpaceFlightRightRailMode) return false;
            return bgm.IsExpanded || bgm.IsPlaylistOpen;
        }

        private static bool IsBgmPlaylistOpenAtBottomRight()
        {
            var bgm = BgmMusicPlayerOverlay.Instance;
            if (bgm == null || !bgm.gameObject.activeInHierarchy) return false;
            if (bgm.IsHiddenForMenu || bgm.IsExternallySuppressed || bgm.IsSpaceFlightRightRailMode) return false;
            return bgm.IsPlaylistOpen;
        }

        private static bool ColorsEqual(Color a, Color b)
        {
            return (Vector4)a == (Vector4)b;
        }

        public void Hide(float dt)
        {
            UnregisterLateral();
            Tick(null, Vector3.zero, "", false, dt, false);
        }

        public void Dispose()
        {
            UnregisterLateral();
            if (_watcher != null)
            {
                _watcher.Unregister(this);
                _watcher = null;
            }
            if (_docGo != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_docGo);
                else UnityEngine.Object.DestroyImmediate(_docGo);
                _docGo = null;
            }
            if (_panelSettings != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_panelSettings);
                else UnityEngine.Object.DestroyImmediate(_panelSettings);
                _panelSettings = null;
            }
            _document = null;
            _root = null;
            _anchor = null;
            _aura = null;
            _card = null;
            _bg = null;
            _cardFx = null;
            _frameArt = null;
            _mainRow = null;
            _keycapCanvas = null;
            _keycapLbl = null;
            _titleLbl = null;
            _chipsRow = null;
            _lootHeader = null;
            _lootHeaderLbl = null;
            _lootCountBadge = null;
            _lateralMetaRow = null;
            _lateralVacuumChip = null;
            _lateralHintLbl = null;
            _lootList = null;
            _lootOverflowLbl = null;
            for (int i = 0; i < _secondaryRows.Length; i++)
            {
                _secondaryRows[i] = null;
                _secondaryActions[i] = null;
            }
            _cachedQuestCard = null;
            _cachedSideDock = null;
            _questLookupCooldown = 0f;
            _sideDockLookupCooldown = 0f;
            _lastDisplayedText = "";
            _lastTextAlreadyLocalized = false;
            _currentThemeClass = "";
            _appliedUnicodeFallback = false;
            _lateralUseUnicodeFallback = false;
            _lastFallbackLang = null;
            _lastLateralStackOffsetY = 0f;
            ClearLateralContextState();
            _currentLateralHeight = GroundLootLateralLayoutRules.SingleCardHeight;
            _alpha = 0f;
            _wantVisible = false;
        }

        public static string CurrentInteractText(string socketOrLabel, bool socketIsName)
        {
            string verb = socketIsName
                ? WorldInteractPromptLogic.VerbForSocket(socketOrLabel)
                : (string.IsNullOrEmpty(socketOrLabel) ? "Interagir" : socketOrLabel);
            if (DesktopInputRouter.IsUsingGamepad)
                return (DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.ConfirmOrInteract) + " " + verb).Trim();
            return GameInputBindings.FormatInteractPrompt(verb);
        }

        /// <summary>
        /// Separa qualquer prompt de interação (ex.: "[F] Quarto do Capitão (Dormir · 100% HP/MP · Mundo dos Sonhos)")
        /// em tecla do medalhão, título limpo e lista de chips estruturados (sem esticar o balão pela tela!).
        /// </summary>
        public static void ParsePromptText(string rawText, out string keycap, out string title, out string[] detailChips)
        {
            keycap = "F";
            title = "";
            detailChips = Array.Empty<string>();
            if (string.IsNullOrWhiteSpace(rawText)) return;

            string s = rawText.Trim();

            // 1. Extrai tecla inicial entre colchetes "[F] ..." ou glyph curto inicial
            if (s.StartsWith("[", StringComparison.Ordinal))
            {
                int closeIdx = s.IndexOf(']');
                if (closeIdx > 1 && closeIdx <= 8)
                {
                    keycap = s.Substring(1, closeIdx - 1).Trim().ToUpperInvariant();
                    s = s.Substring(closeIdx + 1).Trim();
                }
            }
            else if (s.StartsWith("(", StringComparison.Ordinal))
            {
                int closeIdx = s.IndexOf(')');
                if (closeIdx > 1 && closeIdx <= 6)
                {
                    keycap = s.Substring(1, closeIdx - 1).Trim().ToUpperInvariant();
                    s = s.Substring(closeIdx + 1).Trim();
                }
            }

            // 2. Separa detalhes entre parênteses finais: "Quarto do Capitão (Dormir · 100% HP/MP · Mundo dos Sonhos)"
            // Exige ')' no fim da string e parêntese '(' correspondente balanceado para preservar "Protegido (12s): Item".
            string detailsRaw = null;
            int closeParen = s.LastIndexOf(')');
            int openParen = -1;
            if (closeParen == s.Length - 1 && closeParen > 0)
            {
                int depth = 0;
                for (int i = closeParen; i >= 0; i--)
                {
                    if (s[i] == ')') depth++;
                    else if (s[i] == '(')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            openParen = i;
                            break;
                        }
                    }
                }
            }
            if (openParen > 0 && closeParen == s.Length - 1 && closeParen > openParen)
            {
                title = s.Substring(0, openParen).Trim();
                detailsRaw = s.Substring(openParen + 1, closeParen - openParen - 1).Trim();
            }
            else
            {
                // Também suporta separadores " — " ou " - " quando não há parênteses
                int dashIdx = s.IndexOf(" — ", StringComparison.Ordinal);
                if (dashIdx < 0) dashIdx = s.IndexOf(" · ", StringComparison.Ordinal);
                if (dashIdx > 0)
                {
                    title = s.Substring(0, dashIdx).Trim();
                    detailsRaw = s.Substring(dashIdx + 3).Trim();
                }
                else
                {
                    title = s;
                }
            }

            if (!string.IsNullOrEmpty(detailsRaw))
            {
                string[] parts = detailsRaw.Split(new[] { '·', '|', '•' }, StringSplitOptions.RemoveEmptyEntries);
                var cleaned = new List<string>(parts.Length);
                for (int i = 0; i < parts.Length; i++)
                {
                    string part = parts[i].Trim();
                    if (!string.IsNullOrEmpty(part))
                        cleaned.Add(part);
                }
                detailChips = cleaned.ToArray();
            }
        }

        public static string ResolveThemeClass(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string lower = text.ToLowerInvariant();
            if (lower.Contains("baú") || lower.Contains("bau") || lower.Contains("chest"))
                return "pd-wip-card--loot";
            if (lower.Contains("sonho") || lower.Contains("dream") || lower.Contains("dormir") || lower.Contains("sleep") || lower.Contains("capitão") || lower.Contains("captain"))
                return "pd-wip-card--dream";
            if (lower.Contains("cozinha") || lower.Contains("kitchen") || lower.Contains("descans") || lower.Contains("rest") || lower.Contains("cabine") || lower.Contains("cabin") || lower.Contains("checkpoint") || lower.Contains("curar"))
                return "pd-wip-card--rest";
            if (lower.Contains("tesouro") || lower.Contains("cristal") || lower.Contains("crystal") || lower.Contains("coletar") || lower.Contains("pegar ") || lower.Contains("pick up ") || lower.Contains(" sob"))
                return "pd-wip-card--loot";
            if (lower.Contains("ferreiro") || lower.Contains("forja") || lower.Contains("blacksmith") || lower.Contains("loja") || lower.Contains("shop") || lower.Contains("anão") || lower.Contains("dwarf"))
                return "pd-wip-card--forge";
            if (lower.Contains("boss") || lower.Contains("arena") || lower.Contains("chefe") || lower.Contains("perigo") || lower.Contains("colosso") || lower.Contains("serpente"))
                return "pd-wip-card--danger";
            if (lower.Contains("teletransporte") || lower.Contains("portal") || lower.Contains("nave") || lower.Contains("mapa estelar") || lower.Contains("star map") || lower.Contains("teleport") || lower.Contains("núcleo") || lower.Contains("ponte"))
                return "pd-wip-card--portal";
            return "";
        }

        private void ApplyParsedContent(string display, bool textAlreadyLocalized)
        {
            ParsePromptText(display, out string keycap, out string title, out string[] chips);
            CurrentParsedKeycap = keycap;
            CurrentParsedTitle = title;
            CurrentParsedChipCount = chips.Length;

            bool isLateral = DockMode == WorldPromptDockMode.RightRailBelowQuest;
            object marker = textAlreadyLocalized ? PreLocalizedText.Marker : null;

            if (_keycapLbl != null)
            {
                _keycapLbl.userData = marker;
                _keycapLbl.text = keycap;
                _keycapLbl.EnableInClassList("pd-wip-keycap-lbl--wide", keycap.Length > 2);
            }
            if (_titleLbl != null)
            {
                _titleLbl.userData = marker;
                _titleLbl.text = string.IsNullOrEmpty(title) ? display : title;
            }

            // Tema visual automático coerente com o tipo de interação
            // No modo lateral (saque próximo), usa sempre --loot por padrão para que nomes de item
            // com palavras-chave (ex.: "sonho", "chefe", "forja", "portal", "descans") não troquem o CSS dos chips.
            string theme = isLateral
                ? "pd-wip-card--loot"
                : ResolveThemeClass(display);

            if (!string.Equals(_currentThemeClass, theme, StringComparison.Ordinal))
            {
                _currentThemeClass = theme;
                for (int i = 0; i < ThemeModifierClasses.Length; i++)
                    _card?.EnableInClassList(ThemeModifierClasses[i], string.Equals(ThemeModifierClasses[i], theme, StringComparison.Ordinal));
                if (!_accentOverride.HasValue)
                {
                    ResolveThemeColors(theme, out _themePrimary, out _themeGold);
                    if (_aura != null)
                        _aura.style.unityBackgroundImageTintColor = _themePrimary;
                }
            }

            if (_chipsRow != null)
            {
                if (isLateral)
                {
                    if (chips.Length > 0)
                    {
                        _chipsRow.style.display = DisplayStyle.Flex;
                        _chipsRow.Clear();
                        GameLanguage fallbackLang = GameSettingsManager.CurrentLanguage;
                        for (int i = 0; i < chips.Length; i++)
                        {
                            var chip = new Label(chips[i]) { pickingMode = PickingMode.Ignore, userData = marker };
                            chip.AddToClassList("pd-wip-chip");
                            ApplyLabelFont(chip, isTitle: false, _lateralUseUnicodeFallback, fallbackLang);
                            _chipsRow.Add(chip);
                        }
                    }
                    else
                    {
                        if (_chipsRow.childCount > 0) _chipsRow.Clear();
                        _chipsRow.style.display = DisplayStyle.None;
                    }
                }
                else
                {
                    _chipsRow.style.display = DisplayStyle.Flex;
                    _chipsRow.Clear();
                    if (chips.Length > 0)
                    {
                        for (int i = 0; i < chips.Length; i++)
                        {
                            var chip = new Label(chips[i]) { pickingMode = PickingMode.Ignore, userData = marker };
                            chip.AddToClassList("pd-wip-chip");
                            ApplyBodyFont(chip);
                            _chipsRow.Add(chip);
                        }
                    }
                    else
                    {
                        var hint = new Label(LocalizationCatalog.T(
                            $"✦  PRESSIONE [{keycap}] OU CLIQUE",
                            $"✦  PRESS [{keycap}] OR CLICK"))
                        { pickingMode = PickingMode.Ignore };
                        hint.AddToClassList("pd-wip-hint-lbl");
                        ApplyBodyFont(hint);
                        _chipsRow.Add(hint);
                    }
                }
            }

            if (_accentOverride.HasValue) ApplyAccentStyles();

            int longest = Math.Max(title.Length, chips.Length > 0 ? Math.Min(34, string.Join("  ", chips).Length) : 22);
            _estimatedWidth = Mathf.Clamp(116f + longest * 9.8f, 268f, 444f);
            _estimatedHeight = chips.Length >= 3 ? 102f : 88f;
        }

        private static void ResolveThemeColors(string themeClass, out Color primary, out Color accentGold)
        {
            accentGold = new Color(0.98f, 0.82f, 0.38f, 1f);
            switch (themeClass)
            {
                case "pd-wip-card--dream":
                    primary = new Color(0.68f, 0.48f, 1.00f, 1f);
                    break;
                case "pd-wip-card--rest":
                    primary = new Color(0.22f, 0.96f, 0.68f, 1f);
                    break;
                case "pd-wip-card--loot":
                    primary = new Color(1.00f, 0.82f, 0.30f, 1f);
                    break;
                case "pd-wip-card--forge":
                    primary = new Color(1.00f, 0.56f, 0.18f, 1f);
                    break;
                case "pd-wip-card--danger":
                    primary = new Color(1.00f, 0.32f, 0.42f, 1f);
                    break;
                default:
                    primary = new Color(0.22f, 0.90f, 1.00f, 1f);
                    break;
            }
        }

        private void PaintOctagonalKeycap(MeshGenerationContext ctx)
        {
            Rect r = _keycapCanvas.contentRect;
            if (r.width < 12f || r.height < 12f) return;

            var p = ctx.painter2D;
            Vector2 c = r.center;
            float rad = Mathf.Min(r.width, r.height) * 0.46f;
            float pulse = 0.72f + 0.28f * Mathf.Sin(_animTime * 3.6f);

            // Halo externo suave pulsante
            p.fillColor = new Color(_themePrimary.r, _themePrimary.g, _themePrimary.b, 0.18f * pulse);
            p.BeginPath();
            p.Arc(c, rad * 1.12f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Fill();

            // Fundo octogonal escuro obsidiana
            FillOctagon(p, c, rad * 0.92f, new Color(0.03f, 0.06f, 0.14f, 0.96f));

            // Borda octogonal externa dourada + interna na cor temática
            StrokeOctagon(p, c, rad * 0.92f, 1.8f, new Color(_themeGold.r, _themeGold.g, _themeGold.b, 0.92f));
            StrokeOctagon(p, c, rad * 0.76f, 1.1f, new Color(_themePrimary.r, _themePrimary.g, _themePrimary.b, 0.78f * pulse));

            // Dois arcos energéticos orbitando suavemente a tecla [F]
            float deg = _animTime * 54f;
            p.lineWidth = 1.6f;
            p.strokeColor = new Color(_themePrimary.r, _themePrimary.g, _themePrimary.b, 0.88f);
            p.BeginPath(); p.Arc(c, rad * 1.02f, Angle.Degrees(deg), Angle.Degrees(deg + 58f)); p.Stroke();
            p.BeginPath(); p.Arc(c, rad * 1.02f, Angle.Degrees(deg + 180f), Angle.Degrees(deg + 238f)); p.Stroke();
        }

        private void PaintCardAmbientFx(MeshGenerationContext ctx)
        {
            Rect r = _cardFx.contentRect;
            if (r.width < 32f || r.height < 24f) return;

            var p = ctx.painter2D;
            // Sutil linha luminosa no topo do vidro + varredura diagonal suave a cada 3.2s
            p.fillColor = new Color(_themePrimary.r, _themePrimary.g, _themePrimary.b, 0.08f);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 0f));
            p.LineTo(new Vector2(r.width, 0f));
            p.LineTo(new Vector2(r.width, r.height * 0.38f));
            p.LineTo(new Vector2(0f, r.height * 0.38f));
            p.ClosePath();
            p.Fill();

            float cyc = (_animTime * 0.32f) % 1f;
            if (cyc < 0.35f)
            {
                float u = cyc / 0.35f;
                float x = Mathf.Lerp(-60f, r.width + 60f, u);
                float a = Mathf.Sin(u * Mathf.PI) * 0.14f;
                p.fillColor = new Color(_themePrimary.r, _themePrimary.g, _themePrimary.b, a);
                p.BeginPath();
                p.MoveTo(new Vector2(x - 18f, 0f));
                p.LineTo(new Vector2(x + 14f, 0f));
                p.LineTo(new Vector2(x - 10f, r.height));
                p.LineTo(new Vector2(x - 42f, r.height));
                p.ClosePath();
                p.Fill();
            }
        }

        private static void FillOctagon(Painter2D p, Vector2 c, float r, Color col)
        {
            p.fillColor = col;
            p.BeginPath();
            for (int i = 0; i < 8; i++)
            {
                float a = (22.5f + i * 45f) * Mathf.Deg2Rad;
                Vector2 pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (i == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
        }

        private static void StrokeOctagon(Painter2D p, Vector2 c, float r, float width, Color col)
        {
            p.lineWidth = width;
            p.strokeColor = col;
            p.BeginPath();
            for (int i = 0; i <= 8; i++)
            {
                float a = (22.5f + (i % 8) * 45f) * Mathf.Deg2Rad;
                Vector2 pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (i == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.ClosePath();
            p.Stroke();
        }

        private void ApplyTypographyForMode()
        {
            bool useFallback = DockMode == WorldPromptDockMode.RightRailBelowQuest && _lateralUseUnicodeFallback;
            GameLanguage fallbackLang = GameSettingsManager.CurrentLanguage;
            _appliedUnicodeFallback = useFallback;
            _lastFallbackLang = useFallback ? fallbackLang : (GameLanguage?)null;

            ApplyLabelFont(_keycapLbl, isTitle: true, useFallback, fallbackLang);
            ApplyLabelFont(_titleLbl, isTitle: true, useFallback, fallbackLang);
            ApplyLabelFont(_lootHeaderLbl, isTitle: false, useFallback, fallbackLang);
            ApplyLabelFont(_lootCountBadge, isTitle: false, useFallback, fallbackLang);
            ApplyLabelFont(_lateralVacuumChip, isTitle: false, useFallback, fallbackLang);
            ApplyLabelFont(_lateralHintLbl, isTitle: false, useFallback, fallbackLang);
            ApplyLabelFont(_lootOverflowLbl, isTitle: false, useFallback, fallbackLang);

            for (int i = 0; i < _secondaryRows.Length; i++)
            {
                if (_secondaryRows[i]?.Label != null)
                    ApplyLabelFont(_secondaryRows[i].Label, isTitle: false, useFallback, fallbackLang);
            }

            if (_chipsRow != null)
            {
                foreach (var ch in _chipsRow.Children())
                    ApplyLabelFont(ch, isTitle: false, useFallback, fallbackLang);
            }
        }

        private static void ApplyLabelFont(VisualElement el, bool isTitle, bool useUnicodeFallback, GameLanguage fallbackLang)
        {
            if (el == null) return;
            if (useUnicodeFallback)
            {
                Font fallback = ResolveUnicodeFallbackFont(fallbackLang);
                if (fallback != null)
                {
                    el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(fallback));
                    el.style.unityFont = new StyleFont(fallback);
                }
                else
                {
                    el.style.unityFontDefinition = new StyleFontDefinition(StyleKeyword.Null);
                    el.style.unityFont = new StyleFont(StyleKeyword.Null);
                }
                el.style.letterSpacing = fallbackLang == GameLanguage.AR
                    ? new StyleLength(0f)
                    : new StyleLength(StyleKeyword.Null);
                return;
            }

            Font f = isTitle ? CosmicNameStyle.DisplayFont : PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            if (f != null)
                el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
            el.style.unityFont = new StyleFont(StyleKeyword.Null);
            el.style.letterSpacing = new StyleLength(StyleKeyword.Null);
        }

        private static Font ResolveUnicodeFallbackFont(GameLanguage lang)
        {
            if (lang == GameLanguage.CH)
            {
                if (!_triedCjkFallbackFont)
                {
                    _triedCjkFallbackFont = true;
                    _cachedCjkFallbackFont = TryCreateOsFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" });
                }
                return _cachedCjkFallbackFont ?? PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            }
            if (lang == GameLanguage.AR)
            {
                if (!_triedArabicFallbackFont)
                {
                    _triedArabicFallbackFont = true;
                    _cachedArabicFallbackFont = TryCreateOsFont(new[] { "Segoe UI", "Tahoma", "Noto Sans Arabic", "DejaVu Sans", "Arial" });
                }
                return _cachedArabicFallbackFont ?? PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            }
            return PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
        }

        private static Font TryCreateOsFont(string[] candidates)
        {
            try
            {
                return Font.CreateDynamicFontFromOSFont(candidates, 16);
            }
            catch
            {
                return null;
            }
        }

        private static void ApplyTitleFont(VisualElement el)
        {
            if (el == null) return;
            var f = CosmicNameStyle.DisplayFont;
            if (f != null)
                el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
        }

        private static void ApplyBodyFont(VisualElement el)
        {
            if (el == null) return;
            var f = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            if (f != null)
                el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
        }
    }
}
