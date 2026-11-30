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
    /// Ficha / inventário em TELA CHEIA (Full Screen AAA — sem meia tela):
    /// - Ocupa 100% da tela em 2 colunas lado a lado: conteúdo da aba à esquerda (~60%) e palco 3D amplo do herói à direita (~40%).
    /// - Abas no topo (Inventário, Equipamentos, Itens, Magias, Nível), drag/equip, tooltips de comparação, gemas e suporte a gamepad.
    /// - Palco 3D com Idle ereto limpo, rotação por mouse (arrastar), botões ou analógico direito do controle.
    /// </summary>
    public sealed class SplitCharacterModalPanel : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private Hero3DInspectionStage _heroStage;
        private CombatFloatingFeedbackController _feedback;
        private VoiceLineService _voiceService;
        private CombatUnitState _unit;
        private InventorySystem _inventory;
        private MedicalBackpackState _backpack;

        private VisualElement _overlay;
        private VisualElement _sidebarPanel;
        private VisualElement _heroPedestalBox;
        private VisualElement _leftContentContainer;
        private VisualElement _rightHeroContainer;
        private Image _hero3DImage;
        private VisualElement _heroStageSquare;
        private Label _heroInfoName;
        private Label _heroInfoLevel;
        private Label _heroInfoVitals;
        private float _inventoryCellStep = 40f;
        private CharacterModalTab _activeTab = CharacterModalTab.Attributes;
        private CoreAttributeType _selectedAttribute = CoreAttributeType.Strength;
        private string _selectedSkillId = "";
        private string _selectedBagPlacementId = "";
        private string _selectedGemIdForSocket = "";

        // Estado de Drag-and-Drop + Tooltip de Comparação no Hover na Grade 10x8
        private InventoryGridPlacement _draggingPlacement;
        private Vector2 _dragStartPointerPos;
        private bool _isActivelyDragging;
        private VisualElement _dragGhostEl;
        private VisualElement _dragDropPreviewEl;
        private VisualElement _activeGridWrapper;
        private VisualElement _hoverCompareTooltip;
        private float _lastBagItemClickTime;
        private string _lastBagClickedPlacementId = "";

        // Estado de rotação do herói 3D por arraste do mouse no palco
        private bool _isDraggingHeroStage;
        private float _lastHeroDragX;

        private readonly Dictionary<CharacterModalTab, Button> _tabButtons = new Dictionary<CharacterModalTab, Button>();

        public CharacterModalTab ActiveTab => _activeTab;
        public bool IsOpen => _ui != null && _ui.IsPanelOpen(ExclusivePanelId.SplitCharacterModal); // estado lógico (não lê style.display)
        /// <summary>Aberto ou ainda fazendo a animação de saída: use para liberar input de jogo.</summary>
        public bool IsVisibleOrClosing => _ui != null && _ui.IsPanelVisibleOrClosing(ExclusivePanelId.SplitCharacterModal);
        public CombatUnitState CurrentUnit => _unit;

        public void Initialize(
            UIThemeAndPanelManager uiManager,
            Hero3DInspectionStage heroStage = null,
            CombatFloatingFeedbackController feedback = null,
            VoiceLineService voiceService = null,
            CombatUnitState starterUnit = null,
            InventorySystem inventory = null,
            MedicalBackpackState medicalBackpack = null)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();
            _heroStage = heroStage;
            _feedback = feedback;
            _voiceService = voiceService;
            _unit = starterUnit ?? CreateDefaultHeroUnit();
            _inventory = inventory ?? new InventorySystem();
            _backpack = medicalBackpack ?? new MedicalBackpackState();

            BuildModalUI();
        }

        public void SetUnit(CombatUnitState unit)
        {
            _unit = unit ?? _unit;
            RefreshActiveTabContent();
            _heroStage?.RefreshEquippedLoadout(_unit);
        }

        public void SetInventory(InventorySystem inv)
        {
            _inventory = inv ?? _inventory;
            RefreshActiveTabContent();
        }

        public void SetMedicalBackpack(MedicalBackpackState backpack)
        {
            _backpack = backpack ?? _backpack;
            RefreshActiveTabContent();
        }

        public void Open(CharacterModalTab tab = CharacterModalTab.Attributes)
        {
            _activeTab = tab;
            if (tab == CharacterModalTab.Inventory) PlanetDiscover.Presentation.Audio.SfxBus.HintNextPanel(PlanetDiscover.Presentation.Audio.SfxBus.InventoryPanelHint); // abre na aba Inventário: ui/inventory_open (SfxEventRouter)
            _ui.OpenExclusive(ExclusivePanelId.SplitCharacterModal);
            HudSafeArea.SetRightInset(0f);
            ApplySidebarLayoutFromOverlay();
            SyncTabActiveVisuals();
            RefreshActiveTabContent();
            if (_heroStage != null)
            {
                _heroStage.SetStageVisible(true);
                _heroStage.RenderSingleFrame();
            }
        }

        public void Close()
        {
            CancelActiveBagDrag();
            HideHoverComparisonTooltip();
            _isDraggingHeroStage = false;
            _heroStage?.SetStageVisible(false);
            HudSafeArea.SetRightInset(0f);
            _ui.CloseAll();
        }

        public void Toggle(CharacterModalTab tab = CharacterModalTab.Attributes)
        {
            if (IsOpen && _activeTab == tab)
                Close();
            else
                Open(tab);
        }

        private void Update()
        {
            if (!IsOpen) return;
            DesktopInputRouter.PollActiveDeviceAndRumble();

            // Suporte Completo a Controle (Gamepad) na Ficha do Personagem:
            // LB / RB troca entre as 5 abas | B/○ fecha o modal | Analógico Direito gira o Herói 3D!
            if (DesktopInputRouter.WasCloseModalPressed())
            {
                Close();
                return;
            }
            if (DesktopInputRouter.WasTabPrevPressed())
            {
                int prev = ((int)_activeTab - 1 + 5) % 5;
                SelectTab((CharacterModalTab)prev);
                return;
            }
            if (DesktopInputRouter.WasTabNextPressed())
            {
                int next = ((int)_activeTab + 1) % 5;
                SelectTab((CharacterModalTab)next);
                return;
            }
            Vector2 rStick = DesktopInputRouter.GetRightStickVector();
            if (Mathf.Abs(rStick.x) > 0.05f && _heroStage != null)
            {
                _heroStage.RotateCharacter(rStick.x * 130f * Time.unscaledDeltaTime);
            }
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
            _overlay.name = "character_sidebar_overlay";
            _overlay.AddToClassList("pd-sidebar-overlay");
            _overlay.AddToClassList("pd-fullscreen-modal-overlay");
            _overlay.pickingMode = PickingMode.Position;
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = 0;
            _overlay.style.top = 0;
            _overlay.style.right = 0;
            _overlay.style.bottom = 0;
            _overlay.style.width = Length.Percent(100);
            _overlay.style.height = Length.Percent(100);
            _overlay.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                if (evt.newRect.width < 2f || evt.newRect.height < 2f) return;
                ApplySidebarLayout(evt.newRect.width, evt.newRect.height);
            });

            var panel = new VisualElement();
            panel.name = "character_sidebar_panel";
            panel.AddToClassList("pd-panel");
            panel.AddToClassList("pd-inventory-sidebar");
            panel.AddToClassList("pd-fullscreen-character-panel");
            panel.pickingMode = PickingMode.Position;
            _sidebarPanel = panel;
            ApplySidebarOrnateFrame(panel);

            // Header
            var header = new VisualElement();
            header.AddToClassList("pd-panel-header");

            var title = new Label("FICHA / INVENTÁRIO");
            title.AddToClassList("pd-title");
            title.style.fontSize = 20;
            title.style.flexGrow = 1;
            title.style.whiteSpace = WhiteSpace.NoWrap;
            title.style.overflow = Overflow.Hidden;

            var closeBtn = new Button(() => Close()) { text = "FECHAR (ESC)" };
            closeBtn.AddToClassList("pd-btn-secondary");

            header.Add(title);
            header.Add(closeBtn);
            panel.Add(header);

            // Barra de Abas: as 5 abas sempre numa linha só (ícone sobre o rótulo, larguras iguais).
            var tabsBar = new VisualElement();
            tabsBar.name = "character_sidebar_tabs";
            tabsBar.AddToClassList("pd-tabs-bar");
            tabsBar.style.flexWrap = Wrap.NoWrap;
            tabsBar.style.flexShrink = 0;

            CreateTabButton(tabsBar, CharacterModalTab.Inventory, "INVENTÁRIO", "Textures/UI/Tabs/tab_inventory_icon");
            CreateTabButton(tabsBar, CharacterModalTab.Equipment, "EQUIP.", "Textures/UI/Tabs/tab_equipment_icon");
            CreateTabButton(tabsBar, CharacterModalTab.Consumables, "ITENS", "Textures/UI/Tabs/tab_consumables_icon");
            CreateTabButton(tabsBar, CharacterModalTab.SkillTree, "MAGIAS", "Textures/UI/Tabs/tab_skilltree_icon");
            CreateTabButton(tabsBar, CharacterModalTab.Attributes, "NÍVEL", "Textures/UI/Tabs/tab_attributes_icon");

            panel.Add(tabsBar);

            // Corpo Full Screen em 2 colunas lado a lado: conteúdo amplo à esquerda + palco 3D majestoso do herói à direita
            var split = new VisualElement();
            split.name = "character_fullscreen_split";
            split.AddToClassList("pd-split-container");
            split.AddToClassList("pd-sidebar-split");
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;
            split.style.flexShrink = 1;
            split.style.minHeight = 0;

            _leftContentContainer = new VisualElement();
            _leftContentContainer.name = "character_sidebar_content";
            _leftContentContainer.AddToClassList("pd-split-left");
            // O conteúdo de cada aba fica recortado dentro do painel (nada vaza pela borda).
            _leftContentContainer.style.overflow = Overflow.Hidden;
            _leftContentContainer.style.flexGrow = 1.5f;
            _leftContentContainer.style.flexShrink = 1;
            _leftContentContainer.style.flexBasis = 0;
            _leftContentContainer.style.minWidth = 0;
            _leftContentContainer.style.minHeight = 0;

            _rightHeroContainer = new VisualElement();
            _rightHeroContainer.name = "character_hero_showcase_column";
            _rightHeroContainer.AddToClassList("pd-split-right");
            _rightHeroContainer.style.flexGrow = 1f;
            _rightHeroContainer.style.flexShrink = 1;
            _rightHeroContainer.style.flexBasis = 0;
            _rightHeroContainer.style.minWidth = 300;
            _rightHeroContainer.style.minHeight = 0;
            _rightHeroContainer.style.overflow = Overflow.Hidden;
            BuildRightHeroColumn(_rightHeroContainer);

            split.Add(_leftContentContainer);
            split.Add(_rightHeroContainer);
            panel.Add(split);

            _overlay.Add(panel);
            _ui.RegisterPanel(ExclusivePanelId.SplitCharacterModal, _overlay);

            ApplySidebarLayout(1920f, 1080f);
            SelectTab(_activeTab);
        }

        private void ApplySidebarLayoutFromOverlay()
        {
            float w = _overlay != null && _overlay.layout.width > 2f ? _overlay.layout.width : Screen.width;
            float h = _overlay != null && _overlay.layout.height > 2f ? _overlay.layout.height : Screen.height;
            if (w < 2f) w = 1920f;
            if (h < 2f) h = 1080f;
            ApplySidebarLayout(w, h);
        }

        private void ApplySidebarLayout(float screenWidth, float screenHeight)
        {
            if (_sidebarPanel != null)
            {
                // Full Screen total: ocupa 100% da largura e 100% da altura da tela (nada de meia tela!).
                _sidebarPanel.style.position = Position.Absolute;
                _sidebarPanel.style.left = 0f;
                _sidebarPanel.style.top = 0f;
                _sidebarPanel.style.right = 0f;
                _sidebarPanel.style.bottom = 0f;
                _sidebarPanel.style.width = Length.Percent(100);
                _sidebarPanel.style.height = Length.Percent(100);
                _sidebarPanel.style.minWidth = StyleKeyword.Auto;
                _sidebarPanel.style.maxWidth = StyleKeyword.None;
                _sidebarPanel.style.maxHeight = StyleKeyword.None;
            }

            float stageSize = InventorySidebarLayout.FullScreenHeroStageSize(screenWidth, screenHeight);
            if (_heroPedestalBox != null)
            {
                _heroPedestalBox.style.width = Length.Percent(100);
                _heroPedestalBox.style.height = Length.Percent(100);
            }
            if (_heroStageSquare != null)
            {
                // Palco quadrado amplo (arte do pedestal 1:1); o RenderTexture 4:5 (768x960) entra centrado, sem esticar.
                _heroStageSquare.style.width = stageSize;
                _heroStageSquare.style.height = stageSize;
            }

            float newStep = InventorySidebarLayout.FullScreenCellStepFor(screenWidth, screenHeight);
            bool cellChanged = !Mathf.Approximately(newStep, _inventoryCellStep);
            _inventoryCellStep = newStep;

            if (IsOpen)
                HudSafeArea.SetRightInset(0f);
            if (cellChanged && IsOpen && _activeTab == CharacterModalTab.Inventory)
                RebuildLeftContent();
        }

        private void CreateTabButton(VisualElement bar, CharacterModalTab tab, string label, string iconResourcePath)
        {
            var btn = new Button(() => SelectTab(tab)) { text = "" };
            btn.AddToClassList("pd-tab-btn");
            btn.tooltip = label;
            btn.style.flexDirection = FlexDirection.Column;
            btn.style.alignItems = Align.Center;
            btn.style.justifyContent = Justify.Center;
            btn.style.flexGrow = 1;
            btn.style.flexShrink = 1;
            btn.style.flexBasis = 0;
            btn.style.minWidth = 0;

            // Halo de destaque da aba ativa (UITK não tem box-shadow): dois discos concêntricos
            // dourados translúcidos atrás do ícone, visíveis só na aba ativa (ver ApplyTabActiveVisual).
            var iconWrap = new VisualElement { name = "character_tab_icon_wrap" };
            iconWrap.style.width = TabIconSize;
            iconWrap.style.height = TabIconSize;
            iconWrap.style.marginBottom = 3;
            iconWrap.style.flexShrink = 0;
            iconWrap.style.overflow = Overflow.Visible;
            iconWrap.pickingMode = PickingMode.Ignore;

            var glow = new VisualElement { name = "character_tab_glow" };
            glow.pickingMode = PickingMode.Ignore;
            glow.style.position = Position.Absolute;
            float outer = TabIconSize + 18f;
            glow.style.width = outer; glow.style.height = outer;
            glow.style.left = -9f; glow.style.top = -9f;
            SetRadius(glow, outer * 0.5f);
            glow.style.backgroundColor = new Color(0.83f, 0.69f, 0.22f, 0.16f);
            var glowCore = new VisualElement();
            glowCore.pickingMode = PickingMode.Ignore;
            glowCore.style.position = Position.Absolute;
            float inner = TabIconSize + 6f;
            glowCore.style.width = inner; glowCore.style.height = inner;
            glowCore.style.left = 6f; glowCore.style.top = 6f;
            SetRadius(glowCore, inner * 0.5f);
            glowCore.style.backgroundColor = new Color(1f, 0.85f, 0.4f, 0.26f);
            glow.Add(glowCore);
            glow.style.display = DisplayStyle.None;
            iconWrap.Add(glow);

            var iconTex = Resources.Load<Texture2D>(iconResourcePath);
            if (iconTex != null)
            {
                var iconEl = new VisualElement { name = "character_tab_icon" };
                iconEl.style.position = Position.Absolute;
                iconEl.style.left = 0; iconEl.style.top = 0; iconEl.style.right = 0; iconEl.style.bottom = 0;
                iconEl.style.backgroundImage = new StyleBackground(iconTex);
                // Ícones *_icon.png já vêm recortados (sem a margem transparente do original 143x192/192x192),
                // então a arte ocupa ~TabIconSize px de verdade (antes ~15–20 px visíveis dentro de 28).
                iconEl.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                iconEl.pickingMode = PickingMode.Ignore;
                iconWrap.Add(iconEl);
            }
            btn.Add(iconWrap);

            var lbl = new Label(label) { name = "character_tab_label" };
            lbl.style.fontSize = TabLabelFontSize;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = new Color(0.92f, 0.96f, 1f);
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.overflow = Overflow.Hidden;
            lbl.style.textOverflow = TextOverflow.Ellipsis;
            lbl.style.maxWidth = Length.Percent(100);
            lbl.style.marginLeft = 0; lbl.style.marginRight = 0;
            lbl.style.paddingLeft = 0; lbl.style.paddingRight = 0;
            lbl.pickingMode = PickingMode.Ignore;
            btn.Add(lbl);

            bar.Add(btn);
            _tabButtons[tab] = btn;
        }

        public const float TabIconSize = 28f;
        public const float TabLabelFontSize = 11f;

        private static void SetRadius(VisualElement el, float r)
        {
            el.style.borderTopLeftRadius = r; el.style.borderTopRightRadius = r;
            el.style.borderBottomLeftRadius = r; el.style.borderBottomRightRadius = r;
        }

        /// <summary>
        /// Destaque da aba ativa: halo dourado atrás do ícone + rótulo dourado com brilho + borda de acento.
        /// Inline só na aba ativa; nas inativas os estilos inline são limpos para o tema global (USS) mandar.
        /// </summary>
        private static void ApplyTabActiveVisual(VisualElement btn, bool active)
        {
            var glow = btn.Q<VisualElement>("character_tab_glow");
            if (glow != null) glow.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            var lbl = btn.Q<Label>("character_tab_label");
            if (lbl != null)
            {
                lbl.style.color = active ? new Color(1f, 0.95f, 0.7f) : new Color(0.92f, 0.96f, 1f);
                lbl.style.textShadow = active
                    ? new TextShadow { offset = Vector2.zero, blurRadius = 6f, color = new Color(1f, 0.8f, 0.3f, 0.9f) }
                    : new StyleTextShadow(StyleKeyword.Null);
            }
            var accent = new Color(0.83f, 0.69f, 0.22f, 1f);
            if (active)
            {
                btn.style.borderTopColor = accent; btn.style.borderBottomColor = accent;
                btn.style.borderLeftColor = accent; btn.style.borderRightColor = accent;
            }
            else
            {
                btn.style.borderTopColor = StyleKeyword.Null; btn.style.borderBottomColor = StyleKeyword.Null;
                btn.style.borderLeftColor = StyleKeyword.Null; btn.style.borderRightColor = StyleKeyword.Null;
            }
        }

        public void SelectTab(CharacterModalTab tab)
        {
            CancelActiveBagDrag();
            HideHoverComparisonTooltip();
            _activeTab = tab;
            SyncTabActiveVisuals();
            RefreshActiveTabContent();
        }

        /// <summary>Marca a aba de _activeTab como ativa (classe + glow). Antes só SelectTab fazia isso,
        /// então abrir a ficha por Open(tab) (tecla C/I/P) deixava nenhuma aba destacada.</summary>
        private void SyncTabActiveVisuals()
        {
            foreach (var kvp in _tabButtons)
            {
                bool active = kvp.Key == _activeTab;
                if (active)
                    kvp.Value.AddToClassList("pd-tab-btn-active");
                else
                    kvp.Value.RemoveFromClassList("pd-tab-btn-active");
                ApplyTabActiveVisual(kvp.Value, active);
            }
        }

        private void RebuildLeftContent() => RefreshActiveTabContent();

        private void RefreshActiveTabContent()
        {
            if (_leftContentContainer == null) return;
            _leftContentContainer.Clear();
            RefreshHeroInfo();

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
                    BuildSkillTreeView(CreateTabScroll(_leftContentContainer));
                    break;
                case CharacterModalTab.Attributes:
                default:
                    BuildAttributesView(CreateTabScroll(_leftContentContainer));
                    break;
            }
        }

        /// <summary>Rolagem vertical da aba (sem barra horizontal), ocupando o espaço livre do painel.</summary>
        private static VisualElement CreateTabScroll(VisualElement host)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.name = "character_tab_scroll";
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minHeight = 0;
            host.Add(scroll);
            return scroll.contentContainer;
        }

        /// <summary>Moldura ornamentada oficial (frame_panel_main em 9-slice), a mesma do seletor de retrato.</summary>
        private static void ApplySidebarOrnateFrame(VisualElement panel)
        {
            var tex = Resources.Load<Texture2D>(HudUiKit.TexPanelMain);
            if (tex == null) return;
            PdOrnateFrameStyle.ApplySliced(panel, tex, CharacterPortraitPicker.FrameSlice, CharacterPortraitPicker.FrameSlice,
                CharacterPortraitPicker.FrameSlice, CharacterPortraitPicker.FrameSlice);
            panel.style.unitySliceScale = InventorySidebarLayout.FrameSliceScale;
            panel.AddToClassList("pd-frame-card");
            panel.AddToClassList("pd-has-art-bg");
            panel.style.backgroundColor = Color.clear;
            SetBorderWidth(panel.style, 0f);
            SetBorderRadius(panel.style, 0f);
            SetPadding(panel.style, InventorySidebarLayout.FramePadding);
        }

        private void RefreshHeroInfo()
        {
            if (_heroInfoName == null) return;
            _heroInfoName.text = _unit != null && !string.IsNullOrEmpty(_unit.Name) ? _unit.Name : "Herói";
            _heroInfoLevel.text = $"Nível {(_unit != null ? _unit.Level : 1)}";
            _heroInfoVitals.text = _unit != null
                ? $"<color=#FF6B6B>HP</color> {_unit.CurrentHp}/{_unit.MaxHp}   ·   <color=#6CB8FF>MP</color> {_unit.CurrentMp}/{_unit.MaxMp}"
                : "";
        }

        // =========================================================================
        // 1. ABA DE ATRIBUTOS & LEVEL UP (Prints 1 e 14)
        // =========================================================================
        private void BuildAttributesView(VisualElement root)
        {
            var titleBox = new VisualElement();
            titleBox.style.marginBottom = 10;

            var lvlTitle = new Label("Subir de Nível");
            lvlTitle.AddToClassList("pd-title");
            lvlTitle.style.fontSize = 18;
            lvlTitle.style.color = new Color(0.98f, 0.85f, 0.36f);

            var subDesc = new Label("Distribua seus pontos ganhos para aprimorar as capacidades vitais do seu herói.");
            subDesc.AddToClassList("pd-subtitle");
            subDesc.style.marginBottom = 8;
            subDesc.style.whiteSpace = WhiteSpace.Normal;

            int unspent = _unit != null ? _unit.UnspentAttributePoints : 0;
            var pointsLabel = new Label(FormatRemainingPoints(unspent));
            pointsLabel.AddToClassList("pd-status-pill");
            pointsLabel.style.fontSize = 15;
            pointsLabel.style.color = unspent > 0 ? new Color(1.0f, 0.9f, 0.4f) : new Color(0.7f, 0.8f, 0.9f);
            pointsLabel.style.marginBottom = 12;
            pointsLabel.style.alignSelf = Align.FlexStart;

            titleBox.Add(lvlTitle);
            titleBox.Add(subDesc);
            titleBox.Add(pointsLabel);
            root.Add(titleBox);

            var attrList = new VisualElement();
            attrList.style.marginBottom = 12;

            BuildAttributeRow(attrList, CoreAttributeType.Strength, AttributeNamePt(CoreAttributeType.Strength), _unit != null ? _unit.Strength : 10);
            BuildAttributeRow(attrList, CoreAttributeType.Intelligence, AttributeNamePt(CoreAttributeType.Intelligence), _unit != null ? _unit.Intelligence : 10);
            BuildAttributeRow(attrList, CoreAttributeType.Dexterity, AttributeNamePt(CoreAttributeType.Dexterity), _unit != null ? _unit.Dexterity : 10);
            BuildAttributeRow(attrList, CoreAttributeType.Stamina, AttributeNamePt(CoreAttributeType.Stamina), _unit != null ? _unit.Stamina : 10);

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

            AddStatPill(statsGrid, $"HP máx.: {(_unit != null ? _unit.MaxHp : 100)}");
            AddStatPill(statsGrid, $"MP máx.: {(_unit != null ? _unit.MaxMp : 50)}");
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

        private static readonly System.Globalization.CultureInfo PtBr = new System.Globalization.CultureInfo("pt-BR");

        /// <summary>"0 pontos restantes", "1 ponto restante", "2 pontos restantes".</summary>
        public static string FormatRemainingPoints(int points)
        {
            return points == 1 ? "1 ponto restante" : $"{points} pontos restantes";
        }

        public static string AttributeNamePt(CoreAttributeType attr)
        {
            switch (attr)
            {
                case CoreAttributeType.Strength: return "Força";
                case CoreAttributeType.Intelligence: return "Inteligência";
                case CoreAttributeType.Dexterity: return "Destreza";
                case CoreAttributeType.Stamina: return "Vitalidade";
                default: return attr.ToString();
            }
        }

        /// <summary>Nomes de efeitos em PT-BR (lore Crônicas do Éter Partido), sem nome de enum em inglês na ficha.</summary>
        public static string StatusNamePt(StatusEffectType t)
        {
            switch (t)
            {
                case StatusEffectType.Burn: return "Queimadura";
                case StatusEffectType.Poison: return "Radiação";
                case StatusEffectType.Slow: return "Desaceleração";
                case StatusEffectType.Haste: return "Aceleração";
                case StatusEffectType.Shield: return "Escudo";
                case StatusEffectType.Stun: return "Atordoamento";
                case StatusEffectType.Protect: return "Campo Físico";
                case StatusEffectType.Shell: return "Campo Arcano";
                case StatusEffectType.Regen: return "Nanoregeneração";
                case StatusEffectType.Reraise: return "Backup Vital";
                case StatusEffectType.Reflect: return "Espelho de Fase";
                case StatusEffectType.Float: return "Antigravidade";
                case StatusEffectType.Invisible: return "Camuflagem";
                case StatusEffectType.Faith: return "Super-Sintonia";
                case StatusEffectType.Blind: return "Blefe Óptico";
                case StatusEffectType.Silence: return "Silenciador";
                case StatusEffectType.Sleep: return "Hibernação";
                case StatusEffectType.Immobilize: return "Âncora Gravitacional";
                case StatusEffectType.Disable: return "Travamento Motor";
                case StatusEffectType.Stop: return "Estase";
                case StatusEffectType.Petrify: return "Cristalização";
                case StatusEffectType.Confuse: return "Curto-Circuito";
                case StatusEffectType.Berserk: return "Fúria Neural";
                case StatusEffectType.Charm: return "Sedução Neural";
                case StatusEffectType.Doom: return "Sentença";
                case StatusEffectType.Toad: return "Mutação";
                case StatusEffectType.Undead: return "Necro-Vírus";
                case StatusEffectType.Atheist: return "Corte de Sinal";
                default: return t.ToString();
            }
        }

        private static string GetAttributeExplanation(CoreAttributeType attr)
        {
            switch (attr)
            {
                case CoreAttributeType.Strength:
                    return "Força aumenta o dano físico corpo a corpo e o limite de peso transportável no inventário.";
                case CoreAttributeType.Intelligence:
                    return "Inteligência aumenta a potência das magias elementais e a reserva máxima de MP.";
                case CoreAttributeType.Dexterity:
                    return "Destreza melhora a cadência de ataque, a chance de golpe crítico e a esquiva física.";
                case CoreAttributeType.Stamina:
                    return "Vitalidade eleva a vida máxima e a resistência a dano físico.";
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
            var titleLbl = new Label("ÁRVORE DE MAGIAS");
            titleLbl.AddToClassList("pd-title");
            titleLbl.style.fontSize = 16;
            titleLbl.style.flexShrink = 1;
            titleLbl.style.whiteSpace = WhiteSpace.Normal;

            var jpPill = new Label($"{jp} JP disponíveis");
            jpPill.AddToClassList("pd-status-pill");
            jpPill.style.flexShrink = 0;
            jpPill.style.marginLeft = 8;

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

            // 4 colunas aproveitando a largura Full Screen da coluna esquerda (sem sobra à direita, sem vazar).
            int nodeIndex = 0;
            foreach (var node in catalogNodes)
            {
                var capturedNode = node;
                var card = new VisualElement();
                card.style.width = Length.Percent(23.5f);
                card.style.minHeight = 62;
                card.style.marginRight = (nodeIndex % 4 == 3) ? Length.Percent(0f) : Length.Percent(2f);
                card.style.marginBottom = 6;
                nodeIndex++;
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
                thumbEl.style.width = 36;
                thumbEl.style.height = 36;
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
                nameLbl.style.flexShrink = 1;
                nameLbl.style.minWidth = 0;
                nameLbl.style.whiteSpace = WhiteSpace.Normal;

                iconRow.Add(thumbEl);
                iconRow.Add(nameLbl);
                card.Add(iconRow);

                var rankLbl = new Label($"Nível {curRank}/{capturedNode.MaxRank}");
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

                var tName = new Label($"{selectedNode.TitlePt}");
                tName.style.fontSize = 15;
                tName.style.color = new Color(0.98f, 0.85f, 0.36f);
                tName.style.unityFontStyleAndWeight = FontStyle.Bold;

                var tReq = new Label($"Nível exigido: {selectedNode.RequiredLevel}");
                tReq.style.fontSize = 12;
                tReq.style.color = new Color(0.8f, 0.88f, 1f);

                var tDetails = new Label($"Custo: {selectedNode.MpCost} MP · {selectedNode.JpCostPerRank} JP por nível · {selectedNode.DescriptionPt}");
                tDetails.style.fontSize = 12;
                tDetails.style.color = new Color(0.85f, 0.85f, 0.85f);
                tDetails.style.whiteSpace = WhiteSpace.Normal;

                int nextRank = SkillTreeSystem.GetRank(_unit, selectedNode.SkillId) + 1;
                float nextMult = SkillTreeSystem.GetRankPowerMultiplier(nextRank);
                var tNext = new Label($"Próximo nível ({nextRank}): poder x{nextMult.ToString("F2", PtBr)}");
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

            // Grade Tetris 10x8 com Drag-and-Drop real + Comparação de Item no Hover!
            float cellStep = _inventoryCellStep > 0f ? _inventoryCellStep : 40f;
            CancelActiveBagDrag();
            HideHoverComparisonTooltip();

            var gridWrapper = new VisualElement();
            gridWrapper.style.position = Position.Relative;
            gridWrapper.style.alignSelf = Align.Center;
            _activeGridWrapper = gridWrapper;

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
                    cell.style.width = cellStep - 2f;
                    cell.style.height = cellStep - 2f;
                    // Células vazias mantêm a grade escura limpa (estilo Champions of Norrath);
                    // células ocupadas NÃO mostram bordas internas para jamais dividir itens 1x2 ou 2x2!
                    bool isOccupied = _inventory != null && _inventory.IsCellOccupied(c, r);
                    if (isOccupied)
                    {
                        cell.style.backgroundColor = new Color(0.015f, 0.018f, 0.025f, 1.0f);
                        SetBorderWidth(cell.style, 0f);
                    }

                    int cellX = c;
                    int cellY = r;
                    cell.RegisterCallback<ClickEvent>(evt =>
                    {
                        if (_isActivelyDragging) return;
                        if (_inventory != null && !string.IsNullOrEmpty(_selectedBagPlacementId))
                        {
                            if (_inventory.TryMoveOrSwapPlacement(_selectedBagPlacementId, cellX, cellY, out string swappedId))
                            {
                                _selectedBagPlacementId = string.Empty;
                                _feedback?.ShowToast(
                                    string.IsNullOrEmpty(swappedId)
                                        ? $"Item movido para ({cellX + 1}, {cellY + 1})!"
                                        : $"Itens trocados na grade ({cellX + 1}, {cellY + 1})!",
                                    CombatFeedbackStyle.AchievementToast, 1.2f);
                                RebuildLeftContent();
                                return;
                            }
                            else
                            {
                                _feedback?.ShowToast("Espaço ocupado ou fora dos limites da grade!", CombatFeedbackStyle.NormalDamage, 1.3f);
                                return;
                            }
                        }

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

            // Retângulo de preview da área de queda durante Drag-and-Drop (Verde = Livre · Ouro = Trocar · Vermelho = Bloqueado)
            _dragDropPreviewEl = new VisualElement();
            _dragDropPreviewEl.style.position = Position.Absolute;
            _dragDropPreviewEl.style.display = DisplayStyle.None;
            _dragDropPreviewEl.pickingMode = PickingMode.Ignore;
            SetBorderWidth(_dragDropPreviewEl.style, 2f);
            SetBorderRadius(_dragDropPreviewEl.style, 4f);
            gridWrapper.Add(_dragDropPreviewEl);

            // Camada de Miniaturas 2D dos Itens posicionados na grade 10x8 (40px por célula = 38px + 2px margem)
            if (_inventory != null && _inventory.GridPlacements != null && _inventory.GridPlacements.Count > 0)
            {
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
                    // Bloco contínuo unificado estilo Champions of Norrath:
                    // cobre 100% da área (pw x ph) com FUNDO PRETO SÓLIDO opaco (zero quadradinhos cortando o meio da arma!)
                    itemBox.style.left = p.GridX * cellStep + 1;
                    itemBox.style.top = p.GridY * cellStep + 1;
                    itemBox.style.width = pw * cellStep - 2;
                    itemBox.style.height = ph * cellStep - 2;
                    itemBox.style.backgroundColor = Color.black;
                    itemBox.style.overflow = Overflow.Hidden;
                    SetBorderWidth(itemBox.style, 1.5f);
                    SetBorderColor(itemBox.style, new Color(0.84f, 0.70f, 0.33f, 0.85f));
                    SetBorderRadius(itemBox.style, 4);
                    SetPadding(itemBox.style, 0);
                    itemBox.style.justifyContent = Justify.Center;
                    itemBox.style.alignItems = Align.Center;
                    ApplyTierHighlightStyling(itemBox, def, showTierPill: true);
                    bool isSelected = !string.IsNullOrEmpty(_selectedBagPlacementId)
                                   && string.Equals(_selectedBagPlacementId, p.PlacementId, StringComparison.OrdinalIgnoreCase);
                    if (isSelected)
                    {
                        SetBorderWidth(itemBox.style, 2.5f);
                        SetBorderColor(itemBox.style, new Color(0.25f, 0.96f, 1.00f, 1.00f));
                    }

                    Texture2D itemTex = ResolveItemIconTexture(p.ItemId);
                    if (itemTex != null)
                    {
                        var img = new Image { image = itemTex, scaleMode = ScaleMode.ScaleToFit };
                        img.style.width = Length.Percent(100);
                        img.style.height = Length.Percent(100);
                        img.style.backgroundColor = Color.black;
                        img.pickingMode = PickingMode.Ignore;
                        itemBox.Add(img);
                        TryAttachSkillNecklaceBadge(itemBox, def, badgeSize: 16);
                    }
                    else
                    {
                        var fallbackLbl = new Label(def != null ? def.Name : p.ItemId);
                        fallbackLbl.style.fontSize = 9;
                        fallbackLbl.style.color = Color.white;
                        fallbackLbl.style.whiteSpace = WhiteSpace.Normal;
                        fallbackLbl.pickingMode = PickingMode.Ignore;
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
                        qtyLbl.pickingMode = PickingMode.Ignore;
                        itemBox.Add(qtyLbl);
                    }

                    var capturedPlacement = p;
                    var capturedDef = def;
                    var capturedBox = itemBox;

                    // HOVER: Comparação ao vivo com item atualmente equipado no slot!
                    itemBox.RegisterCallback<PointerEnterEvent>(evt =>
                    {
                        if (_isActivelyDragging || capturedDef == null) return;
                        ShowHoverComparisonTooltip(capturedDef, capturedPlacement.Quantity, evt.position);
                    });
                    itemBox.RegisterCallback<PointerMoveEvent>(evt =>
                    {
                        if (_isActivelyDragging)
                        {
                            UpdateActiveBagDrag(evt.position, cellStep);
                            return;
                        }
                        if (_draggingPlacement != null && capturedPlacement == _draggingPlacement)
                        {
                            if (Vector2.Distance(evt.position, _dragStartPointerPos) >= 6f)
                            {
                                BeginActiveBagDrag(capturedPlacement, capturedDef, capturedBox, evt.position, cellStep);
                            }
                            return;
                        }
                        if (_hoverCompareTooltip != null && _hoverCompareTooltip.style.display == DisplayStyle.Flex)
                            PositionHoverTooltip(evt.position);
                    });
                    itemBox.RegisterCallback<PointerLeaveEvent>(evt =>
                    {
                        if (!_isActivelyDragging)
                            HideHoverComparisonTooltip();
                    });

                    // DRAG-AND-DROP (Segurar e arrastar) + Clique/Duplo-Clique!
                    itemBox.RegisterCallback<PointerDownEvent>(evt =>
                    {
                        if (evt.button != 0) return;
                        evt.StopPropagation();
                        _draggingPlacement = capturedPlacement;
                        _dragStartPointerPos = evt.position;
                        _isActivelyDragging = false;
                        capturedBox.CapturePointer(evt.pointerId);
                    });

                    itemBox.RegisterCallback<PointerUpEvent>(evt =>
                    {
                        if (evt.button != 0) return;
                        evt.StopPropagation();
                        if (capturedBox.HasPointerCapture(evt.pointerId))
                            capturedBox.ReleasePointer(evt.pointerId);

                        if (_isActivelyDragging && _draggingPlacement != null)
                        {
                            FinishActiveBagDrag(evt.position, cellStep);
                            return;
                        }

                        _draggingPlacement = null;

                        // Duplo-clique rápido (<0.32s): equipa ou usa consumível direto!
                        float now = Time.unscaledTime;
                        bool isDoubleClick = string.Equals(_lastBagClickedPlacementId, capturedPlacement.PlacementId, StringComparison.OrdinalIgnoreCase)
                                             && (now - _lastBagItemClickTime) <= 0.32f;
                        _lastBagClickedPlacementId = capturedPlacement.PlacementId;
                        _lastBagItemClickTime = now;

                        if (isDoubleClick && capturedDef != null && _unit != null)
                        {
                            if (capturedDef.EquipSlot != EquipmentSlot.None && capturedDef.EquipSlot != EquipmentSlot.Backpack)
                            {
                                if (EquipmentManager.EquipItem(_unit, capturedPlacement.ItemId, _inventory, out string eqMsg))
                                {
                                    _selectedBagPlacementId = string.Empty;
                                    HideHoverComparisonTooltip();
                                    _feedback?.ShowToast(eqMsg, CombatFeedbackStyle.AchievementToast, 2.0f);
                                    _heroStage?.RefreshEquippedLoadout(_unit);
                                    RebuildLeftContent();
                                    return;
                                }
                            }
                            else if (PotionBuffSystem.IsBuffPotion(capturedPlacement.ItemId) || capturedDef.IsMedicalSupply)
                            {
                                if (TryConsumeItem(capturedPlacement.ItemId, out string useMsg))
                                {
                                    _selectedBagPlacementId = string.Empty;
                                    HideHoverComparisonTooltip();
                                    _feedback?.ShowToast(useMsg, CombatFeedbackStyle.AchievementToast, 2.0f);
                                    RebuildLeftContent();
                                    return;
                                }
                            }
                        }

                        // Clique simples: alterna seleção (mantém compatibilidade total com mover por clique)
                        if (string.Equals(_selectedBagPlacementId, capturedPlacement.PlacementId, StringComparison.OrdinalIgnoreCase))
                        {
                            _selectedBagPlacementId = string.Empty;
                        }
                        else
                        {
                            _selectedBagPlacementId = capturedPlacement.PlacementId;
                            string label = capturedDef != null
                                ? $"{capturedDef.Name} ({pw}x{ph} · {capturedDef.Weight * capturedPlacement.Quantity:F1} kg) — Arraste ou clique em outra célula!"
                                : capturedPlacement.ItemId;
                            _feedback?.ShowToast(label, CombatFeedbackStyle.AchievementToast, 1.8f);
                        }
                        RebuildLeftContent();
                    });

                    itemsOverlay.Add(itemBox);
                }

                gridWrapper.Add(itemsOverlay);
            }

            // Ghost flutuante durante o Drag-and-Drop
            _dragGhostEl = new VisualElement();
            _dragGhostEl.style.position = Position.Absolute;
            _dragGhostEl.style.display = DisplayStyle.None;
            _dragGhostEl.style.opacity = 0.85f;
            _dragGhostEl.pickingMode = PickingMode.Ignore;
            SetBorderWidth(_dragGhostEl.style, 2f);
            SetBorderColor(_dragGhostEl.style, new Color(0.25f, 0.96f, 1.0f, 1.0f));
            SetBorderRadius(_dragGhostEl.style, 4f);
            gridWrapper.Add(_dragGhostEl);

            var gridScroll = new ScrollView(ScrollViewMode.Vertical);
            gridScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            gridScroll.style.flexGrow = 0;
            gridScroll.style.flexShrink = 1;
            gridScroll.style.minHeight = 0;
            gridScroll.style.marginTop = 4;
            gridScroll.Add(gridWrapper);
            root.Add(gridScroll);

            // Barra de Ações do Item Selecionado na Bag (Mover / Equipar / Cancelar)
            var selPlacement = (_inventory?.GridPlacements != null && !string.IsNullOrEmpty(_selectedBagPlacementId))
                ? _inventory.GridPlacements.Find(x => x != null && string.Equals(x.PlacementId, _selectedBagPlacementId, StringComparison.OrdinalIgnoreCase))
                : null;
            if (selPlacement != null)
            {
                var selDef = ItemCatalog.Get(selPlacement.ItemId);
                var actionBar = new VisualElement();
                actionBar.AddToClassList("pd-card");
                actionBar.style.flexDirection = FlexDirection.Row;
                actionBar.style.justifyContent = Justify.SpaceBetween;
                actionBar.style.alignItems = Align.Center;
                actionBar.style.marginTop = 8;

                var selLbl = new Label(selDef != null
                    ? $"Selecionado: {selDef.Name} ({selPlacement.Width}x{selPlacement.Height}) · Clique em uma célula livre para mover"
                    : $"Selecionado: {selPlacement.ItemId}");
                selLbl.style.fontSize = 11;
                selLbl.style.color = new Color(0.42f, 0.94f, 1f);
                selLbl.style.flexShrink = 1;
                actionBar.Add(selLbl);

                var btnRow = new VisualElement();
                btnRow.style.flexDirection = FlexDirection.Row;
                if (selDef != null && selDef.EquipSlot != EquipmentSlot.None && _unit != null)
                {
                    var equipBtn = new Button(() =>
                    {
                        if (EquipmentManager.EquipItem(_unit, selPlacement.ItemId, _inventory, out string msg))
                        {
                            _selectedBagPlacementId = string.Empty;
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 2.0f);
                            _heroStage?.RefreshEquippedLoadout(_unit);
                            RebuildLeftContent();
                        }
                        else
                        {
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.0f);
                        }
                    }) { text = "EQUIPAR" };
                    equipBtn.AddToClassList("pd-btn-gold");
                    equipBtn.style.marginRight = 6;
                    btnRow.Add(equipBtn);
                }
                else if (selDef != null && _unit != null && (PotionBuffSystem.IsBuffPotion(selPlacement.ItemId) || selDef.IsMedicalSupply))
                {
                    var useBtn = new Button(() =>
                    {
                        if (TryConsumeItem(selPlacement.ItemId, out string msg))
                        {
                            _selectedBagPlacementId = string.Empty;
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 2.0f);
                            RebuildLeftContent();
                        }
                        else
                        {
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.0f);
                        }
                    }) { text = "USAR" };
                    useBtn.AddToClassList("pd-btn-primary");
                    useBtn.style.marginRight = 6;
                    btnRow.Add(useBtn);
                }

                var cancelBtn = new Button(() =>
                {
                    _selectedBagPlacementId = string.Empty;
                    RebuildLeftContent();
                }) { text = "DESMARCAR" };
                cancelBtn.AddToClassList("pd-btn-secondary");
                btnRow.Add(cancelBtn);

                actionBar.Add(btnRow);
                root.Add(actionBar);
            }

            // Dica de uso no hover da grade (sem texto fixo ocupando altura sob a mochila).
            gridScroll.tooltip = "Arraste para mover/trocar · Passe o mouse para comparar com o equipado · Duplo-clique para equipar/usar";
        }

        // =========================================================================
        // DRAG-AND-DROP REAL & TOOLTIP DE COMPARAÇÃO NO HOVER (GRADE 10×8)
        // =========================================================================
        private void BeginActiveBagDrag(InventoryGridPlacement placement, ItemDefinition def, VisualElement sourceBox, Vector2 pointerPos, float cellStep)
        {
            _isActivelyDragging = true;
            HideHoverComparisonTooltip();
            if (sourceBox != null) sourceBox.style.opacity = 0.35f;

            if (_dragGhostEl != null)
            {
                _dragGhostEl.Clear();
                int pw = Mathf.Max(1, placement.Width);
                int ph = Mathf.Max(1, placement.Height);
                _dragGhostEl.style.width = pw * cellStep - 2;
                _dragGhostEl.style.height = ph * cellStep - 2;
                _dragGhostEl.style.backgroundColor = new Color(0.08f, 0.18f, 0.30f, 0.88f);
                Texture2D tex = ResolveItemIconTexture(placement.ItemId);
                if (tex != null)
                {
                    var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit };
                    img.style.width = Length.Percent(100);
                    img.style.height = Length.Percent(100);
                    img.pickingMode = PickingMode.Ignore;
                    _dragGhostEl.Add(img);
                }
                _dragGhostEl.style.display = DisplayStyle.Flex;
            }
            UpdateActiveBagDrag(pointerPos, cellStep);
        }

        private void UpdateActiveBagDrag(Vector2 pointerPos, float cellStep)
        {
            if (!_isActivelyDragging || _draggingPlacement == null || _activeGridWrapper == null) return;
            Vector2 local = _activeGridWrapper.WorldToLocal(pointerPos);
            int pw = Mathf.Max(1, _draggingPlacement.Width);
            int ph = Mathf.Max(1, _draggingPlacement.Height);

            if (_dragGhostEl != null)
            {
                _dragGhostEl.style.left = local.x - (pw * cellStep * 0.5f);
                _dragGhostEl.style.top = local.y - (ph * cellStep * 0.5f);
            }

            int gx = Mathf.FloorToInt((local.x - 4f - (pw - 1) * cellStep * 0.5f) / cellStep);
            int gy = Mathf.FloorToInt((local.y - 4f - (ph - 1) * cellStep * 0.5f) / cellStep);
            gx = Mathf.Clamp(gx, 0, InventorySystem.GridColumns - pw);
            gy = Mathf.Clamp(gy, 0, InventorySystem.GridRows - ph);

            if (_dragDropPreviewEl != null && _inventory != null)
            {
                bool canDrop = _inventory.CanMoveOrSwapPreview(_draggingPlacement.PlacementId, gx, gy, out bool willSwap);
                _dragDropPreviewEl.style.left = 4f + gx * cellStep + 1f;
                _dragDropPreviewEl.style.top = 4f + gy * cellStep + 1f;
                _dragDropPreviewEl.style.width = pw * cellStep - 2f;
                _dragDropPreviewEl.style.height = ph * cellStep - 2f;
                _dragDropPreviewEl.style.display = DisplayStyle.Flex;

                if (canDrop && !willSwap)
                {
                    _dragDropPreviewEl.style.backgroundColor = new Color(0.18f, 0.88f, 0.56f, 0.28f);
                    SetBorderColor(_dragDropPreviewEl.style, new Color(0.25f, 0.98f, 0.65f, 0.95f));
                }
                else if (canDrop && willSwap)
                {
                    _dragDropPreviewEl.style.backgroundColor = new Color(0.98f, 0.78f, 0.20f, 0.30f);
                    SetBorderColor(_dragDropPreviewEl.style, new Color(1.0f, 0.86f, 0.32f, 0.98f));
                }
                else
                {
                    _dragDropPreviewEl.style.backgroundColor = new Color(0.95f, 0.20f, 0.25f, 0.30f);
                    SetBorderColor(_dragDropPreviewEl.style, new Color(1.0f, 0.32f, 0.36f, 0.95f));
                }
            }
        }

        private void FinishActiveBagDrag(Vector2 pointerPos, float cellStep)
        {
            var dragged = _draggingPlacement;
            var wrapper = _activeGridWrapper;
            CancelActiveBagDrag();
            if (dragged == null || wrapper == null || _inventory == null) return;

            Vector2 local = wrapper.WorldToLocal(pointerPos);
            int pw = Mathf.Max(1, dragged.Width);
            int ph = Mathf.Max(1, dragged.Height);
            int gx = Mathf.FloorToInt((local.x - 4f - (pw - 1) * cellStep * 0.5f) / cellStep);
            int gy = Mathf.FloorToInt((local.y - 4f - (ph - 1) * cellStep * 0.5f) / cellStep);

            if (gx == dragged.GridX && gy == dragged.GridY)
            {
                RebuildLeftContent();
                return;
            }

            if (_inventory.TryMoveOrSwapPlacement(dragged.PlacementId, gx, gy, out string swappedId))
            {
                _selectedBagPlacementId = string.Empty;
                _feedback?.ShowToast(
                    string.IsNullOrEmpty(swappedId)
                        ? $"Item movido para ({gx + 1}, {gy + 1})!"
                        : $"Itens trocados na grade ({gx + 1}, {gy + 1})!",
                    CombatFeedbackStyle.AchievementToast, 1.3f);
            }
            else
            {
                _feedback?.ShowToast("Posição bloqueada ou sem espaço para trocar!", CombatFeedbackStyle.NormalDamage, 1.3f);
            }
            RebuildLeftContent();
        }

        private void CancelActiveBagDrag()
        {
            _draggingPlacement = null;
            _isActivelyDragging = false;
            if (_dragGhostEl != null) _dragGhostEl.style.display = DisplayStyle.None;
            if (_dragDropPreviewEl != null) _dragDropPreviewEl.style.display = DisplayStyle.None;
        }

        private void ShowHoverComparisonTooltip(ItemDefinition def, int quantity, Vector2 pointerPos)
        {
            if (_overlay == null || def == null) return;
            var report = ItemHoverComparisonEngine.BuildComparison(def, _unit, quantity);
            if (report == null) return;

            if (_hoverCompareTooltip == null)
            {
                _hoverCompareTooltip = new VisualElement();
                _hoverCompareTooltip.style.position = Position.Absolute;
                _hoverCompareTooltip.style.width = 300;
                _hoverCompareTooltip.style.backgroundColor = new Color(0.04f, 0.06f, 0.11f, 0.96f);
                SetBorderWidth(_hoverCompareTooltip.style, 2f);
                SetBorderRadius(_hoverCompareTooltip.style, 6f);
                SetPadding(_hoverCompareTooltip.style, 10f);
                _hoverCompareTooltip.pickingMode = PickingMode.Ignore;
                _overlay.Add(_hoverCompareTooltip);
            }

            _hoverCompareTooltip.Clear();
            Color tierCol = GetTierHighlightColor(report.CandidateTier);
            SetBorderColor(_hoverCompareTooltip.style, tierCol);

            // Título + Tier
            var titleLbl = new Label(report.CandidateName);
            titleLbl.style.fontSize = 13;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = tierCol;
            titleLbl.style.whiteSpace = WhiteSpace.Normal;
            _hoverCompareTooltip.Add(titleLbl);

            var metaLbl = new Label($"{report.TargetSlotDisplayName}  ·  {report.TotalWeightKg:F1} kg  ·  Venda: {report.SellPriceSovereigns} Soberanos");
            metaLbl.style.fontSize = 10;
            metaLbl.style.color = new Color(0.72f, 0.80f, 0.90f);
            metaLbl.style.marginBottom = 6;
            _hoverCompareTooltip.Add(metaLbl);

            // Cabeçalho de Comparação com Item Equipado
            if (report.IsEquippable)
            {
                var eqLbl = new Label($"Equipado atual: {report.EquippedName}");
                eqLbl.style.fontSize = 10;
                eqLbl.style.color = new Color(0.85f, 0.82f, 0.68f);
                eqLbl.style.marginBottom = 4;
                _hoverCompareTooltip.Add(eqLbl);

                Color verdictCol = report.Verdict == ItemComparisonVerdict.Upgrade ? new Color(0.28f, 0.96f, 0.56f)
                    : (report.Verdict == ItemComparisonVerdict.Downgrade ? new Color(1.0f, 0.36f, 0.42f)
                    : (report.Verdict == ItemComparisonVerdict.EmptySlotEquip ? new Color(0.32f, 0.92f, 1.0f)
                    : new Color(0.95f, 0.85f, 0.45f)));

                var verdictLbl = new Label(report.VerdictLabel);
                verdictLbl.style.fontSize = 10;
                verdictLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                verdictLbl.style.color = verdictCol;
                verdictLbl.style.marginBottom = 5;
                _hoverCompareTooltip.Add(verdictLbl);

                // Linhas de comparação numérica (Verde ▲ / Vermelho ▼)
                for (int i = 0; i < report.StatLines.Count; i++)
                {
                    var line = report.StatLines[i];
                    var statLbl = new Label(line.FormattedText);
                    statLbl.style.fontSize = 11;
                    statLbl.style.unityFontStyleAndWeight = line.Direction != ItemStatComparisonDirection.Neutral ? FontStyle.Bold : FontStyle.Normal;
                    statLbl.style.color = line.Direction == ItemStatComparisonDirection.Upgrade
                        ? new Color(0.28f, 0.96f, 0.56f)
                        : (line.Direction == ItemStatComparisonDirection.Downgrade
                            ? new Color(1.0f, 0.36f, 0.42f)
                            : new Color(0.84f, 0.88f, 0.92f));
                    _hoverCompareTooltip.Add(statLbl);
                }
            }

            if (!string.IsNullOrEmpty(report.PassiveOrEffectNote))
            {
                var noteLbl = new Label(report.PassiveOrEffectNote);
                noteLbl.style.fontSize = 10;
                noteLbl.style.color = new Color(0.98f, 0.88f, 0.52f);
                noteLbl.style.whiteSpace = WhiteSpace.Normal;
                noteLbl.style.marginTop = 6;
                _hoverCompareTooltip.Add(noteLbl);
            }

            _hoverCompareTooltip.style.display = DisplayStyle.Flex;
            PositionHoverTooltip(pointerPos);
        }

        private void PositionHoverTooltip(Vector2 worldPointerPos)
        {
            if (_hoverCompareTooltip == null || _overlay == null) return;
            Vector2 local = _overlay.WorldToLocal(worldPointerPos);
            float maxX = Mathf.Max(320f, _overlay.resolvedStyle.width - 316f);
            float maxY = Mathf.Max(220f, _overlay.resolvedStyle.height - 260f);
            _hoverCompareTooltip.style.left = Mathf.Clamp(local.x + 18f, 12f, maxX);
            _hoverCompareTooltip.style.top = Mathf.Clamp(local.y - 12f, 12f, maxY);
        }

        private void HideHoverComparisonTooltip()
        {
            if (_hoverCompareTooltip != null)
                _hoverCompareTooltip.style.display = DisplayStyle.None;
        }

        private void PlayOverloadVoiceLine()
        {
            if (_voiceService != null)
            {
                _voiceService.PlayLocalizedOverweightLine(GameSettingsManager.CurrentLanguage);
            }
        }

        // =========================================================================
        // 4. ABA DE EQUIPAMENTOS (11 SLOTS REAIS) & CONSUMÍVEIS AO VIVO
        // =========================================================================
        private void BuildEquipmentView(VisualElement root)
        {
            var title = new Label("EQUIPAMENTOS DO HERÓI (11 ESPAÇOS)");
            title.AddToClassList("pd-title");
            title.style.fontSize = 16; // mesmo tamanho dos títulos das outras abas da barra
            title.style.marginBottom = 8;
            root.Add(title);

            // Barra de atributos efetivos em tempo real
            if (_unit != null)
            {
                var statsRow = new VisualElement();
                statsRow.style.flexDirection = FlexDirection.Row;
                statsRow.style.flexWrap = Wrap.Wrap;
                statsRow.style.marginTop = 4;
                statsRow.style.marginBottom = 4;
                AddStatPill(statsRow, $"HP {_unit.CurrentHp}/{_unit.MaxHp}");
                AddStatPill(statsRow, $"MP {_unit.CurrentMp}/{_unit.MaxMp}");
                AddStatPill(statsRow, $"ATQ {_unit.EffectiveAtk}");
                AddStatPill(statsRow, $"MAG {_unit.EffectiveMag}");
                AddStatPill(statsRow, $"DEF {_unit.EffectiveDef}");
                AddStatPill(statsRow, $"VEL {_unit.EffectiveSpeed}");
                root.Add(statsRow);

                var gear = GearPassiveEffectsEngine.Evaluate(_unit);
                string passiveSummary = BuildGearPassiveSummaryText(gear);
                if (!string.IsNullOrEmpty(passiveSummary))
                {
                    var passiveLbl = new Label(passiveSummary);
                    passiveLbl.style.fontSize = 11;
                    passiveLbl.style.color = new Color(0.42f, 0.94f, 0.70f);
                    passiveLbl.style.whiteSpace = WhiteSpace.Normal;
                    passiveLbl.style.marginBottom = 6;
                    root.Add(passiveLbl);
                }
            }

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.marginTop = 4;

            var slots = new[]
            {
                (EquipmentSlot.Weapon,      "Mão Direita (Arma)"),
                (EquipmentSlot.Shield,      "Mão Esquerda (Escudo / Secundária)"),
                (EquipmentSlot.Armor,       "Peitoral (Armadura)"),
                (EquipmentSlot.Headpiece,   "Cabeça (Cocar / Capacete)"),
                (EquipmentSlot.Gloves,      "Luvas / Manoplas"),
                (EquipmentSlot.LegShinKnee, "Pernas / Caneleira"),
                (EquipmentSlot.Feet,        "Botas / Pés"),
                (EquipmentSlot.Ring,        "Anel 1"),
                (EquipmentSlot.Ring2,       "Anel 2"),
                (EquipmentSlot.Necklace,    "Colar / Amuleto de Habilidade"),
                (EquipmentSlot.Pet,         "Pet Companheiro (1 Ativo)"),
            };

            foreach (var (slot, label) in slots)
            {
                string equippedId = _unit != null ? EquipmentManager.GetEquippedItemId(_unit, slot) : null;
                var def = !string.IsNullOrEmpty(equippedId) ? ItemCatalog.Get(equippedId) : null;
                string displayName = def != null ? def.Name : (string.IsNullOrEmpty(equippedId) ? "— vazio —" : equippedId);
                string bonusLine = def != null ? BuildItemShortBonusText(def) : "";

                var row = new VisualElement();
                row.AddToClassList("pd-attr-row");
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 4;

                Texture2D tex = ResolveItemIconTexture(equippedId);
                var thumb = new VisualElement();
                thumb.style.width = 38;
                thumb.style.height = 38;
                thumb.style.marginRight = 10;
                thumb.style.flexShrink = 0;
                thumb.style.position = Position.Relative;
                SetBorderWidth(thumb.style, 1);
                SetBorderColor(thumb.style, new Color(0.85f, 0.72f, 0.32f, 0.75f));
                SetBorderRadius(thumb.style, 4);
                if (tex != null)
                {
                    var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit };
                    img.style.width = Length.Percent(100);
                    img.style.height = Length.Percent(100);
                    thumb.Add(img);
                    ApplyTierHighlightStyling(thumb, def, showTierPill: def != null && def.EquipSlot == EquipmentSlot.Necklace);
                    if (def != null)
                        TryAttachSkillNecklaceBadge(thumb, def, badgeSize: 15);
                }
                else
                {
                    thumb.style.backgroundColor = new Color(0.08f, 0.12f, 0.22f, 0.9f);
                }
                row.Add(thumb);

                var info = new VisualElement();
                info.style.flexGrow = 1;
                info.style.flexShrink = 1;

                var slotLbl = new Label(label);
                slotLbl.AddToClassList("pd-attr-name");
                slotLbl.style.fontSize = 10;
                slotLbl.style.color = new Color(0.62f, 0.78f, 0.92f);

                var itemLbl = new Label(displayName);
                itemLbl.style.fontSize = 12;
                itemLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                itemLbl.style.color = string.IsNullOrEmpty(equippedId)
                    ? new Color(0.50f, 0.54f, 0.62f)
                    : (def != null ? GetTierHighlightColor(def.RarityTier) : new Color(0.95f, 0.92f, 0.75f));

                info.Add(slotLbl);
                info.Add(itemLbl);
                if (!string.IsNullOrEmpty(bonusLine))
                {
                    var bonusLbl = new Label(bonusLine);
                    bonusLbl.style.fontSize = 10;
                    bonusLbl.style.color = new Color(0.75f, 0.88f, 0.82f);
                    bonusLbl.style.whiteSpace = WhiteSpace.Normal;
                    info.Add(bonusLbl);
                }

                // Slots de Gema (0→5) integrados diretamente em cada equipamento equipado
                if (_unit != null && !string.IsNullOrEmpty(equippedId))
                {
                    int maxGemSlots = GemSocketManager.GetMaxPossibleSlotCount(_unit, slot);
                    int unlockedGemSlots = GemSocketManager.GetUnlockedSlotCount(_unit, slot);
                    if (maxGemSlots > 0)
                    {
                        var gemStrip = BuildEquipmentGemSocketStrip(slot, unlockedGemSlots, maxGemSlots);
                        info.Add(gemStrip);
                    }
                }
                row.Add(info);

                if (!string.IsNullOrEmpty(equippedId) && _unit != null && _inventory != null)
                {
                    var capturedSlot = slot;
                    var unequipBtn = new Button(() =>
                    {
                        if (EquipmentManager.UnequipSlot(_unit, capturedSlot, _inventory, out string msg))
                        {
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 1.8f);
                            _heroStage?.RefreshEquippedLoadout(_unit);
                            RefreshActiveTabContent();
                        }
                        else
                        {
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 1.8f);
                        }
                    }) { text = "DESEQUIPAR" };
                    unequipBtn.AddToClassList("pd-btn-secondary");
                    unequipBtn.style.fontSize = 10;
                    unequipBtn.style.flexShrink = 0;
                    row.Add(unequipBtn);
                }

                scroll.Add(row);
            }

            // Seção de troca rápida: equipamentos disponíveis no inventário 10x8
            if (_inventory?.GridPlacements != null && _unit != null)
            {
                var equippableItems = new List<(string itemId, ItemDefinition def, int qty)>();
                var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in _inventory.GridPlacements)
                {
                    if (p == null || string.IsNullOrEmpty(p.ItemId) || p.Quantity <= 0) continue;
                    if (!seenIds.Add(p.ItemId)) continue;
                    var def = ItemCatalog.Get(p.ItemId);
                    if (def == null || def.EquipSlot == EquipmentSlot.None || def.EquipSlot == EquipmentSlot.Backpack) continue;
                    equippableItems.Add((p.ItemId, def, _inventory.GetCount(p.ItemId)));
                }

                if (equippableItems.Count > 0)
                {
                    var invHeader = new Label($"EQUIPÁVEIS NA BOLSA ({equippableItems.Count})");
                    invHeader.AddToClassList("pd-subtitle");
                    invHeader.style.color = new Color(0.98f, 0.85f, 0.36f);
                    invHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
                    invHeader.style.marginTop = 10;
                    invHeader.style.marginBottom = 4;
                    scroll.Add(invHeader);

                    foreach (var (itemId, def, qty) in equippableItems)
                    {
                        var bagRow = new VisualElement();
                        bagRow.AddToClassList("pd-attr-row");
                        bagRow.style.flexDirection = FlexDirection.Row;
                        bagRow.style.alignItems = Align.Center;
                        bagRow.style.marginBottom = 3;

                        Texture2D bTex = ResolveItemIconTexture(itemId);
                        var bThumb = new VisualElement();
                        bThumb.style.width = 32;
                        bThumb.style.height = 32;
                        bThumb.style.marginRight = 8;
                        bThumb.style.flexShrink = 0;
                        bThumb.style.position = Position.Relative;
                        SetBorderWidth(bThumb.style, 1);
                        SetBorderRadius(bThumb.style, 4);
                        if (bTex != null)
                        {
                            var bImg = new Image { image = bTex, scaleMode = ScaleMode.ScaleToFit };
                            bImg.style.width = Length.Percent(100);
                            bImg.style.height = Length.Percent(100);
                            bThumb.Add(bImg);
                        }
                        ApplyTierHighlightStyling(bThumb, def, showTierPill: true);
                        TryAttachSkillNecklaceBadge(bThumb, def, badgeSize: 13);
                        bagRow.Add(bThumb);

                        var bInfo = new VisualElement();
                        bInfo.style.flexGrow = 1;
                        bInfo.style.flexShrink = 1;
                        var bName = new Label($"{def.Name}" + (qty > 1 ? $" x{qty}" : ""));
                        bName.style.fontSize = 11;
                        bName.style.unityFontStyleAndWeight = FontStyle.Bold;
                        bName.style.color = GetTierHighlightColor(def.RarityTier);
                        var bMeta = new Label($"{EquipmentManager.GetSlotDisplayName(def.EquipSlot)} · {BuildItemShortBonusText(def)}");
                        bMeta.style.fontSize = 10;
                        bMeta.style.color = new Color(0.72f, 0.84f, 0.92f);
                        bMeta.style.whiteSpace = WhiteSpace.Normal;
                        bInfo.Add(bName);
                        bInfo.Add(bMeta);
                        bagRow.Add(bInfo);

                        string capturedItemId = itemId;
                        var eqBtn = new Button(() =>
                        {
                            if (EquipmentManager.EquipItem(_unit, capturedItemId, _inventory, out string msg))
                            {
                                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 2.0f);
                                _heroStage?.RefreshEquippedLoadout(_unit);
                                RefreshActiveTabContent();
                            }
                            else
                            {
                                _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.0f);
                            }
                        }) { text = "EQUIPAR" };
                        eqBtn.AddToClassList("pd-btn-gold");
                        eqBtn.style.fontSize = 10;
                        eqBtn.style.flexShrink = 0;
                        bagRow.Add(eqBtn);

                        scroll.Add(bagRow);
                    }
                }
            }

            // Seção de Gemas na Bolsa (Seleção para Engaste + Fusão 3× → Tier+1)
            BuildGemInventoryAndFusionSection(scroll);

            root.Add(scroll);
        }

        private string ResolveSelectedGemIdInInventory()
        {
            if (_inventory == null) return null;
            if (!string.IsNullOrEmpty(_selectedGemIdForSocket) && _inventory.GetCount(_selectedGemIdForSocket) > 0)
                return _selectedGemIdForSocket;

            if (_inventory.Stacks != null)
            {
                for (int i = 0; i < _inventory.Stacks.Count; i++)
                {
                    var st = _inventory.Stacks[i];
                    if (st != null && st.Quantity > 0 && GemSocketManager.IsGem(st.ItemId))
                    {
                        _selectedGemIdForSocket = st.ItemId;
                        return st.ItemId;
                    }
                }
            }
            return null;
        }

        private VisualElement BuildEquipmentGemSocketStrip(EquipmentSlot slot, int unlockedSlots, int maxSlots)
        {
            var strip = new VisualElement();
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.flexWrap = Wrap.Wrap;
            strip.style.alignItems = Align.Center;
            strip.style.marginTop = 4;

            var prefix = new Label($"Gemas ({unlockedSlots}/{maxSlots}):");
            prefix.style.fontSize = 9;
            prefix.style.color = new Color(0.68f, 0.84f, 0.96f);
            prefix.style.marginRight = 5;
            strip.Add(prefix);

            for (int idx = 0; idx < maxSlots; idx++)
            {
                int capturedIdx = idx;
                EquipmentSlot capturedSlot = slot;

                if (idx >= unlockedSlots)
                {
                    int reqLv = GemSocketManager.GetNextUnlockLevelForUniqueWeaponSocket(idx);
                    var lockPill = new Label($"🔒 Nv.{reqLv}");
                    lockPill.style.fontSize = 9;
                    lockPill.style.color = new Color(0.62f, 0.56f, 0.42f);
                    lockPill.style.backgroundColor = new Color(0.10f, 0.11f, 0.16f, 0.85f);
                    SetBorderWidth(lockPill.style, 1);
                    SetBorderColor(lockPill.style, new Color(0.42f, 0.36f, 0.24f, 0.65f));
                    SetBorderRadius(lockPill.style, 4);
                    lockPill.style.paddingLeft = 5;
                    lockPill.style.paddingRight = 5;
                    lockPill.style.paddingTop = 1;
                    lockPill.style.paddingBottom = 1;
                    lockPill.style.marginRight = 4;
                    lockPill.style.marginBottom = 2;
                    strip.Add(lockPill);
                    continue;
                }

                string socketedId = GemSocketManager.GetSocketedGemId(_unit, slot, idx);
                if (!string.IsNullOrEmpty(socketedId))
                {
                    var gemDef = ItemCatalog.Get(socketedId);
                    GemSocketManager.TryParseGemId(socketedId, out var fam, out int tier);
                    Color tierColor = gemDef != null ? GetTierHighlightColor(gemDef.RarityTier) : new Color(0.45f, 0.92f, 1f);

                    var removeBtn = new Button(() =>
                    {
                        if (GemSocketManager.UnsocketGem(_unit, capturedSlot, capturedIdx, _inventory, out string msg))
                        {
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 1.8f);
                            RefreshActiveTabContent();
                        }
                        else
                        {
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 1.8f);
                        }
                    }) { text = $"◆ {GemSocketCatalog.GetFamilyDisplayName(fam)} T{tier} ✕" };
                    removeBtn.style.fontSize = 9;
                    removeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                    removeBtn.style.color = tierColor;
                    removeBtn.style.backgroundColor = new Color(tierColor.r * 0.18f, tierColor.g * 0.18f, tierColor.b * 0.18f, 0.92f);
                    SetBorderWidth(removeBtn.style, 1);
                    SetBorderColor(removeBtn.style, tierColor);
                    SetBorderRadius(removeBtn.style, 4);
                    removeBtn.style.paddingLeft = 6;
                    removeBtn.style.paddingRight = 6;
                    removeBtn.style.paddingTop = 2;
                    removeBtn.style.paddingBottom = 2;
                    removeBtn.style.marginRight = 4;
                    removeBtn.style.marginBottom = 2;
                    removeBtn.tooltip = gemDef != null ? GemSocketManager.BuildGemShortBonusText(gemDef) : socketedId;
                    strip.Add(removeBtn);
                }
                else
                {
                    var addBtn = new Button(() =>
                    {
                        string targetGem = ResolveSelectedGemIdInInventory();
                        if (string.IsNullOrEmpty(targetGem))
                        {
                            _feedback?.ShowToast("Nenhuma Gema na bolsa! Encontre gemas em Baús do Tesouro ou batalhas.", CombatFeedbackStyle.NormalDamage, 2.0f);
                            return;
                        }
                        if (GemSocketManager.SocketGem(_unit, capturedSlot, capturedIdx, targetGem, _inventory, out string msg))
                        {
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 2.0f);
                            RefreshActiveTabContent();
                        }
                        else
                        {
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.0f);
                        }
                    }) { text = $"○ #{idx + 1} +Engastar" };
                    addBtn.style.fontSize = 9;
                    addBtn.style.color = new Color(0.50f, 0.90f, 1f);
                    addBtn.style.backgroundColor = new Color(0.06f, 0.14f, 0.22f, 0.85f);
                    SetBorderWidth(addBtn.style, 1);
                    SetBorderColor(addBtn.style, new Color(0.28f, 0.72f, 0.92f, 0.75f));
                    SetBorderRadius(addBtn.style, 4);
                    addBtn.style.paddingLeft = 6;
                    addBtn.style.paddingRight = 6;
                    addBtn.style.paddingTop = 2;
                    addBtn.style.paddingBottom = 2;
                    addBtn.style.marginRight = 4;
                    addBtn.style.marginBottom = 2;
                    strip.Add(addBtn);
                }
            }

            return strip;
        }

        private void BuildGemInventoryAndFusionSection(VisualElement parent)
        {
            if (_inventory == null || _inventory.Stacks == null) return;

            var gems = new List<(string itemId, ItemDefinition def, int qty, int tier)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _inventory.Stacks.Count; i++)
            {
                var st = _inventory.Stacks[i];
                if (st == null || st.Quantity <= 0 || !GemSocketManager.TryParseGemId(st.ItemId, out _, out int tier)) continue;
                if (!seen.Add(st.ItemId)) continue;
                var def = ItemCatalog.Get(st.ItemId);
                if (def != null)
                    gems.Add((st.ItemId, def, _inventory.GetCount(st.ItemId), tier));
            }

            if (gems.Count == 0) return;

            string activeGemId = ResolveSelectedGemIdInInventory();
            gems.Sort((a, b) => b.tier != a.tier ? b.tier.CompareTo(a.tier) : string.CompareOrdinal(a.itemId, b.itemId));

            var header = new Label($"✦ GEMAS / RUNAS NA BOLSA & COMBINAÇÃO 2→1 ({gems.Count} tipos · {_inventory.Gold} Soberanos)");
            header.AddToClassList("pd-subtitle");
            header.style.color = new Color(0.45f, 0.94f, 1.00f);
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.marginTop = 10;
            header.style.marginBottom = 4;
            parent.Add(header);

            foreach (var (gemId, def, qty, tier) in gems)
            {
                bool isActive = string.Equals(activeGemId, gemId, StringComparison.OrdinalIgnoreCase);
                var row = new VisualElement();
                row.AddToClassList("pd-attr-row");
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 3;
                if (isActive)
                {
                    SetBorderWidth(row.style, 1.5f);
                    SetBorderColor(row.style, new Color(0.32f, 0.95f, 1f, 0.90f));
                }

                Texture2D gTex = ResolveItemIconTexture(gemId);
                var gThumb = new VisualElement();
                gThumb.style.width = 30;
                gThumb.style.height = 30;
                gThumb.style.marginRight = 8;
                gThumb.style.flexShrink = 0;
                gThumb.style.position = Position.Relative;
                SetBorderWidth(gThumb.style, 1);
                SetBorderRadius(gThumb.style, 4);
                if (gTex != null)
                {
                    var gImg = new Image { image = gTex, scaleMode = ScaleMode.ScaleToFit };
                    gImg.style.width = Length.Percent(100);
                    gImg.style.height = Length.Percent(100);
                    gThumb.Add(gImg);
                }
                ApplyTierHighlightStyling(gThumb, def, showTierPill: true);
                row.Add(gThumb);

                var gInfo = new VisualElement();
                gInfo.style.flexGrow = 1;
                gInfo.style.flexShrink = 1;
                var gName = new Label($"{def.Name}  x{qty}");
                gName.style.fontSize = 11;
                gName.style.unityFontStyleAndWeight = FontStyle.Bold;
                gName.style.color = GetTierHighlightColor(def.RarityTier);
                var gStats = new Label(GemSocketManager.BuildGemShortBonusText(def));
                gStats.style.fontSize = 10;
                gStats.style.color = new Color(0.75f, 0.88f, 0.96f);
                gStats.style.whiteSpace = WhiteSpace.Normal;
                gInfo.Add(gName);
                gInfo.Add(gStats);
                row.Add(gInfo);

                string capturedGemId = gemId;
                var selectBtn = new Button(() =>
                {
                    _selectedGemIdForSocket = capturedGemId;
                    _feedback?.ShowToast($"Gema ativa para engaste: {def.Name}", CombatFeedbackStyle.AchievementToast, 1.5f);
                    RefreshActiveTabContent();
                }) { text = isActive ? "✓ ATIVA" : "USAR" };
                selectBtn.AddToClassList(isActive ? "pd-btn-primary" : "pd-btn-secondary");
                selectBtn.style.fontSize = 9;
                selectBtn.style.marginRight = 4;
                selectBtn.style.flexShrink = 0;
                row.Add(selectBtn);

                if (qty >= GemSocketManager.FusionRequiredCount && tier < GemSocketCatalog.TierCount)
                {
                    int sovereignCost = GemSocketManager.GetFusionSovereignCost(tier);
                    int chancePct = GemSocketManager.GetFusionSuccessChancePercent(tier);
                    var fuseBtn = new Button(() =>
                    {
                        var outcome = GemSocketManager.TryFuseTwoGems(capturedGemId, _inventory, out string upgradedId, out string msg);
                        if (outcome == GemFusionOutcome.Succeeded)
                        {
                            _selectedGemIdForSocket = upgradedId;
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 2.4f);
                            RefreshActiveTabContent();
                        }
                        else if (outcome == GemFusionOutcome.Failed)
                        {
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.6f);
                            RefreshActiveTabContent();
                        }
                        else
                        {
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.0f);
                        }
                    }) { text = $"COMBINAR 2→1 · {chancePct}% ({sovereignCost} Sob.)" };
                    fuseBtn.AddToClassList("pd-btn-gold");
                    fuseBtn.style.fontSize = 9;
                    fuseBtn.style.flexShrink = 0;
                    row.Add(fuseBtn);
                }

                parent.Add(row);
            }
        }

        private void BuildConsumablesView(VisualElement root)
        {
            var title = new Label("POÇÕES & CONSUMÍVEIS RÁPIDOS");
            title.AddToClassList("pd-title");
            title.style.fontSize = 16; // mesmo tamanho dos títulos das outras abas da barra
            title.style.marginBottom = 8;
            root.Add(title);

            // Status atual do herói + capacidade da Mochila Médica
            if (_unit != null)
            {
                var statusRow = new VisualElement();
                statusRow.style.flexDirection = FlexDirection.Row;
                statusRow.style.flexWrap = Wrap.Wrap;
                statusRow.style.marginTop = 4;
                statusRow.style.marginBottom = 6;

                AddStatPill(statusRow, $"HP: {_unit.CurrentHp}/{_unit.MaxHp}");
                AddStatPill(statusRow, $"MP: {_unit.CurrentMp}/{_unit.MaxMp}");
                if (_backpack != null)
                    AddStatPill(statusRow, $"Mochila Médica T{_backpack.Tier}: {_backpack.UsedCount}/{_backpack.Capacity}");

                if (_unit.Statuses != null && _unit.Statuses.Count > 0)
                {
                    var activeNames = new List<string>();
                    foreach (var st in _unit.Statuses)
                        if (st != null && st.RemainingSeconds > 0f)
                            activeNames.Add(StatusNamePt(st.Type));
                    if (activeNames.Count > 0)
                        AddStatPill(statusRow, $"Efeitos: {string.Join(", ", activeNames)}");
                }
                root.Add(statusRow);
            }

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.marginTop = 4;

            bool anyItem = false;

            // 1. Itens armazenados na Mochila Médica
            if (_backpack?.StoredItems != null)
            {
                foreach (var stack in _backpack.StoredItems)
                {
                    if (stack == null || string.IsNullOrEmpty(stack.ItemId) || stack.Quantity <= 0) continue;
                    anyItem = true;
                    AddConsumableRow(scroll, stack.ItemId, stack.Quantity, sourceTag: "Mochila");
                }
            }

            // 2. Poções de Buff e Suprimentos Médicos no Inventário 10x8
            if (_inventory?.GridPlacements != null)
            {
                var invCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in _inventory.GridPlacements)
                {
                    if (p == null || string.IsNullOrEmpty(p.ItemId) || p.Quantity <= 0) continue;
                    var def = ItemCatalog.Get(p.ItemId);
                    bool isUsable = PotionBuffSystem.IsBuffPotion(p.ItemId) || (def != null && def.IsMedicalSupply);
                    if (!isUsable) continue;
                    invCounts[p.ItemId] = invCounts.TryGetValue(p.ItemId, out int cur) ? cur + p.Quantity : p.Quantity;
                }

                foreach (var kvp in invCounts)
                {
                    anyItem = true;
                    AddConsumableRow(scroll, kvp.Key, kvp.Value, sourceTag: "Bolsa");
                }
            }

            if (!anyItem)
            {
                var emptyCard = new VisualElement();
                emptyCard.AddToClassList("pd-card");
                emptyCard.style.marginTop = 10;
                var emptyLbl = new Label("Nenhuma poção ou suprimento médico disponível na Mochila Médica ou no Inventário.");
                emptyLbl.style.color = new Color(0.68f, 0.74f, 0.82f);
                emptyLbl.style.fontSize = 12;
                emptyLbl.style.whiteSpace = WhiteSpace.Normal;
                emptyCard.Add(emptyLbl);
                scroll.Add(emptyCard);
            }

            root.Add(scroll);
        }

        private void AddConsumableRow(VisualElement parent, string itemId, int qty, string sourceTag)
        {
            var def = ItemCatalog.Get(itemId);
            var row = new VisualElement();
            row.AddToClassList("pd-attr-row");
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 4;

            Texture2D tex = ResolveItemIconTexture(itemId);
            var thumb = new VisualElement();
            thumb.style.width = 36;
            thumb.style.height = 36;
            thumb.style.marginRight = 8;
            thumb.style.flexShrink = 0;
            SetBorderWidth(thumb.style, 1);
            SetBorderColor(thumb.style, new Color(0.42f, 0.94f, 0.60f, 0.85f));
            SetBorderRadius(thumb.style, 4);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                thumb.Add(img);
            }
            else
            {
                thumb.style.backgroundColor = new Color(0.08f, 0.16f, 0.12f, 0.9f);
            }
            row.Add(thumb);

            var info = new VisualElement();
            info.style.flexGrow = 1;
            info.style.flexShrink = 1;

            var nameLbl = new Label($"{(def != null ? def.Name : itemId)} [{sourceTag}]");
            nameLbl.style.fontSize = 12;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = new Color(0.95f, 0.98f, 0.82f);

            string descText = def != null && !string.IsNullOrEmpty(def.Description)
                ? def.Description
                : BuildConsumableEffectFallback(def);
            var descLbl = new Label(descText);
            descLbl.style.fontSize = 10;
            descLbl.style.color = new Color(0.70f, 0.84f, 0.74f);
            descLbl.style.whiteSpace = WhiteSpace.Normal;

            info.Add(nameLbl);
            info.Add(descLbl);
            row.Add(info);

            var qtyLbl = new Label($"x{qty}");
            qtyLbl.style.fontSize = 13;
            qtyLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            qtyLbl.style.color = new Color(1f, 0.92f, 0.45f);
            qtyLbl.style.marginRight = 8;
            qtyLbl.style.flexShrink = 0;
            row.Add(qtyLbl);

            if (_unit != null)
            {
                string capturedId = itemId;
                var useBtn = new Button(() =>
                {
                    bool ok = TryConsumeItem(capturedId, out string msg);
                    _feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                    if (ok) RefreshActiveTabContent();
                }) { text = "USAR" };
                useBtn.AddToClassList("pd-btn-primary");
                useBtn.style.fontSize = 10;
                useBtn.style.flexShrink = 0;
                row.Add(useBtn);
            }

            parent.Add(row);
        }

        private bool TryConsumeItem(string itemId, out string msg)
        {
            if (_unit == null)
            {
                msg = "Nenhum herói selecionado.";
                return false;
            }
            if (PotionBuffSystem.IsBuffPotion(itemId))
                return PotionBuffSystem.DrinkBuffPotion(_unit, itemId, _backpack, _inventory, out msg);

            return ConsumableAndFoodRules.UseMedicalItem(itemId, _unit, _backpack, _inventory, requireBackpackOnly: false, out msg);
        }

        private static string BuildConsumableEffectFallback(ItemDefinition def)
        {
            if (def == null) return "";
            var sb = new System.Text.StringBuilder();
            if (def.HealHp > 0) sb.Append($"+{def.HealHp} HP  ");
            if (def.RestoreMp > 0) sb.Append($"+{def.RestoreMp} MP  ");
            if (def.CtBoost > 0f) sb.Append($"+{def.CtBoost:0} CT  ");
            return sb.ToString().Trim();
        }

        private static string BuildItemShortBonusText(ItemDefinition def)
        {
            if (def == null) return "";
            var sb = new System.Text.StringBuilder();
            if (def.BonusAtk != 0) sb.Append($"ATQ +{def.BonusAtk}  ");
            if (def.BonusMag != 0) sb.Append($"MAG +{def.BonusMag}  ");
            if (def.BonusDef != 0) sb.Append($"DEF +{def.BonusDef}  ");
            if (def.BonusMDef != 0) sb.Append($"DEF.M +{def.BonusMDef}  ");
            if (def.BonusSpeed != 0) sb.Append($"VEL +{def.BonusSpeed}  ");
            if (def.BonusMaxHp != 0) sb.Append($"HP +{def.BonusMaxHp}  ");
            if (def.BonusMaxMp != 0) sb.Append($"MP +{def.BonusMaxMp}  ");
            if (def.BonusAttackSpeedPercent > 0f) sb.Append($"VEL.ATQ +{(int)Math.Round(def.BonusAttackSpeedPercent * 100f)}%  ");
            if (def.BonusElementalResistPercent > 0f) sb.Append($"Res. Elem. +{(int)Math.Round(def.BonusElementalResistPercent * 100f)}%  ");
            if (def.BonusDebuffResistPercent > 0f) sb.Append($"Res. Efeitos +{(int)Math.Round(def.BonusDebuffResistPercent * 100f)}%  ");
            if (def.BoostedSkillPowerBonusPercent > 0f) sb.Append($"Habilidade +{(int)Math.Round(def.BoostedSkillPowerBonusPercent * 100f)}%  ");
            if (!string.IsNullOrEmpty(def.UniqueArmorAbilityName)) sb.Append($"✦ {def.UniqueArmorAbilityName}");
            return sb.ToString().Trim();
        }

        private static string BuildGearPassiveSummaryText(GearPassiveSummary g)
        {
            if (g == null) return "";
            var parts = new System.Text.StringBuilder();
            if (g.PhysicalDamageTakenMult < 0.999f) parts.Append($"Dano Físico -{(int)Math.Round((1f - g.PhysicalDamageTakenMult) * 100f)}%  ");
            if (g.AllDamageTakenMult < 0.999f) parts.Append($"Dano Total -{(int)Math.Round((1f - g.AllDamageTakenMult) * 100f)}%  ");
            if (g.PhysicalDamageBonusPercent > 0f) parts.Append($"ATQ +{(int)Math.Round(g.PhysicalDamageBonusPercent * 100f)}%  ");
            if (g.MagicalDamageBonusPercent > 0f) parts.Append($"MAG +{(int)Math.Round(g.MagicalDamageBonusPercent * 100f)}%  ");
            if (g.CritDamageBonusPercent > 0f) parts.Append($"Crít +{(int)Math.Round(g.CritDamageBonusPercent * 100f)}%  ");
            if (g.BonusAttackSpeedPercent > 0f) parts.Append($"VEL.ATQ +{(int)Math.Round(g.BonusAttackSpeedPercent * 100f)}%  ");
            if (g.AllElementalResistPercent > 0f) parts.Append($"Res. Elem. +{(int)Math.Round(g.AllElementalResistPercent * 100f)}%  ");
            if (g.DebuffResistPercent > 0f) parts.Append($"Res. Efeitos +{(int)Math.Round(g.DebuffResistPercent * 100f)}%  ");
            if (g.FlatHpRegenPerRound > 0) parts.Append($"Regeneração +{g.FlatHpRegenPerRound} HP/turno  ");
            if (g.PercentHpRegenPerRound > 0f) parts.Append($"Regeneração +{(int)Math.Round(g.PercentHpRegenPerRound * 100f)}% HP/turno  ");
            if (g.PercentMpRegenPerRound > 0f) parts.Append($"Regeneração +{(int)Math.Round(g.PercentMpRegenPerRound * 100f)}% MP/turno  ");
            if (g.ReflectMeleePercent > 0f) parts.Append($"Reflete Corpo a Corpo {(int)Math.Round(g.ReflectMeleePercent * 100f)}%  ");
            if (g.ReflectAllPercent > 0f) parts.Append($"Reflete Tudo {(int)Math.Round(g.ReflectAllPercent * 100f)}%  ");
            if (g.StartsWithShield) parts.Append("Escudo ✦  ");
            if (g.StartsWithProtect) parts.Append("Campo Físico ✦  ");
            if (g.StartsWithShell) parts.Append("Campo Arcano ✦  ");
            if (g.StartsWithReraise) parts.Append("Backup Vital ✦  ");
            if (g.StartsWithHaste) parts.Append("Aceleração ✦  ");
            if (g.ImmuneKnockback) parts.Append("Imune a Repulsão  ");
            if (g.ImmunePetrifyOrDoom) parts.Append("Imune a Cristalização/Sentença  ");
            if (g.ImmuneSlowOrStop) parts.Append("Imune a Desaceleração/Estase  ");
            if (g.DoubleActionEchoChance > 0f) parts.Append($"Pulso Duplo {(int)Math.Round(g.DoubleActionEchoChance * 100f)}%  ");
            if (g.MpCostDiscountPercent > 0f) parts.Append($"Custo MP -{(int)Math.Round(g.MpCostDiscountPercent * 100f)}%  ");
            return parts.Length > 0 ? $"⚙ Passivas Ativas: {parts.ToString().Trim()}" : "";
        }

        private static readonly Dictionary<string, Texture2D> ItemIconCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        public static Texture2D ResolveItemIconTexture(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            if (ItemIconCache.TryGetValue(itemId, out var cached)) return cached;

            Texture2D tex = Resources.Load<Texture2D>($"Textures/UI/Items/{itemId}")
                ?? Resources.Load<Texture2D>($"Textures/UI/Items/Amulets/{itemId}")
                ?? Resources.Load<Texture2D>($"Textures/Items/{itemId}")
                ?? Resources.Load<Texture2D>($"Textures/UI/Potions/{itemId}")
                ?? Resources.Load<Texture2D>($"Textures/HUD/icon_{itemId}"); // res_metals / res_minerals / res_organic
            if (tex == null)
            {
                var def = ItemCatalog.Get(itemId);
                if (def != null && !string.IsNullOrEmpty(def.ThumbnailResourcePath))
                    tex = Resources.Load<Texture2D>(def.ThumbnailResourcePath);

                // Usa automaticamente a miniatura 3D renderizada da arma/escudo vinculada em ResourceModelPath!
                if (tex == null && def != null && !string.IsNullOrEmpty(def.ResourceModelPath))
                {
                    string modelPath = def.ResourceModelPath.Replace("\\", "/");
                    int slash = modelPath.LastIndexOf('/');
                    string baseName = slash >= 0 ? modelPath.Substring(slash + 1) : modelPath;
                    if (baseName.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                        baseName = baseName.Substring(0, baseName.Length - 4);
                    tex = Resources.Load<Texture2D>($"Textures/UI/Items/{baseName}");
                }

                if (tex == null && itemId.StartsWith("neck_", StringComparison.OrdinalIgnoreCase))
                {
                    // Todos os Tiers (T1..T6) de cada colar de skill compartilham a arte única do T6!
                    int tIdx = itemId.LastIndexOf("_t", StringComparison.OrdinalIgnoreCase);
                    if (tIdx > 5)
                    {
                        string skillPart = itemId.Substring(5, tIdx - 5);
                        string amuletPath = TieredGearAndJewelrySystem.ResolveSkillAmuletTexturePath(skillPart);
                        tex = Resources.Load<Texture2D>(amuletPath);
                    }
                    if (tex == null)
                        tex = Resources.Load<Texture2D>("Textures/UI/Items/neck_skill_t6")
                           ?? Resources.Load<Texture2D>("Textures/UI/Items/col_t6_medalhao_borboleta_anu");
                }

                if (tex == null)
                {
                    string fallbackIcon = ResolveEquipmentCategoryFallbackIcon(itemId, def);
                    if (!string.IsNullOrEmpty(fallbackIcon))
                        tex = Resources.Load<Texture2D>($"Textures/UI/Items/{fallbackIcon}");
                }
            }
            ItemIconCache[itemId] = tex;
            return tex;
        }

        private static string ResolveEquipmentCategoryFallbackIcon(string itemId, ItemDefinition def)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            string low = itemId.ToLowerInvariant();

            if (low.StartsWith("anl_t1")) return "ring_prot_t1";
            if (low.StartsWith("gem_rubi_")) return "frag_03_energia";
            if (low.StartsWith("gem_safira_")) return "frag_04_mente";
            if (low.StartsWith("gem_esmeralda_")) return "frag_06_espaco";
            if (low.StartsWith("gem_diamante_")) return "ore_crystal";
            if (low.StartsWith("gem_ametista_")) return "frag_05_tempo";
            if (low.StartsWith("gem_opala_")) return "frag_07_convergencia";
            if (low.StartsWith("anl_t2")) return "ring_prot_t2";
            if (low.StartsWith("anl_t3")) return "ring_prot_t3";
            if (low.StartsWith("anl_t4")) return "ring_prot_t4";
            if (low.StartsWith("anl_t5")) return "ring_prot_t5";
            if (low.StartsWith("anl_t6")) return "ring_prot_t6";

            if (low.StartsWith("arm_t1")) return "eq_t1_md_explorador";
            if (low.StartsWith("arm_t2")) return "eq_t2_hv_colosso";
            if (low.StartsWith("arm_t3")) return "eq_t3_md_arconte";
            if (low.StartsWith("arm_t4")) return "eq_t4_hv_tita_solar";
            if (low.StartsWith("arm_t5")) return "eq_t5_md_infinito";
            if (low.StartsWith("arm_t6")) return "eq_t6_md_borboleta";

            if (low.StartsWith("bot_")) return "eq_feet_boots";
            if (low.StartsWith("cal_")) return "eq_leg_greaves";
            if (low.StartsWith("elm_")) return "eq_head_cocar_tech";
            if (low.StartsWith("luv_")) return (low.Contains("_t4") || low.Contains("_t5") || low.Contains("_t6")) ? "wpn_t4_luva_lendaria" : "eq_arm_vambrace";
            if (low.StartsWith("esc_")) return low.Contains("_t6") ? "eq_ultra_escudo_nacar" : (low.Contains("_t4") ? "eq_t4_escudo_lendario" : "eq_shield_aegis");

            if (low.StartsWith("w1m_")) return low.Contains("_t1") ? "eq_sword_iron" : (low.Contains("_t4") ? "wpn_t4_espada_1m" : "eq_plasmablade");
            if (low.StartsWith("w1r_")) return low.Contains("orbe") ? "eq_antimatter_orb" : (low.Contains("grimorio") ? "eq_spellbook_void" : "eq_dual_pistols");
            if (low.StartsWith("w2m_")) return low.Contains("machado") ? "eq_axe_plasma" : (low.Contains("alabarda") ? "wpn_t4_lanca_lendaria" : (low.Contains("vazio") ? "void_greatsword" : "wpn_t4_espada_2m"));
            if (low.StartsWith("w2r_")) return low.Contains("cajado") ? (low.Contains("_t4") ? "wpn_t4_cajado_lendario" : "eq_aetherstaff") : (low.Contains("rifle") ? "eq_rifle_pulse" : "eq_bow_cosmic");

            if (low.StartsWith("ship_wpn_")) return "wpn_t4_rifle_lendario";
            if (low.StartsWith("ship_arm_")) return "eq_t4_escudo_lendario";
            if (low.StartsWith("ship_mod_")) return "item_warp_fuel";

            if (def != null && def.EquipSlot != EquipmentSlot.None)
            {
                switch (def.EquipSlot)
                {
                    case EquipmentSlot.Weapon: return "wpn_t4_espada_1m";
                    case EquipmentSlot.Shield: return "eq_shield_aegis";
                    case EquipmentSlot.Armor: return "eq_exoarmor";
                    case EquipmentSlot.Headpiece: return "eq_head_cocar_tech";
                    case EquipmentSlot.LegShinKnee: return "eq_leg_greaves";
                    case EquipmentSlot.Feet: return "eq_feet_boots";
                    case EquipmentSlot.Shoulder: return "eq_shoulder_pauldron";
                    case EquipmentSlot.Forearm: return "eq_forearm_bracer";
                    case EquipmentSlot.Arm: return "eq_arm_vambrace";
                    case EquipmentSlot.Gloves: return "wpn_t4_luva_lendaria";
                    case EquipmentSlot.HiddenWeapon: return "eq_hidden_blade";
                    case EquipmentSlot.Ring:
                    case EquipmentSlot.Ring2: return "ring_prot_t1";
                    case EquipmentSlot.Necklace: return "neck_skill_t6";
                    case EquipmentSlot.Accessory: return "eq_ring_aether";
                    case EquipmentSlot.Backpack: return "eq_exoarmor";
                }
            }
            return null;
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
        // =========================================================================
        // 5. COLUNA DA DIREITA (FULL SCREEN): HERÓI 3D EM DESTAQUE NO PEDESTAL GIRATÓRIO
        // =========================================================================
        private void BuildRightHeroColumn(VisualElement rightCol)
        {
            rightCol.Clear();

            // Coluna vertical cheia: [identidade no topo] [palco 3D amplo ao centro] [controles de rotação embaixo]
            var pedestalBox = new VisualElement { name = "hero_preview_box" };
            _heroPedestalBox = pedestalBox;
            pedestalBox.style.flexDirection = FlexDirection.Column;
            pedestalBox.style.alignItems = Align.Center;
            pedestalBox.style.justifyContent = Justify.SpaceBetween;
            pedestalBox.style.width = Length.Percent(100);
            pedestalBox.style.height = Length.Percent(100);
            pedestalBox.style.flexGrow = 1;
            pedestalBox.style.flexShrink = 1;
            pedestalBox.style.minHeight = 0;
            pedestalBox.style.paddingTop = 8;
            pedestalBox.style.paddingBottom = 8;

            var infoCol = new VisualElement { name = "hero_preview_info" };
            infoCol.style.flexDirection = FlexDirection.Column;
            infoCol.style.alignItems = Align.Center;
            infoCol.style.flexShrink = 0;
            infoCol.style.marginBottom = 8;
            _heroInfoName = new Label();
            _heroInfoName.AddToClassList("pd-title");
            _heroInfoName.style.fontSize = 26;
            _heroInfoName.style.unityFontStyleAndWeight = FontStyle.Bold;
            _heroInfoName.style.unityTextAlign = TextAnchor.MiddleCenter;
            _heroInfoName.style.marginBottom = 2;
            _heroInfoName.style.whiteSpace = WhiteSpace.Normal;
            _heroInfoLevel = new Label();
            _heroInfoLevel.style.fontSize = 15;
            _heroInfoLevel.style.color = new Color(0.62f, 0.78f, 0.96f);
            _heroInfoLevel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _heroInfoLevel.style.marginBottom = 4;
            _heroInfoVitals = new Label();
            _heroInfoVitals.style.fontSize = 15;
            _heroInfoVitals.style.color = new Color(0.92f, 0.96f, 1f);
            _heroInfoVitals.style.unityTextAlign = TextAnchor.MiddleCenter;
            _heroInfoVitals.enableRichText = true;
            infoCol.Add(_heroInfoName);
            infoCol.Add(_heroInfoLevel);
            infoCol.Add(_heroInfoVitals);

            var stage = new VisualElement { name = "hero_preview_stage" };
            _heroStageSquare = stage;
            float initialStageSize = InventorySidebarLayout.FullScreenHeroStageSize(1920f, 1080f);
            stage.style.width = initialStageSize;
            stage.style.height = initialStageSize;
            stage.style.flexShrink = 0;
            stage.style.position = Position.Relative;
            stage.tooltip = "Arraste para girar o personagem 3D";
            var pedestalTex = Resources.Load<Texture2D>("Textures/UI/panels/bg_hero_pedestal_sidebar");
            if (pedestalTex != null)
            {
                stage.style.backgroundImage = new StyleBackground(pedestalTex);
                stage.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            }

            // Arrastar com o mouse diretamente sobre o pedestal gira o herói 3D ao vivo
            stage.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                _isDraggingHeroStage = true;
                _lastHeroDragX = evt.position.x;
                stage.CapturePointer(evt.pointerId);
            });
            stage.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_isDraggingHeroStage || _heroStage == null) return;
                float dx = evt.position.x - _lastHeroDragX;
                _lastHeroDragX = evt.position.x;
                if (Mathf.Abs(dx) > 0.05f)
                    _heroStage.RotateCharacter(-dx * 0.55f);
            });
            stage.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!_isDraggingHeroStage) return;
                _isDraggingHeroStage = false;
                if (stage.HasPointerCapture(evt.pointerId))
                    stage.ReleasePointer(evt.pointerId);
            });

            _hero3DImage = new Image { name = "hero_preview_rt" };
            _hero3DImage.scaleMode = ScaleMode.ScaleToFit;
            _hero3DImage.pickingMode = PickingMode.Ignore;
            _hero3DImage.style.position = Position.Absolute;
            _hero3DImage.style.left = 0;
            _hero3DImage.style.right = 0;
            _hero3DImage.style.top = 0;
            _hero3DImage.style.bottom = 0;
            if (_heroStage != null && _heroStage.StageTexture != null)
                _hero3DImage.image = _heroStage.StageTexture;
            stage.Add(_hero3DImage);

            var rotCol = new VisualElement { name = "hero_preview_rotate" };
            rotCol.style.flexShrink = 0;
            rotCol.style.flexDirection = FlexDirection.Row;
            rotCol.style.justifyContent = Justify.Center;
            rotCol.style.alignItems = Align.Center;
            rotCol.style.marginTop = 8;

            var rotLeft = new Button(() =>
            {
                if (_heroStage != null) _heroStage.RotateCharacter(-20f);
            }) { text = "◂  Girar" };
            rotLeft.AddToClassList("pd-btn-secondary");
            rotLeft.style.marginRight = 8;
            rotLeft.style.height = 32;
            rotLeft.style.paddingLeft = 14;
            rotLeft.style.paddingRight = 14;
            rotLeft.tooltip = "Girar esquerda";

            var rotReset = new Button(() =>
            {
                if (_heroStage != null)
                    _heroStage.RotateCharacter(Mathf.DeltaAngle(_heroStage.YawDegrees, Hero3DInspectionStage.DefaultYawDegrees));
            }) { text = "↺  Frente" };
            rotReset.AddToClassList("pd-btn-secondary");
            rotReset.style.marginRight = 8;
            rotReset.style.height = 32;
            rotReset.style.paddingLeft = 12;
            rotReset.style.paddingRight = 12;
            rotReset.tooltip = "Centralizar frente";

            var rotRight = new Button(() =>
            {
                if (_heroStage != null) _heroStage.RotateCharacter(20f);
            }) { text = "Girar  ▸" };
            rotRight.AddToClassList("pd-btn-secondary");
            rotRight.style.height = 32;
            rotRight.style.paddingLeft = 14;
            rotRight.style.paddingRight = 14;
            rotRight.tooltip = "Girar direita";

            rotCol.Add(rotLeft);
            rotCol.Add(rotReset);
            rotCol.Add(rotRight);

            pedestalBox.Add(infoCol);
            pedestalBox.Add(stage);
            pedestalBox.Add(rotCol);
            rightCol.Add(pedestalBox);
            RefreshHeroInfo();
        }

        /// <summary>
        /// Cor de realce oficial por Tier (T1 Normal .. T6 Único) — usada especialmente nos Colares de Habilidade,
        /// que compartilham a mesma arte T6 e se distinguem visualmente pelo realce/borda/selo da Tier.
        /// </summary>
        public static Color GetTierHighlightColor(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Normal:         return new Color(0.72f, 0.78f, 0.86f, 0.92f); // T1 Cinza Prateado
                case EquipmentRarityTier.Rare:           return new Color(0.22f, 0.74f, 1.00f, 0.96f); // T2 Azul Ciano
                case EquipmentRarityTier.Epic:           return new Color(0.74f, 0.42f, 1.00f, 0.98f); // T3 Roxo Arcano
                case EquipmentRarityTier.Legendary:      return new Color(1.00f, 0.72f, 0.18f, 1.00f); // T4 Ouro Solar
                case EquipmentRarityTier.UltraLegendary: return new Color(1.00f, 0.24f, 0.50f, 1.00f); // T5 Carmesim Neon
                case EquipmentRarityTier.Unique:         return new Color(1.00f, 0.92f, 0.45f, 1.00f); // T6 Dourado Cósmico
                default:                                 return new Color(0.85f, 0.72f, 0.32f, 0.85f);
            }
        }

        private static Color GetTierGlowBackground(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Normal:         return new Color(0.14f, 0.17f, 0.22f, 0.78f);
                case EquipmentRarityTier.Rare:           return new Color(0.06f, 0.20f, 0.34f, 0.84f);
                case EquipmentRarityTier.Epic:           return new Color(0.19f, 0.09f, 0.32f, 0.86f);
                case EquipmentRarityTier.Legendary:      return new Color(0.30f, 0.19f, 0.05f, 0.88f);
                case EquipmentRarityTier.UltraLegendary: return new Color(0.32f, 0.06f, 0.16f, 0.90f);
                case EquipmentRarityTier.Unique:         return new Color(0.34f, 0.27f, 0.07f, 0.94f);
                default:                                 return new Color(0.06f, 0.12f, 0.22f, 0.72f);
            }
        }

        private static void ApplyTierHighlightStyling(VisualElement container, ItemDefinition def, bool showTierPill)
        {
            if (container == null || def == null || def.Category != ItemCategory.Equipment) return;

            Color accent = GetTierHighlightColor(def.RarityTier);
            float borderW = def.RarityTier >= EquipmentRarityTier.Unique ? 2.5f
                          : (def.RarityTier >= EquipmentRarityTier.Legendary ? 2.0f
                          : (def.RarityTier >= EquipmentRarityTier.Rare ? 1.5f : 1.0f));

            // Mantém FUNDO PRETO PURO 100% opaco (zero grade cortando o meio de itens 1x2 ou 2x2!)
            container.style.backgroundColor = Color.black;
            SetBorderWidth(container.style, borderW);
            SetBorderColor(container.style, accent);

            if (showTierPill && (def.EquipSlot == EquipmentSlot.Necklace || def.RarityTier >= EquipmentRarityTier.Rare))
            {
                int tierNum = Mathf.Clamp((int)def.RarityTier, 1, 6);
                string tagText = tierNum == 6 ? "T6★" : $"T{tierNum}";
                var pill = new Label(tagText);
                pill.style.position = Position.Absolute;
                pill.style.left = 1;
                pill.style.top = 1;
                pill.style.fontSize = 8;
                pill.style.unityFontStyleAndWeight = FontStyle.Bold;
                pill.style.color = tierNum >= 4 ? new Color(0.06f, 0.06f, 0.10f, 1f) : Color.white;
                pill.style.backgroundColor = accent;
                pill.style.paddingLeft = 3;
                pill.style.paddingRight = 3;
                pill.style.paddingTop = 0;
                pill.style.paddingBottom = 0;
                SetBorderRadius(pill.style, 3);
                pill.pickingMode = PickingMode.Ignore;
                container.Add(pill);
            }
        }

        private static void TryAttachSkillNecklaceBadge(VisualElement container, ItemDefinition def, float badgeSize)
        {
            if (container == null || def == null || string.IsNullOrEmpty(def.BoostedSkillId)) return;
            // Se já existe a arte customizada compartilhada T6 em Amulets/neck_{stem}_t6, não polui sobrepondo badge!
            string sharedAmuletPath = TieredGearAndJewelrySystem.ResolveSkillAmuletTexturePath(def.BoostedSkillId);
            if (Resources.Load<Texture2D>(sharedAmuletPath) != null
                || Resources.Load<Texture2D>($"Textures/UI/Items/Amulets/{def.Id}") != null)
                return;

            var node = SkillTreeSystem.GetNode(def.BoostedSkillId);
            Texture2D skillTex = ResolveSkillIconTexture(node)
                ?? Resources.Load<Texture2D>(SkillTreeSystem.ResolveUniqueSkillThumbnailPath(def.BoostedSkillId));
            if (skillTex == null) return;

            var badge = new VisualElement();
            badge.style.position = Position.Absolute;
            badge.style.right = 1;
            badge.style.bottom = 1;
            badge.style.width = badgeSize;
            badge.style.height = badgeSize;
            badge.style.backgroundImage = new StyleBackground(skillTex);
            SetBorderWidth(badge.style, 1);
            SetBorderColor(badge.style, new Color(1f, 0.88f, 0.40f, 0.95f));
            SetBorderRadius(badge.style, badgeSize * 0.5f);
            badge.pickingMode = PickingMode.Ignore;
            container.Add(badge);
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
            if (tex == null)
            {
                string low = node.SkillId.ToLowerInvariant();
                if (low.Contains("ice") || low.Contains("cryo") || low.Contains("bliz"))
                    tex = Resources.Load<Texture2D>("Textures/UI/Skills/skill_element_ice_real");
                else if (low.Contains("pois") || low.Contains("acid") || low.Contains("venom") || low.Contains("spore"))
                    tex = Resources.Load<Texture2D>("Textures/UI/Skills/skill_element_poison_real");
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
