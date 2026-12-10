using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Menu Exclusivo da Nave-Mãe no Espaço 3D (UI Toolkit + ShipEquipmentModal.uss):
    /// - Esquerda: 4 Slots Exclusivos da Nave (Armas, Campo de Força, Motor de Dobra, IA Regenerativa),
    ///   Atributos ao vivo e Estoque/Arsenal exclusivamente filtrado para <see cref="ItemCategory.ShipPart"/>.
    /// - Direita: Nave-Mãe 3D flutuando em palco dedicado (<see cref="Ship3DInspectionStage"/>) com rotação livre por mouse
    ///   e resumo das 6 Skills espaciais com custo de energia.
    /// </summary>
    public sealed class ShipEquipmentModalView : MonoBehaviour
    {
        public const string StyleSheetResourcePath = "UI/ShipEquipmentModal";

        private static readonly Dictionary<string, Texture2D> IconCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDocument;
        private PanelSettings _standalonePanelSettings;
        private StyleSheet _sheet;

        private Ship3DInspectionStage _shipStage;
        private GameSession _session;
        private Action _onClose;
        private Action _onLoadoutChanged;

        private VisualElement _backdrop;
        private VisualElement _shell;
        private VisualElement _window;
        private Label _kickerLbl;
        private Label _titleLbl;
        private Label _powerPillLbl;
        private Label _goldPillLbl;

        private VisualElement _slotsGridHost;
        private VisualElement _statsGridHost;
        private Button _tabOwnedBtn;
        private Button _tabCatalogBtn;
        private Button _filterClearBtn;
        private ScrollView _invScroll;

        private Label _stageTitleLbl;
        private Label _stageHintLbl;
        private VisualElement _stageViewport;
        private Image _stageImg;
        private VisualElement _skillsPanelHost;

        private Label _feedbackLbl;
        private Label _footerLeftLbl;
        private Label _footerRightLbl;

        private bool _showCatalogTab;
        private MothershipSlotType? _selectedSlotFilter;
        private bool _draggingStage;
        private Vector2 _lastPointerPos;
        private string _feedbackMsg = "";
        private bool _feedbackIsError;
        private bool _built;

        public bool IsReady => _built && _backdrop != null && _backdrop.parent != null;
        public bool IsOpen => IsReady && _backdrop.style.display == DisplayStyle.Flex;
        public Ship3DInspectionStage ShipStage => _shipStage;

        public void Initialize(UIThemeAndPanelManager uiTheme, Action onClose, Action onLoadoutChanged = null)
        {
            _uiTheme = uiTheme != null
                ? uiTheme
                : (GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>());
            _onClose = onClose;
            _onLoadoutChanged = onLoadoutChanged;
            EnsureBuilt();
            Hide();
        }

        public void Open(GameSession session)
        {
            _session = session;
            EnsureBuilt();
            if (_backdrop == null) return;

            if (_session != null)
                MothershipLoadoutSystem.EnsureStarterModulesIfEmpty(_session.GetOrCreateMothershipLoadout(), _session.Inventory);

            if (_shipStage != null)
            {
                _shipStage.SetStageVisible(true);
                if (_stageImg != null) _stageImg.image = _shipStage.StageTexture;
            }

            _feedbackMsg = LocalizationCatalog.T(
                "Equipamentos exclusivos da Nave-Mãe — clique em um módulo abaixo para instalar e elevar os atributos espaciais.",
                "Exclusive Mothership equipment — click a module below to install and upgrade space attributes.");
            _feedbackIsError = false;

            RefreshAll();
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);
            SfxBus.RaisePanel("ship_menu", true);

            if (_shell != null)
            {
                if (Application.isPlaying)
                {
                    _shell.AddToClassList("shipmenu-shell--entering");
                    _shell.schedule.Execute(() => _shell?.RemoveFromClassList("shipmenu-shell--entering")).ExecuteLater(16);
                }
                else
                {
                    _shell.RemoveFromClassList("shipmenu-shell--entering");
                }
            }
        }

        public void Hide()
        {
            _draggingStage = false;
            if (_shipStage != null) _shipStage.SetStageVisible(false);
            if (_backdrop != null)
            {
                bool wasOpen = _backdrop.style.display == DisplayStyle.Flex;
                _backdrop.style.display = DisplayStyle.None;
                UIInputBlocker.UnregisterPickArea(_backdrop);
                if (wasOpen) SfxBus.RaisePanel("ship_menu", false);
            }
        }

        public void RequestClose()
        {
            Hide();
            _onClose?.Invoke();
        }

        private void OnDestroy()
        {
            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }
            if (_standaloneDocument != null && _standaloneDocument.rootVisualElement != null)
                UIInputBlocker.UnregisterPanelRoot(_standaloneDocument.rootVisualElement);
            if (_standaloneDocGo != null)
            {
                if (Application.isPlaying) Destroy(_standaloneDocGo);
                else DestroyImmediate(_standaloneDocGo);
                _standaloneDocGo = null;
                _standaloneDocument = null;
            }
            if (_standalonePanelSettings != null)
            {
                if (Application.isPlaying) Destroy(_standalonePanelSettings);
                else DestroyImmediate(_standalonePanelSettings);
                _standalonePanelSettings = null;
            }
            _built = false;
        }

        private VisualElement ResolveHostRoot()
        {
            if (_uiTheme == null)
                _uiTheme = GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>();

            if (_uiTheme != null)
            {
                _uiTheme.EnsureInitialized();
                if (_uiTheme.Root != null)
                    return _uiTheme.Root;
            }

            if (_standaloneDocGo == null)
            {
                _standaloneDocGo = new GameObject("ShipEquipmentModal_UIDoc");
                if (gameObject.scene.IsValid())
                    SceneManager.MoveGameObjectToScene(_standaloneDocGo, gameObject.scene);
                _standaloneDocGo.SetActive(false);
                _standaloneDocument = _standaloneDocGo.AddComponent<UIDocument>();

                var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
                _standalonePanelSettings = sharedPs != null
                    ? Instantiate(sharedPs)
                    : ScriptableObject.CreateInstance<PanelSettings>();
                if (_standalonePanelSettings.themeStyleSheet == null)
                {
                    var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                    if (defaultTheme != null) _standalonePanelSettings.themeStyleSheet = defaultTheme;
                }
                _standalonePanelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _standalonePanelSettings.referenceResolution = new Vector2Int(1920, 1080);
                _standalonePanelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                _standalonePanelSettings.match = 0.5f;
                _standalonePanelSettings.sortingOrder = 266;
                _standaloneDocument.panelSettings = _standalonePanelSettings;
                _standaloneDocGo.SetActive(true);
            }

            var root = _standaloneDocument != null ? _standaloneDocument.rootVisualElement : null;
            if (root != null)
            {
                root.pickingMode = PickingMode.Ignore;
                root.style.position = Position.Relative;
                root.style.flexGrow = 1;
                root.style.width = Length.Percent(100);
                root.style.height = Length.Percent(100);
                UIInputBlocker.RegisterPanelRoot(root);
                root.RegisterCallback<AttachToPanelEvent>(evt =>
                {
                    if (evt.destinationPanel != null) UIInputBlocker.RegisterPanel(evt.destinationPanel);
                });
                if (root.panel != null) UIInputBlocker.RegisterPanel(root.panel);
            }
            return root;
        }

        private void EnsureBuilt()
        {
            if (_shipStage == null)
            {
                _shipStage = GetComponent<Ship3DInspectionStage>() ?? gameObject.AddComponent<Ship3DInspectionStage>();
                _shipStage.EnsureBuilt();
            }

            if (_built && _backdrop != null && _backdrop.parent != null)
                return;

            var hostRoot = ResolveHostRoot();
            if (hostRoot == null) return;

            if (_sheet == null)
                _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (_sheet != null && !hostRoot.styleSheets.Contains(_sheet))
                hostRoot.styleSheets.Add(_sheet);

            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }

            _backdrop = new VisualElement { name = "ShipEquipmentModalBackdrop" };
            _backdrop.AddToClassList("shipmenu-backdrop");
            _backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            _backdrop.AddToClassList(SolidTextBackdrop.SkipClass);
            _backdrop.pickingMode = PickingMode.Position;
            _backdrop.style.display = DisplayStyle.None;
            if (_sheet != null) _backdrop.styleSheets.Add(_sheet);

            _backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _backdrop) RequestClose();
            });

            _shell = new VisualElement { name = "ShipMenuShell" };
            _shell.AddToClassList("shipmenu-shell");

            _window = new VisualElement { name = "ShipMenuWindow" };
            _window.AddToClassList("shipmenu-window");

            // Feixe laser superior
            var beam = new VisualElement();
            beam.AddToClassList("shipmenu-top-beam");
            beam.pickingMode = PickingMode.Ignore;
            var bc = new VisualElement(); bc.AddToClassList("shipmenu-beam-cyan");
            var bv = new VisualElement(); bv.AddToClassList("shipmenu-beam-violet");
            var bg = new VisualElement(); bg.AddToClassList("shipmenu-beam-gold");
            beam.Add(bc); beam.Add(bv); beam.Add(bg);
            _window.Add(beam);

            BuildHeader();
            BuildBody();
            BuildFooter();

            _shell.Add(_window);
            _backdrop.Add(_shell);
            hostRoot.Add(_backdrop);
            _built = true;
        }

        private void BuildHeader()
        {
            var header = new VisualElement();
            header.AddToClassList("shipmenu-header");

            var left = new VisualElement();
            left.AddToClassList("shipmenu-header-left");
            _kickerLbl = new Label(); _kickerLbl.AddToClassList("shipmenu-kicker");
            _titleLbl = new Label(); _titleLbl.AddToClassList("shipmenu-title");
            left.Add(_kickerLbl);
            left.Add(_titleLbl);

            var right = new VisualElement();
            right.AddToClassList("shipmenu-header-right");
            _powerPillLbl = new Label(); _powerPillLbl.AddToClassList("shipmenu-pill");
            _goldPillLbl = new Label(); _goldPillLbl.AddToClassList("shipmenu-pill"); _goldPillLbl.AddToClassList("shipmenu-pill--gold");
            var closeBtn = new Button(RequestClose) { name = "ShipMenuCloseButton", text = "✕" };
            closeBtn.AddToClassList("shipmenu-close-btn");

            right.Add(_powerPillLbl);
            right.Add(_goldPillLbl);
            right.Add(closeBtn);

            header.Add(left);
            header.Add(right);
            _window.Add(header);
        }

        private void BuildBody()
        {
            var body = new VisualElement();
            body.AddToClassList("shipmenu-body");

            // ---- ESQUERDA: 4 SLOTS + ATRIBUTOS + ESTOQUE EXCLUSIVO DA NAVE ----
            var leftCol = new VisualElement();
            leftCol.AddToClassList("shipmenu-left-col");

            var slotsHeader = new Label(LocalizationCatalog.T(
                "EQUIPAMENTOS EXCLUSIVOS DA NAVE-MÃE (4 SISTEMAS)",
                "EXCLUSIVE MOTHERSHIP EQUIPMENT (4 SYSTEMS)"));
            slotsHeader.AddToClassList("shipmenu-section-lbl");
            leftCol.Add(slotsHeader);

            _slotsGridHost = new VisualElement();
            _slotsGridHost.AddToClassList("shipmenu-slots-grid");
            leftCol.Add(_slotsGridHost);

            var statsHeader = new Label(LocalizationCatalog.T(
                "ATRIBUTOS TÁTICOS DA NAVE (BASE + EQUIPAMENTOS)",
                "SHIP TACTICAL ATTRIBUTES (BASE + EQUIPMENT)"));
            statsHeader.AddToClassList("shipmenu-section-lbl");
            leftCol.Add(statsHeader);

            _statsGridHost = new VisualElement();
            _statsGridHost.AddToClassList("shipmenu-stats-grid");
            leftCol.Add(_statsGridHost);

            var invBox = new VisualElement();
            invBox.AddToClassList("shipmenu-inv-box");

            var toolbar = new VisualElement();
            toolbar.AddToClassList("shipmenu-inv-toolbar");
            var tabsRow = new VisualElement();
            tabsRow.AddToClassList("shipmenu-tabs-row");

            _tabOwnedBtn = new Button(() => { _showCatalogTab = false; RefreshAll(); }) { name = "ShipTabOwned" };
            _tabOwnedBtn.AddToClassList("shipmenu-tab-btn");
            _tabCatalogBtn = new Button(() => { _showCatalogTab = true; RefreshAll(); }) { name = "ShipTabCatalog" };
            _tabCatalogBtn.AddToClassList("shipmenu-tab-btn");
            tabsRow.Add(_tabOwnedBtn);
            tabsRow.Add(_tabCatalogBtn);

            _filterClearBtn = new Button(() => { _selectedSlotFilter = null; RefreshAll(); }) { name = "ShipFilterClearBtn" };
            _filterClearBtn.AddToClassList("shipmenu-filter-clear");

            toolbar.Add(tabsRow);
            toolbar.Add(_filterClearBtn);
            invBox.Add(toolbar);

            _invScroll = new ScrollView(ScrollViewMode.Vertical) { name = "ShipInventoryScroll" };
            _invScroll.AddToClassList("shipmenu-inv-scroll");
            invBox.Add(_invScroll);

            leftCol.Add(invBox);

            // ---- DIREITA: NAVE-MÃE 3D FLUTUANDO + RESUMO DAS SKILLS ----
            var rightCol = new VisualElement();
            rightCol.AddToClassList("shipmenu-right-col");

            var stageHeader = new VisualElement();
            stageHeader.AddToClassList("shipmenu-stage-header");
            _stageTitleLbl = new Label(); _stageTitleLbl.AddToClassList("shipmenu-section-lbl");
            _stageTitleLbl.style.marginBottom = 0;
            _stageHintLbl = new Label(); _stageHintLbl.AddToClassList("shipmenu-stage-hint");
            stageHeader.Add(_stageTitleLbl);
            stageHeader.Add(_stageHintLbl);
            rightCol.Add(stageHeader);

            _stageViewport = new VisualElement { name = "Ship3DStageViewport" };
            _stageViewport.AddToClassList("shipmenu-stage-viewport");
            _stageImg = new Image
            {
                scaleMode = ScaleMode.ScaleToFit,
                image = _shipStage != null ? _shipStage.StageTexture : null
            };
            _stageImg.AddToClassList("shipmenu-stage-img");
            _stageImg.pickingMode = PickingMode.Ignore;
            _stageViewport.Add(_stageImg);

            _stageViewport.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.clickCount >= 2)
                {
                    _shipStage?.ResetOrbit();
                    return;
                }
                _draggingStage = true;
                _lastPointerPos = evt.position;
                _stageViewport.CapturePointer(evt.pointerId);
            });
            _stageViewport.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_draggingStage) return;
                Vector2 cur = evt.position;
                Vector2 delta = cur - _lastPointerPos;
                _lastPointerPos = cur;
                _shipStage?.AddOrbitDelta(delta.x, delta.y);
            });
            _stageViewport.RegisterCallback<PointerUpEvent>(evt =>
            {
                _draggingStage = false;
                if (_stageViewport.HasPointerCapture(evt.pointerId))
                    _stageViewport.ReleasePointer(evt.pointerId);
            });
            rightCol.Add(_stageViewport);

            _skillsPanelHost = new VisualElement();
            _skillsPanelHost.AddToClassList("shipmenu-skills-panel");
            rightCol.Add(_skillsPanelHost);

            body.Add(leftCol);
            body.Add(rightCol);
            _window.Add(body);
        }

        private void BuildFooter()
        {
            var fb = new VisualElement();
            fb.AddToClassList("shipmenu-feedback");
            _feedbackLbl = new Label();
            _feedbackLbl.AddToClassList("shipmenu-feedback-txt");
            fb.Add(_feedbackLbl);
            _window.Add(fb);

            var footer = new VisualElement();
            footer.AddToClassList("shipmenu-footer");
            _footerLeftLbl = new Label(); _footerLeftLbl.AddToClassList("shipmenu-footer-txt");
            _footerRightLbl = new Label(); _footerRightLbl.AddToClassList("shipmenu-footer-txt");
            footer.Add(_footerLeftLbl);
            footer.Add(_footerRightLbl);
            _window.Add(footer);
        }

        public void RefreshAll()
        {
            if (!_built) return;
            var loadout = _session != null ? _session.GetOrCreateMothershipLoadout() : new MothershipLoadoutState();
            var stats = MothershipLoadoutSystem.ComputeStats(loadout);
            int gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;

            _kickerLbl.text = LocalizationCatalog.T("HANGAR TÁTICO // CONFIGURAÇÃO EXCLUSIVA DA NAVE", "TACTICAL HANGAR // EXCLUSIVE MOTHERSHIP CONFIG");
            _titleLbl.text = LocalizationCatalog.T("NAVE-MÃE — EQUIPAMENTOS & SISTEMAS", "MOTHERSHIP — EQUIPMENT & SYSTEMS");
            _powerPillLbl.text = LocalizationCatalog.T($"⚡ PODER ESPACIAL: {stats.CombatPower:N0}", $"⚡ SHIP POWER: {stats.CombatPower:N0}");
            _goldPillLbl.text = LocalizationCatalog.T($"◈ {gold:N0} Soberanos", $"◈ {gold:N0} Sovereigns");

            RebuildSlotsGrid(loadout);
            RebuildStatsGrid(stats);
            RebuildInventorySection(loadout);
            RebuildRightSkillsSummary(stats);

            _stageTitleLbl.text = LocalizationCatalog.T("INSPEÇÃO 3D · NAVE-MÃE", "3D INSPECTION · MOTHERSHIP");
            _stageHintLbl.text = LocalizationCatalog.T("Arraste para girar · 2× Resetar", "Drag to rotate · 2× Reset");
            _footerLeftLbl.text = LocalizationCatalog.T("[C / ESC] Fechar Menu da Nave  ·  Somente equipamentos de Nave são exibidos aqui", "[C / ESC] Close Ship Menu  ·  Only exclusive Ship equipment is shown here");
            _footerRightLbl.text = LocalizationCatalog.T("ARMAS · CAMPO DE FORÇA · MOTOR DE DOBRA · IA REGENERATIVA", "WEAPONS · FORCE FIELD · WARP DRIVE · REGEN AI");

            RefreshFeedback();
        }

        private void RebuildSlotsGrid(MothershipLoadoutState loadout)
        {
            _slotsGridHost.Clear();
            MothershipSlotType[] slots =
            {
                MothershipSlotType.Weapon,
                MothershipSlotType.ForceField,
                MothershipSlotType.WarpDrive,
                MothershipSlotType.RegenAi
            };
            string[] modClasses =
            {
                "shipmenu-slot-card--weapon",
                "shipmenu-slot-card--shield",
                "shipmenu-slot-card--warp",
                "shipmenu-slot-card--ai"
            };
            string[] emptyGlyphs = { "⚔", "🛡", "⚡", "✚" };

            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                string eqId = loadout.GetEquippedId(slot);
                var def = !string.IsNullOrEmpty(eqId) ? ItemCatalog.Get(eqId) : null;

                var card = new VisualElement { name = "ShipSlot_" + slot };
                card.AddToClassList("shipmenu-slot-card");
                card.AddToClassList(modClasses[i]);
                if (_selectedSlotFilter.HasValue && _selectedSlotFilter.Value == slot)
                    card.AddToClassList("shipmenu-slot-card--selected");

                card.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.target is Button) return;
                    _selectedSlotFilter = (_selectedSlotFilter.HasValue && _selectedSlotFilter.Value == slot) ? (MothershipSlotType?)null : slot;
                    RefreshAll();
                });

                var iconBox = new VisualElement();
                iconBox.AddToClassList("shipmenu-slot-icon-box");
                if (def != null)
                {
                    var img = new Image { image = LoadIcon(def.GetThumbnailResourcePath()), scaleMode = ScaleMode.ScaleAndCrop };
                    img.AddToClassList("shipmenu-slot-icon");
                    iconBox.Add(img);
                }
                else
                {
                    var placeholderTex = LoadIcon(MothershipLoadoutSystem.GetSlotDefaultIconPath(slot));
                    if (placeholderTex != null)
                    {
                        var ghostImg = new Image { image = placeholderTex, scaleMode = ScaleMode.ScaleAndCrop, tintColor = new Color(0.55f, 0.72f, 0.88f, 0.36f) };
                        ghostImg.AddToClassList("shipmenu-slot-icon");
                        iconBox.Add(ghostImg);
                    }
                    else
                    {
                        var g = new Label(emptyGlyphs[i]);
                        g.AddToClassList("shipmenu-slot-empty-glyph");
                        iconBox.Add(g);
                    }
                }

                var meta = new VisualElement();
                meta.AddToClassList("shipmenu-slot-meta");
                var typeLbl = new Label(LocalizationCatalog.T(
                    MothershipLoadoutSystem.GetSlotName(slot, false),
                    MothershipLoadoutSystem.GetSlotName(slot, true)));
                typeLbl.AddToClassList("shipmenu-slot-type");

                var nameLbl = new Label(def != null
                    ? LocalizationCatalog.TranslateText(def.Name)
                    : LocalizationCatalog.T("[Vazio — Clique para filtrar]", "[Empty — Click to filter]"));
                nameLbl.AddToClassList("shipmenu-slot-item-name");

                var statsLbl = new Label(def != null
                    ? LocalizationCatalog.T(
                        MothershipLoadoutSystem.FormatPartBonusSummary(def, false),
                        MothershipLoadoutSystem.FormatPartBonusSummary(def, true))
                    : LocalizationCatalog.T(
                        MothershipLoadoutSystem.GetSlotRoleHint(slot, false),
                        MothershipLoadoutSystem.GetSlotRoleHint(slot, true)));
                statsLbl.AddToClassList("shipmenu-slot-item-stats");

                meta.Add(typeLbl);
                meta.Add(nameLbl);
                meta.Add(statsLbl);

                card.Add(iconBox);
                card.Add(meta);

                if (def != null)
                {
                    var capturedSlot = slot;
                    var unequipBtn = new Button(() => OnUnequipSlot(capturedSlot))
                    {
                        text = LocalizationCatalog.T("Remover", "Remove")
                    };
                    unequipBtn.AddToClassList("shipmenu-slot-unequip");
                    card.Add(unequipBtn);
                }

                _slotsGridHost.Add(card);
            }
        }

        private void RebuildStatsGrid(MothershipComputedStats s)
        {
            _statsGridHost.Clear();
            AddStatCell(LocalizationCatalog.T("ATAQUE (ARMAS)", "ATTACK (WEAPONS)"), $"{s.Attack:0}", s.BonusAttack > 0 ? $"+{s.BonusAttack:0} equip" : "base");
            AddStatCell(LocalizationCatalog.T("DEFESA (CAMPO)", "DEFENSE (FIELD)"), $"{s.Defense:0}", s.BonusDefense > 0 ? $"+{s.BonusDefense:0} equip" : "base");
            AddStatCell(LocalizationCatalog.T("VELOCIDADE VOO", "FLIGHT SPEED"), $"{s.CruiseSpeed:0} m/s", s.BonusSpeedMetersPerSec > 0 ? $"+{s.BonusSpeedMetersPerSec:0} m/s" : "base");
            AddStatCell(LocalizationCatalog.T("VEL. DOBRA", "WARP SPEED"), $"{s.WarpSpeed:0} m/s", $"Boost {s.BoostSpeed:0}");

            AddStatCell(LocalizationCatalog.T("CASCO (VIDA)", "HULL (HP)"), $"{s.MaxHullHp:0}", s.BonusHullHp > 0 ? $"+{s.BonusHullHp:0} equip" : "base");
            AddStatCell(LocalizationCatalog.T("ESCUDO MÁX", "MAX SHIELD"), $"{s.MaxShieldHp:0}", s.BonusShieldHp > 0 ? $"+{s.BonusShieldHp:0} equip" : "base");
            AddStatCell(LocalizationCatalog.T("IA REGEN VIDA", "AI HULL REGEN"), $"+{s.HullRegenPerSec:0.#}/s", s.BonusHullRegenPerSec > 0 ? $"+{s.BonusHullRegenPerSec:0.#}/s IA" : "passivo");
            AddStatCell(LocalizationCatalog.T("IA REGEN FORÇA", "AI ENERGY REGEN"), $"+{s.EnergyRegenPerSec:0.#}/s", $"EN Máx {s.MaxAttackEnergy:0}");
        }

        private void AddStatCell(string key, string val, string bonus)
        {
            var cell = new VisualElement();
            cell.AddToClassList("shipmenu-stat-cell");
            var k = new Label(key); k.AddToClassList("shipmenu-stat-k");
            var v = new Label(val); v.AddToClassList("shipmenu-stat-v");
            var b = new Label(bonus); b.AddToClassList("shipmenu-stat-b");
            cell.Add(k); cell.Add(v); cell.Add(b);
            _statsGridHost.Add(cell);
        }

        private void RebuildInventorySection(MothershipLoadoutState loadout)
        {
            var ownedList = MothershipLoadoutSystem.GetExclusiveShipItemsInInventory(_session?.Inventory, _selectedSlotFilter);
            var catalogList = MothershipLoadoutSystem.GetOfficialShipModuleCatalog(_selectedSlotFilter);

            _tabOwnedBtn.text = LocalizationCatalog.T($"ESTOQUE DA NAVE ({ownedList.Count})", $"SHIP STORAGE ({ownedList.Count})");
            _tabCatalogBtn.text = LocalizationCatalog.T($"ARSENAL / MÓDULOS ({catalogList.Count})", $"ARMORY / MODULES ({catalogList.Count})");
            _tabOwnedBtn.EnableInClassList("shipmenu-tab-btn--active", !_showCatalogTab);
            _tabCatalogBtn.EnableInClassList("shipmenu-tab-btn--active", _showCatalogTab);

            _filterClearBtn.style.display = _selectedSlotFilter.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (_selectedSlotFilter.HasValue)
            {
                _filterClearBtn.text = LocalizationCatalog.T(
                    $"✕ Filtro: {MothershipLoadoutSystem.GetSlotName(_selectedSlotFilter.Value, false)}",
                    $"✕ Filter: {MothershipLoadoutSystem.GetSlotName(_selectedSlotFilter.Value, true)}");
            }

            _invScroll.Clear();

            if (!_showCatalogTab)
            {
                if (ownedList.Count == 0)
                {
                    var empty = new Label(LocalizationCatalog.T(
                        "Nenhum equipamento exclusivo de nave no estoque para este filtro. Abra a aba ARSENAL / MÓDULOS para adquirir novos componentes.",
                        "No exclusive ship equipment in storage for this filter. Open ARMORY / MODULES to acquire new parts."));
                    empty.style.color = new Color(0.64f, 0.78f, 0.92f);
                    empty.style.fontSize = 12;
                    empty.style.whiteSpace = WhiteSpace.Normal;
                    empty.style.marginTop = 12;
                    _invScroll.Add(empty);
                    return;
                }

                for (int i = 0; i < ownedList.Count; i++)
                {
                    var st = ownedList[i];
                    var def = ItemCatalog.Get(st.ItemId);
                    if (def == null) continue;
                    string capturedId = def.Id;

                    var row = BuildModuleRow(def, $"×{st.Quantity}", true, () => OnEquipItem(capturedId));
                    _invScroll.Add(row);
                }
            }
            else
            {
                for (int i = 0; i < catalogList.Count; i++)
                {
                    var def = catalogList[i];
                    string capturedId = def.Id;
                    int owned = _session?.Inventory != null ? _session.Inventory.GetCount(def.Id) : 0;
                    bool isEquipped = MothershipLoadoutSystem.TryMapSlot(def.EquipSlot, out var s) &&
                                      string.Equals(loadout.GetEquippedId(s), def.Id, StringComparison.OrdinalIgnoreCase);

                    string qtyTag = isEquipped
                        ? LocalizationCatalog.T("[EQUIPADO]", "[EQUIPPED]")
                        : (owned > 0 ? LocalizationCatalog.T($"Na bolsa: {owned}", $"Owned: {owned}") : "");
                    var row = BuildModuleRow(def, qtyTag, owned > 0 && !isEquipped, () =>
                    {
                        if (owned > 0 && !isEquipped) OnEquipItem(capturedId);
                        else OnBuyModule(capturedId);
                    });
                    _invScroll.Add(row);
                }
            }
        }

        private VisualElement BuildModuleRow(ItemDefinition def, string badgeText, bool isEquipAction, Action onClick)
        {
            var row = new VisualElement();
            row.AddToClassList("shipmenu-item-row");

            var left = new VisualElement();
            left.AddToClassList("shipmenu-item-left");
            var icon = new Image { image = LoadIcon(def.GetThumbnailResourcePath()), scaleMode = ScaleMode.ScaleAndCrop };
            icon.AddToClassList("shipmenu-item-icon");

            var meta = new VisualElement();
            meta.AddToClassList("shipmenu-item-meta");
            string nameStr = string.IsNullOrEmpty(badgeText)
                ? LocalizationCatalog.TranslateText(def.Name)
                : $"{LocalizationCatalog.TranslateText(def.Name)}  {badgeText}";
            var nm = new Label(nameStr);
            nm.AddToClassList("shipmenu-item-name");
            var bonus = new Label(LocalizationCatalog.T(
                MothershipLoadoutSystem.FormatPartBonusSummary(def, false),
                MothershipLoadoutSystem.FormatPartBonusSummary(def, true)));
            bonus.AddToClassList("shipmenu-item-bonus");
            meta.Add(nm);
            meta.Add(bonus);

            left.Add(icon);
            left.Add(meta);

            var btn = new Button(onClick)
            {
                text = isEquipAction
                    ? LocalizationCatalog.T("EQUIPAR", "EQUIP")
                    : LocalizationCatalog.T($"ADQUIRIR ({Mathf.Max(100, def.BasePrice):N0} Sob.)", $"BUY ({Mathf.Max(100, def.BasePrice):N0} Sov.)")
            };
            btn.AddToClassList(isEquipAction ? "shipmenu-action-equip" : "shipmenu-action-buy");

            row.Add(left);
            row.Add(btn);
            return row;
        }

        private void RebuildRightSkillsSummary(MothershipComputedStats stats)
        {
            _skillsPanelHost.Clear();
            var hdr = new Label(LocalizationCatalog.T("SKILLS DA NAVE (8 FASES VFX/UI) & ENERGIA", "SHIP SKILLS (8 VFX/UI PHASES) & ENERGY"));
            hdr.AddToClassList("shipmenu-section-lbl");
            _skillsPanelHost.Add(hdr);

            var skills = MothershipLoadoutSystem.GetAllSkills();
            for (int i = 0; i < skills.Count; i++)
            {
                var sk = skills[i];
                var row = new VisualElement();
                row.AddToClassList("shipmenu-skill-mini");
                row.style.alignItems = Align.Center;

                var leftWrap = new VisualElement();
                leftWrap.style.flexDirection = FlexDirection.Row;
                leftWrap.style.alignItems = Align.Center;
                leftWrap.style.flexShrink = 1;

                var skTex = LoadIcon(sk.IconResourcePath);
                if (skTex != null)
                {
                    var skImg = new Image { image = skTex, scaleMode = ScaleMode.ScaleAndCrop };
                    skImg.style.width = 28;
                    skImg.style.height = 28;
                    skImg.style.flexShrink = 0;
                    skImg.style.marginRight = 8;
                    skImg.style.borderTopLeftRadius = 5; skImg.style.borderTopRightRadius = 5;
                    skImg.style.borderBottomLeftRadius = 5; skImg.style.borderBottomRightRadius = 5;
                    Color rim = new Color(0.28f, 0.86f, 1.00f, 0.72f);
                    skImg.style.borderTopWidth = 1f; skImg.style.borderBottomWidth = 1f;
                    skImg.style.borderLeftWidth = 1f; skImg.style.borderRightWidth = 1f;
                    skImg.style.borderTopColor = rim; skImg.style.borderBottomColor = rim;
                    skImg.style.borderLeftColor = rim; skImg.style.borderRightColor = rim;
                    leftWrap.Add(skImg);
                }

                var nm = new Label($"[{sk.HotkeyLabel}] {LocalizationCatalog.T(sk.NamePt, sk.NameEn)}");
                nm.AddToClassList("shipmenu-skill-mini-name");
                leftWrap.Add(nm);

                string costTxt = sk.EnergyCost > 0f
                    ? LocalizationCatalog.T($"{sk.EnergyCost:0} EN · CD {sk.CooldownSeconds:0.#}s · 8 Fases", $"{sk.EnergyCost:0} EN · CD {sk.CooldownSeconds:0.#}s · 8 Phases")
                    : (sk.Id == MothershipSkillId.RegenAiPulse
                        ? LocalizationCatalog.T($"+{22f + stats.EnergyRegenPerSec * 1.2f:0} EN · CD {sk.CooldownSeconds:0}s · 8 Fases", $"+{22f + stats.EnergyRegenPerSec * 1.2f:0} EN · CD {sk.CooldownSeconds:0}s · 8 Phases")
                        : LocalizationCatalog.T("0 EN · Salto · 8 Fases", "0 EN · Warp · 8 Phases"));
                var cost = new Label(costTxt);
                cost.AddToClassList("shipmenu-skill-mini-cost");
                row.Add(leftWrap);
                row.Add(cost);
                _skillsPanelHost.Add(row);
            }
        }

        private void OnEquipItem(string itemId)
        {
            if (_session == null) return;
            var res = _session.EquipMothershipPart(itemId);
            SetFeedback(res.Message, !res.Ok);
            if (res.Ok)
            {
                SfxBus.RaisePickup();
                _shipStage?.TriggerEquipPulse();
                _onLoadoutChanged?.Invoke();
            }
            RefreshAll();
        }

        private void OnUnequipSlot(MothershipSlotType slot)
        {
            if (_session == null) return;
            var res = _session.UnequipMothershipPart(slot);
            SetFeedback(res.Message, !res.Ok);
            if (res.Ok)
            {
                SfxBus.RaisePickup();
                _onLoadoutChanged?.Invoke();
            }
            RefreshAll();
        }

        private void OnBuyModule(string itemId)
        {
            if (_session == null) return;
            var res = _session.BuyMothershipModule(itemId);
            SetFeedback(res.Message, !res.Ok);
            if (res.Ok) SfxBus.RaisePickup();
            RefreshAll();
        }

        private void SetFeedback(string msg, bool isErr)
        {
            _feedbackMsg = msg ?? "";
            _feedbackIsError = isErr;
            RefreshFeedback();
        }

        private void RefreshFeedback()
        {
            if (_feedbackLbl == null) return;
            _feedbackLbl.text = string.IsNullOrEmpty(_feedbackMsg)
                ? ""
                : (_feedbackIsError ? "⚠ " + _feedbackMsg : "✓ " + _feedbackMsg);
            _feedbackLbl.EnableInClassList("shipmenu-feedback-txt--ok", !_feedbackIsError && !string.IsNullOrEmpty(_feedbackMsg));
            _feedbackLbl.EnableInClassList("shipmenu-feedback-txt--err", _feedbackIsError);
        }

        private static Texture2D LoadIcon(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (IconCache.TryGetValue(resourcePath, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null)
            {
                var sp = Resources.Load<Sprite>(resourcePath);
                if (sp != null) tex = sp.texture;
            }
            IconCache[resourcePath] = tex;
            return tex;
        }
    }
}
