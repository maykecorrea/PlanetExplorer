using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Tutorial AAA interativo em tela ampla exibido automaticamente na **primeira vez** que o jogador entra no Modo Nave (Espaço 3D):
    /// - Apresenta 4 cartões instrucionais AAA com artes holográficas widescreen 16:9 + ícones RGBA dedicados (ZERO quadrados □ de emoji!);
    /// - Explica pilotagem 6-DOF, liberação segura do cursor com <c>[SHIFT]</c> / <c>[ALT]</c>, combate espacial &amp; Dobra <c>[TAB]</c>;
    /// - Inclui console interativo ao vivo de **Sensibilidade da Nave** (<c>0,3×..3,0×</c> + 4 presets rápidos)
    ///   e acesso direto a <b>Configurações ([ESC]) → Controles</b>;
    /// - Persiste visualização em <see cref="GameSettingsManager.HasSeenSpaceFlightTutorial"/> e pode ser reaberto a qualquer momento.
    /// </summary>
    public sealed class SpaceFlightTutorialOverlay
    {
        private const string ModalOwnerId = "space-flight-tutorial";
        private const string CursorOwnerId = "space-flight-tutorial-cursor";

        public const string TexRoot = "Textures/UI/SpaceCombat/Tutorial/";
        public const string IconFlight6Dof = TexRoot + "icon_space_tut_flight6dof";
        public const string IconCursorUnlock = TexRoot + "icon_space_tut_cursor_unlock";
        public const string IconCombatWarp = TexRoot + "icon_space_tut_combat_warp";
        public const string IconSettingsGear = TexRoot + "icon_space_tut_settings_gear";
        public const string IconQuickTune = TexRoot + "icon_space_tut_quick_tune";
        public const string IconLaunchThruster = TexRoot + "icon_space_tut_launch_thruster";

        public const string IllusFlight6Dof = TexRoot + "illus_space_tut_6dof_flight";
        public const string IllusCursorCombat = TexRoot + "illus_space_tut_cursor_combat";
        public const string IllusWeaponsWarp = TexRoot + "illus_space_tut_weapons_warp";
        public const string IllusSensitivityCurve = TexRoot + "illus_space_tut_sensitivity_curve";

        private static readonly Dictionary<string, Texture2D> _texCache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private readonly VisualElement _hostRoot;
        private readonly Action _onOpenSettings;
        private readonly Action _onClosed;

        private VisualElement _backdrop;
        private TutorialSpotlightCoach _blurCoach;
        private VisualElement _card;
        private Slider _sensSlider;
        private Label _sensValLbl;
        private readonly List<(float Value, Button Btn)> _presetBtns = new List<(float, Button)>();
        private bool _isOpen;

        public bool IsOpen => _isOpen && _backdrop != null && _backdrop.style.display == DisplayStyle.Flex;
        public VisualElement BackdropElement => _backdrop;

        public SpaceFlightTutorialOverlay(VisualElement hostRoot, Action onOpenSettings = null, Action onClosed = null)
        {
            _hostRoot = hostRoot;
            _onOpenSettings = onOpenSettings;
            _onClosed = onClosed;
            BuildUi();
        }

        public static Texture2D LoadTutorialTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_texCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null) _texCache[resourcePath] = tex;
            return tex;
        }

        /// <summary>Exibe automaticamente somente se o jogador ainda nunca viu o tutorial do Modo Nave.</summary>
        public bool ShowIfFirstTime()
        {
            GameSettingsManager.EnsureLoaded();
            if (GameSettingsManager.HasSeenSpaceFlightTutorial)
                return false;
            Open();
            return true;
        }

        public void Open()
        {
            if (_backdrop == null) return;
            GameSettingsManager.EnsureLoaded();
            SyncSensitivityWidgets();

            _isOpen = true;
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            _blurCoach?.SetBackdropBlurOnly(true);
            TutorialAaaTheme.PlayCardEntranceAnimation(_card);

            UIInputBlocker.RegisterPickArea(_backdrop);
            UIInputBlocker.SetModalOpen(ModalOwnerId, true);
            GameCursorTheme.SetUiPointerRequired(CursorOwnerId, true);
            SfxBus.RaisePanel("space_flight_tutorial", true);
        }

        public void Close(bool markSeen = true)
        {
            bool wasOpen = _isOpen;
            _isOpen = false;
            if (markSeen)
                GameSettingsManager.MarkSpaceFlightTutorialSeen();

            _blurCoach?.ClearFocus();
            if (_backdrop != null)
            {
                _backdrop.style.display = DisplayStyle.None;
                UIInputBlocker.UnregisterPickArea(_backdrop);
            }
            UIInputBlocker.SetModalOpen(ModalOwnerId, false);
            GameCursorTheme.SetUiPointerRequired(CursorOwnerId, false);
            if (wasOpen)
            {
                SfxBus.RaisePanel("space_flight_tutorial", false);
                _onClosed?.Invoke();
            }
        }

        public void Dispose()
        {
            Close(markSeen: false);
            _blurCoach?.DisposeBlurResources();
            if (_backdrop != null)
            {
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }
            _presetBtns.Clear();
        }

        private void BuildUi()
        {
            if (_hostRoot == null) return;

            _backdrop = new VisualElement { name = "SpaceFlightTutorialBackdrop" };
            _backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            _backdrop.AddToClassList(SolidTextBackdrop.SkipClass);
            _backdrop.pickingMode = PickingMode.Position;
            _backdrop.style.position = Position.Absolute;
            _backdrop.style.left = 0; _backdrop.style.right = 0;
            _backdrop.style.top = 0; _backdrop.style.bottom = 0;
            _backdrop.style.backgroundColor = new Color(0.006f, 0.014f, 0.036f, 0.56f);
            _backdrop.style.alignItems = Align.Center;
            _backdrop.style.justifyContent = Justify.Center;
            _backdrop.style.display = DisplayStyle.None;
            _backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _backdrop) Close(markSeen: true);
            });

            _blurCoach = new TutorialSpotlightCoach(blockOutside: false, dimAlpha: 0.72f);
            _backdrop.Add(_blurCoach);

            // Painel amplo nível AAA (1480px alvo, até 95% largura × 94% altura com rolagem limpa se a janela for compacta)
            _card = new VisualElement { name = "SpaceFlightTutorialCard" };
            _card.style.width = 1480;
            _card.style.maxWidth = Length.Percent(95);
            _card.style.maxHeight = Length.Percent(94);
            _card.style.flexDirection = FlexDirection.Column;
            TutorialAaaTheme.ApplyModalFrame(_card, TutorialAaaTheme.CyanGlow, compact: false);
            _card.style.paddingLeft = 28;
            _card.style.paddingRight = 28;
            _card.style.paddingTop = 22;
            _card.style.paddingBottom = 20;

            // ---- Cabeçalho AAA ----
            var hdr = new VisualElement();
            hdr.style.flexDirection = FlexDirection.Row;
            hdr.style.justifyContent = Justify.SpaceBetween;
            hdr.style.alignItems = Align.Center;
            hdr.style.marginBottom = 16;
            hdr.style.paddingBottom = 12;
            hdr.style.borderBottomWidth = 1.6f;
            hdr.style.borderBottomColor = new Color(0.92f, 0.76f, 0.36f, 0.44f);
            hdr.style.flexShrink = 0;

            var titleWrap = new VisualElement();
            titleWrap.style.flexDirection = FlexDirection.Row;
            titleWrap.style.alignItems = Align.Center;

            var crestWrap = CreateIconMedallion(IconFlight6Dof, 54f, TutorialAaaTheme.CyanGlow, "SpaceTutorialHeaderCrest");
            crestWrap.style.marginRight = 14;
            titleWrap.Add(crestWrap);

            var titleCol = new VisualElement();
            titleCol.style.flexDirection = FlexDirection.Column;

            var kicker = new Label(LocalizationCatalog.T(
                "PRIMEIRO VOO ESPACIAL  ·  MANUAL TÁTICO DO COMANDANTE",
                "FIRST SPACE FLIGHT  ·  COMMANDER TACTICAL BRIEFING"));
            kicker.style.fontSize = 12.5f;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.letterSpacing = 1.6f;
            kicker.style.color = TutorialAaaTheme.CyanGlow;

            var title = new Label(LocalizationCatalog.T(
                "CONTROLES DA NAVE & SENSIBILIDADE DE VOO",
                "SHIP CONTROLS & FLIGHT SENSITIVITY"));
            title.style.fontSize = 27f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = TutorialAaaTheme.GoldBright;
            title.style.marginTop = 2;

            titleCol.Add(kicker);
            titleCol.Add(title);
            titleWrap.Add(titleCol);

            var closeX = new Button(() => Close(markSeen: true)) { name = "SpaceTutorialCloseX", text = "X" };
            closeX.style.width = 42; closeX.style.height = 42;
            closeX.style.fontSize = 17; closeX.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeX.style.color = new Color(0.94f, 0.97f, 1.00f);
            closeX.style.backgroundColor = new Color(0.10f, 0.16f, 0.28f, 0.94f);
            closeX.style.borderTopLeftRadius = 10; closeX.style.borderTopRightRadius = 10;
            closeX.style.borderBottomLeftRadius = 10; closeX.style.borderBottomRightRadius = 10;
            closeX.style.borderTopWidth = 1.4f; closeX.style.borderBottomWidth = 1.4f;
            closeX.style.borderLeftWidth = 1.4f; closeX.style.borderRightWidth = 1.4f;
            closeX.style.borderTopColor = new Color(0.92f, 0.76f, 0.36f, 0.60f);
            closeX.style.borderBottomColor = new Color(0.40f, 0.84f, 1.00f, 0.52f);
            closeX.style.borderLeftColor = new Color(0.40f, 0.84f, 1.00f, 0.48f);
            closeX.style.borderRightColor = new Color(0.40f, 0.84f, 1.00f, 0.48f);

            hdr.Add(titleWrap);
            hdr.Add(closeX);
            _card.Add(hdr);

            // ---- Corpo rolável (cabe inteiro em 1080p+, rola suave em telas 720p) ----
            var bodyScroll = new ScrollView(ScrollViewMode.Vertical) { name = "SpaceTutorialBodyScroll" };
            bodyScroll.style.flexGrow = 1;
            bodyScroll.style.flexShrink = 1;
            bodyScroll.style.marginBottom = 14;
            bodyScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            // ---- Grade 2x2 de Cartões AAA com Ilustrações 16:9 + Ícones RGBA ----
            var gridRow1 = CreateRow(14);
            gridRow1.Add(CreateTipCard(
                badge: "MOUSE + WASD + Q/E + B",
                badgeColor: new Color(0.22f, 0.88f, 1.00f),
                iconPath: IconFlight6Dof,
                illustrationPath: IllusFlight6Dof,
                title: LocalizationCatalog.T("Pilotagem 6-DOF (Modo Jato)", "6-DOF Jet Piloting"),
                body: LocalizationCatalog.T(
                    "Mexa o mouse livremente para apontar o nariz da nave. Use W/A/S/D para manobrar, Espaço/Ctrl para subir ou descer, Q/E para girar o casco e [B] para ativar o Turbo Iônico.",
                    "Move the mouse freely to steer the ship nose. Use W/A/S/D to maneuver, Space/Ctrl to ascend or descend, Q/E to roll the hull, and [B] to engage Ion Boost."),
                marginRight: 14));

            gridRow1.Add(CreateTipCard(
                badge: "[SHIFT] / [ALT]",
                badgeColor: new Color(1.00f, 0.80f, 0.28f),
                iconPath: IconCursorUnlock,
                illustrationPath: IllusCursorCombat,
                title: LocalizationCatalog.T("Soltar o Cursor em Combate", "Free Mouse Cursor in Combat"),
                body: LocalizationCatalog.T(
                    "Segure [SHIFT] (ou [ALT]) para liberar a setinha na tela com segurança — clique no Mapa Estelar, Mira IA, Skills, Chat ou Configurações sem disparar o laser por acidente!",
                    "Hold [SHIFT] (or [ALT]) to safely unlock the pointer — click the Star Map, AI Aim Assist, Skills, Chat, or Settings without accidentally firing weapons!"),
                marginRight: 0));
            bodyScroll.Add(gridRow1);

            var gridRow2 = CreateRow(16);
            gridRow2.Add(CreateTipCard(
                badge: "CLIQUE · 1-7 · R · V · TAB",
                badgeColor: new Color(1.00f, 0.46f, 0.34f),
                iconPath: IconCombatWarp,
                illustrationPath: IllusWeaponsWarp,
                title: LocalizationCatalog.T("Combate Espacial & Dobra Quântica", "Space Combat & Quantum Warp"),
                body: LocalizationCatalog.T(
                    "Clique Esquerdo (ou [1]) dispara Laser Contínuo, [2] Mísseis Guiados, [3] Escudo, [5] IA Regen, [7]/[H] Minas, [R] trava alvo, [V] ativa Mira IA e [TAB] inicia a Dobra Quântica.",
                    "Left-Click (or [1]) fires Continuous Laser, [2] Guided Missiles, [3] Shield, [5] Regen AI, [7]/[H] Mines, [R] locks target, [V] toggles AI Aim, and [TAB] engages Quantum Warp."),
                marginRight: 14));

            gridRow2.Add(CreateTipCard(
                badge: LocalizationCatalog.T("CONFIGURAÇÕES  ·  [ESC]", "SETTINGS  ·  [ESC]"),
                badgeColor: new Color(0.44f, 0.96f, 0.66f),
                iconPath: IconSettingsGear,
                illustrationPath: IllusSensitivityCurve,
                title: LocalizationCatalog.T("Sensibilidade da Nave Personalizável", "Customizable Ship Sensitivity"),
                body: LocalizationCatalog.T(
                    "Achou a nave pesada ou arisca demais? Ajuste a curva de resposta abaixo em tempo real — ou altere quando quiser em Configurações (botão no topo direito ou tecla [ESC]) na aba Controles!",
                    "Ship feel too heavy or too twitchy? Tune the flight response curve live below — or change it anytime in Settings (top-right gear button or [ESC]) under the Controls tab!"),
                marginRight: 0));
            bodyScroll.Add(gridRow2);

            // ---- Console Interativo AO VIVO de Sensibilidade da Nave ----
            var sensBox = new VisualElement { name = "SpaceTutorialSensitivityBox" };
            sensBox.style.backgroundColor = new Color(0.045f, 0.105f, 0.215f, 0.95f);
            sensBox.style.borderTopLeftRadius = 14; sensBox.style.borderTopRightRadius = 14;
            sensBox.style.borderBottomLeftRadius = 14; sensBox.style.borderBottomRightRadius = 14;
            Color goldLine = new Color(0.96f, 0.78f, 0.32f, 0.68f);
            sensBox.style.borderTopWidth = 1.6f; sensBox.style.borderBottomWidth = 1.6f;
            sensBox.style.borderLeftWidth = 1.6f; sensBox.style.borderRightWidth = 1.6f;
            sensBox.style.borderTopColor = goldLine; sensBox.style.borderBottomColor = goldLine;
            sensBox.style.borderLeftColor = goldLine; sensBox.style.borderRightColor = goldLine;
            sensBox.style.paddingLeft = 20; sensBox.style.paddingRight = 20;
            sensBox.style.paddingTop = 14; sensBox.style.paddingBottom = 14;

            var sensTop = new VisualElement();
            sensTop.style.flexDirection = FlexDirection.Row;
            sensTop.style.justifyContent = Justify.SpaceBetween;
            sensTop.style.alignItems = Align.Center;
            sensTop.style.marginBottom = 10;

            var sensTitleWrap = new VisualElement();
            sensTitleWrap.style.flexDirection = FlexDirection.Row;
            sensTitleWrap.style.alignItems = Align.Center;

            var quickTuneIcon = CreateInlineIcon(IconQuickTune, 26f, "SpaceTutorialQuickTuneIcon");
            if (quickTuneIcon != null)
            {
                quickTuneIcon.style.marginRight = 10;
                sensTitleWrap.Add(quickTuneIcon);
            }

            var sensTitle = new Label(LocalizationCatalog.T(
                "AJUSTE RÁPIDO  ·  SENSIBILIDADE & AGILIDADE DA NAVE",
                "QUICK TUNE  ·  SHIP SENSITIVITY & TURN AGILITY"));
            sensTitle.style.fontSize = 15f;
            sensTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            sensTitle.style.color = new Color(1.00f, 0.88f, 0.48f);
            sensTitleWrap.Add(sensTitle);

            _sensValLbl = new Label("1.00×") { name = "SpaceTutorialSensValue" };
            _sensValLbl.style.fontSize = 19f;
            _sensValLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _sensValLbl.style.color = new Color(0.32f, 0.96f, 1.00f);

            sensTop.Add(sensTitleWrap);
            sensTop.Add(_sensValLbl);
            sensBox.Add(sensTop);

            _sensSlider = new Slider(SpaceShipSteeringRules.MinSensitivity, SpaceShipSteeringRules.MaxSensitivity)
            {
                name = "SpaceTutorialSensSlider",
                value = GameSettingsManager.SpaceShipSensitivity
            };
            _sensSlider.style.marginBottom = 12;
            _sensSlider.RegisterValueChangedCallback(evt =>
            {
                GameSettingsManager.SetSpaceShipSensitivity(evt.newValue);
                SyncSensitivityWidgets();
            });
            sensBox.Add(_sensSlider);

            var presetRow = new VisualElement();
            presetRow.style.flexDirection = FlexDirection.Row;
            presetRow.style.justifyContent = Justify.SpaceBetween;
            (float Val, string Pt, string En)[] presets =
            {
                (0.70f, "Suave (0,7×)", "Smooth (0.7×)"),
                (1.00f, "Padrão (1,0×)", "Default (1.0×)"),
                (1.60f, "Ágil (1,6×)", "Agile (1.6×)"),
                (2.30f, "Caça (2,3×)", "Fighter (2.3×)")
            };
            for (int i = 0; i < presets.Length; i++)
            {
                float pv = presets[i].Val;
                var pb = new Button(() =>
                {
                    GameSettingsManager.SetSpaceShipSensitivity(pv);
                    SyncSensitivityWidgets();
                })
                {
                    name = $"SpaceTutorialSensPreset_{i}",
                    text = LocalizationCatalog.T(presets[i].Pt, presets[i].En)
                };
                pb.style.flexGrow = 1;
                pb.style.flexBasis = 0;
                pb.style.height = 38;
                pb.style.fontSize = 13;
                pb.style.unityFontStyleAndWeight = FontStyle.Bold;
                pb.style.borderTopLeftRadius = 8; pb.style.borderTopRightRadius = 8;
                pb.style.borderBottomLeftRadius = 8; pb.style.borderBottomRightRadius = 8;
                pb.style.borderTopWidth = 1.2f; pb.style.borderBottomWidth = 1.2f;
                pb.style.borderLeftWidth = 1.2f; pb.style.borderRightWidth = 1.2f;
                if (i < presets.Length - 1) pb.style.marginRight = 10;
                _presetBtns.Add((pv, pb));
                presetRow.Add(pb);
            }
            sensBox.Add(presetRow);
            bodyScroll.Add(sensBox);
            _card.Add(bodyScroll);

            // ---- Rodapé AAA com CTAs com Ícones RGBA Embutidos (ZERO □!) ----
            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.justifyContent = Justify.FlexEnd;
            footer.style.alignItems = Align.Center;
            footer.style.flexShrink = 0;

            if (_onOpenSettings != null)
            {
                var cfgBtn = new Button(() =>
                {
                    Close(markSeen: true);
                    _onOpenSettings?.Invoke();
                })
                {
                    name = "SpaceTutorialOpenSettingsBtn",
                    text = string.Empty
                };
                TutorialAaaTheme.ApplySecondaryButton(cfgBtn, height: 50f, minWidth: 256f, cyanTint: true);
                cfgBtn.style.marginRight = 14;
                cfgBtn.style.paddingLeft = 20;
                cfgBtn.style.paddingRight = 22;
                PopulateIconButtonContent(
                    cfgBtn,
                    IconSettingsGear,
                    22f,
                    LocalizationCatalog.T("ABRIR CONFIGURAÇÕES", "OPEN SETTINGS"),
                    13.5f,
                    new Color(0.92f, 0.97f, 1.00f));
                footer.Add(cfgBtn);
            }

            var okBtn = new Button(() => Close(markSeen: true))
            {
                name = "SpaceTutorialConfirmBtn",
                text = string.Empty
            };
            TutorialAaaTheme.ApplyPrimaryButton(okBtn, height: 54f, minWidth: 356f);
            okBtn.style.paddingLeft = 28;
            okBtn.style.paddingRight = 30;
            PopulateIconButtonContent(
                okBtn,
                IconLaunchThruster,
                26f,
                LocalizationCatalog.T("ENTENDI — DECOLAR PARA O ESPAÇO!", "GOT IT — LAUNCH INTO SPACE!"),
                14.5f,
                new Color(0.08f, 0.05f, 0.01f));
            footer.Add(okBtn);

            _card.Add(footer);
            _backdrop.Add(_card);
            _hostRoot.Add(_backdrop);
            SyncSensitivityWidgets();
        }

        private void SyncSensitivityWidgets()
        {
            float s = GameSettingsManager.SpaceShipSensitivity;
            if (_sensSlider != null) _sensSlider.SetValueWithoutNotify(s);
            if (_sensValLbl != null) _sensValLbl.text = $"{s:0.00}×";
            for (int i = 0; i < _presetBtns.Count; i++)
            {
                var (pv, btn) = _presetBtns[i];
                bool active = Mathf.Abs(s - pv) < 0.08f;
                btn.style.backgroundColor = active
                    ? new Color(0.16f, 0.56f, 0.78f, 0.96f)
                    : new Color(0.08f, 0.14f, 0.26f, 0.92f);
                btn.style.color = active ? Color.white : new Color(0.76f, 0.88f, 0.98f);
                Color bc = active ? new Color(0.42f, 0.94f, 1.00f) : new Color(0.24f, 0.44f, 0.66f, 0.55f);
                btn.style.borderTopColor = bc; btn.style.borderBottomColor = bc;
                btn.style.borderLeftColor = bc; btn.style.borderRightColor = bc;
            }
        }

        private static VisualElement CreateRow(float marginBottom)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Stretch;
            r.style.marginBottom = marginBottom;
            return r;
        }

        private static VisualElement CreateTipCard(
            string badge,
            Color badgeColor,
            string iconPath,
            string illustrationPath,
            string title,
            string body,
            float marginRight)
        {
            var card = new VisualElement();
            card.style.flexGrow = 1;
            card.style.flexBasis = 0;
            card.style.minWidth = 0;
            card.style.marginRight = marginRight;
            card.style.backgroundColor = new Color(0.042f, 0.088f, 0.185f, 0.94f);
            card.style.borderTopLeftRadius = 12; card.style.borderTopRightRadius = 12;
            card.style.borderBottomLeftRadius = 12; card.style.borderBottomRightRadius = 12;
            Color bCol = new Color(badgeColor.r, badgeColor.g, badgeColor.b, 0.52f);
            card.style.borderTopWidth = 1.4f; card.style.borderBottomWidth = 1.4f;
            card.style.borderLeftWidth = 1.4f; card.style.borderRightWidth = 1.4f;
            card.style.borderTopColor = bCol; card.style.borderBottomColor = bCol;
            card.style.borderLeftColor = bCol; card.style.borderRightColor = bCol;
            card.style.paddingLeft = 14; card.style.paddingRight = 14;
            card.style.paddingTop = 12; card.style.paddingBottom = 14;

            // 1. Ilustração instrucional widescreen AAA (16:9 holográfica sem texto sobreposto)
            var illusTex = LoadTutorialTexture(illustrationPath);
            if (illusTex != null)
            {
                var illusFrame = new VisualElement { name = "SpaceTutCardIllus" };
                illusFrame.pickingMode = PickingMode.Ignore;
                illusFrame.style.height = 172;
                illusFrame.style.marginBottom = 10;
                illusFrame.style.borderTopLeftRadius = 8; illusFrame.style.borderTopRightRadius = 8;
                illusFrame.style.borderBottomLeftRadius = 8; illusFrame.style.borderBottomRightRadius = 8;
                illusFrame.style.overflow = Overflow.Hidden;
                illusFrame.style.backgroundImage = new StyleBackground(illusTex);
                illusFrame.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                Color rim = new Color(badgeColor.r, badgeColor.g, badgeColor.b, 0.45f);
                illusFrame.style.borderTopWidth = 1f; illusFrame.style.borderBottomWidth = 1.6f;
                illusFrame.style.borderLeftWidth = 1f; illusFrame.style.borderRightWidth = 1f;
                illusFrame.style.borderTopColor = rim; illusFrame.style.borderBottomColor = badgeColor;
                illusFrame.style.borderLeftColor = rim; illusFrame.style.borderRightColor = rim;
                card.Add(illusFrame);
            }

            // 2. Cabeçalho do cartão: Ícone RGBA em medalhão + pílula de atalho + título destacado
            var headerRow = new VisualElement();
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.marginBottom = 8;

            var iconMedallion = CreateIconMedallion(iconPath, 38f, badgeColor, "SpaceTutCardIcon");
            iconMedallion.style.marginRight = 10;
            iconMedallion.style.flexShrink = 0;
            headerRow.Add(iconMedallion);

            var titleStack = new VisualElement();
            titleStack.style.flexDirection = FlexDirection.Column;
            titleStack.style.flexGrow = 1;
            titleStack.style.minWidth = 0;

            var pill = new Label(badge);
            pill.style.alignSelf = Align.FlexStart;
            pill.style.fontSize = 11f;
            pill.style.unityFontStyleAndWeight = FontStyle.Bold;
            pill.style.letterSpacing = 0.8f;
            pill.style.color = badgeColor;
            pill.style.backgroundColor = new Color(badgeColor.r * 0.16f, badgeColor.g * 0.16f, badgeColor.b * 0.16f, 0.94f);
            pill.style.paddingLeft = 8; pill.style.paddingRight = 8;
            pill.style.paddingTop = 2; pill.style.paddingBottom = 2;
            pill.style.borderTopLeftRadius = 5; pill.style.borderTopRightRadius = 5;
            pill.style.borderBottomLeftRadius = 5; pill.style.borderBottomRightRadius = 5;
            pill.style.marginBottom = 4;

            var tLbl = new Label(title);
            tLbl.style.fontSize = 16.5f;
            tLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            tLbl.style.color = new Color(0.96f, 0.98f, 1.00f);
            tLbl.style.whiteSpace = WhiteSpace.Normal;

            titleStack.Add(pill);
            titleStack.Add(tLbl);
            headerRow.Add(titleStack);
            card.Add(headerRow);

            var bLbl = new Label(body);
            bLbl.style.fontSize = 13.5f;
            bLbl.style.color = new Color(0.82f, 0.90f, 0.98f);
            bLbl.style.whiteSpace = WhiteSpace.Normal;
            card.Add(bLbl);

            return card;
        }

        private static VisualElement CreateIconMedallion(string iconPath, float sizePx, Color accent, string name)
        {
            var box = new VisualElement { name = name };
            box.pickingMode = PickingMode.Ignore;
            box.style.width = sizePx;
            box.style.height = sizePx;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.backgroundColor = new Color(0.06f, 0.12f, 0.24f, 0.94f);
            float rad = sizePx * 0.24f;
            box.style.borderTopLeftRadius = rad; box.style.borderTopRightRadius = rad;
            box.style.borderBottomLeftRadius = rad; box.style.borderBottomRightRadius = rad;
            Color rim = new Color(accent.r, accent.g, accent.b, 0.65f);
            box.style.borderTopWidth = 1.2f; box.style.borderBottomWidth = 1.2f;
            box.style.borderLeftWidth = 1.2f; box.style.borderRightWidth = 1.2f;
            box.style.borderTopColor = rim; box.style.borderBottomColor = rim;
            box.style.borderLeftColor = rim; box.style.borderRightColor = rim;

            var tex = LoadTutorialTexture(iconPath);
            if (tex != null)
            {
                var img = new VisualElement();
                img.pickingMode = PickingMode.Ignore;
                float inner = sizePx * 0.80f;
                img.style.width = inner;
                img.style.height = inner;
                img.style.backgroundImage = new StyleBackground(tex);
                img.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                box.Add(img);
            }
            return box;
        }

        private static VisualElement CreateInlineIcon(string iconPath, float sizePx, string name)
        {
            var tex = LoadTutorialTexture(iconPath);
            if (tex == null) return null;
            var img = new VisualElement { name = name };
            img.pickingMode = PickingMode.Ignore;
            img.style.width = sizePx;
            img.style.height = sizePx;
            img.style.flexShrink = 0;
            img.style.backgroundImage = new StyleBackground(tex);
            img.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            return img;
        }

        private static void PopulateIconButtonContent(
            Button btn,
            string iconPath,
            float iconSizePx,
            string labelText,
            float fontSize,
            Color textColor)
        {
            var row = new VisualElement();
            row.pickingMode = PickingMode.Ignore;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.Center;
            row.style.flexGrow = 1;

            var icon = CreateInlineIcon(iconPath, iconSizePx, btn.name + "_Icon");
            if (icon != null)
            {
                icon.style.marginRight = 9;
                row.Add(icon);
            }

            var lbl = new Label(labelText);
            lbl.pickingMode = PickingMode.Ignore;
            lbl.style.fontSize = fontSize;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = textColor;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            row.Add(lbl);

            btn.Add(row);
        }
    }
}
