using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Tela de seleção de idioma AAA de última geração exibida na abertura de Planet Discover.
    /// Combina artes e molduras cósmicas dedicadas (observatório estelar, moldura octogonal titânio/ouro/cristal,
    /// cartões de idioma com molduras idle/ativo, medalhão de bandeira biselado, barra holográfica de telemetria
    /// e botão alado dourado celestial) com micro-animações leves a 30 Hz (poeira estelar, halo pulsante,
    /// brilho varredor e anel de impacto na seleção) — preservando 100% dos contratos <see cref="CosmicSkin"/> e modo leve.
    /// </summary>
    public sealed class StartupLanguageSelectionPanel : MonoBehaviour
    {
        public const string StylesheetResource = "UI/StartupLanguageSelection";
        public const string BackdropArtResource = "Textures/UI/Language/bg_language_cosmic_nebula";
        public const string ModalFrameArtResource = "Textures/UI/Language/frame_language_modal_cosmic";
        public const string CardIdleFrameArtResource = "Textures/UI/Language/frame_language_card_idle";
        public const string CardActiveFrameArtResource = "Textures/UI/Language/frame_language_card_active";
        public const string ContinueButtonArtResource = "Textures/UI/Language/btn_language_continue_cosmic";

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

        private sealed class StarMote
        {
            public VisualElement El;
            public float BaseX;
            public float BaseY;
            public float Speed;
            public float DriftAmp;
            public float Phase;
            public float BaseAlpha;
        }

        private UIThemeAndPanelManager _ui;
        private VisualElement _panelRoot;
        private VisualElement _card;
        private VisualElement _logoHalo;
        private VisualElement _confirmSheen;
        private Label _statusLabel;
        private Label _footerHintLabel;
        private Button _confirmBtn;
        private Label _confirmBtnLabel;

        private Texture2D _cardIdleFrameTex;
        private Texture2D _cardActiveFrameTex;

        private readonly Dictionary<GameLanguage, VisualElement> _languageCards = new Dictionary<GameLanguage, VisualElement>();
        private readonly Dictionary<GameLanguage, VisualElement> _languageCardFrames = new Dictionary<GameLanguage, VisualElement>();
        private readonly Dictionary<GameLanguage, VisualElement> _languageCardSheens = new Dictionary<GameLanguage, VisualElement>();
        private readonly Dictionary<GameLanguage, VisualElement> _languageCardBursts = new Dictionary<GameLanguage, VisualElement>();
        private readonly Dictionary<GameLanguage, VisualElement> _languageBadges = new Dictionary<GameLanguage, VisualElement>();
        private readonly Dictionary<GameLanguage, Label> _languageBadgeLabels = new Dictionary<GameLanguage, Label>();
        private readonly Dictionary<GameLanguage, Label> _languageTitles = new Dictionary<GameLanguage, Label>();
        private readonly List<StarMote> _starMotes = new List<StarMote>(18);

        private IVisualElementScheduledItem _ambientTicker;
        private float _animTime;
        private GameLanguage _burstLang;
        private float _burstTimer = -1f;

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
            RefreshSelectionVisuals(triggerBurst: false);
        }

        public void Open()
        {
            if (_ui == null) return;
            GameSettingsManager.EnsureLoaded();
            SelectedLanguage = GameSettingsManager.CurrentLanguage;
            RefreshSelectionVisuals(triggerBurst: false);
            _ui.OpenExclusive(ExclusivePanelId.LanguageSelection);
            if (_card != null) CosmicUi.EnterAnimation(_card, delayMs: 0f, fromY: -14f);
            StartAmbientMotion();
            _card?.Focus();
        }

        public void SelectLanguage(GameLanguage language)
        {
            bool changed = SelectedLanguage != language;
            SelectedLanguage = language;
            GameSettingsManager.SetLanguage(language);
            RefreshSelectionVisuals(triggerBurst: changed);
        }

        public void ConfirmSelection()
        {
            StopAmbientMotion();
            GameSettingsManager.SetLanguage(SelectedLanguage);
            OnLanguageConfirmed?.Invoke(SelectedLanguage);
        }

        private void OnDestroy()
        {
            StopAmbientMotion();
        }

        private void BuildPanel()
        {
            _panelRoot = new VisualElement { name = "StartupLanguageSelectionRoot" };
            _panelRoot.AddToClassList("pd-lang-root");

            var uss = Resources.Load<StyleSheet>(StylesheetResource);
            if (uss != null) _panelRoot.styleSheets.Add(uss);

            // 1) Fundo Cósmico 16:9 de Observatório Estelar com Nebulosa e Cristais do Tempo
            Texture2D bgTex = LoadBackdropArt();
            if (bgTex != null)
            {
                _panelRoot.style.backgroundImage = new StyleBackground(bgTex);
                _panelRoot.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                _panelRoot.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                _panelRoot.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            }

            // Véu sutil preservando o esplendor do observatório estelar ao redor do modal
            var scrim = new VisualElement { name = "LanguageBackdropScrim", pickingMode = PickingMode.Ignore };
            scrim.AddToClassList("pd-lang-scrim");
            _panelRoot.Add(scrim);

            var vigTop = new VisualElement { pickingMode = PickingMode.Ignore };
            vigTop.AddToClassList("pd-lang-vignette-top");
            _panelRoot.Add(vigTop);

            var vigBot = new VisualElement { pickingMode = PickingMode.Ignore };
            vigBot.AddToClassList("pd-lang-vignette-bottom");
            _panelRoot.Add(vigBot);

            // 2) Camada leve de partículas estelares / poeira aether flutuando
            BuildAmbientStarfield(_panelRoot);

            // Pré-carrega molduras exclusivas dos cartões de idioma
            _cardIdleFrameTex = Resources.Load<Texture2D>(CardIdleFrameArtResource);
            _cardActiveFrameTex = Resources.Load<Texture2D>(CardActiveFrameArtResource);
            Texture2D modalFrameTex = Resources.Load<Texture2D>(ModalFrameArtResource);
            Texture2D continueBtnTex = Resources.Load<Texture2D>(ContinueButtonArtResource);

            // 3) Santuário Central Octogonal (DeepObsidianFill preservado + Moldura AAA Titânio/Ouro/Cristal)
            _card = CosmicUi.Panel(new Color(0.88f, 0.72f, 0.36f, 0.38f), "StartupLanguageCard");
            _card.AddToClassList("pd-lang-modal");
            var cardSkin = CosmicSkin.Get(_card);
            if (cardSkin != null)
            {
                cardSkin.DeepObsidianFill = true;
                cardSkin.GlowPad = 4f;
                cardSkin.Chamfer = modalFrameTex != null ? 44f : 14f;
            }
            _card.focusable = true;
            _card.style.width = 1260;
            _card.style.minHeight = 760;
            _card.style.maxWidth = Length.Percent(94);
            _card.style.maxHeight = Length.Percent(93);

            // Camada de vidro sutil interna + moldura octogonal esculpida sobreposta
            var innerGlass = new VisualElement { name = "StartupModalInnerGlow", pickingMode = PickingMode.Ignore };
            innerGlass.AddToClassList("pd-lang-modal-inner-glow");
            _card.Add(innerGlass);

            if (modalFrameTex != null)
            {
                var frameArt = new VisualElement { name = "StartupModalFrameArt", pickingMode = PickingMode.Ignore };
                frameArt.AddToClassList("pd-lang-modal-frame-art");
                frameArt.style.backgroundImage = new StyleBackground(modalFrameTex);
                _card.Add(frameArt);
            }

            // Halo estelar suave respirando atrás da logo oficial
            _logoHalo = new VisualElement { name = "StartupLogoHalo", pickingMode = PickingMode.Ignore };
            _logoHalo.AddToClassList("pd-lang-logo-halo");
            _card.Add(_logoHalo);

            // 4) Logo oficial PLANETS DISCOVER (proporção nativa preservada via Contain)
            var logoTex = _ui.LoadPanelArt("logo_planet_discover_title");
            if (logoTex != null)
            {
                var logo = new VisualElement { name = "StartupBrandLogoArt", pickingMode = PickingMode.Ignore };
                logo.style.height = 126;
                logo.style.width = Length.Percent(66);
                logo.style.alignSelf = Align.Center;
                logo.style.flexShrink = 0;
                logo.style.marginTop = 2;
                logo.style.marginBottom = 6;
                logo.style.backgroundImage = new StyleBackground(logoTex);
                logo.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                logo.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                logo.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
                logo.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
                _card.Add(logo);
            }
            else
            {
                var brand = CosmicUi.Title("PLANETS DISCOVER", CosmicTheme.Gold, 34);
                brand.style.unityTextAlign = TextAnchor.MiddleCenter;
                brand.style.marginTop = 2;
                brand.style.marginBottom = 8;
                _card.Add(brand);
            }

            // Cabeçalho ornamental bilíngue com losango cristalino central
            var headingRow = new VisualElement { name = "StartupLanguageHeadingRow", pickingMode = PickingMode.Ignore };
            headingRow.AddToClassList("pd-lang-heading-row");

            var headLeft = new Label("SELECIONE SEU IDIOMA") { name = "StartupLanguageHeading", pickingMode = PickingMode.Ignore };
            headLeft.AddToClassList("pd-lang-heading-text");
            var headGem = new VisualElement { pickingMode = PickingMode.Ignore };
            headGem.AddToClassList("pd-lang-heading-diamond");
            var headRight = new Label("SELECT YOUR LANGUAGE") { pickingMode = PickingMode.Ignore };
            headRight.AddToClassList("pd-lang-heading-text");

            headingRow.Add(headLeft);
            headingRow.Add(headGem);
            headingRow.Add(headRight);
            _card.Add(headingRow);

            // Divisor ornamental estelar (asas douradas + feixes ciano + gema central)
            var dividerRow = new VisualElement { name = "StartupLanguageDivider", pickingMode = PickingMode.Ignore };
            dividerRow.AddToClassList("pd-lang-divider-row");
            var divWingL = new VisualElement { pickingMode = PickingMode.Ignore }; divWingL.AddToClassList("pd-lang-divider-wing");
            var divAccL = new VisualElement { pickingMode = PickingMode.Ignore }; divAccL.AddToClassList("pd-lang-divider-accent");
            var divGem = new VisualElement { pickingMode = PickingMode.Ignore }; divGem.AddToClassList("pd-lang-divider-gem");
            var divAccR = new VisualElement { pickingMode = PickingMode.Ignore }; divAccR.AddToClassList("pd-lang-divider-accent");
            var divWingR = new VisualElement { pickingMode = PickingMode.Ignore }; divWingR.AddToClassList("pd-lang-divider-wing");
            dividerRow.Add(divWingL);
            dividerRow.Add(divAccL);
            dividerRow.Add(divGem);
            dividerRow.Add(divAccR);
            dividerRow.Add(divWingR);
            _card.Add(dividerRow);

            // 5) Grade dos 7 idiomas em 2 fileiras equilibradas (4 + 3) com molduras metálicas dedicadas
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
            bottomRow.style.marginBottom = 18;

            for (int i = 4; i < AllLanguages.Length; i++)
                bottomRow.Add(BuildUniformLanguageCard(AllLanguages[i]));
            _card.Add(bottomRow);

            // 6) Faixa holográfica de telemetria do vídeo de abertura vinculado
            var statusBox = new VisualElement { name = "LinkedOpeningVideoBanner" };
            statusBox.AddToClassList("pd-lang-status");

            var statusGem = new VisualElement { pickingMode = PickingMode.Ignore };
            statusGem.AddToClassList("pd-lang-status-gem");
            statusBox.Add(statusGem);

            _statusLabel = new Label(OpeningVideoCatalog.GetOpeningLinkedStatus(SelectedLanguage))
            {
                name = "LinkedOpeningVideoLabel"
            };
            _statusLabel.AddToClassList("pd-lang-status-label");
            statusBox.Add(_statusLabel);
            _card.Add(statusBox);

            // 7) Botão Principal Alado Celestial AAA (mantém CosmicSkin + EnergyButton p/ 100% paridade)
            var confirmWrap = new VisualElement { name = "StartupConfirmButtonWrap" };
            confirmWrap.AddToClassList("pd-lang-confirm-wrap");

            _confirmBtn = CosmicUi.EnergyButton(
                OpeningVideoCatalog.GetConfirmButtonLabel(SelectedLanguage),
                CosmicTheme.Gold,
                ConfirmSelection,
                height: 108f);
            _confirmBtn.name = "BtnConfirmStartupLanguage";
            _confirmBtn.AddToClassList("pd-lang-confirm-btn");
            _confirmBtn.style.paddingLeft = _confirmBtn.style.paddingRight = 84f;
            _confirmBtn.RegisterCallback<PointerLeaveEvent>(_ => _confirmBtn.style.scale = StyleKeyword.Null);

            var btnSkin = CosmicSkin.Get(_confirmBtn);
            if (btnSkin != null)
            {
                btnSkin.GlowPad = 0f;
                btnSkin.Chamfer = 10f;
                if (continueBtnTex != null)
                    btnSkin.SuppressDraw = true; // Deixa a silhueta alada dourada brilhar sem borda retangular por trás!
            }

            if (continueBtnTex != null)
            {
                var btnArt = new VisualElement { name = "ConfirmBtnCosmicArt", pickingMode = PickingMode.Ignore };
                btnArt.AddToClassList("pd-lang-confirm-art");
                btnArt.style.backgroundImage = new StyleBackground(continueBtnTex);
                _confirmBtn.Insert(0, btnArt);

                var sheenClip = new VisualElement { pickingMode = PickingMode.Ignore };
                sheenClip.AddToClassList("pd-lang-confirm-sheen-clip");
                _confirmSheen = new VisualElement { name = "ConfirmBtnSheen", pickingMode = PickingMode.Ignore };
                _confirmSheen.AddToClassList("pd-lang-confirm-sheen");
                sheenClip.Add(_confirmSheen);
                _confirmBtn.Insert(1, sheenClip);
            }

            _confirmBtnLabel = _confirmBtn.Q<Label>("BtnLabel");
            if (_confirmBtnLabel != null)
            {
                _confirmBtnLabel.AddToClassList("pd-lang-confirm-label");
                _confirmBtnLabel.style.fontSize = 18;
                _confirmBtnLabel.style.letterSpacing = 2.8f;
                _confirmBtnLabel.style.color = new Color(0.08f, 0.06f, 0.02f, 1f);
            }
            confirmWrap.Add(_confirmBtn);
            _card.Add(confirmWrap);

            // 8) Dica discreta de navegação por teclado/mouse no rodapé
            _footerHintLabel = new Label("◄ ► NAVEGAR   ·   ENTER CONFIRMAR   ·   DUPLO CLIQUE PARA AVANÇAR")
            {
                name = "StartupLanguageFooterHint",
                pickingMode = PickingMode.Ignore
            };
            _footerHintLabel.AddToClassList("pd-lang-footer-hint");
            _card.Add(_footerHintLabel);

            _card.RegisterCallback<KeyDownEvent>(OnCardKeyDown);
            _panelRoot.RegisterCallback<DetachFromPanelEvent>(_ => StopAmbientMotion());

            _panelRoot.Add(_card);
            _ui.RegisterPanel(ExclusivePanelId.LanguageSelection, _panelRoot);
        }

        private void BuildAmbientStarfield(VisualElement host)
        {
            var layer = new VisualElement { name = "StartupStarfieldLayer", pickingMode = PickingMode.Ignore };
            layer.AddToClassList("pd-lang-star-layer");
            _starMotes.Clear();

            // 18 pontos estelares determinísticos nas bordas da tela (dourado celestial e ciano aether)
            var coords = new (float x, float y, float sz, bool gold)[]
            {
                ( 6f, 14f, 4f, true),  (12f, 28f, 3f, false), ( 9f, 52f, 5f, false),
                ( 5f, 76f, 4f, true),  (15f, 88f, 3f, false), (24f,  9f, 3f, true),
                (38f,  6f, 4f, false), (62f,  7f, 3f, true),  (78f, 11f, 4f, false),
                (92f, 16f, 5f, true),  (88f, 34f, 3f, false), (95f, 56f, 4f, false),
                (91f, 78f, 5f, true),  (83f, 90f, 3f, false), (68f, 93f, 4f, true),
                (34f, 94f, 3f, false), (19f, 66f, 3f, true),  (84f, 64f, 3f, false),
            };

            for (int i = 0; i < coords.Length; i++)
            {
                var c = coords[i];
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList("pd-lang-star-mote");
                dot.style.width = c.sz;
                dot.style.height = c.sz;
                dot.style.left = Length.Percent(c.x);
                dot.style.top = Length.Percent(c.y);
                dot.style.backgroundColor = c.gold
                    ? new Color(0.98f, 0.85f, 0.48f, 0.75f)
                    : new Color(0.45f, 0.88f, 1.00f, 0.72f);
                layer.Add(dot);

                _starMotes.Add(new StarMote
                {
                    El = dot,
                    BaseX = c.x,
                    BaseY = c.y,
                    Speed = 0.65f + (i % 5) * 0.24f,
                    DriftAmp = 6f + (i % 4) * 3.5f,
                    Phase = i * 1.17f,
                    BaseAlpha = 0.32f + (i % 3) * 0.18f
                });
            }

            host.Add(layer);
        }

        private VisualElement BuildUniformLanguageCard(GameLanguage lang)
        {
            var card = new VisualElement { name = "LangCard_" + lang };
            card.AddToClassList("pd-lang-card");
            card.focusable = true;

            // Brilho interno sutil quando ativo
            var innerGlow = new VisualElement { pickingMode = PickingMode.Ignore };
            innerGlow.AddToClassList("pd-lang-card-glow");
            card.Add(innerGlow);

            // Feixe especular varredor no cartão ativo
            var sheenMask = new VisualElement { pickingMode = PickingMode.Ignore };
            sheenMask.AddToClassList("pd-lang-card-sheen-mask");
            var sheen = new VisualElement { pickingMode = PickingMode.Ignore };
            sheen.AddToClassList("pd-lang-card-sheen");
            sheenMask.Add(sheen);
            card.Add(sheenMask);

            // Moldura metálica 2D dedicada (troca entre Aço-Ciano idle e Ouro Celestial + 4 Cristais no ativo!)
            var frameArt = new VisualElement { name = "LangCardFrame_" + lang, pickingMode = PickingMode.Ignore };
            frameArt.AddToClassList("pd-lang-card-frame");
            if (_cardIdleFrameTex != null)
                frameArt.style.backgroundImage = new StyleBackground(_cardIdleFrameTex);
            card.Add(frameArt);

            // Anel de pulso energético disparado ao clicar/selecionar
            var burst = new VisualElement { pickingMode = PickingMode.Ignore };
            burst.AddToClassList("pd-lang-card-burst");
            card.Add(burst);

            // Tag cósmica de código com alto contraste (Obsidiana/Ciano idle → Ouro/Obsidiana ativo)
            var badge = new VisualElement { name = "LangBadge_" + lang, pickingMode = PickingMode.Ignore };
            badge.AddToClassList("pd-lang-badge");

            var badgeDot = new VisualElement { pickingMode = PickingMode.Ignore };
            badgeDot.AddToClassList("pd-lang-badge-dot");
            badge.Add(badgeDot);

            var badgeLbl = new Label(OpeningVideoCatalog.GetLanguageBadgeCode(lang))
            {
                name = "BadgeText",
                pickingMode = PickingMode.Ignore
            };
            badgeLbl.AddToClassList("pd-lang-badge-text");
            badge.Add(badgeLbl);
            card.Add(badge);

            // Medalhão biselado da bandeira (90x58 com reflexo vítreo superior)
            var flagWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            flagWrap.AddToClassList("pd-lang-flag-wrap");
            var flag = LanguageFlagIcons.CreateToolkitFlag(lang, width: 90f, height: 58f, marginRight: 0f);
            flagWrap.Add(flag);
            var gloss = new VisualElement { pickingMode = PickingMode.Ignore };
            gloss.AddToClassList("pd-lang-flag-gloss");
            flagWrap.Add(gloss);
            card.Add(flagWrap);

            string displayName = lang == GameLanguage.AR
                ? "Arabic (UAE)"
                : OpeningVideoCatalog.GetLanguageNativeName(lang);

            var title = new Label(displayName)
            {
                name = "LangCardTitle_" + lang,
                pickingMode = PickingMode.Ignore
            };
            title.AddToClassList("pd-lang-title");
            card.Add(title);

            var subtitle = new Label(GetRegionSubtitle(lang))
            {
                name = "LangCardSub_" + lang,
                pickingMode = PickingMode.Ignore
            };
            subtitle.AddToClassList("pd-lang-subtitle");
            card.Add(subtitle);

            var activeBar = new VisualElement { pickingMode = PickingMode.Ignore };
            activeBar.AddToClassList("pd-lang-active-bar");
            card.Add(activeBar);

            card.RegisterCallback<ClickEvent>(evt =>
            {
                SelectLanguage(lang);
                if (evt.clickCount >= 2) ConfirmSelection();
            });

            _languageCards[lang] = card;
            _languageCardFrames[lang] = frameArt;
            _languageCardSheens[lang] = sheen;
            _languageCardBursts[lang] = burst;
            _languageBadges[lang] = badge;
            _languageBadgeLabels[lang] = badgeLbl;
            _languageTitles[lang] = title;
            return card;
        }

        private static string GetRegionSubtitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR: return "BRASIL · PORTUGUÊS";
                case GameLanguage.EN: return "GLOBAL · ENGLISH";
                case GameLanguage.PT: return "PORTUGAL · EUROPA";
                case GameLanguage.FR: return "FRANCE · FRANÇAIS";
                case GameLanguage.AL: return "DEUTSCHLAND · DE";
                case GameLanguage.CH: return "简体中文 · CHINA";
                case GameLanguage.AR: return "EMIRATES · العربية";
                default: return lang.ToString();
            }
        }

        private static string GetFooterHint(GameLanguage lang)
        {
            return lang == GameLanguage.BR || lang == GameLanguage.PT
                ? "◄ ► NAVEGAR   ·   ENTER CONFIRMAR   ·   DUPLO CLIQUE PARA AVANÇAR"
                : "◄ ► NAVIGATE   ·   ENTER CONFIRM   ·   DOUBLE-CLICK TO CONTINUE";
        }

        private void RefreshSelectionVisuals(bool triggerBurst)
        {
            Color activeTitleGold = new Color(0.99f, 0.89f, 0.59f, 1f);
            Color idleTitle = new Color(0.89f, 0.93f, 0.99f, 1f);
            Color activeBadgeInk = new Color(0.05f, 0.06f, 0.10f, 1f);
            Color idleBadgeCyan = new Color(0.62f, 0.83f, 0.94f, 1f);

            foreach (var kv in _languageCards)
            {
                bool active = kv.Key == SelectedLanguage;
                kv.Value.EnableInClassList("pd-lang-card--active", active);

                if (_languageCardFrames.TryGetValue(kv.Key, out var frameEl))
                {
                    var tex = active ? (_cardActiveFrameTex ?? _cardIdleFrameTex) : _cardIdleFrameTex;
                    if (tex != null) frameEl.style.backgroundImage = new StyleBackground(tex);
                    frameEl.style.opacity = active ? 1f : 0.86f;
                }

                if (_languageCardSheens.TryGetValue(kv.Key, out var sheenEl))
                    sheenEl.style.opacity = active && !HudUiKit.CheapMotion ? 1f : 0f;

                if (_languageBadges.TryGetValue(kv.Key, out var badge))
                    badge.EnableInClassList("pd-lang-badge--active", active);
                if (_languageBadgeLabels.TryGetValue(kv.Key, out var badgeLbl))
                    badgeLbl.style.color = active ? activeBadgeInk : idleBadgeCyan;
                if (_languageTitles.TryGetValue(kv.Key, out var title))
                    title.style.color = active ? activeTitleGold : idleTitle;
            }

            if (triggerBurst && !HudUiKit.CheapMotion)
            {
                _burstLang = SelectedLanguage;
                _burstTimer = 0f;
            }

            if (_statusLabel != null)
                _statusLabel.text = OpeningVideoCatalog.GetOpeningLinkedStatus(SelectedLanguage);
            if (_confirmBtnLabel != null)
                _confirmBtnLabel.text = OpeningVideoCatalog.GetConfirmButtonLabel(SelectedLanguage);
            if (_footerHintLabel != null)
                _footerHintLabel.text = GetFooterHint(SelectedLanguage);
        }

        private void StartAmbientMotion()
        {
            if (HudUiKit.CheapMotion || _panelRoot == null) return;
            if (_ambientTicker == null)
            {
                _ambientTicker = _panelRoot.schedule.Execute(TickAmbientMotion).Every(33);
            }
            else
            {
                _ambientTicker.Resume();
            }
        }

        private void StopAmbientMotion()
        {
            _ambientTicker?.Pause();
        }

        private void TickAmbientMotion()
        {
            if (_panelRoot == null || _panelRoot.panel == null)
            {
                StopAmbientMotion();
                return;
            }

            const float dt = 0.033f;
            _animTime += dt;

            // 1) Poeira estelar / motes flutuando suavemente
            for (int i = 0; i < _starMotes.Count; i++)
            {
                var m = _starMotes[i];
                float ph = _animTime * m.Speed + m.Phase;
                float dy = Mathf.Sin(ph) * m.DriftAmp;
                float dx = Mathf.Cos(ph * 0.72f) * (m.DriftAmp * 0.45f);
                m.El.style.translate = new Translate(dx, dy, 0f);
                m.El.style.opacity = m.BaseAlpha * (0.55f + 0.45f * Mathf.Sin(ph * 1.45f));
            }

            // 2) Halo celestial respirando atrás da logo
            if (_logoHalo != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(_animTime * 1.65f);
                _logoHalo.style.opacity = 0.55f + 0.45f * pulse;
                float sc = 0.98f + 0.045f * pulse;
                _logoHalo.style.scale = new Scale(new Vector3(sc, 1f + 0.03f * pulse, 1f));
            }

            // 3) Brilho especular varredor no botão CONTINUAR
            if (_confirmSheen != null)
            {
                float sweepCycle = (_animTime * 0.42f) % 1.0f;
                float xPos = Mathf.Lerp(-120f, 420f, sweepCycle);
                _confirmSheen.style.left = xPos;
                float alpha = sweepCycle < 0.72f ? Mathf.Sin((sweepCycle / 0.72f) * Mathf.PI) * 0.85f : 0f;
                _confirmSheen.style.opacity = alpha;
            }

            // 4) Brilho varredor suave no cartão de idioma ativo
            if (_languageCardSheens.TryGetValue(SelectedLanguage, out var activeSheen))
            {
                float cardCycle = ((_animTime + 1.1f) * 0.34f) % 1.0f;
                activeSheen.style.left = Mathf.Lerp(-90f, 340f, cardCycle);
                activeSheen.style.opacity = cardCycle < 0.65f ? Mathf.Sin((cardCycle / 0.65f) * Mathf.PI) * 0.75f : 0f;
            }

            // 5) Pulso de anel energético ao trocar de idioma
            if (_burstTimer >= 0f && _languageCardBursts.TryGetValue(_burstLang, out var burstEl))
            {
                _burstTimer += dt;
                float p = Mathf.Clamp01(_burstTimer / 0.36f);
                float ease = 1f - (1f - p) * (1f - p);
                float sc = Mathf.Lerp(0.95f, 1.09f, ease);
                burstEl.style.scale = new Scale(new Vector3(sc, sc, 1f));
                burstEl.style.opacity = (1f - p) * 0.92f;
                if (p >= 1f)
                {
                    burstEl.style.opacity = 0f;
                    _burstTimer = -1f;
                }
            }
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
            var dedicated = Resources.Load<Texture2D>(BackdropArtResource);
            if (dedicated != null) return dedicated;
            if (_ui == null) return null;
            return _ui.LoadPanelArt("bg_login_title")
                   ?? _ui.LoadPanelArt("bg_login_title_planet_discover")
                   ?? _ui.LoadPanelArt("bg_login_cosmic")
                   ?? _ui.LoadPanelArt("bg_login_epic");
        }
    }
}
