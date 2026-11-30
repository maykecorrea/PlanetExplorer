using System;
using System.Collections.Generic;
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
    ///   4) Personagem & Sistema (Príncipe/Princesa de ANU, Menu Principal, Restaurar Padrões, Sair)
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
        private readonly List<(HeroProtagonistGender Gender, Button Btn)> _genderButtons = new List<(HeroProtagonistGender, Button)>();
        private Label _heroSectionTitle;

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

        public const int CombatLogicTabIndex = 3;

        public event Action OnReturnToMainMenuRequested;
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
                maxWidthPx: 860f,
                onClose: CloseSettings);

            // Barra de Abas estilo Tailwind Pills
            var tabsBar = new VisualElement();
            tabsBar.style.flexDirection = FlexDirection.Row;
            tabsBar.style.flexWrap = Wrap.Wrap;
            tabsBar.style.marginBottom = 14;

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
                var tabBtn = new Button(() => SelectTab(idx)) { text = "" };
                tabBtn.tooltip = tabDefs[i].Title;
                PDDesignSystem.ApplyTabPillStyle(tabBtn, active: idx == 0);
                tabBtn.style.flexDirection = FlexDirection.Row;
                tabBtn.style.alignItems = Align.Center;
                tabBtn.style.justifyContent = Justify.Center;
                tabBtn.style.height = 36;
                tabBtn.style.paddingLeft = 10;
                tabBtn.style.paddingRight = 14;
                tabBtn.style.marginBottom = 6;

                VisualElement iconEl = null;
                var iconTex = Resources.Load<Texture2D>(tabDefs[i].IconPath);
                if (iconTex != null)
                {
                    iconEl = new VisualElement { name = $"settings_tab_icon_{idx}" };
                    iconEl.style.width = 22;
                    iconEl.style.height = 22;
                    iconEl.style.marginRight = 7;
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

            // Container com scroll seguro para resoluções 720p→4K
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.maxHeight = 460;
            scroll.style.paddingRight = 6;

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

            var resetBtn = PDDesignSystem.CreateButton("↺  RESTAURAR PADRÕES", PDButtonStyle.Neutral, () =>
            {
                GameSettingsManager.ResetToDefaults();
                RefreshFromSettings();
            }, height: 38f);
            resetBtn.style.marginBottom = 0;
            footer.Add(resetBtn);

            var saveCloseBtn = PDDesignSystem.CreateButton("SALVAR & VOLTAR  ▸", PDButtonStyle.Gold, CloseSettings, height: 40f);
            saveCloseBtn.style.minWidth = 220;
            saveCloseBtn.style.marginBottom = 0;
            footer.Add(saveCloseBtn);

            body.Add(footer);

            SelectTab(0);
            RefreshFromSettings();
            _ui.RegisterPanel(ExclusivePanelId.Settings, backdrop);
        }

        private VisualElement BuildVideoAndBloomPage()
        {
            var page = new VisualElement();
            page.style.flexDirection = FlexDirection.Column;

            // 1) Exibição & Performance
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
            qLabel.style.fontSize = 11;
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
            fpsLabel.style.fontSize = 11;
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
            page.Add(displayCard);

            var cursorCard = PDDesignSystem.CreateSectionCard("Cursor");
            var (auraRow, _) = PDDesignSystem.CreateToggleRow(
                "Aura de mana celestial",
                "Brilho azul animado na espada, para o cursor não se perder no cenário.",
                GameSettingsManager.CursorManaAuraEnabled,
                v => GameSettingsManager.SetCursorManaAuraEnabled(v));
            cursorCard.Add(auraRow);
            page.Add(cursorCard);

            // 2) Calibração de Brilho & Bloom HDR (resolve gráficos estourados!)
            var bloomCard = PDDesignSystem.CreateSectionCard("Harmonização de Brilho & Bloom HDR");
            var bloomHint = new Label("Controla a intensidade do brilho luminoso em magias, cristais e luzes. Recomendado: Equilibrado (55%) ou Suave (35%).");
            bloomHint.style.fontSize = 12;
            bloomHint.style.color = PDDesignSystem.TextMuted;
            bloomHint.style.whiteSpace = WhiteSpace.Normal;
            bloomHint.style.marginBottom = 10;
            bloomCard.Add(bloomHint);

            var presetRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 10 } };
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
            page.Add(bloomCard);

            return page;
        }

        private VisualElement BuildAudioPage()
        {
            var page = new VisualElement();
            page.style.flexDirection = FlexDirection.Column;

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

            var note = new Label("Controla dublagens e falas dos personagens nos diálogos. As cutscenes pós-Boss mantêm sua trilha sonora (BGM) ativa sem conflito de áudio.");
            note.style.fontSize = 11;
            note.style.color = PDDesignSystem.TextMuted;
            note.style.marginTop = 4;
            audioCard.Add(note);

            page.Add(audioCard);
            return page;
        }

        private VisualElement BuildControlsAndLanguagePage()
        {
            var page = new VisualElement();
            page.style.flexDirection = FlexDirection.Column;

            var padCard = PDDesignSystem.CreateSectionCard("PC Desktop · Teclado/Mouse & Controle (Gamepad)");
            _gamepadStatusLbl = new Label("Dispositivo ativo: Teclado + Mouse (conecte um controle Xbox, PlayStation ou Steam Deck a qualquer momento)");
            _gamepadStatusLbl.style.fontSize = 12;
            _gamepadStatusLbl.style.color = PDDesignSystem.CyanAccent;
            _gamepadStatusLbl.style.whiteSpace = WhiteSpace.Normal;
            _gamepadStatusLbl.style.marginBottom = 10;
            padCard.Add(_gamepadStatusLbl);

            var (rumbleRow, _) = PDDesignSystem.CreateToggleRow(
                "Vibração Tátil do Controle (Rumble)",
                "Feedback tátil em golpes críticos, STUN do Boss e explosões de arena.",
                GameSettingsManager.GamepadRumbleEnabled,
                v => GameSettingsManager.SetGamepadRumbleEnabled(v));
            padCard.Add(rumbleRow);

            var mapLbl = new Label(
                "Controle: os glifos do HUD acompanham Xbox e PlayStation automaticamente.\n" +
                "As teclas abaixo são as usadas de verdade no jogo. Clique numa tecla e aperte a nova. " +
                "Setas, clique esquerdo (atacar) e clique direito (habilidade 2) continuam como atalhos extras.");
            mapLbl.style.fontSize = 12;
            mapLbl.style.color = PDDesignSystem.TextMuted;
            mapLbl.style.whiteSpace = WhiteSpace.Normal;
            padCard.Add(mapLbl);

            var reviewBtn = PDDesignSystem.CreateButton(
                GameplayTutorialCopy.SettingsReviewButton,
                PDButtonStyle.Sapphire,
                RequestReviewTutorial,
                height: 38f);
            reviewBtn.name = "settings_review_tutorial";
            reviewBtn.style.marginTop = 12;
            reviewBtn.style.marginBottom = 0;
            padCard.Add(reviewBtn);

            page.Add(padCard);

            page.Add(BuildKeybindCard());

            var langCard = PDDesignSystem.CreateSectionCard("Idioma da Interface & Legendas (7 Idiomas)");
            var langRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            _langButtons.Clear();
            foreach (GameLanguage lang in Enum.GetValues(typeof(GameLanguage)))
            {
                var l = lang;
                var b = new Button(() =>
                {
                    GameSettingsManager.SetLanguage(l);
                    RefreshOptionChips();
                }) { text = GameSettingsManager.GetLanguageButtonLabel(l) };
                b.style.minWidth = 84;
                b.style.marginRight = 6;
                b.style.marginBottom = 6;
                _langButtons.Add((l, b));
                langRow.Add(b);
            }
            langCard.Add(langRow);
            page.Add(langCard);

            return page;
        }

        private VisualElement BuildCombatLogicPage()
        {
            var page = new VisualElement();
            page.style.flexDirection = FlexDirection.Column;
            _clToggleButtons.Clear();
            var cfg = CombatLogicSettings.Active;

            // 1) Fluxo Automático de Alvo & Normal Hit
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
            page.Add(targetCard);

            // 2) Alcance Real, Ritmo e Física de Golpe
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
                0.80f, 1.65f,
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
            page.Add(physCard);

            // 3) Criaturas, Visibilidade 3D & Encerramento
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
                "Abre o resumo completo com Soberanos, Pó de Cristal, itens e Super Baú do Tesouro.",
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
            page.Add(mobCard);

            return page;
        }

        private VisualElement BuildSystemPage()
        {
            var page = new VisualElement();
            page.style.flexDirection = FlexDirection.Column;

            var heroCard = PDDesignSystem.CreateSectionCard("Portador de ANU");
            _heroSectionTitle = heroCard.Q<Label>();
            SyncHeroSectionTitle();
            var gRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            _genderButtons.Clear();

            var maleBtn = new Button(() =>
            {
                GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);
                RefreshOptionChips();
            }) { text = "★ PRÍNCIPE DE ANU (KAEL)" };
            maleBtn.style.flexGrow = 1;
            maleBtn.style.marginRight = 8;
            _genderButtons.Add((HeroProtagonistGender.Male, maleBtn));
            gRow.Add(maleBtn);

            var femBtn = new Button(() =>
            {
                GameSettingsManager.SetHeroGender(HeroProtagonistGender.Female);
                RefreshOptionChips();
            }) { text = "★ PRINCESA DE ANU (AELIRA)" };
            femBtn.style.flexGrow = 1;
            _genderButtons.Add((HeroProtagonistGender.Female, femBtn));
            gRow.Add(femBtn);

            heroCard.Add(gRow);
            page.Add(heroCard);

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
            page.Add(hintCard);

            var sysCard = PDDesignSystem.CreateSectionCard("Sessão & Jogo");
            var btnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween } };

            var menuBtn = PDDesignSystem.CreateButton("◂  MENU PRINCIPAL", PDButtonStyle.Sapphire, () =>
            {
                OnReturnToMainMenuRequested?.Invoke();
                _ui.OpenExclusive(ExclusivePanelId.MainMenu);
            }, height: 40f);
            menuBtn.style.width = Length.Percent(48.5f);
            menuBtn.style.marginBottom = 0;
            btnRow.Add(menuBtn);

            var quitBtn = PDDesignSystem.CreateButton("SAIR PARA O DESKTOP", PDButtonStyle.Danger, GameSettingsManager.QuitGameSafely, height: 40f);
            quitBtn.style.width = Length.Percent(48.5f);
            quitBtn.style.marginBottom = 0;
            btnRow.Add(quitBtn);

            sysCard.Add(btnRow);
            page.Add(sysCard);

            return page;
        }

        private void SelectTab(int index)
        {
            for (int i = 0; i < _tabButtons.Count; i++)
            {
                bool active = i == index;
                var btn = _tabButtons[i];
                PDDesignSystem.ApplyTabPillStyle(btn, active: active);
                btn.style.height = 36;
                btn.style.paddingLeft = 10;
                btn.style.paddingRight = 14;
                btn.style.marginBottom = 6;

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

            _bindHintLbl = new Label("Clique uma tecla e aperte a nova. Esc cancela a escuta.");
            _bindHintLbl.style.fontSize = 12;
            _bindHintLbl.style.color = PDDesignSystem.TextMuted;
            _bindHintLbl.style.whiteSpace = WhiteSpace.Normal;
            _bindHintLbl.style.marginBottom = 8;
            card.Add(_bindHintLbl);

            _bindConflictBox = new VisualElement();
            _bindConflictBox.style.display = DisplayStyle.None;
            _bindConflictBox.style.marginBottom = 8;
            _bindConflictBox.style.minHeight = 220;
            ApplyGlassCardArt(_bindConflictBox);
            _bindConflictLbl = new Label();
            _bindConflictLbl.style.fontSize = 13;
            _bindConflictLbl.style.color = PDDesignSystem.GoldTitle;
            _bindConflictLbl.style.whiteSpace = WhiteSpace.Normal;
            _bindConflictLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bindConflictBox.Add(_bindConflictLbl);
            var conflictRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 10 } };
            var swapBtn = CreateFramedButton("TROCAR", "btn_login_gold_primary", ConfirmPendingSwap, 46f, goldText: true);
            swapBtn.style.marginRight = 8;
            swapBtn.style.minWidth = 130;
            var cancelConf = CreateFramedButton("CANCELAR", "btn_primary_9slice", HideBindConflict, 46f, goldText: false);
            cancelConf.style.minWidth = 130;
            conflictRow.Add(swapBtn);
            conflictRow.Add(cancelConf);
            _bindConflictBox.Add(conflictRow);
            card.Add(_bindConflictBox);

            string lastGroup = null;
            for (int i = 0; i < InputBindingMap.Catalog.Length; i++)
            {
                var info = InputBindingMap.Catalog[i];
                if (info.Group != lastGroup)
                {
                    lastGroup = info.Group;
                    var g = new Label(info.Group.ToUpperInvariant());
                    g.style.fontSize = 11;
                    g.style.color = PDDesignSystem.CyanAccent;
                    g.style.marginTop = 8;
                    g.style.marginBottom = 4;
                    card.Add(g);
                }

                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 6 } };
                ApplyFieldBarArt(row);
                row.style.height = 64;
                row.style.minHeight = 64;
                var name = new Label(info.Label);
                name.style.flexGrow = 1;
                name.style.fontSize = 13;
                name.style.color = PDDesignSystem.TextPrimary;
                name.style.unityFontStyleAndWeight = FontStyle.Bold;
                if (!string.IsNullOrEmpty(info.Notes))
                    name.tooltip = info.Notes;
                var action = info.Action;
                // Mesmo padrão do tutorial (pd-frame-keycap / frame_card_slot, esticado, 58px).
                var btn = CreateKeycapButton(GameInputBindings.KeycapOf(action), () => BeginRebind(action));
                _bindButtons[action] = btn;
                row.Add(name);
                row.Add(btn);
                card.Add(row);
            }

            var restore = CreateFramedButton("RESTAURAR ATALHOS PADRÃO", "btn_login_gold_primary", () =>
            {
                GameInputBindings.CancelListen();
                HideBindConflict();
                GameInputBindings.RestoreDefaultsAndSave();
                RefreshBindButtons();
                if (_bindHintLbl != null) _bindHintLbl.text = "Atalhos restaurados para o padrão desta conta.";
            }, 46f, goldText: true);
            restore.style.marginTop = 12;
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

        private void ApplyFieldBarArt(VisualElement bar)
        {
            if (bar == null) return;
            bar.style.height = 44;
            bar.style.paddingLeft = 22;
            bar.style.paddingRight = 12;
            bar.style.paddingTop = 0;
            bar.style.paddingBottom = 0;
            ApplyStretchedArt(bar, "input_login_field_bar");
        }

        private void ApplyGlassCardArt(VisualElement card)
        {
            if (card == null) return;
            ApplyStretchedArt(card, "frame_login_glass_card");
            // Padding calibrado à área de vidro interna (mesmo do cartão de login).
            card.style.paddingTop = 42;
            card.style.paddingBottom = 50;
            card.style.paddingLeft = 46;
            card.style.paddingRight = 46;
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


        // Mesmo tamanho e regra do tutorial (PdOrnateFrameStyle.KeycapSize / ApplyKeycap em 5b6d758):
        // frame_card_slot é quadrado; 9-slice de 48px esmaga um keycap de ~58px — estica uniforme.
        private const int BindKeycapSize = 58;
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
            int minW = BindKeycapSize;
            if (labelText.Length > 2)
                minW = Mathf.Max(BindKeycapSize, labelText.Length * 11 + 28);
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
            btn.style.fontSize = 13;
            btn.style.whiteSpace = WhiteSpace.NoWrap;
            btn.style.overflow = Overflow.Visible;
            btn.style.color = BindKeycapLabel;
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
                PDDesignSystem.ApplyTabPillStyle(btn, active: GameSettingsManager.CurrentLanguage == lang);
            foreach (var (gender, btn) in _genderButtons)
                PDDesignSystem.ApplyTabPillStyle(btn, active: GameSettingsManager.HeroGender == gender);
            SyncHeroSectionTitle();
        }

        private void SyncHeroSectionTitle()
        {
            if (_heroSectionTitle == null) return;
            bool female = GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
            _heroSectionTitle.text = ClassSkillBarAndCooldownSystem.BearerHonorific(female).ToUpperInvariant();
        }
    }
}
