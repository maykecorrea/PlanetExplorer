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
    /// Tutorial AAA interativo exibido automaticamente na **primeira vez** que o jogador entra no Modo Nave (Espaço 3D):
    /// - Explica os controles 6-DOF, uso seguro do <c>[SHIFT]</c> / <c>[ALT]</c> para liberar a setinha em combate
    ///   (sem disparar o laser por acidente), combate espacial &amp; Dobra <c>[TAB]</c>.
    /// - Inclui um **controle ao vivo de Sensibilidade da Nave** (slider <c>0,3×..3,0×</c> + 4 presets rápidos)
    ///   e indica que o mesmo ajuste pode ser alterado a qualquer momento em <b>Configurações (⚙ / ESC) → Controles</b>.
    /// - Persiste a visualização em <see cref="GameSettingsManager.HasSeenSpaceFlightTutorial"/> e pode ser reaberto a qualquer momento.
    /// </summary>
    public sealed class SpaceFlightTutorialOverlay
    {
        private const string ModalOwnerId = "space-flight-tutorial";
        private const string CursorOwnerId = "space-flight-tutorial-cursor";

        private readonly VisualElement _hostRoot;
        private readonly Action _onOpenSettings;
        private readonly Action _onClosed;

        private VisualElement _backdrop;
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
            _backdrop.style.backgroundColor = new Color(0.01f, 0.03f, 0.08f, 0.78f);
            _backdrop.style.alignItems = Align.Center;
            _backdrop.style.justifyContent = Justify.Center;
            _backdrop.style.display = DisplayStyle.None;
            _backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _backdrop) Close(markSeen: true);
            });

            _card = new VisualElement { name = "SpaceFlightTutorialCard" };
            _card.style.width = 880;
            _card.style.maxWidth = Length.Percent(92);
            _card.style.backgroundColor = new Color(0.03f, 0.07f, 0.14f, 0.97f);
            _card.style.borderTopLeftRadius = 16; _card.style.borderTopRightRadius = 16;
            _card.style.borderBottomLeftRadius = 16; _card.style.borderBottomRightRadius = 16;
            Color cyanBorder = new Color(0.24f, 0.84f, 1.00f, 0.82f);
            _card.style.borderTopWidth = 2f; _card.style.borderBottomWidth = 2f;
            _card.style.borderLeftWidth = 2f; _card.style.borderRightWidth = 2f;
            _card.style.borderTopColor = cyanBorder; _card.style.borderBottomColor = cyanBorder;
            _card.style.borderLeftColor = cyanBorder; _card.style.borderRightColor = cyanBorder;
            _card.style.paddingLeft = 24; _card.style.paddingRight = 24;
            _card.style.paddingTop = 20; _card.style.paddingBottom = 20;
            _card.style.flexDirection = FlexDirection.Column;

            // ---- Cabeçalho ----
            var hdr = new VisualElement();
            hdr.style.flexDirection = FlexDirection.Row;
            hdr.style.justifyContent = Justify.SpaceBetween;
            hdr.style.alignItems = Align.Center;
            hdr.style.marginBottom = 14;
            hdr.style.paddingBottom = 10;
            hdr.style.borderBottomWidth = 1f;
            hdr.style.borderBottomColor = new Color(0.24f, 0.76f, 0.98f, 0.28f);

            var titleCol = new VisualElement();
            titleCol.style.flexDirection = FlexDirection.Column;

            var kicker = new Label(LocalizationCatalog.T(
                "PRIMEIRO VOO ESPACIAL · MANUAL DO COMANDANTE",
                "FIRST SPACE FLIGHT · COMMANDER BRIEFING"));
            kicker.style.fontSize = 11;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.color = new Color(0.98f, 0.80f, 0.34f);

            var title = new Label(LocalizationCatalog.T(
                "CONTROLES DA NAVE & SENSIBILIDADE DE VOO",
                "SHIP CONTROLS & FLIGHT SENSITIVITY"));
            title.style.fontSize = 22;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(0.92f, 0.98f, 1.00f);
            title.style.marginTop = 2;

            titleCol.Add(kicker);
            titleCol.Add(title);

            var closeX = new Button(() => Close(markSeen: true)) { name = "SpaceTutorialCloseX", text = "✕" };
            closeX.style.width = 34; closeX.style.height = 34;
            closeX.style.fontSize = 15; closeX.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeX.style.color = new Color(0.92f, 0.96f, 1.00f);
            closeX.style.backgroundColor = new Color(0.14f, 0.20f, 0.34f, 0.92f);
            closeX.style.borderTopLeftRadius = 8; closeX.style.borderTopRightRadius = 8;
            closeX.style.borderBottomLeftRadius = 8; closeX.style.borderBottomRightRadius = 8;
            closeX.style.borderTopWidth = 1f; closeX.style.borderBottomWidth = 1f;
            closeX.style.borderLeftWidth = 1f; closeX.style.borderRightWidth = 1f;
            closeX.style.borderTopColor = new Color(0.40f, 0.78f, 1.00f, 0.45f);
            closeX.style.borderBottomColor = new Color(0.40f, 0.78f, 1.00f, 0.45f);
            closeX.style.borderLeftColor = new Color(0.40f, 0.78f, 1.00f, 0.45f);
            closeX.style.borderRightColor = new Color(0.40f, 0.78f, 1.00f, 0.45f);

            hdr.Add(titleCol);
            hdr.Add(closeX);
            _card.Add(hdr);

            // ---- Grade 2x2 de Dicas Essenciais ----
            var gridRow1 = CreateRow(10);
            gridRow1.Add(CreateTipCard(
                badge: "MOUSE + WASD",
                badgeColor: new Color(0.20f, 0.86f, 1.00f),
                title: LocalizationCatalog.T("Pilotagem 6-DOF (Modo Jato)", "6-DOF Jet Piloting"),
                body: LocalizationCatalog.T(
                    "Mexa o mouse livremente para apontar o nariz da nave. Use W/A/S/D para voar, Espaço/Ctrl para subir/descer, Q/E para girar o casco e [B] para Turbo Iônico.",
                    "Move the mouse freely to steer the ship nose. Use W/A/S/D to fly, Space/Ctrl to ascend/descend, Q/E to roll, and [B] for Ion Boost."),
                marginRight: 10));

            gridRow1.Add(CreateTipCard(
                badge: "[SHIFT] / [ALT]",
                badgeColor: new Color(1.00f, 0.78f, 0.28f),
                title: LocalizationCatalog.T("Soltar a Setinha (Cursor) em Combate", "Free Mouse Cursor in Combat"),
                body: LocalizationCatalog.T(
                    "Segure [SHIFT] (ou [ALT]) para liberar a setinha na tela com segurança — clique no Mapa Estelar, Ativar Mira IA, Skills, Chat ou Configurações sem disparar o laser por acidente!",
                    "Hold [SHIFT] (or [ALT]) to safely unlock the cursor — click the Star Map, AI Aim Assist, Skills, Chat, or Settings without accidentally firing weapons!"),
                marginRight: 0));
            _card.Add(gridRow1);

            var gridRow2 = CreateRow(12);
            gridRow2.Add(CreateTipCard(
                badge: "CLIQUE · 1–7 · TAB",
                badgeColor: new Color(0.98f, 0.46f, 0.34f),
                title: LocalizationCatalog.T("Combate Espacial & Dobra Quântica", "Space Combat & Quantum Warp"),
                body: LocalizationCatalog.T(
                    "Clique Esquerdo (ou [1]) dispara Laser Contínuo, [2] Mísseis, [3] Escudo, [5] IA Regen, [7]/[H] Minas, [R] trava alvo, [V] ativa Mira IA e [TAB] entra em Dobra Quântica.",
                    "Left-Click (or [1]) fires Continuous Laser, [2] Missiles, [3] Shield, [5] Regen AI, [7]/[H] Mines, [R] lock target, [V] AI Aim, and [TAB] engages Quantum Warp."),
                marginRight: 10));

            gridRow2.Add(CreateTipCard(
                badge: "⚙ CONFIGURAÇÕES",
                badgeColor: new Color(0.46f, 0.96f, 0.64f),
                title: LocalizationCatalog.T("Sensibilidade da Nave Personalizável", "Customizable Ship Sensitivity"),
                body: LocalizationCatalog.T(
                    "Achou a nave pesada ou rápida demais? Ajuste a Sensibilidade da Nave abaixo agora mesmo — ou mude a qualquer hora em Configurações (⚙ no topo ou [ESC]) → aba Controles!",
                    "Ship feel too heavy or too twitchy? Adjust Ship Sensitivity right below — or change it anytime in Settings (⚙ top-right or [ESC]) → Controls tab!"),
                marginRight: 0));
            _card.Add(gridRow2);

            // ---- Painel Interativo AO VIVO de Sensibilidade da Nave ----
            var sensBox = new VisualElement { name = "SpaceTutorialSensitivityBox" };
            sensBox.style.backgroundColor = new Color(0.05f, 0.11f, 0.22f, 0.94f);
            sensBox.style.borderTopLeftRadius = 12; sensBox.style.borderTopRightRadius = 12;
            sensBox.style.borderBottomLeftRadius = 12; sensBox.style.borderBottomRightRadius = 12;
            Color goldLine = new Color(0.96f, 0.78f, 0.32f, 0.65f);
            sensBox.style.borderTopWidth = 1.4f; sensBox.style.borderBottomWidth = 1.4f;
            sensBox.style.borderLeftWidth = 1.4f; sensBox.style.borderRightWidth = 1.4f;
            sensBox.style.borderTopColor = goldLine; sensBox.style.borderBottomColor = goldLine;
            sensBox.style.borderLeftColor = goldLine; sensBox.style.borderRightColor = goldLine;
            sensBox.style.paddingLeft = 16; sensBox.style.paddingRight = 16;
            sensBox.style.paddingTop = 12; sensBox.style.paddingBottom = 12;
            sensBox.style.marginBottom = 16;

            var sensTop = new VisualElement();
            sensTop.style.flexDirection = FlexDirection.Row;
            sensTop.style.justifyContent = Justify.SpaceBetween;
            sensTop.style.alignItems = Align.Center;
            sensTop.style.marginBottom = 8;

            var sensTitle = new Label(LocalizationCatalog.T(
                "🎛 AJUSTE RÁPIDO · SENSIBILIDADE & AGILIDADE DA NAVE",
                "🎛 QUICK TUNE · SHIP SENSITIVITY & TURN AGILITY"));
            sensTitle.style.fontSize = 13;
            sensTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            sensTitle.style.color = new Color(1.00f, 0.88f, 0.48f);

            _sensValLbl = new Label("1.00×") { name = "SpaceTutorialSensValue" };
            _sensValLbl.style.fontSize = 15;
            _sensValLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _sensValLbl.style.color = new Color(0.32f, 0.96f, 1.00f);

            sensTop.Add(sensTitle);
            sensTop.Add(_sensValLbl);
            sensBox.Add(sensTop);

            _sensSlider = new Slider(SpaceShipSteeringRules.MinSensitivity, SpaceShipSteeringRules.MaxSensitivity)
            {
                name = "SpaceTutorialSensSlider",
                value = GameSettingsManager.SpaceShipSensitivity
            };
            _sensSlider.style.marginBottom = 10;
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
                pb.style.height = 30;
                pb.style.fontSize = 11;
                pb.style.unityFontStyleAndWeight = FontStyle.Bold;
                pb.style.borderTopLeftRadius = 6; pb.style.borderTopRightRadius = 6;
                pb.style.borderBottomLeftRadius = 6; pb.style.borderBottomRightRadius = 6;
                pb.style.borderTopWidth = 1f; pb.style.borderBottomWidth = 1f;
                pb.style.borderLeftWidth = 1f; pb.style.borderRightWidth = 1f;
                if (i < presets.Length - 1) pb.style.marginRight = 8;
                _presetBtns.Add((pv, pb));
                presetRow.Add(pb);
            }
            sensBox.Add(presetRow);
            _card.Add(sensBox);

            // ---- Rodapé com CTAs ----
            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.justifyContent = Justify.FlexEnd;
            footer.style.alignItems = Align.Center;

            if (_onOpenSettings != null)
            {
                var cfgBtn = new Button(() =>
                {
                    Close(markSeen: true);
                    _onOpenSettings?.Invoke();
                })
                {
                    name = "SpaceTutorialOpenSettingsBtn",
                    text = LocalizationCatalog.T("⚙ ABRIR CONFIGURAÇÕES", "⚙ OPEN SETTINGS")
                };
                cfgBtn.style.height = 42;
                cfgBtn.style.paddingLeft = 16; cfgBtn.style.paddingRight = 16;
                cfgBtn.style.marginRight = 10;
                cfgBtn.style.fontSize = 12;
                cfgBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                cfgBtn.style.color = new Color(0.84f, 0.94f, 1.00f);
                cfgBtn.style.backgroundColor = new Color(0.10f, 0.20f, 0.36f, 0.95f);
                cfgBtn.style.borderTopLeftRadius = 8; cfgBtn.style.borderTopRightRadius = 8;
                cfgBtn.style.borderBottomLeftRadius = 8; cfgBtn.style.borderBottomRightRadius = 8;
                cfgBtn.style.borderTopWidth = 1.2f; cfgBtn.style.borderBottomWidth = 1.2f;
                cfgBtn.style.borderLeftWidth = 1.2f; cfgBtn.style.borderRightWidth = 1.2f;
                cfgBtn.style.borderTopColor = new Color(0.32f, 0.80f, 1.00f, 0.65f);
                cfgBtn.style.borderBottomColor = new Color(0.32f, 0.80f, 1.00f, 0.65f);
                cfgBtn.style.borderLeftColor = new Color(0.32f, 0.80f, 1.00f, 0.65f);
                cfgBtn.style.borderRightColor = new Color(0.32f, 0.80f, 1.00f, 0.65f);
                footer.Add(cfgBtn);
            }

            var okBtn = new Button(() => Close(markSeen: true))
            {
                name = "SpaceTutorialConfirmBtn",
                text = LocalizationCatalog.T("🚀 ENTENDI — DECOLAR PARA O ESPAÇO!", "🚀 GOT IT — LAUNCH INTO SPACE!")
            };
            okBtn.style.height = 44;
            okBtn.style.paddingLeft = 24; okBtn.style.paddingRight = 24;
            okBtn.style.fontSize = 13;
            okBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            okBtn.style.color = new Color(0.06f, 0.04f, 0.01f);
            okBtn.style.backgroundColor = new Color(0.98f, 0.78f, 0.24f, 0.98f);
            okBtn.style.borderTopLeftRadius = 9; okBtn.style.borderTopRightRadius = 9;
            okBtn.style.borderBottomLeftRadius = 9; okBtn.style.borderBottomRightRadius = 9;
            okBtn.style.borderTopWidth = 1.5f; okBtn.style.borderBottomWidth = 1.5f;
            okBtn.style.borderLeftWidth = 1.5f; okBtn.style.borderRightWidth = 1.5f;
            okBtn.style.borderTopColor = new Color(1.00f, 0.94f, 0.68f);
            okBtn.style.borderBottomColor = new Color(1.00f, 0.94f, 0.68f);
            okBtn.style.borderLeftColor = new Color(1.00f, 0.94f, 0.68f);
            okBtn.style.borderRightColor = new Color(1.00f, 0.94f, 0.68f);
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

        private static VisualElement CreateTipCard(string badge, Color badgeColor, string title, string body, float marginRight)
        {
            var card = new VisualElement();
            card.style.flexGrow = 1;
            card.style.flexBasis = 0;
            card.style.minWidth = 0;
            card.style.marginRight = marginRight;
            card.style.backgroundColor = new Color(0.05f, 0.10f, 0.20f, 0.90f);
            card.style.borderTopLeftRadius = 10; card.style.borderTopRightRadius = 10;
            card.style.borderBottomLeftRadius = 10; card.style.borderBottomRightRadius = 10;
            Color bCol = new Color(badgeColor.r, badgeColor.g, badgeColor.b, 0.42f);
            card.style.borderTopWidth = 1.2f; card.style.borderBottomWidth = 1.2f;
            card.style.borderLeftWidth = 1.2f; card.style.borderRightWidth = 1.2f;
            card.style.borderTopColor = bCol; card.style.borderBottomColor = bCol;
            card.style.borderLeftColor = bCol; card.style.borderRightColor = bCol;
            card.style.paddingLeft = 12; card.style.paddingRight = 12;
            card.style.paddingTop = 10; card.style.paddingBottom = 10;

            var pill = new Label(badge);
            pill.style.alignSelf = Align.FlexStart;
            pill.style.fontSize = 10;
            pill.style.unityFontStyleAndWeight = FontStyle.Bold;
            pill.style.color = badgeColor;
            pill.style.backgroundColor = new Color(badgeColor.r * 0.16f, badgeColor.g * 0.16f, badgeColor.b * 0.16f, 0.92f);
            pill.style.paddingLeft = 7; pill.style.paddingRight = 7;
            pill.style.paddingTop = 2; pill.style.paddingBottom = 2;
            pill.style.borderTopLeftRadius = 4; pill.style.borderTopRightRadius = 4;
            pill.style.borderBottomLeftRadius = 4; pill.style.borderBottomRightRadius = 4;
            pill.style.marginBottom = 6;

            var tLbl = new Label(title);
            tLbl.style.fontSize = 13;
            tLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            tLbl.style.color = new Color(0.95f, 0.98f, 1.00f);
            tLbl.style.marginBottom = 4;

            var bLbl = new Label(body);
            bLbl.style.fontSize = 11.5f;
            bLbl.style.color = new Color(0.78f, 0.88f, 0.96f);
            bLbl.style.whiteSpace = WhiteSpace.Normal;

            card.Add(pill);
            card.Add(tLbl);
            card.Add(bLbl);
            return card;
        }
    }
}
