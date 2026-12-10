using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal Cyberpunk Futurístico Neon do Sistema Unificado de Cozinha (UI Toolkit + KitchenCookingModal.uss).
    /// Compartilhado de forma 100% idêntica entre:
    /// - Nave-Mãe (Deck 3 · Cozinha da Tripulação) via <see cref="KitchenLocation.MotherShipGalley"/>
    /// - Base Planetária (Terra Nova · Cozinha da Base) via <see cref="KitchenLocation.PlanetaryBase"/>
    ///
    /// Arquitetura segura Unity 6 UI Toolkit:
    /// - Monta diretamente na raiz compartilhada de <see cref="UIThemeAndPanelManager"/> (zero UIDocument aninhado).
    /// - Fallback isolado com UIDocument raiz próprio caso usado sem UIThemeAndPanelManager.
    /// - Suporte completo aos 7 idiomas via <see cref="LocalizationCatalog"/>.
    /// </summary>
    public sealed class KitchenCookingModalView : MonoBehaviour
    {
        public const string StyleSheetResourcePath = "UI/KitchenCookingModal";

        private enum KitchenTabMode
        {
            All = 0,
            CombatBuff = 1,
            SpecialBanquet = 2,
            Pantry = 3
        }

        private static readonly Dictionary<string, Texture2D> IconCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDocument;
        private PanelSettings _standalonePanelSettings;
        private StyleSheet _sheet;

        private GameSession _session;
        private KitchenLocation _location = KitchenLocation.MotherShipGalley;
        private Action _onClose;
        private Action<string> _onStatusToast;

        private VisualElement _backdrop;
        private VisualElement _shell;
        private VisualElement _window;
        private Label _kickerLbl;
        private Label _titleLbl;
        private Label _subtitleLbl;
        private Label _goldPillLbl;
        private Label _mealsPillLbl;
        private Label _slotsPillLbl;
        private Button _closeBtn;

        private Button _tabAllBtn;
        private Button _tabBuffBtn;
        private Button _tabSpecialBtn;
        private Button _tabPantryBtn;
        private Button _onlyCookableBtn;

        private VisualElement _recipesSplitHost;
        private VisualElement _pantryWrapHost;
        private Label _leftColTitleLbl;
        private Label _leftColCountLbl;
        private ScrollView _recipeScroll;

        private Image _dishArtImg;
        private Label _dishRolePillLbl;
        private Label _dishBagPillLbl;
        private Label _dishTitleLbl;
        private Label _dishDescLbl;
        private Label _dishBuffsLbl;
        private Label _ingSectionLbl;
        private VisualElement _ingListHost;

        private Label _qtyLabel;
        private Button _qty1Btn;
        private Button _qty3Btn;
        private Button _qty5Btn;
        private Button _qtyMaxBtn;
        private Button _cookCtaBtn;
        private Button _serveCtaBtn;

        private Label _squadSectionLbl;
        private VisualElement _squadRowHost;
        private Label _unitBuffsLbl;

        private Label _pantryHeaderTitleLbl;
        private Label _pantryHeaderSubLbl;
        private ScrollView _pantryScroll;

        private Label _feedbackLbl;
        private Label _footerCloseLbl;
        private Label _footerSigLbl;

        private KitchenTabMode _activeTab = KitchenTabMode.All;
        private bool _onlyCookable;
        private string _selectedRecipeId;
        private string _selectedUnitId;
        private int _selectedBatchQty = 1;
        private bool _batchUseMax;
        private string _feedbackMessage = "";
        private bool _feedbackIsError;
        private bool _built;

        public bool IsReady => _built && _backdrop != null && _backdrop.parent != null;
        public bool IsOpen => IsReady && _backdrop.style.display == DisplayStyle.Flex;
        public KitchenLocation CurrentLocation => _location;
        public VisualElement RootBackdrop => _backdrop;

        public void Initialize(UIThemeAndPanelManager uiTheme, Action onClose, Action<string> onStatusToast = null)
        {
            _uiTheme = uiTheme != null
                ? uiTheme
                : (GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>());
            _onClose = onClose;
            _onStatusToast = onStatusToast;
            EnsureBuilt();
            Hide();
        }

        public void Open(GameSession session, KitchenLocation location)
        {
            _session = session;
            _location = location;
            EnsureBuilt();
            if (_backdrop == null) return;

            if (_activeTab == KitchenTabMode.Pantry && string.IsNullOrEmpty(_selectedRecipeId))
                _activeTab = KitchenTabMode.All;

            EnsureValidSelections();
            _feedbackMessage = LocalizationCatalog.T(
                "Escolha uma receita para cozinhar alimentos de buff ou reabasteça ingredientes na Despensa.",
                "Pick a recipe to cook buff dishes or restock raw ingredients in the Pantry.");
            _feedbackIsError = false;

            RefreshAll();
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);
            SfxBus.RaisePanel("kitchen", true);

            if (_shell != null)
            {
                if (Application.isPlaying)
                {
                    _shell.AddToClassList("kitchen-shell--entering");
                    _shell.schedule.Execute(() => _shell?.RemoveFromClassList("kitchen-shell--entering")).ExecuteLater(16);
                }
                else
                {
                    _shell.RemoveFromClassList("kitchen-shell--entering");
                }
            }
        }

        public void Hide()
        {
            if (_backdrop != null)
            {
                bool wasOpen = _backdrop.style.display == DisplayStyle.Flex;
                _backdrop.style.display = DisplayStyle.None;
                UIInputBlocker.UnregisterPickArea(_backdrop);
                if (wasOpen) SfxBus.RaisePanel("kitchen", false);
            }
        }

        public void RequestClose()
        {
            Hide();
            _onClose?.Invoke();
        }

        private void OnDestroy()
        {
            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }
            if (_standaloneDocument != null && _standaloneDocument.rootVisualElement != null)
                UIInputBlocker.UnregisterPanelRoot(_standaloneDocument.rootVisualElement);
            if (_standaloneDocGo != null)
            {
                if (Application.isPlaying) Destroy(_standaloneDocGo);
                else DestroyImmediate(_standaloneDocGo);
                _standaloneDocGo = null;
                _standaloneDocument = null;
            }
            if (_standalonePanelSettings != null)
            {
                if (Application.isPlaying) Destroy(_standalonePanelSettings);
                else DestroyImmediate(_standalonePanelSettings);
                _standalonePanelSettings = null;
            }
            _built = false;
        }

        private VisualElement ResolveHostRoot()
        {
            if (_uiTheme == null)
                _uiTheme = GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>();

            if (_uiTheme != null)
            {
                _uiTheme.EnsureInitialized();
                if (_uiTheme.Root != null)
                    return _uiTheme.Root;
            }

            if (_standaloneDocGo == null)
            {
                _standaloneDocGo = new GameObject("KitchenCookingModal_UIDoc");
                if (gameObject.scene.IsValid())
                    SceneManager.MoveGameObjectToScene(_standaloneDocGo, gameObject.scene);
                _standaloneDocGo.SetActive(false);
                _standaloneDocument = _standaloneDocGo.AddComponent<UIDocument>();

                var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
                _standalonePanelSettings = sharedPs != null
                    ? Instantiate(sharedPs)
                    : ScriptableObject.CreateInstance<PanelSettings>();
                if (_standalonePanelSettings.themeStyleSheet == null)
                {
                    var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                    if (defaultTheme != null) _standalonePanelSettings.themeStyleSheet = defaultTheme;
                }
                _standalonePanelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _standalonePanelSettings.referenceResolution = new Vector2Int(1920, 1080);
                _standalonePanelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                _standalonePanelSettings.match = 0.5f;
                _standalonePanelSettings.sortingOrder = 265;
                _standaloneDocument.panelSettings = _standalonePanelSettings;
                _standaloneDocGo.SetActive(true);
            }

            var standaloneRoot = _standaloneDocument != null ? _standaloneDocument.rootVisualElement : null;
            if (standaloneRoot != null)
            {
                standaloneRoot.pickingMode = PickingMode.Ignore;
                standaloneRoot.style.position = Position.Relative;
                standaloneRoot.style.flexGrow = 1;
                standaloneRoot.style.width = Length.Percent(100);
                standaloneRoot.style.height = Length.Percent(100);
                UIInputBlocker.RegisterPanelRoot(standaloneRoot);
                standaloneRoot.RegisterCallback<AttachToPanelEvent>(evt =>
                {
                    if (evt.destinationPanel != null)
                        UIInputBlocker.RegisterPanel(evt.destinationPanel);
                });
                if (standaloneRoot.panel != null)
                    UIInputBlocker.RegisterPanel(standaloneRoot.panel);
            }
            return standaloneRoot;
        }

        private void EnsureBuilt()
        {
            if (_built && _backdrop != null && _backdrop.parent != null)
                return;

            var hostRoot = ResolveHostRoot();
            if (hostRoot == null) return;

            if (_sheet == null)
                _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (_sheet != null && !hostRoot.styleSheets.Contains(_sheet))
                hostRoot.styleSheets.Add(_sheet);

            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }

            _backdrop = new VisualElement { name = "KitchenCookingModalBackdrop" };
            _backdrop.AddToClassList("kitchen-backdrop");
            _backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            _backdrop.AddToClassList(SolidTextBackdrop.SkipClass);
            _backdrop.pickingMode = PickingMode.Position;
            _backdrop.style.display = DisplayStyle.None;
            if (_sheet != null) _backdrop.styleSheets.Add(_sheet);

            _backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _backdrop)
                    RequestClose();
            });

            _shell = new VisualElement { name = "KitchenShell" };
            _shell.AddToClassList("kitchen-shell");
            _shell.pickingMode = PickingMode.Position;

            _window = new VisualElement { name = "KitchenWindow" };
            _window.AddToClassList("kitchen-window");
            _window.pickingMode = PickingMode.Position;

            // Retículos de canto neon
            AddCorner("kitchen-corner--tl");
            AddCorner("kitchen-corner--tr");
            AddCorner("kitchen-corner--bl");
            AddCorner("kitchen-corner--br");

            // Feixe laser superior tri-tone
            var topBeam = new VisualElement();
            topBeam.AddToClassList("kitchen-top-beam");
            topBeam.pickingMode = PickingMode.Ignore;
            var bAmber = new VisualElement(); bAmber.AddToClassList("kitchen-beam-amber");
            var bCyan = new VisualElement(); bCyan.AddToClassList("kitchen-beam-cyan");
            var bEm = new VisualElement(); bEm.AddToClassList("kitchen-beam-emerald");
            topBeam.Add(bAmber);
            topBeam.Add(bCyan);
            topBeam.Add(bEm);
            _window.Add(topBeam);

            BuildHeader();
            BuildToolbar();
            BuildBody();
            BuildFooter();

            _shell.Add(_window);
            _backdrop.Add(_shell);
            hostRoot.Add(_backdrop);
            _built = true;
        }

        private void AddCorner(string modClass)
        {
            var c = new VisualElement();
            c.AddToClassList("kitchen-corner");
            c.AddToClassList(modClass);
            c.pickingMode = PickingMode.Ignore;
            _window.Add(c);
        }

        private void BuildHeader()
        {
            var header = new VisualElement();
            header.AddToClassList("kitchen-header");

            var left = new VisualElement();
            left.AddToClassList("kitchen-header-left");

            var emblem = new VisualElement();
            emblem.AddToClassList("kitchen-emblem");
            var glyph = new Label("✦");
            glyph.AddToClassList("kitchen-emblem-glyph");
            emblem.Add(glyph);
            left.Add(emblem);

            var titleStack = new VisualElement();
            titleStack.AddToClassList("kitchen-title-stack");
            _kickerLbl = new Label(); _kickerLbl.AddToClassList("kitchen-kicker");
            _titleLbl = new Label(); _titleLbl.AddToClassList("kitchen-title");
            _subtitleLbl = new Label(); _subtitleLbl.AddToClassList("kitchen-subtitle");
            titleStack.Add(_kickerLbl);
            titleStack.Add(_titleLbl);
            titleStack.Add(_subtitleLbl);
            left.Add(titleStack);

            var right = new VisualElement();
            right.AddToClassList("kitchen-header-right");

            var goldPill = new VisualElement();
            goldPill.AddToClassList("kitchen-stat-pill");
            goldPill.AddToClassList("kitchen-stat-pill--gold");
            _goldPillLbl = new Label();
            _goldPillLbl.AddToClassList("kitchen-stat-pill-txt");
            goldPill.Add(_goldPillLbl);
            right.Add(goldPill);

            var mealsPill = new VisualElement();
            mealsPill.AddToClassList("kitchen-stat-pill");
            _mealsPillLbl = new Label();
            _mealsPillLbl.AddToClassList("kitchen-stat-pill-txt");
            mealsPill.Add(_mealsPillLbl);
            right.Add(mealsPill);

            var slotsPill = new VisualElement();
            slotsPill.AddToClassList("kitchen-stat-pill");
            _slotsPillLbl = new Label();
            _slotsPillLbl.AddToClassList("kitchen-stat-pill-txt");
            slotsPill.Add(_slotsPillLbl);
            right.Add(slotsPill);

            _closeBtn = new Button(RequestClose) { name = "KitchenCloseButton", text = "✕" };
            _closeBtn.AddToClassList("kitchen-close-btn");
            right.Add(_closeBtn);

            header.Add(left);
            header.Add(right);
            _window.Add(header);
        }

        private void BuildToolbar()
        {
            var bar = new VisualElement();
            bar.AddToClassList("kitchen-toolbar");

            var tabs = new VisualElement();
            tabs.AddToClassList("kitchen-tabs-row");

            _tabAllBtn = MakeTabButton("KitchenTabAll", () => SwitchTab(KitchenTabMode.All));
            _tabBuffBtn = MakeTabButton("KitchenTabBuff", () => SwitchTab(KitchenTabMode.CombatBuff));
            _tabSpecialBtn = MakeTabButton("KitchenTabSpecial", () => SwitchTab(KitchenTabMode.SpecialBanquet));
            _tabPantryBtn = MakeTabButton("KitchenTabPantry", () => SwitchTab(KitchenTabMode.Pantry));

            tabs.Add(_tabAllBtn);
            tabs.Add(_tabBuffBtn);
            tabs.Add(_tabSpecialBtn);
            tabs.Add(_tabPantryBtn);

            _onlyCookableBtn = new Button(() =>
            {
                _onlyCookable = !_onlyCookable;
                RefreshAll();
            }) { name = "KitchenOnlyCookableToggle" };
            _onlyCookableBtn.AddToClassList("kitchen-filter-toggle");

            bar.Add(tabs);
            bar.Add(_onlyCookableBtn);
            _window.Add(bar);
        }

        private Button MakeTabButton(string name, Action onClick)
        {
            var btn = new Button(onClick) { name = name };
            btn.AddToClassList("kitchen-tab-btn");
            return btn;
        }

        private void BuildBody()
        {
            var body = new VisualElement();
            body.AddToClassList("kitchen-body");

            // ---- Modo Receitas (2 Colunas) ----
            _recipesSplitHost = new VisualElement();
            _recipesSplitHost.style.flexDirection = FlexDirection.Row;
            _recipesSplitHost.style.flexGrow = 1;
            _recipesSplitHost.style.flexShrink = 1;
            _recipesSplitHost.style.overflow = Overflow.Hidden;

            // Coluna esquerda: lista de receitas
            var leftCol = new VisualElement();
            leftCol.AddToClassList("kitchen-left-col");

            var leftHeader = new VisualElement();
            leftHeader.AddToClassList("kitchen-col-header");
            _leftColTitleLbl = new Label(); _leftColTitleLbl.AddToClassList("kitchen-col-title");
            _leftColCountLbl = new Label(); _leftColCountLbl.AddToClassList("kitchen-col-count");
            leftHeader.Add(_leftColTitleLbl);
            leftHeader.Add(_leftColCountLbl);
            leftCol.Add(leftHeader);

            _recipeScroll = new ScrollView(ScrollViewMode.Vertical) { name = "KitchenRecipeScroll" };
            _recipeScroll.AddToClassList("kitchen-recipe-scroll");
            leftCol.Add(_recipeScroll);

            // Coluna direita: estação de preparo + esquadrão
            var rightCol = new VisualElement();
            rightCol.AddToClassList("kitchen-right-col");

            var dishHero = new VisualElement();
            dishHero.AddToClassList("kitchen-dish-hero");
            var artFrame = new VisualElement();
            artFrame.AddToClassList("kitchen-dish-art-frame");
            _dishArtImg = new Image { scaleMode = ScaleMode.ScaleAndCrop };
            _dishArtImg.AddToClassList("kitchen-dish-art");
            artFrame.Add(_dishArtImg);
            dishHero.Add(artFrame);

            var dishMeta = new VisualElement();
            dishMeta.AddToClassList("kitchen-dish-meta");
            var tagRow = new VisualElement();
            tagRow.AddToClassList("kitchen-dish-tag-row");
            _dishRolePillLbl = new Label(); _dishRolePillLbl.AddToClassList("kitchen-dish-role-pill");
            _dishBagPillLbl = new Label(); _dishBagPillLbl.AddToClassList("kitchen-dish-bag-pill");
            tagRow.Add(_dishRolePillLbl);
            tagRow.Add(_dishBagPillLbl);
            _dishTitleLbl = new Label(); _dishTitleLbl.AddToClassList("kitchen-dish-title");
            _dishDescLbl = new Label(); _dishDescLbl.AddToClassList("kitchen-dish-desc");
            _dishBuffsLbl = new Label(); _dishBuffsLbl.AddToClassList("kitchen-dish-buffs");
            dishMeta.Add(tagRow);
            dishMeta.Add(_dishTitleLbl);
            dishMeta.Add(_dishDescLbl);
            dishMeta.Add(_dishBuffsLbl);
            dishHero.Add(dishMeta);
            rightCol.Add(dishHero);

            _ingSectionLbl = new Label();
            _ingSectionLbl.AddToClassList("kitchen-section-title");
            rightCol.Add(_ingSectionLbl);

            _ingListHost = new VisualElement();
            _ingListHost.AddToClassList("kitchen-ing-list");
            rightCol.Add(_ingListHost);

            var qtyRow = new VisualElement();
            qtyRow.AddToClassList("kitchen-qty-row");
            var qtyGroup = new VisualElement();
            qtyGroup.AddToClassList("kitchen-qty-group");
            _qtyLabel = new Label(); _qtyLabel.AddToClassList("kitchen-qty-label");
            _qty1Btn = MakeQtyButton("×1", () => SetBatchQty(1, false));
            _qty3Btn = MakeQtyButton("×3", () => SetBatchQty(3, false));
            _qty5Btn = MakeQtyButton("×5", () => SetBatchQty(5, false));
            _qtyMaxBtn = MakeQtyButton("MÁX", () => SetBatchQty(1, true));
            qtyGroup.Add(_qtyLabel);
            qtyGroup.Add(_qty1Btn);
            qtyGroup.Add(_qty3Btn);
            qtyGroup.Add(_qty5Btn);
            qtyGroup.Add(_qtyMaxBtn);
            qtyRow.Add(qtyGroup);
            rightCol.Add(qtyRow);

            var actionsRow = new VisualElement();
            actionsRow.AddToClassList("kitchen-actions-row");
            _cookCtaBtn = new Button(OnCookClicked) { name = "KitchenCookButton" };
            _cookCtaBtn.AddToClassList("kitchen-cta-primary");
            _serveCtaBtn = new Button(OnServeClicked) { name = "KitchenServeButton" };
            _serveCtaBtn.AddToClassList("kitchen-cta-serve");
            actionsRow.Add(_cookCtaBtn);
            actionsRow.Add(_serveCtaBtn);
            rightCol.Add(actionsRow);

            var squadBox = new VisualElement();
            squadBox.AddToClassList("kitchen-squad-box");
            _squadSectionLbl = new Label(); _squadSectionLbl.AddToClassList("kitchen-section-title");
            _squadRowHost = new VisualElement(); _squadRowHost.AddToClassList("kitchen-squad-row");
            _unitBuffsLbl = new Label(); _unitBuffsLbl.AddToClassList("kitchen-unit-buffs-lbl");
            squadBox.Add(_squadSectionLbl);
            squadBox.Add(_squadRowHost);
            squadBox.Add(_unitBuffsLbl);
            rightCol.Add(squadBox);

            _recipesSplitHost.Add(leftCol);
            _recipesSplitHost.Add(rightCol);
            body.Add(_recipesSplitHost);

            // ---- Modo Despensa (Reabastecer Ingredientes) ----
            _pantryWrapHost = new VisualElement();
            _pantryWrapHost.AddToClassList("kitchen-pantry-wrap");
            _pantryWrapHost.style.display = DisplayStyle.None;

            var pantryHeader = new VisualElement();
            pantryHeader.AddToClassList("kitchen-col-header");
            _pantryHeaderTitleLbl = new Label(); _pantryHeaderTitleLbl.AddToClassList("kitchen-col-title");
            _pantryHeaderSubLbl = new Label(); _pantryHeaderSubLbl.AddToClassList("kitchen-col-count");
            pantryHeader.Add(_pantryHeaderTitleLbl);
            pantryHeader.Add(_pantryHeaderSubLbl);
            _pantryWrapHost.Add(pantryHeader);

            _pantryScroll = new ScrollView(ScrollViewMode.Vertical) { name = "KitchenPantryScroll" };
            _pantryScroll.AddToClassList("kitchen-pantry-scroll");
            _pantryWrapHost.Add(_pantryScroll);
            body.Add(_pantryWrapHost);

            _window.Add(body);
        }

        private Button MakeQtyButton(string label, Action onClick)
        {
            var b = new Button(onClick) { text = label };
            b.AddToClassList("kitchen-qty-btn");
            return b;
        }

        private void BuildFooter()
        {
            var feedbackBar = new VisualElement();
            feedbackBar.AddToClassList("kitchen-feedback-bar");
            _feedbackLbl = new Label();
            _feedbackLbl.AddToClassList("kitchen-feedback-txt");
            feedbackBar.Add(_feedbackLbl);
            _window.Add(feedbackBar);

            var footer = new VisualElement();
            footer.AddToClassList("kitchen-footer");

            var left = new VisualElement();
            left.AddToClassList("kitchen-footer-left");
            var escKey = new Label("ESC");
            escKey.AddToClassList("kitchen-keycap");
            _footerCloseLbl = new Label();
            _footerCloseLbl.AddToClassList("kitchen-footer-hint");
            left.Add(escKey);
            left.Add(_footerCloseLbl);

            _footerSigLbl = new Label();
            _footerSigLbl.AddToClassList("kitchen-footer-sig");

            footer.Add(left);
            footer.Add(_footerSigLbl);
            _window.Add(footer);
        }

        private void SwitchTab(KitchenTabMode tab)
        {
            _activeTab = tab;
            RefreshAll();
        }

        private void SetBatchQty(int qty, bool useMax)
        {
            _batchUseMax = useMax;
            _selectedBatchQty = Mathf.Max(1, qty);
            RefreshDetailAndActions();
        }

        private void EnsureValidSelections()
        {
            var all = KitchenCookingSystem.GetAllRecipes();
            if (string.IsNullOrEmpty(_selectedRecipeId) && all.Count > 0)
                _selectedRecipeId = all[0].Recipe.RecipeId;

            if (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0)
            {
                var found = _session.PlayerSquad.Find(u => u != null && u.IsAlive && u.UnitId == _selectedUnitId);
                if (found == null)
                {
                    var alive = _session.PlayerSquad.Find(u => u != null && u.IsAlive) ?? _session.PlayerSquad[0];
                    _selectedUnitId = alive?.UnitId;
                }
            }
        }

        private void RefreshAll()
        {
            if (!_built) return;
            EnsureValidSelections();

            var inv = _session?.Inventory;
            int armoryLevel = _session?.Upgrades != null ? _session.Upgrades.ArmoryLabLevel : 1;

            _kickerLbl.text = LocalizationCatalog.T(
                KitchenCookingSystem.GetLocationTitle(_location, english: false),
                KitchenCookingSystem.GetLocationTitle(_location, english: true));
            _titleLbl.text = LocalizationCatalog.T("COZINHA & CULINÁRIA CÓSMICA", "GALLEY & COSMIC CULINARY");
            _subtitleLbl.text = LocalizationCatalog.T(
                KitchenCookingSystem.GetLocationSubtitle(_location, english: false),
                KitchenCookingSystem.GetLocationSubtitle(_location, english: true));

            int gold = inv != null ? inv.Gold : 0;
            int mealsOwned = KitchenCookingSystem.CountTotalCookedMealsInInventory(inv);
            int usedSlots = inv != null ? inv.Stacks.Count : 0;
            int maxSlots = inv != null ? inv.MaxSlots : 0;

            _goldPillLbl.text = LocalizationCatalog.T($"◈ {gold:N0} Soberanos", $"◈ {gold:N0} Sovereigns");
            _mealsPillLbl.text = LocalizationCatalog.T($"Pratos na bolsa: {mealsOwned}", $"Meals in bag: {mealsOwned}");
            _slotsPillLbl.text = LocalizationCatalog.T($"Bolsa {usedSlots}/{maxSlots}", $"Bag {usedSlots}/{maxSlots}");

            var allRecipes = KitchenCookingSystem.GetAllRecipes();
            int buffCount = 0;
            int specialCount = 0;
            for (int i = 0; i < allRecipes.Count; i++)
            {
                if (allRecipes[i].Category == KitchenRecipeCategory.SpecialBanquet) specialCount++;
                else buffCount++;
            }

            _tabAllBtn.text = LocalizationCatalog.T($"TODOS ({allRecipes.Count})", $"ALL ({allRecipes.Count})");
            _tabBuffBtn.text = LocalizationCatalog.T($"BUFFS ({buffCount})", $"BUFFS ({buffCount})");
            _tabSpecialBtn.text = LocalizationCatalog.T($"ESPECIAIS ({specialCount})", $"SPECIALS ({specialCount})");
            _tabPantryBtn.text = LocalizationCatalog.T("DESPENSA (INGREDIENTES)", "PANTRY (INGREDIENTS)");

            _tabAllBtn.EnableInClassList("kitchen-tab-btn--active", _activeTab == KitchenTabMode.All);
            _tabBuffBtn.EnableInClassList("kitchen-tab-btn--active", _activeTab == KitchenTabMode.CombatBuff);
            _tabSpecialBtn.EnableInClassList("kitchen-tab-btn--active", _activeTab == KitchenTabMode.SpecialBanquet);
            _tabPantryBtn.EnableInClassList("kitchen-tab-btn--pantry-active", _activeTab == KitchenTabMode.Pantry);

            _onlyCookableBtn.style.display = _activeTab == KitchenTabMode.Pantry ? DisplayStyle.None : DisplayStyle.Flex;
            _onlyCookableBtn.text = _onlyCookable
                ? LocalizationCatalog.T("✓ Só Cozinháveis", "✓ Cookable Only")
                : LocalizationCatalog.T("Mostrar Só Cozinháveis", "Cookable Only");
            _onlyCookableBtn.EnableInClassList("kitchen-filter-toggle--on", _onlyCookable);

            bool inPantry = _activeTab == KitchenTabMode.Pantry;
            _recipesSplitHost.style.display = inPantry ? DisplayStyle.None : DisplayStyle.Flex;
            _pantryWrapHost.style.display = inPantry ? DisplayStyle.Flex : DisplayStyle.None;

            if (inPantry)
            {
                RebuildPantryList(inv);
            }
            else
            {
                RebuildRecipeList(inv, armoryLevel);
                RefreshDetailAndActions();
            }

            _footerCloseLbl.text = LocalizationCatalog.T("Fechar Cozinha", "Close Kitchen");
            _footerSigLbl.text = LocalizationCatalog.T(
                "SISTEMA UNIFICADO · NAVE-MÃE & BASE PLANETÁRIA",
                "UNIFIED SYSTEM · MOTHERSHIP & PLANETARY BASE");

            RefreshFeedbackBanner();
        }

        private void RebuildRecipeList(InventorySystem inv, int armoryLevel)
        {
            _recipeScroll.Clear();

            var cat = _activeTab == KitchenTabMode.CombatBuff
                ? KitchenRecipeCategory.CombatBuff
                : (_activeTab == KitchenTabMode.SpecialBanquet ? KitchenRecipeCategory.SpecialBanquet : KitchenRecipeCategory.All);

            var filtered = KitchenCookingSystem.GetFilteredRecipes(cat, inv, armoryLevel, _location, _onlyCookable);
            _leftColTitleLbl.text = LocalizationCatalog.T("CARDÁPIO DE RECEITAS", "RECIPE MENU");
            _leftColCountLbl.text = LocalizationCatalog.T($"{filtered.Count} prato(s)", $"{filtered.Count} dish(es)");

            if (filtered.Count == 0)
            {
                var empty = new Label(LocalizationCatalog.T(
                    "Nenhuma receita pronta com os ingredientes atuais. Abra a aba DESPENSA para reabastecer ou desative o filtro.",
                    "No cookable recipes with current ingredients. Open the PANTRY tab to restock or turn off the filter."));
                empty.style.color = new Color(0.62f, 0.74f, 0.88f, 1f);
                empty.style.fontSize = 12;
                empty.style.whiteSpace = WhiteSpace.Normal;
                empty.style.marginTop = 16;
                empty.style.marginLeft = 8;
                empty.style.marginRight = 8;
                _recipeScroll.Add(empty);
                return;
            }

            bool selectedInList = false;
            for (int i = 0; i < filtered.Count; i++)
            {
                if (string.Equals(filtered[i].Recipe.RecipeId, _selectedRecipeId, StringComparison.OrdinalIgnoreCase))
                {
                    selectedInList = true;
                    break;
                }
            }
            if (!selectedInList)
                _selectedRecipeId = filtered[0].Recipe.RecipeId;

            for (int i = 0; i < filtered.Count; i++)
            {
                var info = filtered[i];
                string recId = info.Recipe.RecipeId;
                bool isSelected = string.Equals(recId, _selectedRecipeId, StringComparison.OrdinalIgnoreCase);
                bool isSpecial = info.Category == KitchenRecipeCategory.SpecialBanquet;
                int maxCook = KitchenCookingSystem.GetMaxCookableQuantity(recId, inv, armoryLevel, _location);
                int owned = inv != null ? inv.GetCount(info.ResultDef.Id) : 0;

                var card = new Button(() =>
                {
                    _selectedRecipeId = recId;
                    _batchUseMax = false;
                    _selectedBatchQty = 1;
                    RefreshAll();
                }) { name = "KitchenRecipe_" + recId };
                card.AddToClassList("kitchen-recipe-card");
                if (isSpecial) card.AddToClassList("kitchen-recipe-card--special");
                if (isSelected) card.AddToClassList("kitchen-recipe-card--selected");

                var iconWrap = new VisualElement();
                iconWrap.AddToClassList("kitchen-card-icon-wrap");
                if (isSpecial) iconWrap.AddToClassList("kitchen-card-icon-wrap--special");
                iconWrap.pickingMode = PickingMode.Ignore;
                var iconImg = new Image { image = LoadIcon(info.ResultDef.GetThumbnailResourcePath()), scaleMode = ScaleMode.ScaleAndCrop };
                iconImg.AddToClassList("kitchen-card-icon");
                iconImg.pickingMode = PickingMode.Ignore;
                iconWrap.Add(iconImg);

                var infoCol = new VisualElement();
                infoCol.AddToClassList("kitchen-card-info");
                infoCol.pickingMode = PickingMode.Ignore;

                var roleLbl = new Label(LocalizationCatalog.T(info.RoleTagPt, info.RoleTagEn));
                roleLbl.AddToClassList("kitchen-card-role");
                roleLbl.pickingMode = PickingMode.Ignore;

                var nameLbl = new Label(LocalizationCatalog.TranslateText(info.ResultDef.Name));
                nameLbl.AddToClassList("kitchen-card-name");
                nameLbl.pickingMode = PickingMode.Ignore;

                var buffLbl = new Label(LocalizationCatalog.T(info.BuffSummaryPt, info.BuffSummaryEn));
                buffLbl.AddToClassList("kitchen-card-buff");
                buffLbl.pickingMode = PickingMode.Ignore;

                infoCol.Add(roleLbl);
                infoCol.Add(nameLbl);
                infoCol.Add(buffLbl);

                var rightCol = new VisualElement();
                rightCol.AddToClassList("kitchen-card-right");
                rightCol.pickingMode = PickingMode.Ignore;

                var statusBadge = new Label(maxCook > 0
                    ? LocalizationCatalog.T($"PRONTO (×{maxCook})", $"READY (×{maxCook})")
                    : LocalizationCatalog.T("FALTAM ITENS", "MISSING"));
                statusBadge.AddToClassList(maxCook > 0 ? "kitchen-badge-ready" : "kitchen-badge-missing");
                statusBadge.pickingMode = PickingMode.Ignore;

                var ownedLbl = new Label(LocalizationCatalog.T($"Na bolsa: {owned}", $"Owned: {owned}"));
                ownedLbl.AddToClassList("kitchen-owned-lbl");
                ownedLbl.pickingMode = PickingMode.Ignore;

                rightCol.Add(statusBadge);
                rightCol.Add(ownedLbl);

                card.Add(iconWrap);
                card.Add(infoCol);
                card.Add(rightCol);
                _recipeScroll.Add(card);
            }
        }

        private void RefreshDetailAndActions()
        {
            var inv = _session?.Inventory;
            int armoryLevel = _session?.Upgrades != null ? _session.Upgrades.ArmoryLabLevel : 1;
            var info = KitchenCookingSystem.GetRecipe(_selectedRecipeId) ??
                       (KitchenCookingSystem.GetAllRecipes().Count > 0 ? KitchenCookingSystem.GetAllRecipes()[0] : null);
            if (info == null) return;

            int maxCook = KitchenCookingSystem.GetMaxCookableQuantity(info.Recipe.RecipeId, inv, armoryLevel, _location);
            int effectiveBatch = _batchUseMax
                ? Mathf.Max(1, maxCook)
                : Mathf.Max(1, _selectedBatchQty);
            int ownedDish = inv != null ? inv.GetCount(info.ResultDef.Id) : 0;

            _dishArtImg.image = LoadIcon(info.ResultDef.GetThumbnailResourcePath());
            _dishRolePillLbl.text = LocalizationCatalog.T(info.RoleTagPt, info.RoleTagEn);
            _dishBagPillLbl.text = LocalizationCatalog.T($"Na bolsa: {ownedDish}x", $"In bag: {ownedDish}x");
            _dishTitleLbl.text = LocalizationCatalog.TranslateText(info.ResultDef.Name);
            _dishDescLbl.text = LocalizationCatalog.TranslateText(info.ResultDef.Description ?? "");
            _dishBuffsLbl.text = "✦ " + LocalizationCatalog.T(info.BuffSummaryPt, info.BuffSummaryEn);

            // Ingredientes necessários para o lote selecionado
            _ingSectionLbl.text = LocalizationCatalog.T(
                $"INGREDIENTES NECESSÁRIOS (LOTE ×{effectiveBatch})",
                $"REQUIRED INGREDIENTS (BATCH ×{effectiveBatch})");

            _ingListHost.Clear();
            bool allIngredientsReady = true;
            if (info.Recipe.Ingredients != null)
            {
                for (int i = 0; i < info.Recipe.Ingredients.Count; i++)
                {
                    var ing = info.Recipe.Ingredients[i];
                    if (ing == null) continue;
                    var itemDef = ItemCatalog.Get(ing.ItemId);
                    int need = ing.Quantity * effectiveBatch;
                    int have = inv != null ? inv.GetCount(ing.ItemId) : 0;
                    bool enough = have >= need;
                    if (!enough) allIngredientsReady = false;

                    var row = new VisualElement();
                    row.AddToClassList("kitchen-ing-row");
                    row.AddToClassList(enough ? "kitchen-ing-row--ok" : "kitchen-ing-row--short");

                    var left = new VisualElement();
                    left.AddToClassList("kitchen-ing-left");
                    var icon = new Image { image = LoadIcon(KitchenCookingSystem.GetIngredientThumbnailPath(ing.ItemId)), scaleMode = ScaleMode.ScaleAndCrop };
                    icon.AddToClassList("kitchen-ing-icon");
                    var nm = new Label(LocalizationCatalog.TranslateText(itemDef?.Name ?? ing.ItemId));
                    nm.AddToClassList("kitchen-ing-name");
                    left.Add(icon);
                    left.Add(nm);

                    var right = new VisualElement();
                    right.AddToClassList("kitchen-ing-right");
                    var qtyLbl = new Label($"{have} / {need}");
                    qtyLbl.AddToClassList(enough ? "kitchen-ing-qty-ok" : "kitchen-ing-qty-short");
                    right.Add(qtyLbl);

                    var offer = KitchenCookingSystem.GetPantryOffer(ing.ItemId);
                    if (!enough && offer != null)
                    {
                        int missing = Mathf.Max(1, need - have);
                        int buyCost = offer.UnitPriceSovereigns * missing;
                        string capturedId = ing.ItemId;
                        var buyBtn = new Button(() => OnQuickBuyIngredient(capturedId, missing))
                        {
                            text = LocalizationCatalog.T($"+{missing} ({buyCost:N0} Sob.)", $"+{missing} ({buyCost:N0} Sov.)")
                        };
                        buyBtn.AddToClassList("kitchen-quick-buy-btn");
                        right.Add(buyBtn);
                    }

                    row.Add(left);
                    row.Add(right);
                    _ingListHost.Add(row);
                }
            }

            // Botões de lote
            _qtyLabel.text = LocalizationCatalog.T("PORÇÕES:", "BATCH:");
            _qtyMaxBtn.text = maxCook > 0
                ? LocalizationCatalog.T($"MÁX ({maxCook})", $"MAX ({maxCook})")
                : LocalizationCatalog.T("MÁX", "MAX");
            _qty1Btn.EnableInClassList("kitchen-qty-btn--active", !_batchUseMax && _selectedBatchQty == 1);
            _qty3Btn.EnableInClassList("kitchen-qty-btn--active", !_batchUseMax && _selectedBatchQty == 3);
            _qty5Btn.EnableInClassList("kitchen-qty-btn--active", !_batchUseMax && _selectedBatchQty == 5);
            _qtyMaxBtn.EnableInClassList("kitchen-qty-btn--active", _batchUseMax);

            // CTA Cozinhar
            bool canCookBatch = allIngredientsReady && maxCook >= effectiveBatch && _session != null;
            _cookCtaBtn.text = canCookBatch
                ? LocalizationCatalog.T($"COZINHAR ×{effectiveBatch}", $"COOK ×{effectiveBatch}")
                : LocalizationCatalog.T("INGREDIENTES INSUFICIENTES", "MISSING INGREDIENTS");
            _cookCtaBtn.EnableInClassList("kitchen-cta-primary--disabled", !canCookBatch);

            // CTA Servir ao Herói (da bolsa se já tiver pronto, ou cozinha 1x e serve!)
            var targetUnit = ResolveSelectedUnit();
            string unitShort = targetUnit != null ? targetUnit.Name : LocalizationCatalog.T("Herói", "Hero");
            bool hasConflict = targetUnit != null && KitchenCookingSystem.HasConflictingActiveFoodBuff(targetUnit, info.ResultDef, out _);
            bool canServeFromBag = ownedDish > 0 && targetUnit != null && targetUnit.IsAlive && !hasConflict;
            bool canCookAndServe = maxCook >= 1 && targetUnit != null && targetUnit.IsAlive && !hasConflict;

            if (hasConflict)
            {
                _serveCtaBtn.text = LocalizationCatalog.T($"BUFF ATIVO EM {unitShort.ToUpperInvariant()}", $"BUFF ACTIVE ON {unitShort.ToUpperInvariant()}");
                _serveCtaBtn.EnableInClassList("kitchen-cta-serve--disabled", true);
            }
            else if (canServeFromBag)
            {
                _serveCtaBtn.text = LocalizationCatalog.T($"SERVIR DA BOLSA → {unitShort}", $"SERVE FROM BAG → {unitShort}");
                _serveCtaBtn.EnableInClassList("kitchen-cta-serve--disabled", false);
            }
            else if (canCookAndServe)
            {
                _serveCtaBtn.text = LocalizationCatalog.T($"COZINHAR E SERVIR → {unitShort}", $"COOK & SERVE → {unitShort}");
                _serveCtaBtn.EnableInClassList("kitchen-cta-serve--disabled", false);
            }
            else
            {
                _serveCtaBtn.text = LocalizationCatalog.T($"SERVIR → {unitShort}", $"SERVE → {unitShort}");
                _serveCtaBtn.EnableInClassList("kitchen-cta-serve--disabled", true);
            }

            RebuildSquadStrip(targetUnit);
        }

        private void RebuildSquadStrip(CombatUnitState selectedUnit)
        {
            _squadSectionLbl.text = LocalizationCatalog.T(
                "SERVIR PARA O ESQUADRÃO (BUFFS DE COMIDA ATIVOS)",
                "SERVE TO SQUAD (ACTIVE FOOD BUFFS)");
            _squadRowHost.Clear();

            if (_session?.PlayerSquad == null || _session.PlayerSquad.Count == 0)
            {
                _unitBuffsLbl.text = LocalizationCatalog.T("Nenhum membro no esquadrão.", "No squad members.");
                return;
            }

            for (int i = 0; i < _session.PlayerSquad.Count; i++)
            {
                var u = _session.PlayerSquad[i];
                if (u == null) continue;
                string uid = u.UnitId;
                bool isSel = selectedUnit != null && u.UnitId == selectedUnit.UnitId;
                int buffCount = u.ActiveFoodBuffs != null ? u.ActiveFoodBuffs.Count : 0;
                string label = buffCount > 0
                    ? $"{u.Name} · HP {u.CurrentHp}/{u.MaxHp} · ★{buffCount}"
                    : $"{u.Name} · HP {u.CurrentHp}/{u.MaxHp}";

                var pill = new Button(() =>
                {
                    _selectedUnitId = uid;
                    RefreshDetailAndActions();
                }) { text = label };
                pill.AddToClassList("kitchen-unit-pill");
                if (isSel) pill.AddToClassList("kitchen-unit-pill--selected");
                _squadRowHost.Add(pill);
            }

            if (selectedUnit?.ActiveFoodBuffs != null && selectedUnit.ActiveFoodBuffs.Count > 0)
            {
                var sb = new StringBuilder();
                sb.Append(LocalizationCatalog.T($"Buffs ativos em {selectedUnit.Name}: ", $"Active buffs on {selectedUnit.Name}: "));
                for (int i = 0; i < selectedUnit.ActiveFoodBuffs.Count; i++)
                {
                    var b = selectedUnit.ActiveFoodBuffs[i];
                    if (b == null) continue;
                    if (i > 0) sb.Append("  |  ");
                    sb.Append($"★ {LocalizationCatalog.TranslateText(b.Name)} ({b.RemainingCombats}c)");
                }
                _unitBuffsLbl.text = sb.ToString();
            }
            else
            {
                string nm = selectedUnit != null ? selectedUnit.Name : LocalizationCatalog.T("Herói", "Hero");
                _unitBuffsLbl.text = LocalizationCatalog.T(
                    $"{nm}: nenhum buff de alimento ativo. Cozinhe e sirva pratos para ganhar bônus de atributos nos combates!",
                    $"{nm}: no active food buffs. Cook and serve dishes to gain combat stat bonuses!");
            }
        }

        private void RebuildPantryList(InventorySystem inv)
        {
            _pantryHeaderTitleLbl.text = LocalizationCatalog.T(
                "DESPENSA DE SUPRIMENTOS — INGREDIENTES FRESCOS",
                "SUPPLY PANTRY — FRESH INGREDIENTS");
            _pantryHeaderSubLbl.text = LocalizationCatalog.T(
                "Compre ingredientes com Soberanos ou colha grátis na Base Planetária",
                "Buy ingredients with Sovereigns or harvest free at your Planetary Base");

            _pantryScroll.Clear();
            var offers = KitchenCookingSystem.GetPantryOffers();
            for (int i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                string itemId = offer.ItemId;
                int stock = inv != null ? inv.GetCount(itemId) : 0;
                int cost1 = offer.UnitPriceSovereigns;
                int cost5 = offer.UnitPriceSovereigns * 5;

                var row = new VisualElement();
                row.AddToClassList("kitchen-pantry-row");

                var left = new VisualElement();
                left.AddToClassList("kitchen-pantry-left");
                var icon = new Image { image = LoadIcon(offer.ThumbnailPath), scaleMode = ScaleMode.ScaleAndCrop };
                icon.AddToClassList("kitchen-pantry-icon");

                var meta = new VisualElement();
                meta.AddToClassList("kitchen-pantry-meta");
                var nameLbl = new Label(LocalizationCatalog.TranslateText(offer.Name));
                nameLbl.AddToClassList("kitchen-pantry-name");
                var hintLbl = new Label(LocalizationCatalog.T(offer.SourceHintPt, offer.SourceHintEn));
                hintLbl.AddToClassList("kitchen-pantry-hint");
                meta.Add(nameLbl);
                meta.Add(hintLbl);
                left.Add(icon);
                left.Add(meta);

                var actions = new VisualElement();
                actions.AddToClassList("kitchen-pantry-actions");
                var stockLbl = new Label(LocalizationCatalog.T($"Na bolsa: {stock}", $"Owned: {stock}"));
                stockLbl.AddToClassList("kitchen-pantry-stock");

                var buy1 = new Button(() => OnQuickBuyIngredient(itemId, 1))
                {
                    text = LocalizationCatalog.T($"+1 ({cost1:N0} Sob.)", $"+1 ({cost1:N0} Sov.)")
                };
                buy1.AddToClassList("kitchen-pantry-buy");

                var buy5 = new Button(() => OnQuickBuyIngredient(itemId, 5))
                {
                    text = LocalizationCatalog.T($"+5 ({cost5:N0} Sob.)", $"+5 ({cost5:N0} Sov.)")
                };
                buy5.AddToClassList("kitchen-pantry-buy");

                actions.Add(stockLbl);
                actions.Add(buy1);
                actions.Add(buy5);

                row.Add(left);
                row.Add(actions);
                _pantryScroll.Add(row);
            }
        }

        private void OnCookClicked()
        {
            if (_session == null || string.IsNullOrEmpty(_selectedRecipeId)) return;
            int armoryLevel = _session.Upgrades != null ? _session.Upgrades.ArmoryLabLevel : 1;
            int maxCook = KitchenCookingSystem.GetMaxCookableQuantity(_selectedRecipeId, _session.Inventory, armoryLevel, _location);
            int qty = _batchUseMax ? Mathf.Max(1, maxCook) : Mathf.Max(1, _selectedBatchQty);

            var res = _session.CookKitchenRecipe(_selectedRecipeId, qty, _location);
            SetFeedback(res.Message, isError: !res.Ok);
            if (res.Ok)
            {
                SfxBus.RaisePickup();
                _onStatusToast?.Invoke(res.Message);
            }
            RefreshAll();
        }

        private void OnServeClicked()
        {
            if (_session == null || string.IsNullOrEmpty(_selectedRecipeId)) return;
            var info = KitchenCookingSystem.GetRecipe(_selectedRecipeId);
            var unit = ResolveSelectedUnit();
            if (info == null || unit == null) return;

            int owned = _session.Inventory != null ? _session.Inventory.GetCount(info.ResultDef.Id) : 0;
            ActionResult res = owned > 0
                ? _session.EatFoodBuff(unit.UnitId, info.ResultDef.Id)
                : _session.CookAndServeKitchenRecipe(_selectedRecipeId, unit.UnitId, _location);

            SetFeedback(res.Message, isError: !res.Ok);
            if (res.Ok)
            {
                SfxBus.RaisePickup();
                _onStatusToast?.Invoke(res.Message);
            }
            RefreshAll();
        }

        private void OnQuickBuyIngredient(string itemId, int quantity)
        {
            if (_session == null) return;
            var res = _session.BuyKitchenIngredient(itemId, quantity);
            SetFeedback(res.Message, isError: !res.Ok);
            if (res.Ok) SfxBus.RaisePickup();
            RefreshAll();
        }

        private CombatUnitState ResolveSelectedUnit()
        {
            if (_session?.PlayerSquad == null || _session.PlayerSquad.Count == 0) return null;
            return _session.PlayerSquad.Find(u => u != null && u.UnitId == _selectedUnitId)
                   ?? _session.PlayerSquad.Find(u => u != null && u.IsAlive)
                   ?? _session.PlayerSquad[0];
        }

        private void SetFeedback(string message, bool isError)
        {
            _feedbackMessage = message ?? "";
            _feedbackIsError = isError;
            RefreshFeedbackBanner();
        }

        private void RefreshFeedbackBanner()
        {
            if (_feedbackLbl == null) return;
            _feedbackLbl.text = string.IsNullOrEmpty(_feedbackMessage)
                ? ""
                : (_feedbackIsError ? "⚠ " + _feedbackMessage : "✓ " + _feedbackMessage);
            _feedbackLbl.EnableInClassList("kitchen-feedback-txt--ok", !_feedbackIsError && !string.IsNullOrEmpty(_feedbackMessage));
            _feedbackLbl.EnableInClassList("kitchen-feedback-txt--err", _feedbackIsError);
        }

        private static Texture2D LoadIcon(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (IconCache.TryGetValue(resourcePath, out var cached))
                return cached;

            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null)
            {
                var sp = Resources.Load<Sprite>(resourcePath);
                if (sp != null) tex = sp.texture;
            }
            IconCache[resourcePath] = tex;
            return tex;
        }
    }
}
