using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painéis exclusivos do Passo 5 (UI Toolkit USS/CSS):
    /// - Painel 10: Hangar &amp; Frota Orbital (bg_hangar_panel.png)
    /// - Painel 11: Mapa Estelar, Comércio &amp; Diplomacia (bg_starmap_trade.png)
    /// - Painel 12: História &amp; Caixa de Diálogo com Voz ElevenLabs (bg_dialogue_box.png + frame_portrait_circle.png)
    /// - Painel 13: Arena PvP Online &amp; Ranking ELO (bg_pvp_arena.png)
    /// </summary>
    public sealed class GalacticAndOnlinePanels : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private VoiceLineService _voiceService;

        // Diálogo com voz
        private VisualElement _dialogueRoot;
        private VisualElement _dialoguePortraitElement;
        private Label _dialogueSpeakerLabel;
        private Label _dialogueBodyLabel;
        private Label _dialogueVoiceStatusLabel;

        // Hangar / StarMap / PvP labels
        private Label _hangarStatusLabel;
        private Label _starMapStatusLabel;
        private Label _pvpStatusLabel;
        private TextField _pvpRoomCodeField;

        public event Action<string> OnHangarBuildShipRequested;
        public event Action<string> OnTravelPlanetRequested;
        public event Action<string> OnPvPMatchmakeRequested;

        public void Initialize(UIThemeAndPanelManager uiManager, VoiceLineService voiceService = null)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();
            _voiceService = voiceService;

            BuildHangarFleetPanel();
            BuildStarMapTradePanel();
            BuildStoryDialogueOverlay();
            BuildPvPArenaPanel();
        }

        private void BuildHangarFleetPanel()
        {
            var overlay = CreateShell("HANGAR & FROTA ORBITAL", "bg_hangar_panel", 1120, 680, out var body);

            _hangarStatusLabel = new Label("Triângulo Tático Orbital: Caça > Bombardeiro > Artilharia > Caça | Nave-Mãe Gota d'Água pronta");
            _hangarStatusLabel.AddToClassList("pd-status-pill");
            _hangarStatusLabel.style.marginBottom = 14;
            body.Add(_hangarStatusLabel);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;

            AddShipCard(row, "CAÇA INTERCEPTADOR", "Vantagem contra Bombardeiro · Rápido e ágil", "InfantryFighter");
            AddShipCard(row, "BOMBARDEIRO TANQUE", "Vantagem contra Artilharia · Blindagem pesada", "TankBomber");
            AddShipCard(row, "ARTILHARIA ORBITAL", "Vantagem contra Caça · Longo alcance de plasma", "LongRangeArtillery");
            AddShipCard(row, "NAVE-MÃE GOTA D'ÁGUA", "Conquista Planetária & QG Móvel", "Mothership");

            body.Add(row);
            _ui.RegisterPanel(ExclusivePanelId.HangarFleet, overlay);
        }

        private void AddShipCard(VisualElement parent, string title, string desc, string shipKey)
        {
            var card = new VisualElement();
            card.AddToClassList("pd-card");
            card.style.width = 250;
            card.style.marginRight = 12;
            _ui.ApplyArtIfPresent(card, "frame_card_slot");

            var t = new Label(title);
            t.style.unityFontStyleAndWeight = FontStyle.Bold;
            t.style.fontSize = 14;
            var d = new Label(desc);
            d.AddToClassList("pd-subtitle");
            d.style.whiteSpace = WhiteSpace.Normal;
            d.style.marginBottom = 10;

            var btn = new Button(() =>
            {
                _hangarStatusLabel.text = $"Ordem enviada ao Hangar: construir {title}!";
                OnHangarBuildShipRequested?.Invoke(shipKey);
            }) { text = "CONSTRUIR / EQUIPAR" };
            btn.AddToClassList("pd-btn-primary");
            _ui.ApplyArtIfPresent(btn, "btn_primary_9slice");

            card.Add(t);
            card.Add(d);
            card.Add(btn);
            parent.Add(card);
        }

        private void BuildStarMapTradePanel()
        {
            var overlay = CreateShell("MAPA ESTELAR, COMÉRCIO & DIPLOMACIA", "bg_starmap_trade", 1120, 680, out var body);

            _starMapStatusLabel = new Label("Planeta Atual: Terra Nova (Base Principal) · Selecione um destino orbital");
            _starMapStatusLabel.AddToClassList("pd-status-pill");
            _starMapStatusLabel.style.marginBottom = 14;
            body.Add(_starMapStatusLabel);

            string[][] planets =
            {
                new[] { "planet_terra_verde", "Terra Nova (Base Principal)", "Comum · Orgânico · Perigo 1" },
                new[] { "planet_oceania", "Oceania Prime", "Incomum · Orgânico + Metais · Perigo 2" },
                new[] { "planet_cristal", "Aetherion Cristal", "Raro · Minerais + Metais · Perigo 3" },
                new[] { "planet_duna", "Kharak Duna", "Lendário · Metais + Orgânico + Minerais · Perigo 5" }
            };

            foreach (var p in planets)
            {
                string pid = p[0];
                string pname = p[1];
                var card = new VisualElement();
                card.AddToClassList("pd-card");
                card.style.flexDirection = FlexDirection.Row;
                card.style.justifyContent = Justify.SpaceBetween;
                card.style.alignItems = Align.Center;

                var info = new Label($"{pname}  ·  {p[2]}");
                info.style.unityFontStyleAndWeight = FontStyle.Bold;
                var btn = new Button(() =>
                {
                    _starMapStatusLabel.text = $"Rota orbital traçada para {pname}!";
                    OnTravelPlanetRequested?.Invoke(pid);
                }) { text = "VIAJAR / COMERCIAR" };
                btn.AddToClassList("pd-btn-primary");
                _ui.ApplyArtIfPresent(btn, "btn_primary_9slice");

                card.Add(info);
                card.Add(btn);
                body.Add(card);
            }

            _ui.RegisterPanel(ExclusivePanelId.StarMapTrade, overlay);
        }

        private void BuildStoryDialogueOverlay()
        {
            _dialogueRoot = new VisualElement();
            _dialogueRoot.style.position = Position.Absolute;
            _dialogueRoot.style.left = 0;
            _dialogueRoot.style.right = 0;
            _dialogueRoot.style.bottom = 26;
            _dialogueRoot.style.alignItems = Align.Center;

            var box = new VisualElement();
            box.AddToClassList("pd-panel");
            box.style.width = 1120;
            box.style.minHeight = 190;
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            _ui.ApplyArtIfPresent(box, "bg_dialogue_box");

            var portrait = new VisualElement();
            portrait.style.width = 132;
            portrait.style.height = 132;
            portrait.style.marginRight = 20;
            portrait.style.borderTopLeftRadius = 66;
            portrait.style.borderTopRightRadius = 66;
            portrait.style.borderBottomLeftRadius = 66;
            portrait.style.borderBottomRightRadius = 66;
            portrait.style.borderTopWidth = 2;
            portrait.style.borderBottomWidth = 2;
            portrait.style.borderLeftWidth = 2;
            portrait.style.borderRightWidth = 2;
            portrait.style.borderTopColor = new Color(0.91f, 0.76f, 0.40f, 0.9f);
            portrait.style.borderBottomColor = new Color(0.21f, 0.78f, 0.96f, 0.9f);
            _dialoguePortraitElement = portrait;
            _ui.ApplyArtIfPresent(portrait, "hero_male");
            box.Add(portrait);

            var textCol = new VisualElement();
            textCol.style.flexGrow = 1;

            _dialogueSpeakerLabel = new Label("KAEL (CAPITÃO)");
            _dialogueSpeakerLabel.AddToClassList("pd-gold-accent");
            _dialogueSpeakerLabel.style.fontSize = 18;
            _dialogueSpeakerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;

            _dialogueBodyLabel = new Label("O Éter Partido pulsa além da órbita. Preparem os Trusts — vamos avançar!");
            _dialogueBodyLabel.style.fontSize = 15;
            _dialogueBodyLabel.style.whiteSpace = WhiteSpace.Normal;
            _dialogueBodyLabel.style.marginTop = 6;
            _dialogueBodyLabel.style.marginBottom = 10;

            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.justifyContent = Justify.SpaceBetween;
            footer.style.alignItems = Align.Center;

            _dialogueVoiceStatusLabel = new Label("Voz ElevenLabs: pronta (VPS)");
            _dialogueVoiceStatusLabel.AddToClassList("pd-subtitle");

            var closeBtn = new Button(() => _ui.CloseAll()) { text = "CONTINUAR ▸" };
            closeBtn.AddToClassList("pd-btn-secondary");

            footer.Add(_dialogueVoiceStatusLabel);
            footer.Add(closeBtn);

            textCol.Add(_dialogueSpeakerLabel);
            textCol.Add(_dialogueBodyLabel);
            textCol.Add(footer);
            box.Add(textCol);

            _dialogueRoot.Add(box);
            _ui.RegisterPanel(ExclusivePanelId.StoryDialogue, _dialogueRoot);
        }

        public void ShowDialogueWithVoice(string characterId, string speakerName, string text, string resourceClipKey = null)
        {
            if (_dialogueSpeakerLabel != null) _dialogueSpeakerLabel.text = speakerName;
            if (_dialogueBodyLabel != null) _dialogueBodyLabel.text = text;
            if (_dialoguePortraitElement != null)
            {
                string key = !string.IsNullOrEmpty(characterId) ? characterId.ToLowerInvariant() : "hero_male";
                if (_ui.LoadPanelArt(key) != null)
                    _ui.ApplyArtIfPresent(_dialoguePortraitElement, key);
                else
                    _ui.ApplyArtIfPresent(_dialoguePortraitElement, "hero_male");
            }
            _ui.OpenExclusive(ExclusivePanelId.StoryDialogue);

            if (_voiceService != null)
            {
                if (_dialogueVoiceStatusLabel != null) _dialogueVoiceStatusLabel.text = "Sintetizando voz (ElevenLabs)...";
                _voiceService.PlayLine(characterId, text, resourceClipKey, (ok, src) =>
                {
                    if (_dialogueVoiceStatusLabel != null)
                        _dialogueVoiceStatusLabel.text = ok ? $"Voz ativa ({src})" : $"Voz indisponível ({src})";
                });
            }
        }

        private void BuildPvPArenaPanel()
        {
            var overlay = CreateShell("ARENA PVP ONLINE & RANKING ELO", "bg_pvp_arena", 1040, 660, out var body);

            _pvpStatusLabel = new Label("Servidor PvP VPS: http://167.172.205.195:4180 · ELO Inicial: 1000");
            _pvpStatusLabel.AddToClassList("pd-status-pill");
            _pvpStatusLabel.style.marginBottom = 14;
            body.Add(_pvpStatusLabel);

            _pvpRoomCodeField = new TextField("Código de Sala Privada (opcional)") { value = "" };
            _pvpRoomCodeField.AddToClassList("pd-input");
            body.Add(_pvpRoomCodeField);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;

            var btnQueue = new Button(() =>
            {
                string code = _pvpRoomCodeField.value?.Trim() ?? "";
                _pvpStatusLabel.text = string.IsNullOrEmpty(code)
                    ? "Buscando oponente na fila ranqueada ELO..."
                    : $"Entrando na sala privada [{code}]...";
                OnPvPMatchmakeRequested?.Invoke(code);
            }) { text = "BUSCAR PARTIDA RANQUEADA / SALA" };
            btnQueue.AddToClassList("pd-btn-primary");
            btnQueue.style.marginRight = 10;
            _ui.ApplyArtIfPresent(btnQueue, "btn_primary_9slice");

            row.Add(btnQueue);
            body.Add(row);

            _ui.RegisterPanel(ExclusivePanelId.PvPArena, overlay);
        }

        private VisualElement CreateShell(string titleText, string bgAsset, float width, float height, out VisualElement body)
        {
            var overlay = new VisualElement();
            overlay.AddToClassList("pd-overlay");

            var panel = new VisualElement();
            panel.AddToClassList("pd-panel");
            panel.style.width = width;
            panel.style.height = height;
            _ui.ApplyArtIfPresent(panel, bgAsset);

            var header = new VisualElement();
            header.AddToClassList("pd-panel-header");

            var title = new Label(titleText);
            title.AddToClassList("pd-title");
            title.style.fontSize = 20;

            var closeBtn = new Button(() => _ui.CloseAll()) { text = "FECHAR (ESC)" };
            closeBtn.AddToClassList("pd-btn-secondary");

            header.Add(title);
            header.Add(closeBtn);
            panel.Add(header);

            body = new VisualElement();
            body.style.flexGrow = 1;
            panel.Add(body);

            overlay.Add(panel);
            return overlay;
        }
    }
}
