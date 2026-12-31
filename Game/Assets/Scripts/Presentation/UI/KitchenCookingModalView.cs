using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal Cyberpunk Futurístico Neon AAA (Full Screen 100% × 100%) do Sistema Unificado de Cozinha (UI Toolkit + KitchenCookingModal.uss).
    /// Compartilhado de forma 100% idêntica entre:
    /// - Nave-Mãe (Deck 3 · Cozinha da Tripulação) via <see cref="KitchenLocation.MotherShipGalley"/>
    /// - Base Planetária (Terra Nova · Cozinha da Base) via <see cref="KitchenLocation.PlanetaryBase"/>
    ///
    /// Recursos AAA:
    /// - UIDocument dedicado em tela cheia real (sortingOrder 9955, acima de todo HUD/rádio, sincronizado dinamicamente com o viewport).
    /// - Vitrines gastronômicas ampliadas (264px hero com selo de grau, 142px cardápio, 104px ingredientes, 152px despensa, 180px modal de resultado).
    /// - Tipografia hierárquica limpa, pluralização natural, chips estruturados (Buff · Cura/Duração · Fome &amp; Sede) e esquadrão sem sobreposição.
    /// - Efeitos Painter2D animados nas ações e modais personalizados para Sucesso, GRANDE SUCESSO (alimento Nível Superior ★) e Falha.
    /// </summary>
    public sealed class KitchenCookingModalView : MonoBehaviour
    {
        public const int ModalSortingOrder = 9955;
        private const string ModalOwnerKey = "KitchenCookingModalView";

        public const string StyleSheetResourcePath = "UI/KitchenCookingModal";
        public const string BgGalleyArtPath = "Textures/UI/Kitchen/kitchen_bg_cosmic_galley";
        public const string ResultSuccessArtPath = "Textures/UI/Kitchen/kitchen_modal_success";
        public const string ResultGreatSuccessArtPath = "Textures/UI/Kitchen/kitchen_modal_great_success";
        public const string ResultFailArtPath = "Textures/UI/Kitchen/kitchen_modal_fail";
        public const string ResultCulinaryAuraArtPath = "Textures/UI/Kitchen/vfx_kitchen_aura_culinary";
        public const string HeaderClocheIconPath = "Textures/UI/Kitchen/icon_kitchen_cloche";
        public const string CloseIconPath = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_close";

        private const float ResultEntryBurstDuration = 1.25f;
        private const int ResultBurstStreakCount = 22;
        private const int ResultOrbEmberCount = 38;
        private const int ResultStarFlareCount = 16;

        private enum ResultParticleKind
        {
            BurstStreak = 0,
            OrbEmber = 1,
            StarFlare = 2
        }

        private sealed class ResultParticleNode
        {
            public ResultParticleKind Kind;
            public VisualElement El;
            public float BaseAngle;
            public float StartRx;
            public float StartRy;
            public float Travel;
            public float RiseSpeed;
            public float DriftAmp;
            public float DriftFreq;
            public float PhaseOffset;
            public float CycleSpeed;
            public float SpinSpeed;
            public float BaseAlpha;
            public int ColorSlot; // 0 = verdinho esmeralda, 1 = laranja fogo, 2 = vermelho degradê, 3 = ouro-creme
        }

        private enum KitchenTabMode
        {
            All = 0,
            CombatBuff = 1,
            Beverage = 2,
            SpecialBanquet = 3,
            Pantry = 4
        }

        private static readonly Dictionary<string, Texture2D> IconCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDocument;
        private PanelSettings _standalonePanelSettings;
        private VisualElement _standaloneRoot;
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
        private Label _goldKickerLbl;
        private Label _goldPillLbl;
        private Label _mealsKickerLbl;
        private Label _mealsPillLbl;
        private VisualElement _mealsPlaque;
        private Label _slotsKickerLbl;
        private Label _slotsPillLbl;
        private VisualElement _slotsPlaque;
        private VisualElement _slotsFillBar;
        private Button _closeBtn;

        private Button _tabAllBtn;
        private Button _tabBuffBtn;
        private Button _tabBeverageBtn;
        private Button _tabSpecialBtn;
        private Button _tabPantryBtn;
        private Button _onlyCookableBtn;

        private VisualElement _recipesSplitHost;
        private VisualElement _pantryWrapHost;
        private Label _leftColTitleLbl;
        private Label _leftColCountLbl;
        private ScrollView _recipeScroll;
        private ScrollView _detailScroll;
        private VisualElement _detailEmptyState;
        private Label _detailEmptyTitleLbl;
        private Label _detailEmptyBodyLbl;
        private Button _detailEmptyResetBtn;
        private Button _detailEmptyPantryBtn;
        private bool _hasFilteredRecipes = true;
        private readonly List<int> _lastSquadBuffCounts = new List<int>(8);
        private int _lastServeStateSignature = int.MinValue;

        private const string KitchenDish3DOwnerKey = "KitchenDishShowcase";
        private VisualElement _dishArtFrame;
        private Image _dishArtImg;
        private VisualElement _dish3DHost;
        private Label _dishArtTierRibbonLbl;
        private VisualElement _dishArtVfxLayer;
        private Label _dishRolePillLbl;
        private Label _dishBagPillLbl;
        private Label _dishSuperiorBagPillLbl;
        private Label _dishTitleLbl;
        private Label _dishDescLbl;
        private Label _dishCombatChipLbl;
        private Label _dishVitalChipLbl;
        private Label _dishNutritionChipLbl;

        private Label _oddSuccessLbl;
        private Label _oddGreatLbl;
        private Label _oddFailLbl;
        private Label _superiorPreviewLbl;

        private Label _ingSectionLbl;
        private VisualElement _ingListHost;

        private Label _qtyLabel;
        private Button _qty1Btn;
        private Button _qty3Btn;
        private Button _qty5Btn;
        private Button _qtyMaxBtn;
        private VisualElement _cookCtaAuraLayer;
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

        // Modal personalizado de Resultado (Sucesso / Grande Sucesso ★ / Falha)
        // Novo VFX AAA: nebulosa volumétrica Verdinho + Laranja + Degradê Vermelho + 76 partículas GPU
        private VisualElement _resultOverlay;
        private VisualElement _resultBackdropVfx;
        private VisualElement _resultNebulaPrimary;
        private VisualElement _resultNebulaSecondary;
        private VisualElement _resultParticleField;
        private readonly List<ResultParticleNode> _resultParticles = new List<ResultParticleNode>(ResultBurstStreakCount + ResultOrbEmberCount + ResultStarFlareCount);
        private VisualElement _resultCard;
        private VisualElement _resultCardVfx;
        private float _resultModalStartTime;
        private KitchenCookOutcome _resultModalOutcome = KitchenCookOutcome.None;

        // Animação VFX contínua (zero CPU quando fechado)
        private IVisualElementScheduledItem _vfxSchedule;
        private bool _canCookCurrentBatch;
        private bool _isCurrentRecipeSpecial;
        private float _actionBurstStartTime = -10f;
        private int _actionBurstOutcomeCode;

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
        public event Action OnDishCooked;
        public bool IsResultModalOpen => _resultOverlay != null && _resultOverlay.parent != null;
        public bool HasResultParticleBackdropBuilt => _resultNebulaPrimary != null && _resultParticles.Count >= 70;
        public int ResultParticleCount => _resultParticles.Count;
        public KitchenCookOutcome LastResultOutcome => _resultModalOutcome;
        public KitchenLocation CurrentLocation => _location;
        public VisualElement RootBackdrop => _backdrop;
        public int CurrentSortingOrder => _standalonePanelSettings != null ? Mathf.RoundToInt(_standalonePanelSettings.sortingOrder) : ModalSortingOrder;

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

            CloseResultModal();

            if (_activeTab == KitchenTabMode.Pantry && string.IsNullOrEmpty(_selectedRecipeId))
                _activeTab = KitchenTabMode.All;

            EnsureValidSelections();
            _feedbackMessage = LocalizationCatalog.T(
                "Selecione uma receita para preparar pratos de buff — um Grande Sucesso cria alimentos de Nível Superior ★!",
                "Select a recipe to craft buff dishes — a Great Success produces Superior-tier ★ masterpieces!");
            _feedbackIsError = false;

            RefreshAll();
            SyncViewportSizeNow();
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);
            UIInputBlocker.SetModalOpen(ModalOwnerKey, true);
            SfxBus.RaisePanel("kitchen", true);
            StartVfxLoop();

            if (_shell != null)
            {
                if (Application.isPlaying)
                {
                    _shell.AddToClassList("kitchen-shell--entering");
                    _shell.schedule.Execute(() =>
                    {
                        SyncViewportSizeNow();
                        _shell?.RemoveFromClassList("kitchen-shell--entering");
                    }).ExecuteLater(16);
                }
                else
                {
                    _shell.RemoveFromClassList("kitchen-shell--entering");
                }
            }
        }

        public void Hide()
        {
            CloseResultModal();
            StopVfxLoop();
            Item3DInspectionStage.ReleaseOwnerIfExists(KitchenDish3DOwnerKey);
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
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
            if (Item3DFullInspectorModal.IsAnyOpen)
            {
                Item3DFullInspectorModal.Instance.Close();
                return;
            }
            if (IsResultModalOpen)
            {
                CloseResultModal();
                return;
            }
            Hide();
            _onClose?.Invoke();
        }

        public void CloseResultModal()
        {
            if (_resultOverlay != null)
            {
                _resultOverlay.RemoveFromHierarchy();
                _resultOverlay = null;
            }
            _resultBackdropVfx = null;
            _resultNebulaPrimary = null;
            _resultNebulaSecondary = null;
            _resultParticleField = null;
            _resultParticles.Clear();
            _resultCard = null;
            _resultCardVfx = null;
        }

        private void LateUpdate()
        {
            if (IsOpen)
                SyncViewportSizeNow();
        }

        private void OnDestroy()
        {
            StopVfxLoop();
            CloseResultModal();
            Item3DInspectionStage.ReleaseOwnerIfExists(KitchenDish3DOwnerKey);
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }
            if (_standaloneRoot != null)
                UIInputBlocker.UnregisterPanelRoot(_standaloneRoot);
            _standaloneRoot = null;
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

        private void StartVfxLoop()
        {
            if (!Application.isPlaying || _backdrop == null) return;
            if (_vfxSchedule == null)
            {
                _vfxSchedule = _backdrop.schedule.Execute(TickKitchenVfx).Every(16);
            }
            else
            {
                _vfxSchedule.Resume();
            }
        }

        private void StopVfxLoop()
        {
            _vfxSchedule?.Pause();
        }

        private float _lastBuffTimerRefreshTime;

        private void TickKitchenVfx()
        {
            if (!IsOpen) return;

            float now = Time.unscaledTime;
            if (now - _lastBuffTimerRefreshTime >= 0.5f)
            {
                _lastBuffTimerRefreshTime = now;
                var selectedUnit = ResolveSelectedUnit();
                if (_unitBuffsLbl != null)
                    UpdateSelectedUnitBuffsLabel(selectedUnit);

                if (_activeTab != KitchenTabMode.Pantry && _hasFilteredRecipes && HasLiveSquadBuffStateChanged(selectedUnit))
                {
                    RebuildSquadStrip(selectedUnit);
                    var activeInfo = KitchenCookingSystem.GetRecipe(_selectedRecipeId);
                    if (activeInfo != null && activeInfo.ResultDef != null)
                    {
                        var invNow = _session?.Inventory;
                        int armLv = _session?.Upgrades != null ? _session.Upgrades.ArmoryLabLevel : 1;
                        KitchenCookingSystem.GetOwnedCountsForRecipe(activeInfo.Recipe.RecipeId, invNow, out int ownNorm, out int ownSup);
                        int maxCookNow = KitchenCookingSystem.GetMaxCookableQuantity(activeInfo.Recipe.RecipeId, invNow, armLv, _location);
                        UpdateServeCtaState(activeInfo, ownNorm, ownSup, maxCookNow, selectedUnit);
                    }
                }
            }

            if (_canCookCurrentBatch && _cookCtaAuraLayer != null && _activeTab != KitchenTabMode.Pantry)
                _cookCtaAuraLayer.MarkDirtyRepaint();

            float burstElapsed = now - _actionBurstStartTime;
            if (_dishArtVfxLayer != null && burstElapsed >= 0f && burstElapsed <= 1.25f)
            {
                _dishArtVfxLayer.MarkDirtyRepaint();
                if (_dishArtFrame != null)
                {
                    float t = Mathf.Clamp01(burstElapsed / 0.72f);
                    if (_actionBurstOutcomeCode == 1)
                    {
                        float dx = NextGenUpgradeCssVfx.EvaluateErrorShakeX(t);
                        float sc = NextGenUpgradeCssVfx.EvaluateElasticPopScale(t, isSuccess: false);
                        _dishArtFrame.style.translate = new Translate(dx, 0f, 0f);
                        _dishArtFrame.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    }
                    else
                    {
                        float sc = NextGenUpgradeCssVfx.EvaluateElasticPopScale(t, isSuccess: true);
                        _dishArtFrame.style.translate = new Translate(0f, 0f, 0f);
                        _dishArtFrame.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    }
                }
            }
            else if (_dishArtFrame != null && burstElapsed > 1.25f && burstElapsed < 1.5f)
            {
                _dishArtFrame.style.translate = new Translate(0f, 0f, 0f);
                _dishArtFrame.style.scale = new Scale(Vector3.one);
                _dishArtVfxLayer?.MarkDirtyRepaint();
            }

            if (IsResultModalOpen)
            {
                float modalElapsed = Mathf.Max(0f, now - _resultModalStartTime);
                if (_resultCard != null)
                {
                    NextGenUpgradeCssVfx.EvaluateCosmicModalEntrance(modalElapsed, out float sc, out float offY, out float op);
                    float shakeX = _resultModalOutcome == KitchenCookOutcome.Failure && modalElapsed < 0.65f
                        ? NextGenUpgradeCssVfx.EvaluateErrorShakeX(modalElapsed / 0.65f)
                        : 0f;
                    _resultCard.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    _resultCard.style.translate = new Translate(shakeX, offY, 0f);
                    _resultCard.style.opacity = op;
                }
                UpdateResultBackdropParticles(modalElapsed);
                _resultCardVfx?.MarkDirtyRepaint();
            }
        }

        private void TriggerActionBurst(int outcomeCode)
        {
            _actionBurstOutcomeCode = outcomeCode;
            _actionBurstStartTime = Application.isPlaying ? Time.unscaledTime : -10f;
            _dishArtVfxLayer?.MarkDirtyRepaint();
        }

        private void SyncViewportSizeNow()
        {
            var vt = _standaloneRoot?.panel?.visualTree ?? _backdrop?.panel?.visualTree;
            if (vt == null) return;
            float w = vt.layout.width;
            float h = vt.layout.height;
            if (w <= 10f || h <= 10f) return;

            if (_standaloneRoot != null &&
                (Mathf.Abs(_standaloneRoot.layout.width - w) > 1f || Mathf.Abs(_standaloneRoot.layout.height - h) > 1f))
            {
                _standaloneRoot.style.minWidth = w;
                _standaloneRoot.style.minHeight = h;
                _standaloneRoot.style.width = w;
                _standaloneRoot.style.height = h;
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
            var f = PartyUiKit.BodyFont;
            if (f != null)
                el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
        }

        private VisualElement ResolveHostRoot()
        {
            // Usa sempre um UIDocument dedicado em tela cheia (sortingOrder = 9955), idêntico ao KoorDwarfShopPanel
            // e SaveSlotsModalPanel: garante 100% × 100% sobre todos os HUDs/rádio/balões sem jamais ser reduzido por
            // regras globais ou ficar atrás de barras de vida/mana.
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
                _standalonePanelSettings.sortingOrder = ModalSortingOrder;
                _standaloneDocument.panelSettings = _standalonePanelSettings;
                _standaloneDocGo.SetActive(true);
            }

            _standaloneRoot = _standaloneDocument != null ? _standaloneDocument.rootVisualElement : null;
            if (_standaloneRoot != null)
            {
                _standaloneRoot.pickingMode = PickingMode.Ignore;
                _standaloneRoot.style.position = Position.Relative;
                _standaloneRoot.style.flexGrow = 1;
                _standaloneRoot.style.flexShrink = 0;
                _standaloneRoot.style.width = Length.Percent(100);
                _standaloneRoot.style.height = Length.Percent(100);
                _standaloneRoot.RegisterCallback<AttachToPanelEvent>(evt =>
                {
                    if (evt.destinationPanel?.visualTree != null)
                    {
                        var vt = evt.destinationPanel.visualTree;
                        vt.RegisterCallback<GeometryChangedEvent>(_ => SyncViewportSizeNow());
                        SyncViewportSizeNow();
                    }
                });
                UIInputBlocker.RegisterPanelRoot(_standaloneRoot);
                return _standaloneRoot;
            }

            if (_uiTheme == null)
                _uiTheme = GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>();
            if (_uiTheme != null)
            {
                _uiTheme.EnsureInitialized();
                if (_uiTheme.Root != null)
                    return _uiTheme.Root;
            }

            return null;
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
            _backdrop.style.position = Position.Absolute;
            _backdrop.style.left = 0;
            _backdrop.style.top = 0;
            _backdrop.style.right = 0;
            _backdrop.style.bottom = 0;
            _backdrop.style.width = Length.Percent(100);
            _backdrop.style.height = Length.Percent(100);
            _backdrop.style.display = DisplayStyle.None;
            if (_sheet != null) _backdrop.styleSheets.Add(_sheet);
            ApplyBodyFont(_backdrop);

            _backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _backdrop)
                    RequestClose();
            });

            _shell = new VisualElement { name = "KitchenShell" };
            _shell.AddToClassList("kitchen-shell");
            _shell.style.width = Length.Percent(100);
            _shell.style.height = Length.Percent(100);
            _shell.style.maxWidth = StyleKeyword.None;
            _shell.style.maxHeight = StyleKeyword.None;
            _shell.pickingMode = PickingMode.Position;

            _window = new VisualElement { name = "KitchenWindow" };
            _window.AddToClassList("kitchen-window");
            _window.style.width = Length.Percent(100);
            _window.style.height = Length.Percent(100);
            _window.pickingMode = PickingMode.Position;

            // Arte AAA de fundo espacial culinário + véu escuro de contraste
            var bgTex = LoadIcon(BgGalleyArtPath);
            if (bgTex != null)
            {
                var bgArt = new VisualElement { name = "KitchenBgArt", pickingMode = PickingMode.Ignore };
                bgArt.AddToClassList("kitchen-bg-art");
                bgArt.style.backgroundImage = new StyleBackground(bgTex);
                bgArt.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                bgArt.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                bgArt.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
                _window.Add(bgArt);

                var bgScrim = new VisualElement { pickingMode = PickingMode.Ignore };
                bgScrim.AddToClassList("kitchen-bg-scrim");
                _window.Add(bgScrim);
            }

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
            SyncViewportSizeNow();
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

            var emblem = new VisualElement { pickingMode = PickingMode.Ignore };
            emblem.AddToClassList("kitchen-emblem");
            emblem.Add(CosmicUi.CosmicOurosIcon(54f, "kitchen_ouros_emblem"));
            left.Add(emblem);

            var clocheTex = LoadIcon(HeaderClocheIconPath);
            if (clocheTex != null)
            {
                var clocheImg = new Image
                {
                    name = "KitchenClocheBadge",
                    image = clocheTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                clocheImg.AddToClassList("kitchen-cloche-badge");
                clocheImg.style.width = 46f;
                clocheImg.style.height = 46f;
                clocheImg.style.marginRight = 12f;
                clocheImg.style.flexShrink = 0f;
                left.Add(clocheImg);
            }

            var titleStack = new VisualElement();
            titleStack.AddToClassList("kitchen-title-stack");
            _kickerLbl = new Label(); _kickerLbl.AddToClassList("kitchen-kicker");
            _titleLbl = new Label(); _titleLbl.AddToClassList("kitchen-title");
            ApplyTitleFont(_titleLbl);
            _subtitleLbl = new Label(); _subtitleLbl.AddToClassList("kitchen-subtitle");
            titleStack.Add(_kickerLbl);
            titleStack.Add(_titleLbl);
            titleStack.Add(_subtitleLbl);
            left.Add(titleStack);

            var right = new VisualElement { name = "KitchenHeaderTelemetry" };
            right.AddToClassList("kitchen-header-right");

            // 1. Placa Oficial de Soberanos com a imagem estática da moeda 3D SOB (sem ◈ nem oval 999px)
            var goldPlaque = new VisualElement { name = "KitchenGoldPlaque" };
            goldPlaque.AddToClassList("kitchen-stat-plaque");
            goldPlaque.AddToClassList("kitchen-stat-plaque--gold");

            var coinWell = new VisualElement { name = "KitchenSobCoinWell", pickingMode = PickingMode.Ignore };
            coinWell.AddToClassList("kitchen-coin-well");
            coinWell.Add(CosmicUi.SovereignCoin3DIcon(34f, "KitchenSobCoinIcon"));
            goldPlaque.Add(coinWell);

            var goldStack = new VisualElement { pickingMode = PickingMode.Ignore };
            goldStack.AddToClassList("kitchen-stat-stack");
            _goldKickerLbl = new Label { name = "KitchenGoldKicker", pickingMode = PickingMode.Ignore };
            _goldKickerLbl.AddToClassList("kitchen-stat-kicker");
            _goldKickerLbl.AddToClassList("kitchen-stat-kicker--gold");
            _goldPillLbl = new Label { name = "KitchenGoldValue", pickingMode = PickingMode.Ignore };
            _goldPillLbl.AddToClassList("kitchen-stat-value");
            _goldPillLbl.AddToClassList("kitchen-stat-value--gold");
            goldStack.Add(_goldKickerLbl);
            goldStack.Add(_goldPillLbl);
            goldPlaque.Add(goldStack);
            right.Add(goldPlaque);

            // 2. Placa de Pratos Prontos (telemetria ciano/esmeralda com barra vertical luminosa)
            _mealsPlaque = new VisualElement { name = "KitchenMealsPlaque" };
            _mealsPlaque.AddToClassList("kitchen-stat-plaque");
            _mealsPlaque.AddToClassList("kitchen-stat-plaque--meals");

            var mealsAccent = new VisualElement { pickingMode = PickingMode.Ignore };
            mealsAccent.AddToClassList("kitchen-stat-bar-accent");
            mealsAccent.AddToClassList("kitchen-stat-bar-accent--cyan");
            _mealsPlaque.Add(mealsAccent);

            var mealsStack = new VisualElement { pickingMode = PickingMode.Ignore };
            mealsStack.AddToClassList("kitchen-stat-stack");
            _mealsKickerLbl = new Label { name = "KitchenMealsKicker", pickingMode = PickingMode.Ignore };
            _mealsKickerLbl.AddToClassList("kitchen-stat-kicker");
            _mealsPillLbl = new Label { name = "KitchenMealsValue", pickingMode = PickingMode.Ignore };
            _mealsPillLbl.AddToClassList("kitchen-stat-value");
            mealsStack.Add(_mealsKickerLbl);
            mealsStack.Add(_mealsPillLbl);
            _mealsPlaque.Add(mealsStack);
            right.Add(_mealsPlaque);

            // 3. Placa de Capacidade da Bolsa (telemetria + micro barra de lotação em tempo real)
            _slotsPlaque = new VisualElement { name = "KitchenBagPlaque" };
            _slotsPlaque.AddToClassList("kitchen-stat-plaque");
            _slotsPlaque.AddToClassList("kitchen-stat-plaque--bag");

            var bagRow = new VisualElement { pickingMode = PickingMode.Ignore };
            bagRow.AddToClassList("kitchen-stat-bag-row");
            var bagAccent = new VisualElement { pickingMode = PickingMode.Ignore };
            bagAccent.AddToClassList("kitchen-stat-bar-accent");
            bagAccent.AddToClassList("kitchen-stat-bar-accent--indigo");
            bagRow.Add(bagAccent);

            var bagStack = new VisualElement { pickingMode = PickingMode.Ignore };
            bagStack.AddToClassList("kitchen-stat-stack");
            _slotsKickerLbl = new Label { name = "KitchenBagKicker", pickingMode = PickingMode.Ignore };
            _slotsKickerLbl.AddToClassList("kitchen-stat-kicker");
            _slotsPillLbl = new Label { name = "KitchenBagValue", pickingMode = PickingMode.Ignore };
            _slotsPillLbl.AddToClassList("kitchen-stat-value");
            bagStack.Add(_slotsKickerLbl);
            bagStack.Add(_slotsPillLbl);
            bagRow.Add(bagStack);
            _slotsPlaque.Add(bagRow);

            var bagGaugeTrack = new VisualElement { name = "KitchenBagGaugeTrack", pickingMode = PickingMode.Ignore };
            bagGaugeTrack.AddToClassList("kitchen-bag-gauge-track");
            _slotsFillBar = new VisualElement { name = "KitchenBagGaugeFill", pickingMode = PickingMode.Ignore };
            _slotsFillBar.AddToClassList("kitchen-bag-gauge-fill");
            bagGaugeTrack.Add(_slotsFillBar);
            _slotsPlaque.Add(bagGaugeTrack);
            right.Add(_slotsPlaque);

            var closeTex = LoadIcon(CloseIconPath);
            _closeBtn = new Button(RequestClose)
            {
                name = "KitchenCloseButton",
                text = closeTex != null ? "" : "X"
            };
            _closeBtn.AddToClassList("kitchen-close-btn");
            if (closeTex != null)
            {
                var closeIcon = new Image
                {
                    name = "KitchenCloseIcon",
                    image = closeTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                closeIcon.AddToClassList("kitchen-close-icon");
                _closeBtn.Add(closeIcon);
            }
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
            _tabBeverageBtn = MakeTabButton("KitchenTabBeverage", () => SwitchTab(KitchenTabMode.Beverage));
            _tabSpecialBtn = MakeTabButton("KitchenTabSpecial", () => SwitchTab(KitchenTabMode.SpecialBanquet));
            _tabPantryBtn = MakeTabButton("KitchenTabPantry", () => SwitchTab(KitchenTabMode.Pantry));

            tabs.Add(_tabAllBtn);
            tabs.Add(_tabBuffBtn);
            tabs.Add(_tabBeverageBtn);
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

            // Coluna esquerda: cardápio de receitas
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

            // Coluna direita: estação de preparo + esquadrão (com ScrollView seguro contra sobreposição)
            var rightCol = new VisualElement();
            rightCol.AddToClassList("kitchen-right-col");

            var detailScroll = new ScrollView(ScrollViewMode.Vertical) { name = "KitchenDetailScroll" };
            detailScroll.AddToClassList("kitchen-detail-scroll");
            _detailScroll = detailScroll;
            rightCol.Add(detailScroll);

            _detailEmptyState = new VisualElement { name = "KitchenDetailEmptyState" };
            _detailEmptyState.style.flexGrow = 1;
            _detailEmptyState.style.alignItems = Align.Center;
            _detailEmptyState.style.justifyContent = Justify.Center;
            _detailEmptyState.style.paddingLeft = 40;
            _detailEmptyState.style.paddingRight = 40;
            _detailEmptyState.style.paddingTop = 48;
            _detailEmptyState.style.paddingBottom = 48;
            _detailEmptyState.style.marginLeft = 18;
            _detailEmptyState.style.marginRight = 18;
            _detailEmptyState.style.marginTop = 18;
            _detailEmptyState.style.marginBottom = 18;
            _detailEmptyState.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.88f);
            _detailEmptyState.style.borderTopWidth = 1;
            _detailEmptyState.style.borderBottomWidth = 1;
            _detailEmptyState.style.borderLeftWidth = 1;
            _detailEmptyState.style.borderRightWidth = 1;
            _detailEmptyState.style.borderTopColor = new Color(0.85f, 0.70f, 0.35f, 0.34f);
            _detailEmptyState.style.borderBottomColor = new Color(0.85f, 0.70f, 0.35f, 0.20f);
            _detailEmptyState.style.borderLeftColor = new Color(0.85f, 0.70f, 0.35f, 0.24f);
            _detailEmptyState.style.borderRightColor = new Color(0.85f, 0.70f, 0.35f, 0.24f);
            _detailEmptyState.style.borderTopLeftRadius = 10;
            _detailEmptyState.style.borderTopRightRadius = 10;
            _detailEmptyState.style.borderBottomLeftRadius = 10;
            _detailEmptyState.style.borderBottomRightRadius = 10;
            _detailEmptyState.style.display = DisplayStyle.None;

            _detailEmptyTitleLbl = new Label { name = "KitchenDetailEmptyTitle" };
            ApplyTitleFont(_detailEmptyTitleLbl);
            _detailEmptyTitleLbl.style.color = new Color(0.91f, 0.79f, 0.48f, 1f);
            _detailEmptyTitleLbl.style.fontSize = 22;
            _detailEmptyTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _detailEmptyTitleLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _detailEmptyTitleLbl.style.whiteSpace = WhiteSpace.Normal;

            _detailEmptyBodyLbl = new Label { name = "KitchenDetailEmptyBody" };
            _detailEmptyBodyLbl.style.color = new Color(0.75f, 0.75f, 0.75f, 1f);
            _detailEmptyBodyLbl.style.fontSize = 15;
            _detailEmptyBodyLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _detailEmptyBodyLbl.style.whiteSpace = WhiteSpace.Normal;
            _detailEmptyBodyLbl.style.maxWidth = 520;
            _detailEmptyBodyLbl.style.marginTop = 10;
            _detailEmptyBodyLbl.style.marginBottom = 22;

            var emptyActions = new VisualElement();
            emptyActions.style.flexDirection = FlexDirection.Row;
            emptyActions.style.flexWrap = Wrap.Wrap;
            emptyActions.style.justifyContent = Justify.Center;

            _detailEmptyResetBtn = new Button(() =>
            {
                _onlyCookable = false;
                RefreshAll();
            }) { name = "KitchenDetailEmptyResetBtn" };
            _detailEmptyResetBtn.AddToClassList("kitchen-qty-btn");
            _detailEmptyResetBtn.style.marginRight = 10;

            _detailEmptyPantryBtn = new Button(() => SwitchTab(KitchenTabMode.Pantry))
            {
                name = "KitchenDetailEmptyPantryBtn"
            };
            _detailEmptyPantryBtn.AddToClassList("kitchen-quick-buy-btn");

            emptyActions.Add(_detailEmptyResetBtn);
            emptyActions.Add(_detailEmptyPantryBtn);
            _detailEmptyState.Add(_detailEmptyTitleLbl);
            _detailEmptyState.Add(_detailEmptyBodyLbl);
            _detailEmptyState.Add(emptyActions);
            rightCol.Add(_detailEmptyState);

            var dishHero = new VisualElement();
            dishHero.AddToClassList("kitchen-dish-hero");
            _dishArtFrame = new VisualElement { name = "KitchenDishArtFrame" };
            _dishArtFrame.AddToClassList("kitchen-dish-art-frame");
            _dishArtImg = new Image { scaleMode = ScaleMode.ScaleToFit };
            _dishArtImg.AddToClassList("kitchen-dish-art");
            _dishArtFrame.Add(_dishArtImg);

            _dish3DHost = new VisualElement { name = "KitchenDish3DHost", pickingMode = PickingMode.Position };
            _dish3DHost.style.position = Position.Absolute;
            _dish3DHost.style.left = 0; _dish3DHost.style.right = 0;
            _dish3DHost.style.top = 0; _dish3DHost.style.bottom = 0;
            _dish3DHost.style.display = DisplayStyle.None;
            _dishArtFrame.Add(_dish3DHost);

            _dishArtTierRibbonLbl = new Label { pickingMode = PickingMode.Ignore };
            _dishArtTierRibbonLbl.AddToClassList("kitchen-dish-tier-ribbon");
            _dishArtFrame.Add(_dishArtTierRibbonLbl);

            _dishArtVfxLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            _dishArtVfxLayer.AddToClassList("kitchen-art-vfx-layer");
            _dishArtVfxLayer.generateVisualContent += ctx =>
            {
                if (!Application.isPlaying) return;
                float elapsed = Time.unscaledTime - _actionBurstStartTime;
                if (elapsed >= 0f && elapsed <= 1.25f)
                    NextGenUpgradeCssVfx.PaintKitchenActionBurstVfx(ctx.painter2D, _dishArtVfxLayer.contentRect, elapsed, _actionBurstOutcomeCode);
            };
            _dishArtFrame.Add(_dishArtVfxLayer);
            dishHero.Add(_dishArtFrame);

            var dishMeta = new VisualElement();
            dishMeta.AddToClassList("kitchen-dish-meta");
            var tagRow = new VisualElement();
            tagRow.AddToClassList("kitchen-dish-tag-row");
            _dishRolePillLbl = new Label(); _dishRolePillLbl.AddToClassList("kitchen-dish-role-pill");
            _dishBagPillLbl = new Label(); _dishBagPillLbl.AddToClassList("kitchen-dish-bag-pill");
            _dishSuperiorBagPillLbl = new Label(); _dishSuperiorBagPillLbl.AddToClassList("kitchen-dish-superior-pill");
            tagRow.Add(_dishRolePillLbl);
            tagRow.Add(_dishBagPillLbl);
            tagRow.Add(_dishSuperiorBagPillLbl);

            _dishTitleLbl = new Label(); _dishTitleLbl.AddToClassList("kitchen-dish-title");
            ApplyTitleFont(_dishTitleLbl);
            _dishDescLbl = new Label(); _dishDescLbl.AddToClassList("kitchen-dish-desc");

            var chipsRow = new VisualElement();
            chipsRow.AddToClassList("kitchen-stat-chips-row");
            _dishCombatChipLbl = new Label();
            _dishCombatChipLbl.AddToClassList("kitchen-stat-chip");
            _dishCombatChipLbl.AddToClassList("kitchen-stat-chip--combat");
            _dishVitalChipLbl = new Label();
            _dishVitalChipLbl.AddToClassList("kitchen-stat-chip");
            _dishVitalChipLbl.AddToClassList("kitchen-stat-chip--vital");
            _dishNutritionChipLbl = new Label();
            _dishNutritionChipLbl.AddToClassList("kitchen-stat-chip");
            _dishNutritionChipLbl.AddToClassList("kitchen-stat-chip--nutrition");
            chipsRow.Add(_dishCombatChipLbl);
            chipsRow.Add(_dishVitalChipLbl);
            chipsRow.Add(_dishNutritionChipLbl);

            dishMeta.Add(tagRow);
            dishMeta.Add(_dishTitleLbl);
            dishMeta.Add(_dishDescLbl);
            dishMeta.Add(chipsRow);
            dishHero.Add(dishMeta);
            detailScroll.Add(dishHero);

            // Faixa de Probabilidades & Prévia do Grande Sucesso (Nível Superior ★)
            var oddsCard = new VisualElement { name = "KitchenOddsCard" };
            oddsCard.AddToClassList("kitchen-odds-card");
            var oddsRow = new VisualElement();
            oddsRow.AddToClassList("kitchen-odds-row");
            _oddSuccessLbl = new Label();
            _oddSuccessLbl.AddToClassList("kitchen-odd-pill");
            _oddSuccessLbl.AddToClassList("kitchen-odd-pill--success");
            _oddGreatLbl = new Label();
            _oddGreatLbl.AddToClassList("kitchen-odd-pill");
            _oddGreatLbl.AddToClassList("kitchen-odd-pill--great");
            _oddFailLbl = new Label();
            _oddFailLbl.AddToClassList("kitchen-odd-pill");
            _oddFailLbl.AddToClassList("kitchen-odd-pill--fail");
            oddsRow.Add(_oddSuccessLbl);
            oddsRow.Add(_oddGreatLbl);
            oddsRow.Add(_oddFailLbl);
            _superiorPreviewLbl = new Label();
            _superiorPreviewLbl.AddToClassList("kitchen-superior-preview");
            oddsCard.Add(oddsRow);
            oddsCard.Add(_superiorPreviewLbl);
            detailScroll.Add(oddsCard);

            _ingSectionLbl = new Label();
            _ingSectionLbl.AddToClassList("kitchen-section-title");
            detailScroll.Add(_ingSectionLbl);

            _ingListHost = new VisualElement();
            _ingListHost.AddToClassList("kitchen-ing-list");
            detailScroll.Add(_ingListHost);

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
            detailScroll.Add(qtyRow);

            var actionsRow = new VisualElement();
            actionsRow.AddToClassList("kitchen-actions-row");

            var cookCtaHost = new VisualElement();
            cookCtaHost.AddToClassList("kitchen-cta-vfx-host");
            _cookCtaBtn = new Button(OnCookClicked) { name = "KitchenCookButton" };
            _cookCtaBtn.AddToClassList("kitchen-cta-primary");
            cookCtaHost.Add(_cookCtaBtn);

            _cookCtaAuraLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            _cookCtaAuraLayer.AddToClassList("kitchen-cta-aura-layer");
            _cookCtaAuraLayer.generateVisualContent += ctx =>
            {
                if (!Application.isPlaying || !_canCookCurrentBatch) return;
                NextGenUpgradeCssVfx.PaintKitchenCookButtonAura(
                    ctx.painter2D,
                    _cookCtaAuraLayer.contentRect,
                    Time.unscaledTime,
                    _canCookCurrentBatch,
                    _isCurrentRecipeSpecial);
            };
            cookCtaHost.Add(_cookCtaAuraLayer);

            _serveCtaBtn = new Button(OnServeClicked) { name = "KitchenServeButton" };
            _serveCtaBtn.AddToClassList("kitchen-cta-serve");
            actionsRow.Add(cookCtaHost);
            actionsRow.Add(_serveCtaBtn);
            detailScroll.Add(actionsRow);

            var squadBox = new VisualElement();
            squadBox.AddToClassList("kitchen-squad-box");
            _squadSectionLbl = new Label(); _squadSectionLbl.AddToClassList("kitchen-section-title");
            _squadRowHost = new VisualElement(); _squadRowHost.AddToClassList("kitchen-squad-row");
            _unitBuffsLbl = new Label(); _unitBuffsLbl.AddToClassList("kitchen-unit-buffs-lbl");
            squadBox.Add(_squadSectionLbl);
            squadBox.Add(_squadRowHost);
            squadBox.Add(_unitBuffsLbl);
            detailScroll.Add(squadBox);

            _recipesSplitHost.Add(leftCol);
            _recipesSplitHost.Add(rightCol);
            body.Add(_recipesSplitHost);

            // ---- Modo Despensa (Grade Full Screen 2 Colunas) ----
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

            if (_location == KitchenLocation.AureaNexoTavern)
            {
                _kickerLbl.text = AureaNexoLocalizationCatalog.GetKitchenAureaTavernTitle(GameSettingsManager.CurrentLanguage);
                _subtitleLbl.text = LocalizationCatalog.T(
                    "Taverna & Galé Imperial · Prepare pratos de buff, bebidas, banquetes e obras-primas ★ Superior.",
                    "Imperial Tavern & Galley · Craft buff dishes, drinks, banquets, and Superior ★ masterpieces.");
            }
            else
            {
                _kickerLbl.text = LocalizationCatalog.T(
                    KitchenCookingSystem.GetLocationTitle(_location, english: false),
                    KitchenCookingSystem.GetLocationTitle(_location, english: true));
                _subtitleLbl.text = LocalizationCatalog.T(
                    KitchenCookingSystem.GetLocationSubtitle(_location, english: false),
                    KitchenCookingSystem.GetLocationSubtitle(_location, english: true));
            }
            _titleLbl.text = LocalizationCatalog.T("COZINHA & CULINÁRIA CÓSMICA", "GALLEY & COSMIC CULINARY");

            int gold = inv != null ? inv.Gold : 0;
            int mealsOwned = KitchenCookingSystem.CountTotalCookedMealsInInventory(inv);
            int usedSlots = CountRegularBagStacks(inv);
            int maxSlots = inv != null ? inv.MaxSlots : 0;

            _goldKickerLbl.text = LocalizationCatalog.T("SOBERANOS", "SOVEREIGNS");
            _goldPillLbl.text = $"{gold:N0} SOB";

            _mealsKickerLbl.text = LocalizationCatalog.T("PRATOS PRONTOS", "READY MEALS");
            _mealsPillLbl.text = mealsOwned.ToString();
            _mealsPlaque?.EnableInClassList("kitchen-stat-plaque--meals-ready", mealsOwned > 0);

            if (inv == null)
            {
                _slotsKickerLbl.text = LocalizationCatalog.T("BOLSA", "BAG");
                _slotsPillLbl.text = "0/0 · 0kg";
                if (_slotsFillBar != null)
                    _slotsFillBar.style.width = Length.Percent(0f);
                _slotsPlaque?.EnableInClassList("kitchen-stat-plaque--bag-warn", false);
                _slotsPlaque?.EnableInClassList("kitchen-stat-plaque--bag-full", false);
            }
            else if (inv.InfiniteBackpack)
            {
                int usedCells = CountRegularBagCells(inv);
                int totalCells = Math.Max(InventorySystem.GridColumns * InventorySystem.GridRows, inv.EffectiveGridRows * InventorySystem.GridColumns);
                float curW = inv.CurrentWeight;
                _slotsKickerLbl.text = LocalizationCatalog.T("BOLSA ∞", "BAG ∞");
                _slotsPillLbl.text = $"{usedCells} cel · {curW:0.#}kg";
                float softRatio = totalCells > 0 ? Mathf.Clamp01((float)usedCells / totalCells) * 0.6f : 0f;
                if (_slotsFillBar != null)
                    _slotsFillBar.style.width = Length.Percent(softRatio * 100f);
                _slotsPlaque?.EnableInClassList("kitchen-stat-plaque--bag-warn", false);
                _slotsPlaque?.EnableInClassList("kitchen-stat-plaque--bag-full", false);
            }
            else
            {
                int usedCells = CountRegularBagCells(inv);
                int totalCells = InventorySystem.GridColumns * InventorySystem.GridRows;
                float curW = inv.CurrentWeight;
                float maxW = inv.MaxWeight;
                bool unlimitedWeight = maxW > 100000f;
                float slotRatio = maxSlots > 0 ? Mathf.Clamp01((float)usedSlots / maxSlots) : 0f;
                float cellRatio = totalCells > 0 ? Mathf.Clamp01((float)usedCells / totalCells) : 0f;
                float weightRatio = (!unlimitedWeight && maxW > 0.001f) ? Mathf.Clamp01(curW / maxW) : 0f;
                float bagRatio = Mathf.Max(slotRatio, Mathf.Max(cellRatio, weightRatio));
                _slotsKickerLbl.text = LocalizationCatalog.T("BOLSA (CÉL · PESO)", "BAG (CELLS · WT)");
                _slotsPillLbl.text = unlimitedWeight
                    ? $"{usedCells}/{totalCells} · {curW:0.#}kg"
                    : $"{usedCells}/{totalCells} · {curW:0}/{maxW:0}kg";
                if (_slotsFillBar != null)
                    _slotsFillBar.style.width = Length.Percent(bagRatio * 100f);
                _slotsPlaque?.EnableInClassList("kitchen-stat-plaque--bag-warn", bagRatio >= 0.80f && bagRatio < 0.95f);
                _slotsPlaque?.EnableInClassList("kitchen-stat-plaque--bag-full", bagRatio >= 0.95f);
            }

            var allRecipes = KitchenCookingSystem.GetAllRecipes();
            int buffCount = 0;
            int beverageCount = 0;
            int specialCount = 0;
            for (int i = 0; i < allRecipes.Count; i++)
            {
                if (allRecipes[i].Category == KitchenRecipeCategory.SpecialBanquet) specialCount++;
                else if (allRecipes[i].Category == KitchenRecipeCategory.Beverage) beverageCount++;
                else buffCount++;
            }

            _tabAllBtn.text = LocalizationCatalog.T($"TODOS ({allRecipes.Count})", $"ALL ({allRecipes.Count})");
            _tabBuffBtn.text = LocalizationCatalog.T($"PRATOS DE BUFF ({buffCount})", $"BUFF DISHES ({buffCount})");
            _tabBeverageBtn.text = LocalizationCatalog.T($"BEBIDAS ({beverageCount})", $"DRINKS ({beverageCount})");
            _tabSpecialBtn.text = LocalizationCatalog.T($"BANQUETES ({specialCount})", $"BANQUETS ({specialCount})");
            _tabPantryBtn.text = LocalizationCatalog.T("DESPENSA & SUPRIMENTOS", "PANTRY & SUPPLIES");

            _tabAllBtn.EnableInClassList("kitchen-tab-btn--active", _activeTab == KitchenTabMode.All);
            _tabBuffBtn.EnableInClassList("kitchen-tab-btn--active", _activeTab == KitchenTabMode.CombatBuff);
            _tabBeverageBtn.EnableInClassList("kitchen-tab-btn--active", _activeTab == KitchenTabMode.Beverage);
            _tabSpecialBtn.EnableInClassList("kitchen-tab-btn--active", _activeTab == KitchenTabMode.SpecialBanquet);
            _tabPantryBtn.EnableInClassList("kitchen-tab-btn--pantry-active", _activeTab == KitchenTabMode.Pantry);

            _onlyCookableBtn.style.display = _activeTab == KitchenTabMode.Pantry ? DisplayStyle.None : DisplayStyle.Flex;
            _onlyCookableBtn.text = _onlyCookable
                ? LocalizationCatalog.T("✓ Somente Prontos", "✓ Cookable Only")
                : LocalizationCatalog.T("Filtrar: Prontos para Cozinhar", "Filter: Cookable Only");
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
                "CULINÁRIA & BAR CÓSMICO AAA · NAVE-MÃE, BASE & ÁUREA-NEXO · ★ SUPERIOR / ★ RESERVA",
                "AAA COSMIC CULINARY & BAR · MOTHERSHIP, BASE & AUREA-NEXO · ★ SUPERIOR / ★ RESERVE");

            RefreshFeedbackBanner();
            RuntimeEnglishTextTranslator.ApplyToVisualTree(_backdrop, GameSettingsManager.CurrentLanguage);
        }

        private void RebuildRecipeList(InventorySystem inv, int armoryLevel)
        {
            _recipeScroll.Clear();

            var cat = _activeTab == KitchenTabMode.CombatBuff
                ? KitchenRecipeCategory.CombatBuff
                : (_activeTab == KitchenTabMode.Beverage
                    ? KitchenRecipeCategory.Beverage
                    : (_activeTab == KitchenTabMode.SpecialBanquet ? KitchenRecipeCategory.SpecialBanquet : KitchenRecipeCategory.All));

            var filtered = KitchenCookingSystem.GetFilteredRecipes(cat, inv, armoryLevel, _location, _onlyCookable);
            _hasFilteredRecipes = filtered.Count > 0;
            _leftColTitleLbl.text = _activeTab == KitchenTabMode.Beverage
                ? LocalizationCatalog.T("BAR & INFUSÕES CÓSMICAS", "COSMIC BAR & DRINKS")
                : LocalizationCatalog.T("CARDÁPIO GASTRONÔMICO", "CULINARY MENU");
            _leftColCountLbl.text = filtered.Count == 1
                ? LocalizationCatalog.T("1 receita", "1 recipe")
                : LocalizationCatalog.T($"{filtered.Count} receitas", $"{filtered.Count} recipes");

            if (filtered.Count == 0)
            {
                var empty = new Label(LocalizationCatalog.T(
                    "Nenhuma receita pronta com os ingredientes atuais. Reabasteça na aba DESPENSA ou desative o filtro.",
                    "No cookable recipes with current ingredients. Restock in the PANTRY tab or disable the filter."));
                empty.style.color = new Color(0.76f, 0.76f, 0.76f, 1f);
                empty.style.fontSize = 15;
                empty.style.whiteSpace = WhiteSpace.Normal;
                empty.style.marginTop = 24;
                empty.style.marginLeft = 14;
                empty.style.marginRight = 14;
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
                if (info?.Recipe == null || info.ResultDef == null) continue;
                string recId = info.Recipe.RecipeId;
                bool isSelected = string.Equals(recId, _selectedRecipeId, StringComparison.OrdinalIgnoreCase);
                bool isSpecial = info.ResultDef.IsSpecialFood;
                int maxCook = KitchenCookingSystem.GetMaxCookableQuantity(recId, inv, armoryLevel, _location);
                KitchenCookingSystem.GetOwnedCountsForRecipe(recId, inv, out int ownedNormal, out int ownedSuperior);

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
                var iconImg = new Image { image = LoadIcon(info.ResultDef.GetThumbnailResourcePath()), scaleMode = ScaleMode.ScaleToFit };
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

                var ownedLbl = new Label(LocalizationCatalog.T($"Na bolsa: {ownedNormal}", $"In bag: {ownedNormal}"));
                ownedLbl.AddToClassList("kitchen-owned-lbl");
                ownedLbl.pickingMode = PickingMode.Ignore;

                rightCol.Add(statusBadge);
                rightCol.Add(ownedLbl);

                if (ownedSuperior > 0)
                {
                    string supNoun = GetSuperiorTierNoun(info, info.SuperiorResultDef ?? info.ResultDef);
                    var supLbl = new Label($"★ {supNoun}: {ownedSuperior}");
                    supLbl.AddToClassList("kitchen-card-sup-tag");
                    supLbl.pickingMode = PickingMode.Ignore;
                    rightCol.Add(supLbl);
                }

                card.Add(iconWrap);
                card.Add(infoCol);
                card.Add(rightCol);
                _recipeScroll.Add(card);
            }
        }

        private void ShowEmptyDetailState()
        {
            Item3DInspectionStage.ReleaseOwnerIfExists(KitchenDish3DOwnerKey);
            _dish3DHost?.Clear();
            if (_dish3DHost != null) _dish3DHost.style.display = DisplayStyle.None;
            _canCookCurrentBatch = false;
            _isCurrentRecipeSpecial = false;
            _cookCtaBtn?.SetEnabled(false);
            _cookCtaBtn?.EnableInClassList("kitchen-cta-primary--disabled", true);
            _serveCtaBtn?.SetEnabled(false);
            _serveCtaBtn?.EnableInClassList("kitchen-cta-serve--disabled", true);
            _cookCtaAuraLayer?.MarkDirtyRepaint();
            _lastServeStateSignature = int.MinValue;

            if (_detailScroll != null) _detailScroll.style.display = DisplayStyle.None;
            if (_detailEmptyState != null) _detailEmptyState.style.display = DisplayStyle.Flex;
            if (_detailEmptyTitleLbl != null)
            {
                _detailEmptyTitleLbl.text = LocalizationCatalog.T(
                    "NENHUMA RECEITA DISPONÍVEL NESTE FILTRO",
                    "NO RECIPES AVAILABLE IN THIS FILTER");
            }
            if (_detailEmptyBodyLbl != null)
            {
                _detailEmptyBodyLbl.text = _onlyCookable
                    ? LocalizationCatalog.T(
                        "Você ainda não possui todos os ingredientes para as receitas desta aba. Desative o filtro 'Somente Prontos' ou reabasteça na Despensa.",
                        "You do not have all ingredients for recipes in this tab yet. Disable the 'Cookable Only' filter or restock in the Pantry.")
                    : LocalizationCatalog.T(
                        "Nenhuma receita encontrada para a categoria selecionada.",
                        "No recipes found for the selected category.");
            }
            if (_detailEmptyResetBtn != null)
            {
                _detailEmptyResetBtn.style.display = _onlyCookable ? DisplayStyle.Flex : DisplayStyle.None;
                _detailEmptyResetBtn.text = LocalizationCatalog.T("MOSTRAR TODAS", "SHOW ALL");
            }
            if (_detailEmptyPantryBtn != null)
            {
                _detailEmptyPantryBtn.text = LocalizationCatalog.T("ABRIR DESPENSA", "OPEN PANTRY");
            }
        }

        private void RefreshDetailAndActions()
        {
            var inv = _session?.Inventory;
            int armoryLevel = _session?.Upgrades != null ? _session.Upgrades.ArmoryLabLevel : 1;

            if (!_hasFilteredRecipes)
            {
                ShowEmptyDetailState();
                return;
            }

            var info = KitchenCookingSystem.GetRecipe(_selectedRecipeId) ??
                       (KitchenCookingSystem.GetAllRecipes().Count > 0 ? KitchenCookingSystem.GetAllRecipes()[0] : null);
            if (info == null || info.Recipe == null || info.ResultDef == null)
            {
                ShowEmptyDetailState();
                return;
            }

            if (_detailEmptyState != null) _detailEmptyState.style.display = DisplayStyle.None;
            if (_detailScroll != null) _detailScroll.style.display = DisplayStyle.Flex;

            int maxCook = KitchenCookingSystem.GetMaxCookableQuantity(info.Recipe.RecipeId, inv, armoryLevel, _location);
            int effectiveBatch = _batchUseMax
                ? Mathf.Max(1, maxCook)
                : Mathf.Max(1, _selectedBatchQty);
            KitchenCookingSystem.GetOwnedCountsForRecipe(info.Recipe.RecipeId, inv, out int ownedNormal, out int ownedSuperior);

            bool isSpecial = info.ResultDef.IsSpecialFood;
            bool isDrink = info.Category == KitchenRecipeCategory.Beverage || info.ResultDef.IsDrink;
            _dish3DHost?.Clear();
            VisualElement dish3D = null;
            if (info.ResultDef != null)
            {
                Color accent = isSpecial
                    ? new Color(1.00f, 0.78f, 0.28f, 1f)
                    : new Color(0.32f, 0.90f, 1.00f, 1f);
                var dishOpts = Item3DViewportOptions.CreateDefault(KitchenDish3DOwnerKey, accent);
                dishOpts.LightingPreset = isSpecial ? Item3DLightingPreset.ForgeWarm : Item3DLightingPreset.StudioNeutral;
                dishOpts.Interactive = true;
                dishOpts.ShowCompactToolbar = true;
                Item3DInspectionStage.UiHolderContext = null; // loja/forja: sem portador
                dish3D = Item3DViewportFactory.TryCreateInteractive3DViewport(info.ResultDef, dishOpts);
            }

            if (dish3D != null && _dish3DHost != null)
            {
                _dish3DHost.Add(dish3D);
                _dish3DHost.style.display = DisplayStyle.Flex;
                _dishArtImg.style.display = DisplayStyle.None;
            }
            else
            {
                Item3DInspectionStage.ReleaseOwnerIfExists(KitchenDish3DOwnerKey);
                if (_dish3DHost != null) _dish3DHost.style.display = DisplayStyle.None;
                _dishArtImg.style.display = DisplayStyle.Flex;
                _dishArtImg.image = LoadIcon(info.ResultDef.GetThumbnailResourcePath());
            }
            if (_dishArtTierRibbonLbl != null)
            {
                if (isDrink)
                {
                    _dishArtTierRibbonLbl.text = isSpecial
                        ? LocalizationCatalog.T("★ BEBIDA ESPECIAL", "★ SPECIAL DRINK")
                        : LocalizationCatalog.T("✦ BEBIDA CÓSMICA", "✦ COSMIC DRINK");
                }
                else
                {
                    _dishArtTierRibbonLbl.text = isSpecial
                        ? LocalizationCatalog.T("★ BANQUETE ÉPICO", "★ EPIC BANQUET")
                        : LocalizationCatalog.T("✦ PRATO DE COMBATE", "✦ COMBAT DISH");
                }
                _dishArtTierRibbonLbl.EnableInClassList("kitchen-dish-tier-ribbon--special", isSpecial);
            }
            _dishRolePillLbl.text = LocalizationCatalog.T(info.RoleTagPt, info.RoleTagEn);
            _dishBagPillLbl.text = LocalizationCatalog.T($"Padrão na bolsa: {ownedNormal}x", $"Standard in bag: {ownedNormal}x");

            string supNoun = GetSuperiorTierNoun(info, info.SuperiorResultDef ?? info.ResultDef);
            if (ownedSuperior > 0)
            {
                _dishSuperiorBagPillLbl.style.display = DisplayStyle.Flex;
                _dishSuperiorBagPillLbl.text = $"★ {supNoun}: {ownedSuperior}x";
            }
            else
            {
                _dishSuperiorBagPillLbl.style.display = DisplayStyle.None;
            }

            _dishTitleLbl.text = LocalizationCatalog.TranslateText(info.ResultDef.Name);
            _dishDescLbl.text = LocalizationCatalog.TranslateText(info.ResultDef.Description ?? "");

            // Chips estruturados (Buff · Cura/Duração · Fome & Sede)
            string combatPt = KitchenCookingSystem.FormatCombatStatsOnly(info.ResultDef, english: false);
            string combatEn = KitchenCookingSystem.FormatCombatStatsOnly(info.ResultDef, english: true);
            _dishCombatChipLbl.text = "✦ " + LocalizationCatalog.T(combatPt, combatEn);
            _dishCombatChipLbl.style.display = string.IsNullOrEmpty(combatPt) ? DisplayStyle.None : DisplayStyle.Flex;

            string durPt = PotionBuffSystem.FormatDurationLabel(info.ResultDef.BuffDurationSeconds, english: false);
            string durEn = PotionBuffSystem.FormatDurationLabel(info.ResultDef.BuffDurationSeconds, english: true);
            string vitalPt = info.ResultDef.HealHp > 0
                ? (!string.IsNullOrEmpty(durPt) ? $"+{info.ResultDef.HealHp} HP · {durPt}" : $"+{info.ResultDef.HealHp} HP")
                : (!string.IsNullOrEmpty(durPt) ? $"{durPt}" : "");
            string vitalEn = info.ResultDef.HealHp > 0
                ? (!string.IsNullOrEmpty(durEn) ? $"+{info.ResultDef.HealHp} HP · {durEn}" : $"+{info.ResultDef.HealHp} HP")
                : (!string.IsNullOrEmpty(durEn) ? $"{durEn}" : "");
            _dishVitalChipLbl.text = LocalizationCatalog.T(vitalPt, vitalEn);
            _dishVitalChipLbl.style.display = string.IsNullOrEmpty(vitalPt) ? DisplayStyle.None : DisplayStyle.Flex;

            string nutPt = KitchenCookingSystem.FormatNutritionSummary(info.ResultDef, english: false);
            string nutEn = KitchenCookingSystem.FormatNutritionSummary(info.ResultDef, english: true);
            _dishNutritionChipLbl.text = "✦ " + LocalizationCatalog.T(nutPt, nutEn);
            _dishNutritionChipLbl.style.display = string.IsNullOrEmpty(nutPt) ? DisplayStyle.None : DisplayStyle.Flex;

            // Taxas transparentes de Sucesso / Grande Sucesso ★ / Falha + prévia do prato Superior
            KitchenCookingSystem.GetCookingOdds(info.Recipe.RecipeId, armoryLevel, out float failChance, out float okChance, out float greatChance);
            ComputeExactOddsPercents(failChance, okChance, greatChance, out int failPct, out int okPct, out int greatPct);

            _oddSuccessLbl.text = LocalizationCatalog.T($"● Sucesso Padrão: {okPct}%", $"● Standard Success: {okPct}%");
            _oddGreatLbl.text = LocalizationCatalog.T($"★ Grande Sucesso ({supNoun}): {greatPct}%", $"★ Great Success ({supNoun}): {greatPct}%");
            _oddFailLbl.text = LocalizationCatalog.T($"▲ Risco Térmico (Falha): {failPct}%", $"▲ Thermal Risk (Fail): {failPct}%");

            if (info.SuperiorResultDef != null)
            {
                string supRank = ShopText.RarityLabel(info.SuperiorResultDef.RarityTier);
                string supName = LocalizationCatalog.TranslateText(info.SuperiorResultDef.Name);
                string supSum = LocalizationCatalog.T(info.SuperiorBuffSummaryPt, info.SuperiorBuffSummaryEn);
                _superiorPreviewLbl.text = LocalizationCatalog.T(
                    $"★ Prêmio de Grande Sucesso ({supRank}): {supName} → {supSum}",
                    $"★ Great Success Reward ({supRank}): {supName} → {supSum}");
            }
            else
            {
                _superiorPreviewLbl.text = "";
            }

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
                    var offer = KitchenCookingSystem.GetPantryOffer(ing.ItemId);
                    long needLong = (long)ing.Quantity * effectiveBatch;
                    int need = needLong > int.MaxValue ? int.MaxValue : (int)Math.Max(0L, needLong);
                    int have = inv != null ? inv.GetCount(ing.ItemId) : 0;
                    bool enough = have >= need;
                    if (!enough) allIngredientsReady = false;

                    var row = new VisualElement();
                    row.AddToClassList("kitchen-ing-row");
                    row.AddToClassList(enough ? "kitchen-ing-row--ok" : "kitchen-ing-row--short");

                    var left = new VisualElement();
                    left.AddToClassList("kitchen-ing-left");
                    var iconWrap = new VisualElement();
                    iconWrap.AddToClassList("kitchen-ing-icon-wrap");
                    iconWrap.AddToClassList(enough ? "kitchen-ing-icon-wrap--ok" : "kitchen-ing-icon-wrap--short");
                    var icon = new Image { image = LoadIcon(KitchenCookingSystem.GetIngredientThumbnailPath(ing.ItemId)), scaleMode = ScaleMode.ScaleToFit };
                    icon.AddToClassList("kitchen-ing-icon");
                    iconWrap.Add(icon);

                    var ingMeta = new VisualElement();
                    ingMeta.AddToClassList("kitchen-ing-meta");
                    var nm = new Label(LocalizationCatalog.TranslateText(itemDef?.Name ?? ing.ItemId));
                    nm.AddToClassList("kitchen-ing-name");
                    ingMeta.Add(nm);

                    if (offer != null)
                    {
                        var hint = new Label(LocalizationCatalog.T(offer.SourceHintPt, offer.SourceHintEn));
                        hint.AddToClassList("kitchen-ing-hint");
                        ingMeta.Add(hint);
                    }

                    left.Add(iconWrap);
                    left.Add(ingMeta);

                    var right = new VisualElement();
                    right.AddToClassList("kitchen-ing-right");
                    var qtyLbl = new Label($"{have} / {need}");
                    qtyLbl.AddToClassList(enough ? "kitchen-ing-qty-ok" : "kitchen-ing-qty-short");
                    right.Add(qtyLbl);

                    if (!enough && offer != null)
                    {
                        long missingLong = Math.Max(1L, needLong - have);
                        int buyQty = (int)Math.Min(missingLong, KitchenCookingSystem.MaxPantryPurchaseQuantity);
                        long buyCostLong = (long)offer.UnitPriceSovereigns * buyQty;
                        bool costOverflow = buyCostLong < 0L || buyCostLong > int.MaxValue;
                        string capturedId = ing.ItemId;
                        var buyBtn = new Button(() => OnQuickBuyIngredient(capturedId, buyQty))
                        {
                            text = costOverflow
                                ? LocalizationCatalog.T($"Comprar +{buyQty} (limite)", $"Buy +{buyQty} (limit)")
                                : LocalizationCatalog.T($"Comprar +{buyQty} ({buyCostLong:N0} SOB)", $"Buy +{buyQty} ({buyCostLong:N0} SOB)")
                        };
                        if (costOverflow) buyBtn.SetEnabled(false);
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

            // CTA Cozinhar (com aura térmica animada quando pronto)
            bool canCookBatch = allIngredientsReady && maxCook >= effectiveBatch && _session != null;
            _canCookCurrentBatch = canCookBatch;
            _isCurrentRecipeSpecial = isSpecial;
            _cookCtaBtn.text = canCookBatch
                ? LocalizationCatalog.T($"✦ COZINHAR ×{effectiveBatch}", $"✦ COOK ×{effectiveBatch}")
                : LocalizationCatalog.T("INGREDIENTES INSUFICIENTES", "MISSING INGREDIENTS");
            _cookCtaBtn.SetEnabled(canCookBatch);
            _cookCtaBtn.EnableInClassList("kitchen-cta-primary--disabled", !canCookBatch);
            _cookCtaAuraLayer?.MarkDirtyRepaint();

            // CTA Servir ao Herói (prioriza ★ Superior/Reserva/Obra-Prima na bolsa, depois Padrão na bolsa, ou Cozinhar & Servir)
            var targetUnit = ResolveSelectedUnit();
            UpdateServeCtaState(info, ownedNormal, ownedSuperior, maxCook, targetUnit);
            RebuildSquadStrip(targetUnit);
        }

        private void UpdateServeCtaState(KitchenRecipeInfo info, int ownedNormal, int ownedSuperior, int maxCook, CombatUnitState targetUnit)
        {
            if (_serveCtaBtn == null || info == null || info.ResultDef == null) return;
            string unitShort = targetUnit != null ? targetUnit.Name : LocalizationCatalog.T("Herói", "Hero");
            string supNounUpper = GetSuperiorTierNoun(info, info.SuperiorResultDef ?? info.ResultDef).ToUpperInvariant();
            bool canServeSuperior = ownedSuperior > 0
                && info.SuperiorResultDef != null
                && targetUnit != null && targetUnit.IsAlive
                && !KitchenCookingSystem.HasConflictingActiveFoodBuff(targetUnit, info.SuperiorResultDef, out _);
            bool hasNormalConflict = targetUnit != null && KitchenCookingSystem.HasConflictingActiveFoodBuff(targetUnit, info.ResultDef, out _);
            bool canServeNormal = ownedNormal > 0 && targetUnit != null && targetUnit.IsAlive && !hasNormalConflict;
            bool canCookAndServe = maxCook >= 1 && targetUnit != null && targetUnit.IsAlive && !hasNormalConflict;

            if (canServeSuperior)
            {
                _serveCtaBtn.text = LocalizationCatalog.T($"★ SERVIR {supNounUpper} → {unitShort}", $"★ SERVE {supNounUpper} → {unitShort}");
                _serveCtaBtn.SetEnabled(true);
                _serveCtaBtn.EnableInClassList("kitchen-cta-serve--disabled", false);
            }
            else if (hasNormalConflict)
            {
                _serveCtaBtn.text = LocalizationCatalog.T($"BUFF ATIVO EM {unitShort.ToUpperInvariant()}", $"BUFF ACTIVE ON {unitShort.ToUpperInvariant()}");
                _serveCtaBtn.SetEnabled(false);
                _serveCtaBtn.EnableInClassList("kitchen-cta-serve--disabled", true);
            }
            else if (canServeNormal)
            {
                _serveCtaBtn.text = LocalizationCatalog.T($"SERVIR DA BOLSA → {unitShort}", $"SERVE FROM BAG → {unitShort}");
                _serveCtaBtn.SetEnabled(true);
                _serveCtaBtn.EnableInClassList("kitchen-cta-serve--disabled", false);
            }
            else if (canCookAndServe)
            {
                _serveCtaBtn.text = LocalizationCatalog.T($"COZINHAR E SERVIR → {unitShort}", $"COOK & SERVE → {unitShort}");
                _serveCtaBtn.SetEnabled(true);
                _serveCtaBtn.EnableInClassList("kitchen-cta-serve--disabled", false);
            }
            else
            {
                _serveCtaBtn.text = LocalizationCatalog.T($"SERVIR → {unitShort}", $"SERVE → {unitShort}");
                _serveCtaBtn.SetEnabled(false);
                _serveCtaBtn.EnableInClassList("kitchen-cta-serve--disabled", true);
            }

            _lastServeStateSignature = ComputeServeStateSignature(info, targetUnit, ownedNormal, ownedSuperior, maxCook);
        }

        private static int CountActiveFoodBuffs(CombatUnitState u)
        {
            if (u?.ActiveFoodBuffs == null) return 0;
            int count = 0;
            for (int i = 0; i < u.ActiveFoodBuffs.Count; i++)
            {
                if (u.ActiveFoodBuffs[i] != null && u.ActiveFoodBuffs[i].RemainingSeconds > 0f)
                    count++;
            }
            return count;
        }

        private static int ComputeServeStateSignature(KitchenRecipeInfo info, CombatUnitState unit, int ownedNormal, int ownedSuperior, int maxCook)
        {
            int sig = 17;
            sig = sig * 31 + (unit != null && unit.IsAlive ? 1 : 0);
            sig = sig * 31 + (ownedNormal > 0 ? 1 : 0);
            sig = sig * 31 + (ownedSuperior > 0 ? 1 : 0);
            sig = sig * 31 + (maxCook > 0 ? 1 : 0);
            if (info?.ResultDef != null && unit != null)
            {
                bool normalConf = KitchenCookingSystem.HasConflictingActiveFoodBuff(unit, info.ResultDef, out _);
                bool supConf = info.SuperiorResultDef != null && KitchenCookingSystem.HasConflictingActiveFoodBuff(unit, info.SuperiorResultDef, out _);
                sig = sig * 31 + (normalConf ? 1 : 0);
                sig = sig * 31 + (supConf ? 1 : 0);
            }
            return sig;
        }

        private bool HasLiveSquadBuffStateChanged(CombatUnitState selectedUnit)
        {
            var squad = _session?.PlayerSquad;
            int count = squad != null ? squad.Count : 0;
            if (count != _lastSquadBuffCounts.Count) return true;
            for (int i = 0; i < count; i++)
            {
                if (CountActiveFoodBuffs(squad[i]) != _lastSquadBuffCounts[i])
                    return true;
            }
            var info = KitchenCookingSystem.GetRecipe(_selectedRecipeId);
            if (info != null && info.ResultDef != null)
            {
                var inv = _session?.Inventory;
                int armLv = _session?.Upgrades != null ? _session.Upgrades.ArmoryLabLevel : 1;
                KitchenCookingSystem.GetOwnedCountsForRecipe(info.Recipe.RecipeId, inv, out int ownNorm, out int ownSup);
                int maxCook = KitchenCookingSystem.GetMaxCookableQuantity(info.Recipe.RecipeId, inv, armLv, _location);
                if (ComputeServeStateSignature(info, selectedUnit, ownNorm, ownSup, maxCook) != _lastServeStateSignature)
                    return true;
            }
            return false;
        }

        private static string GetSuperiorTierNoun(KitchenRecipeInfo info, ItemDefinition def)
        {
            if (def != null && def.IsSpecialFood)
                return LocalizationCatalog.T("Obra-Prima", "Masterpiece");
            if (info?.Category == KitchenRecipeCategory.Beverage || (def != null && def.IsDrink && def.Id != null && def.Id.StartsWith("drink_", StringComparison.Ordinal)))
                return LocalizationCatalog.T("Reserva", "Reserve");
            return LocalizationCatalog.T("Superior", "Superior");
        }

        private static void ComputeExactOddsPercents(float failChance, float okChance, float greatChance, out int failPct, out int okPct, out int greatPct)
        {
            double fRaw = Mathf.Clamp01(failChance) * 100.0;
            double oRaw = Mathf.Clamp01(okChance) * 100.0;
            double gRaw = Mathf.Clamp01(greatChance) * 100.0;
            double sum = fRaw + oRaw + gRaw;
            if (sum > 0.0001)
            {
                double scale = 100.0 / sum;
                fRaw *= scale;
                oRaw *= scale;
                gRaw *= scale;
            }
            failPct = (int)Math.Floor(fRaw);
            okPct = (int)Math.Floor(oRaw);
            greatPct = (int)Math.Floor(gRaw);
            int remainder = 100 - (failPct + okPct + greatPct);
            double fFrac = fRaw - failPct;
            double oFrac = oRaw - okPct;
            double gFrac = gRaw - greatPct;
            while (remainder > 0)
            {
                if (oFrac >= fFrac && oFrac >= gFrac) { okPct++; oFrac = -1.0; }
                else if (gFrac >= fFrac) { greatPct++; gFrac = -1.0; }
                else { failPct++; fFrac = -1.0; }
                remainder--;
            }
        }

        private void RebuildSquadStrip(CombatUnitState selectedUnit)
        {
            _squadSectionLbl.text = LocalizationCatalog.T(
                "ESQUADRÃO · SELECIONE QUEM RECEBE O PRATO",
                "SQUAD · SELECT WHO RECEIVES THE DISH");
            _squadRowHost.Clear();
            _lastSquadBuffCounts.Clear();

            if (_session?.PlayerSquad == null || _session.PlayerSquad.Count == 0)
            {
                _unitBuffsLbl.text = LocalizationCatalog.T("Nenhum membro no esquadrão.", "No squad members.");
                return;
            }

            for (int i = 0; i < _session.PlayerSquad.Count; i++)
            {
                var u = _session.PlayerSquad[i];
                int buffCount = CountActiveFoodBuffs(u);
                _lastSquadBuffCounts.Add(buffCount);
                if (u == null) continue;
                bool isHeroLeader = i == 0;
                if (isHeroLeader) SurvivalNeedsSystem.EnsureInitialized(u);
                else SurvivalNeedsSystem.KeepCompanionSatiated(u);
                string uid = u.UnitId;
                bool isSel = selectedUnit != null && u.UnitId == selectedUnit.UnitId;
                string label;
                if (isHeroLeader)
                {
                    int hPct = Mathf.RoundToInt(u.Hunger);
                    int tPct = Mathf.RoundToInt(u.Thirst);
                    string hungerLbl = LocalizationCatalog.T("Fome", "Hunger");
                    string thirstLbl = LocalizationCatalog.T("Sede", "Thirst");
                    label = buffCount > 0
                        ? $"{u.Name}  ·  HP {u.CurrentHp}/{u.MaxHp}  ·  {hungerLbl} {hPct}%  ·  {thirstLbl} {tPct}%  ·  ★{buffCount}"
                        : $"{u.Name}  ·  HP {u.CurrentHp}/{u.MaxHp}  ·  {hungerLbl} {hPct}%  ·  {thirstLbl} {tPct}%";
                }
                else
                {
                    label = buffCount > 0
                        ? $"{u.Name}  ·  HP {u.CurrentHp}/{u.MaxHp}  ·  ★{buffCount}"
                        : $"{u.Name}  ·  HP {u.CurrentHp}/{u.MaxHp}";
                }

                var pill = new Button(() =>
                {
                    _selectedUnitId = uid;
                    RefreshDetailAndActions();
                }) { text = label };
                pill.AddToClassList("kitchen-unit-pill");
                if (isSel) pill.AddToClassList("kitchen-unit-pill--selected");
                _squadRowHost.Add(pill);
            }

            UpdateSelectedUnitBuffsLabel(selectedUnit);
        }

        private void UpdateSelectedUnitBuffsLabel(CombatUnitState selectedUnit)
        {
            if (_unitBuffsLbl == null) return;
            if (selectedUnit?.ActiveFoodBuffs != null && selectedUnit.ActiveFoodBuffs.Count > 0)
            {
                var sb = new StringBuilder();
                int activeShown = 0;
                for (int i = 0; i < selectedUnit.ActiveFoodBuffs.Count; i++)
                {
                    var b = selectedUnit.ActiveFoodBuffs[i];
                    if (b == null || b.RemainingSeconds <= 0f) continue;
                    if (activeShown == 0)
                        sb.Append(LocalizationCatalog.T($"Buffs culinários ativos em {selectedUnit.Name}: ", $"Active food buffs on {selectedUnit.Name}: "));
                    else
                        sb.Append("  |  ");
                    sb.Append($"★ {LocalizationCatalog.TranslateText(b.Name)} ({PotionBuffSystem.FormatLiveCountdown(b.RemainingSeconds)})");
                    activeShown++;
                }
                if (activeShown > 0)
                {
                    string nextTxt = sb.ToString();
                    if (_unitBuffsLbl.text != nextTxt) _unitBuffsLbl.text = nextTxt;
                    return;
                }
            }

            string nm = selectedUnit != null ? selectedUnit.Name : LocalizationCatalog.T("Herói", "Hero");
            bool isHeroLeader = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0
                                && ReferenceEquals(_session.PlayerSquad[0], selectedUnit);
            string emptyTxt = isHeroLeader
                ? LocalizationCatalog.T(
                    $"{nm}: nenhum buff culinário ativo. Cozinhe e sirva pratos para amplificar atributos em combate e recuperar Fome/Sede!",
                    $"{nm}: no active culinary buffs. Cook and serve dishes to boost combat stats and restore Hunger/Thirst!")
                : LocalizationCatalog.T(
                    $"{nm}: nenhum buff culinário ativo. Sirva pratos ou bebidas para amplificar os atributos de combate!",
                    $"{nm}: no active culinary buffs. Serve dishes or drinks to boost combat stats!");
            if (_unitBuffsLbl.text != emptyTxt) _unitBuffsLbl.text = emptyTxt;
        }

        private void RebuildPantryList(InventorySystem inv)
        {
            _pantryHeaderTitleLbl.text = LocalizationCatalog.T(
                "DESPENSA DE SUPRIMENTOS — INGREDIENTES & PROVISÕES",
                "SUPPLY PANTRY — INGREDIENTS & PROVISIONS");
            _pantryHeaderSubLbl.text = LocalizationCatalog.T(
                "Compre com SOB na hora ou cultive grátis na Fazenda da Base Planetária",
                "Purchase with SOB instantly or harvest free at your Planetary Base Farm");

            _pantryScroll.Clear();
            var grid = new VisualElement { name = "KitchenPantryGrid" };
            grid.AddToClassList("kitchen-pantry-grid");

            var offers = KitchenCookingSystem.GetPantryOffers();
            for (int i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                string itemId = offer.ItemId;
                int stock = inv != null ? inv.GetCount(itemId) : 0;
                int cost1 = offer.UnitPriceSovereigns;
                long cost5Long = (long)offer.UnitPriceSovereigns * 5L;
                bool cost5Overflow = cost5Long < 0L || cost5Long > int.MaxValue;

                var row = new VisualElement();
                row.AddToClassList("kitchen-pantry-row");

                var left = new VisualElement();
                left.AddToClassList("kitchen-pantry-left");
                var iconWrap = new VisualElement();
                iconWrap.AddToClassList("kitchen-pantry-icon-wrap");
                var icon = new Image { image = LoadIcon(offer.ThumbnailPath), scaleMode = ScaleMode.ScaleToFit };
                icon.AddToClassList("kitchen-pantry-icon");
                iconWrap.Add(icon);

                var meta = new VisualElement();
                meta.AddToClassList("kitchen-pantry-meta");
                var nameLbl = new Label(LocalizationCatalog.TranslateText(offer.Name));
                nameLbl.AddToClassList("kitchen-pantry-name");
                var hintLbl = new Label(LocalizationCatalog.T(offer.SourceHintPt, offer.SourceHintEn));
                hintLbl.AddToClassList("kitchen-pantry-hint");
                var stockLbl = new Label(LocalizationCatalog.T($"Na bolsa: {stock}", $"Owned: {stock}"));
                stockLbl.AddToClassList("kitchen-pantry-stock");
                meta.Add(nameLbl);
                meta.Add(hintLbl);
                meta.Add(stockLbl);
                left.Add(iconWrap);
                left.Add(meta);

                var actions = new VisualElement();
                actions.AddToClassList("kitchen-pantry-actions");

                var buy1 = new Button(() => OnQuickBuyIngredient(itemId, 1))
                {
                    text = LocalizationCatalog.T($"+1 ({cost1:N0} SOB)", $"+1 ({cost1:N0} SOB)")
                };
                buy1.AddToClassList("kitchen-pantry-buy");

                var buy5 = new Button(() => OnQuickBuyIngredient(itemId, 5))
                {
                    text = cost5Overflow
                        ? LocalizationCatalog.T("+5 (limite)", "+5 (limit)")
                        : LocalizationCatalog.T($"+5 ({cost5Long:N0} SOB)", $"+5 ({cost5Long:N0} SOB)")
                };
                if (cost5Overflow) buy5.SetEnabled(false);
                buy5.AddToClassList("kitchen-pantry-buy");
                buy5.AddToClassList("kitchen-pantry-buy--last");

                actions.Add(buy1);
                actions.Add(buy5);

                row.Add(left);
                row.Add(actions);
                grid.Add(row);
            }
            _pantryScroll.Add(grid);
        }

        private void OnCookClicked()
        {
            if (_session == null || string.IsNullOrEmpty(_selectedRecipeId)) return;
            var info = KitchenCookingSystem.GetRecipe(_selectedRecipeId);
            if (info == null) return;

            int armoryLevel = _session.Upgrades != null ? _session.Upgrades.ArmoryLabLevel : 1;
            int maxCook = KitchenCookingSystem.GetMaxCookableQuantity(_selectedRecipeId, _session.Inventory, armoryLevel, _location);
            int qty = _batchUseMax ? Mathf.Max(1, maxCook) : Mathf.Max(1, _selectedBatchQty);

            var res = _session.CookKitchenRecipeDetailed(_selectedRecipeId, qty, _location);
            HandleCookingActionResult(res, info);
        }

        private void OnServeClicked()
        {
            if (_session == null || string.IsNullOrEmpty(_selectedRecipeId)) return;
            var info = KitchenCookingSystem.GetRecipe(_selectedRecipeId);
            var unit = ResolveSelectedUnit();
            if (info == null || info.Recipe == null || info.ResultDef == null || unit == null) return;

            KitchenCookingSystem.GetOwnedCountsForRecipe(info.Recipe.RecipeId, _session.Inventory, out int ownedNormal, out int ownedSuperior);

            // 1) Se tiver versão Superior/Reserva/Obra-Prima ★ pronta na bolsa e puder servir, serve a versão aprimorada!
            if (ownedSuperior > 0 && info.SuperiorResultDef != null &&
                !KitchenCookingSystem.HasConflictingActiveFoodBuff(unit, info.SuperiorResultDef, out _))
            {
                var serveSup = _session.EatFoodBuff(unit.UnitId, info.SuperiorResultDef.Id);
                SetFeedback(serveSup.Message, isError: !serveSup.Ok);
                if (serveSup.Ok)
                {
                    SfxBus.RaisePickup();
                    TriggerActionBurst(3);
                    _onStatusToast?.Invoke(serveSup.Message);
                }
                else
                {
                    TriggerActionBurst(1);
                }
                RefreshAll();
                return;
            }

            if (KitchenCookingSystem.HasConflictingActiveFoodBuff(unit, info.ResultDef, out var existingBuff))
            {
                string existingName = LocalizationCatalog.TranslateText(existingBuff?.Name ?? "");
                SetFeedback(LocalizationCatalog.T(
                    $"{unit.Name} já possui um buff culinário ativo nesta categoria ({existingName}).",
                    $"{unit.Name} already has an active culinary buff in this category ({existingName})."), isError: true);
                TriggerActionBurst(1);
                RefreshAll();
                return;
            }

            // 2) Se tiver versão Padrão pronta na bolsa, serve da bolsa com efeito de vitalidade
            if (ownedNormal > 0)
            {
                var serveNorm = _session.EatFoodBuff(unit.UnitId, info.ResultDef.Id);
                SetFeedback(serveNorm.Message, isError: !serveNorm.Ok);
                if (serveNorm.Ok)
                {
                    SfxBus.RaisePickup();
                    TriggerActionBurst(4);
                    _onStatusToast?.Invoke(serveNorm.Message);
                }
                else
                {
                    TriggerActionBurst(1);
                }
                RefreshAll();
                return;
            }

            // 3) Caso contrário, cozinha 1x com rolagem qualitativa e serve imediatamente (abre modal de resultado!)
            var res = _session.CookAndServeKitchenRecipeDetailed(_selectedRecipeId, unit.UnitId, _location);
            HandleCookingActionResult(res, info);
        }

        private void HandleCookingActionResult(KitchenCookResult res, KitchenRecipeInfo info)
        {
            SetFeedback(res.Message, isError: !res.Ok);

            if (res.Outcome == KitchenCookOutcome.GreatSuccess)
            {
                SfxBus.RaisePickup();
                TriggerActionBurst(3);
                OnDishCooked?.Invoke();
                _onStatusToast?.Invoke(res.Message);
                RefreshAll();
                ShowCookResultModal(res, info);
            }
            else if (res.Outcome == KitchenCookOutcome.Success)
            {
                SfxBus.RaisePickup();
                TriggerActionBurst(2);
                OnDishCooked?.Invoke();
                _onStatusToast?.Invoke(res.Message);
                RefreshAll();
                ShowCookResultModal(res, info);
            }
            else if (res.Outcome == KitchenCookOutcome.Failure && res.IsQualityFailure)
            {
                TriggerActionBurst(1);
                _onStatusToast?.Invoke(res.Message);
                RefreshAll();
                ShowCookResultModal(res, info);
            }
            else
            {
                // Erro de validação (faltam ingredientes, buff duplicado ou bolsa cheia) — shake suave sem modal
                TriggerActionBurst(1);
                RefreshAll();
            }
        }

        /// <summary>
        /// Exibe o modal personalizado AAA correspondente ao resultado do preparo:
        /// - Sucesso (moldura esmeralda/ouro + faíscas)
        /// - GRANDE SUCESSO ★ (moldura coroa alada dourada + explosão solar + destaque do Alimento de Nível Superior)
        /// - Falha / Queimado (moldura titânio rachado com brasas + pulso carmesim + tremor)
        /// </summary>
        public void ShowCookResultModal(KitchenCookResult res, KitchenRecipeInfo info)
        {
            if (_backdrop == null || info == null) return;
            bool isGreat = res.Outcome == KitchenCookOutcome.GreatSuccess;
            bool isFail = res.Outcome == KitchenCookOutcome.Failure;
            var featuredDef = isGreat && info.SuperiorResultDef != null ? info.SuperiorResultDef : (info.ResultDef ?? info.SuperiorResultDef);
            if (featuredDef == null && !isFail) return;

            CloseResultModal();

            _resultModalOutcome = res.Outcome;
            _resultModalStartTime = Application.isPlaying ? Time.unscaledTime : 0f;
            int outcomeCode = (int)res.Outcome;
            string modSuffix = isGreat ? "great" : (isFail ? "fail" : "success");

            _resultOverlay = new VisualElement { name = "KitchenCookResultModal_" + modSuffix };
            _resultOverlay.AddToClassList("kitchen-result-overlay");
            _resultOverlay.pickingMode = PickingMode.Position;
            _resultOverlay.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _resultOverlay)
                    CloseResultModal();
            });

            _resultBackdropVfx = new VisualElement { name = "KitchenResultParticleBackdrop", pickingMode = PickingMode.Ignore };
            _resultBackdropVfx.AddToClassList("kitchen-result-backdrop-vfx");
            BuildResultParticleBackdrop(_resultBackdropVfx, res.Outcome);
            _resultOverlay.Add(_resultBackdropVfx);

            _resultCard = new VisualElement { name = "KitchenCookResultCard" };
            _resultCard.AddToClassList("kitchen-result-card");
            if (isGreat) _resultCard.AddToClassList("kitchen-result-card--great");
            else if (isFail) _resultCard.AddToClassList("kitchen-result-card--fail");

            // Arte exclusiva da moldura do resultado (exterior 100% transparente, sem fundo preto explodindo!)
            string artPath = isGreat ? ResultGreatSuccessArtPath : (isFail ? ResultFailArtPath : ResultSuccessArtPath);
            var frameTex = LoadIcon(artPath);
            if (frameTex != null)
            {
                var frameArt = new VisualElement { pickingMode = PickingMode.Ignore };
                frameArt.AddToClassList("kitchen-result-frame-art");
                frameArt.style.backgroundImage = new StyleBackground(frameTex);
                frameArt.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                _resultCard.Add(frameArt);
            }

            // Conteúdo interno organizado dentro da janela segura de vidro obsidiana
            var content = new VisualElement();
            content.AddToClassList("kitchen-result-content");

            string supNoun = GetSuperiorTierNoun(info, featuredDef);
            var kicker = new Label(isGreat
                ? LocalizationCatalog.T($"✦ OBRA-PRIMA CULINÁRIA · {supNoun.ToUpperInvariant()} ✦", $"✦ CULINARY MASTERPIECE · {supNoun.ToUpperInvariant()} ✦")
                : (isFail
                    ? LocalizationCatalog.T("SOBRECARGA TÉRMICA · PREPARO QUEIMADO", "THERMAL OVERLOAD · BURNED DISH")
                    : LocalizationCatalog.T("✦ CRIAÇÃO CULINÁRIA CONCLUÍDA ✦", "✦ CULINARY CREATION COMPLETE ✦")));
            kicker.AddToClassList("kitchen-result-kicker");
            kicker.AddToClassList("kitchen-result-kicker--" + modSuffix);
            content.Add(kicker);

            var title = new Label(isGreat
                ? LocalizationCatalog.T("GRANDE SUCESSO!", "GREAT SUCCESS!")
                : (isFail
                    ? LocalizationCatalog.T("FALHA NO PREPARO", "COOKING FAILED")
                    : LocalizationCatalog.T("PRATO CRIADO COM SUCESSO!", "DISH CRAFTED SUCCESSFULLY!")));
            title.AddToClassList("kitchen-result-title");
            title.AddToClassList("kitchen-result-title--" + modSuffix);
            ApplyTitleFont(title);
            content.Add(title);

            // Showcase do prato resultante (Superior/Reserva/Obra-Prima ★ no Grande Sucesso!)
            var showcase = new VisualElement();
            showcase.AddToClassList("kitchen-result-showcase");
            if (isGreat) showcase.AddToClassList("kitchen-result-showcase--great");
            else if (isFail) showcase.AddToClassList("kitchen-result-showcase--fail");

            var iconFrame = new VisualElement();
            iconFrame.AddToClassList("kitchen-result-icon-frame");
            if (isGreat) iconFrame.AddToClassList("kitchen-result-icon-frame--great");
            else if (isFail) iconFrame.AddToClassList("kitchen-result-icon-frame--fail");
            var dishImg = new Image
            {
                image = featuredDef != null ? LoadIcon(featuredDef.GetThumbnailResourcePath()) : null,
                scaleMode = ScaleMode.ScaleToFit
            };
            dishImg.AddToClassList("kitchen-result-icon");
            if (isFail) dishImg.tintColor = new Color(0.55f, 0.36f, 0.38f, 0.85f);
            iconFrame.Add(dishImg);
            showcase.Add(iconFrame);

            var meta = new VisualElement();
            meta.AddToClassList("kitchen-result-meta");

            string rawFeaturedName = featuredDef != null
                ? featuredDef.Name
                : (!string.IsNullOrEmpty(res.ResultName) ? res.ResultName : (info.Recipe?.RecipeId ?? LocalizationCatalog.T("Receita", "Recipe")));
            string featuredName = LocalizationCatalog.TranslateText(rawFeaturedName);
            var dishName = new Label(isFail
                ? LocalizationCatalog.T($"{featuredName} (Carbonizado)", $"{featuredName} (Charred)")
                : featuredName);
            dishName.AddToClassList("kitchen-result-dish-name");
            if (isGreat) dishName.AddToClassList("kitchen-result-dish-name--great");
            ApplyTitleFont(dishName);
            meta.Add(dishName);

            bool isDrink = info.Category == KitchenRecipeCategory.Beverage || (featuredDef != null && featuredDef.IsDrink);
            string rarityLabel = featuredDef != null ? ShopText.RarityLabel(featuredDef.RarityTier) : LocalizationCatalog.T("PADRÃO", "STANDARD");
            string rarityLine;
            if (isGreat)
            {
                rarityLine = LocalizationCatalog.T(
                    $"GRAU {rarityLabel} ★ {supNoun.ToUpperInvariant()} (+50% ATRIBUTOS · +5 MIN)",
                    $"{rarityLabel} TIER ★ {supNoun.ToUpperInvariant()} (+50% STATS · +5 MIN)");
            }
            else if (isFail)
            {
                rarityLine = LocalizationCatalog.T("QUALIDADE PERDIDA · INGREDIENTES CONSUMIDOS", "QUALITY LOST · INGREDIENTS CONSUMED");
            }
            else if (isDrink)
            {
                rarityLine = featuredDef != null && featuredDef.IsSpecialFood
                    ? LocalizationCatalog.T($"BEBIDA ESPECIAL · GRAU {rarityLabel}", $"SPECIAL DRINK · {rarityLabel} TIER")
                    : LocalizationCatalog.T($"BEBIDA CÓSMICA · GRAU {rarityLabel}", $"COSMIC DRINK · {rarityLabel} TIER");
            }
            else
            {
                rarityLine = featuredDef != null && featuredDef.IsSpecialFood
                    ? LocalizationCatalog.T($"BANQUETE ESPECIAL · GRAU {rarityLabel}", $"SPECIAL BANQUET · {rarityLabel} TIER")
                    : LocalizationCatalog.T($"ALIMENTO DE COMBATE · GRAU {rarityLabel}", $"COMBAT DISH · {rarityLabel} TIER");
            }
            var rarityTag = new Label(rarityLine);
            rarityTag.AddToClassList("kitchen-result-rarity-tag");
            rarityTag.AddToClassList("kitchen-result-rarity-tag--" + modSuffix);
            meta.Add(rarityTag);

            string statsLine = isFail
                ? LocalizationCatalog.T(
                    $"Porções perdidas no calor excessivo: ×{Mathf.Max(1, res.FailedCount)}",
                    $"Portions lost to excess heat: ×{Mathf.Max(1, res.FailedCount)}")
                : (featuredDef != null
                    ? ("✦ " + LocalizationCatalog.T(
                        KitchenCookingSystem.FormatBuffSummary(featuredDef, english: false),
                        KitchenCookingSystem.FormatBuffSummary(featuredDef, english: true)))
                    : "");
            var statsLbl = new Label(statsLine);
            statsLbl.AddToClassList("kitchen-result-stats");
            meta.Add(statsLbl);

            var breakdownParts = new List<string>(4);
            if (res.SuperiorProducedCount > 0)
                breakdownParts.Add(LocalizationCatalog.T($"★ {supNoun}: ×{res.SuperiorProducedCount}", $"★ {supNoun}: ×{res.SuperiorProducedCount}"));
            if (res.NormalProducedCount > 0)
                breakdownParts.Add(LocalizationCatalog.T($"● Padrão: ×{res.NormalProducedCount}", $"● Standard: ×{res.NormalProducedCount}"));
            if (res.FailedCount > 0)
                breakdownParts.Add(LocalizationCatalog.T($"✕ Queimadas: ×{res.FailedCount}", $"✕ Burned: ×{res.FailedCount}"));
            if (!string.IsNullOrEmpty(res.ServedToUnitName))
            {
                breakdownParts.Add(LocalizationCatalog.T(
                    $"✓ Servido imediatamente a {res.ServedToUnitName}",
                    $"✓ Served immediately to {res.ServedToUnitName}"));
            }

            var breakdownLbl = new Label(string.Join("   ·   ", breakdownParts));
            breakdownLbl.AddToClassList("kitchen-result-breakdown");
            meta.Add(breakdownLbl);

            showcase.Add(meta);
            content.Add(showcase);

            string noteText;
            if (isGreat)
            {
                noteText = !string.IsNullOrEmpty(res.ServedToUnitName)
                    ? LocalizationCatalog.T(
                        $"Harmonia térmica perfeita! {res.ServedToUnitName} recebeu o bônus ampliado da versão {supNoun} ★!",
                        $"Perfect thermal harmony! {res.ServedToUnitName} received the amplified {supNoun} ★ buff!")
                    : LocalizationCatalog.T(
                        $"Harmonia térmica perfeita! A versão {supNoun} ★ foi guardada na bolsa com atributos e duração ampliados.",
                        $"Perfect thermal harmony! The {supNoun} ★ version was stored in your bag with enhanced stats and duration.");
            }
            else if (isFail)
            {
                noteText = LocalizationCatalog.T(
                    "Os estabilizadores térmicos oscilaram durante o preparo. Aprimore a Estação para reduzir o risco de falha!",
                    "Thermal stabilizers fluctuated during cooking. Upgrade your Station to reduce failure risk!");
            }
            else
            {
                noteText = !string.IsNullOrEmpty(res.ServedToUnitName)
                    ? LocalizationCatalog.T(
                        $"Prato servido com perfeição para {res.ServedToUnitName}! Buff culinário e nutrição já estão ativos.",
                        $"Dish served flawlessly to {res.ServedToUnitName}! Culinary buff and nutrition are now active.")
                    : LocalizationCatalog.T(
                        "Prato armazenado na bolsa, pronto para servir ao esquadrão antes das próximas batalhas.",
                        "Dish stored in your bag, ready to serve to your squad before upcoming battles.");
            }

            var noteLbl = new Label(noteText);
            noteLbl.AddToClassList("kitchen-result-note");
            content.Add(noteLbl);

            var closeModalBtn = new Button(CloseResultModal)
            {
                name = "KitchenResultCloseButton",
                text = isGreat
                    ? LocalizationCatalog.T("✦ COLETAR OBRA-PRIMA", "✦ CLAIM MASTERPIECE")
                    : (isFail
                        ? LocalizationCatalog.T("ENTENDIDO", "UNDERSTOOD")
                        : LocalizationCatalog.T("✦ CONTINUAR", "✦ CONTINUE"))
            };
            closeModalBtn.AddToClassList("kitchen-result-close-btn");
            closeModalBtn.AddToClassList("kitchen-result-close-btn--" + modSuffix);
            content.Add(closeModalBtn);

            _resultCard.Add(content);

            _resultCardVfx = new VisualElement { pickingMode = PickingMode.Ignore };
            _resultCardVfx.AddToClassList("kitchen-result-card-vfx");
            _resultCardVfx.generateVisualContent += ctx =>
            {
                float el = Application.isPlaying ? Mathf.Max(0f, Time.unscaledTime - _resultModalStartTime) : 0.35f;
                NextGenUpgradeCssVfx.PaintKitchenResultModalCardOverlayVfx(ctx.painter2D, _resultCardVfx.contentRect, el, outcomeCode);
            };
            _resultCard.Add(_resultCardVfx);

            _resultOverlay.Add(_resultCard);
            _backdrop.Add(_resultOverlay);
            _resultOverlay.BringToFront();
            UpdateResultBackdropParticles(0.05f);
            RuntimeEnglishTextTranslator.ApplyToVisualTree(_resultOverlay, GameSettingsManager.CurrentLanguage);
        }

        private void BuildResultParticleBackdrop(VisualElement host, KitchenCookOutcome outcome)
        {
            _resultParticles.Clear();
            if (host == null) return;

            var auraTex = LoadIcon(ResultCulinaryAuraArtPath) ?? LoadIcon(SaveLoadAlertModal.SuccessAuraArtResource);
            var orbTex = LoadIcon(SaveLoadAlertModal.ParticleOrbArtResource);
            var starTex = LoadIcon(SaveLoadAlertModal.ParticleStarArtResource);
            var streakTex = LoadIcon(SaveLoadAlertModal.ParticleStreakArtResource);

            bool isGreat = outcome == KitchenCookOutcome.GreatSuccess;
            bool isFail = outcome == KitchenCookOutcome.Failure;

            // Paleta exclusiva pedida: Verdinho Esmeralda Luminoso + Laranja Quente + Tons Degradê Vermelho!
            Color emeraldGreen = isGreat
                ? new Color(0.28f, 1.00f, 0.72f, 1f)
                : (isFail ? new Color(0.32f, 0.88f, 0.56f, 1f) : new Color(0.22f, 0.96f, 0.66f, 1f));
            Color warmOrange = isGreat
                ? new Color(1.00f, 0.64f, 0.18f, 1f)
                : new Color(1.00f, 0.54f, 0.16f, 1f);
            Color gradientRed = isFail
                ? new Color(0.96f, 0.20f, 0.22f, 1f)
                : new Color(0.90f, 0.24f, 0.18f, 1f);
            Color emberGold = new Color(1.00f, 0.88f, 0.52f, 1f);

            // 1) Duas camadas de nebulosa volumétrica Verdinho + Laranja + Degradê Vermelho em parallax suave
            _resultNebulaPrimary = new VisualElement { name = "KitchenCulinaryNebulaPrimary", pickingMode = PickingMode.Ignore };
            _resultNebulaPrimary.AddToClassList("kitchen-result-nebula-primary");
            if (auraTex != null) _resultNebulaPrimary.style.backgroundImage = new StyleBackground(auraTex);
            _resultNebulaPrimary.style.unityBackgroundImageTintColor = isFail
                ? new Color(1.00f, 0.76f, 0.68f, 1f)
                : new Color(0.96f, 1.00f, 0.96f, 1f);
            host.Add(_resultNebulaPrimary);

            _resultNebulaSecondary = new VisualElement { name = "KitchenCulinaryNebulaSecondary", pickingMode = PickingMode.Ignore };
            _resultNebulaSecondary.AddToClassList("kitchen-result-nebula-secondary");
            if (auraTex != null) _resultNebulaSecondary.style.backgroundImage = new StyleBackground(auraTex);
            _resultNebulaSecondary.style.unityBackgroundImageTintColor = isFail
                ? new Color(1.00f, 0.44f, 0.30f, 1f)
                : new Color(1.00f, 0.68f, 0.34f, 1f);
            host.Add(_resultNebulaSecondary);

            // 2) Âncora central (0,0) das 76 partículas GPU texturizadas (zero raios grossos!)
            _resultParticleField = new VisualElement { name = "KitchenCulinaryParticleField", pickingMode = PickingMode.Ignore };
            _resultParticleField.AddToClassList("kitchen-result-particle-field");
            host.Add(_resultParticleField);

            Color PickParticleColor(int slot)
            {
                if (isFail)
                    return slot == 0 ? warmOrange : (slot == 1 ? gradientRed : (slot == 2 ? emeraldGreen : emberGold));
                return slot == 0 ? emeraldGreen : (slot == 1 ? warmOrange : (slot == 2 ? gradientRed : emberGold));
            }

            // 2a) 22 faíscas-cometa radiais de abertura saindo suavemente por trás da moldura
            for (int i = 0; i < ResultBurstStreakCount; i++)
            {
                float h1 = ResultHash01(i * 19 + 7);
                float h2 = ResultHash01(i * 37 + 13);
                float angle = (i / (float)ResultBurstStreakCount) * Mathf.PI * 2f + (h1 - 0.5f) * 0.24f;
                float w = Mathf.Lerp(44f, 98f, h2);
                float h = Mathf.Lerp(10f, 18f, h1);
                int slot = i % 4;

                var el = CreateResultParticleElement(streakTex, w, h, PickParticleColor(slot));
                _resultParticleField.Add(el);
                _resultParticles.Add(new ResultParticleNode
                {
                    Kind = ResultParticleKind.BurstStreak,
                    El = el,
                    BaseAngle = angle,
                    StartRx = Mathf.Lerp(320f, 430f, h1),
                    StartRy = Mathf.Lerp(210f, 290f, h2),
                    Travel = Mathf.Lerp(160f, 300f, ResultHash01(i * 43 + 11)),
                    PhaseOffset = h1 * 0.14f,
                    BaseAlpha = Mathf.Lerp(0.68f, 0.96f, h2),
                    ColorSlot = slot
                });
            }

            // 2b) 38 brasas culinárias & bokeh luminosos subindo em Verdinho / Laranja / Vermelho degradê
            for (int i = 0; i < ResultOrbEmberCount; i++)
            {
                float h1 = ResultHash01(i * 23 + 5);
                float h2 = ResultHash01(i * 41 + 17);
                float h3 = ResultHash01(i * 59 + 29);
                float size = (i % 7 == 0) ? Mathf.Lerp(28f, 44f, h1) : Mathf.Lerp(10f, 24f, h2);
                float angle = (i * 2.399963f) + (h3 - 0.5f) * 0.35f;
                int slot = i % 4;

                var el = CreateResultParticleElement(orbTex, size, size, PickParticleColor(slot));
                _resultParticleField.Add(el);
                _resultParticles.Add(new ResultParticleNode
                {
                    Kind = ResultParticleKind.OrbEmber,
                    El = el,
                    BaseAngle = angle,
                    StartRx = Mathf.Lerp(360f, 540f, h1),
                    StartRy = Mathf.Lerp(235f, 360f, h2),
                    Travel = Mathf.Lerp(55f, 160f, h3),
                    RiseSpeed = Mathf.Lerp(34f, 96f, h2),
                    DriftAmp = Mathf.Lerp(16f, 36f, h1),
                    DriftFreq = Mathf.Lerp(1.1f, 2.4f, h3),
                    PhaseOffset = h3,
                    CycleSpeed = Mathf.Lerp(0.14f, 0.28f, h1),
                    BaseAlpha = (i % 7 == 0) ? Mathf.Lerp(0.36f, 0.54f, h2) : Mathf.Lerp(0.62f, 0.96f, h1),
                    ColorSlot = slot
                });
            }

            // 2c) 16 estrelas cintilantes de 4 pontas (flares esmeralda, laranja e rubi ao redor da moldura)
            for (int i = 0; i < ResultStarFlareCount; i++)
            {
                float h1 = ResultHash01(i * 31 + 47);
                float h2 = ResultHash01(i * 53 + 67);
                float size = Mathf.Lerp(22f, 48f, h1);
                float angle = (i / (float)ResultStarFlareCount) * Mathf.PI * 2f + (h2 - 0.5f) * 0.30f;
                int slot = (i % 3 == 0) ? 0 : ((i % 3 == 1) ? 1 : 2);

                var el = CreateResultParticleElement(starTex, size, size, PickParticleColor(slot));
                _resultParticleField.Add(el);
                _resultParticles.Add(new ResultParticleNode
                {
                    Kind = ResultParticleKind.StarFlare,
                    El = el,
                    BaseAngle = angle,
                    StartRx = Mathf.Lerp(410f, 585f, h1),
                    StartRy = Mathf.Lerp(275f, 395f, h2),
                    DriftAmp = Mathf.Lerp(8f, 22f, h2),
                    DriftFreq = Mathf.Lerp(0.75f, 1.45f, h1),
                    PhaseOffset = h2 * Mathf.PI * 2f,
                    CycleSpeed = Mathf.Lerp(1.4f, 2.8f, h1),
                    SpinSpeed = (i % 2 == 0 ? 1f : -1f) * Mathf.Lerp(6f, 18f, h2),
                    BaseAlpha = Mathf.Lerp(0.66f, 0.98f, h1),
                    ColorSlot = slot
                });
            }
        }

        private static VisualElement CreateResultParticleElement(Texture2D tex, float width, float height, Color tint)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList("kitchen-result-particle");
            el.style.width = width;
            el.style.height = height;
            el.style.left = -width * 0.5f;
            el.style.top = -height * 0.5f;
            if (tex != null)
                el.style.backgroundImage = new StyleBackground(tex);
            el.style.unityBackgroundImageTintColor = tint;
            el.style.opacity = 0f;
            return el;
        }

        private void UpdateResultBackdropParticles(float t)
        {
            bool isFail = _resultModalOutcome == KitchenCookOutcome.Failure;
            float entryPop = t < 0.55f ? Mathf.SmoothStep(0.82f, 1.04f, t / 0.55f) : 1f;

            if (_resultNebulaPrimary != null)
            {
                float sc = entryPop * (1.00f + 0.048f * Mathf.Sin(t * 1.15f));
                _resultNebulaPrimary.style.scale = new Scale(new Vector3(sc, sc, 1f));
                _resultNebulaPrimary.style.rotate = new Rotate(Angle.Degrees(t * (isFail ? -1.4f : 1.6f)));
                _resultNebulaPrimary.style.opacity = (0.88f + 0.10f * Mathf.Sin(t * 1.55f)) * Mathf.Clamp01(t / 0.25f + 0.35f);
            }
            if (_resultNebulaSecondary != null)
            {
                float sc2 = entryPop * (1.04f + 0.055f * Mathf.Cos(t * 0.92f));
                _resultNebulaSecondary.style.scale = new Scale(new Vector3(sc2, sc2, 1f));
                _resultNebulaSecondary.style.rotate = new Rotate(Angle.Degrees(180f - t * (isFail ? -1.0f : 1.2f)));
                _resultNebulaSecondary.style.opacity = (0.42f + 0.14f * Mathf.Sin(t * 1.85f + 1.1f)) * Mathf.Clamp01(t / 0.32f + 0.25f);
            }

            for (int i = 0; i < _resultParticles.Count; i++)
            {
                var p = _resultParticles[i];
                if (p.Kind == ResultParticleKind.BurstStreak)
                {
                    float localT = t - p.PhaseOffset;
                    if (localT <= 0f || localT >= ResultEntryBurstDuration)
                    {
                        p.El.style.opacity = 0f;
                        continue;
                    }
                    float u = Mathf.Clamp01(localT / ResultEntryBurstDuration);
                    float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                    float cos = Mathf.Cos(p.BaseAngle);
                    float sin = Mathf.Sin(p.BaseAngle);
                    float x = cos * (p.StartRx + p.Travel * easeOut);
                    float y = sin * (p.StartRy + p.Travel * 0.68f * easeOut);
                    float fadeIn = Mathf.Clamp01(u / 0.12f);
                    float fadeOut = 1f - Mathf.SmoothStep(0.32f, 1.0f, u);
                    float sx = Mathf.Lerp(1.25f, 0.38f, easeOut);
                    float sy = Mathf.Lerp(1.05f, 0.55f, easeOut);

                    p.El.style.translate = new Translate(x, y, 0f);
                    p.El.style.rotate = new Rotate(Angle.Degrees(p.BaseAngle * Mathf.Rad2Deg));
                    p.El.style.scale = new Scale(new Vector3(sx, sy, 1f));
                    p.El.style.opacity = p.BaseAlpha * fadeIn * fadeOut;
                }
                else if (p.Kind == ResultParticleKind.OrbEmber)
                {
                    float phase = Mathf.Repeat(t * p.CycleSpeed + p.PhaseOffset, 1f);
                    float cos = Mathf.Cos(p.BaseAngle);
                    float sin = Mathf.Sin(p.BaseAngle);
                    float outward = phase * p.Travel;
                    float sway = Mathf.Sin(t * p.DriftFreq + p.PhaseOffset * 9.42f) * p.DriftAmp;
                    float x = cos * (p.StartRx + outward) + sway;
                    float y = sin * (p.StartRy + outward * 0.62f) - phase * p.RiseSpeed;
                    float lifeFade = Mathf.Sin(phase * Mathf.PI);
                    float twinkle = 0.74f + 0.26f * Mathf.Sin(t * (p.DriftFreq * 2.4f) + i);
                    float sc = Mathf.Lerp(0.64f, 1.14f, lifeFade);

                    p.El.style.translate = new Translate(x, y, 0f);
                    p.El.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    p.El.style.opacity = p.BaseAlpha * lifeFade * twinkle;
                }
                else // StarFlare
                {
                    float angle = p.BaseAngle + t * (isFail ? -0.028f : 0.036f);
                    float driftX = Mathf.Cos(t * p.DriftFreq + p.PhaseOffset) * p.DriftAmp;
                    float driftY = Mathf.Sin(t * p.DriftFreq * 0.85f + p.PhaseOffset) * p.DriftAmp;
                    float x = Mathf.Cos(angle) * p.StartRx + driftX;
                    float y = Mathf.Sin(angle) * p.StartRy + driftY;
                    float twinkle = 0.5f + 0.5f * Mathf.Sin(t * p.CycleSpeed + p.PhaseOffset);
                    float sharpTwinkle = twinkle * twinkle;
                    float sc = 0.55f + 0.65f * sharpTwinkle;

                    p.El.style.translate = new Translate(x, y, 0f);
                    p.El.style.rotate = new Rotate(Angle.Degrees(t * p.SpinSpeed + p.PhaseOffset * 20f));
                    p.El.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    p.El.style.opacity = p.BaseAlpha * (0.22f + 0.78f * sharpTwinkle);
                }
            }
        }

        private static float ResultHash01(int seed)
        {
            unchecked
            {
                uint n = (uint)seed * 747796405u + 2891336453u;
                n = ((n >> ((int)((n >> 28) + 4u))) ^ n) * 277803737u;
                n = (n >> 22) ^ n;
                return (n & 0x00FFFFFFu) / 16777215f;
            }
        }

        private void OnQuickBuyIngredient(string itemId, int quantity)
        {
            if (_session == null) return;
            var res = _session.BuyKitchenIngredient(itemId, quantity);
            SetFeedback(res.Message, isError: !res.Ok);
            if (res.Ok)
            {
                SfxBus.RaisePickup();
                TriggerActionBurst(4);
            }
            else
            {
                TriggerActionBurst(1);
            }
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
                : (_feedbackIsError ? "[!] " + _feedbackMessage : "✓ " + _feedbackMessage);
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

        private static bool IsZeroSpaceCompartmentItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return false;
            string cleanId = itemId.Trim();
            var def = ItemCatalog.Get(cleanId) ?? ItemCatalog.Get(cleanId.ToLowerInvariant());
            return HistoricalItemRules.IsPet(def)
                || InventorySystem.IsPetItem(cleanId)
                || InventorySystem.IsFarmItem(def)
                || InventorySystem.IsFarmItem(cleanId)
                || InventorySystem.IsHistoricalItem(def)
                || InventorySystem.IsHistoricalItem(cleanId);
        }

        private static int CountRegularBagStacks(InventorySystem inv)
        {
            if (inv?.Stacks == null) return 0;
            int count = 0;
            for (int i = 0; i < inv.Stacks.Count; i++)
            {
                var st = inv.Stacks[i];
                if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                if (IsZeroSpaceCompartmentItem(st.ItemId)) continue;
                count++;
            }
            return count;
        }

        private static int CountRegularBagCells(InventorySystem inv)
        {
            if (inv == null) return 0;
            inv.EnsureGridSynchronized();
            if (inv.GridPlacements == null) return 0;
            long cells = 0;
            for (int i = 0; i < inv.GridPlacements.Count; i++)
            {
                var p = inv.GridPlacements[i];
                if (p == null || p.Quantity <= 0 || string.IsNullOrEmpty(p.ItemId)) continue;
                if (IsZeroSpaceCompartmentItem(p.ItemId)) continue;
                cells += (long)Math.Max(1, p.Width) * Math.Max(1, p.Height);
            }
            return cells > int.MaxValue ? int.MaxValue : (int)cells;
        }
    }
}
