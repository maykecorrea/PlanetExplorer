using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel Oficial AAA de Configurações do Planet Discover (ExclusivePanelId.Settings).
    /// Console cósmico em 5 abas blindado por #SettingsModalRoot em PlanetDiscoverDesignSystem.uss:
    ///   1) Vídeo &amp; Brilho (Tela Cheia, Qualidade, Sombras, VSync, FPS, Calibração de Brilho/Bloom HDR, Cursor, Screen Shake)
    ///   2) Áudio (Música BGM, Efeitos SFX &amp; Falas dos Personagens / Vozes com barras cósmicas ao vivo)
    ///   3) Controles &amp; Atalhos (Sensibilidade da Nave, Gamepad + Vibração, 7 Idiomas, Tutoriais e Grade de Atalhos do Teclado)
    ///   4) Lógica de Combate (Alvo/Auto-Attack, Alcance Real, Ritmo, Empurrão, Visibilidade 3D, Victory Beat)
    ///   5) Conta &amp; Sistema (Sessão ativa, Menu Principal, Logout, Recuperar Senha, Dicas de Combate, Sair)
    /// </summary>
    public sealed class SettingsModalPanel : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private bool _returnToMainMenuOnClose;
        private int _activeTabIndex;

        private readonly List<Button> _tabButtons = new List<Button>();
        private readonly List<Label> _tabLabels = new List<Label>();
        private readonly List<VisualElement> _tabIcons = new List<VisualElement>();
        private readonly List<VisualElement> _tabPages = new List<VisualElement>();

        private readonly List<(GraphicsResolutionTier Tier, Button Btn)> _qualityButtons = new List<(GraphicsResolutionTier, Button)>();
        private Label _qualitySummaryLbl;
        private readonly List<(int Fps, Button Btn)> _fpsButtons = new List<(int, Button)>();
        private readonly List<(float Scale, Button Btn)> _bloomPresetButtons = new List<(float, Button)>();
        private readonly List<(float Sens, Button Btn)> _shipSensPresetButtons = new List<(float, Button)>();
        private readonly List<(GameLanguage Lang, Button Btn)> _langButtons = new List<(GameLanguage, Button)>();

        private sealed class ToggleBinding
        {
            public Func<bool> Getter;
            public Button Btn;
            public string OnLabel;
            public string OffLabel;
            public Action<bool> ApplyVisual;
        }

        private readonly List<ToggleBinding> _allToggles = new List<ToggleBinding>();
        private readonly List<(int TabIndex, CosmicSliderBar Bar, Slider Slider)> _cosmicSliders = new List<(int, CosmicSliderBar, Slider)>();

        private Slider _bloomSlider;
        private Label _bloomValueLbl;
        private Slider _musicSlider;
        private Label _musicValueLbl;
        private Slider _sfxSlider;
        private Label _sfxValueLbl;
        private Slider _ambientSlider;
        private Label _ambientValueLbl;
        private Slider _voiceSlider;
        private Label _voiceValueLbl;
        private Slider _shipSensSlider;
        private Label _shipSensValueLbl;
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
        private Slider _clMeleeRangeSlider;
        private Label _clMeleeRangeLbl;
        private Slider _clSwingSpeedSlider;
        private Label _clSwingSpeedLbl;
        private Slider _clCritKbSlider;
        private Label _clCritKbLbl;
        private Slider _clVictoryBeatSlider;
        private Label _clVictoryBeatLbl;

        private VisualElement _settingsBackdrop;
        private ScrollView _contentScroll;
        private Label _accountBadgeLbl;
        private PasswordRecoveryOverlayController _passwordRecoveryOverlay;
        private float _pulseTime;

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
            _allToggles.Clear();
            _cosmicSliders.Clear();

            var backdrop = new VisualElement { name = "SettingsModalRoot" };
            backdrop.AddToClassList("pd-modal-backdrop");
            backdrop.AddToClassList("pd-settings-root");
            backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            backdrop.AddToClassList(SolidTextBackdrop.SkipClass);
            backdrop.pickingMode = PickingMode.Position;
            _settingsBackdrop = backdrop;

            var aaaSheet = Resources.Load<StyleSheet>("UI/SettingsModalAaa");
            if (aaaSheet != null) backdrop.styleSheets.Add(aaaSheet);

            var window = new VisualElement { name = "SettingsModalWindow" };
            window.AddToClassList("pd-glass");
            window.AddToClassList("pd-settings-window");
            AttachWindowCornerOrnaments(window);
            PDDesignSystem.AttachSoftModalBacklight(backdrop, window);

            // ── Cabeçalho Cósmico AAA ───────────────────────────────────────────────
            var header = new VisualElement();
            header.AddToClassList("pd-settings-header");

            var headerLeft = new VisualElement();
            headerLeft.AddToClassList("pd-settings-header-left");

            var kickerRow = new VisualElement();
            kickerRow.AddToClassList("pd-settings-kicker-row");
            var kicker = new Label("✦ CONFIGURAÇÕES DO SISTEMA ✦");
            kicker.AddToClassList("pd-settings-kicker");
            kicker.AddToClassList("pd-settings-styled");
            kicker.AddToClassList(PDDesignSystem.TypoFixedClass);
            kickerRow.Add(kicker);
            headerLeft.Add(kickerRow);

            var title = new Label("CONFIGURAÇÕES");
            title.AddToClassList("pd-title");
            title.AddToClassList("pd-settings-title");
            title.AddToClassList("pd-settings-styled");
            title.AddToClassList(PDDesignSystem.TypoFixedClass);
            headerLeft.Add(title);

            var subtitle = new Label("Personalize gráficos, equilíbrio de brilho/Bloom, áudio, atalhos do teclado, controle Gamepad e idioma.");
            subtitle.AddToClassList("pd-settings-subtitle");
            subtitle.AddToClassList("pd-settings-styled");
            subtitle.AddToClassList(PDDesignSystem.TypoFixedClass);
            headerLeft.Add(subtitle);
            header.Add(headerLeft);

            var closeBtn = CreateSettingsActionButton("✕  FECHAR", "pd-settings-btn-close", CloseSettings, height: 34f);
            header.Add(closeBtn);
            window.Add(header);

            window.Add(CreateSettingsDivider());

            // ── Barra de 5 Abas Simétricas ──────────────────────────────────────────
            var tabsBar = new VisualElement();
            tabsBar.AddToClassList("pd-settings-tabs-bar");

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
                var tabBtn = new Button(() => SelectTab(idx)) { text = string.Empty };
                tabBtn.tooltip = tabDefs[i].Title;
                tabBtn.AddToClassList("pd-settings-styled");
                tabBtn.AddToClassList("pd-settings-tab");
                tabBtn.AddToClassList(PDDesignSystem.TypoFixedClass);
                if (isLast) tabBtn.AddToClassList("pd-settings-tab--last");
                if (idx == 0) tabBtn.AddToClassList("pd-settings-tab--active");

                VisualElement iconEl = null;
                var iconTex = Resources.Load<Texture2D>(tabDefs[i].IconPath);
                if (iconTex != null)
                {
                    iconEl = new VisualElement { name = $"settings_tab_icon_{idx}" };
                    iconEl.style.width = 24;
                    iconEl.style.height = 24;
                    iconEl.style.marginRight = 8;
                    iconEl.style.flexShrink = 0;
                    iconEl.style.backgroundImage = new StyleBackground(iconTex);
                    iconEl.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    iconEl.pickingMode = PickingMode.Ignore;
                    tabBtn.Add(iconEl);
                }

                var lbl = new Label(tabDefs[i].Title) { name = $"settings_tab_label_{idx}" };
                lbl.AddToClassList("pd-settings-tab-label");
                lbl.AddToClassList("pd-settings-styled");
                lbl.AddToClassList(PDDesignSystem.TypoFixedClass);
                lbl.pickingMode = PickingMode.Ignore;
                tabBtn.Add(lbl);

                _tabButtons.Add(tabBtn);
                _tabLabels.Add(lbl);
                _tabIcons.Add(iconEl);
                tabsBar.Add(tabBtn);
            }
            window.Add(tabsBar);

            // ── Container com Scroll Responsivo Blindado (Zero Vazamento sobre Rodapé)
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("pd-settings-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.contentContainer.style.flexDirection = FlexDirection.Column;
            scroll.contentContainer.style.paddingBottom = 14;
            _contentScroll = scroll;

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
            window.Add(scroll);

            // ── Rodapé Padronizado AAA ──────────────────────────────────────────────
            window.Add(CreateSettingsDivider());
            var footer = new VisualElement();
            footer.AddToClassList("pd-settings-footer");

            var resetBtn = CreateSettingsActionButton("RESTAURAR PADRÕES", "pd-settings-btn-slate", () =>
            {
                GameSettingsManager.ResetToDefaults();
                RefreshFromSettings();
            }, height: 38f);
            resetBtn.style.minWidth = 196;
            footer.Add(resetBtn);

            var saveCloseBtn = CreateSettingsActionButton("SALVAR & VOLTAR  ▸", "pd-settings-btn-gold", CloseSettings, height: 40f);
            saveCloseBtn.style.minWidth = 214;
            saveCloseBtn.style.fontSize = 12.5f;
            footer.Add(saveCloseBtn);

            window.Add(footer);
            backdrop.Add(window);

            // Breakpoints responsivos (720p → 4K): classes no root, histerese pequena para não oscilar
            backdrop.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                float w = evt.newRect.width;
                float h = evt.newRect.height;
                if (w < 1 || h < 1) return;
                backdrop.EnableInClassList("pd-settings-root--narrow", w < (backdrop.ClassListContains("pd-settings-root--narrow") ? 1040f : 1000f));
                backdrop.EnableInClassList("pd-settings-root--short", h < (backdrop.ClassListContains("pd-settings-root--short") ? 670f : 640f));
            });
            PanelTransitionAnimator.SetZoomTarget(backdrop, window);

            // Pulso luminoso suave nas barras cósmicas de %/sliders somente enquanto o modal está visível
            backdrop.schedule.Execute(() =>
            {
                if (_settingsBackdrop == null || _settingsBackdrop.panel == null) return;
                if (_settingsBackdrop.resolvedStyle.display == DisplayStyle.None) return;
                _pulseTime += 0.045f;
                for (int i = 0; i < _cosmicSliders.Count; i++)
                {
                    if (_cosmicSliders[i].TabIndex == _activeTabIndex)
                        _cosmicSliders[i].Bar.TickPulse(_pulseTime);
                }
            }).Every(45);

            SelectTab(0);
            RefreshFromSettings();
            _ui.RegisterPanel(ExclusivePanelId.Settings, backdrop);
        }

        private static VisualElement CreateSettingsDivider()
        {
            var line = new VisualElement();
            line.AddToClassList("pd-settings-divider");
            return line;
        }

        private static (VisualElement Row, VisualElement LeftCol, VisualElement RightCol) CreateTwoColumnLayout()
        {
            var row = new VisualElement();
            row.AddToClassList("pd-settings-cols");

            var left = new VisualElement();
            left.AddToClassList("pd-settings-col-left");

            var right = new VisualElement();
            right.AddToClassList("pd-settings-col-right");

            row.Add(left);
            row.Add(right);
            return (row, left, right);
        }

        private static VisualElement CreateSectionCard(string sectionTitle, bool goldAccent = false, VisualElement headerRightAccessory = null)
        {
            var card = new VisualElement();
            card.AddToClassList("pd-settings-card");

            if (!string.IsNullOrEmpty(sectionTitle))
            {
                var head = new VisualElement();
                head.AddToClassList("pd-settings-card-header");

                var headLeft = new VisualElement();
                headLeft.AddToClassList("pd-settings-card-header-left");

                var accent = new VisualElement();
                accent.AddToClassList("pd-settings-card-accent");
                if (goldAccent) accent.AddToClassList("pd-settings-card-accent--gold");
                headLeft.Add(accent);

                var titleLbl = new Label(sectionTitle.ToUpperInvariant());
                titleLbl.AddToClassList("pd-settings-card-title");
                titleLbl.AddToClassList("pd-settings-styled");
                titleLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
                headLeft.Add(titleLbl);
                head.Add(headLeft);

                if (headerRightAccessory != null)
                    head.Add(headerRightAccessory);

                card.Add(head);
            }

            return card;
        }

        private static Label CreateSubLabel(string text)
        {
            var lbl = new Label(text);
            lbl.AddToClassList("pd-settings-sublabel");
            lbl.AddToClassList("pd-settings-styled");
            lbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            return lbl;
        }

        private static Label CreateHintLabel(string text)
        {
            var lbl = new Label(text);
            lbl.AddToClassList("pd-settings-hint");
            lbl.AddToClassList("pd-settings-styled");
            lbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            return lbl;
        }

        private static Button CreateSettingsActionButton(string text, string variantClass, Action onClick, float height = 38f)
        {
            var btn = new Button(onClick) { text = text };
            btn.AddToClassList("pd-settings-styled");
            btn.AddToClassList("pd-settings-btn");
            btn.AddToClassList(variantClass);
            btn.AddToClassList(PDDesignSystem.TypoFixedClass);
            btn.style.height = height;
            btn.style.minHeight = height;
            return btn;
        }

        private static Button CreateSessionActionCardButton(
            string titleText,
            string subtitleText,
            string iconResourcePath,
            string variantClass,
            Action onClick)
        {
            var btn = new Button(onClick) { text = string.Empty };
            btn.AddToClassList("pd-settings-styled");
            btn.AddToClassList("pd-settings-btn");
            btn.AddToClassList("pd-settings-session-btn");
            btn.AddToClassList(variantClass);
            btn.AddToClassList(PDDesignSystem.TypoFixedClass);
            btn.tooltip = string.IsNullOrEmpty(subtitleText) ? titleText : $"{titleText} — {subtitleText}";

            var crest = new VisualElement { pickingMode = PickingMode.Ignore };
            crest.AddToClassList("pd-settings-session-crest");
            var iconTex = !string.IsNullOrEmpty(iconResourcePath)
                ? Resources.Load<Texture2D>(iconResourcePath)
                : null;
            if (iconTex != null)
            {
                var iconEl = new VisualElement { pickingMode = PickingMode.Ignore };
                iconEl.AddToClassList("pd-settings-session-icon");
                iconEl.style.backgroundImage = new StyleBackground(iconTex);
                crest.Add(iconEl);
            }
            btn.Add(crest);

            var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            textCol.AddToClassList("pd-settings-session-textcol");

            var titleLbl = new Label(titleText ?? string.Empty) { name = "pd_btn_png_label", pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("pd-settings-session-title");
            titleLbl.AddToClassList("pd-settings-styled");
            titleLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            textCol.Add(titleLbl);

            if (!string.IsNullOrEmpty(subtitleText))
            {
                var subLbl = new Label(subtitleText) { pickingMode = PickingMode.Ignore };
                subLbl.AddToClassList("pd-settings-session-sub");
                subLbl.AddToClassList("pd-settings-styled");
                subLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
                textCol.Add(subLbl);
            }

            btn.Add(textCol);
            return btn;
        }

        private (VisualElement Row, Button ToggleBtn) CreateSettingsToggleRow(
            string labelText,
            string descText,
            Func<bool> getter,
            Action<bool> setter,
            string onLabel = "ATIVADO",
            string offLabel = "DESATIVADO")
        {
            var row = new VisualElement();
            row.AddToClassList("pd-settings-row");

            var left = new VisualElement();
            left.AddToClassList("pd-settings-row-text");

            var lbl = new Label(labelText);
            lbl.AddToClassList("pd-settings-row-title");
            lbl.AddToClassList("pd-settings-styled");
            lbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            left.Add(lbl);

            if (!string.IsNullOrEmpty(descText))
            {
                var desc = new Label(descText);
                desc.AddToClassList("pd-settings-row-desc");
                desc.AddToClassList("pd-settings-styled");
                desc.AddToClassList(PDDesignSystem.TypoFixedClass);
                left.Add(desc);
            }
            row.Add(left);

            bool state = getter != null && getter();
            var ledState = new ToggleLedState { IsOn = state };

            Button btn = null;
            Action<bool> applyVisual = on =>
            {
                ledState.IsOn = on;
                if (btn == null) return;
                btn.text = on ? onLabel : offLabel;
                btn.EnableInClassList("pd-settings-toggle--on", on);
                btn.EnableInClassList("pd-settings-toggle--off", !on);
                btn.MarkDirtyRepaint();
            };

            btn = new Button(() =>
            {
                bool next = !(getter != null && getter());
                setter?.Invoke(next);
                applyVisual(next);
            });
            btn.AddToClassList("pd-settings-styled");
            btn.AddToClassList("pd-settings-toggle");
            btn.AddToClassList(PDDesignSystem.TypoFixedClass);
            AttachToggleLedOrb(btn, ledState);
            applyVisual(state);
            row.Add(btn);

            _allToggles.Add(new ToggleBinding
            {
                Getter = getter,
                Btn = btn,
                OnLabel = onLabel,
                OffLabel = offLabel,
                ApplyVisual = applyVisual
            });

            return (row, btn);
        }

        private (VisualElement Row, Slider Slider, Label ValueLabel) CreateCosmicSliderRow(
            int tabIndex,
            string labelText,
            float min,
            float max,
            float initialValue,
            Func<float, string> formatter,
            Action<float> onChanged,
            Color gradStart,
            Color gradMid,
            Color gradEnd,
            float phaseOffset)
        {
            var block = new VisualElement();
            block.AddToClassList("pd-settings-slider-block");

            var head = new VisualElement();
            head.AddToClassList("pd-settings-slider-head");

            var lbl = new Label(labelText);
            lbl.AddToClassList("pd-settings-slider-label");
            lbl.AddToClassList("pd-settings-styled");
            lbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            head.Add(lbl);

            float clamped = Mathf.Clamp(initialValue, min, max);
            var valLbl = new Label(formatter != null ? formatter(clamped) : $"{clamped:0}");
            valLbl.AddToClassList("pd-settings-value-badge");
            valLbl.AddToClassList("pd-settings-styled");
            valLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            head.Add(valLbl);
            block.Add(head);

            var trackHost = new VisualElement();
            trackHost.AddToClassList("pd-settings-slider-track-host");

            float initialNorm = max > min ? (clamped - min) / (max - min) : 0f;
            var bar = new CosmicSliderBar(gradStart, gradMid, gradEnd, phaseOffset);
            bar.AddToClassList("pd-settings-slider-canvas");
            bar.AddToClassList(SolidTextBackdrop.SkipClass);
            bar.pickingMode = PickingMode.Ignore;
            bar.SetNormalized(initialNorm);
            trackHost.Add(bar);

            var slider = new Slider(min, max) { value = clamped };
            slider.AddToClassList("pd-settings-slider");
            slider.AddToClassList("pd-settings-styled");
            trackHost.Add(slider);

            block.RegisterCallback<MouseEnterEvent>(_ => bar.SetHovered(true));
            block.RegisterCallback<MouseLeaveEvent>(_ => bar.SetHovered(false));

            slider.RegisterValueChangedCallback(evt =>
            {
                float norm = max > min ? (evt.newValue - min) / (max - min) : 0f;
                bar.SetNormalized(norm);
                valLbl.text = formatter != null ? formatter(evt.newValue) : $"{evt.newValue:0}";
                onChanged?.Invoke(evt.newValue);
            });

            _cosmicSliders.Add((tabIndex, bar, slider));
            block.Add(trackHost);
            return (block, slider, valLbl);
        }

        private void SyncAllCosmicSliderBars()
        {
            for (int i = 0; i < _cosmicSliders.Count; i++)
            {
                var (_, bar, slider) = _cosmicSliders[i];
                if (bar == null || slider == null) continue;
                float span = slider.highValue - slider.lowValue;
                float norm = span > 0.0001f ? (slider.value - slider.lowValue) / span : 0f;
                bar.SetNormalized(norm);
            }
        }

        private VisualElement BuildVideoAndBloomPage()
        {
            var page = new VisualElement();
            page.AddToClassList("pd-settings-page");
            var (cols, leftCol, rightCol) = CreateTwoColumnLayout();

            // ── Coluna Esquerda: Exibição & Performance ─────────────────────────────
            var displayCard = CreateSectionCard("Exibição & Qualidade Gráfica (PC Desktop)");
            var (fsRow, _) = CreateSettingsToggleRow(
                "Tela Cheia sem Bordas",
                "Usa a resolução nativa do monitor em tela cheia limpa.",
                () => GameSettingsManager.FullscreenEnabled,
                v => GameSettingsManager.SetFullscreenEnabled(v));
            displayCard.Add(fsRow);

            var (vsyncRow, _) = CreateSettingsToggleRow(
                "Sincronização Vertical (VSync)",
                "Elimina cortes de imagem (screen tearing) na tela.",
                () => GameSettingsManager.VSyncEnabled,
                v => GameSettingsManager.SetVSyncEnabled(v));
            displayCard.Add(vsyncRow);

            var (shRow, _) = CreateSettingsToggleRow(
                "Sombras Dinâmicas",
                "Sombras suaves em personagens, construções e arenas (alcance automático por perfil).",
                () => GameSettingsManager.ShadowsEnabled,
                v => GameSettingsManager.SetShadowsEnabled(v));
            displayCard.Add(shRow);

            var (hdRow, _) = CreateSettingsToggleRow(
                "MSAA 4× & Super Nitidez",
                "Suaviza bordas 3D conforme o motor ativo (FXAA no Desempenho, SMAA/2× no Equilibrado, MSAA 4× no Ultra).",
                () => GameSettingsManager.SuperHdEnabled,
                v => GameSettingsManager.SetSuperHdEnabled(v));
            displayCard.Add(hdRow);

            // Perfil de Resolução 3D
            displayCard.Add(CreateSubLabel("PERFIL DE RESOLUÇÃO 3D"));
            var qRow = new VisualElement();
            qRow.AddToClassList("pd-settings-seg-group");
            _qualityButtons.Clear();
            (GraphicsResolutionTier, string)[] tiers =
            {
                (GraphicsResolutionTier.Low, "DESEMPENHO"),
                (GraphicsResolutionTier.Medium, "EQUILIBRADO"),
                (GraphicsResolutionTier.High, "ULTRA AAA")
            };
            for (int i = 0; i < tiers.Length; i++)
            {
                var (tier, label) = tiers[i];
                var t = tier;
                var b = new Button(() =>
                {
                    GameSettingsManager.SetResolutionTier(t);
                    RefreshOptionChips();
                }) { text = label };
                b.AddToClassList("pd-settings-styled");
                b.AddToClassList("pd-settings-chip");
                b.AddToClassList(PDDesignSystem.TypoFixedClass);
                if (i == tiers.Length - 1) b.AddToClassList("pd-settings-chip--last");
                _qualityButtons.Add((t, b));
                qRow.Add(b);
            }
            displayCard.Add(qRow);
            _qualitySummaryLbl = new Label(GameSettingsManager.GetQualityTierSummary(GameSettingsManager.ResolutionTier));
            _qualitySummaryLbl.style.fontSize = 11;
            _qualitySummaryLbl.style.color = new Color(0.72f, 0.84f, 0.96f, 0.88f);
            _qualitySummaryLbl.style.marginTop = 2;
            _qualitySummaryLbl.style.marginBottom = 8;
            _qualitySummaryLbl.style.whiteSpace = WhiteSpace.Normal;
            displayCard.Add(_qualitySummaryLbl);

            // Limite de Quadros (FPS)
            displayCard.Add(CreateSubLabel("LIMITE DE QUADROS (QUANDO VSYNC ESTIVER DESLIGADO)"));
            var fpsRow = new VisualElement();
            fpsRow.AddToClassList("pd-settings-seg-group");
            fpsRow.style.marginBottom = 0;
            _fpsButtons.Clear();
            int[] fpsList = { 60, 120, 144, 240 };
            for (int i = 0; i < fpsList.Length; i++)
            {
                int val = fpsList[i];
                var b = new Button(() =>
                {
                    GameSettingsManager.SetTargetFrameRate(val);
                    RefreshOptionChips();
                }) { text = $"{val} FPS" };
                b.AddToClassList("pd-settings-styled");
                b.AddToClassList("pd-settings-chip");
                b.AddToClassList(PDDesignSystem.TypoFixedClass);
                if (i == fpsList.Length - 1) b.AddToClassList("pd-settings-chip--last");
                _fpsButtons.Add((val, b));
                fpsRow.Add(b);
            }
            displayCard.Add(fpsRow);
            leftCol.Add(displayCard);

            // ── Coluna Direita: Bloom HDR, Cursor & Câmera ──────────────────────────
            var bloomCard = CreateSectionCard("Harmonização de Brilho & Bloom HDR", goldAccent: true);
            bloomCard.Add(CreateHintLabel("Controla a intensidade do brilho luminoso em magias, cristais e luzes. Recomendado: Equilibrado (55%) ou Suave (35%)."));

            var presetRow = new VisualElement();
            presetRow.AddToClassList("pd-settings-seg-group");
            _bloomPresetButtons.Clear();
            (float, string)[] presets =
            {
                (0.00f, "DESLIGADO"),
                (0.35f, "SUAVE"),
                (0.55f, "EQUILIBRADO"),
                (0.85f, "CINEMATOGRÁFICO")
            };
            for (int i = 0; i < presets.Length; i++)
            {
                var (scale, label) = presets[i];
                float s = scale;
                var b = new Button(() =>
                {
                    GameSettingsManager.SetBloomIntensityScale(s);
                    HD2DEnvironmentController.HarmonizeActiveSceneVolumes();
                    if (_bloomSlider != null) _bloomSlider.SetValueWithoutNotify(s);
                    if (_bloomValueLbl != null) _bloomValueLbl.text = $"{Mathf.RoundToInt(s * 100f)}%";
                    SyncAllCosmicSliderBars();
                    RefreshOptionChips();
                }) { text = label };
                b.AddToClassList("pd-settings-styled");
                b.AddToClassList("pd-settings-chip");
                b.AddToClassList(PDDesignSystem.TypoFixedClass);
                if (i == presets.Length - 1) b.AddToClassList("pd-settings-chip--last");
                _bloomPresetButtons.Add((s, b));
                presetRow.Add(b);
            }
            bloomCard.Add(presetRow);

            var (bRow, bSlider, bLbl) = CreateCosmicSliderRow(
                tabIndex: 0,
                labelText: "Ajuste Fino de Bloom",
                min: 0f,
                max: 1f,
                initialValue: GameSettingsManager.BloomIntensityScale,
                formatter: v => $"{Mathf.RoundToInt(v * 100f)}%",
                onChanged: v =>
                {
                    GameSettingsManager.SetBloomIntensityScale(v);
                    HD2DEnvironmentController.HarmonizeActiveSceneVolumes();
                    RefreshOptionChips();
                },
                gradStart: new Color(0.12f, 0.56f, 0.90f, 1f),
                gradMid: new Color(0.30f, 0.88f, 0.99f, 1f),
                gradEnd: new Color(0.98f, 0.82f, 0.36f, 1f),
                phaseOffset: 0.2f);
            bRow.style.marginBottom = 0;
            _bloomSlider = bSlider;
            _bloomValueLbl = bLbl;
            bloomCard.Add(bRow);
            rightCol.Add(bloomCard);

            var cursorCard = CreateSectionCard("Cursor");
            var (auraRow, _) = CreateSettingsToggleRow(
                "Aura de mana celestial",
                "Brilho azul animado na espada, para o cursor não se perder no cenário.",
                () => GameSettingsManager.CursorManaAuraEnabled,
                v => GameSettingsManager.SetCursorManaAuraEnabled(v));
            auraRow.style.marginBottom = 0;
            cursorCard.Add(auraRow);
            rightCol.Add(cursorCard);

            var cameraCard = CreateSectionCard("Câmera & Combate");
            var (camModeRow, camModeBtn) = CreateSettingsToggleRow(
                "Câmera Fluida Automática",
                "Ligado: câmera acompanha e rotaciona suavemente atrás do herói. Desligado: Câmera Livre manual 360° (também alternável no ícone de câmera do HUD).",
                () => GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow,
                v => GameSettingsManager.SetCameraFollowMode(v ? CameraFollowMode.FluidAutoFollow : CameraFollowMode.FreeManual));
            camModeBtn.name = "settings_camera_follow_mode_toggle";
            cameraCard.Add(camModeRow);

            var (shakeRow, shakeBtn) = CreateSettingsToggleRow(
                "Balanço da Tela ao Bater (Screen Shake)",
                "Ativa ou desliga o tremor/balanço da câmera ao acertar golpes, magias e impactos.",
                () => GameSettingsManager.ScreenShakeEnabled,
                v => GameSettingsManager.SetScreenShakeEnabled(v));
            shakeRow.style.marginBottom = 0;
            shakeBtn.name = "settings_screen_shake_toggle";
            cameraCard.Add(shakeRow);
            rightCol.Add(cameraCard);

            page.Add(cols);
            return page;
        }

        private VisualElement BuildAudioPage()
        {
            var page = new VisualElement();
            page.AddToClassList("pd-settings-page");
            var (cols, leftCol, rightCol) = CreateTwoColumnLayout();

            var audioCard = CreateSectionCard("Mixagem de Áudio", goldAccent: true);
            var (mRow, mSlider, mLbl) = CreateCosmicSliderRow(
                tabIndex: 1,
                labelText: "Música (BGM)",
                min: 0f,
                max: 1f,
                initialValue: GameSettingsManager.MusicVolume,
                formatter: v => $"{Mathf.RoundToInt(v * 100f)}%",
                onChanged: v => GameSettingsManager.SetMusicVolume(v),
                gradStart: new Color(0.32f, 0.36f, 0.92f, 1f),
                gradMid: new Color(0.24f, 0.82f, 0.98f, 1f),
                gradEnd: new Color(0.62f, 0.97f, 0.90f, 1f),
                phaseOffset: 0.4f);
            _musicSlider = mSlider;
            _musicValueLbl = mLbl;
            audioCard.Add(mRow);

            var (sRow, sSlider, sLbl) = CreateCosmicSliderRow(
                tabIndex: 1,
                labelText: "Efeitos de Combate (SFX)",
                min: 0f,
                max: 1f,
                initialValue: GameSettingsManager.SfxVolume,
                formatter: v => $"{Mathf.RoundToInt(v * 100f)}%",
                onChanged: v => GameSettingsManager.SetSfxVolume(v),
                gradStart: new Color(0.14f, 0.56f, 0.92f, 1f),
                gradMid: new Color(0.26f, 0.88f, 0.82f, 1f),
                gradEnd: new Color(0.95f, 0.80f, 0.36f, 1f),
                phaseOffset: 1.5f);
            _sfxSlider = sSlider;
            _sfxValueLbl = sLbl;
            audioCard.Add(sRow);

            var (aRow, aSlider, aLbl) = CreateCosmicSliderRow(
                tabIndex: 1,
                labelText: "Ambiente",
                min: 0f,
                max: 1f,
                initialValue: GameSettingsManager.AmbientVolume,
                formatter: v => $"{Mathf.RoundToInt(v * 100f)}%",
                onChanged: v => GameSettingsManager.SetAmbientVolume(v),
                gradStart: new Color(0.14f, 0.56f, 0.92f, 1f),
                gradMid: new Color(0.26f, 0.88f, 0.82f, 1f),
                gradEnd: new Color(0.95f, 0.80f, 0.36f, 1f),
                phaseOffset: 2.0f);
            _ambientSlider = aSlider;
            _ambientValueLbl = aLbl;
            audioCard.Add(aRow);

            var (vRow, vSlider, vLbl) = CreateCosmicSliderRow(
                tabIndex: 1,
                labelText: "Falas dos Personagens (Vozes)",
                min: 0f,
                max: 1f,
                initialValue: GameSettingsManager.VoiceVolume,
                formatter: v => $"{Mathf.RoundToInt(v * 100f)}%",
                onChanged: v => GameSettingsManager.SetVoiceVolume(v),
                gradStart: new Color(0.46f, 0.32f, 0.90f, 1f),
                gradMid: new Color(0.84f, 0.56f, 0.96f, 1f),
                gradEnd: new Color(0.99f, 0.86f, 0.54f, 1f),
                phaseOffset: 2.6f);
            vRow.style.marginBottom = 0;
            _voiceSlider = vSlider;
            _voiceValueLbl = vLbl;
            audioCard.Add(vRow);
            leftCol.Add(audioCard);

            var infoCard = CreateSectionCard("Dublagem, Cutscenes & Ambiente");
            var block1 = new VisualElement();
            block1.AddToClassList("pd-settings-info-block");
            var note = new Label("• Controla dublagens e falas dos personagens nos diálogos.");
            note.AddToClassList("pd-settings-info-text");
            note.AddToClassList("pd-settings-styled");
            note.AddToClassList(PDDesignSystem.TypoFixedClass);
            block1.Add(note);
            infoCard.Add(block1);

            var block2 = new VisualElement();
            block2.AddToClassList("pd-settings-info-block");
            block2.AddToClassList("pd-settings-info-block--gold");
            block2.style.marginBottom = 0;
            var note2 = new Label("• As cutscenes pós-Boss mantêm sua trilha sonora (BGM) ativa sem conflito de áudio, e os efeitos de combate respondem em tempo real ao ajuste de SFX.");
            note2.AddToClassList("pd-settings-info-text");
            note2.AddToClassList("pd-settings-info-text--muted");
            note2.AddToClassList("pd-settings-styled");
            note2.AddToClassList(PDDesignSystem.TypoFixedClass);
            block2.Add(note2);
            infoCard.Add(block2);
            rightCol.Add(infoCard);

            page.Add(cols);
            return page;
        }

        private VisualElement BuildControlsAndLanguagePage()
        {
            var page = new VisualElement();
            page.AddToClassList("pd-settings-page");
            var (topCols, leftCol, rightCol) = CreateTwoColumnLayout();

            // ── Topo Esquerdo: Teclado/Mouse & Gamepad ──────────────────────────────
            var padCard = CreateSectionCard("PC Desktop · Teclado/Mouse & Controle (Gamepad)");

            var statusBanner = new VisualElement();
            statusBanner.AddToClassList("pd-settings-status-banner");
            _gamepadStatusLbl = new Label("Dispositivo ativo: Teclado + Mouse (conecte um controle Xbox, PlayStation ou Steam Deck a qualquer momento)");
            _gamepadStatusLbl.AddToClassList("pd-settings-status-text");
            _gamepadStatusLbl.AddToClassList("pd-settings-styled");
            _gamepadStatusLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            statusBanner.Add(_gamepadStatusLbl);
            padCard.Add(statusBanner);

            var (rumbleRow, _) = CreateSettingsToggleRow(
                "Vibração Tátil do Controle (Rumble)",
                "Feedback tátil em golpes críticos, STUN do Boss e explosões de arena.",
                () => GameSettingsManager.GamepadRumbleEnabled,
                v => GameSettingsManager.SetGamepadRumbleEnabled(v));
            padCard.Add(rumbleRow);

            var mapNote = CreateHintLabel(
                "Controle: os glifos do HUD acompanham Xbox e PlayStation automaticamente. " +
                "Setas, clique esquerdo (atacar) e direito (habilidade 2) seguem como atalhos extras.");
            mapNote.style.marginTop = 6;
            mapNote.style.marginBottom = 10;
            padCard.Add(mapNote);

            var guidesRow = new VisualElement();
            guidesRow.style.flexDirection = FlexDirection.Row;
            guidesRow.style.flexWrap = Wrap.NoWrap;
            guidesRow.style.alignItems = Align.Stretch;
            guidesRow.style.flexShrink = 0;

            var reviewBtn = CreateSettingsActionButton(
                GameplayTutorialCopy.SettingsReviewButton,
                "pd-settings-btn-sapphire",
                RequestReviewTutorial,
                height: 36f);
            reviewBtn.name = "settings_review_tutorial";
            reviewBtn.style.flexGrow = 1;
            reviewBtn.style.flexBasis = 0;
            reviewBtn.style.minWidth = 0;
            reviewBtn.style.marginRight = 8;
            reviewBtn.style.paddingLeft = 10;
            reviewBtn.style.paddingRight = 10;
            reviewBtn.style.fontSize = 11f;
            guidesRow.Add(reviewBtn);

            var pointsGuideBtn = CreateSettingsActionButton(
                LocalizationCatalog.T("REVER GUIA DE PONTOS (ATRIBUTOS E SKILLS)", "REPLAY POINTS GUIDE (ATTRIBUTES & SKILLS)"),
                "pd-settings-btn-sapphire",
                () => { LevelUpPointsTutorialDriver.RequestReplay(); CloseSettings(); },
                height: 36f);
            pointsGuideBtn.userData = PreLocalizedText.Marker;
            pointsGuideBtn.name = "settings_review_points_tutorial";
            pointsGuideBtn.style.flexGrow = 1;
            pointsGuideBtn.style.flexBasis = 0;
            pointsGuideBtn.style.minWidth = 0;
            pointsGuideBtn.style.paddingLeft = 10;
            pointsGuideBtn.style.paddingRight = 10;
            pointsGuideBtn.style.fontSize = 11f;
            guidesRow.Add(pointsGuideBtn);

            var shipSensCard = CreateSectionCard("Pilotagem Espacial · Sensibilidade da Nave", goldAccent: true);
            shipSensCard.Add(CreateHintLabel(
                "Controla o peso e a velocidade de giro da Nave-Mãe no Espaço 3D (e a agilidade do mouse no modo jato). " +
                "Em combate espacial, segure [SHIFT] ou [ALT] para mover a setinha livremente sem disparar armas."));

            _shipSensPresetButtons.Clear();
            var sensPresetRow = new VisualElement();
            sensPresetRow.AddToClassList("pd-settings-seg-group");
            (float Sens, string Label)[] sensPresets =
            {
                (0.70f, "Suave (0,7×)"),
                (1.00f, "Padrão (1,0×)"),
                (1.60f, "Ágil (1,6×)"),
                (2.30f, "Caça (2,3×)")
            };
            for (int i = 0; i < sensPresets.Length; i++)
            {
                float pv = sensPresets[i].Sens;
                var b = new Button(() =>
                {
                    GameSettingsManager.SetSpaceShipSensitivity(pv);
                    if (_shipSensSlider != null) _shipSensSlider.SetValueWithoutNotify(pv);
                    if (_shipSensValueLbl != null) _shipSensValueLbl.text = $"{pv:0.00}×";
                    SyncAllCosmicSliderBars();
                    RefreshOptionChips();
                }) { text = sensPresets[i].Label };
                b.AddToClassList("pd-settings-styled");
                b.AddToClassList("pd-settings-chip");
                b.AddToClassList(PDDesignSystem.TypoFixedClass);
                b.name = $"settings_ship_sens_preset_{i}";
                if (i == sensPresets.Length - 1) b.AddToClassList("pd-settings-chip--last");
                _shipSensPresetButtons.Add((pv, b));
                sensPresetRow.Add(b);
            }
            shipSensCard.Add(sensPresetRow);

            var (ssRow, ssSlider, ssLbl) = CreateCosmicSliderRow(
                tabIndex: 2,
                labelText: "Sensibilidade & Agilidade da Nave",
                min: SpaceShipSteeringRules.MinSensitivity,
                max: SpaceShipSteeringRules.MaxSensitivity,
                initialValue: GameSettingsManager.SpaceShipSensitivity,
                formatter: v => $"{v:0.00}×",
                onChanged: v =>
                {
                    GameSettingsManager.SetSpaceShipSensitivity(v);
                    RefreshOptionChips();
                },
                gradStart: new Color(0.10f, 0.56f, 0.94f, 1f),
                gradMid: new Color(0.24f, 0.90f, 1.00f, 1f),
                gradEnd: new Color(1.00f, 0.80f, 0.28f, 1f),
                phaseOffset: 0.35f);
            ssSlider.name = "settings_ship_sensitivity_slider";
            ssRow.style.marginBottom = 8;
            _shipSensSlider = ssSlider;
            _shipSensValueLbl = ssLbl;
            shipSensCard.Add(ssRow);

            var shipTutBtn = CreateSettingsActionButton(
                LocalizationCatalog.T("REVER TUTORIAL DE CONTROLES DA NAVE", "REPLAY SHIP FLIGHT TUTORIAL"),
                "pd-settings-btn-sapphire",
                () =>
                {
                    GameSettingsManager.ResetSpaceFlightTutorial();
                    CloseSettings();
                    var spaceHud = FindFirstObjectByType<SpaceFlightHudOverlay>();
                    if (spaceHud != null && spaceHud.IsVisible)
                        spaceHud.OpenSpaceFlightTutorial();
                },
                height: 34f);
            shipTutBtn.userData = PreLocalizedText.Marker;
            shipTutBtn.name = "settings_review_space_tutorial";
            shipTutBtn.style.fontSize = 11f;
            shipSensCard.Add(shipTutBtn);

            padCard.Add(guidesRow);

            leftCol.Add(shipSensCard);
            leftCol.Add(padCard);

            // ── Topo Direito: 7 Idiomas em 2 Linhas Explícitas (Zero Wrap/Corte) ────
            var langCard = CreateSectionCard("Idioma da Interface & Legendas (7 Idiomas)", goldAccent: true);
            langCard.Add(CreateHintLabel("Altera textos da interface, menus e legendas em tempo real."));

            _langButtons.Clear();
            var allLangs = (GameLanguage[])Enum.GetValues(typeof(GameLanguage));
            const int langsPerRow = 4;
            for (int r = 0; r < allLangs.Length; r += langsPerRow)
            {
                var langRow = new VisualElement();
                langRow.AddToClassList("pd-settings-lang-row");
                if (r + langsPerRow >= allLangs.Length)
                    langRow.style.marginBottom = 0;

                for (int c = 0; c < langsPerRow; c++)
                {
                    int idx = r + c;
                    bool isLastCol = c == langsPerRow - 1;
                    if (idx < allLangs.Length)
                    {
                        var l = allLangs[idx];
                        var b = new Button(() =>
                        {
                            GameSettingsManager.SetLanguage(l);
                            RefreshOptionChips();
                        }) { text = string.Empty };
                        b.name = "settings_lang_btn_" + l;
                        b.AddToClassList("pd-settings-styled");
                        b.AddToClassList("pd-settings-lang-btn");
                        b.AddToClassList(PDDesignSystem.TypoFixedClass);
                        if (isLastCol) b.AddToClassList("pd-settings-lang-btn--last");

                        var flag = LanguageFlagIcons.CreateToolkitFlag(l, width: 22f, height: 15f, marginRight: 7f);
                        b.Add(flag);

                        var codeLbl = new Label(GameSettingsManager.GetLanguageButtonLabel(l))
                        {
                            name = "settings_lang_lbl_" + l,
                            pickingMode = PickingMode.Ignore
                        };
                        codeLbl.AddToClassList("pd-settings-lang-lbl");
                        codeLbl.AddToClassList("pd-settings-styled");
                        codeLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
                        b.Add(codeLbl);

                        _langButtons.Add((l, b));
                        langRow.Add(b);
                    }
                    else
                    {
                        var spacer = new VisualElement();
                        spacer.AddToClassList("pd-settings-spacer");
                        if (!isLastCol) spacer.style.marginRight = 7;
                        langRow.Add(spacer);
                    }
                }
                langCard.Add(langRow);
            }
            rightCol.Add(langCard);

            page.Add(topCols);
            page.Add(BuildKeybindCard());
            return page;
        }

        private VisualElement BuildCombatLogicPage()
        {
            var page = new VisualElement();
            page.AddToClassList("pd-settings-page");
            var (cols, leftCol, rightCol) = CreateTwoColumnLayout();
            var cfg = CombatLogicSettings.Active;

            // ── Coluna Esquerda: Alvo & Ataque Automático + Alcance/Ritmo/Empurrão ──
            var targetCard = CreateSectionCard("Lógica de Combate — Alvo & Ataque Automático");
            var (r1, _) = CreateSettingsToggleRow(
                "Clicar no Monstro → Correr e Atacar Automaticamente",
                "Ao clicar em uma criatura, o herói se move até o alcance real e inicia combos de Normal Hit sem precisar clicar novamente.",
                () => CombatLogicSettings.Active.ClickEnemyAutoApproachAndAttack,
                v => { CombatLogicSettings.Active.ClickEnemyAutoApproachAndAttack = v; GameSettingsManager.SaveCombatLogicSettings(); },
                onLabel: "LIGADO", offLabel: "DESLIGADO");
            targetCard.Add(r1);

            var (r2, _) = CreateSettingsToggleRow(
                "Ir Automaticamente para o Próximo Inimigo ao Matar",
                "Assim que o alvo atual cai, o herói já trava e corre para atacar o próximo monstro vivo mais próximo.",
                () => CombatLogicSettings.Active.AutoTargetNextEnemyOnKill,
                v => { CombatLogicSettings.Active.AutoTargetNextEnemyOnKill = v; GameSettingsManager.SaveCombatLogicSettings(); },
                onLabel: "LIGADO", offLabel: "DESLIGADO");
            targetCard.Add(r2);

            var (r3, _) = CreateSettingsToggleRow(
                "WASD Cancela Perseguição Automática",
                "Permite interromper a corrida automática instantaneamente ao esquivar ou reposicionar no teclado/controle.",
                () => CombatLogicSettings.Active.WasdCancelsAutoApproach,
                v => { CombatLogicSettings.Active.WasdCancelsAutoApproach = v; GameSettingsManager.SaveCombatLogicSettings(); },
                onLabel: "LIGADO", offLabel: "DESLIGADO");
            targetCard.Add(r3);

            var (r4, _) = CreateSettingsToggleRow(
                "Reaproximação Automática Pós-Knockback",
                "Se o monstro recuar ou for empurrado, o herói acompanha automaticamente sem travar o auto-attack.",
                () => CombatLogicSettings.Active.AutoChaseAfterKnockback,
                v => { CombatLogicSettings.Active.AutoChaseAfterKnockback = v; GameSettingsManager.SaveCombatLogicSettings(); },
                onLabel: "LIGADO", offLabel: "DESLIGADO");
            r4.style.marginBottom = 0;
            targetCard.Add(r4);
            leftCol.Add(targetCard);

            var physCard = CreateSectionCard("Alcance Real, Ritmo dos Golpes & Empurrão", goldAccent: true);
            var (mrRow, mrSlider, mrLbl) = CreateCosmicSliderRow(
                tabIndex: CombatLogicTabIndex,
                labelText: "Alcance Corpo-a-Corpo (m lógicos)",
                min: 1.20f,
                max: 2.60f,
                initialValue: cfg.MeleeAttackRangeLogical,
                formatter: v => $"{v:0.00} ({v * 1.60f:0.0}m visuais)",
                onChanged: v => { CombatLogicSettings.Active.MeleeAttackRangeLogical = v; GameSettingsManager.SaveCombatLogicSettings(); },
                gradStart: new Color(0.14f, 0.50f, 0.88f, 1f),
                gradMid: new Color(0.90f, 0.72f, 0.28f, 1f),
                gradEnd: new Color(1.00f, 0.90f, 0.56f, 1f),
                phaseOffset: 0.3f);
            _clMeleeRangeSlider = mrSlider;
            _clMeleeRangeLbl = mrLbl;
            physCard.Add(mrRow);

            var (swRow, swSlider, swLbl) = CreateCosmicSliderRow(
                tabIndex: CombatLogicTabIndex,
                labelText: "Velocidade das Animações de Golpe Normal",
                min: 0.25f,
                max: 1.65f,
                initialValue: cfg.HeroSwingSpeedMultiplier,
                formatter: v => $"{v:0.00}×",
                onChanged: v => { CombatLogicSettings.Active.HeroSwingSpeedMultiplier = v; GameSettingsManager.SaveCombatLogicSettings(); },
                gradStart: new Color(0.18f, 0.62f, 0.94f, 1f),
                gradMid: new Color(0.32f, 0.92f, 0.84f, 1f),
                gradEnd: new Color(0.98f, 0.84f, 0.42f, 1f),
                phaseOffset: 1.4f);
            _clSwingSpeedSlider = swSlider;
            _clSwingSpeedLbl = swLbl;
            physCard.Add(swRow);

            var (kbRow, kbSlider, kbLbl) = CreateCosmicSliderRow(
                tabIndex: CombatLogicTabIndex,
                labelText: "Empurrão em Crítico de Normal Hit",
                min: 0.00f,
                max: 2.00f,
                initialValue: cfg.CritNormalHitKnockbackMeters,
                formatter: v => $"{v:0.00}m",
                onChanged: v => { CombatLogicSettings.Active.CritNormalHitKnockbackMeters = v; GameSettingsManager.SaveCombatLogicSettings(); },
                gradStart: new Color(0.76f, 0.34f, 0.24f, 1f),
                gradMid: new Color(0.94f, 0.66f, 0.24f, 1f),
                gradEnd: new Color(1.00f, 0.90f, 0.54f, 1f),
                phaseOffset: 2.5f);
            kbRow.style.marginBottom = 0;
            _clCritKbSlider = kbSlider;
            _clCritKbLbl = kbLbl;
            physCard.Add(kbRow);
            leftCol.Add(physCard);

            // ── Coluna Direita: Criaturas, Visibilidade 3D & Encerramento ───────────
            var mobCard = CreateSectionCard("Criaturas, Visibilidade & Fim de Batalha");
            var (r5, _) = CreateSettingsToggleRow(
                "Substituir Teleporte Seco de Criaturas por Dash Visível",
                "Impede monstros de desaparecerem instantaneamente ao trocar de platô — usam deslocamento visível com rastro.",
                () => !CombatLogicSettings.Active.AllowMonsterInstantTeleport,
                v => { CombatLogicSettings.Active.AllowMonsterInstantTeleport = !v; GameSettingsManager.SaveCombatLogicSettings(); },
                onLabel: "LIGADO", offLabel: "DESLIGADO");
            mobCard.Add(r5);

            var (r6, _) = CreateSettingsToggleRow(
                "Forçar Criaturas Sempre Visíveis (Anti-Culling 3D)",
                "Mantém animação e renderização ativas mesmo com ossos fora da bind-pose para nenhum bicho sumir.",
                () => CombatLogicSettings.Active.ForceMonstersAlwaysVisible,
                v => { CombatLogicSettings.Active.ForceMonstersAlwaysVisible = v; GameSettingsManager.SaveCombatLogicSettings(); },
                onLabel: "LIGADO", offLabel: "DESLIGADO");
            mobCard.Add(r6);

            var (r7, _) = CreateSettingsToggleRow(
                "Anel Holográfico 3D no Alvo Selecionado",
                "Mostra o indicador luminoso no chão sob a criatura atualmente travada.",
                () => CombatLogicSettings.Active.ShowTargetGroundRing,
                v => { CombatLogicSettings.Active.ShowTargetGroundRing = v; GameSettingsManager.SaveCombatLogicSettings(); },
                onLabel: "LIGADO", offLabel: "DESLIGADO");
            mobCard.Add(r7);

            var (r8, _) = CreateSettingsToggleRow(
                "Números Flutuantes de Dano & Crítico",
                "Exibe popups coloridos por elemento, crítico e cura em cima das unidades.",
                () => CombatLogicSettings.Active.ShowDamagePopups,
                v => { CombatLogicSettings.Active.ShowDamagePopups = v; GameSettingsManager.SaveCombatLogicSettings(); },
                onLabel: "LIGADO", offLabel: "DESLIGADO");
            mobCard.Add(r8);

            var (r9, _) = CreateSettingsToggleRow(
                "Exibir Tela de Vitória & Despojos ao Vencer",
                "Abre o resumo completo com SOB, Pó de Estrela, itens e Super Baú do Tesouro.",
                () => CombatLogicSettings.Active.ShowVictoryLootModal,
                v => { CombatLogicSettings.Active.ShowVictoryLootModal = v; GameSettingsManager.SaveCombatLogicSettings(); },
                onLabel: "LIGADO", offLabel: "DESLIGADO");
            r9.style.marginBottom = 10;
            mobCard.Add(r9);

            var (vbRow, vbSlider, vbLbl) = CreateCosmicSliderRow(
                tabIndex: CombatLogicTabIndex,
                labelText: "Tempo de Respiro Pós-Morte (Victory Beat)",
                min: 0.30f,
                max: 2.50f,
                initialValue: cfg.VictoryBeatSeconds,
                formatter: v => $"{v:0.0}s",
                onChanged: v => { CombatLogicSettings.Active.VictoryBeatSeconds = v; GameSettingsManager.SaveCombatLogicSettings(); },
                gradStart: new Color(0.28f, 0.42f, 0.90f, 1f),
                gradMid: new Color(0.32f, 0.84f, 0.98f, 1f),
                gradEnd: new Color(0.98f, 0.84f, 0.44f, 1f),
                phaseOffset: 3.1f);
            vbRow.style.marginBottom = 0;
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
            page.AddToClassList("pd-settings-page");
            var (cols, leftCol, rightCol) = CreateTwoColumnLayout();

            // A escolha do Portador de ANU (Kael / Aelira) existe apenas na tela de Criação do Herói ao iniciar o jogo.
            var sysCard = CreateSectionCard("Sessão & Jogo", goldAccent: true);

            var accountBanner = new VisualElement();
            accountBanner.AddToClassList("pd-settings-status-banner");
            accountBanner.AddToClassList("pd-settings-status-banner--gold");
            accountBanner.AddToClassList("pd-settings-account-banner");
            var accountIconTex = Resources.Load<Texture2D>("Textures/UI/Tabs/tab_settings_account_icon");
            if (accountIconTex != null)
            {
                var accIconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                accIconWrap.AddToClassList("pd-settings-account-icon-wrap");
                var accIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                accIcon.AddToClassList("pd-settings-account-icon");
                accIcon.style.backgroundImage = new StyleBackground(accountIconTex);
                accIconWrap.Add(accIcon);
                accountBanner.Add(accIconWrap);
            }
            var accTextCol = new VisualElement { pickingMode = PickingMode.Ignore };
            accTextCol.AddToClassList("pd-settings-account-text-col");
            var accKicker = new Label("SESSÃO CONECTADA") { pickingMode = PickingMode.Ignore };
            accKicker.AddToClassList("pd-settings-account-kicker");
            accKicker.AddToClassList("pd-settings-styled");
            accKicker.AddToClassList(PDDesignSystem.TypoFixedClass);
            accTextCol.Add(accKicker);
            _accountBadgeLbl = new Label();
            _accountBadgeLbl.name = "settings_account_badge";
            _accountBadgeLbl.AddToClassList("pd-settings-status-text");
            _accountBadgeLbl.AddToClassList("pd-settings-styled");
            _accountBadgeLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            accTextCol.Add(_accountBadgeLbl);
            accountBanner.Add(accTextCol);
            sysCard.Add(accountBanner);

            var btnRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = Wrap.NoWrap,
                    alignItems = Align.Stretch,
                    flexShrink = 0
                }
            };

            var menuBtn = CreateSessionActionCardButton(
                "MENU PRINCIPAL",
                "Voltar ao menu do jogo",
                "Textures/UI/Icons/icon_settings_main_menu",
                "pd-settings-btn-sapphire",
                TriggerReturnToMainMenu);
            menuBtn.name = "settings_main_menu_btn";
            menuBtn.style.marginRight = 10;
            btnRow.Add(menuBtn);

            var quitBtn = CreateSessionActionCardButton(
                "SAIR PARA O DESKTOP",
                "Encerrar o aplicativo",
                "Textures/UI/Icons/icon_settings_quit_desktop",
                "pd-settings-btn-danger",
                GameSettingsManager.QuitGameSafely);
            quitBtn.name = "settings_quit_desktop_btn";
            btnRow.Add(quitBtn);
            sysCard.Add(btnRow);

            var accountRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = Wrap.NoWrap,
                    alignItems = Align.Stretch,
                    flexShrink = 0,
                    marginTop = 10
                }
            };

            var logoutBtn = CreateSessionActionCardButton(
                "LOGOUT",
                "Trocar de conta ativa",
                "Textures/UI/Icons/icon_settings_logout",
                "pd-settings-btn-gold",
                TriggerLogoutFromSettings);
            logoutBtn.name = "settings_logout_btn";
            logoutBtn.style.marginRight = 10;
            accountRow.Add(logoutBtn);

            var recoverBtn = CreateSessionActionCardButton(
                "RECUPERAR SENHA",
                "Redefinir acesso por e-mail",
                CosmicUi.IconUiKeyRecover,
                "pd-settings-btn-sapphire",
                OpenPasswordRecoveryFromSettings);
            recoverBtn.name = "settings_recover_password_btn";
            accountRow.Add(recoverBtn);
            sysCard.Add(accountRow);
            leftCol.Add(sysCard);

            var hintCard = CreateSectionCard("Dicas de combate");
            var (h1, _) = CreateSettingsToggleRow(
                "Dica de Cristal de Vida",
                "Mostra um aviso com a tecla do cristal quando a vida estiver baixa. Pode ser desligada no próprio aviso.",
                () => GameSettingsManager.ShowLifeCrystalHint,
                v => GameSettingsManager.SetShowLifeCrystalHint(v));
            hintCard.Add(h1);

            var (h2, _) = CreateSettingsToggleRow(
                "Dica de Cristal de Mana",
                "Mostra um aviso com a tecla do cristal quando a mana estiver baixa. Independente da dica de vida.",
                () => GameSettingsManager.ShowManaCrystalHint,
                v => GameSettingsManager.SetShowManaCrystalHint(v));
            h2.style.marginBottom = 0;
            hintCard.Add(h2);
            rightCol.Add(hintCard);

            page.Add(cols);
            return page;
        }

        private void SelectTab(int index)
        {
            _activeTabIndex = index;
            for (int i = 0; i < _tabButtons.Count; i++)
            {
                bool active = i == index;
                var btn = _tabButtons[i];
                btn.EnableInClassList("pd-settings-tab--active", active);

                if (i < _tabIcons.Count && _tabIcons[i] != null)
                {
                    _tabIcons[i].style.unityBackgroundImageTintColor = active
                        ? Color.white
                        : new Color(0.84f, 0.90f, 0.98f, 0.88f);
                }
            }
            for (int i = 0; i < _tabPages.Count; i++)
                _tabPages[i].style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;

            if (index >= 0 && index < _tabPages.Count)
            {
                var activePage = _tabPages[index];
                activePage.AddToClassList("pd-settings-page--enter");
                activePage.schedule.Execute(() => activePage.RemoveFromClassList("pd-settings-page--enter")).ExecuteLater(30);
            }

            if (_contentScroll != null)
                _contentScroll.scrollOffset = Vector2.zero;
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
            if (_ambientSlider != null) _ambientSlider.SetValueWithoutNotify(GameSettingsManager.AmbientVolume);
            if (_ambientValueLbl != null) _ambientValueLbl.text = $"{Mathf.RoundToInt(GameSettingsManager.AmbientVolume * 100f)}%";
            if (_voiceSlider != null) _voiceSlider.SetValueWithoutNotify(GameSettingsManager.VoiceVolume);
            if (_voiceValueLbl != null) _voiceValueLbl.text = $"{Mathf.RoundToInt(GameSettingsManager.VoiceVolume * 100f)}%";
            if (_shipSensSlider != null) _shipSensSlider.SetValueWithoutNotify(GameSettingsManager.SpaceShipSensitivity);
            if (_shipSensValueLbl != null) _shipSensValueLbl.text = $"{GameSettingsManager.SpaceShipSensitivity:0.00}×";

            for (int i = 0; i < _allToggles.Count; i++)
            {
                var t = _allToggles[i];
                if (t?.Getter == null || t.ApplyVisual == null) continue;
                t.ApplyVisual(t.Getter());
            }

            var cl = CombatLogicSettings.Active;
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

            SyncAllCosmicSliderBars();
            RefreshOptionChips();
            RefreshBindButtons();
        }

        private VisualElement BuildKeybindCard()
        {
            var restoreHeaderBtn = CreateSettingsActionButton("RESTAURAR ATALHOS PADRÃO", "pd-settings-btn-gold", () =>
            {
                GameInputBindings.CancelListen();
                HideBindConflict();
                GameInputBindings.RestoreDefaultsAndSave();
                RefreshBindButtons();
                if (_bindHintLbl != null) _bindHintLbl.text = "Atalhos restaurados para o padrão desta conta.";
            }, height: 30f);
            restoreHeaderBtn.style.fontSize = 11f;
            restoreHeaderBtn.style.paddingLeft = 14;
            restoreHeaderBtn.style.paddingRight = 14;
            restoreHeaderBtn.style.flexShrink = 0;

            var card = CreateSectionCard("Atalhos do teclado", goldAccent: true, headerRightAccessory: restoreHeaderBtn);
            card.style.marginBottom = 0;
            _bindButtons.Clear();

            _bindHintLbl = CreateHintLabel("Clique em uma tecla para redefinir. Esc cancela a escuta.");
            _bindHintLbl.style.marginBottom = 10;
            card.Add(_bindHintLbl);

            _bindConflictBox = new VisualElement();
            _bindConflictBox.AddToClassList("pd-settings-conflict-box");
            _bindConflictBox.style.display = DisplayStyle.None;
            _bindConflictLbl = new Label();
            _bindConflictLbl.AddToClassList("pd-settings-styled");
            _bindConflictLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            _bindConflictLbl.style.fontSize = 12f;
            _bindConflictLbl.style.color = PDDesignSystem.GoldTitle;
            _bindConflictLbl.style.whiteSpace = WhiteSpace.Normal;
            _bindConflictLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bindConflictBox.Add(_bindConflictLbl);

            var conflictRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = Wrap.NoWrap,
                    marginTop = 9,
                    flexShrink = 0
                }
            };
            var swapBtn = CreateSettingsActionButton("TROCAR", "pd-settings-btn-gold", ConfirmPendingSwap, height: 32f);
            swapBtn.style.marginRight = 8;
            swapBtn.style.minWidth = 116;
            var cancelConf = CreateSettingsActionButton("CANCELAR", "pd-settings-btn-slate", HideBindConflict, height: 32f);
            cancelConf.style.minWidth = 116;
            conflictRow.Add(swapBtn);
            conflictRow.Add(cancelConf);
            _bindConflictBox.Add(conflictRow);
            card.Add(_bindConflictBox);

            // Agrupa o catálogo em seções preservando a ordem original e renderiza em linhas explícitas de 3 colunas
            // (zero flexWrap = zero bug de colapso/sobreposição do Yoga dentro de ScrollView)
            var groups = new List<(string Name, List<int> Indices)>();
            for (int i = 0; i < InputBindingMap.Catalog.Length; i++)
            {
                string grpName = InputBindingMap.Catalog[i].Group;
                if (groups.Count == 0 || groups[groups.Count - 1].Name != grpName)
                    groups.Add((grpName, new List<int>()));
                groups[groups.Count - 1].Indices.Add(i);
            }

            const int colsPerRow = 3;
            for (int gIdx = 0; gIdx < groups.Count; gIdx++)
            {
                var (grpName, items) = groups[gIdx];
                var grpBox = new VisualElement();
                grpBox.AddToClassList("pd-settings-keygroup");
                if (gIdx == groups.Count - 1)
                    grpBox.style.marginBottom = 0;

                var grpHead = new VisualElement();
                grpHead.AddToClassList("pd-settings-keygroup-head");
                var dot = new VisualElement();
                dot.AddToClassList("pd-settings-keygroup-dot");
                grpHead.Add(dot);

                var grpTitle = new Label(grpName.ToUpperInvariant());
                grpTitle.AddToClassList("pd-settings-keygroup-title");
                grpTitle.AddToClassList("pd-settings-styled");
                grpTitle.AddToClassList(PDDesignSystem.TypoFixedClass);
                grpHead.Add(grpTitle);

                var rule = new VisualElement();
                rule.AddToClassList("pd-settings-keygroup-rule");
                grpHead.Add(rule);
                grpBox.Add(grpHead);

                for (int r = 0; r < items.Count; r += colsPerRow)
                {
                    var gridRow = new VisualElement();
                    gridRow.AddToClassList("pd-settings-keygrid-row");
                    if (r + colsPerRow >= items.Count)
                        gridRow.style.marginBottom = 2;

                    for (int c = 0; c < colsPerRow; c++)
                    {
                        bool isLastCol = c == colsPerRow - 1;
                        int pos = r + c;
                        if (pos < items.Count)
                        {
                            var info = InputBindingMap.Catalog[items[pos]];
                            var row = new VisualElement();
                            row.AddToClassList("pd-settings-keyrow");
                            if (isLastCol) row.AddToClassList("pd-settings-keyrow--last");

                            var nameLbl = new Label(info.Label);
                            nameLbl.AddToClassList("pd-settings-keyrow-name");
                            nameLbl.AddToClassList("pd-settings-styled");
                            nameLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
                            if (!string.IsNullOrEmpty(info.TooltipText))
                                nameLbl.tooltip = info.TooltipText;

                            var action = info.Action;
                            bool canRebind = InputBindingMap.SupportsKeyboardShortcut(action);
                            var btn = CreateKeycapButton(GameInputBindings.KeycapOf(action), canRebind ? (() => BeginRebind(action)) : (Action)null);
                            if (!canRebind)
                            {
                                btn.SetEnabled(false);
                                if (!string.IsNullOrEmpty(info.TooltipText))
                                    btn.tooltip = info.TooltipText;
                            }
                            _bindButtons[action] = btn;
                            row.Add(nameLbl);
                            row.Add(btn);
                            gridRow.Add(row);
                        }
                        else
                        {
                            var spacer = new VisualElement();
                            spacer.AddToClassList("pd-settings-spacer");
                            if (!isLastCol) spacer.style.marginRight = 8;
                            gridRow.Add(spacer);
                        }
                    }
                    grpBox.Add(gridRow);
                }

                card.Add(grpBox);
            }

            return card;
        }

        private void BeginRebind(GameInputAction action)
        {
            if (!InputBindingMap.SupportsKeyboardShortcut(action)) return;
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
                kv.Value.EnableInClassList("pd-settings-keycap--listening", listening);
                kv.Value.parent?.EnableInClassList("pd-settings-keyrow--listening", listening);
                if (kv.Value.ClassListContains("pd-frame-keycap"))
                    ApplyKeycapMetrics(kv.Value, listening);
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

        /// <summary>
        /// Aplica arte oficial de Resources/Textures/UI para keycaps (preserva frame_card_slot).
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

        private const int BindKeycapSize = 28;
        private static readonly Color BindKeycapLabel = new Color(0.985f, 0.906f, 0.647f, 1f);
        private static readonly Color BindKeycapListening = new Color(0.490f, 0.957f, 1.000f, 1f);

        private Button CreateKeycapButton(string text, Action onClick)
        {
            var btn = new Button(onClick) { text = text };
            btn.AddToClassList("pd-keycap");
            btn.AddToClassList("pd-frame-keycap");
            btn.AddToClassList("pd-has-art-bg");
            btn.AddToClassList("pd-settings-styled");
            btn.AddToClassList(PDDesignSystem.TypoFixedClass);
            ApplyStretchedArt(btn, "frame_card_slot");
            ApplyKeycapMetrics(btn, listening: false);
            Color idle = Color.white;
            Color hover = new Color(1.10f, 1.08f, 1.04f, 1f);
            btn.RegisterCallback<MouseEnterEvent>(_ => btn.style.unityBackgroundImageTintColor = hover);
            btn.RegisterCallback<MouseLeaveEvent>(_ => btn.style.unityBackgroundImageTintColor = idle);
            return btn;
        }

        private static void ApplyKeycapMetrics(Button btn, bool listening)
        {
            if (btn == null) return;
            string labelText = btn.text ?? "";
            int minW = Mathf.Max(36, BindKeycapSize + 8);
            if (labelText.Length > 2)
                minW = Mathf.Max(minW, labelText.Length * 7 + 18);
            btn.style.minWidth = minW;
            btn.style.width = StyleKeyword.Auto;
            btn.style.flexShrink = 0;
            btn.style.height = BindKeycapSize;
            btn.style.minHeight = BindKeycapSize;
            btn.style.paddingLeft = 8;
            btn.style.paddingRight = 8;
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
            btn.style.fontSize = 11.5f;
            btn.style.whiteSpace = WhiteSpace.NoWrap;
            btn.style.overflow = Overflow.Visible;
            btn.style.color = listening ? BindKeycapListening : BindKeycapLabel;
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

        public void TriggerReturnToMainMenu()
        {
            _passwordRecoveryOverlay?.Close();
            GameInputBindings.CancelListen();
            Time.timeScale = 1f;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            OnReturnToMainMenuRequested?.Invoke();

            if (_ui != null && _ui.HasPanel(ExclusivePanelId.MainMenu))
            {
                _ui.OpenExclusive(ExclusivePanelId.MainMenu);
                return;
            }

            GameBootstrapController.PendingOpenMainMenuOnBoot = true;
            GameBootstrapController.PendingCrossScenePlanetResume = false;
            GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = false;
            GameBootstrapController.PendingCrossSceneOrbitalCombatLaunch = false;
            LoginAndMainMenuPanel.ForceOpenLoginScreenOnNextBoot = false;
            _ui?.CloseAll();

            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("PlanetDiscover"))
            {
                if (!MapTransitionLoadingController.TransitionToScene("PlanetDiscover"))
                    UnityEngine.SceneManagement.SceneManager.LoadScene("PlanetDiscover");
            }
        }

        public void TriggerLogoutFromSettings()
        {
            _passwordRecoveryOverlay?.Close();
            GameInputBindings.CancelListen();

            try { new LocalEncryptedAuthSessionStore().Clear(); } catch { /* ignora em headless */ }
            LocalAccountDatabaseService.LogoutActiveSession();
            GameInputBindings.LoadForAccount(InputBindingMap.DefaultAccountId);
            GameBootstrapController.PendingOpenMainMenuOnBoot = false;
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
                btn.EnableInClassList("pd-settings-chip--active", GameSettingsManager.ResolutionTier == tier);
            if (_qualitySummaryLbl != null)
                _qualitySummaryLbl.text = GameSettingsManager.GetQualityTierSummary(GameSettingsManager.ResolutionTier);
            foreach (var (fps, btn) in _fpsButtons)
                btn.EnableInClassList("pd-settings-chip--active", GameSettingsManager.TargetFrameRate == fps);
            foreach (var (scale, btn) in _bloomPresetButtons)
                btn.EnableInClassList("pd-settings-chip--active", Mathf.Abs(GameSettingsManager.BloomIntensityScale - scale) < 0.06f);
            foreach (var (sens, btn) in _shipSensPresetButtons)
                btn.EnableInClassList("pd-settings-chip--active", Mathf.Abs(GameSettingsManager.SpaceShipSensitivity - sens) < 0.08f);
            foreach (var (lang, btn) in _langButtons)
                btn.EnableInClassList("pd-settings-lang-btn--active", GameSettingsManager.CurrentLanguage == lang);
        }

        // ── Ornamentos Vetoriais AAA (Painter2D, zero custo de textura) ──────────
        private sealed class ToggleLedState
        {
            public bool IsOn;
        }

        private static void AttachToggleLedOrb(Button btn, ToggleLedState state)
        {
            btn.generateVisualContent += mgc =>
            {
                Rect r = btn.contentRect;
                if (r.width < 24f || r.height < 14f) return;
                var p = mgc.painter2D;
                var center = new Vector2(14f, r.height * 0.5f);

                if (state.IsOn)
                {
                    // Halo esmeralda suave
                    p.fillColor = new Color(0.24f, 0.94f, 0.72f, 0.30f);
                    p.BeginPath();
                    p.Arc(center, 6.4f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Fill();

                    // Núcleo LED aceso
                    p.fillColor = new Color(0.46f, 1.00f, 0.80f, 1.00f);
                    p.BeginPath();
                    p.Arc(center, 3.8f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Fill();

                    // Brilho especular interno
                    p.fillColor = new Color(1f, 1f, 1f, 0.85f);
                    p.BeginPath();
                    p.Arc(new Vector2(center.x - 1.0f, center.y - 1.0f), 1.3f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Fill();
                }
                else
                {
                    p.strokeColor = new Color(0.56f, 0.67f, 0.82f, 0.72f);
                    p.lineWidth = 1.6f;
                    p.BeginPath();
                    p.Arc(center, 3.6f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Stroke();
                }
            };
        }

        private static void AttachWindowCornerOrnaments(VisualElement window)
        {
            var decor = new VisualElement { pickingMode = PickingMode.Ignore };
            decor.AddToClassList(SolidTextBackdrop.SkipClass);
            decor.style.position = Position.Absolute;
            decor.style.left = 0;
            decor.style.top = 0;
            decor.style.right = 0;
            decor.style.bottom = 0;
            decor.generateVisualContent += mgc =>
            {
                Rect r = decor.contentRect;
                if (r.width < 80f || r.height < 80f) return;
                var p = mgc.painter2D;

                // Brilho suave de horizonte ciano no topo interno do console
                const int bands = 8;
                float glowH = 44f;
                for (int i = 0; i < bands; i++)
                {
                    float t0 = i / (float)bands;
                    float t1 = (i + 1f) / bands;
                    float alpha = (1f - t0) * (1f - t0) * 0.055f;
                    p.fillColor = new Color(0.28f, 0.82f, 0.98f, alpha);
                    p.BeginPath();
                    p.MoveTo(new Vector2(0f, glowH * t0));
                    p.LineTo(new Vector2(r.width, glowH * t0));
                    p.LineTo(new Vector2(r.width, glowH * t1));
                    p.LineTo(new Vector2(0f, glowH * t1));
                    p.ClosePath();
                    p.Fill();
                }

                // Cantoneiras metálicas douradas sutis nos 4 cantos
                const float inset = 7f;
                const float leg = 18f;
                p.strokeColor = new Color(0.94f, 0.78f, 0.36f, 0.58f);
                p.lineWidth = 1.6f;

                void DrawCorner(float cx, float cy, float dx, float dy)
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx, cy + dy * leg));
                    p.LineTo(new Vector2(cx, cy));
                    p.LineTo(new Vector2(cx + dx * leg, cy));
                    p.Stroke();
                }

                DrawCorner(inset, inset, 1f, 1f);
                DrawCorner(r.width - inset, inset, -1f, 1f);
                DrawCorner(inset, r.height - inset, 1f, -1f);
                DrawCorner(r.width - inset, r.height - inset, -1f, -1f);
            };
            window.Add(decor);
        }

        /// <summary>
        /// Barra de energia cósmica vetorial (Painter2D) para todos os sliders de % e parâmetros das Configurações:
        /// canal metálico rebaixado, marcas de calibração (25/50/75%), preenchimento em gradiente multi-stop
        /// com halo luminoso, brilho especular de vidro no topo, onda de plasma deslizante e foco na ponta ativa.
        /// </summary>
        private sealed class CosmicSliderBar : VisualElement
        {
            private readonly Color _cStart;
            private readonly Color _cMid;
            private readonly Color _cEnd;
            private readonly float _phase;
            private float _norm;
            private float _pulse;
            private bool _hovered;

            public CosmicSliderBar(Color cStart, Color cMid, Color cEnd, float phase)
            {
                _cStart = cStart;
                _cMid = cMid;
                _cEnd = cEnd;
                _phase = phase;
                generateVisualContent += OnGenerate;
            }

            public void SetNormalized(float norm)
            {
                float c = Mathf.Clamp01(norm);
                if (Mathf.Approximately(_norm, c)) return;
                _norm = c;
                MarkDirtyRepaint();
            }

            public void SetHovered(bool hovered)
            {
                if (_hovered == hovered) return;
                _hovered = hovered;
                MarkDirtyRepaint();
            }

            public void TickPulse(float t)
            {
                _pulse = t;
                MarkDirtyRepaint();
            }

            private void OnGenerate(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width < 20f || r.height < 12f) return;

                var p = mgc.painter2D;
                const float padX = 10f;
                float trackW = Mathf.Max(8f, r.width - padX * 2f);
                const float trackH = 10f;
                float y0 = (r.height - trackH) * 0.5f;
                float radius = trackH * 0.5f;

                // 1) Canal metálico rebaixado (fundo escuro + borda cósmica)
                p.fillColor = new Color(0.020f, 0.040f, 0.090f, 0.98f);
                DrawCapsule(p, padX, y0, trackW, trackH, radius);
                p.Fill();

                // Sombra interna superior do trilho
                p.fillColor = new Color(0f, 0f, 0f, 0.42f);
                DrawCapsule(p, padX + 1f, y0 + 0.8f, trackW - 2f, 3.2f, 1.6f);
                p.Fill();

                // 2) Marcas de calibração discretas (25%, 50%, 75%)
                p.strokeColor = new Color(0.45f, 0.65f, 0.88f, 0.24f);
                p.lineWidth = 1f;
                for (int m = 1; m <= 3; m++)
                {
                    float mx = padX + trackW * (m * 0.25f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(mx, y0 + 2f));
                    p.LineTo(new Vector2(mx, y0 + trackH - 2f));
                    p.Stroke();
                }

                // 3) Preenchimento luminoso em gradiente contínuo multi-stop + aura + plasma
                float fillW = trackW * _norm;
                if (fillW > 2.5f)
                {
                    float boost = _hovered ? 1.14f : 1.0f;
                    Color tipColor = SampleGradient(_norm);

                    // Aura externa suave em volta da porção preenchida
                    p.fillColor = new Color(tipColor.r, tipColor.g, tipColor.b, (_hovered ? 0.30f : 0.20f));
                    DrawCapsule(p, padX - 1.5f, y0 - 2.6f, fillW + 3f, trackH + 5.2f, radius + 2.6f);
                    p.Fill();

                    // Corpo do preenchimento em fatias suaves de gradiente
                    const int strips = 18;
                    int activeStrips = Mathf.Max(2, Mathf.CeilToInt(strips * _norm));
                    float innerY = y0 + 1.1f;
                    float innerH = trackH - 2.2f;
                    float innerR = innerH * 0.5f;

                    for (int i = 0; i < activeStrips; i++)
                    {
                        float f0 = i / (float)activeStrips;
                        float f1 = (i + 1f) / activeStrips;
                        float x0 = padX + 1f + (fillW - 2f) * f0;
                        float x1 = padX + 1f + (fillW - 2f) * f1;
                        float tGrad = Mathf.Lerp(0f, _norm, (f0 + f1) * 0.5f);
                        Color c = SampleGradient(tGrad);

                        // Onda suave de luz viajando pela barra
                        float wavePos = Mathf.Repeat(_pulse * 0.42f + _phase, 1.6f) - 0.3f;
                        float dist = Mathf.Abs(tGrad - wavePos);
                        float shimmer = Mathf.Clamp01(1f - dist / 0.20f);
                        shimmer = shimmer * shimmer * 0.28f;

                        p.fillColor = new Color(
                            Mathf.Clamp01(c.r * boost + shimmer),
                            Mathf.Clamp01(c.g * boost + shimmer),
                            Mathf.Clamp01(c.b * boost + shimmer),
                            0.98f);

                        if (i == 0 && activeStrips == 1)
                        {
                            DrawCapsule(p, x0, innerY, Mathf.Max(2f, x1 - x0), innerH, innerR);
                        }
                        else
                        {
                            p.BeginPath();
                            p.MoveTo(new Vector2(x0, innerY));
                            p.LineTo(new Vector2(x1 + 0.6f, innerY));
                            p.LineTo(new Vector2(x1 + 0.6f, innerY + innerH));
                            p.LineTo(new Vector2(x0, innerY + innerH));
                            p.ClosePath();
                        }
                        p.Fill();
                    }

                    // Extremidade arredondada esquerda do preenchimento
                    p.fillColor = SampleGradient(0f);
                    p.BeginPath();
                    p.Arc(new Vector2(padX + innerR + 0.6f, y0 + radius), innerR, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Fill();

                    // Reflexo especular de vidro na faixa superior da barra preenchida
                    p.fillColor = new Color(1f, 1f, 1f, _hovered ? 0.46f : 0.34f);
                    DrawCapsule(p, padX + 2.2f, y0 + 1.7f, Mathf.Max(2f, fillW - 4.4f), 2.3f, 1.15f);
                    p.Fill();

                    // Halo do pino (knob) brilhante: dois anéis suaves pulsando atrás do pino dourado
                    float knobPulse = 0.80f + 0.20f * Mathf.Sin(_pulse * 3.1f + _phase);
                    float knobX = padX + fillW;
                    float knobY = y0 + radius;
                    p.fillColor = new Color(tipColor.r, tipColor.g, tipColor.b, (_hovered ? 0.26f : 0.16f) * knobPulse);
                    p.BeginPath();
                    p.Arc(new Vector2(knobX, knobY), _hovered ? 13.5f : 12f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Fill();
                    p.fillColor = new Color(1f, 0.93f, 0.66f, (_hovered ? 0.30f : 0.20f) * knobPulse);
                    p.BeginPath();
                    p.Arc(new Vector2(knobX, knobY), 9.5f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Fill();

                    // Centelha luminosa na ponta onde encosta o pino dourado
                    float pulseTip = 0.72f + 0.28f * Mathf.Sin(_pulse * 3.8f + _phase);
                    p.fillColor = new Color(1f, 0.96f, 0.80f, 0.48f * pulseTip);
                    p.BeginPath();
                    p.Arc(new Vector2(padX + fillW, y0 + radius), 5.8f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Fill();
                }

                // 4) Borda metálica externa do trilho
                p.strokeColor = _hovered
                    ? new Color(0.46f, 0.86f, 1.00f, 0.64f)
                    : new Color(0.36f, 0.58f, 0.82f, 0.38f);
                p.lineWidth = 1.15f;
                DrawCapsule(p, padX, y0, trackW, trackH, radius);
                p.Stroke();
            }

            private Color SampleGradient(float t)
            {
                t = Mathf.Clamp01(t);
                return t < 0.55f
                    ? Color.Lerp(_cStart, _cMid, t / 0.55f)
                    : Color.Lerp(_cMid, _cEnd, (t - 0.55f) / 0.45f);
            }

            private static void DrawCapsule(Painter2D p, float x, float y, float w, float h, float r)
            {
                float cr = Mathf.Clamp(r, 0f, Mathf.Min(w, h) * 0.5f);
                p.BeginPath();
                p.MoveTo(new Vector2(x + cr, y));
                p.LineTo(new Vector2(x + w - cr, y));
                p.ArcTo(new Vector2(x + w, y), new Vector2(x + w, y + cr), cr);
                p.LineTo(new Vector2(x + w, y + h - cr));
                p.ArcTo(new Vector2(x + w, y + h), new Vector2(x + w - cr, y + h), cr);
                p.LineTo(new Vector2(x + cr, y + h));
                p.ArcTo(new Vector2(x, y + h), new Vector2(x, y + h - cr), cr);
                p.LineTo(new Vector2(x, y + cr));
                p.ArcTo(new Vector2(x, y), new Vector2(x + cr, y), cr);
                p.ClosePath();
            }
        }
    }
}
