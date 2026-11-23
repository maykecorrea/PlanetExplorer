using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public enum CharacterModalTab
    {
        Inventory = 0,
        Equipment = 1,
        Consumables = 2,
        SkillTree = 3,
        Attributes = 4
    }

    /// <summary>
    /// Modal Dividido Estilo Champions of Norrath (AAA):
    /// - Topo com barra de abas rúnicas (Inventário, Equipamentos, Consumíveis, Habilidades, Level Up/Atributos)
    /// - Lado Esquerdo: Conteúdo dinâmico da aba ativa (Grade 10x8 Tetris, Árvore de Magias com Tooltip escuro, Level Up com distribuição de pontos)
    /// - Lado Direito: Herói 3D real no pedestal holográfico giratório 360° em tempo real (Hero3DInspectionStage).
    /// </summary>
    public sealed class SplitCharacterModalPanel : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private Hero3DInspectionStage _heroStage;
        private CombatFloatingFeedbackController _feedback;
        private VoiceLineService _voiceService;
        private CombatUnitState _unit;
        private InventorySystem _inventory;

        private VisualElement _overlay;
        private VisualElement _leftContentContainer;
        private VisualElement _rightHeroContainer;
        private Image _hero3DImage;
        private CharacterModalTab _activeTab = CharacterModalTab.Attributes;
        private CoreAttributeType _selectedAttribute = CoreAttributeType.Strength;
        private string _selectedSkillId = "";

        private readonly Dictionary<CharacterModalTab, Button> _tabButtons = new Dictionary<CharacterModalTab, Button>();

        public CharacterModalTab ActiveTab => _activeTab;
        public bool IsOpen => _overlay != null && _overlay.style.display == DisplayStyle.Flex;
        public CombatUnitState CurrentUnit => _unit;

        public void Initialize(
            UIThemeAndPanelManager uiManager,
            Hero3DInspectionStage heroStage = null,
            CombatFloatingFeedbackController feedback = null,
            VoiceLineService voiceService = null,
            CombatUnitState starterUnit = null,
            InventorySystem inventory = null)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();
            _heroStage = heroStage;
            _feedback = feedback;
            _voiceService = voiceService;
            _unit = starterUnit ?? CreateDefaultHeroUnit();
            _inventory = inventory ?? new InventorySystem();

            BuildModalUI();
        }

        public void SetUnit(CombatUnitState unit)
        {
            _unit = unit ?? _unit;
            RefreshActiveTabContent();
        }

        public void SetInventory(InventorySystem inv)
        {
            _inventory = inv ?? _inventory;
            RefreshActiveTabContent();
        }

        public void Open(CharacterModalTab tab = CharacterModalTab.Attributes)
        {
            _activeTab = tab;
            _ui.OpenExclusive(ExclusivePanelId.SplitCharacterModal);
            RefreshActiveTabContent();
            if (_heroStage != null)
                _heroStage.RenderSingleFrame();
        }

        public void Close()
        {
            _ui.CloseAll();
        }

        public void Toggle(CharacterModalTab tab = CharacterModalTab.Attributes)
        {
            if (IsOpen && _activeTab == tab)
                Close();
            else
                Open(tab);
        }

        // ---- Helpers para style shorthand (Unity 6 IStyle não tem shorthand) ----
        private static void SetPadding(IStyle s, float v)
        {
            s.paddingTop = v; s.paddingBottom = v; s.paddingLeft = v; s.paddingRight = v;
        }

        private static void SetBorderWidth(IStyle s, float v)
        {
            s.borderTopWidth = v; s.borderBottomWidth = v; s.borderLeftWidth = v; s.borderRightWidth = v;
        }

        private static void SetBorderColor(IStyle s, Color c)
        {
            s.borderTopColor = c; s.borderBottomColor = c; s.borderLeftColor = c; s.borderRightColor = c;
        }

        private static void SetBorderRadius(IStyle s, float v)
        {
            s.borderTopLeftRadius = v; s.borderTopRightRadius = v;
            s.borderBottomLeftRadius = v; s.borderBottomRightRadius = v;
        }

        private void BuildModalUI()
        {
            _overlay = new VisualElement();
            _overlay.AddToClassList("pd-overlay");

            var panel = new VisualElement();
            panel.AddToClassList("pd-panel");
            panel.style.width = 1180;
            panel.style.height = 720;
            _ui.ApplyArtIfPresent(panel, "bg_panel_clean_dark");

            // Header
            var header = new VisualElement();
            header.AddToClassList("pd-panel-header");

            var title = new Label("FICHA DO PERSONAGEM — PLANET DISCOVER");
            title.AddToClassList("pd-title");

            var closeBtn = new Button(() => Close()) { text = "FECHAR (ESC)" };
            closeBtn.AddToClassList("pd-btn-secondary");

            header.Add(title);
            header.Add(closeBtn);
            panel.Add(header);

            // Barra de Abas de Topo (Ícones Desenhados Cósmicos + Rótulo — Requisito 11)
            var tabsBar = new VisualElement();
            tabsBar.AddToClassList("pd-tabs-bar");

            CreateTabButton(tabsBar, CharacterModalTab.Inventory, "INVENTÁRIO (10×8)", "Textures/UI/Tabs/tab_inventory");
            CreateTabButton(tabsBar, CharacterModalTab.Equipment, "EQUIPAMENTOS", "Textures/UI/Tabs/tab_equipment");
            CreateTabButton(tabsBar, CharacterModalTab.Consumables, "CONSUMÍVEIS", "Textures/UI/Tabs/tab_consumables");
            CreateTabButton(tabsBar, CharacterModalTab.SkillTree, "MAGIAS & HABILIDADES", "Textures/UI/Tabs/tab_skilltree");
            CreateTabButton(tabsBar, CharacterModalTab.Attributes, "LEVEL UP & ATRIBUTOS", "Textures/UI/Tabs/tab_attributes");

            panel.Add(tabsBar);

            // Container Split
            var split = new VisualElement();
            split.AddToClassList("pd-split-container");

            _leftContentContainer = new VisualElement();
            _leftContentContainer.AddToClassList("pd-split-left");

            _rightHeroContainer = new VisualElement();
            _rightHeroContainer.AddToClassList("pd-split-right");
            BuildRightHeroColumn(_rightHeroContainer);

            split.Add(_leftContentContainer);
            split.Add(_rightHeroContainer);
            panel.Add(split);

            _overlay.Add(panel);
            _ui.RegisterPanel(ExclusivePanelId.SplitCharacterModal, _overlay);

            SelectTab(_activeTab);
        }

        private void CreateTabButton(VisualElement bar, CharacterModalTab tab, string label, string iconResourcePath)
        {
            var btn = new Button(() => SelectTab(tab)) { text = "" };
            btn.AddToClassList("pd-tab-btn");
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.justifyContent = Justify.Center;

            var iconTex = Resources.Load<Texture2D>(iconResourcePath);
            if (iconTex != null)
            {
                var iconEl = new VisualElement();
                iconEl.style.width = 26;
                iconEl.style.height = 26;
                iconEl.style.marginRight = 6;
                iconEl.style.flexShrink = 0;
                iconEl.style.backgroundImage = new StyleBackground(iconTex);
                btn.Add(iconEl);
            }

            var lbl = new Label(label);
            lbl.style.fontSize = 11;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = new Color(0.92f, 0.96f, 1f);
            btn.Add(lbl);

            bar.Add(btn);
            _tabButtons[tab] = btn;
        }

        public void SelectTab(CharacterModalTab tab)
        {
            _activeTab = tab;
            foreach (var kvp in _tabButtons)
            {
                if (kvp.Key == tab)
                    kvp.Value.AddToClassList("pd-tab-btn-active");
                else
                    kvp.Value.RemoveFromClassList("pd-tab-btn-active");
            }
            RefreshActiveTabContent();
        }

        private void RefreshActiveTabContent()
        {
            if (_leftContentContainer == null) return;
            _leftContentContainer.Clear();

            switch (_activeTab)
            {
                case CharacterModalTab.Inventory:
                    BuildInventoryView(_leftContentContainer);
                    break;
                case CharacterModalTab.Equipment:
                    BuildEquipmentView(_leftContentContainer);
                    break;
                case CharacterModalTab.Consumables:
                    BuildConsumablesView(_leftContentContainer);
                    break;
                case CharacterModalTab.SkillTree:
                    BuildSkillTreeView(_leftContentContainer);
                    break;
                case CharacterModalTab.Attributes:
                default:
                    BuildAttributesView(_leftContentContainer);
                    break;
            }
        }

        // =========================================================================
        // 1. ABA DE ATRIBUTOS & LEVEL UP (Prints 1 e 14)
        // =========================================================================
        private void BuildAttributesView(VisualElement root)
        {
            var titleBox = new VisualElement();
            titleBox.style.marginBottom = 10;

            var lvlTitle = new Label("Level Up!");
            lvlTitle.AddToClassList("pd-title");
            lvlTitle.style.fontSize = 24;
            lvlTitle.style.color = new Color(0.98f, 0.85f, 0.36f);

            var subDesc = new Label("Distribua seus pontos ganhos para aprimorar as capacidades vitais do seu herói.");
            subDesc.AddToClassList("pd-subtitle");
            subDesc.style.marginBottom = 8;

            int unspent = _unit != null ? _unit.UnspentAttributePoints : 0;
            var pointsLabel = new Label($"{unspent} Point Remaining");
            pointsLabel.AddToClassList("pd-status-pill");
            pointsLabel.style.fontSize = 15;
            pointsLabel.style.color = unspent > 0 ? new Color(1.0f, 0.9f, 0.4f) : new Color(0.7f, 0.8f, 0.9f);
            pointsLabel.style.marginBottom = 12;

            titleBox.Add(lvlTitle);
            titleBox.Add(subDesc);
            titleBox.Add(pointsLabel);
            root.Add(titleBox);

            var attrList = new VisualElement();
            attrList.style.marginBottom = 12;

            BuildAttributeRow(attrList, CoreAttributeType.Strength, "Strength", _unit != null ? _unit.Strength : 10);
            BuildAttributeRow(attrList, CoreAttributeType.Intelligence, "Intelligence", _unit != null ? _unit.Intelligence : 10);
            BuildAttributeRow(attrList, CoreAttributeType.Dexterity, "Dexterity", _unit != null ? _unit.Dexterity : 10);
            BuildAttributeRow(attrList, CoreAttributeType.Stamina, "Stamina", _unit != null ? _unit.Stamina : 10);

            root.Add(attrList);

            // Tooltip explicativo do atributo selecionado (Print 1)
            var explainCard = new VisualElement();
            explainCard.AddToClassList("pd-dark-tooltip");

            string explanation = GetAttributeExplanation(_selectedAttribute);
            var explainText = new Label(explanation);
            explainText.style.color = new Color(0.96f, 0.88f, 0.55f);
            explainText.style.fontSize = 13;
            explainText.style.whiteSpace = WhiteSpace.Normal;
            explainCard.Add(explainText);

            root.Add(explainCard);

            // Status derivados
            var statsGrid = new VisualElement();
            statsGrid.style.flexDirection = FlexDirection.Row;
            statsGrid.style.flexWrap = Wrap.Wrap;
            statsGrid.style.marginTop = 12;

            AddStatPill(statsGrid, $"Max HP: {(_unit != null ? _unit.MaxHp : 100)}");
            AddStatPill(statsGrid, $"Max MP: {(_unit != null ? _unit.MaxMp : 50)}");
            AddStatPill(statsGrid, $"Dano Físico: {(_unit != null ? _unit.EffectiveAtk : 20)}");
            AddStatPill(statsGrid, $"Dano Mágico: {(_unit != null ? _unit.EffectiveMag : 15)}");
            AddStatPill(statsGrid, $"Defesa: {(_unit != null ? _unit.EffectiveDef : 10)}");
            AddStatPill(statsGrid, $"Velocidade: {(_unit != null ? _unit.EffectiveSpeed : 12)}");
            AddStatPill(statsGrid, $"Crítico: {(_unit != null ? (_unit.BonusCritChance * 100f).ToString("F1") : "5.0")}%");

            var resGrid = new VisualElement();
            resGrid.style.flexDirection = FlexDirection.Row;
            resGrid.style.marginTop = 8;
            var r = _unit != null ? _unit.Resistances : new ElementalResistanceProfile();
            AddStatPill(resGrid, $"Fogo: {r.Fire}%");
            AddStatPill(resGrid, $"Gelo: {r.Ice}%");
            AddStatPill(resGrid, $"Veneno: {r.Poison}%");
            AddStatPill(resGrid, $"Raio: {r.Lightning}%");
            AddStatPill(resGrid, $"Cósmico: {r.Cosmic}%");

            root.Add(statsGrid);
            root.Add(resGrid);
        }

        private void BuildAttributeRow(VisualElement parent, CoreAttributeType attr, string name, int value)
        {
            var row = new VisualElement();
            row.AddToClassList("pd-attr-row");
            if (_selectedAttribute == attr)
                row.AddToClassList("pd-attr-row-selected");

            row.RegisterCallback<ClickEvent>(evt =>
            {
                _selectedAttribute = attr;
                RefreshActiveTabContent();
            });

            var leftCol = new VisualElement();
            leftCol.style.flexDirection = FlexDirection.Row;
            leftCol.style.alignItems = Align.Center;

            if (_selectedAttribute == attr)
            {
                var arrowTex = Resources.Load<Texture2D>("Textures/UI/panels/icon_cursor_arrow");
                if (arrowTex != null)
                {
                    var arrowEl = new VisualElement();
                    arrowEl.style.width = 24;
                    arrowEl.style.height = 24;
                    arrowEl.style.marginRight = 8;
                    arrowEl.style.flexShrink = 0;
                    arrowEl.style.backgroundImage = new StyleBackground(arrowTex);
                    leftCol.Add(arrowEl);
                }
            }

            var nameLbl = new Label(name);
            nameLbl.AddToClassList("pd-attr-name");
            nameLbl.style.marginRight = 16;

            var valLbl = new Label(value.ToString());
            valLbl.AddToClassList("pd-attr-val");

            leftCol.Add(nameLbl);
            leftCol.Add(valLbl);

            var plusBtn = new Button(() =>
            {
                if (_unit == null) return;
                if (ExperienceSystem.SpendAttributePoint(_unit, attr, out string reason))
                {
                    _feedback?.ShowToast($"Ponto investido em {name}!", CombatFeedbackStyle.AchievementToast, 1.5f);
                    RefreshActiveTabContent();
                }
                else
                {
                    _feedback?.ShowToast(reason, CombatFeedbackStyle.NormalDamage, 1.5f);
                }
            }) { text = "+ 1" };
            plusBtn.AddToClassList("pd-btn-primary");
            plusBtn.style.paddingLeft = 12;
            plusBtn.style.paddingRight = 12;
            plusBtn.SetEnabled(_unit != null && _unit.UnspentAttributePoints > 0);

            row.Add(leftCol);
            row.Add(plusBtn);
            parent.Add(row);
        }

        private static string GetAttributeExplanation(CoreAttributeType attr)
        {
            switch (attr)
            {
                case CoreAttributeType.Strength:
                    return "Strength increases melee damage and carrying capacity.\n(Força aumenta o dano físico corpo-a-corpo e o limite de peso transportável no inventário).";
                case CoreAttributeType.Intelligence:
                    return "Intelligence increases magic damage and maximum mana.\n(Inteligência aumenta a potência de magias elementais e a reserva de MP máxima).";
                case CoreAttributeType.Dexterity:
                    return "Dexterity increases attack speed, critical chance and evasion.\n(Destreza melhora a cadência de ataque, chance de golpe crítico e esquiva física).";
                case CoreAttributeType.Stamina:
                    return "Stamina increases maximum health and physical defense.\n(Vitalidade eleva a barra de vida máxima e a resistência a dano físico).";
                default:
                    return "";
            }
        }

        // =========================================================================
        // 2. ABA DE HABILIDADES & MAGIAS COM TOOLTIP ESCURO (Print 2)
        // =========================================================================
        private void BuildSkillTreeView(VisualElement root)
        {
            var headerRow = new VisualElement();
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.marginBottom = 10;

            int jp = _unit != null ? _unit.JobPoints : 0;
            var titleLbl = new Label("ÁRVORE DE MAGIAS & HABILIDADES");
            titleLbl.AddToClassList("pd-title");

            var jpPill = new Label($"{jp} Job Points Disponíveis");
            jpPill.AddToClassList("pd-status-pill");

            headerRow.Add(titleLbl);
            headerRow.Add(jpPill);
            root.Add(headerRow);

            // Nós da árvore
            var treeGrid = new VisualElement();
            treeGrid.style.flexDirection = FlexDirection.Row;
            treeGrid.style.flexWrap = Wrap.Wrap;
            treeGrid.style.marginBottom = 10;

            var catalogNodes = SkillTreeSystem.GetNodesForJob(_unit != null ? _unit.ActiveJob : JobType.Colonist);

            // Inicializa seleção se vazio
            if (string.IsNullOrEmpty(_selectedSkillId) && catalogNodes.Count > 0)
                _selectedSkillId = catalogNodes[0].SkillId;

            foreach (var node in catalogNodes)
            {
                var capturedNode = node;
                var card = new VisualElement();
                card.style.width = 130;
                card.style.height = 90;
                card.style.marginRight = 8;
                card.style.marginBottom = 8;
                SetPadding(card.style, 6);
                card.style.backgroundColor = new Color(0.06f, 0.09f, 0.16f, 0.9f);
                SetBorderWidth(card.style, 1);
                SetBorderColor(card.style, _selectedSkillId == capturedNode.SkillId
                    ? new Color(0.98f, 0.85f, 0.36f)
                    : new Color(0.2f, 0.3f, 0.5f));
                SetBorderRadius(card.style, 4);

                card.RegisterCallback<ClickEvent>(evt =>
                {
                    _selectedSkillId = capturedNode.SkillId;
                    RefreshActiveTabContent();
                });

                // Miniatura real 2D da habilidade (ou mock branco enquanto a arte não existe)
                var iconRow = new VisualElement();
                iconRow.style.flexDirection = FlexDirection.Row;
                iconRow.style.alignItems = Align.Center;
                iconRow.style.marginBottom = 4;

                var thumbEl = new VisualElement();
                thumbEl.style.width = 40;
                thumbEl.style.height = 40;
                thumbEl.style.flexShrink = 0;
                SetBorderWidth(thumbEl.style, 1);
                SetBorderColor(thumbEl.style, new Color(0.95f, 0.80f, 0.34f, 0.75f));
                SetBorderRadius(thumbEl.style, 4);
                thumbEl.style.marginRight = 8;

                Texture2D skillTex = ResolveSkillIconTexture(capturedNode);
                if (skillTex != null)
                {
                    thumbEl.style.backgroundImage = new StyleBackground(skillTex);
                    thumbEl.style.backgroundColor = new Color(0.04f, 0.06f, 0.12f, 0.95f);
                }
                else
                {
                    thumbEl.style.backgroundColor = Color.white;
                }

                int curRank = SkillTreeSystem.GetRank(_unit, capturedNode.SkillId);
                var nameLbl = new Label(capturedNode.TitlePt);
                nameLbl.style.fontSize = 11;
                nameLbl.style.color = new Color(0.95f, 0.95f, 1f);
                nameLbl.style.flexGrow = 1;

                iconRow.Add(thumbEl);
                iconRow.Add(nameLbl);
                card.Add(iconRow);

                var rankLbl = new Label($"Rank: {curRank} / {capturedNode.MaxRank}");
                rankLbl.style.fontSize = 10;
                rankLbl.style.color = curRank > 0 ? new Color(0.3f, 0.9f, 0.6f) : new Color(0.7f, 0.7f, 0.7f);
                card.Add(rankLbl);

                treeGrid.Add(card);
            }
            root.Add(treeGrid);

            // Tooltip Suspenso Escuro (Print 2)
            var selectedNode = catalogNodes.Find(s => s.SkillId == _selectedSkillId)
                               ?? (catalogNodes.Count > 0 ? catalogNodes[0] : null);
            if (selectedNode != null)
            {
                var tooltip = new VisualElement();
                tooltip.AddToClassList("pd-dark-tooltip");

                var tName = new Label($"Name: {selectedNode.TitleEn}");
                tName.style.fontSize = 15;
                tName.style.color = new Color(0.98f, 0.85f, 0.36f);
                tName.style.unityFontStyleAndWeight = FontStyle.Bold;

                var tReq = new Label($"Req'd Level: {selectedNode.RequiredLevel}");
                tReq.style.fontSize = 12;
                tReq.style.color = new Color(0.8f, 0.88f, 1f);

                var tDetails = new Label($"Details: Custo {selectedNode.MpCost} MP · Custo {selectedNode.JpCostPerRank} JP · {selectedNode.DescriptionPt}");
                tDetails.style.fontSize = 12;
                tDetails.style.color = new Color(0.85f, 0.85f, 0.85f);
                tDetails.style.whiteSpace = WhiteSpace.Normal;

                int nextRank = SkillTreeSystem.GetRank(_unit, selectedNode.SkillId) + 1;
                float nextMult = SkillTreeSystem.GetRankPowerMultiplier(nextRank);
                var tNext = new Label($"Next Rank ({nextRank}): Power x{nextMult:F2}");
                tNext.style.fontSize = 12;
                tNext.style.color = new Color(0.4f, 0.95f, 0.7f);

                tooltip.Add(tName);
                tooltip.Add(tReq);
                tooltip.Add(tDetails);
                tooltip.Add(tNext);

                var learnBtn = new Button(() =>
                {
                    if (SkillTreeSystem.TryUnlockOrUpgrade(_unit, selectedNode.SkillId, out string reason))
                    {
                        _feedback?.ShowToast($"Habilidade {selectedNode.TitlePt} aprimorada!", CombatFeedbackStyle.AchievementToast, 1.5f);
                        RefreshActiveTabContent();
                    }
                    else
                    {
                        _feedback?.ShowToast(reason, CombatFeedbackStyle.NormalDamage, 1.5f);
                    }
                }) { text = "APRENDER / MELHORAR HABILIDADE" };
                learnBtn.AddToClassList("pd-btn-primary");
                learnBtn.style.marginTop = 10;
                learnBtn.style.alignSelf = Align.FlexStart;

                tooltip.Add(learnBtn);
                root.Add(tooltip);
            }
        }

        // =========================================================================
        // 3. ABA DE INVENTÁRIO EM GRADE 10x8 ESTILO TETRIS (Prints 11, 12 e 13)
        // =========================================================================
        private void BuildInventoryView(VisualElement root)
        {
            var headerRow = new VisualElement();
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.marginBottom = 10;

            float curWeight = _inventory != null ? _inventory.CurrentWeight : 52.0f;
            float maxWeight = _inventory != null ? _inventory.MaxWeight : 178.0f;

            var weightPill = new Label($"{curWeight:F1} / {maxWeight:F0} kg");
            weightPill.AddToClassList("pd-status-pill");
            weightPill.style.color = curWeight > maxWeight ? new Color(1f, 0.3f, 0.3f) : new Color(0.9f, 0.95f, 1f);

            var coinsPill = new Label($"{(_inventory != null ? _inventory.Gold : 557)} Soberanos");
            coinsPill.AddToClassList("pd-status-pill");
            coinsPill.style.color = new Color(0.98f, 0.85f, 0.36f);

            headerRow.Add(weightPill);
            headerRow.Add(coinsPill);
            root.Add(headerRow);

            // Grade Tetris 10x8 com overlay absoluto das miniaturas reais (Width x Height)
            var gridWrapper = new VisualElement();
            gridWrapper.style.position = Position.Relative;
            gridWrapper.style.alignSelf = Align.Center;

            var gridBox = new VisualElement();
            gridBox.AddToClassList("pd-tetris-grid");

            for (int r = 0; r < InventorySystem.GridRows; r++)
            {
                var rowEl = new VisualElement();
                rowEl.AddToClassList("pd-tetris-row");

                for (int c = 0; c < InventorySystem.GridColumns; c++)
                {
                    var cell = new VisualElement();
                    cell.AddToClassList("pd-tetris-cell");

                    bool isOccupied = _inventory != null && _inventory.IsCellOccupied(c, r);
                    if (isOccupied)
                        cell.AddToClassList("pd-tetris-cell-occupied");

                    cell.RegisterCallback<ClickEvent>(evt =>
                    {
                        if (_inventory != null && _inventory.CurrentWeight >= _inventory.MaxWeight)
                        {
                            PlayOverloadVoiceLine();
                            _feedback?.ShowToast("Mochila cheia!", CombatFeedbackStyle.NormalDamage, 1.5f);
                        }
                    });

                    rowEl.Add(cell);
                }
                gridBox.Add(rowEl);
            }
            gridWrapper.Add(gridBox);

            // Camada de Miniaturas 2D dos Itens posicionados na grade 10x8 (40px por célula = 38px + 2px margem)
            if (_inventory != null && _inventory.GridPlacements != null && _inventory.GridPlacements.Count > 0)
            {
                const float cellStep = 40f;
                var itemsOverlay = new VisualElement();
                itemsOverlay.style.position = Position.Absolute;
                itemsOverlay.style.left = 4;
                itemsOverlay.style.top = 4;
                itemsOverlay.pickingMode = PickingMode.Ignore;

                for (int i = 0; i < _inventory.GridPlacements.Count; i++)
                {
                    var p = _inventory.GridPlacements[i];
                    if (p == null || string.IsNullOrEmpty(p.ItemId)) continue;
                    var def = ItemCatalog.Get(p.ItemId);
                    int pw = Mathf.Max(1, p.Width);
                    int ph = Mathf.Max(1, p.Height);

                    var itemBox = new VisualElement();
                    itemBox.style.position = Position.Absolute;
                    itemBox.style.left = p.GridX * cellStep + 1;
                    itemBox.style.top = p.GridY * cellStep + 1;
                    itemBox.style.width = pw * cellStep - 2;
                    itemBox.style.height = ph * cellStep - 2;
                    itemBox.style.backgroundColor = new Color(0.06f, 0.12f, 0.22f, 0.72f);
                    SetBorderWidth(itemBox.style, 1);
                    SetBorderColor(itemBox.style, new Color(0.85f, 0.72f, 0.32f, 0.85f));
                    SetBorderRadius(itemBox.style, 4);
                    SetPadding(itemBox.style, 2);
                    itemBox.style.justifyContent = Justify.Center;
                    itemBox.style.alignItems = Align.Center;

                    Texture2D itemTex = ResolveItemIconTexture(p.ItemId);
                    if (itemTex != null)
                    {
                        var img = new Image { image = itemTex, scaleMode = ScaleMode.ScaleToFit };
                        img.style.width = Length.Percent(100);
                        img.style.height = Length.Percent(100);
                        itemBox.Add(img);
                    }
                    else
                    {
                        var fallbackLbl = new Label(def != null ? def.Name : p.ItemId);
                        fallbackLbl.style.fontSize = 9;
                        fallbackLbl.style.color = Color.white;
                        fallbackLbl.style.whiteSpace = WhiteSpace.Normal;
                        itemBox.Add(fallbackLbl);
                    }

                    if (p.Quantity > 1)
                    {
                        var qtyLbl = new Label($"x{p.Quantity}");
                        qtyLbl.style.position = Position.Absolute;
                        qtyLbl.style.right = 2;
                        qtyLbl.style.bottom = 1;
                        qtyLbl.style.fontSize = 10;
                        qtyLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                        qtyLbl.style.color = new Color(1f, 0.92f, 0.45f);
                        itemBox.Add(qtyLbl);
                    }

                    var capturedPlacement = p;
                    var capturedDef = def;
                    itemBox.RegisterCallback<ClickEvent>(evt =>
                    {
                        string label = capturedDef != null
                            ? $"{capturedDef.Name} ({pw}x{ph} · {capturedDef.Weight * capturedPlacement.Quantity:F1} kg)"
                            : capturedPlacement.ItemId;
                        _feedback?.ShowToast(label, CombatFeedbackStyle.AchievementToast, 1.8f);
                    });

                    itemsOverlay.Add(itemBox);
                }

                gridWrapper.Add(itemsOverlay);
            }

            root.Add(gridWrapper);

            var hint = new Label("Grade 10x8 Tetris: Cada item ocupa dimensoes especificas (1x1, 1x2, 2x2, 2x3) e possui peso proprio.");
            hint.AddToClassList("pd-subtitle");
            hint.style.marginTop = 10;
            hint.style.alignSelf = Align.Center;
            root.Add(hint);
        }

        private void PlayOverloadVoiceLine()
        {
            if (_voiceService != null)
            {
                _voiceService.PlayLocalizedOverweightLine(GameSettingsManager.CurrentLanguage);
            }
        }

        // =========================================================================
        // 4. ABA DE EQUIPAMENTOS & CONSUMÍVEIS
        // =========================================================================
        private void BuildEquipmentView(VisualElement root)
        {
            var title = new Label("EQUIPAMENTOS DO HERÓI");
            title.AddToClassList("pd-title");
            root.Add(title);

            var list = new VisualElement();
            list.style.marginTop = 10;
            AddEquipSlot(list, "Mão Direita (Arma)", "Lâmina de Plasma Cósmico", "eq_plasmablade");
            AddEquipSlot(list, "Mão Esquerda (Escudo)", "Égide Hexagonal Safira", "eq_shield_aegis");
            AddEquipSlot(list, "Peitoral (Armadura)", "Exo-Couraça de Obsidiana & Ouro", "eq_exoarmor");
            AddEquipSlot(list, "Cabeça (Cocar)", "Cocar Cósmico de Cristal Ciano", "eq_head_cocar_tech");
            AddEquipSlot(list, "Botas", "Botas Antigravidade Estelares", "eq_feet_boots");
            AddEquipSlot(list, "Pet Companheiro (1 Ativo)", "Pastor Alemão Cibernético", "pet_partoralemao");
            root.Add(list);
        }

        private void BuildConsumablesView(VisualElement root)
        {
            var title = new Label("POÇÕES & CONSUMÍVEIS RÁPIDOS");
            title.AddToClassList("pd-title");
            root.Add(title);

            var list = new VisualElement();
            list.style.marginTop = 10;
            AddEquipSlot(list, "Slot 1", "Poção de Regeneração Vital (T1)", "pot_vital_regen");
            AddEquipSlot(list, "Slot 2", "Soro de Éter Concentrado (T2)", "pot_arcane_t2");
            AddEquipSlot(list, "Slot 3", "Elixir de Fúria Cósmica (T1)", "pot_fury_t1");
            AddEquipSlot(list, "Slot 4", "Antídoto Universal / Panaceia", "pot_panacea");
            root.Add(list);
        }

        private static readonly Dictionary<string, Texture2D> ItemIconCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private static Texture2D ResolveItemIconTexture(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            if (ItemIconCache.TryGetValue(itemId, out var cached)) return cached;

            Texture2D tex = Resources.Load<Texture2D>($"Textures/UI/Items/{itemId}")
                ?? Resources.Load<Texture2D>($"Textures/Items/{itemId}")
                ?? Resources.Load<Texture2D>($"Textures/UI/Potions/{itemId}");
            ItemIconCache[itemId] = tex;
            return tex;
        }

        private static void AddEquipSlot(VisualElement parent, string slotName, string itemName, string itemId = null)
        {
            var box = new VisualElement();
            box.AddToClassList("pd-attr-row");

            var left = new VisualElement();
            left.style.flexDirection = FlexDirection.Row;
            left.style.alignItems = Align.Center;

            Texture2D tex = ResolveItemIconTexture(itemId);
            if (tex != null)
            {
                var thumb = new VisualElement();
                thumb.style.width = 36;
                thumb.style.height = 36;
                thumb.style.marginRight = 10;
                thumb.style.flexShrink = 0;
                SetBorderWidth(thumb.style, 1);
                SetBorderColor(thumb.style, new Color(0.85f, 0.72f, 0.32f, 0.75f));
                SetBorderRadius(thumb.style, 4);
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                thumb.Add(img);
                left.Add(thumb);
            }

            var sLbl = new Label(slotName);
            sLbl.AddToClassList("pd-attr-name");
            left.Add(sLbl);

            var iLbl = new Label(itemName);
            iLbl.AddToClassList("pd-subtitle");
            iLbl.style.color = new Color(0.85f, 0.95f, 1f);

            box.Add(left);
            box.Add(iLbl);
            parent.Add(box);
        }

        private static void AddStatPill(VisualElement parent, string text)
        {
            var p = new Label(text);
            p.AddToClassList("pd-status-pill");
            p.style.marginRight = 6;
            p.style.marginBottom = 6;
            parent.Add(p);
        }

        // =========================================================================
        // 5. COLUNA DA DIREITA: HERÓI 3D NO PEDESTAL GIRATÓRIO (Prints 1 e 2)
        // =========================================================================
        private void BuildRightHeroColumn(VisualElement rightCol)
        {
            rightCol.Clear();

            var pedestalBox = new VisualElement();
            pedestalBox.style.width = 460;
            pedestalBox.style.height = 540;
            pedestalBox.style.alignItems = Align.Center;
            pedestalBox.style.justifyContent = Justify.Center;
            pedestalBox.style.position = Position.Relative;
            _ui.ApplyArtIfPresent(pedestalBox, "bg_equipment_silhouette");

            _hero3DImage = new Image();
            _hero3DImage.style.width = 440;
            _hero3DImage.style.height = 520;
            if (_heroStage != null && _heroStage.StageTexture != null)
                _hero3DImage.image = _heroStage.StageTexture;

            pedestalBox.Add(_hero3DImage);
            rightCol.Add(pedestalBox);

            var rotRow = new VisualElement();
            rotRow.style.flexDirection = FlexDirection.Row;
            rotRow.style.marginTop = 10;

            var rotLeft = new Button(() =>
            {
                if (_heroStage != null) _heroStage.RotateCharacter(-15f);
            }) { text = "GIRAR ESQUERDA" };
            rotLeft.AddToClassList("pd-btn-secondary");
            rotLeft.style.marginRight = 8;

            var rotRight = new Button(() =>
            {
                if (_heroStage != null) _heroStage.RotateCharacter(15f);
            }) { text = "GIRAR DIREITA" };
            rotRight.AddToClassList("pd-btn-secondary");

            rotRow.Add(rotLeft);
            rotRow.Add(rotRight);
            rightCol.Add(rotRow);
        }

        private static readonly Dictionary<string, Texture2D> SkillIconCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private static Texture2D ResolveSkillIconTexture(SkillTreeNodeDefinition node)
        {
            if (node == null || string.IsNullOrEmpty(node.SkillId)) return null;
            if (SkillIconCache.TryGetValue(node.SkillId, out var cached)) return cached;

            Texture2D tex = Resources.Load<Texture2D>($"Textures/UI/Skills/{node.SkillId}");
            if (tex == null && !string.IsNullOrEmpty(node.ThumbnailResourcePath) &&
                !string.Equals(node.ThumbnailResourcePath, SkillTreeSystem.DefaultWhiteMockPath, StringComparison.OrdinalIgnoreCase))
            {
                tex = Resources.Load<Texture2D>(node.ThumbnailResourcePath);
            }
            if (tex == null && !string.IsNullOrEmpty(node.ArcanaClassId))
            {
                string arcPath = SkillTreeSystem.ResolveArcanaThumbnailPath(node.ArcanaClassId);
                if (!string.Equals(arcPath, SkillTreeSystem.DefaultWhiteMockPath, StringComparison.OrdinalIgnoreCase))
                    tex = Resources.Load<Texture2D>(arcPath);
            }
            if (tex == null && !string.IsNullOrEmpty(node.LegendaryId))
            {
                string legPath = SkillTreeSystem.ResolveLegendaryThumbnailPath(node.LegendaryId);
                if (!string.Equals(legPath, SkillTreeSystem.DefaultWhiteMockPath, StringComparison.OrdinalIgnoreCase))
                    tex = Resources.Load<Texture2D>(legPath);
            }

            SkillIconCache[node.SkillId] = tex;
            return tex;
        }

        private static CombatUnitState CreateDefaultHeroUnit()
        {
            return new CombatUnitState
            {
                UnitId = "hero_main",
                Name = "Kael (Divindade de ANU)",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist,
                Strength = 50,
                Intelligence = 20,
                Dexterity = 25,
                Stamina = 40,
                UnspentAttributePoints = 3,
                JobPoints = 120
            };
        }
    }
}
