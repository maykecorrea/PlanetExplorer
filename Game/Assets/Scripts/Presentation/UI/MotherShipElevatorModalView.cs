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
    /// Modal Cyberpunk Futurístico Neon do Elevador Quântico da Nave-Mãe (UI Toolkit + MotherShipElevatorModal.uss).
    ///
    /// Arquitetura segura no Unity 6 UI Toolkit:
    /// - Monta diretamente na raiz compartilhada de <see cref="UIThemeAndPanelManager"/> (zero UIDocument aninhado,
    ///   eliminando o AssertionException <c>parentUI.panelSettings == value</c> que impedia a tecla [F] de abrir o modal).
    /// - Caso usado isoladamente sem UIThemeAndPanelManager, cria um UIDocument raiz fora da hierarquia pai.
    /// - Esquemático vertical holográfico do poço do elevador (01 · 02 · 03 · 04 Hangar) + 4 cards neon responsivos + botão X clean.
    /// - Suporte completo aos 7 idiomas via <see cref="LocalizationCatalog"/>.
    /// </summary>
    public sealed class MotherShipElevatorModalView : MonoBehaviour
    {
        public const string StyleSheetResourcePath = "UI/MotherShipElevatorModal";
        /// <summary>Índice do 4º item do teletransporte: Hangar das Naves (cena Scene_Hangar_360, não é um MotherShipDeckLevel).</summary>
        public const int HangarDeckIndex = 4;
        /// <summary>Total de entradas (conveses 1..3 + Hangar).</summary>
        public const int DeckEntryCount = 4;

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
            public readonly string AccentVariant; // "", "violet", "emerald"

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
            // Nave-Mãe trata o índice 4 entrando nessa cena e voltando para a Nave-Mãe. Arte: Textures/UI/MotherShip/deck_04_hangar
            // (arte pronta; o placeholder holográfico abaixo é só rede de segurança caso algum card fique sem textura).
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

        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDocument;
        private PanelSettings _standalonePanelSettings;
        private StyleSheet _sheet;

        private VisualElement _backdrop;
        private VisualElement _shell;
        private VisualElement _window;
        private VisualElement _railNodesHost;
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
        private VisualElement _aureaWarpStrip;
        private Label _aureaWarpTitleLbl;
        private Label _aureaWarpHintLbl;
        private Label _aureaWarpCtaLbl;

        private Action<int> _onSelectDeck;
        private Action _onClose;
        private int _currentDeck = 1;
        private bool _built;

        public bool IsReady => _built && _backdrop != null && _backdrop.parent != null;
        public bool IsOpen => IsReady && _backdrop.style.display == DisplayStyle.Flex;
        public VisualElement RootBackdrop => _backdrop;

        /// <summary>
        /// Inicialização recomendada: monta diretamente na raiz de <see cref="UIThemeAndPanelManager"/>,
        /// evitando qualquer <see cref="UIDocument"/> aninhado no Unity 6.
        /// </summary>
        public void Initialize(UIThemeAndPanelManager uiTheme, Action<int> onSelectDeck, Action onClose)
        {
            _uiTheme = uiTheme != null
                ? uiTheme
                : (GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>());
            _onSelectDeck = onSelectDeck;
            _onClose = onClose;
            EnsureBuilt();
            Hide();
        }

        /// <summary>Sobrecarga retrocompatível: detecta automaticamente o UIThemeAndPanelManager da cena.</summary>
        public void Initialize(Action<int> onSelectDeck, Action onClose)
        {
            Initialize(null, onSelectDeck, onClose);
        }

        public void Open(int activeDeckIndex)
        {
            _currentDeck = Mathf.Clamp(activeDeckIndex, 1, DeckEntryCount);
            EnsureBuilt();
            if (_backdrop == null) return;

            RefreshContent();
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
            // CRÍTICO Unity 6 — o GameObject do UIDocument NUNCA pode ser filho de outro objeto com UIDocument!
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
            if (DeckEntryCount > 3) _window.AddToClassList("elev-window--compact"); // 4 cards cabem em 1080p sem cortar o último
            _shell.Add(_window);

            // Feixe laser neon superior (ciano + violeta + ouro)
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

            // Cabeçalho futurístico
            var header = new VisualElement();
            header.AddToClassList("elev-header");
            _window.Add(header);

            var headerLeft = new VisualElement();
            headerLeft.AddToClassList("elev-header-left");
            header.Add(headerLeft);

            var emblem = new VisualElement { pickingMode = PickingMode.Ignore };
            emblem.AddToClassList("elev-emblem");
            emblem.Add(CosmicUi.CosmicOurosIcon(54f, "elev_ouros_emblem"));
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
            var closeIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/AureaNexo/icon_aurea_close", 22f, "elev_close_png");
            if (closeIcon != null) _closeBtn.Add(closeIcon);
            else _closeBtn.text = "X";
            headerRight.Add(_closeBtn);

            // Corpo em 2 colunas: Poço Holográfico (Esq) + 4 Cards Neon (Dir)
            var body = new VisualElement();
            body.AddToClassList("elev-body");
            _window.Add(body);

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
            body.Add(rightCol);

            _decksStack = new VisualElement { name = "MotherShipElevatorDecksStack" };
            _decksStack.AddToClassList("elev-decks-stack");
            rightCol.Add(_decksStack);

            // Faixa compacta de Dobra Orbital Direta para a Capital Aurea-Nexo (fora da contagem DeckEntryCount=4)
            _aureaWarpStrip = BuildAureaNexoDirectWarpStrip();
            rightCol.Add(_aureaWarpStrip);

            // Rodapé com keycaps e assinatura cyberpunk
            var footer = new VisualElement();
            footer.AddToClassList("elev-footer");
            _window.Add(footer);

            var footerKeys = new VisualElement { pickingMode = PickingMode.Ignore };
            footerKeys.AddToClassList("elev-footer-keys");
            footer.Add(footerKeys);

            for (int k = 1; k <= DeckEntryCount; k++)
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

            // 4 retículos neon nos cantos da janela
            AddCornerBracket(_window, "elev-corner--tl");
            AddCornerBracket(_window, "elev-corner--tr");
            AddCornerBracket(_window, "elev-corner--bl");
            AddCornerBracket(_window, "elev-corner--br");

            root.Add(_backdrop);
            _built = true;
        }

        private VisualElement BuildAureaNexoDirectWarpStrip()
        {
            var strip = new VisualElement { name = "MotherShipTravelAureaNexoBtn" };
            strip.AddToClassList(CosmicThemeApplier.SkipClass);
            strip.AddToClassList(SolidTextBackdrop.SkipClass);
            strip.pickingMode = PickingMode.Position;
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.alignItems = Align.Center;
            strip.style.marginTop = 8;
            strip.style.paddingLeft = 14;
            strip.style.paddingRight = 14;
            strip.style.paddingTop = 8;
            strip.style.paddingBottom = 8;
            strip.style.borderTopLeftRadius = strip.style.borderTopRightRadius = strip.style.borderBottomLeftRadius = strip.style.borderBottomRightRadius = 10;
            strip.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.96f);
            strip.style.borderTopWidth = strip.style.borderBottomWidth = strip.style.borderLeftWidth = strip.style.borderRightWidth = 1.5f;
            strip.style.borderTopColor = strip.style.borderLeftColor = new Color(0.95f, 0.79f, 0.42f, 0.78f);
            strip.style.borderBottomColor = strip.style.borderRightColor = new Color(0.21f, 0.88f, 1.00f, 0.65f);

            var thumb = new VisualElement { pickingMode = PickingMode.Ignore };
            thumb.style.width = 68;
            thumb.style.height = 44;
            thumb.style.flexShrink = 0;
            thumb.style.marginRight = 12;
            thumb.style.overflow = Overflow.Hidden;
            thumb.style.borderTopLeftRadius = thumb.style.borderTopRightRadius = thumb.style.borderBottomLeftRadius = thumb.style.borderBottomRightRadius = 6;
            thumb.style.borderTopWidth = thumb.style.borderBottomWidth = thumb.style.borderLeftWidth = thumb.style.borderRightWidth = 1f;
            thumb.style.borderTopColor = thumb.style.borderBottomColor = thumb.style.borderLeftColor = thumb.style.borderRightColor = new Color(0.95f, 0.79f, 0.42f, 0.75f);
            var bannerTex = Resources.Load<Texture2D>(AureaNexoWorldData.LoadingBannerPath);
            if (bannerTex != null)
            {
                var bannerImg = new Image { image = bannerTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                bannerImg.style.width = Length.Percent(100);
                bannerImg.style.height = Length.Percent(100);
                thumb.Add(bannerImg);
            }
            else
            {
                var fallbackIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/AureaNexo/icon_aurea_planet_hub", 34f, "aurea_warp_icon_fb");
                if (fallbackIcon != null) thumb.Add(fallbackIcon);
            }
            strip.Add(thumb);

            var hubIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/AureaNexo/icon_aurea_planet_hub", 26f, "aurea_warp_hub_icon");
            if (hubIcon != null)
            {
                hubIcon.style.marginRight = 10;
                strip.Add(hubIcon);
            }

            var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            textCol.style.flexGrow = 1;
            textCol.style.flexShrink = 1;
            textCol.style.minWidth = 0;
            textCol.style.marginRight = 12;

            _aureaWarpTitleLbl = new Label { pickingMode = PickingMode.Ignore };
            _aureaWarpTitleLbl.style.fontSize = 14;
            _aureaWarpTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _aureaWarpTitleLbl.style.color = new Color(1.00f, 0.89f, 0.56f, 1f);
            _aureaWarpTitleLbl.style.letterSpacing = 0.8f;
            _aureaWarpTitleLbl.style.marginTop = _aureaWarpTitleLbl.style.marginBottom = 0;
            textCol.Add(_aureaWarpTitleLbl);

            _aureaWarpHintLbl = new Label { pickingMode = PickingMode.Ignore };
            _aureaWarpHintLbl.style.fontSize = 11;
            _aureaWarpHintLbl.style.color = new Color(0.68f, 0.86f, 0.98f, 1f);
            _aureaWarpHintLbl.style.whiteSpace = WhiteSpace.Normal;
            _aureaWarpHintLbl.style.marginTop = 2;
            _aureaWarpHintLbl.style.marginBottom = 0;
            textCol.Add(_aureaWarpHintLbl);
            strip.Add(textCol);

            var ctaPill = new VisualElement { pickingMode = PickingMode.Ignore };
            ctaPill.style.flexDirection = FlexDirection.Row;
            ctaPill.style.alignItems = Align.Center;
            ctaPill.style.justifyContent = Justify.Center;
            ctaPill.style.flexShrink = 0;
            ctaPill.style.height = 34;
            ctaPill.style.paddingLeft = 14;
            ctaPill.style.paddingRight = 14;
            ctaPill.style.borderTopLeftRadius = ctaPill.style.borderTopRightRadius = ctaPill.style.borderBottomLeftRadius = ctaPill.style.borderBottomRightRadius = 8;
            ctaPill.style.backgroundColor = new Color(0.18f, 0.14f, 0.05f, 0.95f);
            ctaPill.style.borderTopWidth = ctaPill.style.borderBottomWidth = ctaPill.style.borderLeftWidth = ctaPill.style.borderRightWidth = 1.25f;
            ctaPill.style.borderTopColor = ctaPill.style.borderBottomColor = ctaPill.style.borderLeftColor = ctaPill.style.borderRightColor = new Color(0.95f, 0.79f, 0.42f, 0.92f);

            var ctaIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/AureaNexo/icon_aurea_docks", 16f, "aurea_warp_cta_icon");
            if (ctaIcon != null)
            {
                ctaIcon.style.marginRight = 6;
                ctaPill.Add(ctaIcon);
            }

            _aureaWarpCtaLbl = new Label { pickingMode = PickingMode.Ignore };
            _aureaWarpCtaLbl.style.fontSize = 11.5f;
            _aureaWarpCtaLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _aureaWarpCtaLbl.style.color = new Color(1.00f, 0.91f, 0.62f, 1f);
            _aureaWarpCtaLbl.style.letterSpacing = 1.0f;
            ctaPill.Add(_aureaWarpCtaLbl);
            strip.Add(ctaPill);

            strip.RegisterCallback<PointerEnterEvent>(_ =>
            {
                strip.style.backgroundColor = new Color(0.068f, 0.068f, 0.068f, 0.98f);
                strip.style.borderTopColor = strip.style.borderLeftColor = new Color(1.00f, 0.89f, 0.56f, 1f);
            });
            strip.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                strip.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.96f);
                strip.style.borderTopColor = strip.style.borderLeftColor = new Color(0.95f, 0.79f, 0.42f, 0.78f);
            });
            strip.RegisterCallback<ClickEvent>(evt =>
            {
                TriggerDirectWarpToAureaNexo();
                evt.StopPropagation();
            });
            return strip;
        }

        private void TriggerDirectWarpToAureaNexo()
        {
            UIInputBlocker.SwallowPointer();
            _onClose?.Invoke();
            var session = KharDunSceneRuntimeController.SharedPhase1Session;
            AureaNexoRuntimeController.ReturnSceneName = SceneManager.GetActiveScene().name;
            if (!MapTransitionLoadingController.TransitionToScene(
                    AureaNexoWorldData.SceneName,
                    AureaNexoWorldData.MapLoadingId,
                    session))
            {
                SceneManager.LoadScene(AureaNexoWorldData.SceneName);
            }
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
                "Selecione o convés da Nave-Mãe para teletransporte instantâneo",
                "Select a MotherShip deck for instant teleportation",
                lang);
            _posPillLbl.text = LocalizationCatalog.T(
                $"POSIÇÃO // DECK 0{_currentDeck}",
                $"LOCATION // DECK 0{_currentDeck}",
                lang);
            _railHeaderLbl.text = LocalizationCatalog.T("CONVESES", "DECKS", lang);
            _railSyncLbl.text = LocalizationCatalog.T("SYNC 100%", "SYNC 100%", lang);
            _footerSelectHintLbl.text = LocalizationCatalog.T("Selecionar Convés", "Select Deck", lang);
            _footerCloseHintLbl.text = LocalizationCatalog.T("Fechar", "Close", lang);
            _footerSigLbl.text = LocalizationCatalog.T(
                "NAVE-MÃE // TELETRANSPORTE QUÂNTICO",
                "MOTHERSHIP // QUANTUM TELEPORT",
                lang);

            if (_closeBtn != null)
                _closeBtn.tooltip = LocalizationCatalog.T("Fechar [ESC]", "Close [ESC]", lang);

            // 1. Esquemático vertical dos conveses do Teletransporte Quântico
            _railNodesHost.Clear();
            for (int i = 0; i < Decks.Length; i++)
            {
                var deck = Decks[i];
                bool isCurrent = deck.DeckIndex == _currentDeck;
                int targetDeck = deck.DeckIndex;

                var node = new VisualElement { name = $"ElevatorRailNode_{deck.DeckIndex}" };
                node.AddToClassList(CosmicThemeApplier.SkipClass);
                node.AddToClassList(SolidTextBackdrop.SkipClass);
                node.AddToClassList("elev-rail-node");
                if (isCurrent) node.AddToClassList("elev-rail-node--active");

                var numLbl = new Label($"0{deck.DeckIndex}") { pickingMode = PickingMode.Ignore };
                numLbl.AddToClassList("elev-rail-num");
                node.Add(numLbl);

                var shortLbl = new Label(LocalizationCatalog.T(deck.ShortCodePt, deck.ShortCodeEn, lang)) { pickingMode = PickingMode.Ignore };
                shortLbl.AddToClassList("elev-rail-code");
                node.Add(shortLbl);

                node.RegisterCallback<ClickEvent>(evt =>
                {
                    TriggerDeckSelection(targetDeck);
                    evt.StopPropagation();
                });

                _railNodesHost.Add(node);

                if (i < Decks.Length - 1)
                {
                    var conduit = new VisualElement { pickingMode = PickingMode.Ignore };
                    conduit.AddToClassList("elev-rail-conduit");
                    if (i == 1) conduit.AddToClassList("elev-rail-conduit--violet");
                    _railNodesHost.Add(conduit);
                }
            }

            // 2. Cartões Cyberpunk dos 3 conveses com prévia real 3D
            _decksStack.Clear();
            for (int i = 0; i < Decks.Length; i++)
            {
                var deck = Decks[i];
                bool isCurrent = deck.DeckIndex == _currentDeck;
                string variant = isCurrent ? "active" : deck.AccentVariant;

                var card = new VisualElement { name = $"ElevatorDeckCard_{deck.DeckIndex}" };
                card.AddToClassList(CosmicThemeApplier.SkipClass);
                card.AddToClassList(SolidTextBackdrop.SkipClass);
                card.AddToClassList("elev-deck-card");
                if (i == Decks.Length - 1) card.AddToClassList("elev-deck-card--last");
                if (!string.IsNullOrEmpty(variant))
                    card.AddToClassList($"elev-deck-card--{variant}");

                // Lâmina vertical neon na borda esquerda
                var blade = new VisualElement { pickingMode = PickingMode.Ignore };
                blade.AddToClassList("elev-card-blade");
                if (!string.IsNullOrEmpty(variant))
                    blade.AddToClassList($"elev-card-blade--{variant}");
                card.Add(blade);

                // Miniatura com moldura neon + badge [1]/[2]/[3] + tag LVL
                var thumbFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                thumbFrame.AddToClassList("elev-deck-thumb-frame");
                if (!string.IsNullOrEmpty(variant))
                    thumbFrame.AddToClassList($"elev-deck-thumb-frame--{variant}");

                var artTex = Resources.Load<Texture2D>(deck.ArtResourcePath);
                if (artTex != null)
                {
                    var img = new Image { image = artTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                    img.AddToClassList("elev-deck-thumb-img");
                    thumbFrame.Add(img);
                }
                else
                {
                    // Rede de segurança (todos os 4 decks têm arte): placeholder holográfico com o mesmo enquadramento, nunca um quadrado vazio.
                    var ph = new Label($"{deck.ShortCodePt}\n0{deck.DeckIndex}") { pickingMode = PickingMode.Ignore };
                    ph.AddToClassList("elev-deck-thumb-fallback");
                    if (!string.IsNullOrEmpty(variant))
                        ph.AddToClassList($"elev-deck-thumb-fallback--{variant}");
                    thumbFrame.Add(ph);
                }

                var keyPill = new Label($"[{deck.DeckIndex}]") { pickingMode = PickingMode.Ignore };
                keyPill.AddToClassList("elev-key-pill");
                if (!string.IsNullOrEmpty(variant))
                    keyPill.AddToClassList($"elev-key-pill--{variant}");
                thumbFrame.Add(keyPill);

                var lvlTag = new Label($"LVL 0{deck.DeckIndex}") { pickingMode = PickingMode.Ignore };
                lvlTag.AddToClassList("elev-lvl-tag");
                thumbFrame.Add(lvlTag);

                card.Add(thumbFrame);

                // Coluna de telemetria e descrição
                var info = new VisualElement { pickingMode = PickingMode.Ignore };
                info.AddToClassList("elev-deck-info");

                var codeLbl = new Label(LocalizationCatalog.T(deck.CodePt, deck.CodeEn, lang)) { pickingMode = PickingMode.Ignore };
                codeLbl.AddToClassList("elev-deck-code");
                if (!string.IsNullOrEmpty(variant))
                    codeLbl.AddToClassList($"elev-deck-code--{variant}");
                info.Add(codeLbl);

                var nameLbl = new Label(LocalizationCatalog.T(deck.TitlePt, deck.TitleEn, lang)) { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("elev-deck-name");
                if (isCurrent) nameLbl.AddToClassList("elev-deck-name--active");
                info.Add(nameLbl);

                var descLbl = new Label(LocalizationCatalog.T(deck.DescPt, deck.DescEn, lang)) { pickingMode = PickingMode.Ignore };
                descLbl.AddToClassList("elev-deck-desc");
                info.Add(descLbl);

                var tagsRow = new VisualElement { pickingMode = PickingMode.Ignore };
                tagsRow.AddToClassList("elev-deck-tags-row");
                int tagCount = Mathf.Min(deck.TagsPt.Length, deck.TagsEn.Length);
                for (int t = 0; t < tagCount; t++)
                {
                    var tagLbl = new Label(LocalizationCatalog.T(deck.TagsPt[t], deck.TagsEn[t], lang)) { pickingMode = PickingMode.Ignore };
                    tagLbl.AddToClassList("elev-feature-tag");
                    if (!string.IsNullOrEmpty(variant))
                        tagLbl.AddToClassList($"elev-feature-tag--{variant}");
                    tagsRow.Add(tagLbl);
                }
                info.Add(tagsRow);
                card.Add(info);

                // Coluna direita: CTA pill cyberpunk
                var actionCol = new VisualElement { pickingMode = PickingMode.Ignore };
                actionCol.AddToClassList("elev-deck-action-col");

                var ctaPill = new VisualElement { pickingMode = PickingMode.Ignore };
                ctaPill.AddToClassList("elev-cta-pill");
                if (!string.IsNullOrEmpty(variant))
                    ctaPill.AddToClassList($"elev-cta-pill--{variant}");

                ctaPill.style.flexDirection = FlexDirection.Row;
                ctaPill.style.alignItems = Align.Center;
                var ctaIcon = CosmicUi.CreateInlineImageIcon(
                    isCurrent ? "Textures/UI/AureaNexo/icon_aurea_check" : "Textures/UI/AureaNexo/icon_aurea_travel",
                    14f,
                    "elev_cta_icon");
                if (ctaIcon != null)
                {
                    ctaIcon.style.marginRight = 5;
                    ctaPill.Add(ctaIcon);
                }

                string ctaText = isCurrent
                    ? LocalizationCatalog.T("CONVÉS ATUAL", "CURRENT DECK", lang)
                    : LocalizationCatalog.T("TELEPORTAR", "TELEPORT", lang);
                var ctaLbl = new Label(ctaText) { pickingMode = PickingMode.Ignore };
                ctaLbl.AddToClassList("elev-cta-text");
                if (!string.IsNullOrEmpty(variant))
                    ctaLbl.AddToClassList($"elev-cta-text--{variant}");

                ctaPill.Add(ctaLbl);
                actionCol.Add(ctaPill);
                card.Add(actionCol);

                int targetDeckIndex = deck.DeckIndex;
                card.RegisterCallback<ClickEvent>(evt =>
                {
                    TriggerDeckSelection(targetDeckIndex);
                    evt.StopPropagation();
                });

                _decksStack.Add(card);
            }

            RuntimeEnglishTextTranslator.ApplyToVisualTree(_backdrop, lang);

            if (_aureaWarpTitleLbl != null)
                _aureaWarpTitleLbl.text = AureaNexoLocalizationCatalog.GetMotherShipTravelToAureaNexoButton(lang);
            if (_aureaWarpHintLbl != null)
                _aureaWarpHintLbl.text = AureaNexoLocalizationCatalog.GetMotherShipTravelToAureaNexoHint(lang);
            if (_aureaWarpCtaLbl != null)
                _aureaWarpCtaLbl.text = AureaNexoLocalizationCatalog.GetShortStationTag(AureaNexoStationKind.AstrolabeFastTravel, lang);
        }
    }
}
