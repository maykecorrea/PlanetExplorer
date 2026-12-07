using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Tela de seleção de idioma exibida logo na abertura do Planet Discover.
    /// Construída nativamente com o sistema neon único (<see cref="CosmicUi"/> / <see cref="CosmicSkin"/> / <see cref="CosmicTheme"/>):
    /// chanfrada, com aura, energia, fundo cósmico, escala de padding 8/12/16 e suporte estático ao modo leve.
    /// Ao confirmar o idioma, persiste em <see cref="GameSettingsManager"/> e dispara o vídeo de abertura vinculado ao idioma.
    /// </summary>
    public sealed class StartupLanguageSelectionPanel : MonoBehaviour
    {
        private static readonly GameLanguage[] SecondaryLanguages =
        {
            GameLanguage.PT,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        private UIThemeAndPanelManager _ui;
        private VisualElement _panelRoot;
        private VisualElement _card;
        private Label _statusLabel;
        private Button _confirmBtn;
        private Label _confirmBtnLabel;

        private readonly Dictionary<GameLanguage, VisualElement> _primaryCards = new Dictionary<GameLanguage, VisualElement>();
        private readonly Dictionary<GameLanguage, VisualElement> _primaryBadges = new Dictionary<GameLanguage, VisualElement>();
        private readonly Dictionary<GameLanguage, Label> _primaryTitles = new Dictionary<GameLanguage, Label>();
        private readonly Dictionary<GameLanguage, VisualElement> _secondaryChips = new Dictionary<GameLanguage, VisualElement>();
        private readonly Dictionary<GameLanguage, Label> _secondaryLabels = new Dictionary<GameLanguage, Label>();

        public GameLanguage SelectedLanguage { get; private set; } = GameLanguage.BR;
        public VisualElement PanelRoot => _panelRoot;
        public VisualElement ModalCard => _card;
        public Button ConfirmButton => _confirmBtn;
        public string LinkedVideoStatusText => _statusLabel != null ? _statusLabel.text : string.Empty;

        public event Action<GameLanguage> OnLanguageConfirmed;

        public void Initialize(UIThemeAndPanelManager uiManager)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();
            GameSettingsManager.EnsureLoaded();
            SelectedLanguage = GameSettingsManager.CurrentLanguage;

            BuildPanel();
            RefreshSelectionVisuals();
        }

        public void Open()
        {
            if (_ui == null) return;
            GameSettingsManager.EnsureLoaded();
            SelectedLanguage = GameSettingsManager.CurrentLanguage;
            RefreshSelectionVisuals();
            _ui.OpenExclusive(ExclusivePanelId.LanguageSelection);
            if (_card != null) CosmicUi.EnterAnimation(_card, delayMs: 0f, fromY: -18f);
            _card?.Focus();
        }

        public void SelectLanguage(GameLanguage language)
        {
            SelectedLanguage = language;
            GameSettingsManager.SetLanguage(language);
            RefreshSelectionVisuals();
        }

        public void ConfirmSelection()
        {
            GameSettingsManager.SetLanguage(SelectedLanguage);
            OnLanguageConfirmed?.Invoke(SelectedLanguage);
        }

        private void BuildPanel()
        {
            _panelRoot = new VisualElement { name = "StartupLanguageSelectionRoot" };
            _panelRoot.style.position = Position.Absolute;
            _panelRoot.style.left = 0;
            _panelRoot.style.top = 0;
            _panelRoot.style.right = 0;
            _panelRoot.style.bottom = 0;
            _panelRoot.style.justifyContent = Justify.Center;
            _panelRoot.style.alignItems = Align.Center;
            _panelRoot.style.backgroundColor = CosmicTheme.Void;

            Texture2D bgTex = LoadBackdropArt();
            if (bgTex != null)
            {
                _panelRoot.style.backgroundImage = new StyleBackground(bgTex);
                _panelRoot.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }

            // Véu espacial bem escuro para manter contraste preto profundo e legibilidade AAA do painel central
            var scrim = new VisualElement { name = "LanguageBackdropScrim", pickingMode = PickingMode.Ignore };
            scrim.style.position = Position.Absolute;
            scrim.style.left = 0;
            scrim.style.top = 0;
            scrim.style.right = 0;
            scrim.style.bottom = 0;
            scrim.style.backgroundColor = new Color(0.005f, 0.007f, 0.016f, 0.88f);
            _panelRoot.Add(scrim);

            _card = CosmicUi.Panel(CosmicTheme.Cyan, "StartupLanguageCard");
            var cardSkin = CosmicSkin.Get(_card);
            if (cardSkin != null) cardSkin.DeepObsidianFill = true;
            _card.focusable = true;
            _card.style.width = 860;
            _card.style.minHeight = 640;
            _card.style.maxWidth = Length.Percent(94);
            _card.style.maxHeight = Length.Percent(92);
            _card.style.flexDirection = FlexDirection.Column;
            _card.style.justifyContent = Justify.SpaceBetween;
            _card.style.alignItems = Align.Stretch;
            _card.style.paddingTop = 28;
            _card.style.paddingBottom = 26;
            _card.style.paddingLeft = 32;
            _card.style.paddingRight = 32;

            // Logo oficial (ou título cósmico com brilho caso a textura não esteja carregada)
            var logoTex = _ui.LoadPanelArt("logo_planet_discover_title");
            if (logoTex != null)
            {
                var logo = new Image { image = logoTex, scaleMode = ScaleMode.ScaleToFit };
                logo.style.height = 96;
                logo.style.width = Length.Percent(70);
                logo.style.alignSelf = Align.Center;
                logo.style.marginTop = 4;
                logo.style.marginBottom = 14;
                _card.Add(logo);
            }
            else
            {
                var brand = CosmicUi.Title("PLANET DISCOVER", CosmicTheme.Gold, 30);
                brand.style.unityTextAlign = TextAnchor.MiddleCenter;
                brand.style.marginTop = 4;
                brand.style.marginBottom = 14;
                _card.Add(brand);
            }

            var heading = CosmicUi.Title("SELECIONE SEU IDIOMA  ·  SELECT YOUR LANGUAGE", CosmicTheme.TextTitle, 19);
            heading.style.unityTextAlign = TextAnchor.MiddleCenter;
            heading.style.marginBottom = 12;
            _card.Add(heading);

            var topDivider = CosmicUi.Divider(CosmicTheme.Gold, 12f);
            topDivider.style.marginBottom = 22;
            _card.Add(topDivider);

            // Cartões principais em destaque: Português (BR) e English (EN)
            var primaryRow = new VisualElement { name = "PrimaryLanguageRow" };
            primaryRow.style.flexDirection = FlexDirection.Row;
            primaryRow.style.justifyContent = Justify.SpaceBetween;
            primaryRow.style.marginBottom = 24;

            primaryRow.Add(BuildPrimaryLanguageCard(GameLanguage.BR, marginRight: 18f));
            primaryRow.Add(BuildPrimaryLanguageCard(GameLanguage.EN, marginRight: 0f));
            _card.Add(primaryRow);

            // Demais idiomas suportados pelo jogo
            var otherHeader = new Label("OUTROS IDIOMAS  ·  OTHER LANGUAGES");
            otherHeader.style.fontSize = CosmicTheme.FontSmall;
            otherHeader.style.letterSpacing = 1.6f;
            otherHeader.style.color = CosmicTheme.TextMuted;
            otherHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            otherHeader.style.unityTextAlign = TextAnchor.MiddleCenter;
            otherHeader.style.marginBottom = 12;
            _card.Add(otherHeader);

            var secondaryRow = new VisualElement { name = "SecondaryLanguageRow" };
            secondaryRow.style.flexDirection = FlexDirection.Row;
            secondaryRow.style.flexWrap = Wrap.Wrap;
            secondaryRow.style.justifyContent = Justify.Center;
            secondaryRow.style.marginBottom = 20;

            for (int i = 0; i < SecondaryLanguages.Length; i++)
                secondaryRow.Add(BuildSecondaryLanguageChip(SecondaryLanguages[i]));
            _card.Add(secondaryRow);

            // Faixa de status mostrando o vídeo de abertura vinculado ao idioma selecionado
            var statusBox = new VisualElement { name = "LinkedOpeningVideoBanner" };
            statusBox.style.minHeight = 44;
            statusBox.style.justifyContent = Justify.Center;
            statusBox.style.marginBottom = 22;
            CosmicUi.SetPadding(statusBox, 12f, 18f);
            var statusSkin = CosmicSkin.Attach(statusBox, CosmicSurface.Badge, CosmicTheme.Cyan);
            statusSkin.Chamfer = CosmicTheme.ChamferBadge;
            statusSkin.DeepObsidianFill = true;

            _statusLabel = new Label(OpeningVideoCatalog.GetOpeningLinkedStatus(SelectedLanguage))
            {
                name = "LinkedOpeningVideoLabel"
            };
            _statusLabel.style.fontSize = 13.5f;
            _statusLabel.style.color = CosmicTheme.TextBody;
            _statusLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _statusLabel.style.whiteSpace = WhiteSpace.Normal;
            statusBox.Add(_statusLabel);
            _card.Add(statusBox);

            // Botão principal de confirmação com energia dourada
            _confirmBtn = CosmicUi.EnergyButton(
                OpeningVideoCatalog.GetConfirmButtonLabel(SelectedLanguage),
                CosmicTheme.Gold,
                ConfirmSelection,
                height: 56f);
            _confirmBtn.name = "BtnConfirmStartupLanguage";
            _confirmBtn.style.marginTop = 2;
            _confirmBtnLabel = _confirmBtn.Q<Label>("BtnLabel");
            _card.Add(_confirmBtn);

            _card.RegisterCallback<KeyDownEvent>(OnCardKeyDown);

            _panelRoot.Add(_card);
            _ui.RegisterPanel(ExclusivePanelId.LanguageSelection, _panelRoot);
        }

        private VisualElement BuildPrimaryLanguageCard(GameLanguage lang, float marginRight)
        {
            var card = new VisualElement { name = "LangCard_" + lang };
            card.focusable = true;
            card.style.flexGrow = 1;
            card.style.flexBasis = 0;
            card.style.flexDirection = FlexDirection.Column;
            card.style.alignItems = Align.Center;
            card.style.justifyContent = Justify.Center;
            card.style.minHeight = 160;
            card.style.marginRight = marginRight;
            CosmicUi.SetPadding(card, 22f, 20f);
            var primarySkin = CosmicSkin.Attach(card, CosmicSurface.Badge, CosmicTheme.Cyan);
            primarySkin.Chamfer = CosmicTheme.ChamferButton;
            primarySkin.DeepObsidianFill = true;
            CosmicUi.AddHoverAura(card, pressScale: true);

            var badge = CosmicUi.Badge(OpeningVideoCatalog.GetLanguageBadgeCode(lang), CosmicTheme.Cyan, out _, size: 12);
            badge.style.marginBottom = 12;
            badge.pickingMode = PickingMode.Ignore;
            card.Add(badge);

            var titleRow = new VisualElement
            {
                name = "LangCardTitleRow_" + lang,
                pickingMode = PickingMode.Ignore
            };
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;
            titleRow.style.justifyContent = Justify.Center;
            titleRow.style.marginBottom = 8;

            var flag = LanguageFlagIcons.CreateToolkitFlag(lang, width: 34f, height: 23f, marginRight: 10f);
            titleRow.Add(flag);

            var title = new Label(OpeningVideoCatalog.GetLanguageNativeName(lang))
            {
                name = "LangCardTitle_" + lang,
                pickingMode = PickingMode.Ignore
            };
            title.style.fontSize = 20;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = CosmicTheme.TextTitle;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 0;
            titleRow.Add(title);
            card.Add(titleRow);

            var desc = new Label(OpeningVideoCatalog.GetLanguageVideoSummary(lang))
            {
                pickingMode = PickingMode.Ignore
            };
            desc.style.fontSize = 12.5f;
            desc.style.color = CosmicTheme.TextMuted;
            desc.style.unityTextAlign = TextAnchor.MiddleCenter;
            desc.style.whiteSpace = WhiteSpace.Normal;
            card.Add(desc);

            card.RegisterCallback<ClickEvent>(evt =>
            {
                SelectLanguage(lang);
                if (evt.clickCount >= 2) ConfirmSelection();
            });

            _primaryCards[lang] = card;
            _primaryBadges[lang] = badge;
            _primaryTitles[lang] = title;
            return card;
        }

        private VisualElement BuildSecondaryLanguageChip(GameLanguage lang)
        {
            var chip = new VisualElement { name = "LangChip_" + lang };
            chip.focusable = true;
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.justifyContent = Justify.Center;
            chip.style.minWidth = 128;
            chip.style.marginLeft = 5;
            chip.style.marginRight = 5;
            chip.style.marginBottom = 10;
            CosmicUi.SetPadding(chip, 10f, 14f);
            var chipSkin = CosmicSkin.Attach(chip, CosmicSurface.Badge, CosmicTheme.Cyan);
            chipSkin.Chamfer = CosmicTheme.ChamferBadge;
            chipSkin.DeepObsidianFill = true;
            CosmicUi.AddHoverAura(chip, pressScale: true);

            var flag = LanguageFlagIcons.CreateToolkitFlag(lang, width: 24f, height: 16f, marginRight: 8f);
            chip.Add(flag);

            var lbl = new Label($"{OpeningVideoCatalog.GetLanguageBadgeCode(lang)} · {OpeningVideoCatalog.GetLanguageNativeName(lang)}")
            {
                pickingMode = PickingMode.Ignore
            };
            lbl.style.fontSize = CosmicTheme.FontSmall;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = CosmicTheme.TextBody;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            chip.Add(lbl);

            chip.RegisterCallback<ClickEvent>(evt =>
            {
                SelectLanguage(lang);
                if (evt.clickCount >= 2) ConfirmSelection();
            });

            _secondaryChips[lang] = chip;
            _secondaryLabels[lang] = lbl;
            return chip;
        }

        private void RefreshSelectionVisuals()
        {
            foreach (var kv in _primaryCards)
            {
                bool active = kv.Key == SelectedLanguage;
                Color accent = active ? CosmicTheme.Gold : CosmicTheme.Cyan;
                var skin = CosmicSkin.Get(kv.Value);
                if (skin != null)
                {
                    skin.Surface = active ? CosmicSurface.Panel : CosmicSurface.Badge;
                    skin.Accent = accent;
                    skin.Chamfer = CosmicTheme.ChamferButton;
                }
                if (_primaryBadges.TryGetValue(kv.Key, out var badge))
                    CosmicUi.RecolorBadge(badge, accent);
                if (_primaryTitles.TryGetValue(kv.Key, out var title))
                {
                    title.style.color = active ? CosmicTheme.Gold : CosmicTheme.TextTitle;
                    title.style.textShadow = active ? CosmicUi.Glow(CosmicTheme.Gold, 6f, 0.7f) : default;
                }
            }

            foreach (var kv in _secondaryChips)
            {
                bool active = kv.Key == SelectedLanguage;
                Color accent = active ? CosmicTheme.Gold : CosmicTheme.Cyan;
                var skin = CosmicSkin.Get(kv.Value);
                if (skin != null)
                {
                    skin.Surface = active ? CosmicSurface.Energy : CosmicSurface.Badge;
                    skin.Accent = accent;
                    skin.Chamfer = CosmicTheme.ChamferBadge;
                }
                if (_secondaryLabels.TryGetValue(kv.Key, out var lbl))
                    lbl.style.color = active ? CosmicTheme.TextOnGold : CosmicTheme.TextBody;
            }

            if (_statusLabel != null)
                _statusLabel.text = OpeningVideoCatalog.GetOpeningLinkedStatus(SelectedLanguage);
            if (_confirmBtnLabel != null)
                _confirmBtnLabel.text = OpeningVideoCatalog.GetConfirmButtonLabel(SelectedLanguage);
        }

        private void OnCardKeyDown(KeyDownEvent evt)
        {
            if (_ui == null || _ui.ActivePanel != ExclusivePanelId.LanguageSelection) return;
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                evt.StopPropagation();
                ConfirmSelection();
            }
            else if (evt.keyCode == KeyCode.LeftArrow)
            {
                evt.StopPropagation();
                SelectLanguage(GameLanguage.BR);
            }
            else if (evt.keyCode == KeyCode.RightArrow)
            {
                evt.StopPropagation();
                SelectLanguage(GameLanguage.EN);
            }
        }

        private Texture2D LoadBackdropArt()
        {
            if (_ui == null) return null;
            return _ui.LoadPanelArt("bg_login_title_planet_discover")
                   ?? _ui.LoadPanelArt("bg_login_cosmic")
                   ?? _ui.LoadPanelArt("bg_login_epic");
        }
    }
}
