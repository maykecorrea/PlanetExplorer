using System;
using PlanetDiscover.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal AAA do Elevador Quântico da Nave-Mãe (UI Toolkit + MotherShipElevatorModal.uss + CosmicUi/CosmicSkin):
    /// - Moldura chanfrada cósmica com aura neon ciano/dourada
    /// - 3 cartões de setor com miniatura real, selo de tecla [1]/[2]/[3], tags de serviços e destaque dourado no andar atual
    /// - Suporte completo aos 7 idiomas via LocalizationCatalog.
    /// </summary>
    public sealed class MotherShipElevatorModalView : MonoBehaviour
    {
        private readonly struct DeckCardMeta
        {
            public readonly int DeckIndex;
            public readonly string CodePt;
            public readonly string CodeEn;
            public readonly string TitlePt;
            public readonly string TitleEn;
            public readonly string DescPt;
            public readonly string DescEn;
            public readonly string[] TagsPt;
            public readonly string[] TagsEn;
            public readonly string ArtResourcePath;

            public DeckCardMeta(
                int deckIndex,
                string codePt, string codeEn,
                string titlePt, string titleEn,
                string descPt, string descEn,
                string[] tagsPt, string[] tagsEn,
                string artResourcePath)
            {
                DeckIndex = deckIndex;
                CodePt = codePt; CodeEn = codeEn;
                TitlePt = titlePt; TitleEn = titleEn;
                DescPt = descPt; DescEn = descEn;
                TagsPt = tagsPt; TagsEn = tagsEn;
                ArtResourcePath = artResourcePath;
            }
        }

        private static readonly DeckCardMeta[] Decks =
        {
            new DeckCardMeta(
                1,
                "DECK 01 · COMANDO", "DECK 01 · COMMAND",
                "PONTE DE COMANDO", "COMMAND BRIDGE",
                "Console de navegação galáctica, decolagem para o Espaço 3D e mapa estelar de 26 planetas.",
                "Galactic navigation console, 3D Space launch and 26-planet star map.",
                new[] { "Mapa Estelar", "Espaço 3D", "Viagem Planetária" },
                new[] { "Star Map", "3D Space", "Planetary Travel" },
                "Textures/UI/panels/bg_starmap_trade"),
            new DeckCardMeta(
                2,
                "DECK 02 · ENGENHARIA", "DECK 02 · ENGINEERING",
                "SALA DE MÁQUINAS & OFICINA DO ANÃO", "ENGINE ROOM & DWARF WORKSHOP",
                "Oficina do Anão Ferreiro, encantamento de armas (+11), fusão de gemas e terminal de Save.",
                "Dwarf Blacksmith workshop, weapon forging (+11), gem fusion and Save terminal.",
                new[] { "Loja & Ferreiro", "Forja & Gemas", "Terminal Save" },
                new[] { "Shop & Blacksmith", "Forge & Gems", "Save Terminal" },
                "Textures/UI/panels/bg_blacksmith_forge_modal"),
            new DeckCardMeta(
                3,
                "DECK 03 · HABITAÇÃO", "DECK 03 · QUARTERS",
                "COZINHA & QUARTOS DA TRIPULAÇÃO", "GALLEY & CREW QUARTERS",
                "Descanso completo nas cabines (recupera 100% HP/MP) e conversas com seus companheiros.",
                "Full cabin rest (restores 100% HP/MP) and conversations with your companions.",
                new[] { "Descanso 100%", "Tripulação", "Refeitório" },
                new[] { "100% Rest", "Crew Dialogues", "Galley" },
                "Textures/UI/panels/bg_classes_sanctuary")
        };

        private UIDocument _document;
        private VisualElement _backdrop;
        private VisualElement _window;
        private VisualElement _decksStack;
        private Label _kickerLbl;
        private Label _titleLbl;
        private Label _subtitleLbl;
        private Label _footerHintLbl;
        private Label _closeBtnLbl;

        private Action<int> _onSelectDeck;
        private Action _onClose;
        private int _currentDeck = 1;
        private bool _built;

        public bool IsOpen => _backdrop != null && _backdrop.style.display == DisplayStyle.Flex;

        public void Initialize(Action<int> onSelectDeck, Action onClose)
        {
            _onSelectDeck = onSelectDeck;
            _onClose = onClose;
            EnsureBuilt();
            Hide();
        }

        public void Open(int activeDeckIndex)
        {
            _currentDeck = Mathf.Clamp(activeDeckIndex, 1, 3);
            EnsureBuilt();
            RefreshContent();
            if (_backdrop != null)
                _backdrop.style.display = DisplayStyle.Flex;
            if (_window != null)
                CosmicUi.EnterAnimation(_window, delayMs: 0f, fromY: -14f);
        }

        public void Hide()
        {
            if (_backdrop != null)
                _backdrop.style.display = DisplayStyle.None;
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var docGo = new GameObject("MotherShipElevatorModal_UIDoc");
            docGo.transform.SetParent(transform, false);
            docGo.SetActive(false);
            _document = docGo.AddComponent<UIDocument>();

            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            var ps = sharedPs != null ? Instantiate(sharedPs) : ScriptableObject.CreateInstance<PanelSettings>();
            if (ps.themeStyleSheet == null)
            {
                var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defaultTheme != null) ps.themeStyleSheet = defaultTheme;
            }
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            ps.sortingOrder = 260;
            _document.panelSettings = ps;
            docGo.SetActive(true);

            var root = _document.rootVisualElement;
            if (root == null)
            {
                _built = false;
                return;
            }
            root.Clear();
            root.pickingMode = PickingMode.Ignore;

            var uss = Resources.Load<StyleSheet>("UI/MotherShipElevatorModal");
            if (uss != null) root.styleSheets.Add(uss);

            _backdrop = new VisualElement { name = "MotherShipElevatorBackdrop" };
            _backdrop.AddToClassList("elev-backdrop");
            _backdrop.style.display = DisplayStyle.None;
            _backdrop.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == _backdrop)
                    _onClose?.Invoke();
            });
            root.Add(_backdrop);

            _window = CosmicUi.Panel(CosmicTheme.Cyan, "MotherShipElevatorWindow");
            _window.AddToClassList("elev-window");
            var winSkin = CosmicSkin.Get(_window);
            if (winSkin != null)
            {
                winSkin.DeepObsidianFill = true;
                winSkin.Chamfer = CosmicTheme.ChamferPanel;
            }
            _backdrop.Add(_window);

            // Header
            var header = new VisualElement();
            header.AddToClassList("elev-header");
            _window.Add(header);

            var headerLeft = new VisualElement();
            headerLeft.AddToClassList("elev-header-left");
            header.Add(headerLeft);

            _kickerLbl = new Label();
            _kickerLbl.AddToClassList("elev-kicker");
            headerLeft.Add(_kickerLbl);

            _titleLbl = new Label();
            _titleLbl.AddToClassList("elev-title");
            headerLeft.Add(_titleLbl);

            _subtitleLbl = new Label();
            _subtitleLbl.AddToClassList("elev-subtitle");
            headerLeft.Add(_subtitleLbl);

            var closeBtn = CosmicUi.EnergyButton("FECHAR [ESC]", CosmicTheme.Life, () => _onClose?.Invoke(), height: 42f);
            closeBtn.AddToClassList("elev-close-btn");
            _closeBtnLbl = closeBtn.Q<Label>("BtnLabel");
            header.Add(closeBtn);

            var divider = CosmicUi.Divider(CosmicTheme.Gold, 10f);
            divider.style.marginBottom = 14;
            _window.Add(divider);

            _decksStack = new VisualElement();
            _decksStack.AddToClassList("elev-decks-stack");
            _window.Add(_decksStack);

            var footer = new VisualElement();
            footer.AddToClassList("elev-footer");
            _footerHintLbl = new Label();
            _footerHintLbl.AddToClassList("elev-footer-hint");
            footer.Add(_footerHintLbl);
            _window.Add(footer);
        }

        private void RefreshContent()
        {
            if (_decksStack == null) return;
            var lang = GameSettingsManager.CurrentLanguage;

            _kickerLbl.text = LocalizationCatalog.T("✦ NAVE-MÃE · TRANSPORTE INTERNO", "✦ MOTHERSHIP · INTERNAL TRANSPORT", lang);
            _titleLbl.text = LocalizationCatalog.T("ELEVADOR QUÂNTICO", "QUANTUM ELEVATOR", lang);
            _subtitleLbl.text = LocalizationCatalog.T("Selecione o andar desejado para deslocamento imediato", "Select a deck for immediate transit", lang);
            if (_closeBtnLbl != null)
                _closeBtnLbl.text = LocalizationCatalog.T("FECHAR [ESC]", "CLOSE [ESC]", lang);
            _footerHintLbl.text = LocalizationCatalog.T(
                "Atalhos rápidos: [1] Comando  ·  [2] Sala de Máquinas  ·  [3] Quartos  ·  [ESC] Fechar",
                "Quick shortcuts: [1] Command  ·  [2] Engine Room  ·  [3] Quarters  ·  [ESC] Close",
                lang);

            _decksStack.Clear();

            for (int i = 0; i < Decks.Length; i++)
            {
                var deck = Decks[i];
                bool isCurrent = deck.DeckIndex == _currentDeck;
                Color accent = isCurrent ? CosmicTheme.Gold : CosmicTheme.Cyan;

                var card = new VisualElement { name = $"ElevatorDeckCard_{deck.DeckIndex}" };
                card.AddToClassList("elev-deck-card");
                var cardSkin = CosmicSkin.Attach(card, isCurrent ? CosmicSurface.Panel : CosmicSurface.Badge, accent);
                cardSkin.Chamfer = CosmicTheme.ChamferButton;
                cardSkin.DeepObsidianFill = true;
                CosmicUi.AddHoverAura(card, pressScale: true);

                // Miniatura + Badge de tecla [1]/[2]/[3]
                var thumbFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                thumbFrame.AddToClassList("elev-deck-thumb-frame");
                if (isCurrent) thumbFrame.AddToClassList("elev-deck-thumb-frame-active");

                var artTex = Resources.Load<Texture2D>(deck.ArtResourcePath);
                if (artTex != null)
                {
                    var img = new Image { image = artTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                    img.AddToClassList("elev-deck-thumb-img");
                    thumbFrame.Add(img);
                }

                var keyPill = new Label($"[{deck.DeckIndex}]") { pickingMode = PickingMode.Ignore };
                keyPill.AddToClassList("elev-key-pill");
                if (isCurrent) keyPill.AddToClassList("elev-key-pill-active");
                thumbFrame.Add(keyPill);
                card.Add(thumbFrame);

                // Informações do setor
                var info = new VisualElement { pickingMode = PickingMode.Ignore };
                info.AddToClassList("elev-deck-info");

                var codeLbl = new Label(LocalizationCatalog.T(deck.CodePt, deck.CodeEn, lang)) { pickingMode = PickingMode.Ignore };
                codeLbl.AddToClassList("elev-deck-code");
                if (isCurrent) codeLbl.AddToClassList("elev-deck-code-active");
                info.Add(codeLbl);

                var nameLbl = new Label(LocalizationCatalog.T(deck.TitlePt, deck.TitleEn, lang)) { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("elev-deck-name");
                if (isCurrent) nameLbl.AddToClassList("elev-deck-name-active");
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
                    tagsRow.Add(tagLbl);
                }
                info.Add(tagsRow);
                card.Add(info);

                // Coluna direita: Selo ANDAR ATUAL ou botão IR PARA O ANDAR ▸
                var actionCol = new VisualElement { pickingMode = PickingMode.Ignore };
                actionCol.AddToClassList("elev-deck-action-col");

                if (isCurrent)
                {
                    var activeBadge = CosmicUi.Badge(
                        LocalizationCatalog.T("✦ ANDAR ATUAL", "✦ CURRENT DECK", lang),
                        CosmicTheme.Gold,
                        out _,
                        size: 12);
                    activeBadge.pickingMode = PickingMode.Ignore;
                    actionCol.Add(activeBadge);
                }
                else
                {
                    var goBadge = CosmicUi.Badge(
                        LocalizationCatalog.T("SELECIONAR ▸", "SELECT DECK ▸", lang),
                        CosmicTheme.Cyan,
                        out _,
                        size: 12);
                    goBadge.pickingMode = PickingMode.Ignore;
                    actionCol.Add(goBadge);
                }
                card.Add(actionCol);

                int targetDeckIndex = deck.DeckIndex;
                card.RegisterCallback<ClickEvent>(_ => _onSelectDeck?.Invoke(targetDeckIndex));

                _decksStack.Add(card);
            }
        }
    }
}
