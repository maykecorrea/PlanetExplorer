using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel Oficial AAA de Configurações do Planet Discover (ExclusivePanelId.Settings).
    /// Substitui completamente a antiga gaveta UGUI crua por um modal moderno em 4 abas
    /// usando a biblioteca global PlanetDiscoverDesignSystem.uss + PDDesignSystem:
    ///   1) Vídeo & Brilho (Tela Cheia, Qualidade, Sombras, VSync, FPS, Calibração de Brilho/Bloom HDR)
    ///   2) Áudio (Música BGM, Efeitos SFX & Falas dos Personagens / Vozes com sliders ao vivo)
    ///   3) Controles & Idioma (Gamepad Xbox/PlayStation + Vibração + 7 Idiomas)
    ///   4) Conta &amp; Sistema (Menu Principal, Dicas de Combate, Restaurar Padrões, Sair — escolha do Portador de ANU ocorre apenas na Criação do Herói ao iniciar novo jogo)
    /// </summary>
    public sealed class SettingsModalPanel : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private bool _returnToMainMenuOnClose;

        private readonly List<Button> _tabButtons = new List<Button>();
        private readonly List<Label> _tabLabels = new List<Label>();
        private readonly List<VisualElement> _tabIcons = new List<VisualElement>();
        private readonly List<VisualElement> _tabPages = new List<VisualElement>();

        private readonly List<(GraphicsResolutionTier Tier, Button Btn)> _qualityButtons = new List<(GraphicsResolutionTier, Button)>();
        private readonly List<(int Fps, Button Btn)> _fpsButtons = new List<(int, Button)>();
        private readonly List<(float Scale, Button Btn)> _bloomPresetButtons = new List<(float, Button)>();
        private readonly List<(GameLanguage Lang, Button Btn)> _langButtons = new List<(GameLanguage, Button)>();

        private Slider _bloomSlider;
        private Label _bloomValueLbl;
        private Slider _musicSlider;
        private Label _musicValueLbl;
        private Slider _sfxSlider;
        private Label _sfxValueLbl;
        private Slider _voiceSlider;
        private Label _voiceValueLbl;
        private Label _gamepadStatusLbl;
        private readonly Dictionary<GameInputAction, Button> _bindButtons = new Dictionary<GameInputAction, Button>();
        private Label _bindHintLbl;
        private VisualElement _bindConflictBox;
        private Label _bindConflictLbl;
        private GameInputAction _pendingBindAction;
        private Key _pendingBindKey;
        private GameInputAction _pendingConflict;
        private bool _hasPendingConflict;

        // Controles ao vivo da aba "Lógica de Combate"
        private readonly List<(Func<bool> Getter, Button Btn)> _clToggleButtons = new List<(Func<bool>, Button)>();
        private Slider _clMeleeRangeSlider;
        private Label _clMeleeRangeLbl;
        private Slider _clSwingSpeedSlider;
        private Label _clSwingSpeedLbl;
        private Slider _clCritKbSlider;
        private Label _clCritKbLbl;
        private Slider _clVictoryBeatSlider;
        private Label _clVictoryBeatLbl;
        private readonly List<(Func<bool> Getter, Button Btn)> _hintToggleButtons = new List<(Func<bool>, Button)>();
        private Button _screenShakeToggleBtn;
        private VisualElement _settingsBackdrop;
        private Label _accountBadgeLbl;
        private PasswordRecoveryOverlayController _passwordRecoveryOverlay;

        public const int CombatLogicTabIndex = 3;

        public event Action OnReturnToMainMenuRequested;
        public event Action OnLogoutRequested;
        /// <summary>Pedido para reabrir o cartão de atalhos do tutorial introdutório.</summary>
        public event Action OnReviewTutorialRequested;

        public void Initialize(UIThemeAndPanelManager uiManager)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();
            GameSettingsManager.EnsureLoaded();
            BuildPanel();
        }

        public void Open(bool returnToMainMenu, int initialTabIndex = 0)
        {
            _returnToMainMenuOnClose = returnToMainMenu;
            SelectTab(Mathf.Clamp(initialTabIndex, 0, Math.Max(0, _tabPages.Count - 1)));
            RefreshFromSettings();
            _ui.OpenExclusive(ExclusivePanelId.Settings);
        }

        public void OpenCombatLogic(bool returnToMainMenu = false)
        {
            Open(returnToMainMenu, CombatLogicTabIndex);
        }

        public void CloseSettings()
        {
            GameInputBindings.CancelListen();
            if (_returnToMainMenuOnClose)
                _ui.OpenExclusive(ExclusivePanelId.MainMenu);
            else
                _ui.CloseAll();
        }

        public void RequestReviewTutorial()
        {
            OnReviewTutorialRequested?.Invoke();
            CloseSettings();
        }

        private void BuildPanel()
        {
            var (backdrop, window, body) = PDDesignSystem.CreateModalShell(
                "✦ CONFIGURAÇÕES DO SISTEMA ✦",
                "CONFIGURAÇÕES",
                "Personalize gráficos, equilíbrio de brilho/Bloom, áudio, atalhos do teclado, controle Gamepad e idioma.",
                maxWidthPx: 1520f,
                onClose: CloseSettings);
            _settingsBackdrop = backdrop;

            // Aproveitamento widescreen AAA (ocupa bem a tela com margem elegante, sem caixa espremida no meio)
            window.style.width = Length.Percent(94);
            window.style.height = Length.Percent(90);
            window.style.maxHeight = Length.Percent(92);

            // Barra de Abas estilo Tailwind Pills (5 abas simétricas distribuídas em 1 única linha full-width)
            var tabsBar = new VisualElement();
            tabsBar.style.flexDirection = FlexDirection.Row;
            tabsBar.style.flexWrap = Wrap.Wrap;
            tabsBar.style.flexShrink = 0;
            tabsBar.style.marginBottom = 10;

            _tabButtons.Clear();
            _tabLabels.Clear();
            _tabIcons.Clear();
            _tabPages.Clear();

            (string Title, string IconPath)[] tabDefs =
            {
                ("VÍDEO & BRILHO", "Textures/UI/Tabs/tab_settings_video_icon"),
                ("ÁUDIO", "Textures/UI/Tabs/tab_settings_audio_icon"),
                ("CONTROLES & ATALHOS", "Textures/UI/Tabs/tab_settings_controls_icon"),
                ("LÓGICA DE COMBATE", "Textures/UI/Tabs/tab_settings_combat_icon"),
                ("CONTA & SISTEMA", "Textures/UI/Tabs/tab_settings_account_icon")
            };

            for (int i = 0; i < tabDefs.Length; i++)
            {
                int idx = i;
                bool isLast = i == tabDefs.Length - 1;
                var tabBtn = new Button(() => SelectTab(idx)) { text = "" };
                tabBtn.tooltip = tabDefs[i].Title;
                PDDesignSystem.ApplyTabPillStyle(tabBtn, active: idx == 0);
                tabBtn.style.flexDirection = FlexDirection.Row;
                tabBtn.style.alignItems = Align.Center;
                tabBtn.style.justifyContent = Justify.Center;
                tabBtn.style.flexGrow = 1;
                tabBtn.style.flexBasis = 0;
                tabBtn.style.minWidth = 148;
                tabBtn.style.height = 46;
                tabBtn.style.paddingLeft = 12;
                tabBtn.style.paddingRight = 14;
                tabBtn.style.marginRight = isLast ? 0 : 8;
                tabBtn.style.marginBottom = 4;

                VisualElement iconEl = null;
                var iconTex = Resources.Load<Texture2D>(tabDefs[i].IconPath);
                if (iconTex != null)
                {
                    iconEl = new VisualElement { name = $"settings_tab_icon_{idx}" };
                    iconEl.style.width = 28;
                    iconEl.style.height = 28;
                    iconEl.style.marginRight = 9;
                    iconEl.style.flexShrink = 0;
                    iconEl.style.backgroundImage = new StyleBackground(iconTex);
                    iconEl.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    iconEl.pickingMode = PickingMode.Ignore;
                    tabBtn.Add(iconEl);
                }

                var lbl = new Label(tabDefs[i].Title) { name = $"settings_tab_label_{idx}" };
                lbl.style.fontSize = 13;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.whiteSpace = WhiteSpace.NoWrap;
                lbl.style.marginLeft = 0;
                lbl.style.marginRight = 0;
                lbl.style.marginTop = 0;
                lbl.style.marginBottom = 0;
                lbl.style.paddingLeft = 0;
                lbl.style.paddingRight = 0;
                lbl.style.paddingTop = 0;
                lbl.style.paddingBottom = 0;
                lbl.style.color = idx == 0 ? PDDesignSystem.GoldTitle : PDDesignSystem.TextMuted;
                lbl.pickingMode = PickingMode.Ignore;
                tabBtn.Add(lbl);

                _tabButtons.Add(tabBtn);
                _tabLabels.Add(lbl);
                _tabIcons.Add(iconEl);
                tabsBar.Add(tabBtn);
            }
            body.Add(tabsBar);

            // Container com scroll responsivo (adapta-se de 720p a 4K sem cortar nem sobrar barra feia)
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minHeight = 160;
            scroll.style.maxHeight = StyleKeyword.None;
            scroll.style.paddingRight = 8;
            ConfigureSlimVerticalScrollbar(scroll);

            var pageVideo = BuildVideoAndBloomPage();
            var pageAudio = BuildAudioPage();
            var pageControls = BuildControlsAndLanguagePage();
            var pageCombatLogic = BuildCombatLogicPage();
            var pageSystem = BuildSystemPage();

            _tabPages.Add(pageVideo);
            _tabPages.Add(pageAudio);
            _tabPages.Add(pageControls);
            _tabPages.Add(pageCombatLogic);
            _tabPages.Add(pageSystem);

            scroll.Add(pageVideo);
            scroll.Add(pageAudio);
            scroll.Add(pageControls);
            scroll.Add(pageCombatLogic);
            scroll.Add(pageSystem);
            body.Add(scroll);

            // Rodapé padronizado
            body.Add(PDDesignSystem.CreateDivider());
            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.justifyContent = Justify.SpaceBetween;
            footer.style.alignItems = Align.Center;
            footer.style.flexShrink = 0;

            var resetBtn = PDDesignSystem.CreateButton("↺  RESTAURAR PADRÕES", PDButtonStyle.Neutral, () =>
            {
                GameSettingsManager.ResetToDefaults();
                RefreshFromSettings();
            }, height: 34f);
            resetBtn.style.fontSize = 11.5f;
            resetBtn.style.marginBottom = 0;
            footer.Add(resetBtn);

            var saveCloseBtn = PDDesignSystem.CreateButton("SALVAR & VOLTAR  ▸", PDButtonStyle.Gold, CloseSettings, height: 36f);
            saveCloseBtn.style.fontSize = 12f;
            saveCloseBtn.style.minWidth = 190;
            saveCloseBtn.style.marginBottom = 0;
            footer.Add(saveCloseBtn);

            body.Add(footer);

            SelectTab(0);
            RefreshFromSettings();
            _ui.RegisterPanel(ExclusivePanelId.Settings, backdrop);
        }

        private static void ConfigureSlimVerticalScrollbar(ScrollView scroll)
        {
            if (scroll == null) return;
            var scroller = scroll.verticalScroller;
            if (scroller == null) return;

            scroller.style.width = 10;
            scroller.style.minWidth = 10;
            scroller.style.maxWidth = 10;
            scroller.style.marginLeft = 6;
            scroller.style.marginRight = 0;
            scroller.style.marginTop = 2;
            scroller.style.marginBottom = 2;
            scroller.style.paddingLeft = 0;
            scroller.style.paddingRight = 0;
            scroller.style.paddingTop = 0;
            scroller.style.paddingBottom = 0;
            scroller.style.backgroundColor = Color.clear;
            scroller.style.borderTopWidth = 0;
            scroller.style.borderBottomWidth = 0;
            scroller.style.borderLeftWidth = 0;
            scroller.style.borderRightWidth = 0;

            if (scroller.lowButton != null) scroller.lowButton.style.display = DisplayStyle.None;
            if (scroller.highButton != null) scroller.highButton.style.display = DisplayStyle.None;

            var slider = scroller.slider;
            if (slider != null)
            {
                slider.style.width = 10;
                slider.style.minWidth = 10;
                slider.style.maxWidth = 10;
                slider.style.marginTop = 0;
                slider.style.marginBottom = 0;
                slider.style.marginLeft = 0;
                slider.style.marginRight = 0;
                slider.style.paddingTop = 0;
                slider.style.paddingBottom = 0;
                slider.style.paddingLeft = 0;
                slider.style.paddingRight = 0;
            }
        }

        private static (VisualElement Row, VisualElement LeftCol, VisualElement RightCol) CreateTwoColumnLayout()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.FlexStart;
            row.style.width = Length.Percent(100);

            var left = new VisualElement();
            left.style.flexDirection = FlexDirection.Column;
            left.style.width = Length.Percent(49.2f);
            left.style.minWidth = 360;

            var right = new VisualElement();
            right.style.flexDirection = FlexDirection.Column;
            right.style.width = Length.Percent(49.2f);
            right.style.minWidth = 360;

            row.Add(left);
            row.Add(right);
            return (row, left, right);
        }

        private VisualElement BuildVideoAndBloomPage()
        {
            var page = new VisualElement();
            page.style.flexDirection = FlexDirection.Column;
            var (cols, leftCol, rightCol) = CreateTwoColumnLayout();

            // Coluna Esquerda: Exibição & Performance
            var displayCard = PDDesignSystem.CreateSectionCard("Exibição & Qualidade Gráfica (PC Desktop)");
            var (fsRow, _) = PDDesignSystem.CreateToggleRow(
                "Tela Cheia sem Bordas",
                "Usa a resolução nativa do monitor em tela cheia limpa.",
                GameSettingsManager.FullscreenEnabled,
                v => GameSettingsManager.SetFullscreenEnabled(v));
            displayCard.Add(fsRow);

            var (vsyncRow, _) = PDDesignSystem.CreateToggleRow(
                "Sincronização Vertical (VSync)",
                "Elimina cortes de imagem (screen tearing) na tela.",
                GameSettingsManager.VSyncEnabled,
                v => GameSettingsManager.SetVSyncEnabled(v));
            displayCard.Add(vsyncRow);

            var (shRow, _) = PDDesignSystem.CreateToggleRow(
                "Sombras Dinâmicas 4K",
                "Sombras suaves em personagens, construções e arenas.",
                GameSettingsManager.ShadowsEnabled,
                v => GameSettingsManager.SetShadowsEnabled(v));
            displayCard.Add(shRow);

            var (hdRow, _) = PDDesignSystem.CreateToggleRow(
                "Anti-Aliasing MSAA 4× & Super nitidez",
                "Bordas mais suaves em modelos 3D e ambientes.",
                GameSettingsManager.SuperHdEnabled,
                v => GameSettingsManager.SetSuperHdEnabled(v));
            displayCard.Add(hdRow);

            // Qualidade (Baixo / Médio / Alto)
            var qLabel = new Label("PERFIL DE RESOLUÇÃO 3D");
            qLabel.style.fontSize = 10.5f;
            qLabel.style.color = PDDesignSystem.TextMuted;
            qLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            qLabel.style.marginBottom = 6;
            displayCard.Add(qLabel);

            var qRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 10 } };
            _qualityButtons.Clear();
            (GraphicsResolutionTier, string)[] tiers =
            {
                (GraphicsResolutionTier.Low, "DESEMPENHO"),
                (GraphicsResolutionTier.Medium, "EQUILIBRADO"),
                (GraphicsResolutionTier.High, "ULTRA AAA")
            };
            foreach (var (tier, label) in tiers)
            {
                var t = tier;
                var b = new Button(() =>
                {
                    GameSettingsManager.SetResolutionTier(t);
                    RefreshOptionChips();
                }) { text = label };
                b.style.flexGrow = 1;
                b.style.marginRight = 6;
                _qualityButtons.Add((t, b));
                qRow.Add(b);
            }
            displayCard.Add(qRow);

            // FPS
            var fpsLabel = new Label("LIMITE DE QUADROS (QUANDO VSYNC ESTIVER DESLIGADO)");
            fpsLabel.style.fontSize = 10.5f;
            fpsLabel.style.color = PDDesignSystem.TextMuted;
            fpsLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            fpsLabel.style.marginBottom = 6;
            displayCard.Add(fpsLabel);

            var fpsRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            _fpsButtons.Clear();
            foreach (int fps in new[] { 60, 120, 144, 240 })
            {
                int val = fps;
                var b = new Button(() =>
                {
                    GameSettingsManager.SetTargetFrameRate(val);
                    RefreshOptionChips();
                }) { text = $"{val} FPS" };
                b.style.flexGrow = 1;
                b.style.marginRight = 6;
                _fpsButtons.Add((val, b));
                fpsRow.Add(b);
            }
            displayCard.Add(fpsRow);
            leftCol.Add(displayCard);

            // Coluna Direita: Calibração de Brilho & Bloom HDR + Cursor
            var bloomCard = PDDesignSystem.CreateSectionCard("Harmonização de Brilho & Bloom HDR");
            var bloomHint = new Label("Controla a intensidade do brilho luminoso em magias, cristais e luzes. Recomendado: Equilibrado (55%) ou Suave (35%).");
            bloomHint.style.fontSize = 11.5f;
            bloomHint.style.color = PDDesignSystem.TextMuted;
            bloomHint.style.whiteSpace = WhiteSpace.Normal;
            bloomHint.style.marginBottom = 10;
            bloomCard.Add(bloomHint);

            var presetRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 10 } };
            _bloomPresetButtons.Clear();
            (float, string)[] presets =
            {
                (0.00f, "DESLIGADO"),
                (0.35f, "SUAVE"),
                (0.55f, "EQUILIBRADO"),
                (0.85f, "CINEMATOGRÁFICO")
            };
            foreach (var (scale, label) in presets)
            {
                float s = scale;
                var b = new Button(() =>
                {
                    GameSettingsManager.SetBloomIntensityScale(s);
                    HD2DEnvironmentController.HarmonizeActiveSceneVolumes();
                    if (_bloomSlider != null) _bloomSlider.SetValueWithoutNotify(s);
                    if (_bloomValueLbl != null) _bloomValueLbl.text = $"{Mathf.RoundToInt(s * 100f)}%";
                    RefreshOptionChips();
                }) { text = label };
                b.style.flexGrow = 1;
                b.style.marginRight = 6;
                b.style.marginBottom = 4;
                _bloomPresetButtons.Add((s, b));
                presetRow.Add(b);
            }
            bloomCard.Add(presetRow);

            var (bRow, bSlider, bLbl) = PDDesignSystem.CreateSliderRow(
                "Ajuste Fino de Bloom",
                0f, 1f,
                GameSettingsManager.BloomIntensityScale,
                v => $"{Mathf.RoundToInt(v * 100f)}%",
                v =>
                {
                    GameSettingsManager.SetBloomIntensityScale(v);
                    HD2DEnvironmentController.HarmonizeActiveSceneVolumes();
                    RefreshOptionChips();
                });
            _bloomSlider = bSlider;
            _bloomValueLbl = bLbl;
            bloomCard.Add(bRow);
            rightCol.Add(bloomCard);

            var cursorCard = PDDesignSystem.CreateSectionCard("Cursor");
            var (auraRow, _) = PDDesignSystem.CreateToggleRow(
                "Aura de mana celestial",
                "Brilho azul animado na espada, para o cursor não se perder no cenário.",
                GameSettingsManager.CursorManaAuraEnabled,
                v => GameSettingsManager.SetCursorManaAuraEnabled(v));
            cursorCard.Add(auraRow);
            rightCol.Add(cursorCard);

            var cameraCard = PDDesignSystem.CreateSectionCard("Câmera & Combate");
            var (shakeRow, shakeBtn) = CreateLiveToggleRow(
                "Balanço da Tela ao Bater (Screen Shake)",
                "Ativa ou desliga o tremor/balanço da câmera ao acertar golpes, magias e impactos.",
                () => GameSettingsManager.ScreenShakeEnabled,
                v => GameSettingsManager.SetScreenShakeEnabled(v));
            shakeBtn.name = "settings_screen_shake_toggle";
            _screenShakeToggleBtn = shakeBtn;
            cameraCard.Add(shakeRow);
            rightCol.Add(cameraCard);

            page.Add(cols);
            return page;
        }

        private VisualElement BuildAudioPage()
        {
            var page = new VisualElement();
            page.style.flexDirection = FlexDirection.Column;
            var (cols, leftCol, rightCol) = CreateTwoColumnLayout();

            var audioCard = PDDesignSystem.CreateSectionCard("Mixagem de Áudio");
            var (mRow, mSlider, mLbl) = PDDesignSystem.CreateSliderRow(
                "Música (BGM)",
                0f, 1f,
                GameSettingsManager.MusicVolume,
                v => $"{Mathf.RoundToInt(v * 100f)}%",
                v => GameSettingsManager.SetMusicVolume(v));
            _musicSlider = mSlider;
            _musicValueLbl = mLbl;
            audioCard.Add(mRow);

            var (sRow, sSlider, sLbl) = PDDesignSystem.CreateSliderRow(
                "Efeitos & Combate (SFX)",
                0f, 1f,
                GameSettingsManager.SfxVolume,
                v => $"{Mathf.RoundToInt(v * 100f)}%",
                v => GameSettingsManager.SetSfxVolume(v));
            _sfxSlider = sSlider;
            _sfxValueLbl = sLbl;
            audioCard.Add(sRow);

            var (vRow, vSlider, vLbl) = PDDesignSystem.CreateSliderRow(
                "Falas dos Personagens (Vozes)",
                0f, 1f,
                GameSettingsManager.VoiceVolume,
                v => $"{Mathf.RoundToInt(v * 100f)}%",
                v => GameSettingsManager.SetVoiceVolume(v));
            _voiceSlider = vSlider;
            _voiceValueLbl = vLbl;
            audioCard.Add(vRow);
            leftCol.Add(audioCard);

            var infoCard = PDDesignSystem.CreateSectionCard("Dublagem, Cutscenes & Ambiente");
            var note = new Label("• Controla dublagens e falas dos personagens nos diálogos.");
            note.style.fontSize = 11.5f;
            note.style.color = PDDesignSystem.TextPrimary;
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.marginBottom = 6;
            infoCard.Add(note);

            var note2 = new Label("• As cutscenes pós-Boss mantêm sua trilha sonora (BGM) ativa sem conflito de áudio, e os efeitos de combate respondem em tempo real ao ajuste de SFX.");
            note2.style.fontSize = 11;
            note2.style.color = PDDesignSystem.TextMuted;
            note2.style.whiteSpace = WhiteSpace.Normal;
            infoCard.Add(note2);
            rightCol.Add(infoCard);

            page.Add(cols);
            return page;
        }

        private VisualElement BuildControlsAndLanguagePage()
        {
            var page = new VisualElement();
            page.style.flexDirection = FlexDirection.Column;
            var (topCols, leftCol, rightCol) = CreateTwoColumnLayout();

            var padCard = PDDesignSystem.CreateSectionCard("PC Desktop · Teclado/Mouse & Controle (Gamepad)");
            _gamepadStatusLbl = new Label("Dispositivo ativo: Teclado + Mouse (conecte um controle Xbox, PlayStation ou Steam Deck a qualquer momento)");
            _gamepadStatusLbl.style.fontSize = 11;
            _gamepadStatusLbl.style.color = PDDesignSystem.CyanAccent;
            _gamepadStatusLbl.style.whiteSpace = WhiteSpace.Normal;
            _gamepadStatusLbl.style.marginBottom = 8;
            padCard.Add(_gamepadStatusLbl);

            var (rumbleRow, _) = PDDesignSystem.CreateToggleRow(
                "Vibração Tátil do Controle (Rumble)",
                "Feedback tátil em golpes críticos, STUN do Boss e explosões de arena.",
                GameSettingsManager.GamepadRumbleEnabled,
                v => GameSettingsManager.SetGamepadRumbleEnabled(v));
            padCard.Add(rumbleRow);

            var mapLbl = new Label(
                "Controle: os glifos do HUD acompanham Xbox e PlayStation automaticamente. " +
                "Setas, clique esquerdo (atacar) e direito (habilidade 2) seguem como atalhos extras.");
            mapLbl.style.fontSize = 10.5f;
            mapLbl.style.color = PDDesignSystem.TextMuted;
            mapLbl.style.whiteSpace = WhiteSpace.Normal;
            padCard.Add(mapLbl);

            var reviewBtn = PDDesignSystem.CreateButton(
                GameplayTutorialCopy.SettingsReviewButton,
                PDButtonStyle.Sapphire,
                RequestReviewTutorial,
                height: 32f);
            reviewBtn.name = "settings_review_tutorial";
            reviewBtn.style.fontSize = 11.5f;
            reviewBtn.style.alignSelf = Align.FlexStart;
            reviewBtn.style.paddingLeft = 18;
            reviewBtn.style.paddingRight = 18;
            reviewBtn.style.marginTop = 10;
            reviewBtn.style.marginBottom = 0;
            padCard.Add(reviewBtn);

            var pointsGuideBtn = PDDesignSystem.CreateButton(
                LocalizationCatalog.T("REVER GUIA DE PONTOS (ATRIBUTOS E SKILLS)", "REPLAY POINTS GUIDE (ATTRIBUTES & SKILLS)"),
                PDButtonStyle.Sapphire,
                () => { LevelUpPointsTutorialDriver.RequestReplay(); CloseSettings(); },
                height: 32f);
            pointsGuideBtn.userData = PreLocalizedText.Marker;
            pointsGuideBtn.name = "settings_review_points_tutorial";
            pointsGuideBtn.style.fontSize = 11.5f;
            pointsGuideBtn.style.alignSelf = Align.FlexStart;
            pointsGuideBtn.style.paddingLeft = 18;
            pointsGuideBtn.style.paddingRight = 18;
            pointsGuideBtn.style.marginTop = 6;
            pointsGuideBtn.style.marginBottom = 0;
            padCard.Add(pointsGuideBtn);
            leftCol.Add(padCard);

            var langCard = PDDesignSystem.CreateSectionCard("Idioma da Interface & Legendas (7 Idiomas)");
            var langHint = new Label("Altera textos da interface, menus e legendas em tempo real.");
            langHint.style.fontSize = 11;
            langHint.style.color = PDDesignSystem.TextMuted;
            langHint.style.whiteSpace = WhiteSpace.Normal;
            langHint.style.marginBottom = 8;
            langCard.Add(langHint);

            var langRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            _langButtons.Clear();
            foreach (GameLanguage lang in Enum.GetValues(typeof(GameLanguage)))
            {
                var l = lang;
                var b = new Button(() =>
                {
                    GameSettingsManager.SetLanguage(l);
                    RefreshOptionChips();
                }) { text = string.Empty };
                b.name = "settings_lang_btn_" + l;
                b.style.flexDirection = FlexDirection.Row;
                b.style.alignItems = Align.Center;
                b.style.justifyContent = Justify.Center;
                b.style.minWidth = 108;
                b.style.marginRight = 6;
                b.style.marginBottom = 6;

                var flag = LanguageFlagIcons.CreateToolkitFlag(l, width: 22f, height: 15f, marginRight: 7f);
                b.Add(flag);

                var codeLbl = new Label(GameSettingsManager.GetLanguageButtonLabel(l))
                {
                    name = "settings_lang_lbl_" + l,
                    pickingMode = PickingMode.Ignore
                };
                codeLbl.style.fontSize = 13;
                codeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                codeLbl.style.marginLeft = 0;
                codeLbl.style.marginRight = 0;
                codeLbl.style.paddingLeft = 0;
                codeLbl.style.paddingRight = 0;
                b.Add(codeLbl);

                _langButtons.Add((l, b));
                langRow.Add(b);
            }
            langCard.Add(langRow);
            rightCol.Add(langCard);

            page.Add(topCols);
            page.Add(BuildKeybindCard());

            return page;
        }

        private VisualElement BuildCombatLogicPage()
        {
            var page = new VisualElement();
            page.style.flexDirection = FlexDirection.Column;
            var (cols, leftCol, rightCol) = CreateTwoColumnLayout();
            _clToggleButtons.Clear();
            var cfg = CombatLogicSettings.Active;

            // Coluna Esquerda: Alvo & Ataque Automático + Alcance/Ritmo/Empurrão
            var targetCard = PDDesignSystem.CreateSectionCard("Lógica de Combate — Alvo & Ataque Automático");
            var (r1, b1) = PDDesignSystem.CreateToggleRow(
                "Clicar no Monstro → Correr e Atacar Automaticamente",
                "Ao clicar em uma criatura, o herói se move até o alcance real e inicia combos de Normal Hit sem precisar clicar novamente.",
                cfg.ClickEnemyAutoApproachAndAttack,
                v => { CombatLogicSettings.Active.ClickEnemyAutoApproachAndAttack = v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clToggleButtons.Add((() => CombatLogicSettings.Active.ClickEnemyAutoApproachAndAttack, b1));
            targetCard.Add(r1);

            var (r2, b2) = PDDesignSystem.CreateToggleRow(
                "Ir Automaticamente para o Próximo Inimigo ao Matar",
                "Assim que o alvo atual cai, o herói já trava e corre para atacar o próximo monstro vivo mais próximo.",
                cfg.AutoTargetNextEnemyOnKill,
                v => { CombatLogicSettings.Active.AutoTargetNextEnemyOnKill = v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clToggleButtons.Add((() => CombatLogicSettings.Active.AutoTargetNextEnemyOnKill, b2));
            targetCard.Add(r2);

            var (r3, b3) = PDDesignSystem.CreateToggleRow(
                "WASD Cancela Perseguição Automática",
                "Permite interromper a corrida automática instantaneamente ao esquivar ou reposicionar no teclado/controle.",
                cfg.WasdCancelsAutoApproach,
                v => { CombatLogicSettings.Active.WasdCancelsAutoApproach = v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clToggleButtons.Add((() => CombatLogicSettings.Active.WasdCancelsAutoApproach, b3));
            targetCard.Add(r3);

            var (r4, b4) = PDDesignSystem.CreateToggleRow(
                "Reaproximação Automática Pós-Knockback",
                "Se o monstro recuar ou for empurrado, o herói acompanha automaticamente sem travar o auto-attack.",
                cfg.AutoChaseAfterKnockback,
                v => { CombatLogicSettings.Active.AutoChaseAfterKnockback = v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clToggleButtons.Add((() => CombatLogicSettings.Active.AutoChaseAfterKnockback, b4));
            targetCard.Add(r4);
            leftCol.Add(targetCard);

            var physCard = PDDesignSystem.CreateSectionCard("Alcance Real, Ritmo dos Golpes & Empurrão");
            var (mrRow, mrSlider, mrLbl) = PDDesignSystem.CreateSliderRow(
                "Alcance Corpo-a-Corpo (m lógicos)",
                1.20f, 2.60f,
                cfg.MeleeAttackRangeLogical,
                v => $"{v:0.00} ({v * 1.60f:0.0}m visuais)",
                v => { CombatLogicSettings.Active.MeleeAttackRangeLogical = v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clMeleeRangeSlider = mrSlider;
            _clMeleeRangeLbl = mrLbl;
            physCard.Add(mrRow);

            var (swRow, swSlider, swLbl) = PDDesignSystem.CreateSliderRow(
                "Velocidade das Animações de Golpe Normal",
                0.25f, 1.65f,
                cfg.HeroSwingSpeedMultiplier,
                v => $"{v:0.00}×",
                v => { CombatLogicSettings.Active.HeroSwingSpeedMultiplier = v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clSwingSpeedSlider = swSlider;
            _clSwingSpeedLbl = swLbl;
            physCard.Add(swRow);

            var (kbRow, kbSlider, kbLbl) = PDDesignSystem.CreateSliderRow(
                "Empurrão em Crítico de Normal Hit",
                0.00f, 2.00f,
                cfg.CritNormalHitKnockbackMeters,
                v => $"{v:0.00}m",
                v => { CombatLogicSettings.Active.CritNormalHitKnockbackMeters = v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clCritKbSlider = kbSlider;
            _clCritKbLbl = kbLbl;
            physCard.Add(kbRow);
            leftCol.Add(physCard);

            // Coluna Direita: Criaturas, Visibilidade 3D & Encerramento
            var mobCard = PDDesignSystem.CreateSectionCard("Criaturas, Visibilidade & Fim de Batalha");
            var (r5, b5) = PDDesignSystem.CreateToggleRow(
                "Substituir Teleporte Seco de Criaturas por Dash Visível",
                "Impede monstros de desaparecerem instantaneamente ao trocar de platô — usam deslocamento visível com rastro.",
                !cfg.AllowMonsterInstantTeleport,
                v => { CombatLogicSettings.Active.AllowMonsterInstantTeleport = !v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clToggleButtons.Add((() => !CombatLogicSettings.Active.AllowMonsterInstantTeleport, b5));
            mobCard.Add(r5);

            var (r6, b6) = PDDesignSystem.CreateToggleRow(
                "Forçar Criaturas Sempre Visíveis (Anti-Culling 3D)",
                "Mantém animação e renderização ativas mesmo com ossos fora da bind-pose para nenhum bicho sumir.",
                cfg.ForceMonstersAlwaysVisible,
                v => { CombatLogicSettings.Active.ForceMonstersAlwaysVisible = v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clToggleButtons.Add((() => CombatLogicSettings.Active.ForceMonstersAlwaysVisible, b6));
            mobCard.Add(r6);

            var (r7, b7) = PDDesignSystem.CreateToggleRow(
                "Anel Holográfico 3D no Alvo Selecionado",
                "Mostra o indicador luminoso no chão sob a criatura atualmente travada.",
                cfg.ShowTargetGroundRing,
                v => { CombatLogicSettings.Active.ShowTargetGroundRing = v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clToggleButtons.Add((() => CombatLogicSettings.Active.ShowTargetGroundRing, b7));
            mobCard.Add(r7);

            var (r8, b8) = PDDesignSystem.CreateToggleRow(
                "Números Flutuantes de Dano & Crítico",
                "Exibe popups coloridos por elemento, crítico e cura em cima das unidades.",
                cfg.ShowDamagePopups,
                v => { CombatLogicSettings.Active.ShowDamagePopups = v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clToggleButtons.Add((() => CombatLogicSettings.Active.ShowDamagePopups, b8));
            mobCard.Add(r8);

            var (r9, b9) = PDDesignSystem.CreateToggleRow(
                "Exibir Tela de Vitória & Despojos ao Vencer",
                "Abre o resumo completo com SOB, Pó de Cristal, itens e Super Baú do Tesouro.",
                cfg.ShowVictoryLootModal,
                v => { CombatLogicSettings.Active.ShowVictoryLootModal = v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clToggleButtons.Add((() => CombatLogicSettings.Active.ShowVictoryLootModal, b9));
            mobCard.Add(r9);

            var (vbRow, vbSlider, vbLbl) = PDDesignSystem.CreateSliderRow(
                "Tempo de Respiro Pós-Morte (Victory Beat)",
                0.30f, 2.50f,
                cfg.VictoryBeatSeconds,
                v => $"{v:0.0}s",
                v => { CombatLogicSettings.Active.VictoryBeatSeconds = v; GameSettingsManager.SaveCombatLogicSettings(); });
            _clVictoryBeatSlider = vbSlider;
            _clVictoryBeatLbl = vbLbl;
            mobCard.Add(vbRow);
            rightCol.Add(mobCard);

            page.Add(cols);
            return page;
        }

        private VisualElement BuildSystemPage()
        {
            var page = new VisualElement();
            page.style.flexDirection = FlexDirection.Column;
            var (cols, leftCol, rightCol) = CreateTwoColumnLayout();

            // A escolha do Portador de ANU (Kael / Aelira) existe apenas na tela de Criação do Herói ao iniciar o jogo.
            var sysCard = PDDesignSystem.CreateSectionCard("Sessão & Jogo");

            _accountBadgeLbl = new Label();
            _accountBadgeLbl.name = "settings_account_badge";
            _accountBadgeLbl.style.fontSize = 11.5f;
            _accountBadgeLbl.style.color = PDDesignSystem.TextMuted;
            _accountBadgeLbl.style.marginBottom = 10;
            _accountBadgeLbl.style.whiteSpace = WhiteSpace.Normal;
            sysCard.Add(_accountBadgeLbl);

            var btnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween } };

            var menuBtn = PDDesignSystem.CreateButton("◂  MENU PRINCIPAL", PDButtonStyle.Sapphire, () =>
            {
                OnReturnToMainMenuRequested?.Invoke();
                _ui.OpenExclusive(ExclusivePanelId.MainMenu);
            }, height: 38f);
            menuBtn.style.width = Length.Percent(48.5f);
            menuBtn.style.marginBottom = 0;
            btnRow.Add(menuBtn);

            var quitBtn = PDDesignSystem.CreateButton("SAIR PARA O DESKTOP", PDButtonStyle.Danger, GameSettingsManager.QuitGameSafely, height: 38f);
            quitBtn.style.width = Length.Percent(48.5f);
            quitBtn.style.marginBottom = 0;
            btnRow.Add(quitBtn);

            sysCard.Add(btnRow);

            var accountRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginTop = 10 } };

            var logoutBtn = PDDesignSystem.CreateButton("⎋  LOGOUT", PDButtonStyle.Gold, TriggerLogoutFromSettings, height: 38f);
            logoutBtn.name = "settings_logout_btn";
            logoutBtn.style.width = Length.Percent(48.5f);
            logoutBtn.style.marginBottom = 0;
            accountRow.Add(logoutBtn);

            var recoverBtn = PDDesignSystem.CreateButton("🔑  RECUPERAR SENHA", PDButtonStyle.Sapphire, OpenPasswordRecoveryFromSettings, height: 38f);
            recoverBtn.name = "settings_recover_password_btn";
            recoverBtn.style.width = Length.Percent(48.5f);
            recoverBtn.style.marginBottom = 0;
            accountRow.Add(recoverBtn);

            sysCard.Add(accountRow);
            leftCol.Add(sysCard);

            var hintCard = PDDesignSystem.CreateSectionCard("Dicas de combate");
            _hintToggleButtons.Clear();
            var (h1, b1) = PDDesignSystem.CreateToggleRow(
                "Dica de Cristal de Vida",
                "Mostra um aviso com a tecla do cristal quando a vida estiver baixa. Pode ser desligada no próprio aviso.",
                GameSettingsManager.ShowLifeCrystalHint,
                v => GameSettingsManager.SetShowLifeCrystalHint(v));
            hintCard.Add(h1);
            _hintToggleButtons.Add((() => GameSettingsManager.ShowLifeCrystalHint, b1));

            var (h2, b2) = PDDesignSystem.CreateToggleRow(
                "Dica de Cristal de Mana",
                "Mostra um aviso com a tecla do cristal quando a mana estiver baixa. Independente da dica de vida.",
                GameSettingsManager.ShowManaCrystalHint,
                v => GameSettingsManager.SetShowManaCrystalHint(v));
            hintCard.Add(h2);
            _hintToggleButtons.Add((() => GameSettingsManager.ShowManaCrystalHint, b2));
            rightCol.Add(hintCard);

            page.Add(cols);
            return page;
        }

        private void SelectTab(int index)
        {
            for (int i = 0; i < _tabButtons.Count; i++)
            {
                bool active = i == index;
                bool isLast = i == _tabButtons.Count - 1;
                var btn = _tabButtons[i];
                PDDesignSystem.ApplyTabPillStyle(btn, active: active);
                btn.style.height = 38;
                btn.style.paddingLeft = 10;
                btn.style.paddingRight = 12;
                btn.style.marginRight = isLast ? 0 : 8;
                btn.style.marginBottom = 4;

                if (i < _tabLabels.Count && _tabLabels[i] != null)
                    _tabLabels[i].style.color = active ? PDDesignSystem.GoldTitle : PDDesignSystem.TextMuted;
                if (i < _tabIcons.Count && _tabIcons[i] != null)
                    _tabIcons[i].style.unityBackgroundImageTintColor = active
                        ? Color.white
                        : new Color(0.88f, 0.92f, 0.98f, 0.94f);
            }
            for (int i = 0; i < _tabPages.Count; i++)
                _tabPages[i].style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void RefreshFromSettings()
        {
            GameSettingsManager.EnsureLoaded();
            if (_bloomSlider != null) _bloomSlider.SetValueWithoutNotify(GameSettingsManager.BloomIntensityScale);
            if (_bloomValueLbl != null) _bloomValueLbl.text = $"{Mathf.RoundToInt(GameSettingsManager.BloomIntensityScale * 100f)}%";
            if (_musicSlider != null) _musicSlider.SetValueWithoutNotify(GameSettingsManager.MusicVolume);
            if (_musicValueLbl != null) _musicValueLbl.text = $"{Mathf.RoundToInt(GameSettingsManager.MusicVolume * 100f)}%";
            if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(GameSettingsManager.SfxVolume);
            if (_sfxValueLbl != null) _sfxValueLbl.text = $"{Mathf.RoundToInt(GameSettingsManager.SfxVolume * 100f)}%";
            if (_voiceSlider != null) _voiceSlider.SetValueWithoutNotify(GameSettingsManager.VoiceVolume);
            if (_voiceValueLbl != null) _voiceValueLbl.text = $"{Mathf.RoundToInt(GameSettingsManager.VoiceVolume * 100f)}%";

            var cl = CombatLogicSettings.Active;
            foreach (var (getter, btn) in _clToggleButtons)
            {
                if (btn == null || getter == null) continue;
                bool on = getter();
                btn.text = on ? "LIGADO" : "DESLIGADO";
                PDDesignSystem.ApplyTabPillStyle(btn, active: on);
                btn.style.width = 108;
                btn.style.height = 28;
                btn.style.fontSize = 11;
                btn.style.marginRight = 0;
            }
            foreach (var (getter, btn) in _hintToggleButtons)
            {
                if (btn == null || getter == null) continue;
                bool on = getter();
                btn.text = on ? "ATIVADO" : "DESATIVADO";
                btn.style.backgroundImage = StyleKeyword.None;
                btn.style.backgroundColor = on ? new Color(0.10f, 0.42f, 0.34f, 0.92f) : PDDesignSystem.NeutralBg;
                btn.style.color = on ? PDDesignSystem.Emerald : PDDesignSystem.TextMuted;
            }
            ApplyToggleVisual(_screenShakeToggleBtn, GameSettingsManager.ScreenShakeEnabled);
            RefreshAccountBadge();
            if (_clMeleeRangeSlider != null) _clMeleeRangeSlider.SetValueWithoutNotify(cl.MeleeAttackRangeLogical);
            if (_clMeleeRangeLbl != null) _clMeleeRangeLbl.text = $"{cl.MeleeAttackRangeLogical:0.00} ({cl.MeleeAttackRangeLogical * 1.60f:0.0}m visuais)";
            if (_clSwingSpeedSlider != null) _clSwingSpeedSlider.SetValueWithoutNotify(cl.HeroSwingSpeedMultiplier);
            if (_clSwingSpeedLbl != null) _clSwingSpeedLbl.text = $"{cl.HeroSwingSpeedMultiplier:0.00}×";
            if (_clCritKbSlider != null) _clCritKbSlider.SetValueWithoutNotify(cl.CritNormalHitKnockbackMeters);
            if (_clCritKbLbl != null) _clCritKbLbl.text = $"{cl.CritNormalHitKnockbackMeters:0.00}m";
            if (_clVictoryBeatSlider != null) _clVictoryBeatSlider.SetValueWithoutNotify(cl.VictoryBeatSeconds);
            if (_clVictoryBeatLbl != null) _clVictoryBeatLbl.text = $"{cl.VictoryBeatSeconds:0.0}s";

            if (_gamepadStatusLbl != null)
            {
                bool hasPad = UnityEngine.InputSystem.Gamepad.current != null;
                _gamepadStatusLbl.text = hasPad
                    ? $"Controle conectado: {UnityEngine.InputSystem.Gamepad.current.displayName} (troca automática de glifos ativa!)"
                    : "Dispositivo ativo: Teclado + Mouse (conecte um controle Xbox, PlayStation ou Steam Deck a qualquer momento)";
            }

            RefreshOptionChips();
            RefreshBindButtons();
        }

        private VisualElement BuildKeybindCard()
        {
            var card = PDDesignSystem.CreateSectionCard("Atalhos do teclado");
            _bindButtons.Clear();

            _bindHintLbl = new Label("Clique em uma tecla para redefinir. Esc cancela a escuta.");
            _bindHintLbl.style.fontSize = 11;
            _bindHintLbl.style.color = PDDesignSystem.TextMuted;
            _bindHintLbl.style.whiteSpace = WhiteSpace.Normal;
            _bindHintLbl.style.marginBottom = 6;
            card.Add(_bindHintLbl);

            _bindConflictBox = new VisualElement();
            _bindConflictBox.style.display = DisplayStyle.None;
            _bindConflictBox.style.marginBottom = 8;
            _bindConflictBox.style.backgroundColor = new Color(0.11f, 0.09f, 0.04f, 0.92f);
            PDDesignSystem.SetUniformBorder(_bindConflictBox, 1f, PDDesignSystem.GoldBorder);
            PDDesignSystem.SetUniformRadius(_bindConflictBox, 8);
            PDDesignSystem.SetPadding(_bindConflictBox, 10, 12);
            _bindConflictLbl = new Label();
            _bindConflictLbl.style.fontSize = 11.5f;
            _bindConflictLbl.style.color = PDDesignSystem.GoldTitle;
            _bindConflictLbl.style.whiteSpace = WhiteSpace.Normal;
            _bindConflictLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bindConflictBox.Add(_bindConflictLbl);
            var conflictRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 8 } };
            var swapBtn = CreateFramedButton("TROCAR", "btn_login_gold_primary", ConfirmPendingSwap, 32f, goldText: true);
            swapBtn.style.marginRight = 8;
            swapBtn.style.minWidth = 112;
            var cancelConf = CreateFramedButton("CANCELAR", "btn_primary_9slice", HideBindConflict, 32f, goldText: false);
            cancelConf.style.minWidth = 112;
            conflictRow.Add(swapBtn);
            conflictRow.Add(cancelConf);
            _bindConflictBox.Add(conflictRow);
            card.Add(_bindConflictBox);

            string lastGroup = null;
            VisualElement groupGrid = null;
            Color rowIdleBg = new Color(0.043f, 0.071f, 0.141f, 0.90f);
            Color rowHoverBg = new Color(0.075f, 0.125f, 0.235f, 0.96f);
            Color rowIdleBorder = new Color(0.36f, 0.52f, 0.72f, 0.26f);
            Color rowHoverBorder = new Color(0.35f, 0.85f, 0.96f, 0.55f);

            for (int i = 0; i < InputBindingMap.Catalog.Length; i++)
            {
                var info = InputBindingMap.Catalog[i];
                if (info.Group != lastGroup)
                {
                    lastGroup = info.Group;
                    var g = new Label(info.Group.ToUpperInvariant());
                    g.style.fontSize = 10;
                    g.style.letterSpacing = 1.2f;
                    g.style.unityFontStyleAndWeight = FontStyle.Bold;
                    g.style.color = PDDesignSystem.CyanAccent;
                    g.style.marginTop = groupGrid == null ? 4 : 9;
                    g.style.marginBottom = 5;
                    card.Add(g);

                    groupGrid = new VisualElement();
                    groupGrid.style.flexDirection = FlexDirection.Row;
                    groupGrid.style.flexWrap = Wrap.Wrap;
                    groupGrid.style.justifyContent = Justify.FlexStart;
                    card.Add(groupGrid);
                }

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.width = Length.Percent(32.5f);
                row.style.minWidth = 240;
                row.style.height = 36;
                row.style.minHeight = 36;
                row.style.marginRight = Length.Percent(0.8f);
                row.style.marginBottom = 5;
                row.style.paddingLeft = 11;
                row.style.paddingRight = 5;
                row.style.backgroundColor = rowIdleBg;
                PDDesignSystem.SetUniformBorder(row, 1f, rowIdleBorder);
                PDDesignSystem.SetUniformRadius(row, 6);
                row.RegisterCallback<MouseEnterEvent>(_ =>
                {
                    row.style.backgroundColor = rowHoverBg;
                    PDDesignSystem.SetUniformBorder(row, 1f, rowHoverBorder);
                });
                row.RegisterCallback<MouseLeaveEvent>(_ =>
                {
                    row.style.backgroundColor = rowIdleBg;
                    PDDesignSystem.SetUniformBorder(row, 1f, rowIdleBorder);
                });

                var name = new Label(info.Label);
                name.style.flexGrow = 1;
                name.style.flexShrink = 1;
                name.style.minWidth = 0;
                name.style.marginRight = 8;
                name.style.fontSize = 11.5f;
                name.style.color = PDDesignSystem.TextPrimary;
                name.style.unityFontStyleAndWeight = FontStyle.Normal;
                name.style.whiteSpace = WhiteSpace.NoWrap;
                name.style.overflow = Overflow.Hidden;
                name.style.textOverflow = TextOverflow.Ellipsis;
                if (!string.IsNullOrEmpty(info.TooltipText))
                    name.tooltip = info.TooltipText;

                var action = info.Action;
                var btn = CreateKeycapButton(GameInputBindings.KeycapOf(action), () => BeginRebind(action));
                _bindButtons[action] = btn;
                row.Add(name);
                row.Add(btn);
                groupGrid.Add(row);
            }

            var restore = CreateFramedButton("RESTAURAR ATALHOS PADRÃO", "btn_login_gold_primary", () =>
            {
                GameInputBindings.CancelListen();
                HideBindConflict();
                GameInputBindings.RestoreDefaultsAndSave();
                RefreshBindButtons();
                if (_bindHintLbl != null) _bindHintLbl.text = "Atalhos restaurados para o padrão desta conta.";
            }, 34f, goldText: true);
            restore.style.alignSelf = Align.FlexStart;
            restore.style.paddingLeft = 18;
            restore.style.paddingRight = 18;
            restore.style.marginTop = 10;
            card.Add(restore);
            return card;
        }

        private void BeginRebind(GameInputAction action)
        {
            HideBindConflict();
            GameInputBindings.BeginListen(action);
            if (_bindHintLbl != null)
                _bindHintLbl.text = "Aperte a nova tecla para “" + InputBindingMap.InfoOf(action).Label + "”…  (Esc cancela)";
            RefreshBindButtons();
        }

        private void HideBindConflict()
        {
            _hasPendingConflict = false;
            if (_bindConflictBox != null) _bindConflictBox.style.display = DisplayStyle.None;
        }

        private void ConfirmPendingSwap()
        {
            if (!_hasPendingConflict) return;
            GameInputBindings.ConfirmSwap(_pendingBindAction, _pendingBindKey, _pendingConflict);
            HideBindConflict();
            if (_bindHintLbl != null) _bindHintLbl.text = "Teclas trocadas e salvas nesta conta.";
            RefreshBindButtons();
        }

        private void RefreshBindButtons()
        {
            foreach (var kv in _bindButtons)
            {
                if (kv.Value == null) continue;
                bool listening = GameInputBindings.IsListening && GameInputBindings.ListeningAction == kv.Key;
                kv.Value.text = listening ? "…" : GameInputBindings.KeycapOf(kv.Key);
                if (kv.Value.ClassListContains("pd-frame-keycap"))
                    ApplyKeycapMetrics(kv.Value);
            }
        }

        private void Update()
        {
            if (!GameInputBindings.IsListening) return;
            var action = GameInputBindings.ListeningAction;
            if (!GameInputBindings.TryCaptureListenKey(out var key, out bool cancelled)) return;
            if (cancelled)
            {
                if (_bindHintLbl != null) _bindHintLbl.text = "Escuta cancelada.";
                RefreshBindButtons();
                return;
            }

            GameInputBindings.CancelListen();
            if (GameInputBindings.TryRebind(action, key, out var conflict))
            {
                if (_bindHintLbl != null)
                    _bindHintLbl.text = "“" + InputBindingMap.InfoOf(action).Label + "” agora é " + InputBindingMap.Keycap(key) + ". Salvo nesta conta.";
                RefreshBindButtons();
                return;
            }

            _pendingBindAction = action;
            _pendingBindKey = key;
            _pendingConflict = conflict;
            _hasPendingConflict = true;
            if (_bindConflictLbl != null)
                _bindConflictLbl.text = "A tecla " + InputBindingMap.Keycap(key) + " já é usada por “" +
                                        InputBindingMap.InfoOf(conflict).Label + "”. Trocar as duas?";
            if (_bindConflictBox != null) _bindConflictBox.style.display = DisplayStyle.Flex;
            if (_bindHintLbl != null) _bindHintLbl.text = "Conflito detectado. Confirme a troca ou cancele.";
            RefreshBindButtons();
        }

        private void OnDisable()
        {
            GameInputBindings.CancelListen();
        }


        private static readonly Color BindGoldTextDark = new Color(0.035f, 0.055f, 0.100f, 1f);

        /// <summary>
        /// Mesmo padrão do login: backgroundImage 100%, fundo transparente, bordas CSS zeradas.
        /// Arte de Resources/Textures/UI — nada gerado, nada Sprite.Create.
        /// </summary>
        private void ApplyStretchedArt(VisualElement el, string assetName)
        {
            if (el == null || _ui == null) return;
            var tex = _ui.LoadPanelArt(assetName);
            if (tex == null) return;
            el.style.backgroundImage = new StyleBackground(tex);
            el.style.backgroundColor = Color.clear;
            el.style.unityBackgroundImageTintColor = Color.white;
            el.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            el.style.unitySliceLeft = 0;
            el.style.unitySliceRight = 0;
            el.style.unitySliceTop = 0;
            el.style.unitySliceBottom = 0;
            el.style.borderTopWidth = 0;
            el.style.borderBottomWidth = 0;
            el.style.borderLeftWidth = 0;
            el.style.borderRightWidth = 0;
        }

        private Button CreateFramedButton(string text, string artKey, Action onClick, float height, bool goldText)
        {
            var btn = new Button(onClick) { text = text };
            btn.AddToClassList("pd-has-art-bg");
            btn.style.height = height;
            btn.style.fontSize = height >= 42f ? 12.5f : 12f;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.whiteSpace = WhiteSpace.NoWrap;
            btn.style.overflow = Overflow.Hidden;
            btn.style.paddingLeft = 20;
            btn.style.paddingRight = 20;
            btn.style.paddingTop = 0;
            btn.style.paddingBottom = 0;
            btn.style.marginBottom = 0;
            btn.style.color = goldText ? BindGoldTextDark : PDDesignSystem.TextPrimary;
            ApplyStretchedArt(btn, artKey);
            Color idle = Color.white;
            Color hover = goldText
                ? new Color(1.08f, 1.04f, 0.90f, 1f)
                : new Color(0.92f, 1.05f, 1.10f, 1f);
            btn.RegisterCallback<MouseEnterEvent>(_ => btn.style.unityBackgroundImageTintColor = hover);
            btn.RegisterCallback<MouseLeaveEvent>(_ => btn.style.unityBackgroundImageTintColor = idle);
            return btn;
        }


        // Keycap compacto e proporcional para a grade 2 colunas de atalhos (preserva frame_card_slot e pd-frame-keycap).
        private const int BindKeycapSize = 28;
        private static readonly Color BindKeycapLabel = new Color(0.965f, 0.886f, 0.627f, 1f);

        private Button CreateKeycapButton(string text, Action onClick)
        {
            var btn = new Button(onClick) { text = text };
            btn.AddToClassList("pd-keycap");
            btn.AddToClassList("pd-frame-keycap");
            btn.AddToClassList("pd-has-art-bg");
            ApplyStretchedArt(btn, "frame_card_slot");
            ApplyKeycapMetrics(btn);
            Color idle = Color.white;
            Color hover = new Color(1.06f, 1.06f, 1.08f, 1f);
            btn.RegisterCallback<MouseEnterEvent>(_ => btn.style.unityBackgroundImageTintColor = hover);
            btn.RegisterCallback<MouseLeaveEvent>(_ => btn.style.unityBackgroundImageTintColor = idle);
            return btn;
        }

        private static void ApplyKeycapMetrics(Button btn)
        {
            if (btn == null) return;
            string labelText = btn.text ?? "";
            int minW = Mathf.Max(34, BindKeycapSize + 6);
            if (labelText.Length > 2)
                minW = Mathf.Max(minW, labelText.Length * 7 + 18);
            btn.style.minWidth = minW;
            btn.style.width = StyleKeyword.Auto;
            btn.style.flexShrink = 0;
            btn.style.height = BindKeycapSize;
            btn.style.minHeight = BindKeycapSize;
            btn.style.paddingLeft = 7;
            btn.style.paddingRight = 7;
            btn.style.paddingTop = 0;
            btn.style.paddingBottom = 0;
            btn.style.marginTop = 0;
            btn.style.marginBottom = 0;
            btn.style.marginRight = 0;
            btn.style.backgroundColor = Color.clear;
            btn.style.borderTopWidth = 0;
            btn.style.borderBottomWidth = 0;
            btn.style.borderLeftWidth = 0;
            btn.style.borderRightWidth = 0;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.fontSize = 11;
            btn.style.whiteSpace = WhiteSpace.NoWrap;
            btn.style.overflow = Overflow.Visible;
            btn.style.color = BindKeycapLabel;
        }

        public void OpenPasswordRecoveryFromSettings()
        {
            if (_settingsBackdrop == null) return;
            if (_passwordRecoveryOverlay == null)
                _passwordRecoveryOverlay = new PasswordRecoveryOverlayController(_settingsBackdrop);

            var acc = LocalAccountDatabaseService.ActiveLoggedInAccount;
            string prefill = !string.IsNullOrEmpty(acc?.Email) ? acc.Email : (acc?.Username ?? string.Empty);
            _passwordRecoveryOverlay.Open(prefill);
        }

        public void TriggerLogoutFromSettings()
        {
            _passwordRecoveryOverlay?.Close();
            GameInputBindings.CancelListen();

            try { new LocalEncryptedAuthSessionStore().Clear(); } catch { /* ignora em headless */ }
            LocalAccountDatabaseService.LogoutActiveSession();
            GameInputBindings.LoadForAccount(InputBindingMap.DefaultAccountId);
            LoginAndMainMenuPanel.ForceOpenLoginScreenOnNextBoot = true;

            if (OnLogoutRequested != null)
            {
                OnLogoutRequested.Invoke();
                return;
            }

            _ui?.CloseAll();
            var loginPanel = FindFirstObjectByType<LoginAndMainMenuPanel>();
            if (loginPanel != null)
            {
                loginPanel.PerformExternalLogout();
                return;
            }

            if (Application.isPlaying)
                MapTransitionLoadingController.TransitionToScene("PlanetDiscover");
        }

        private static (VisualElement Row, Button ToggleBtn) CreateLiveToggleRow(
            string labelText,
            string descText,
            Func<bool> getter,
            Action<bool> setter)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.marginBottom = 8;
            row.style.paddingBottom = 7;
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new Color(0.36f, 0.50f, 0.70f, 0.16f);

            var left = new VisualElement();
            left.style.flexDirection = FlexDirection.Column;
            left.style.flexGrow = 1;
            left.style.flexShrink = 1;
            left.style.minWidth = 0;
            left.style.paddingRight = 12;

            var lbl = new Label(labelText);
            lbl.style.color = PDDesignSystem.TextPrimary;
            lbl.style.fontSize = 12;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            left.Add(lbl);

            if (!string.IsNullOrEmpty(descText))
            {
                var desc = new Label(descText);
                desc.style.color = PDDesignSystem.TextMuted;
                desc.style.fontSize = 10.5f;
                desc.style.marginTop = 1;
                desc.style.whiteSpace = WhiteSpace.Normal;
                left.Add(desc);
            }
            row.Add(left);

            Button btn = null;
            btn = new Button(() =>
            {
                bool next = !(getter != null && getter());
                setter?.Invoke(next);
                ApplyToggleVisual(btn, next);
            });
            btn.style.width = 108;
            btn.style.height = 28;
            btn.style.flexShrink = 0;
            btn.style.fontSize = 11;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            PDDesignSystem.SetUniformRadius(btn, 6);
            ApplyToggleVisual(btn, getter != null && getter());
            row.Add(btn);

            return (row, btn);
        }

        private static void ApplyToggleVisual(Button btn, bool on)
        {
            if (btn == null) return;
            btn.text = on ? "ATIVADO" : "DESATIVADO";
            btn.style.backgroundImage = StyleKeyword.None;
            btn.style.backgroundColor = on ? new Color(0.10f, 0.42f, 0.34f, 0.92f) : PDDesignSystem.NeutralBg;
            btn.style.color = on ? PDDesignSystem.Emerald : PDDesignSystem.TextMuted;
            PDDesignSystem.SetUniformBorder(btn, 1f, on ? PDDesignSystem.Emerald : PDDesignSystem.NeutralBorder);
        }

        private void RefreshAccountBadge()
        {
            if (_accountBadgeLbl == null) return;
            var acc = LocalAccountDatabaseService.ActiveLoggedInAccount;
            if (acc != null && !string.IsNullOrEmpty(acc.Username))
            {
                string emailPart = !string.IsNullOrEmpty(acc.Email) ? $" · {acc.Email}" : string.Empty;
                _accountBadgeLbl.text = $"Conta ativa: {acc.Username}{emailPart}";
            }
            else
            {
                _accountBadgeLbl.text = "Conta ativa: Sessão Local";
            }
        }

        private void RefreshOptionChips()
        {
            foreach (var (tier, btn) in _qualityButtons)
                PDDesignSystem.ApplyTabPillStyle(btn, active: GameSettingsManager.ResolutionTier == tier);
            foreach (var (fps, btn) in _fpsButtons)
                PDDesignSystem.ApplyTabPillStyle(btn, active: GameSettingsManager.TargetFrameRate == fps);
            foreach (var (scale, btn) in _bloomPresetButtons)
                PDDesignSystem.ApplyTabPillStyle(btn, active: Mathf.Abs(GameSettingsManager.BloomIntensityScale - scale) < 0.06f);
            foreach (var (lang, btn) in _langButtons)
            {
                bool active = GameSettingsManager.CurrentLanguage == lang;
                PDDesignSystem.ApplyTabPillStyle(btn, active: active);
                var lbl = btn.Q<Label>("settings_lang_lbl_" + lang);
                if (lbl != null)
                    lbl.style.color = active ? PDDesignSystem.GoldTitle : PDDesignSystem.TextMuted;
            }
        }
    }
}
