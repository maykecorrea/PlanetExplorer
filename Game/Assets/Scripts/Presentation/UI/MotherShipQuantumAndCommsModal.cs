using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal AAA da Nave-Mãe em UI Toolkit + USS/CSS (<c>Resources/UI/MotherShipModals.uss</c>):
    /// - Modo Núcleo Quântico: telemetria visual completa com status pulsante, barra de Combustível de Dobra,
    ///   cards estilizados (Motor Warp, Escudo Planetário, Órbita Atual, Soberanos) e retrato emoldurado.
    /// - Modo Comunicação Interna / Tripulação: retrato 2D com placa de identificação e balões de diálogo legíveis.
    /// </summary>
    public sealed class MotherShipQuantumAndCommsModal
    {
        public const string StyleSheetResourcePath = "UI/MotherShipModals";
        private const string SovereignCoinsIconPath = "Textures/UI/panels/loot_screen_04_icon_sovereign_coins";

        private readonly UIThemeAndPanelManager _uiTheme;
        private readonly Action _onClosed;
        private StyleSheet _sheet;
        private VisualElement _backdrop;

        public bool IsOpen => _backdrop != null && _backdrop.parent != null;

        public MotherShipQuantumAndCommsModal(UIThemeAndPanelManager uiTheme, Action onClosed = null)
        {
            _uiTheme = uiTheme;
            _onClosed = onClosed;
            _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
        }

        public void Close()
        {
            if (_backdrop != null)
            {
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }
            _onClosed?.Invoke();
        }

        public void OpenReactorCore(
            string title,
            string reactorStatus,
            int fuel,
            int maxFuel,
            int warpTier,
            int shieldTier,
            string orbitPlanetName,
            long sovereigns,
            Texture2D portraitTex,
            string commanderName)
        {
            var contentCol = BuildBaseModal(
                title: string.IsNullOrWhiteSpace(title) ? "NÚCLEO QUÂNTICO DA NAVE-MÃE" : title,
                subtitle: "TELEMETRIA DO REATOR · SALA DE MÁQUINAS",
                emblemGlyph: "✦",
                portraitTex: portraitTex,
                speakerName: string.IsNullOrWhiteSpace(commanderName) ? "COMANDANTE" : commanderName,
                speakerRole: "COMANDO DA NAVE-MÃE",
                footerTag: "ANU-OS · MONITORAMENTO QUÂNTICO EM TEMPO REAL",
                confirmLabel: "FECHAR [ESC]");
            if (contentCol == null) return;

            // 1. Pílula de status pulsante do reator
            var statusBanner = new VisualElement();
            statusBanner.AddToClassList("pd-reactor-status-banner");
            var dot = new VisualElement();
            dot.AddToClassList("pd-reactor-pulse-dot");
            statusBanner.Add(dot);
            var statusLbl = new Label(string.IsNullOrWhiteSpace(reactorStatus)
                ? "Status do Reator: ESTÁVEL (Cristais Ciano em Ressonância)"
                : reactorStatus);
            statusLbl.AddToClassList("pd-reactor-status-text");
            statusBanner.Add(statusLbl);
            contentCol.Add(statusBanner);

            // 2. Cartão com barra de Combustível de Dobra
            int safeMax = Mathf.Max(1, maxFuel);
            int clampedFuel = Mathf.Clamp(fuel, 0, safeMax);
            float pct = Mathf.Clamp01(clampedFuel / (float)safeMax);
            int pctInt = Mathf.RoundToInt(pct * 100f);

            var fuelCard = new VisualElement();
            fuelCard.AddToClassList("pd-reactor-fuel-card");

            var fuelTop = new VisualElement();
            fuelTop.AddToClassList("pd-reactor-fuel-top");
            var fuelLbl = new Label("COMBUSTÍVEL DE DOBRA");
            fuelLbl.AddToClassList("pd-reactor-fuel-label");
            var fuelVal = new Label($"{clampedFuel}/{safeMax}  ({pctInt}%)");
            fuelVal.AddToClassList("pd-reactor-fuel-value");
            fuelTop.Add(fuelLbl);
            fuelTop.Add(fuelVal);
            fuelCard.Add(fuelTop);

            var track = new VisualElement();
            track.AddToClassList("pd-reactor-fuel-track");
            var fill = new VisualElement();
            fill.AddToClassList("pd-reactor-fuel-fill");
            fill.style.width = Length.Percent(pct * 100f);
            track.Add(fill);
            fuelCard.Add(track);
            contentCol.Add(fuelCard);

            // 3. Grade 2×2 de Telemetria
            var grid = new VisualElement();
            grid.AddToClassList("pd-telemetry-grid");

            grid.Add(BuildTelemetryCard("MOTOR WARP", $"Tier {warpTier}", "⚡", null, "pd-telemetry-card--cyan", isGoldValue: false));
            grid.Add(BuildTelemetryCard("ESCUDO PLANETÁRIO", $"Tier {shieldTier}", "◈", null, "pd-telemetry-card--violet", isGoldValue: false));
            grid.Add(BuildTelemetryCard("ÓRBITA ATUAL", string.IsNullOrWhiteSpace(orbitPlanetName) ? "Órbita Segura" : orbitPlanetName, "◎", null, "pd-telemetry-card--emerald", isGoldValue: false));
            grid.Add(BuildTelemetryCard("SOBERANOS", $"{sovereigns:N0}", "★", Resources.Load<Texture2D>(SovereignCoinsIconPath), "pd-telemetry-card--gold", isGoldValue: true));

            contentCol.Add(grid);
        }

        public void OpenDialogue(string title, string body, Texture2D portraitTex, string speakerName = null)
        {
            string resolvedSpeaker = !string.IsNullOrWhiteSpace(speakerName)
                ? speakerName
                : (string.IsNullOrWhiteSpace(title) ? "TRIPULAÇÃO" : title);

            var contentCol = BuildBaseModal(
                title: string.IsNullOrWhiteSpace(title) ? "COMUNICAÇÃO INTERNA DA NAVE-MÃE" : title,
                subtitle: "COMUNICAÇÃO INTERNA · CANAL DA TRIPULAÇÃO",
                emblemGlyph: "❖",
                portraitTex: portraitTex,
                speakerName: resolvedSpeaker,
                speakerRole: "TRIPULAÇÃO DA NAVE-MÃE",
                footerTag: "ANU-OS · TRANSMISSÃO INTERNA DA NAVE",
                confirmLabel: "CONTINUAR [ESC]");
            if (contentCol == null) return;

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("pd-comms-scroll");

            string raw = body ?? string.Empty;
            string[] lines = raw.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (string.IsNullOrEmpty(line)) continue;

                // Linha de contexto entre colchetes [Cabines · HP/MP 100% restaurados]
                if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
                {
                    var pill = new Label("✦ " + line.Substring(1, line.Length - 2).Trim());
                    pill.AddToClassList("pd-comms-context-pill");
                    scroll.Add(pill);
                    continue;
                }

                // Formata falas no padrão "Nome (Humor): texto" como cartão do Tema Global de Chat
                int colon = line.IndexOf(':');
                var card = new VisualElement();
                card.AddToClassList("pd-comms-line-card");
                card.AddToClassList("pd-cosmic-chat-line-card");
                if (colon > 1 && colon < 48)
                {
                    var spkLbl = new Label(line.Substring(0, colon).Trim());
                    spkLbl.AddToClassList("pd-comms-line-speaker");
                    spkLbl.AddToClassList("pd-cosmic-chat-line-speaker");
                    var txtLbl = new Label(line.Substring(colon + 1).Trim());
                    txtLbl.AddToClassList("pd-comms-line-text");
                    txtLbl.AddToClassList("pd-cosmic-chat-line-text");
                    card.Add(spkLbl);
                    card.Add(txtLbl);
                }
                else
                {
                    var txtLbl = new Label(line);
                    txtLbl.AddToClassList("pd-comms-line-text");
                    txtLbl.AddToClassList("pd-cosmic-chat-line-text");
                    card.Add(txtLbl);
                }
                scroll.Add(card);
            }

            contentCol.Add(scroll);
        }

        private VisualElement BuildBaseModal(
            string title,
            string subtitle,
            string emblemGlyph,
            Texture2D portraitTex,
            string speakerName,
            string speakerRole,
            string footerTag,
            string confirmLabel)
        {
            if (_backdrop != null)
            {
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }

            if (_uiTheme == null) return null;
            _uiTheme.EnsureInitialized();
            var root = _uiTheme.Root;
            if (root == null) return null;

            if (_sheet == null)
                _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (_sheet != null && !root.styleSheets.Contains(_sheet))
                root.styleSheets.Add(_sheet);

            var backdrop = new VisualElement { name = "mothership_aaa_modal_backdrop" };
            backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            backdrop.AddToClassList("pd-ship-backdrop");
            backdrop.pickingMode = PickingMode.Position;
            backdrop.RegisterCallback<MouseDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                {
                    Close();
                    evt.StopPropagation();
                }
            });

            var window = new VisualElement { name = "mothership_aaa_modal_window" };
            window.AddToClassList(CosmicThemeApplier.SkipClass);
            window.AddToClassList("pd-ship-window");
            GlobalCosmicChatTheme.ApplyToUitkBox(
                window,
                styleSheetHost: root,
                accentPrimary: GlobalCosmicChatTheme.HeroAccentCyan,
                accentSecondary: GlobalCosmicChatTheme.MentorAccentGold,
                compact: false);
            window.style.paddingLeft = 10;
            window.style.paddingRight = 10;
            window.style.paddingTop = 10;
            window.style.paddingBottom = 10;

            var accent = new VisualElement();
            accent.AddToClassList("pd-ship-top-accent");
            window.Add(accent);

            // Cabeçalho
            var header = new VisualElement();
            header.AddToClassList("pd-ship-header");

            var headerLeft = new VisualElement();
            headerLeft.AddToClassList("pd-ship-header-left");

            var emblem = new VisualElement();
            emblem.AddToClassList("pd-ship-emblem");
            var glyph = new Label(emblemGlyph);
            glyph.AddToClassList("pd-ship-emblem-glyph");
            emblem.Add(glyph);
            headerLeft.Add(emblem);

            var titleCol = new VisualElement();
            titleCol.AddToClassList("pd-ship-title-col");
            var titleLbl = new Label(title);
            titleLbl.AddToClassList("pd-ship-title");
            var subLbl = new Label(subtitle);
            subLbl.AddToClassList("pd-ship-subtitle");
            titleCol.Add(titleLbl);
            titleCol.Add(subLbl);
            headerLeft.Add(titleCol);
            header.Add(headerLeft);

            var closeBtn = new Button(Close) { text = "FECHAR [ESC]" };
            closeBtn.name = "mothership_modal_close_btn";
            closeBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            closeBtn.AddToClassList("pd-ship-close-btn");
            header.Add(closeBtn);
            window.Add(header);

            // Corpo em 2 colunas
            var body = new VisualElement();
            body.AddToClassList("pd-ship-body");

            if (portraitTex != null)
            {
                var pCol = new VisualElement();
                pCol.AddToClassList("pd-ship-portrait-col");

                var pOuter = new VisualElement();
                pOuter.AddToClassList("pd-ship-portrait-outer");
                var pInner = new VisualElement();
                pInner.AddToClassList("pd-ship-portrait-inner");
                var pImg = new Image { image = portraitTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                pImg.AddToClassList("pd-ship-portrait-img");
                pInner.Add(pImg);
                pOuter.Add(pInner);
                GlobalCosmicChatTheme.ApplyToUitkPortrait(pOuter, root);
                pCol.Add(pOuter);

                var plate = new VisualElement();
                plate.AddToClassList("pd-ship-speaker-plate");
                var nameLbl = new Label(speakerName);
                nameLbl.AddToClassList("pd-ship-speaker-name");
                var roleLbl = new Label(speakerRole);
                roleLbl.AddToClassList("pd-ship-speaker-role");
                plate.Add(nameLbl);
                plate.Add(roleLbl);
                pCol.Add(plate);

                body.Add(pCol);
            }

            var contentCol = new VisualElement();
            contentCol.AddToClassList("pd-ship-content-col");
            body.Add(contentCol);
            window.Add(body);

            // Rodapé
            var footer = new VisualElement();
            footer.AddToClassList("pd-ship-footer");
            var tagLbl = new Label(footerTag);
            tagLbl.AddToClassList("pd-ship-footer-tag");
            var okBtn = new Button(Close) { text = confirmLabel };
            okBtn.name = "mothership_modal_confirm_btn";
            okBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            okBtn.AddToClassList("pd-ship-confirm-btn");
            footer.Add(tagLbl);
            footer.Add(okBtn);
            window.Add(footer);

            backdrop.Add(window);
            _backdrop = backdrop;
            root.Add(backdrop);
            backdrop.BringToFront();
            return contentCol;
        }

        private static VisualElement BuildTelemetryCard(string label, string value, string glyph, Texture2D iconTex, string accentClass, bool isGoldValue)
        {
            var card = new VisualElement();
            card.AddToClassList("pd-telemetry-card");
            if (!string.IsNullOrEmpty(accentClass))
                card.AddToClassList(accentClass);

            if (iconTex != null)
            {
                var img = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("pd-telemetry-icon");
                card.Add(img);
            }
            else
            {
                var g = new Label(glyph) { pickingMode = PickingMode.Ignore };
                g.AddToClassList("pd-telemetry-glyph");
                card.Add(g);
            }

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("pd-telemetry-info");
            var k = new Label(label) { pickingMode = PickingMode.Ignore };
            k.AddToClassList("pd-telemetry-k");
            var v = new Label(value) { pickingMode = PickingMode.Ignore };
            v.AddToClassList("pd-telemetry-v");
            if (isGoldValue) v.AddToClassList("pd-telemetry-v--gold");
            info.Add(k);
            info.Add(v);
            card.Add(info);
            return card;
        }
    }
}
