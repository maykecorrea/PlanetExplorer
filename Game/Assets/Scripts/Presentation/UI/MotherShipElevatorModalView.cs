using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.AureaNexo;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal Obsidian AAA de Teletransporte Quântico da Nave-Mãe (UI Toolkit + MotherShipElevatorModal.uss).
    ///
    /// Arquitetura segura no Unity 6 UI Toolkit:
    /// - Monta diretamente na raiz compartilhada de <see cref="UIThemeAndPanelManager"/> (zero UIDocument aninhado,
    ///   eliminando o AssertionException <c>parentUI.panelSettings == value</c> que impedia a tecla [F] de abrir o modal).
    /// - Caso usado isoladamente sem UIThemeAndPanelManager, cria um UIDocument raiz fora da hierarquia pai.
    /// - 5 destinos de peso igual: Decks 01..04 (Ponte, Engenharia, Habitação, Hangar 360°) + 05 Áurea-Nexo (Cidade Principal).
    /// - Trilho lateral vertical (01 CMD · 02 ENG · 03 HAB · 04 HGR · 05 ANX), área rolável responsiva e botão fechar AAA centralizado.
    /// - Suporte completo aos 7 idiomas via <see cref="LocalizationCatalog"/> e <see cref="AureaNexoLocalizationCatalog"/>.
    /// </summary>
    public sealed class MotherShipElevatorModalView : MonoBehaviour
    {
        public const string StyleSheetResourcePath = "UI/MotherShipElevatorModal";
        /// <summary>Índice do 4º item do teletransporte: Hangar das Naves (cena Scene_Hangar_360, não é um MotherShipDeckLevel).</summary>
        public const int HangarDeckIndex = 4;
        /// <summary>Total de entradas internas da Nave-Mãe (conveses 1..3 + Hangar). Mantido em 4 por compatibilidade.</summary>
        public const int DeckEntryCount = 4;
        /// <summary>Índice do 5º destino: Capital Confederada Áurea-Nexo (cena Scene_AureaNexo).</summary>
        public const int AureaNexoEntryIndex = 5;
        /// <summary>Total de destinos exibidos no modal (4 da Nave-Mãe + Áurea-Nexo).</summary>
        public const int TotalDestinationCount = 5;

        private const string CloseIconResourcePath = "Textures/UI/MotherShipReactor/anu_close_x";
        private const string AureaNexoDeckArtPath = "Textures/UI/MotherShip/deck_05_aurea_nexo";
        private const string AureaNexoIconFallbackPath = "Textures/UI/AureaNexo/icon_aurea_planet_hub";
        private const string AureaNexoCtaIconPath = "Textures/UI/AureaNexo/icon_aurea_docks";
        private const string CurrentDeckIconPath = "Textures/UI/AureaNexo/icon_aurea_check";
        private const string TeleportIconPath = "Textures/UI/AureaNexo/icon_aurea_travel";
        private const string MotherShipFallbackScene = "Scene_MotherShip_Base";

        private readonly struct DeckCardMeta
        {
            public readonly int DeckIndex;
            public readonly string ShortCodePt;
            public readonly string ShortCodeEn;
            public readonly string CodePt;
            public readonly string CodeEn;
            public readonly string TitlePt;
            public readonly string TitleEn;
            public readonly string DescPt;
            public readonly string DescEn;
            public readonly string[] TagsPt;
            public readonly string[] TagsEn;
            public readonly string ArtResourcePath;
            public readonly string AccentVariant; // "", "violet", "emerald", "amber"

            public DeckCardMeta(
                int deckIndex,
                string shortCodePt, string shortCodeEn,
                string codePt, string codeEn,
                string titlePt, string titleEn,
                string descPt, string descEn,
                string[] tagsPt, string[] tagsEn,
                string artResourcePath,
                string accentVariant)
            {
                DeckIndex = deckIndex;
                ShortCodePt = shortCodePt; ShortCodeEn = shortCodeEn;
                CodePt = codePt; CodeEn = codeEn;
                TitlePt = titlePt; TitleEn = titleEn;
                DescPt = descPt; DescEn = descEn;
                TagsPt = tagsPt; TagsEn = tagsEn;
                ArtResourcePath = artResourcePath;
                AccentVariant = accentVariant;
            }
        }

        private readonly struct DestinationViewData
        {
            public readonly int Index;
            public readonly string ShortCode;
            public readonly string Code;
            public readonly string Title;
            public readonly string Description;
            public readonly string[] Tags;
            public readonly string BadgeText;
            public readonly string ArtResourcePath;
            public readonly string FallbackArtResourcePath;
            public readonly string FallbackIconResourcePath;
            public readonly string AccentVariant;
            public readonly bool IsAureaNexo;
            public readonly string ActionLabel;
            public readonly string ActionIconPath;
            public readonly string ActionTooltip;

            public DestinationViewData(
                int index,
                string shortCode,
                string code,
                string title,
                string description,
                string[] tags,
                string badgeText,
                string artResourcePath,
                string fallbackArtResourcePath,
                string fallbackIconResourcePath,
                string accentVariant,
                bool isAureaNexo,
                string actionLabel,
                string actionIconPath,
                string actionTooltip)
            {
                Index = index;
                ShortCode = shortCode;
                Code = code;
                Title = title;
                Description = description;
                Tags = tags;
                BadgeText = badgeText;
                ArtResourcePath = artResourcePath;
                FallbackArtResourcePath = fallbackArtResourcePath;
                FallbackIconResourcePath = fallbackIconResourcePath;
                AccentVariant = accentVariant;
                IsAureaNexo = isAureaNexo;
                ActionLabel = actionLabel;
                ActionIconPath = actionIconPath;
                ActionTooltip = actionTooltip;
            }
        }

        private static readonly DeckCardMeta[] Decks =
        {
            new DeckCardMeta(
                1,
                "CMD", "CMD",
                "DECK 01 // COMANDO", "DECK 01 // COMMAND",
                "PONTE DE COMANDO", "COMMAND BRIDGE",
                "Console de navegação galáctica, decolagem para o Espaço 3D e mapa estelar planetário.",
                "Galactic navigation console, 3D Space launch and planetary star map.",
                new[] { "Mapa Estelar", "Espaço 3D", "Rota Orbital" },
                new[] { "Star Map", "3D Space", "Orbital Route" },
                "Textures/UI/MotherShip/deck_01_bridge",
                ""),
            new DeckCardMeta(
                2,
                "ENG", "ENG",
                "DECK 02 // ENGENHARIA", "DECK 02 // ENGINEERING",
                "SALA DE MÁQUINAS & OFICINA DO ANÃO", "ENGINE ROOM & DWARF WORKSHOP",
                "Oficina do Anão Ferreiro, forja de armas (+17), fusão de gemas, Reator Quântico e Save.",
                "Dwarf Blacksmith workshop, weapon forging (+17), gem fusion, Quantum Reactor and Save.",
                new[] { "Loja & Ferreiro", "Forja +17 & Gemas", "Terminal Save" },
                new[] { "Shop & Blacksmith", "Forge +17 & Gems", "Save Terminal" },
                "Textures/UI/MotherShip/deck_02_engineering",
                "violet"),
            new DeckCardMeta(
                3,
                "HAB", "HAB",
                "DECK 03 // HABITAÇÃO", "DECK 03 // QUARTERS",
                "COZINHA & QUARTOS DA TRIPULAÇÃO", "GALLEY & CREW QUARTERS",
                "Cozinha Cósmica para preparar pratos de buff e banquetes especiais, e Quarto do Capitão para dormir (100% HP/MP + Mundo dos Sonhos).",
                "Cosmic Galley to cook combat buff dishes and banquets, plus the Captain's Cabin to rest (100% HP/MP + Dream World).",
                new[] { "Cozinha & Receitas", "Dormir · Mundo dos Sonhos", "Descanso 100%" },
                new[] { "Kitchen & Recipes", "Sleep · Dream World", "100% Rest" },
                "Textures/UI/MotherShip/deck_03_habitation",
                "emerald"),
            // Deck 04: Hangar das Naves = cena própria Scene_Hangar_360 (a Nave-Mãe não tem hangar interno); o controlador da
            // Nave-Mãe trata o índice 4 entrando nessa cena e voltando para a Nave-Mãe.
            new DeckCardMeta(
                HangarDeckIndex,
                "HGR", "HGR",
                "DECK 04 // HANGAR", "DECK 04 // HANGAR",
                "HANGAR DAS NAVES", "SHIP HANGAR",
                "Hangar espacial 360°: arsenal e equipamentos da nave, preparação da frota e decolagem para o Espaço 3D.",
                "360° space hangar: ship arsenal and equipment, fleet prep and launch into 3D Space.",
                new[] { "Arsenal da Nave", "Equipar Nave", "Decolagem" },
                new[] { "Ship Arsenal", "Equip Ship", "Launch" },
                "Textures/UI/MotherShip/deck_04_hangar",
                "amber")
        };

        private static readonly string[] ConduitVariants =
        {
            "",        // 01 CMD -> 02 ENG (cyan)
            "violet",  // 02 ENG -> 03 HAB
            "emerald", // 03 HAB -> 04 HGR
            "amber"    // 04 HGR -> 05 ANX
        };

        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDocument;
        private PanelSettings _standalonePanelSettings;
        private StyleSheet _sheet;

        private VisualElement _backdrop;
        private VisualElement _shell;
        private VisualElement _window;
        private VisualElement _railNodesHost;
        private ScrollView _decksScroll;
        private VisualElement _decksStack;
        private Label _kickerLbl;
        private Label _titleLbl;
        private Label _subtitleLbl;
        private Label _posPillLbl;
        private Label _railHeaderLbl;
        private Label _railSyncLbl;
        private Label _footerSelectHintLbl;
        private Label _footerCloseHintLbl;
        private Label _footerSigLbl;
        private Button _closeBtn;

        private Action<int> _onSelectDeck;
        private Action _onClose;
        private Action _onTravelToAureaNexo;
        private int _currentDeck = 1;
        private bool _built;

        public bool IsReady => _built && _backdrop != null && _backdrop.parent != null;
        public bool IsOpen => IsReady && _backdrop.style.display == DisplayStyle.Flex;
        public VisualElement RootBackdrop => _backdrop;

        /// <summary>
        /// Inicialização recomendada: monta diretamente na raiz de <see cref="UIThemeAndPanelManager"/>
        /// e registra callback opcional de viagem direta para a Capital Áurea-Nexo.
        /// </summary>
        public void Initialize(
            UIThemeAndPanelManager uiTheme,
            Action<int> onSelectDeck,
            Action onClose,
            Action onTravelToAureaNexo)
        {
            _uiTheme = uiTheme != null
                ? uiTheme
                : (GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>());
            _onSelectDeck = onSelectDeck;
            _onClose = onClose;
            _onTravelToAureaNexo = onTravelToAureaNexo;
            EnsureBuilt();
            Hide();
        }

        /// <summary>Sobrecarga retrocompatível de 3 argumentos com <see cref="UIThemeAndPanelManager"/>.</summary>
        public void Initialize(UIThemeAndPanelManager uiTheme, Action<int> onSelectDeck, Action onClose)
        {
            Initialize(uiTheme, onSelectDeck, onClose, null);
        }

        /// <summary>Sobrecarga de 3 argumentos com callback de Áurea-Nexo e detecção automática do UIThemeAndPanelManager.</summary>
        public void Initialize(Action<int> onSelectDeck, Action onClose, Action onTravelToAureaNexo)
        {
            Initialize(null, onSelectDeck, onClose, onTravelToAureaNexo);
        }

        /// <summary>Sobrecarga retrocompatível de 2 argumentos: detecta automaticamente o UIThemeAndPanelManager da cena.</summary>
        public void Initialize(Action<int> onSelectDeck, Action onClose)
        {
            Initialize(null, onSelectDeck, onClose, null);
        }

        public void Open(int activeDeckIndex)
        {
            _currentDeck = Mathf.Clamp(activeDeckIndex, 1, DeckEntryCount);
            EnsureBuilt();
            if (_backdrop == null) return;

            RefreshContent();
            if (_decksScroll != null)
                _decksScroll.scrollOffset = Vector2.zero;

            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);

            if (_shell != null)
            {
                if (Application.isPlaying)
                {
                    _shell.AddToClassList("elev-shell--entering");
                    _shell.schedule.Execute(() => _shell?.RemoveFromClassList("elev-shell--entering")).ExecuteLater(16);
                }
                else
                {
                    _shell.RemoveFromClassList("elev-shell--entering");
                }
            }
        }

        public void Hide()
        {
            if (_backdrop != null)
            {
                _backdrop.style.display = DisplayStyle.None;
                UIInputBlocker.UnregisterPickArea(_backdrop);
            }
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

            // Fallback isolado (sem UIThemeAndPanelManager na cena):
            // CRITICO Unity 6 — o GameObject do UIDocument NUNCA pode ser filho de outro objeto com UIDocument.
            if (_standaloneDocGo == null)
            {
                _standaloneDocGo = new GameObject("MotherShipElevatorModal_UIDoc");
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
                _standalonePanelSettings.sortingOrder = 260;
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
                    var vt = evt.destinationPanel?.visualTree;
                    if (vt == null) return;
                    void Sync()
                    {
                        if (vt.layout.width > 10f && vt.layout.height > 10f)
                        {
                            standaloneRoot.style.width = vt.layout.width;
                            standaloneRoot.style.height = vt.layout.height;
                        }
                    }
                    vt.RegisterCallback<GeometryChangedEvent>(_ => Sync());
                    Sync();
                });
            }
            return standaloneRoot;
        }

        private void EnsureBuilt()
        {
            if (IsReady) return;

            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }
            _built = false;

            var root = ResolveHostRoot();
            if (root == null) return;

            if (_sheet == null)
                _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (_sheet != null && !root.styleSheets.Contains(_sheet))
                root.styleSheets.Add(_sheet);

            _backdrop = new VisualElement { name = "MotherShipElevatorBackdrop" };
            _backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            _backdrop.AddToClassList(SolidTextBackdrop.SkipClass);
            _backdrop.AddToClassList("elev-backdrop");
            _backdrop.pickingMode = PickingMode.Position;
            _backdrop.style.display = DisplayStyle.None;
            _backdrop.RegisterCallback<MouseDownEvent>(evt =>
            {
                if (evt.target == _backdrop)
                {
                    UIInputBlocker.SwallowPointer();
                    _onClose?.Invoke();
                    evt.StopPropagation();
                }
            });

            _shell = new VisualElement { name = "MotherShipElevatorShell" };
            _shell.AddToClassList(CosmicThemeApplier.SkipClass);
            _shell.AddToClassList(SolidTextBackdrop.SkipClass);
            _shell.AddToClassList("elev-shell");
            _backdrop.Add(_shell);

            _window = new VisualElement { name = "MotherShipElevatorWindow" };
            _window.AddToClassList(CosmicThemeApplier.SkipClass);
            _window.AddToClassList(SolidTextBackdrop.SkipClass);
            _window.AddToClassList("elev-window");
            _window.AddToClassList("elev-window--compact");
            _shell.Add(_window);

            // Feixe superior luminoso (ciano + violeta + ouro)
            var topBeam = new VisualElement { pickingMode = PickingMode.Ignore };
            topBeam.AddToClassList("elev-top-beam");
            var beamCyan = new VisualElement { pickingMode = PickingMode.Ignore };
            beamCyan.AddToClassList("elev-beam-cyan");
            var beamViolet = new VisualElement { pickingMode = PickingMode.Ignore };
            beamViolet.AddToClassList("elev-beam-violet");
            var beamGold = new VisualElement { pickingMode = PickingMode.Ignore };
            beamGold.AddToClassList("elev-beam-gold");
            topBeam.Add(beamCyan);
            topBeam.Add(beamViolet);
            topBeam.Add(beamGold);
            _window.Add(topBeam);

            BuildHeader(_window);
            BuildBody(_window);
            BuildFooter(_window);

            AddCornerBracket(_window, "elev-corner--tl");
            AddCornerBracket(_window, "elev-corner--tr");
            AddCornerBracket(_window, "elev-corner--bl");
            AddCornerBracket(_window, "elev-corner--br");

            root.Add(_backdrop);
            _built = true;
        }

        private void BuildHeader(VisualElement parent)
        {
            var header = new VisualElement();
            header.AddToClassList("elev-header");
            parent.Add(header);

            var headerLeft = new VisualElement();
            headerLeft.AddToClassList("elev-header-left");
            header.Add(headerLeft);

            var emblem = new VisualElement { pickingMode = PickingMode.Ignore };
            emblem.AddToClassList("elev-emblem");
            emblem.Add(CosmicUi.CosmicOurosIcon(50f, "elev_ouros_emblem"));
            headerLeft.Add(emblem);

            var titleCol = new VisualElement();
            titleCol.AddToClassList("elev-title-col");
            headerLeft.Add(titleCol);

            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("elev-kicker-row");
            var liveDot = new VisualElement { pickingMode = PickingMode.Ignore };
            liveDot.AddToClassList("elev-live-dot");
            kickerRow.Add(liveDot);
            _kickerLbl = new Label { pickingMode = PickingMode.Ignore };
            _kickerLbl.AddToClassList("elev-kicker");
            kickerRow.Add(_kickerLbl);
            titleCol.Add(kickerRow);

            _titleLbl = new Label { pickingMode = PickingMode.Ignore };
            _titleLbl.AddToClassList("elev-title");
            titleCol.Add(_titleLbl);

            _subtitleLbl = new Label { pickingMode = PickingMode.Ignore };
            _subtitleLbl.AddToClassList("elev-subtitle");
            titleCol.Add(_subtitleLbl);

            var headerRight = new VisualElement();
            headerRight.AddToClassList("elev-header-right");
            header.Add(headerRight);

            var posPill = new VisualElement { pickingMode = PickingMode.Ignore };
            posPill.AddToClassList("elev-pos-pill");
            var posDot = new VisualElement { pickingMode = PickingMode.Ignore };
            posDot.AddToClassList("elev-pos-dot");
            posPill.Add(posDot);
            _posPillLbl = new Label { pickingMode = PickingMode.Ignore };
            _posPillLbl.AddToClassList("elev-pos-label");
            posPill.Add(_posPillLbl);
            headerRight.Add(posPill);

            _closeBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _onClose?.Invoke();
            })
            {
                name = "MotherShipElevatorCloseBtn",
                text = ""
            };
            _closeBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            _closeBtn.AddToClassList(SolidTextBackdrop.SkipClass);
            _closeBtn.AddToClassList("elev-close-btn");

            var closeTex = CosmicTheme.LoadIcon(CloseIconResourcePath);
            if (closeTex != null)
            {
                var closeIcon = new Image
                {
                    name = "elev_close_png",
                    image = closeTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                closeIcon.AddToClassList("elev-close-icon");
                _closeBtn.Add(closeIcon);
            }
            else
            {
                _closeBtn.text = "X";
            }

            headerRight.Add(_closeBtn);
        }

        private void BuildBody(VisualElement parent)
        {
            var body = new VisualElement();
            body.AddToClassList("elev-body");
            parent.Add(body);

            var railCol = new VisualElement { name = "MotherShipElevatorRail" };
            railCol.AddToClassList("elev-rail-col");
            body.Add(railCol);

            _railHeaderLbl = new Label { pickingMode = PickingMode.Ignore };
            _railHeaderLbl.AddToClassList("elev-rail-header");
            railCol.Add(_railHeaderLbl);

            _railNodesHost = new VisualElement();
            _railNodesHost.AddToClassList("elev-rail-nodes");
            railCol.Add(_railNodesHost);

            var railFooter = new VisualElement { pickingMode = PickingMode.Ignore };
            railFooter.AddToClassList("elev-rail-footer");
            _railSyncLbl = new Label { pickingMode = PickingMode.Ignore };
            _railSyncLbl.AddToClassList("elev-rail-sync");
            railFooter.Add(_railSyncLbl);
            railCol.Add(railFooter);

            var rightCol = new VisualElement();
            rightCol.style.flexDirection = FlexDirection.Column;
            rightCol.style.flexGrow = 1;
            rightCol.style.flexShrink = 1;
            rightCol.style.minWidth = 0;
            rightCol.style.minHeight = 0;
            body.Add(rightCol);

            _decksScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "MotherShipElevatorDecksScroll",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto
            };
            _decksScroll.AddToClassList(CosmicThemeApplier.SkipClass);
            _decksScroll.AddToClassList(SolidTextBackdrop.SkipClass);
            _decksScroll.AddToClassList("elev-decks-scroll");
            rightCol.Add(_decksScroll);

            _decksStack = new VisualElement { name = "MotherShipElevatorDecksStack" };
            _decksStack.AddToClassList("elev-decks-stack");
            _decksScroll.Add(_decksStack);
        }

        private void BuildFooter(VisualElement parent)
        {
            var footer = new VisualElement();
            footer.AddToClassList("elev-footer");
            parent.Add(footer);

            var footerKeys = new VisualElement { pickingMode = PickingMode.Ignore };
            footerKeys.AddToClassList("elev-footer-keys");
            footer.Add(footerKeys);

            for (int k = 1; k <= TotalDestinationCount; k++)
            {
                var kc = new Label(k.ToString()) { pickingMode = PickingMode.Ignore };
                kc.AddToClassList("elev-keycap");
                footerKeys.Add(kc);
            }

            _footerSelectHintLbl = new Label { pickingMode = PickingMode.Ignore };
            _footerSelectHintLbl.AddToClassList("elev-footer-hint");
            footerKeys.Add(_footerSelectHintLbl);

            var escKeycap = new Label("ESC") { pickingMode = PickingMode.Ignore };
            escKeycap.AddToClassList("elev-keycap");
            escKeycap.AddToClassList("elev-keycap--esc");
            footerKeys.Add(escKeycap);

            _footerCloseHintLbl = new Label { pickingMode = PickingMode.Ignore };
            _footerCloseHintLbl.AddToClassList("elev-footer-hint");
            footerKeys.Add(_footerCloseHintLbl);

            _footerSigLbl = new Label { pickingMode = PickingMode.Ignore };
            _footerSigLbl.AddToClassList("elev-footer-sig");
            footer.Add(_footerSigLbl);
        }

        private static void AddCornerBracket(VisualElement parent, string cornerClass)
        {
            var corner = new VisualElement { pickingMode = PickingMode.Ignore };
            corner.AddToClassList("elev-corner");
            corner.AddToClassList(cornerClass);
            parent.Add(corner);
        }

        private void TriggerDeckSelection(int targetDeckIndex)
        {
            UIInputBlocker.SwallowPointer();
            if (targetDeckIndex == _currentDeck)
            {
                _onClose?.Invoke();
                return;
            }
            _onSelectDeck?.Invoke(targetDeckIndex);
        }

        private void TriggerDirectWarpToAureaNexo()
        {
            UIInputBlocker.SwallowPointer();
            if (_onTravelToAureaNexo != null)
            {
                _onTravelToAureaNexo.Invoke();
                return;
            }

            _onClose?.Invoke();
            var session = KharDunSceneRuntimeController.SharedPhase1Session;
            string activeScene = SceneManager.GetActiveScene().name;
            AureaNexoRuntimeController.ReturnSceneName = !string.IsNullOrEmpty(activeScene)
                ? activeScene
                : MotherShipFallbackScene;
            if (!MapTransitionLoadingController.TransitionToScene(
                    AureaNexoWorldData.SceneName,
                    AureaNexoWorldData.MapLoadingId,
                    session))
            {
                SceneManager.LoadScene(AureaNexoWorldData.SceneName);
            }
        }

        private DestinationViewData[] BuildDestinations(GameLanguage lang)
        {
            var destinations = new DestinationViewData[TotalDestinationCount];
            for (int i = 0; i < Decks.Length; i++)
            {
                var deck = Decks[i];
                bool isCurrent = deck.DeckIndex == _currentDeck;
                int tagCount = Mathf.Min(deck.TagsPt.Length, deck.TagsEn.Length);
                var tags = new string[tagCount];
                for (int t = 0; t < tagCount; t++)
                    tags[t] = LocalizationCatalog.T(deck.TagsPt[t], deck.TagsEn[t], lang);

                destinations[i] = new DestinationViewData(
                    deck.DeckIndex,
                    LocalizationCatalog.T(deck.ShortCodePt, deck.ShortCodeEn, lang),
                    LocalizationCatalog.T(deck.CodePt, deck.CodeEn, lang),
                    LocalizationCatalog.T(deck.TitlePt, deck.TitleEn, lang),
                    LocalizationCatalog.T(deck.DescPt, deck.DescEn, lang),
                    tags,
                    $"LVL 0{deck.DeckIndex}",
                    deck.ArtResourcePath,
                    null,
                    null,
                    deck.AccentVariant,
                    false,
                    isCurrent
                        ? LocalizationCatalog.T("CONVÉS ATUAL", "CURRENT DECK", lang)
                        : LocalizationCatalog.T("TELEPORTAR", "TELEPORT", lang),
                    isCurrent ? CurrentDeckIconPath : TeleportIconPath,
                    null);
            }

            destinations[AureaNexoEntryIndex - 1] = new DestinationViewData(
                AureaNexoEntryIndex,
                AureaNexoLocalizationCatalog.GetMotherShipElevatorAureaShortCode(lang),
                AureaNexoLocalizationCatalog.GetMotherShipElevatorAureaKicker(lang),
                AureaNexoLocalizationCatalog.GetMotherShipElevatorAureaCardTitle(lang),
                AureaNexoLocalizationCatalog.GetMotherShipTravelToAureaNexoHint(lang),
                AureaNexoLocalizationCatalog.GetMotherShipElevatorAureaTags(lang) ?? Array.Empty<string>(),
                AureaNexoLocalizationCatalog.GetMotherShipElevatorAureaBadge(lang),
                AureaNexoDeckArtPath,
                AureaNexoWorldData.LoadingBannerPath,
                AureaNexoIconFallbackPath,
                "gold",
                true,
                AureaNexoLocalizationCatalog.GetMotherShipElevatorAureaActionLabel(lang),
                AureaNexoCtaIconPath,
                LocalizationCatalog.T(
                    "Átrio do Soberano · Praça da Estrela",
                    "Sovereign Atrium · Star Plaza",
                    lang));

            return destinations;
        }

        private void RefreshContent()
        {
            if (_decksStack == null || _railNodesHost == null) return;
            var lang = GameSettingsManager.CurrentLanguage;

            _kickerLbl.text = LocalizationCatalog.T(
                "ANU-OS // TELETRANSPORTE QUÂNTICO ONLINE",
                "ANU-OS // QUANTUM TELEPORT ONLINE",
                lang);
            _titleLbl.text = LocalizationCatalog.T(
                "TELETRANSPORTE QUÂNTICO",
                "QUANTUM TELEPORT",
                lang);
            var dispFont = CosmicNameStyle.DisplayFont;
            if (dispFont != null)
                _titleLbl.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(dispFont));
            _subtitleLbl.text = LocalizationCatalog.T(
                "Selecione um destino da Nave-Mãe ou a Capital Áurea-Nexo para teletransporte instantâneo",
                "Select a MotherShip destination or the Capital Aurea-Nexo for instant teleport",
                lang);
            _posPillLbl.text = LocalizationCatalog.T(
                $"POSIÇÃO // DECK 0{_currentDeck}",
                $"LOCATION // DECK 0{_currentDeck}",
                lang);
            _railHeaderLbl.text = LocalizationCatalog.T("CONVESES", "DECKS", lang);
            _railSyncLbl.text = LocalizationCatalog.T("SYNC 100%", "SYNC 100%", lang);
            _footerSelectHintLbl.text = AureaNexoLocalizationCatalog.GetMotherShipElevatorFooterSelectHint(lang);
            _footerCloseHintLbl.text = LocalizationCatalog.T("Fechar", "Close", lang);
            _footerSigLbl.text = LocalizationCatalog.T(
                "NAVE-MÃE & ÁUREA-NEXO // TELETRANSPORTE QUÂNTICO",
                "MOTHERSHIP & AUREA-NEXO // QUANTUM TELEPORT",
                lang);

            if (_closeBtn != null)
                _closeBtn.tooltip = LocalizationCatalog.T("Fechar [ESC]", "Close [ESC]", lang);

            var destinations = BuildDestinations(lang);

            // 1. Trilho lateral vertical com 5 nós de peso igual (01 CMD .. 05 ANX)
            _railNodesHost.Clear();
            for (int i = 0; i < destinations.Length; i++)
            {
                var dest = destinations[i];
                bool isCurrent = !dest.IsAureaNexo && dest.Index == _currentDeck;
                _railNodesHost.Add(BuildRailNode(dest, isCurrent));

                if (i < destinations.Length - 1)
                {
                    var conduit = new VisualElement { pickingMode = PickingMode.Ignore };
                    conduit.AddToClassList("elev-rail-conduit");
                    string conduitVariant = i < ConduitVariants.Length ? ConduitVariants[i] : "";
                    if (!string.IsNullOrEmpty(conduitVariant))
                        conduit.AddToClassList($"elev-rail-conduit--{conduitVariant}");
                    _railNodesHost.Add(conduit);
                }
            }

            // 2. Cartões Obsidian AAA dos 5 destinos (Decks 01..04 + 05 Áurea-Nexo)
            _decksStack.Clear();
            for (int i = 0; i < destinations.Length; i++)
            {
                var dest = destinations[i];
                bool isCurrent = !dest.IsAureaNexo && dest.Index == _currentDeck;
                bool isLast = i == destinations.Length - 1;
                _decksStack.Add(BuildDestinationCard(dest, isCurrent, isLast));
            }

            // Aplica tradução de runtime apenas depois de preencher todos os 5 cards (incl. Áurea-Nexo).
            RuntimeEnglishTextTranslator.ApplyToVisualTree(_backdrop, lang);
        }

        private VisualElement BuildRailNode(DestinationViewData dest, bool isCurrent)
        {
            var node = new VisualElement { name = $"ElevatorRailNode_{dest.Index}" };
            node.AddToClassList(CosmicThemeApplier.SkipClass);
            node.AddToClassList(SolidTextBackdrop.SkipClass);
            node.AddToClassList("elev-rail-node");
            if (isCurrent)
                node.AddToClassList("elev-rail-node--active");
            else if (!string.IsNullOrEmpty(dest.AccentVariant))
                node.AddToClassList($"elev-rail-node--{dest.AccentVariant}");

            var numLbl = new Label($"0{dest.Index}") { pickingMode = PickingMode.Ignore };
            numLbl.AddToClassList("elev-rail-num");
            node.Add(numLbl);

            var shortLbl = new Label(dest.ShortCode) { pickingMode = PickingMode.Ignore };
            shortLbl.AddToClassList("elev-rail-code");
            node.Add(shortLbl);

            if (!string.IsNullOrEmpty(dest.ActionTooltip))
                node.tooltip = dest.ActionTooltip;

            int targetIndex = dest.Index;
            bool isAurea = dest.IsAureaNexo;
            node.RegisterCallback<ClickEvent>(evt =>
            {
                if (isAurea) TriggerDirectWarpToAureaNexo();
                else TriggerDeckSelection(targetIndex);
                evt.StopPropagation();
            });

            return node;
        }

        private VisualElement BuildDestinationCard(DestinationViewData dest, bool isCurrent, bool isLast)
        {
            string variant = isCurrent ? "active" : dest.AccentVariant;

            var card = new VisualElement { name = $"ElevatorDeckCard_{dest.Index}" };
            card.AddToClassList(CosmicThemeApplier.SkipClass);
            card.AddToClassList(SolidTextBackdrop.SkipClass);
            card.AddToClassList("elev-deck-card");
            if (isLast) card.AddToClassList("elev-deck-card--last");
            if (!string.IsNullOrEmpty(variant))
                card.AddToClassList($"elev-deck-card--{variant}");
            if (!string.IsNullOrEmpty(dest.ActionTooltip))
                card.tooltip = dest.ActionTooltip;

            // Lâmina vertical de destaque na borda esquerda
            var blade = new VisualElement { pickingMode = PickingMode.Ignore };
            blade.AddToClassList("elev-card-blade");
            if (!string.IsNullOrEmpty(variant))
                blade.AddToClassList($"elev-card-blade--{variant}");
            card.Add(blade);

            // Miniatura 3:2 com moldura + badge [1]..[5] + selo LVL 01..04 / 9 DIST
            card.Add(BuildThumbFrame(dest, variant));

            // Coluna central de telemetria, descrição e 3 tags
            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("elev-deck-info");

            var codeLbl = new Label(dest.Code) { pickingMode = PickingMode.Ignore };
            codeLbl.AddToClassList("elev-deck-code");
            if (!string.IsNullOrEmpty(variant))
                codeLbl.AddToClassList($"elev-deck-code--{variant}");
            info.Add(codeLbl);

            var nameLbl = new Label(dest.Title) { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("elev-deck-name");
            if (isCurrent) nameLbl.AddToClassList("elev-deck-name--active");
            info.Add(nameLbl);

            var descLbl = new Label(dest.Description) { pickingMode = PickingMode.Ignore };
            descLbl.AddToClassList("elev-deck-desc");
            info.Add(descLbl);

            var tagsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            tagsRow.AddToClassList("elev-deck-tags-row");
            for (int t = 0; t < dest.Tags.Length; t++)
            {
                var tagLbl = new Label(dest.Tags[t]) { pickingMode = PickingMode.Ignore };
                tagLbl.AddToClassList("elev-feature-tag");
                if (!string.IsNullOrEmpty(variant))
                    tagLbl.AddToClassList($"elev-feature-tag--{variant}");
                tagsRow.Add(tagLbl);
            }
            info.Add(tagsRow);
            card.Add(info);

            // Coluna direita: CTA pill (Card 5 usa Button dedicado MotherShipTravelAureaNexoBtn)
            var actionCol = new VisualElement { pickingMode = dest.IsAureaNexo ? PickingMode.Position : PickingMode.Ignore };
            actionCol.AddToClassList("elev-deck-action-col");

            Button dedicatedBtn = null;
            VisualElement ctaPill;
            if (dest.IsAureaNexo)
            {
                dedicatedBtn = new Button(TriggerDirectWarpToAureaNexo)
                {
                    name = "MotherShipTravelAureaNexoBtn",
                    text = ""
                };
                dedicatedBtn.AddToClassList(CosmicThemeApplier.SkipClass);
                dedicatedBtn.AddToClassList(SolidTextBackdrop.SkipClass);
                if (!string.IsNullOrEmpty(dest.ActionTooltip))
                    dedicatedBtn.tooltip = dest.ActionTooltip;
                dedicatedBtn.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
                ctaPill = dedicatedBtn;
            }
            else
            {
                ctaPill = new VisualElement { pickingMode = PickingMode.Ignore };
            }

            ctaPill.AddToClassList("elev-cta-pill");
            if (!string.IsNullOrEmpty(variant))
                ctaPill.AddToClassList($"elev-cta-pill--{variant}");
            ctaPill.style.flexDirection = FlexDirection.Row;
            ctaPill.style.alignItems = Align.Center;

            var ctaIcon = CosmicUi.CreateInlineImageIcon(dest.ActionIconPath, 14f, "elev_cta_icon");
            if (ctaIcon != null)
            {
                ctaIcon.style.marginRight = 5;
                ctaPill.Add(ctaIcon);
            }

            var ctaLbl = new Label(dest.ActionLabel) { pickingMode = PickingMode.Ignore };
            ctaLbl.AddToClassList("elev-cta-text");
            if (!string.IsNullOrEmpty(variant))
                ctaLbl.AddToClassList($"elev-cta-text--{variant}");
            ctaPill.Add(ctaLbl);

            actionCol.Add(ctaPill);
            card.Add(actionCol);

            int targetIndex = dest.Index;
            bool isAurea = dest.IsAureaNexo;
            card.RegisterCallback<ClickEvent>(evt =>
            {
                if (dedicatedBtn != null && evt.target is VisualElement ve && (ve == dedicatedBtn || dedicatedBtn.Contains(ve)))
                    return;

                if (isAurea) TriggerDirectWarpToAureaNexo();
                else TriggerDeckSelection(targetIndex);
                evt.StopPropagation();
            });

            return card;
        }

        private static VisualElement BuildThumbFrame(DestinationViewData dest, string variant)
        {
            var thumbFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            thumbFrame.AddToClassList("elev-deck-thumb-frame");
            if (!string.IsNullOrEmpty(variant))
                thumbFrame.AddToClassList($"elev-deck-thumb-frame--{variant}");

            Texture2D artTex = !string.IsNullOrEmpty(dest.ArtResourcePath)
                ? Resources.Load<Texture2D>(dest.ArtResourcePath)
                : null;
            if (artTex == null && !string.IsNullOrEmpty(dest.FallbackArtResourcePath))
                artTex = Resources.Load<Texture2D>(dest.FallbackArtResourcePath);

            if (artTex != null)
            {
                var img = new Image { image = artTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                img.AddToClassList("elev-deck-thumb-img");
                thumbFrame.Add(img);
            }
            else
            {
                var fallbackIcon = !string.IsNullOrEmpty(dest.FallbackIconResourcePath)
                    ? CosmicUi.CreateInlineImageIcon(dest.FallbackIconResourcePath, 42f, "aurea_warp_icon_fb")
                    : null;
                if (fallbackIcon != null)
                {
                    thumbFrame.Add(fallbackIcon);
                }
                else
                {
                    var ph = new Label($"{dest.ShortCode}\n0{dest.Index}") { pickingMode = PickingMode.Ignore };
                    ph.AddToClassList("elev-deck-thumb-fallback");
                    if (!string.IsNullOrEmpty(variant))
                        ph.AddToClassList($"elev-deck-thumb-fallback--{variant}");
                    thumbFrame.Add(ph);
                }
            }

            var keyPill = new Label($"[{dest.Index}]") { pickingMode = PickingMode.Ignore };
            keyPill.AddToClassList("elev-key-pill");
            if (!string.IsNullOrEmpty(variant))
                keyPill.AddToClassList($"elev-key-pill--{variant}");
            thumbFrame.Add(keyPill);

            var badgeTag = new Label(dest.BadgeText) { pickingMode = PickingMode.Ignore };
            badgeTag.AddToClassList("elev-lvl-tag");
            thumbFrame.Add(badgeTag);

            return thumbFrame;
        }
    }
}
