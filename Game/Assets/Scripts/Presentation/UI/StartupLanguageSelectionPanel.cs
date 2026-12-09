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
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.BR,
            GameLanguage.EN,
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

        private readonly Dictionary<GameLanguage, VisualElement> _languageCards = new Dictionary<GameLanguage, VisualElement>();
        private readonly Dictionary<GameLanguage, VisualElement> _languageBadges = new Dictionary<GameLanguage, VisualElement>();
        private readonly Dictionary<GameLanguage, Label> _languageTitles = new Dictionary<GameLanguage, Label>();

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
            _card.style.width = 1280;
            _card.style.minHeight = 760;
            _card.style.maxWidth = Length.Percent(95);
            _card.style.maxHeight = Length.Percent(94);
            _card.style.flexDirection = FlexDirection.Column;
            _card.style.justifyContent = Justify.SpaceBetween;
            _card.style.alignItems = Align.Stretch;
            _card.style.paddingTop = 26;
            _card.style.paddingBottom = 26;
            _card.style.paddingLeft = 36;
            _card.style.paddingRight = 36;

            // Logo oficial (ou título cósmico com brilho caso a textura não esteja carregada)
            var logoTex = _ui.LoadPanelArt("logo_planet_discover_title");
            if (logoTex != null)
            {
                var logo = new Image { image = logoTex, scaleMode = ScaleMode.ScaleToFit };
                logo.style.height = 110;
                logo.style.width = Length.Percent(62);
                logo.style.alignSelf = Align.Center;
                logo.style.marginTop = 2;
                logo.style.marginBottom = 10;
                _card.Add(logo);
            }
            else
            {
                var brand = CosmicUi.Title("PLANET DISCOVER", CosmicTheme.Gold, 34);
                brand.style.unityTextAlign = TextAnchor.MiddleCenter;
                brand.style.marginTop = 2;
                brand.style.marginBottom = 10;
                _card.Add(brand);
            }

            var heading = CosmicUi.Title("SELECIONE SEU IDIOMA  ·  SELECT YOUR LANGUAGE", CosmicTheme.TextTitle, 21);
            heading.style.unityTextAlign = TextAnchor.MiddleCenter;
            heading.style.marginBottom = 10;
            _card.Add(heading);

            var topDivider = CosmicUi.Divider(CosmicTheme.Gold, 12f);
            topDivider.style.marginBottom = 20;
            _card.Add(topDivider);

            // Todos os 7 idiomas em cartões GRANDES E IGUAIS (bandeiras grandes idênticas: 88x58)
            var topRow = new VisualElement { name = "PrimaryLanguageRow" };
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.Center;
            topRow.style.alignItems = Align.Stretch;
            topRow.style.marginBottom = 16;

            for (int i = 0; i < 4; i++)
                topRow.Add(BuildUniformLanguageCard(AllLanguages[i]));
            _card.Add(topRow);

            var bottomRow = new VisualElement { name = "SecondaryLanguageRow" };
            bottomRow.style.flexDirection = FlexDirection.Row;
            bottomRow.style.justifyContent = Justify.Center;
            bottomRow.style.alignItems = Align.Stretch;
            bottomRow.style.marginBottom = 20;

            for (int i = 4; i < AllLanguages.Length; i++)
                bottomRow.Add(BuildUniformLanguageCard(AllLanguages[i]));
            _card.Add(bottomRow);

            // Faixa de status mostrando o vídeo de abertura vinculado ao idioma selecionado
            var statusBox = new VisualElement { name = "LinkedOpeningVideoBanner" };
            statusBox.style.minHeight = 46;
            statusBox.style.justifyContent = Justify.Center;
            statusBox.style.marginBottom = 18;
            CosmicUi.SetPadding(statusBox, 12f, 18f);
            var statusSkin = CosmicSkin.Attach(statusBox, CosmicSurface.Badge, CosmicTheme.Cyan);
            statusSkin.Chamfer = CosmicTheme.ChamferBadge;
            statusSkin.DeepObsidianFill = true;

            _statusLabel = new Label(OpeningVideoCatalog.GetOpeningLinkedStatus(SelectedLanguage))
            {
                name = "LinkedOpeningVideoLabel"
            };
            _statusLabel.style.fontSize = 14.5f;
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
                height: 60f);
            _confirmBtn.name = "BtnConfirmStartupLanguage";
            _confirmBtn.style.marginTop = 2;
            _confirmBtnLabel = _confirmBtn.Q<Label>("BtnLabel");
            _card.Add(_confirmBtn);

            _card.RegisterCallback<KeyDownEvent>(OnCardKeyDown);

            _panelRoot.Add(_card);
            _ui.RegisterPanel(ExclusivePanelId.LanguageSelection, _panelRoot);
        }

        private VisualElement BuildUniformLanguageCard(GameLanguage lang)
        {
            var card = new VisualElement { name = "LangCard_" + lang };
            card.focusable = true;
            card.style.width = 278;
            card.style.minHeight = 172;
            card.style.flexShrink = 0;
            card.style.flexDirection = FlexDirection.Column;
            card.style.alignItems = Align.Center;
            card.style.justifyContent = Justify.Center;
            card.style.marginLeft = 8;
            card.style.marginRight = 8;
            CosmicUi.SetPadding(card, 16f, 16f);
            var cardSkin = CosmicSkin.Attach(card, CosmicSurface.Badge, CosmicTheme.Cyan);
            cardSkin.Chamfer = CosmicTheme.ChamferButton;
            cardSkin.DeepObsidianFill = true;
            CosmicUi.AddHoverAura(card, pressScale: true);

            var badge = CosmicUi.Badge(OpeningVideoCatalog.GetLanguageBadgeCode(lang), CosmicTheme.Cyan, out _, size: 12);
            badge.style.marginBottom = 10;
            badge.pickingMode = PickingMode.Ignore;
            card.Add(badge);

            // TODAS as 7 bandeiras GRANDES E IGUAIS (88x58 px)
            var flag = LanguageFlagIcons.CreateToolkitFlag(lang, width: 88f, height: 58f, marginRight: 0f);
            flag.style.marginBottom = 10;
            card.Add(flag);

            string displayName = lang == GameLanguage.AR
                ? "Arabic (UAE)"
                : OpeningVideoCatalog.GetLanguageNativeName(lang);

            var title = new Label(displayName)
            {
                name = "LangCardTitle_" + lang,
                pickingMode = PickingMode.Ignore
            };
            title.style.fontSize = 18;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = CosmicTheme.TextTitle;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.whiteSpace = WhiteSpace.Normal;
            card.Add(title);

            card.RegisterCallback<ClickEvent>(evt =>
            {
                SelectLanguage(lang);
                if (evt.clickCount >= 2) ConfirmSelection();
            });

            _languageCards[lang] = card;
            _languageBadges[lang] = badge;
            _languageTitles[lang] = title;
            return card;
        }

        private void RefreshSelectionVisuals()
        {
            foreach (var kv in _languageCards)
            {
                bool active = kv.Key == SelectedLanguage;
                Color accent = active ? CosmicTheme.Gold : CosmicTheme.Cyan;
                var skin = CosmicSkin.Get(kv.Value);
                if (skin != null)
                {
                    skin.Surface = active ? CosmicSurface.Panel : CosmicSurface.Badge;
                    skin.Accent = accent;
                    skin.Chamfer = CosmicTheme.ChamferButton;
                    skin.GlowPad = active ? 8f : 4f;
                    skin.DeepObsidianFill = true;
                }
                if (_languageBadges.TryGetValue(kv.Key, out var badge))
                    CosmicUi.RecolorBadge(badge, accent);
                if (_languageTitles.TryGetValue(kv.Key, out var title))
                {
                    title.style.color = active ? CosmicTheme.Gold : CosmicTheme.TextTitle;
                    title.style.textShadow = active ? CosmicUi.Glow(CosmicTheme.Gold, 4f, 0.45f) : default;
                }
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
                int idx = Array.IndexOf(AllLanguages, SelectedLanguage);
                int prev = idx <= 0 ? AllLanguages.Length - 1 : idx - 1;
                SelectLanguage(AllLanguages[prev]);
            }
            else if (evt.keyCode == KeyCode.RightArrow)
            {
                evt.StopPropagation();
                int idx = Array.IndexOf(AllLanguages, SelectedLanguage);
                int next = idx < 0 || idx >= AllLanguages.Length - 1 ? 0 : idx + 1;
                SelectLanguage(AllLanguages[next]);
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
