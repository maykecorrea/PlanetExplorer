using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.UIElements;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painéis exclusivos do Passo 5 (UI Toolkit USS/CSS):
    /// - Painel 10: Hangar &amp; Frota Orbital (bg_hangar_panel.png)
    /// - Painel 11: Mapa Estelar, Comércio &amp; Diplomacia (bg_starmap_trade.png)
    /// - Painel 12: História &amp; Caixa de Diálogo com Voz ElevenLabs (bg_dialogue_box.png + frame_portrait_circle.png)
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
        private VisualElement _hangarFleetAndRepairContainer;
        private Label _starMapStatusLabel;
        private VisualElement _starMapPreviewContainer;
        private string _selectedStarMapPlanetId = "planet_terra_verde";
        private int _starMapSubTab; // 0 = Exploração & Drops, 1 = Rotas & Mercado (11 Planetas), 2 = Contratos & Diplomacia
        private BestiaryDiscoveryState _bestiaryState;
        private GameSession _session;

        public void BindBestiaryState(BestiaryDiscoveryState bestiaryState)
        {
            _bestiaryState = bestiaryState;
            RefreshStarMapPlanetPreview();
        }

        public void BindGameSession(GameSession session)
        {
            _session = session;
            if (session != null && _bestiaryState == null)
                _bestiaryState = session.Bestiary;
            RefreshHangarFleetAndRepairPanel();
            RefreshStarMapPlanetPreview();
        }

        public event Action<string> OnHangarBuildShipRequested;
        public event Action<string> OnTravelPlanetRequested;
        public event Action OnDialogueContinueClicked;

        public void Initialize(UIThemeAndPanelManager uiManager, VoiceLineService voiceService = null)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();
            _voiceService = voiceService;

            BuildHangarFleetPanel();
            BuildStarMapTradePanel();
            BuildStoryDialogueOverlay();
        }

        private void BuildHangarFleetPanel()
        {
            var overlay = CreateShell("HANGAR DA BASE — CONTROLE, CRIAÇÃO & REPARO DE FROTA", "bg_hangar_panel", 1160, 740, out var body);

            _hangarStatusLabel = new Label("Hangar do Planeta Base: Crie, controle e repare sua Frota Orbital e a Nave-Mãe aqui.");
            _hangarStatusLabel.AddToClassList("pd-status-pill");
            _hangarStatusLabel.style.marginBottom = 12;
            body.Add(_hangarStatusLabel);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.marginBottom = 12;

            AddShipCard(row, "CAÇA INTERCEPTADOR", "Vantagem contra Bombardeiro · Rápido e ágil", "InfantryFighter");
            AddShipCard(row, "BOMBARDEIRO TANQUE", "Vantagem contra Artilharia · Blindagem pesada", "TankBomber");
            AddShipCard(row, "ARTILHARIA ORBITAL", "Vantagem contra Caça · Longo alcance de plasma", "LongRangeArtillery");
            AddShipCard(row, "NAVE-MÃE GOTA D'ÁGUA", "Conquista Planetária & QG Móvel", "Mothership");

            body.Add(row);

            _hangarFleetAndRepairContainer = new VisualElement();
            _hangarFleetAndRepairContainer.style.flexDirection = FlexDirection.Column;
            _hangarFleetAndRepairContainer.style.flexGrow = 1;
            _hangarFleetAndRepairContainer.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.88f);
            _hangarFleetAndRepairContainer.style.paddingLeft = 14;
            _hangarFleetAndRepairContainer.style.paddingRight = 14;
            _hangarFleetAndRepairContainer.style.paddingTop = 10;
            _hangarFleetAndRepairContainer.style.paddingBottom = 10;
            _hangarFleetAndRepairContainer.style.borderTopWidth = 1;
            _hangarFleetAndRepairContainer.style.borderTopColor = new Color(0.32f, 0.68f, 0.90f, 0.65f);
            body.Add(_hangarFleetAndRepairContainer);

            RefreshHangarFleetAndRepairPanel();
            _ui.RegisterPanel(ExclusivePanelId.HangarFleet, overlay);
        }

        public void RefreshHangarFleetAndRepairPanel()
        {
            if (_hangarFleetAndRepairContainer == null) return;
            _hangarFleetAndRepairContainer.Clear();

            var hangar = _session?.Hangar;
            if (hangar == null)
            {
                var info = new Label("Conecte uma sessão no Planeta Base para gerenciar e reparar sua frota no Hangar.");
                info.AddToClassList("pd-subtitle");
                _hangarFleetAndRepairContainer.Add(info);
                return;
            }

            // Linha de cabeçalho: Nave-Mãe + Reparo Total da Frota
            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 8;

            int dmgPct = Mathf.Clamp(hangar.FlagshipStructuralDamagePercent, 0, 100);
            int integrity = 100 - dmgPct;
            var hullLbl = new Label($"NAVE-MÃE: Casco {integrity}% {(dmgPct > 0 ? $"(-{dmgPct}% dano estrutural)" : "(100% íntegra)")}  ·  Frota Ativa: {hangar.ActiveShipCount}  ·  Danificadas: {hangar.DamagedCombatShipCount}");
            hullLbl.style.fontSize = 13;
            hullLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            hullLbl.style.color = dmgPct > 0 || hangar.DamagedCombatShipCount > 0
                ? new Color(1.0f, 0.68f, 0.34f)
                : new Color(0.38f, 0.96f, 0.64f);
            topRow.Add(hullLbl);

            var btnGroup = new VisualElement();
            btnGroup.style.flexDirection = FlexDirection.Row;

            if (dmgPct > 0)
            {
                var (fMet, fSov) = hangar.GetFlagshipRepairCost();
                var repairFlagshipBtn = new Button(() =>
                {
                    var res = _session.RepairFlagshipStructuralDamage();
                    if (_hangarStatusLabel != null) _hangarStatusLabel.text = res.Message;
                    RefreshHangarFleetAndRepairPanel();
                }) { text = $"REPARAR NAVE-MÃE ({fMet}M · {fSov:N0} SOB)" };
                repairFlagshipBtn.AddToClassList("pd-btn-gold");
                repairFlagshipBtn.style.marginRight = 8;
                btnGroup.Add(repairFlagshipBtn);
            }

            if (hangar.NeedsAnyRepair)
            {
                var (allMet, allSov, _, _) = hangar.GetFullFleetRepairSummary();
                var repairAllBtn = new Button(() =>
                {
                    var res = _session.RepairEntireFleetInHangar();
                    if (_hangarStatusLabel != null) _hangarStatusLabel.text = res.Message;
                    RefreshHangarFleetAndRepairPanel();
                }) { text = $"REPARAR TODA A FROTA ({allMet}M · {allSov:N0} SOB)" };
                repairAllBtn.AddToClassList("pd-btn-primary");
                btnGroup.Add(repairAllBtn);
            }

            topRow.Add(btnGroup);
            _hangarFleetAndRepairContainer.Add(topRow);

            // Lista de Controle & Reparo Individual da Frota
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.maxHeight = 260;

            bool anyShip = false;
            foreach (var ship in hangar.CombatShips)
            {
                if (ship == null || ship.IsDestroyed) continue;
                anyShip = true;
                string capturedId = ship.ShipId;

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.alignItems = Align.Center;
                row.style.paddingLeft = 10; row.style.paddingRight = 10;
                row.style.paddingTop = 5; row.style.paddingBottom = 5;
                row.style.marginBottom = 4;
                row.style.backgroundColor = new Color(0.032f, 0.032f, 0.032f, 0.92f);

                bool damaged = ship.EffectiveCurrentHp < ship.MaxHp;
                var nameLbl = new Label($"{ship.Name} ({OrbitalBattleSimulation.GetRoleDisplayName(ship.Role)} T{ship.UpgradeTier})  ·  HP {ship.EffectiveCurrentHp}/{ship.MaxHp}  ·  [{(ship.AssignedToMarshalFleet ? "NA FROTA" : "RESERVA")}]");
                nameLbl.style.fontSize = 12;
                nameLbl.style.color = damaged ? new Color(1.0f, 0.74f, 0.40f) : new Color(0.88f, 0.94f, 1.0f);
                row.Add(nameLbl);

                var actions = new VisualElement();
                actions.style.flexDirection = FlexDirection.Row;

                var toggleBtn = new Button(() =>
                {
                    var res = _session.ToggleMarshalShip(capturedId);
                    if (_hangarStatusLabel != null) _hangarStatusLabel.text = res.Message;
                    RefreshHangarFleetAndRepairPanel();
                }) { text = ship.AssignedToMarshalFleet ? "RECOLHER" : "ENVIAR P/ FROTA" };
                toggleBtn.AddToClassList("pd-btn-secondary");
                toggleBtn.style.marginRight = 6;
                actions.Add(toggleBtn);

                if (damaged)
                {
                    var (rm, rs) = HangarFleetManager.GetCombatShipRepairCost(ship);
                    var repairShipBtn = new Button(() =>
                    {
                        var res = _session.RepairHangarCombatShip(capturedId);
                        if (_hangarStatusLabel != null) _hangarStatusLabel.text = res.Message;
                        RefreshHangarFleetAndRepairPanel();
                    }) { text = $"REPARAR ({rm}M · {rs:N0} SOB)" };
                    repairShipBtn.AddToClassList("pd-btn-gold");
                    actions.Add(repairShipBtn);
                }

                row.Add(actions);
                scroll.Add(row);
            }

            if (!anyShip)
            {
                var emptyLbl = new Label("Nenhuma nave ativa no Hangar. Construa novas naves nos cards acima.");
                emptyLbl.AddToClassList("pd-subtitle");
                scroll.Add(emptyLbl);
            }

            _hangarFleetAndRepairContainer.Add(scroll);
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
            var overlay = CreateShell("MAPA ESTELAR — EXPLORAÇÃO, ROTAS COMERCIAIS & DIPLOMACIA (11 PLANETAS)", "bg_starmap_trade", 1240, 750, out var body);

            _starMapStatusLabel = new Label("Selecione um planeta para inspecionar Monstros/Drops, Rotas Comerciais em SOB ou Contratos & Diplomacia!");
            _starMapStatusLabel.AddToClassList("pd-status-pill");
            _starMapStatusLabel.style.marginBottom = 8;
            body.Add(_starMapStatusLabel);

            // Barra de 3 Sub-Abas: Exploração/Drops | Rotas & Mercado | Contratos & Diplomacia
            var subTabs = new VisualElement();
            subTabs.AddToClassList("pd-tabs-bar");
            subTabs.style.marginBottom = 8;
            AddStarMapSubTab(subTabs, "EXPLORAÇÃO & DROPS", 0);
            AddStarMapSubTab(subTabs, "ROTAS & MERCADO (11 PLANETAS)", 1);
            AddStarMapSubTab(subTabs, "CONTRATOS & DIPLOMACIA", 2);
            body.Add(subTabs);

            var splitRow = new VisualElement();
            splitRow.style.flexDirection = FlexDirection.Row;
            splitRow.style.flexGrow = 1;
            splitRow.style.minHeight = 560;

            // COLUNA ESQUERDA: Lista dos 11 Planetas
            var leftList = new ScrollView(ScrollViewMode.Vertical);
            leftList.style.width = 390;
            leftList.style.marginRight = 14;
            leftList.style.flexShrink = 0;

            string[][] planets =
            {
                new[] { "planet_terra_verde", "01. Terra Nova (Base)", "Lv. 1–10 · T1–T2" },
                new[] { "planet_khardun", "02. Khar-Dûn (Cap. I)", "Lv. 1–15 · T1–T3" },
                new[] { "planet_oceania", "03. Vael-Mora / Oceania", "Lv. 12–24 · T1–T3" },
                new[] { "planet_ferrum", "04. Ferrum-IX (Cap. III)", "Lv. 22–34 · T2–T3" },
                new[] { "planet_cristal", "05. Aetherion / Nó-Zero", "Lv. 30–44 · T2–T4" },
                new[] { "planet_vulcan", "06. Pyros IV (Vulcânico)", "Lv. 42–56 · T3–T4" },
                new[] { "planet_duna", "07. Kharak Duna / Miragem", "Lv. 54–68 · T3–T5" },
                new[] { "planet_vyr", "08. Selva de Vyr (Cap. VI)", "Lv. 65–78 · T4–T5" },
                new[] { "planet_fenda", "09. Fenda dos Destroços", "Lv. 75–88 · T4–T6★" },
                new[] { "planet_eclipse", "10. Santuário do Eclipse", "Lv. 85–96 · T5–T6★" },
                new[] { "planet_anu_core", "11. Coração de ANU", "Lv. 92–105 · T5–T6★" }
            };

            foreach (var p in planets)
            {
                string pid = p[0];
                string pname = p[1];
                string pmeta = p[2];

                var rowBtn = new Button(() =>
                {
                    _selectedStarMapPlanetId = pid;
                    RefreshStarMapPlanetPreview();
                });
                rowBtn.AddToClassList("pd-card");
                rowBtn.style.flexDirection = FlexDirection.Column;
                rowBtn.style.alignItems = Align.FlexStart;
                rowBtn.style.marginBottom = 6;
                rowBtn.style.paddingTop = 8;
                rowBtn.style.paddingBottom = 8;

                var titleLbl = new Label(pname);
                titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                titleLbl.style.fontSize = 13;
                titleLbl.style.color = new Color(0.95f, 0.90f, 0.65f);
                var subLbl = new Label(pmeta);
                subLbl.style.fontSize = 11;
                subLbl.style.color = new Color(0.55f, 0.85f, 1.00f);

                rowBtn.Add(titleLbl);
                rowBtn.Add(subLbl);
                leftList.Add(rowBtn);
            }

            // COLUNA DIREITA: Prévia Completa Antes de Viajar (Monstros + Drops Separados por Tier)
            _starMapPreviewContainer = new ScrollView(ScrollViewMode.Vertical);
            _starMapPreviewContainer.style.flexGrow = 1;
            _starMapPreviewContainer.AddToClassList("pd-card");
            _starMapPreviewContainer.style.paddingLeft = 14;
            _starMapPreviewContainer.style.paddingRight = 14;
            _starMapPreviewContainer.style.paddingTop = 12;
            _starMapPreviewContainer.style.paddingBottom = 12;

            splitRow.Add(leftList);
            splitRow.Add(_starMapPreviewContainer);
            body.Add(splitRow);

            RefreshStarMapPlanetPreview();
            _ui.RegisterPanel(ExclusivePanelId.StarMapTrade, overlay);
        }

        private void AddStarMapSubTab(VisualElement bar, string title, int tabIndex)
        {
            var b = new Button(() =>
            {
                _starMapSubTab = tabIndex;
                RefreshStarMapPlanetPreview();
            }) { text = title };
            b.AddToClassList("pd-tab-btn");
            bar.Add(b);
        }

        public void RefreshStarMapPlanetPreview()
        {
            if (_starMapPreviewContainer == null) return;
            _starMapPreviewContainer.Clear();

            if (_starMapSubTab == 1)
            {
                RenderTradeRoutesAndMarketView();
                return;
            }
            if (_starMapSubTab == 2)
            {
                RenderContractsAndDiplomacyView();
                return;
            }

            var summary = MonsterBestiaryCodex.GetPlanetSummary(_selectedStarMapPlanetId);
            if (summary == null)
            {
                _starMapPreviewContainer.Add(new Label("Selecione um planeta para visualizar monstros e drops."));
                return;
            }

            // Cabeçalho do Planeta
            var headerRow = new VisualElement();
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.marginBottom = 10;

            var titleCol = new VisualElement();
            var planetTitle = new Label($"{summary.PlanetName.ToUpperInvariant()}  ·  Lv. {summary.MinLevel}–{summary.MaxLevel}");
            planetTitle.AddToClassList("pd-title");
            planetTitle.style.fontSize = 20;

            var tierLabels = new List<string>();
            for (int i = 0; i < summary.PresentMonsterTiers.Count; i++)
                tierLabels.Add(MonsterBestiaryCodex.GetMonsterTierLabel(summary.PresentMonsterTiers[i]));
            var planetSub = new Label($"Bioma: {summary.Biome}  ·  Tiers de Monstros: {string.Join(" · ", tierLabels)}");
            planetSub.AddToClassList("pd-subtitle");
            titleCol.Add(planetTitle);
            titleCol.Add(planetSub);

            var travelBtn = new Button(() =>
            {
                _starMapStatusLabel.text = $"Rota orbital marcada para {summary.PlanetName} — decolando no Modo Nave (Voo Espacial)!";
                OnTravelPlanetRequested?.Invoke(summary.PlanetId);
            }) { text = "VOO ESPACIAL — DECOLAR NA NAVE ▸" };
            travelBtn.AddToClassList("pd-btn-gold");
            _ui.ApplyArtIfPresent(travelBtn, "btn_primary_9slice");

            headerRow.Add(titleCol);
            headerRow.Add(travelBtn);
            _starMapPreviewContainer.Add(headerRow);

            // Seção 1: Monstros Presentes no Planeta (Silhueta ? se não matou 1x, 2D real se descoberto!)
            var monHeader = new Label("CRIATURAS DO PLANETA (DESCOBERTAS APÓS ABATER 1×)");
            monHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            monHeader.style.fontSize = 12;
            monHeader.style.color = new Color(0.45f, 0.88f, 1f);
            monHeader.style.marginBottom = 6;
            _starMapPreviewContainer.Add(monHeader);

            var monRow = new VisualElement();
            monRow.style.flexDirection = FlexDirection.Row;
            monRow.style.flexWrap = Wrap.Wrap;
            monRow.style.marginBottom = 12;

            foreach (var m in summary.Monsters)
            {
                bool discovered = _bestiaryState != null && _bestiaryState.IsDiscovered(m.SpeciesId);
                var mCard = new VisualElement();
                mCard.style.width = 172;
                mCard.style.marginRight = 8;
                mCard.style.marginBottom = 6;
                mCard.style.paddingLeft = 8;
                mCard.style.paddingRight = 8;
                mCard.style.paddingTop = 6;
                mCard.style.paddingBottom = 6;
                mCard.style.borderTopLeftRadius = 6;
                mCard.style.borderTopRightRadius = 6;
                mCard.style.borderBottomLeftRadius = 6;
                mCard.style.borderBottomRightRadius = 6;
                Color tierCol = discovered
                    ? SplitCharacterModalPanel.GetTierHighlightColor(m.AsEquipmentTier)
                    : new Color(0.32f, 0.38f, 0.48f, 0.75f);
                mCard.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.90f);
                mCard.style.borderTopWidth = 1.5f; mCard.style.borderBottomWidth = 1.5f;
                mCard.style.borderLeftWidth = 1.5f; mCard.style.borderRightWidth = 1.5f;
                mCard.style.borderTopColor = tierCol; mCard.style.borderBottomColor = tierCol;
                mCard.style.borderLeftColor = tierCol; mCard.style.borderRightColor = tierCol;

                var thumbWrap = BestiaryCodexPanel.BuildMonsterPortraitElement(m, discovered, 56);
                thumbWrap.style.alignSelf = Align.Center;
                thumbWrap.style.marginBottom = 4;
                mCard.Add(thumbWrap);

                var mName = new Label(discovered ? m.Name : "???");
                mName.style.fontSize = 11;
                mName.style.unityFontStyleAndWeight = FontStyle.Bold;
                mName.style.color = discovered ? Color.white : new Color(0.55f, 0.62f, 0.72f);
                mName.style.unityTextAlign = TextAnchor.MiddleCenter;
                mName.style.whiteSpace = WhiteSpace.Normal;
                mCard.Add(mName);

                var mMeta = new Label(discovered ? $"{m.LevelRangeLabel} · {MonsterBestiaryCodex.GetMonsterTierLabel(m.Tier)}" : "??? · Não descoberto");
                mMeta.style.fontSize = 9;
                mMeta.style.color = tierCol;
                mMeta.style.unityTextAlign = TextAnchor.MiddleCenter;
                mCard.Add(mMeta);

                monRow.Add(mCard);
            }
            _starMapPreviewContainer.Add(monRow);

            // Seção 2: Possíveis Drops Gerais do Planeta Separados por Tier (Efeito Bonito por Tier!)
            var dropsHeader = new Label("POSSÍVEIS DROPS GERAIS DO PLANETA (SEPARADOS POR TIER)");
            dropsHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            dropsHeader.style.fontSize = 12;
            dropsHeader.style.color = new Color(1.00f, 0.85f, 0.38f);
            dropsHeader.style.marginBottom = 6;
            _starMapPreviewContainer.Add(dropsHeader);

            foreach (EquipmentRarityTier tier in Enum.GetValues(typeof(EquipmentRarityTier)))
            {
                if (!summary.GeneralDropsByTier.TryGetValue(tier, out var itemIds) || itemIds == null || itemIds.Count == 0)
                    continue;

                Color accent = SplitCharacterModalPanel.GetTierHighlightColor(tier);
                var tierPanel = new VisualElement();
                tierPanel.style.marginBottom = 8;
                tierPanel.style.paddingLeft = 10;
                tierPanel.style.paddingRight = 10;
                tierPanel.style.paddingTop = 6;
                tierPanel.style.paddingBottom = 8;
                tierPanel.style.borderTopLeftRadius = 8;
                tierPanel.style.borderTopRightRadius = 8;
                tierPanel.style.borderBottomLeftRadius = 8;
                tierPanel.style.borderBottomRightRadius = 8;
                tierPanel.style.backgroundColor = new Color(accent.r * 0.16f, accent.g * 0.16f, accent.b * 0.16f, 0.88f);
                tierPanel.style.borderLeftWidth = 4f;
                tierPanel.style.borderTopWidth = 1.5f;
                tierPanel.style.borderRightWidth = 1.5f;
                tierPanel.style.borderBottomWidth = 1.5f;
                tierPanel.style.borderLeftColor = accent;
                tierPanel.style.borderTopColor = accent;
                tierPanel.style.borderRightColor = accent;
                tierPanel.style.borderBottomColor = accent;

                var tierBadge = new Label(MonsterBestiaryCodex.GetRarityTierLabel(tier));
                tierBadge.style.fontSize = 11;
                tierBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                tierBadge.style.color = accent;
                tierBadge.style.marginBottom = 5;
                tierPanel.Add(tierBadge);

                var itemsWrap = new VisualElement();
                itemsWrap.style.flexDirection = FlexDirection.Row;
                itemsWrap.style.flexWrap = Wrap.Wrap;

                foreach (string itemId in itemIds)
                {
                    var def = ItemCatalog.Get(itemId);
                    var chip = new VisualElement();
                    chip.style.flexDirection = FlexDirection.Row;
                    chip.style.alignItems = Align.Center;
                    chip.style.marginRight = 6;
                    chip.style.marginBottom = 5;
                    chip.style.paddingLeft = 4;
                    chip.style.paddingRight = 8;
                    chip.style.paddingTop = 3;
                    chip.style.paddingBottom = 3;
                    chip.style.borderTopLeftRadius = 5;
                    chip.style.borderTopRightRadius = 5;
                    chip.style.borderBottomLeftRadius = 5;
                    chip.style.borderBottomRightRadius = 5;
                    chip.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.92f);
                    chip.style.borderTopWidth = 1f; chip.style.borderBottomWidth = 1f;
                    chip.style.borderLeftWidth = 1f; chip.style.borderRightWidth = 1f;
                    chip.style.borderTopColor = accent; chip.style.borderBottomColor = accent;
                    chip.style.borderLeftColor = accent; chip.style.borderRightColor = accent;

                    Texture2D iconTex = SplitCharacterModalPanel.ResolveItemIconTexture(itemId);
                    if (iconTex != null)
                    {
                        var ic = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit };
                        ic.style.width = 22;
                        ic.style.height = 22;
                        ic.style.marginRight = 5;
                        chip.Add(ic);
                    }

                    var lbl = new Label(def != null ? def.Name : itemId);
                    lbl.style.fontSize = 11;
                    lbl.style.color = Color.white;
                    chip.Add(lbl);
                    itemsWrap.Add(chip);
                }

                tierPanel.Add(itemsWrap);
                _starMapPreviewContainer.Add(tierPanel);
            }

            // Seção 3: Baús do Tesouro do Planeta — Prêmio Lendário (0,1%) + Faixas Oficiais!
            var chestTable = TreasureChestCatalog.GetTableForPlanet(summary.PlanetId);
            if (chestTable != null && chestTable.LegendaryJackpotItems.Count > 0)
            {
                Color goldJackpot = new Color(1.00f, 0.88f, 0.36f, 1.00f);
                var chestPanel = new VisualElement();
                chestPanel.style.marginTop = 4;
                chestPanel.style.marginBottom = 8;
                chestPanel.style.paddingLeft = 10; chestPanel.style.paddingRight = 10;
                chestPanel.style.paddingTop = 8; chestPanel.style.paddingBottom = 8;
                chestPanel.style.borderTopLeftRadius = 8; chestPanel.style.borderTopRightRadius = 8;
                chestPanel.style.borderBottomLeftRadius = 8; chestPanel.style.borderBottomRightRadius = 8;
                chestPanel.style.backgroundColor = new Color(0.24f, 0.16f, 0.04f, 0.92f);
                chestPanel.style.borderLeftWidth = 4f; chestPanel.style.borderLeftColor = goldJackpot;
                chestPanel.style.borderTopWidth = 1.5f; chestPanel.style.borderTopColor = goldJackpot;
                chestPanel.style.borderRightWidth = 1.5f; chestPanel.style.borderRightColor = goldJackpot;
                chestPanel.style.borderBottomWidth = 1.5f; chestPanel.style.borderBottomColor = goldJackpot;

                var chestTitle = new Label("★ BAÚS DO TESOURO — PRÊMIO LENDÁRIO DA TELA (0,1% · ACIMA DA TIER DO MAPA!)");
                chestTitle.style.fontSize = 11;
                chestTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                chestTitle.style.color = goldJackpot;
                chestTitle.style.marginBottom = 3;
                chestPanel.Add(chestTitle);

                var oddsLbl = new Label("Chances ao abrir Baú (Tecla E):  0,1% Prêmio Lendário  ·  1% Épico  ·  5% Raro  ·  25% Normal  ·  68,9% Loot Comum");
                oddsLbl.style.fontSize = 10;
                oddsLbl.style.color = new Color(0.95f, 0.90f, 0.72f);
                oddsLbl.style.marginBottom = 6;
                chestPanel.Add(oddsLbl);

                var jpWrap = new VisualElement();
                jpWrap.style.flexDirection = FlexDirection.Row;
                jpWrap.style.flexWrap = Wrap.Wrap;
                foreach (string jpId in chestTable.LegendaryJackpotItems)
                {
                    var jpDef = ItemCatalog.Get(jpId);
                    var chip = new VisualElement();
                    chip.style.flexDirection = FlexDirection.Row;
                    chip.style.alignItems = Align.Center;
                    chip.style.marginRight = 6; chip.style.marginBottom = 5;
                    chip.style.paddingLeft = 4; chip.style.paddingRight = 8;
                    chip.style.paddingTop = 3; chip.style.paddingBottom = 3;
                    chip.style.borderTopLeftRadius = 5; chip.style.borderTopRightRadius = 5;
                    chip.style.borderBottomLeftRadius = 5; chip.style.borderBottomRightRadius = 5;
                    chip.style.backgroundColor = new Color(0.08f, 0.06f, 0.02f, 0.94f);
                    chip.style.borderTopWidth = 1.5f; chip.style.borderBottomWidth = 1.5f;
                    chip.style.borderLeftWidth = 1.5f; chip.style.borderRightWidth = 1.5f;
                    chip.style.borderTopColor = goldJackpot; chip.style.borderBottomColor = goldJackpot;
                    chip.style.borderLeftColor = goldJackpot; chip.style.borderRightColor = goldJackpot;

                    Texture2D icTex = SplitCharacterModalPanel.ResolveItemIconTexture(jpId);
                    if (icTex != null)
                    {
                        var ic = new Image { image = icTex, scaleMode = ScaleMode.ScaleToFit };
                        ic.style.width = 22; ic.style.height = 22; ic.style.marginRight = 5;
                        chip.Add(ic);
                    }
                    var lbl = new Label($"★ {(jpDef != null ? jpDef.Name : jpId)}");
                    lbl.style.fontSize = 11;
                    lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    lbl.style.color = goldJackpot;
                    chip.Add(lbl);
                    jpWrap.Add(chip);
                }
                chestPanel.Add(jpWrap);
                _starMapPreviewContainer.Add(chestPanel);
            }
        }

        private void RenderTradeRoutesAndMarketView()
        {
            var galaxy = _session?.Galaxy ?? new StarGalaxySystem(7742);
            var trade = _session?.Trade ?? new TradeDiplomacyEngine();
            var selectedPlanet = galaxy.GetPlanet(_selectedStarMapPlanetId) ?? galaxy.GetCurrentPlanet();
            var currentPlanet = galaxy.GetCurrentPlanet();

            var hdr = new Label($"ROTAS COMERCIAIS & MERCADO — {selectedPlanet.Name.ToUpperInvariant()}");
            hdr.AddToClassList("pd-title");
            hdr.style.fontSize = 18;
            hdr.style.marginBottom = 4;
            _starMapPreviewContainer.Add(hdr);

            string facName = TradeDiplomacyEngine.GetFactionDisplayName(selectedPlanet.ControllingFaction);
            int rep = trade.GetReputation(selectedPlanet.ControllingFaction);
            string tierLbl = TradeDiplomacyEngine.GetDiplomaticTierLabel(trade.GetDiplomaticTier(selectedPlanet.ControllingFaction));
            string sovStr = _session != null ? $"{_session.Inventory.Gold:N0} SOB" : "Modo Prévia";
            var sub = new Label($"Facção: {facName} (Rep {rep} · {tierLbl})  |  Saldo: {sovStr}  |  Recompra Itens Comuns: 25%");
            sub.AddToClassList("pd-subtitle");
            sub.style.marginBottom = 10;
            _starMapPreviewContainer.Add(sub);

            // 1. Melhores Rotas Lucrativas envolvendo este planeta (11 Planetas!)
            var routesHdr = new Label("MELHORES ROTAS INTERPLANETÁRIAS DESTE PLANETA (LUCRO EM SOB)");
            routesHdr.style.unityFontStyleAndWeight = FontStyle.Bold;
            routesHdr.style.fontSize = 12;
            routesHdr.style.color = new Color(1.0f, 0.85f, 0.36f);
            routesHdr.style.marginBottom = 6;
            _starMapPreviewContainer.Add(routesHdr);

            var routes = trade.GetBestTradeRoutes(galaxy, selectedPlanet.PlanetId, 8);
            if (routes.Count == 0)
            {
                _starMapPreviewContainer.Add(new Label("Nenhuma rota direta de excedente → alta demanda encontrada para este planeta."));
            }
            else
            {
                foreach (var r in routes)
                {
                    var card = new VisualElement();
                    card.AddToClassList("pd-attr-row");
                    card.style.marginBottom = 5;

                    var info = new Label(
                        $"✦ {r.ItemName}:  {r.OriginPlanetName} ({r.BuyPriceSovereigns:N0} SOB)  →  {r.DestinationPlanetName} ({r.SellPriceSovereigns:N0} SOB)\n" +
                        $"   Lucro: +{r.NetProfitPerUnit:N0} SOB/un (+{r.RoiPercent:0}%)  ·  Distância: {r.DistanceLightYears:0.0} ly  ·  Dobra T{r.DestinationWarpTier}");
                    info.style.fontSize = 11;
                    info.style.color = new Color(0.92f, 0.96f, 1.0f);
                    info.style.whiteSpace = WhiteSpace.Normal;
                    card.Add(info);

                    if (_session != null && currentPlanet != null && currentPlanet.PlanetId == r.OriginPlanetId)
                    {
                        string buyItemId = r.ItemId;
                        var buyBtn = new Button(() =>
                        {
                            bool ok = trade.BuyFromPlanet(buyItemId, 1, currentPlanet, _session.Inventory, _session.Events.IsNomadMerchantActive, out string msg);
                            if (ok)
                            {
                                PlanetDiscover.Presentation.Audio.GameAudioManager.PlaySfxGlobal(PlanetDiscover.Presentation.Audio.GameSfxKind.UiSovereignsCoin, 0.75f);
                                _session.NotifyTradeCompleted(1);
                            }
                            else
                            {
                                Debug.LogWarning($"[GalacticAndOnlinePanels] BuyFromPlanet failed: {msg}");
                            }
                            _session.Log(msg);
                            _starMapStatusLabel.text = msg;
                            RefreshStarMapPlanetPreview();
                        }) { text = $"COMPRAR ({r.BuyPriceSovereigns:N0} SOB)" };
                        buyBtn.AddToClassList("pd-btn-primary");
                        card.Add(buyBtn);
                    }
                    _starMapPreviewContainer.Add(card);
                }
            }

            // 2. Comércio Local no Planeta Atual (Vender cargas da bolsa!)
            if (_session?.Inventory != null && currentPlanet != null)
            {
                var localHdr = new Label($"MERCADO LOCAL ATUAL: {currentPlanet.Name.ToUpperInvariant()} — VENDER CARGAS DA BOLSA");
                localHdr.style.unityFontStyleAndWeight = FontStyle.Bold;
                localHdr.style.fontSize = 12;
                localHdr.style.color = new Color(0.42f, 0.90f, 1.0f);
                localHdr.style.marginTop = 10;
                localHdr.style.marginBottom = 6;
                _starMapPreviewContainer.Add(localHdr);

                int shown = 0;
                _session.Inventory.EnsureGridSynchronized();
                foreach (var st in _session.Inventory.Stacks)
                {
                    if (st == null || st.Quantity <= 0) continue;
                    var def = ItemCatalog.Get(st.ItemId);
                    if (def == null || !def.CanSell) continue; // históricos/Pets fora da lista de venda
                    int sellPrice = trade.GetSellPrice(st.ItemId, st.Quality, currentPlanet);
                    bool highDem = currentPlanet.HighDemandItemIds.Contains(st.ItemId);
                    string sid = st.ItemId;
                    var qual = st.Quality;

                    var row = new VisualElement();
                    row.AddToClassList("pd-attr-row");
                    var lbl = new Label($"{def.Name} [{qual}] ×{st.Quantity}{(highDem ? "  ★ ALTA DEMANDA" : "")}");
                    lbl.style.fontSize = 11;
                    lbl.style.color = highDem ? new Color(1f, 0.86f, 0.36f) : Color.white;
                    var sellBtn = new Button(() =>
                    {
                        if (trade.SellToPlanet(sid, qual, 1, currentPlanet, _session.Inventory, out string msg))
                            _session.NotifyTradeCompleted(1);
                        _starMapStatusLabel.text = msg;
                        RefreshStarMapPlanetPreview();
                    }) { text = $"VENDER 1 (+{sellPrice:N0} SOB)" };
                    sellBtn.AddToClassList("pd-btn-secondary");
                    row.Add(lbl);
                    row.Add(sellBtn);
                    _starMapPreviewContainer.Add(row);
                    if (++shown >= 6) break;
                }
            }
        }

        private void RenderContractsAndDiplomacyView()
        {
            var galaxy = _session?.Galaxy ?? new StarGalaxySystem(7742);
            var trade = _session?.Trade ?? new TradeDiplomacyEngine();
            var currentPlanet = galaxy.GetCurrentPlanet();

            var hdr = new Label("CONTRATOS INTERPLANETÁRIOS & DIPLOMACIA DAS 5 FACÇÕES");
            hdr.AddToClassList("pd-title");
            hdr.style.fontSize = 18;
            hdr.style.marginBottom = 8;
            _starMapPreviewContainer.Add(hdr);

            // 1. Quadro de Contratos Ativos
            var cHeaderRow = new VisualElement();
            cHeaderRow.style.flexDirection = FlexDirection.Row;
            cHeaderRow.style.justifyContent = Justify.SpaceBetween;
            cHeaderRow.style.alignItems = Align.Center;
            cHeaderRow.style.marginBottom = 6;

            var cTitle = new Label($"CONTRATOS ATIVOS ({trade.ActiveContracts.FindAll(c => !c.Completed).Count}) · CONCLUÍDOS: {trade.TotalCompletedContracts}");
            cTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            cTitle.style.fontSize = 12;
            cTitle.style.color = new Color(1.0f, 0.85f, 0.36f);
            cHeaderRow.Add(cTitle);

            var refreshBtn = new Button(() =>
            {
                int added = trade.RefreshContractBoard(galaxy, _session?.Rng ?? new System.Random(7742), 5);
                _starMapStatusLabel.text = added > 0 ? $"{added} novo(s) contrato(s) interplanetário(s) disponível(is)!" : "Quadro de contratos já está completo (5 ativos).";
                RefreshStarMapPlanetPreview();
            }) { text = "ATUALIZAR CONTRATOS" };
            refreshBtn.AddToClassList("pd-btn-secondary");
            cHeaderRow.Add(refreshBtn);
            _starMapPreviewContainer.Add(cHeaderRow);

            foreach (var c in trade.ActiveContracts)
            {
                if (c == null || c.Completed) continue;
                var itemDef = ItemCatalog.Get(c.RequiredItemId);
                var destPlanet = galaxy.GetPlanet(c.TargetPlanetId);
                string cid = c.ContractId;

                var row = new VisualElement();
                row.AddToClassList("pd-attr-row");
                string originTxt = !string.IsNullOrEmpty(c.OriginPlanetId)
                    ? $" (Comprar barato em {galaxy.GetPlanet(c.OriginPlanetId)?.Name ?? c.OriginPlanetId})"
                    : "";
                var info = new Label(
                    $"{c.Title}\n" +
                    $"   Carga: {c.RequiredQuantity}x {itemDef?.Name ?? c.RequiredItemId}{originTxt}\n" +
                    $"   Prêmio: +{c.RewardSovereigns:N0} SOB · +{c.RewardCrystalDust} Pó de Estrela · +{c.RewardReputation} Rep ({c.RemainingDays}d)");
                info.style.fontSize = 11;
                info.style.color = Color.white;
                info.style.whiteSpace = WhiteSpace.Normal;
                row.Add(info);

                if (_session != null)
                {
                    bool atDest = currentPlanet != null && currentPlanet.PlanetId == c.TargetPlanetId;
                    var deliverBtn = new Button(() =>
                    {
                        var res = _session.TryCompleteInterplanetaryContract(cid);
                        _starMapStatusLabel.text = res.Message;
                        RefreshStarMapPlanetPreview();
                    }) { text = atDest ? "ENTREGAR CARGA ✓" : $"IR A {(destPlanet?.Name ?? c.TargetPlanetId)}" };
                    deliverBtn.AddToClassList(atDest ? "pd-btn-primary" : "pd-btn-secondary");
                    row.Add(deliverBtn);
                }
                _starMapPreviewContainer.Add(row);
            }

            // 2. Diplomacia das 5 Facções Galácticas + Pactos Comerciais
            var dTitle = new Label("DIPLOMACIA GALÁCTICA & PACTOS COMERCIAIS (5 FACÇÕES)");
            dTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            dTitle.style.fontSize = 12;
            dTitle.style.color = new Color(0.45f, 0.88f, 1.0f);
            dTitle.style.marginTop = 12;
            dTitle.style.marginBottom = 6;
            _starMapPreviewContainer.Add(dTitle);

            foreach (FactionId f in Enum.GetValues(typeof(FactionId)))
            {
                var st = trade.GetStanding(f);
                var dipTier = TradeDiplomacyEngine.EvaluateDiplomaticTier(st.Reputation);
                string fName = TradeDiplomacyEngine.GetFactionDisplayName(f);
                string pactTag = st.HasTradePact ? "  ★ PACTO ATIVO (-5% Compra / +15% Contratos)" : "";

                var row = new VisualElement();
                row.AddToClassList("pd-attr-row");

                var lbl = new Label($"{fName}  ·  Rep: {st.Reputation}/100  [{TradeDiplomacyEngine.GetDiplomaticTierLabel(dipTier)}]{pactTag}");
                lbl.style.fontSize = 11;
                lbl.style.color = st.HasTradePact ? new Color(0.48f, 0.96f, 0.68f) : Color.white;
                row.Add(lbl);

                if (_session != null)
                {
                    FactionId fac = f;
                    var btnRow = new VisualElement();
                    btnRow.style.flexDirection = FlexDirection.Row;

                    var giftBtn = new Button(() =>
                    {
                        var r = _session.TryOfferDiplomaticGift(fac, 100);
                        _starMapStatusLabel.text = r.Message;
                        RefreshStarMapPlanetPreview();
                    }) { text = "Presente (100 SOB)" };
                    giftBtn.AddToClassList("pd-btn-secondary");
                    giftBtn.style.marginRight = 6;
                    btnRow.Add(giftBtn);

                    if (!st.HasTradePact)
                    {
                        var pactBtn = new Button(() =>
                        {
                            var r = _session.TrySignFactionTradePact(fac);
                            _starMapStatusLabel.text = r.Message;
                            RefreshStarMapPlanetPreview();
                        }) { text = $"Assinar Pacto ({TradeDiplomacyEngine.TradePactSignCostSovereigns} SOB)" };
                        pactBtn.AddToClassList("pd-btn-primary");
                        btnRow.Add(pactBtn);
                    }
                    row.Add(btnRow);
                }
                _starMapPreviewContainer.Add(row);
            }
        }

        private void BuildStoryDialogueOverlay()
        {
            _dialogueRoot = new VisualElement();
            _dialogueRoot.style.position = Position.Absolute;
            _dialogueRoot.style.left = 0;
            _dialogueRoot.style.right = 0;
            _dialogueRoot.style.bottom = 34;
            _dialogueRoot.style.alignItems = Align.Center;
            _dialogueRoot.pickingMode = PickingMode.Ignore;

            var box = new VisualElement();
            box.style.width = 1140;
            box.style.minHeight = 198;
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.paddingLeft = 36;
            box.style.paddingRight = 36;
            box.style.paddingTop = 24;
            box.style.paddingBottom = 24;
            GlobalCosmicChatTheme.ApplyToUitkBox(
                box,
                styleSheetHost: _dialogueRoot,
                accentPrimary: GlobalCosmicChatTheme.MentorAccentGold,
                accentSecondary: GlobalCosmicChatTheme.HeroAccentCyan,
                compact: false);

            var portrait = CharacterPortraitView.CreateFramedUitk(136, CharacterPortraitView.LoadForCharacter("hero"));
            portrait.style.marginRight = 24;
            GlobalCosmicChatTheme.ApplyToUitkPortrait(portrait, _dialogueRoot);
            _dialoguePortraitElement = portrait;
            box.Add(portrait);

            var textCol = new VisualElement();
            textCol.style.flexGrow = 1;
            textCol.style.minWidth = 0;

            _dialogueSpeakerLabel = new Label("KAEL (CAPITÃO)");
            _dialogueSpeakerLabel.AddToClassList("pd-cosmic-chat-speaker");

            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.AddToClassList("pd-cosmic-chat-divider");

            _dialogueBodyLabel = new Label("O Éter Partido pulsa além da órbita. Preparem os Trusts — vamos avançar!");
            _dialogueBodyLabel.AddToClassList("pd-cosmic-chat-body");
            _dialogueBodyLabel.style.fontSize = 18;
            _dialogueBodyLabel.style.marginTop = 2;
            _dialogueBodyLabel.style.marginBottom = 14;

            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.justifyContent = Justify.SpaceBetween;
            footer.style.alignItems = Align.Center;

            _dialogueVoiceStatusLabel = new Label("Voz ElevenLabs: pronta (VPS)");
            _dialogueVoiceStatusLabel.AddToClassList("pd-cosmic-chat-hint");

            var closeBtn = new Button(() =>
            {
                _voiceService?.Stop();
                if (OnDialogueContinueClicked != null) OnDialogueContinueClicked.Invoke();
                else _ui.CloseAll();
            }) { text = "CONTINUAR ▸" };
            closeBtn.AddToClassList("pd-btn-secondary");

            footer.Add(_dialogueVoiceStatusLabel);
            footer.Add(closeBtn);

            textCol.Add(_dialogueSpeakerLabel);
            textCol.Add(divider);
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
                var tex = CharacterPortraitView.LoadForDialogueSpeaker(characterId, speakerName, fallbackToHero: true);
                CharacterPortraitView.SetUitkPhoto(_dialoguePortraitElement, tex);
            }
            _ui.OpenExclusive(ExclusivePanelId.StoryDialogue);

            var voice = _voiceService ?? VoiceLineService.EnsureGlobal();
            if (voice != null)
            {
                bool heroIsFemale = GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
                string voiceCharacterId = VoiceLineService.ResolveCharacterId(speakerName, characterId, heroIsFemale);
                if (_dialogueVoiceStatusLabel != null) _dialogueVoiceStatusLabel.text = "Sintetizando voz (ElevenLabs)...";
                voice.PlayLine(voiceCharacterId, text, resourceClipKey, (ok, src) =>
                {
                    if (_dialogueVoiceStatusLabel != null)
                        _dialogueVoiceStatusLabel.text = ok ? $"Voz ativa ({src})" : $"Voz indisponível ({src})";
                });
            }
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
