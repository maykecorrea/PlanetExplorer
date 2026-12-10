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
        private readonly Dictionary<GameLanguage, Label> _languageBadgeLabels = new Dictionary<GameLanguage, Label>();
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
            if (_card != null) CosmicUi.EnterAnimation(_card, delayMs: 0f, fromY: -12f);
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

            // Véu escuro limpo para contraste nítido sem poluição visual
            var scrim = new VisualElement { name = "LanguageBackdropScrim", pickingMode = PickingMode.Ignore };
            scrim.style.position = Position.Absolute;
            scrim.style.left = 0;
            scrim.style.top = 0;
            scrim.style.right = 0;
            scrim.style.bottom = 0;
            scrim.style.backgroundColor = new Color(0.008f, 0.011f, 0.022f, 0.90f);
            _panelRoot.Add(scrim);

            // Cartão central minimalista (vidro obsidiana limpo + borda fina neutra, sem aura neon)
            _card = CosmicUi.Panel(new Color(0.56f, 0.65f, 0.78f, 0.75f), "StartupLanguageCard");
            var cardSkin = CosmicSkin.Get(_card);
            if (cardSkin != null)
            {
                cardSkin.DeepObsidianFill = true;
                cardSkin.GlowPad = 0f;
                cardSkin.Chamfer = 10f;
            }
            _card.focusable = true;
            _card.style.width = 1240;
            _card.style.minHeight = 740;
            _card.style.maxWidth = Length.Percent(94);
            _card.style.maxHeight = Length.Percent(93);
            _card.style.flexDirection = FlexDirection.Column;
            _card.style.justifyContent = Justify.SpaceBetween;
            _card.style.alignItems = Align.Stretch;
            _card.style.paddingTop = 28;
            _card.style.paddingBottom = 28;
            _card.style.paddingLeft = 38;
            _card.style.paddingRight = 38;

            // Logo oficial (proporção nativa preservada via Contain, sem achatar)
            var logoTex = _ui.LoadPanelArt("logo_planet_discover_title");
            if (logoTex != null)
            {
                var logo = new VisualElement { name = "StartupBrandLogoArt", pickingMode = PickingMode.Ignore };
                logo.style.height = 114;
                logo.style.width = Length.Percent(64);
                logo.style.alignSelf = Align.Center;
                logo.style.flexShrink = 0;
                logo.style.marginTop = 2;
                logo.style.marginBottom = 10;
                logo.style.backgroundImage = new StyleBackground(logoTex);
                logo.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                logo.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                logo.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
                logo.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
                _card.Add(logo);
            }
            else
            {
                var brand = CosmicUi.Title("PLANET DISCOVER", CosmicTheme.Gold, 32);
                brand.style.unityTextAlign = TextAnchor.MiddleCenter;
                brand.style.textShadow = default;
                brand.style.marginTop = 2;
                brand.style.marginBottom = 8;
                _card.Add(brand);
            }

            var heading = new Label("SELECIONE SEU IDIOMA  ·  SELECT YOUR LANGUAGE")
            {
                name = "StartupLanguageHeading",
                pickingMode = PickingMode.Ignore
            };
            heading.style.fontSize = 18;
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.letterSpacing = 1.6f;
            heading.style.color = new Color(0.90f, 0.94f, 0.99f, 1f);
            heading.style.unityTextAlign = TextAnchor.MiddleCenter;
            heading.style.marginBottom = 12;
            _card.Add(heading);

            var topDivider = new VisualElement { name = "StartupLanguageDivider", pickingMode = PickingMode.Ignore };
            topDivider.style.height = 1;
            topDivider.style.alignSelf = Align.Stretch;
            topDivider.style.backgroundColor = new Color(0.58f, 0.66f, 0.78f, 0.16f);
            topDivider.style.marginLeft = 48;
            topDivider.style.marginRight = 48;
            topDivider.style.marginBottom = 22;
            _card.Add(topDivider);

            // Todos os 7 idiomas em cartões limpos, modernos e uniformes (bandeiras 88x58)
            var topRow = new VisualElement { name = "PrimaryLanguageRow" };
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.Center;
            topRow.style.alignItems = Align.Stretch;
            topRow.style.marginBottom = 14;

            for (int i = 0; i < 4; i++)
                topRow.Add(BuildUniformLanguageCard(AllLanguages[i]));
            _card.Add(topRow);

            var bottomRow = new VisualElement { name = "SecondaryLanguageRow" };
            bottomRow.style.flexDirection = FlexDirection.Row;
            bottomRow.style.justifyContent = Justify.Center;
            bottomRow.style.alignItems = Align.Stretch;
            bottomRow.style.marginBottom = 22;

            for (int i = 4; i < AllLanguages.Length; i++)
                bottomRow.Add(BuildUniformLanguageCard(AllLanguages[i]));
            _card.Add(bottomRow);

            // Faixa de status limpa e discreta (sem moldura neon pesada)
            var statusBox = new VisualElement { name = "LinkedOpeningVideoBanner" };
            statusBox.AddToClassList("pd-lang-status");
            statusBox.style.minHeight = 44;
            statusBox.style.justifyContent = Justify.Center;
            statusBox.style.marginBottom = 16;
            statusBox.style.paddingTop = 10;
            statusBox.style.paddingBottom = 10;
            statusBox.style.paddingLeft = 18;
            statusBox.style.paddingRight = 18;

            _statusLabel = new Label(OpeningVideoCatalog.GetOpeningLinkedStatus(SelectedLanguage))
            {
                name = "LinkedOpeningVideoLabel"
            };
            _statusLabel.style.fontSize = 13.5f;
            _statusLabel.style.color = new Color(0.68f, 0.76f, 0.88f, 1f);
            _statusLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _statusLabel.style.whiteSpace = WhiteSpace.Normal;
            statusBox.Add(_statusLabel);
            _card.Add(statusBox);

            // Botão principal clean (ouro acetinado limpo, sem brilho estourado nem listras diagonais)
            _confirmBtn = CosmicUi.EnergyButton(
                OpeningVideoCatalog.GetConfirmButtonLabel(SelectedLanguage),
                CosmicTheme.Gold,
                ConfirmSelection,
                height: 54f);
            _confirmBtn.name = "BtnConfirmStartupLanguage";
            _confirmBtn.style.marginTop = 2;
            var btnSkin = CosmicSkin.Get(_confirmBtn);
            if (btnSkin != null)
            {
                btnSkin.GlowPad = 0f;
                btnSkin.Chamfer = 8f;
            }
            _confirmBtnLabel = _confirmBtn.Q<Label>("BtnLabel");
            if (_confirmBtnLabel != null)
            {
                _confirmBtnLabel.style.fontSize = 15;
                _confirmBtnLabel.style.letterSpacing = 1.4f;
                _confirmBtnLabel.style.color = new Color(0.08f, 0.06f, 0.02f, 1f);
            }
            _card.Add(_confirmBtn);

            _card.RegisterCallback<KeyDownEvent>(OnCardKeyDown);

            _panelRoot.Add(_card);
            _ui.RegisterPanel(ExclusivePanelId.LanguageSelection, _panelRoot);
        }

        private VisualElement BuildUniformLanguageCard(GameLanguage lang)
        {
            var card = new VisualElement { name = "LangCard_" + lang };
            card.AddToClassList("pd-lang-card");
            card.focusable = true;
            card.style.width = 272;
            card.style.minHeight = 166;
            card.style.flexShrink = 0;
            card.style.flexDirection = FlexDirection.Column;
            card.style.alignItems = Align.Center;
            card.style.justifyContent = Justify.Center;
            card.style.marginLeft = 7;
            card.style.marginRight = 7;
            card.style.paddingTop = 16;
            card.style.paddingBottom = 16;
            card.style.paddingLeft = 16;
            card.style.paddingRight = 16;

            // Pill limpa com código do idioma (sem caixa neon)
            var badge = new VisualElement { name = "LangBadge_" + lang, pickingMode = PickingMode.Ignore };
            badge.AddToClassList("pd-lang-badge");
            badge.style.marginBottom = 10;
            var badgeLbl = new Label(OpeningVideoCatalog.GetLanguageBadgeCode(lang))
            {
                name = "BadgeText",
                pickingMode = PickingMode.Ignore
            };
            badgeLbl.style.fontSize = 11;
            badgeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            badgeLbl.style.letterSpacing = 1.0f;
            badgeLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            badge.Add(badgeLbl);
            card.Add(badge);

            // Bandeira nítida 88x58 com borda sutil arredondada
            var flagWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            flagWrap.AddToClassList("pd-lang-flag-wrap");
            flagWrap.style.marginBottom = 12;
            var flag = LanguageFlagIcons.CreateToolkitFlag(lang, width: 88f, height: 58f, marginRight: 0f);
            flagWrap.Add(flag);
            card.Add(flagWrap);

            string displayName = lang == GameLanguage.AR
                ? "Arabic (UAE)"
                : OpeningVideoCatalog.GetLanguageNativeName(lang);

            var title = new Label(displayName)
            {
                name = "LangCardTitle_" + lang,
                pickingMode = PickingMode.Ignore
            };
            title.style.fontSize = 16.5f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(0.88f, 0.92f, 0.98f, 1f);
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
            _languageBadgeLabels[lang] = badgeLbl;
            _languageTitles[lang] = title;
            return card;
        }

        private void RefreshSelectionVisuals()
        {
            Color activeGold = new Color(0.95f, 0.82f, 0.45f, 1f);
            Color idleTitle = new Color(0.88f, 0.92f, 0.98f, 1f);
            Color idleBadge = new Color(0.62f, 0.70f, 0.82f, 1f);

            foreach (var kv in _languageCards)
            {
                bool active = kv.Key == SelectedLanguage;
                kv.Value.EnableInClassList("pd-lang-card--active", active);

                if (_languageBadges.TryGetValue(kv.Key, out var badge))
                    badge.EnableInClassList("pd-lang-badge--active", active);
                if (_languageBadgeLabels.TryGetValue(kv.Key, out var badgeLbl))
                    badgeLbl.style.color = active ? activeGold : idleBadge;
                if (_languageTitles.TryGetValue(kv.Key, out var title))
                {
                    title.style.color = active ? activeGold : idleTitle;
                    title.style.textShadow = default;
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
