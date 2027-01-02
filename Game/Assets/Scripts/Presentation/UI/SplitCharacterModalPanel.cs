using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Market;
using PlanetDiscover.Core.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public enum CharacterModalTab
    {
        Inventory = 0,
        Equipment = 1,
        Clan = 2,
        /// <summary>Alias legado para atalhos/testes — a 3ª aba foi substituída pela Organização do Clã.</summary>
        Consumables = 2,
        SkillTree = 3,
        Attributes = 4,
        Professions = 5,
        Party = 6,
        Missions = 7,
        Passives = 8,
        Pets = 9
    }

    /// <summary>
    /// Ficha / inventário em TELA CHEIA (Full Screen AAA — sem meia tela):
    /// - Ocupa 100% da tela em 2 colunas lado a lado: conteúdo da aba à esquerda (~60%) e palco 3D amplo do herói à direita (~40%).
    /// - Abas no topo (Inventário, Equipamentos, Clã, Magias, Nível, Profissões, Grupo, Missões, Passivas, Pets), drag/equip, tooltips de comparação, gemas e suporte a gamepad.
    /// - Palco 3D com Idle ereto limpo, rotação por mouse (arrastar), botões ou analógico direito do controle.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel : MonoBehaviour
    {
        public static event Action<CombatUnitState> OnUnitEquipmentChanged;
        public event Action OnOpenGlobalMarketClicked;

        private void NotifyUnitEquipmentChanged()
        {
            if (_unit != null)
            {
                _partyFormationStage?.RefreshSlotEquipment(_unit);
                OnUnitEquipmentChanged?.Invoke(_unit);
            }
        }

        private UIThemeAndPanelManager _ui;
        private Hero3DInspectionStage _heroStage;
        private CombatFloatingFeedbackController _feedback;
        private VoiceLineService _voiceService;
        private GameSession _session;
        private CombatUnitState _unit;
        private InventorySystem _inventory;
        private MedicalBackpackState _backpack;
        private GameSession _subscribedSession;
        private bool _isHandlingSessionStateChanged;
        private InventorySystem _lastRenderedInventoryRef;
        private ulong _lastRenderedInventoryGridHash;
        private static PlanetSurfaceRenderer _cachedPlanetSurfaceRenderer;
        private bool _heroStagePreviewingOtherClass;

        private VisualElement _overlay;
        private VisualElement _sidebarPanel;
        private VisualElement _heroPedestalBox;
        private VisualElement _leftContentContainer;
        private VisualElement _rightHeroContainer;
        private Image _hero3DImage;
        private VisualElement _heroStageHost;
        private VisualElement _heroStageSquare;
        // Cenário da ficha (fundo full-bleed com parallax + anel zodiacal + plataforma) e camada frontal (pulso + placa): acompanham zoom/órbita/giro 3D.
        private VisualElement _heroStageEnvBack;
        private VisualElement _heroStageSanctuaryBg;
        private VisualElement _heroStageEnvFront;
        private VisualElement _heroStageRing;
        private float _appliedHeroEnvScale = -1f;
        private float _appliedHeroEnvOffsetPx = float.NaN;
        private float _appliedHeroBgScale = -1f;
        private float _appliedHeroParallaxX = float.NaN;
        private float _appliedHeroParallaxY = float.NaN;
        private float _heroRingAngle;
        private float _appliedHeroRingAngle = float.NaN;
        private Label _heroInfoName;
        private Label _heroInfoLevel;
        private CombatPowerPlaque _combatPowerPlaque;
        /// <summary>Placa de Poder de Combate do pedestal (testes/capturas).</summary>
        public CombatPowerPlaque CombatPowerPlaqueElement => _combatPowerPlaque;
        private Label _heroInfoVitals;
        private VisualElement _heroHpBarFill;
        private VisualElement _heroMpBarFill;
        private Label _heroHpBarValue;
        private Label _heroMpBarValue;
        private float _inventoryCellStep = 40f;
        private float _lastInvContainerWidth;
        private float _lastInvContainerHeight;
        private CharacterModalTab _activeTab = CharacterModalTab.Attributes;
        private CoreAttributeType _selectedAttribute = CoreAttributeType.Strength;
        private string _selectedSkillId = "";
        private string _selectedBagPlacementId = "";
        private string _selectedGemIdForSocket = "";

        // Estado de Drag-and-Drop + Tooltip de Comparação no Hover + Menu de Contexto (botão direito) na Grade 10x8
        private InventoryGridPlacement _draggingPlacement;
        private Vector2 _dragStartPointerPos;
        private bool _isActivelyDragging;
        private VisualElement _dragGhostEl;
        private VisualElement _dragDropPreviewEl;
        private VisualElement _activeGridWrapper;
        private VisualElement _hoverCompareTooltip;
        private Vector2 _hoverLastPointerPos;
        private Color _hoverTooltipAccent = CosmicTheme.Cyan;
        private ItemDefinition _hoverTooltipItemDef;
        private VisualElement _hoverTooltip3DViewport;
        private bool _hoverTooltipHas3D;
        private bool _hoverTooltipPinned;
        private bool _hoverTooltipPointerInside;
        private const string HoverTooltip3DOwnerKey = "InventoryHoverTooltip";
        private const string ContextMenu3DOwnerKey = "InventoryContextMenu3D";
        private VisualElement _itemContextBackdrop;
        private VisualElement _itemContextMenu;
        private Vector2 _itemContextLastPointerPos;
        private Color _itemContextAccent = CosmicTheme.Cyan;
        private const string ItemContextMenuModalOwnerId = "split-character-item-context-menu";
        private static readonly UnityEngine.InputSystem.Key[] ItemContextMenuDigitKeys =
        {
            UnityEngine.InputSystem.Key.Digit1,
            UnityEngine.InputSystem.Key.Digit2,
            UnityEngine.InputSystem.Key.Digit3,
            UnityEngine.InputSystem.Key.Digit4,
            UnityEngine.InputSystem.Key.Digit5,
            UnityEngine.InputSystem.Key.Digit6,
            UnityEngine.InputSystem.Key.Digit7,
            UnityEngine.InputSystem.Key.Digit8,
            UnityEngine.InputSystem.Key.Digit9
        };

        private readonly struct ItemContextMenuHotkeyEntry
        {
            public readonly int KeyNumber;
            public readonly Button Button;
            public readonly Action InvokeAction;

            public ItemContextMenuHotkeyEntry(int keyNumber, Button button, Action invokeAction)
            {
                KeyNumber = keyNumber;
                Button = button;
                InvokeAction = invokeAction;
            }
        }

        private readonly List<ItemContextMenuHotkeyEntry> _itemContextHotkeyActions = new List<ItemContextMenuHotkeyEntry>(6);
        private VisualElement _modalHeader;
        private Label _modalHeaderTitle;
        private Button _modalHeaderCloseBtn;
        private VisualElement _headerWeightChip;
        private Label _headerWeightLabel;
        private VisualElement _headerSovereignsChip;
        private Label _headerSovereignsLabel;
        private VisualElement _headerOrganicChip;
        private Label _headerOrganicLabel;
        private VisualElement _headerMineralsChip;
        private Label _headerMineralsLabel;
        private VisualElement _headerCrystalsChip;
        private Label _headerCrystalsLabel;
        private VisualElement _headerSkillSpentChip;
        private Label _headerSkillSpentLabel;
        private VisualElement _headerSkillJpChip;
        private Label _headerSkillJpLabel;
        private Vector2 _inventoryCellSize = new Vector2(64f, 64f);
        private float _lastBagItemClickTime;
        private string _lastBagClickedPlacementId = "";
        private bool _inventoryMultiSelectMode;
        private InventoryComparisonFilter _activeInventoryComparisonFilter = InventoryComparisonFilter.All;
        private readonly HashSet<string> _selectedBatchPlacementIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _batchDeleteConfirmArmed;
        private float _batchDeleteConfirmArmedAt;
        private bool _batchUseInProgress;
        private static Texture2D _cachedBatchCheckIconTex;
        private const float BatchDeleteConfirmTimeoutSeconds = 4.0f;
        private const float BatchDeleteConfirmMinArmSeconds = 0.35f;
        private float _lastSkillNodeClickTime;
        private string _lastSkillNodeClickedId = "";

        // Estado de rotação do herói 3D por arraste do mouse no palco
        private bool _isDraggingHeroStage;
        private float _lastHeroDragX;
        private float _lastHeroDragY;

        private readonly Dictionary<CharacterModalTab, Button> _tabButtons = new Dictionary<CharacterModalTab, Button>();

        public CharacterModalTab ActiveTab => _activeTab;
        public bool IsOpen => _ui != null && _ui.IsPanelOpen(ExclusivePanelId.SplitCharacterModal); // estado lógico (não lê style.display)
        public bool IsPreviewingProfessionClass => _heroStagePreviewingOtherClass;
        /// <summary>Aberto ou ainda fazendo a animação de saída: use para liberar input de jogo.</summary>
        public bool IsVisibleOrClosing => _ui != null && _ui.IsPanelVisibleOrClosing(ExclusivePanelId.SplitCharacterModal);
        public CombatUnitState CurrentUnit => _unit;
        public VisualElement HeaderWeightChipElement => _headerWeightChip;
        public VisualElement HeaderSovereignsChipElement => _headerSovereignsChip;
        public VisualElement HeaderOrganicChipElement => _headerOrganicChip;
        public VisualElement HeaderMineralsChipElement => _headerMineralsChip;
        public VisualElement HeaderCrystalsChipElement => _headerCrystalsChip;
        public VisualElement ItemContextMenuElement => _itemContextMenu;
        public VisualElement HoverCompareTooltipElement => _hoverCompareTooltip;
        public bool HoverTooltipHas3D => _hoverTooltipHas3D;
        public bool HoverTooltipPinned => _hoverTooltipPinned;
        public bool IsItemContextMenuOpen => _itemContextMenu != null && _itemContextMenu.style.display == DisplayStyle.Flex;
        public int ItemContextMenuHotkeyCount => _itemContextHotkeyActions.Count;
        public bool IsInventoryMultiSelectMode => _inventoryMultiSelectMode;
        public InventoryComparisonFilter ActiveInventoryComparisonFilter => _activeInventoryComparisonFilter;
        public int BatchSelectedCount => _selectedBatchPlacementIds.Count;
        public Vector2 CurrentInventoryCellSize => _inventoryCellSize;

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
            if (IsOpen) RefreshActiveTabContent();
            if (!_heroStagePreviewingOtherClass)
                _heroStage?.RefreshEquippedLoadout(_unit);
        }

        public void SetInventory(InventorySystem inv)
        {
            _inventory = inv ?? _inventory;
            if (IsOpen) RefreshActiveTabContent();
        }

        public void SetMedicalBackpack(MedicalBackpackState backpack)
        {
            _backpack = backpack ?? _backpack;
            if (IsOpen) RefreshActiveTabContent();
        }

        public void SetSession(GameSession session)
        {
            bool sessionChanged = !ReferenceEquals(_session, session);
            if (sessionChanged)
                UnsubscribeFromSessionState();
            _session = session;
            bool inventoryChanged = SyncInventoryFromSession(ensureSync: true);
            if (IsOpen)
            {
                SubscribeToSessionState();
                RefreshPartyRosterSwitcherBar();
                if (_activeTab == CharacterModalTab.Equipment)
                {
                    if (inventoryChanged)
                        RefreshActiveTabContent();
                    else
                        EnsureHeroStageSyncedToCurrentUnitIfNeeded();
                }
                else if (_activeTab == CharacterModalTab.Inventory
                    || inventoryChanged
                    || _activeTab == CharacterModalTab.Professions
                    || _activeTab == CharacterModalTab.Party
                    || _activeTab == CharacterModalTab.Missions
                    || _activeTab == CharacterModalTab.Passives
                    || _activeTab == CharacterModalTab.Pets)
                {
                    RefreshActiveTabContent();
                }
            }
        }

        private bool SyncInventoryFromSession(bool ensureSync)
        {
            bool inventoryChanged = false;
            if (_session != null && _session.Inventory != null)
            {
                inventoryChanged = !ReferenceEquals(_inventory, _session.Inventory);
                _inventory = _session.Inventory;
                _inventory?.MigratePetsFromBag();
                _inventory?.MigrateFarmItemsFromBag();
                _inventory?.MigrateHistoricalItemsFromBag();
            }
            if (ensureSync)
                _inventory?.EnsureGridSynchronized();
            return inventoryChanged;
        }

        private void SubscribeToSessionState()
        {
            if (!IsOpen) return;
            if (_session == null)
            {
                UnsubscribeFromSessionState();
                return;
            }
            if (ReferenceEquals(_subscribedSession, _session)) return;
            UnsubscribeFromSessionState();
            _subscribedSession = _session;
            _subscribedSession.OnStateChanged += HandleSessionStateChanged;
        }

        private void UnsubscribeFromSessionState()
        {
            if (_subscribedSession != null)
            {
                _subscribedSession.OnStateChanged -= HandleSessionStateChanged;
                _subscribedSession = null;
            }
        }

        private void HandleSessionStateChanged()
        {
            if (this == null || !IsOpen)
            {
                UnsubscribeFromSessionState();
                return;
            }
            if (_isHandlingSessionStateChanged) return;
            _isHandlingSessionStateChanged = true;
            try
            {
                bool inventoryChanged = SyncInventoryFromSession(ensureSync: false);
                if (inventoryChanged)
                {
                    _inventory?.EnsureGridSynchronized();
                    RefreshActiveTabContent();
                    return;
                }
                if (_activeTab == CharacterModalTab.Inventory || _activeTab == CharacterModalTab.Pets || (_activeTab == CharacterModalTab.Missions && _missionsSubTabIndex == MissionsHistoricalSubTabIndex))
                {
                    ulong sig = ComputeInventoryGridSignature(_inventory, _session);
                    if (!ReferenceEquals(_lastRenderedInventoryRef, _inventory) || sig != _lastRenderedInventoryGridHash)
                    {
                        _inventory?.EnsureGridSynchronized();
                        RefreshActiveTabContent();
                        return;
                    }
                }
                RefreshHeaderResourceIndicators();
            }
            finally
            {
                _isHandlingSessionStateChanged = false;
            }
        }

        private static void MixHash(ref ulong hash, int value)
        {
            unchecked
            {
                hash ^= (uint)value;
                hash *= 1099511628211UL;
            }
        }

        private static void MixHash(ref ulong hash, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                MixHash(ref hash, 0);
                return;
            }
            unchecked
            {
                MixHash(ref hash, value.Length);
                for (int i = 0; i < value.Length; i++)
                {
                    hash ^= value[i];
                    hash *= 1099511628211UL;
                }
            }
        }

        private static ulong ComputeInventoryGridSignature(InventorySystem inv, GameSession session = null)
        {
            if (inv == null && session == null) return 0UL;
            ulong h = 14695981039346656037UL;
            if (inv != null)
            {
                MixHash(ref h, inv.InfiniteBackpack ? 1 : 0);
                MixHash(ref h, inv.MaxSlots);
                MixHash(ref h, inv.MaxWeight.GetHashCode());

                if (inv.Stacks != null)
                {
                    MixHash(ref h, inv.Stacks.Count);
                    for (int i = 0; i < inv.Stacks.Count; i++)
                    {
                        var s = inv.Stacks[i];
                        if (s == null) { MixHash(ref h, -1); continue; }
                        MixHash(ref h, s.ItemId);
                        MixHash(ref h, (int)s.Quality);
                        MixHash(ref h, s.Quantity);
                    }
                }
                else
                {
                    MixHash(ref h, -2);
                }

                if (inv.GridPlacements != null)
                {
                    MixHash(ref h, inv.GridPlacements.Count);
                    for (int i = 0; i < inv.GridPlacements.Count; i++)
                    {
                        var p = inv.GridPlacements[i];
                        if (p == null) { MixHash(ref h, -1); continue; }
                        MixHash(ref h, p.PlacementId);
                        MixHash(ref h, p.ItemId);
                        MixHash(ref h, (int)p.Quality);
                        MixHash(ref h, p.Quantity);
                        MixHash(ref h, p.GridX);
                        MixHash(ref h, p.GridY);
                        MixHash(ref h, p.Width);
                        MixHash(ref h, p.Height);
                    }
                }
                else
                {
                    MixHash(ref h, -2);
                }

                if (inv.OverflowMailbox != null)
                {
                    MixHash(ref h, inv.OverflowMailbox.Count);
                    for (int i = 0; i < inv.OverflowMailbox.Count; i++)
                    {
                        var st = inv.OverflowMailbox[i];
                        if (st == null) { MixHash(ref h, -1); continue; }
                        MixHash(ref h, st.ItemId);
                        MixHash(ref h, (int)st.Quality);
                        MixHash(ref h, st.Quantity);
                    }
                }
                else
                {
                    MixHash(ref h, -2);
                }

                if (inv.OwnedPetIds != null)
                {
                    MixHash(ref h, inv.OwnedPetIds.Count);
                    for (int i = 0; i < inv.OwnedPetIds.Count; i++)
                        MixHash(ref h, inv.OwnedPetIds[i]);
                }
                else
                {
                    MixHash(ref h, -2);
                }

                if (inv.FarmStacks != null)
                {
                    MixHash(ref h, inv.FarmStacks.Count);
                    for (int i = 0; i < inv.FarmStacks.Count; i++)
                    {
                        var fs = inv.FarmStacks[i];
                        if (fs == null) { MixHash(ref h, -1); continue; }
                        MixHash(ref h, fs.ItemId);
                        MixHash(ref h, (int)fs.Quality);
                        MixHash(ref h, fs.Quantity);
                    }
                }
                else
                {
                    MixHash(ref h, -2);
                }

                if (inv.HistoricalStacks != null)
                {
                    MixHash(ref h, inv.HistoricalStacks.Count);
                    for (int i = 0; i < inv.HistoricalStacks.Count; i++)
                    {
                        var hs = inv.HistoricalStacks[i];
                        if (hs == null) { MixHash(ref h, -1); continue; }
                        MixHash(ref h, hs.ItemId);
                        MixHash(ref h, (int)hs.Quality);
                        MixHash(ref h, hs.Quantity);
                    }
                }
                else
                {
                    MixHash(ref h, -2);
                }
            }
            else
            {
                MixHash(ref h, -3);
            }

            if (session?.PlayerSquad != null)
            {
                MixHash(ref h, session.PlayerSquad.Count);
                for (int i = 0; i < session.PlayerSquad.Count; i++)
                {
                    var u = session.PlayerSquad[i];
                    if (u == null) { MixHash(ref h, -1); continue; }
                    MixHash(ref h, u.UnitId);
                    MixHash(ref h, u.EquippedPetId);
                }
            }
            else
            {
                MixHash(ref h, -2);
            }

            if (session?.ReserveSquad != null)
            {
                MixHash(ref h, session.ReserveSquad.Count);
                for (int i = 0; i < session.ReserveSquad.Count; i++)
                {
                    var u = session.ReserveSquad[i];
                    if (u == null) { MixHash(ref h, -1); continue; }
                    MixHash(ref h, u.UnitId);
                    MixHash(ref h, u.EquippedPetId);
                }
            }
            else
            {
                MixHash(ref h, -2);
            }

            bool isFarmMode = session != null && session.CurrentMode == GameModeState.FarmAndExplore;
            bool isInChapter01KharDun = session != null && session.IsInChapter01KharDun;
            bool isActivePlanetConquered = session != null && session.IsActivePlanetConquered;
            Scene activeScene = SceneManager.GetActiveScene();
            string activeSceneName = activeScene.name;
            bool isBaseScene = FarmMenuAvailabilityRules.IsPlanetaryBaseScene(activeSceneName);
            bool squadActive = PlanetDiscover.Presentation.SquadBattle.SquadBattleLauncher.IsActive;
            bool surfaceVisible = false;
            bool farmMenuAvailable = false;
            if (isFarmMode && !isInChapter01KharDun && isActivePlanetConquered && isBaseScene && !squadActive)
            {
                if (_cachedPlanetSurfaceRenderer == null || _cachedPlanetSurfaceRenderer.gameObject.scene != activeScene)
                    _cachedPlanetSurfaceRenderer = FindFirstObjectByType<PlanetSurfaceRenderer>(FindObjectsInactive.Include);
                surfaceVisible = _cachedPlanetSurfaceRenderer != null && _cachedPlanetSurfaceRenderer.IsWorldVisible;
                farmMenuAvailable = FarmMenuAvailabilityRules.IsFarmMenuAvailable(
                    isFarmMode,
                    isInChapter01KharDun,
                    isActivePlanetConquered,
                    activeSceneName,
                    squadActive,
                    surfaceVisible);
            }
            MixHash(ref h, farmMenuAvailable ? 1 : 0);
            MixHash(ref h, isFarmMode ? 1 : 0);
            MixHash(ref h, isInChapter01KharDun ? 1 : 0);
            MixHash(ref h, isActivePlanetConquered ? 1 : 0);
            MixHash(ref h, isBaseScene ? 1 : 0);
            MixHash(ref h, squadActive ? 1 : 0);
            MixHash(ref h, surfaceVisible ? 1 : 0);

            return h;
        }

        private GameSession ResolveSession()
        {
            if (_session != null) return _session;
            var boot = FindFirstObjectByType<GameBootstrapController>();
            if (boot != null && boot.Session != null)
            {
                _session = boot.Session;
                return _session;
            }
            return null;
        }

        private static GameLanguage UiLang => GameSettingsManager.CurrentLanguage;

        public void Open(CharacterModalTab tab = CharacterModalTab.Attributes)
        {
            _activeTab = tab;
            _inventorySortAppliedThisOpen = false;
            if (tab != CharacterModalTab.Professions)
                _inspectingProfessionClassId = "";
            if (tab == CharacterModalTab.Inventory) PlanetDiscover.Presentation.Audio.SfxBus.HintNextPanel(PlanetDiscover.Presentation.Audio.SfxBus.InventoryPanelHint); // abre na aba Inventário: ui/inventory_open (SfxEventRouter)
            _ui.OpenExclusive(ExclusivePanelId.SplitCharacterModal);
            HudSafeArea.SetRightInset(0f);
            BgmMusicPlayerOverlay.Instance?.SetDiscreetModalMode(true);
            ApplySidebarLayoutFromOverlay();
            SyncTabActiveVisuals();
            ResolveSession();
            SyncInventoryFromSession(ensureSync: true);
            _inventory?.MigratePetsFromBag();
            _inventory?.MigrateFarmItemsFromBag();
            _inventory?.MigrateHistoricalItemsFromBag();
            SubscribeToSessionState();
            RefreshActiveTabContent();
            _combatPowerPlaque?.PlayOpen(Time.realtimeSinceStartup); // número do Poder de Combate conta de 0 ao valor ao abrir
        }

        public void Close()
        {
            UnsubscribeFromSessionState();
            // Pontos colocados na aba Nível sem clicar em SALVAR voltam para redistribuição ao fechar a janela!
            if (_unit != null && _unit.HasPendingAttributeDraft)
                RevertPendingAttributeDraft(silent: false);
            CancelActiveBagDrag();
            HideHoverComparisonTooltip(force: true);
            CloseItemContextMenu();
            CloseInventoryTypeFilterMenu();
            CloseInventoryRibbonDropdownMenus();
            _activeInventoryComparisonFilter = InventoryComparisonFilter.All;
            _inventoryMultiSelectMode = false;
            _selectedBatchPlacementIds.Clear();
            _batchDeleteConfirmArmed = false;
            _activeInventoryCompartment = InventoryCompartment.Bag;
            _farmDiscardConfirmArmed = false;
            _farmDiscardConfirmMode = string.Empty;
            _farmCardRefs.Clear();
            _farmVisibleStacks.Clear();
            _farmTabRoot = null;
            _farmInspectorHost = null;
            _selectedHistoricalItemId = string.Empty;
            _selectedHistoricalStackKey = null;
            _activeHistoricalCategoryFilter = HistoricalInventoryCategoryFilter.All;
            _historicalTabRoot = null;
            _historicalInspectorHost = null;
            _historicalCardRefs?.Clear();
            _historicalVisibleStacks?.Clear();
            RefreshInventoryMultiSelectToggleVisual();
            Item3DInspectionStage.ReleaseOwnerIfExists(HoverTooltip3DOwnerKey);
            Item3DInspectionStage.ReleaseOwnerIfExists(ContextMenu3DOwnerKey);
            Item3DInspectionStage.ReleaseOwnerIfExists(PetsTab3DOwnerKey);
            CloseQuickUseSlotPicker();
            CloseSkillLevelUpModal();
            CloseSkillHotbarPicker();
            CloseAutoLevelUpDestinyModal();
            CloseSpeedStatModal();
            CloseProfessionActivatedModal();
            PotionActivationAlertModal.DismissIfOpen();
            ClearProfessionSilhouetteAuraTarget();
            ClearProfessionConstellationVfx();
            ClearSkillTreeVfxLayers();
            ClearAstralPassivesViewRefs();
            _quickSkillFxSkillId = "";
            _quickSkillFxNodeBox = null;
            _quickSkillFxBurstOverlay = null;
            _isDraggingHeroStage = false;
            _inspectingProfessionClassId = "";
            RestoreHeroStageToActiveUnitIfNeeded();
            _heroStage?.SetStageVisible(false);
            SetPartyFormationStageVisible(false);
            BgmMusicPlayerOverlay.Instance?.SetDiscreetModalMode(false);
            HudSafeArea.SetRightInset(0f);
            _ui.CloseAll();
        }

        public void Toggle(CharacterModalTab tab = CharacterModalTab.Attributes)
        {
            if (IsOpen && _activeTab == tab)
                Close();
            else
            {
                ResolveSession();
                SyncInventoryFromSession(ensureSync: false);
                Open(tab);
            }
        }

        private int _subModalClosedFrame = -1;

        private void Update()
        {
            if (!IsOpen) return;
            DesktopInputRouter.PollActiveDeviceAndRumble();
            UpdateProfessionActivatedCosmicVfx();
            UpdateProfessionSilhouetteAuraVfx();
            UpdateProfessionRadarSciFiVfx();
            UpdateProfessionConstellationVfx();
            UpdateSkillUpgradeNextGenVfx();
            UpdateSkillTreeConstellationVfx();
            UpdateAstralPassivesVfx();
            UpdateCharacterNavBridgeVfx();
            if (Item3DFullInspectorModal.IsOpenOrClosedThisFrame) return;
            if (PotionActivationAlertModal.IsAnyOpen || Time.frameCount <= PotionActivationAlertModal.LastDismissedFrame) return;

            // Suporte Completo a Teclado ([Q]/[E] alternam abas, [ESC] fecha) + Controle (Gamepad LB/RB/B):
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (IsProfessionActivatedModalOpen)
            {
                if (DesktopInputRouter.WasCloseModalPressed()
                    || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)))
                {
                    CloseProfessionActivatedModal();
                    _subModalClosedFrame = Time.frameCount;
                }
                return;
            }
            if (IsAutoLevelUpModalOpen)
            {
                if (DesktopInputRouter.WasCloseModalPressed() && !LevelUpPointsTutorial.IsMandatoryAutoEvolutionModalStep)
                    TryConsumeCancelForSubModal();
                return;
            }
            if (IsSkillHotbarPickerOpen)
            {
                if (DesktopInputRouter.WasCloseModalPressed())
                    TryConsumeCancelForSubModal();
                return;
            }
            if (IsSkillLevelUpModalOpen)
            {
                if (DesktopInputRouter.WasCloseModalPressed())
                {
                    TryConsumeCancelForSubModal();
                }
                else if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                {
                    if (_skillUpgradeConsumed)
                        CloseSkillLevelUpModal();
                    else
                        ConfirmPendingSkillUpgrade();
                }
                return;
            }
            if (IsProfessionUnlockPopupOpen)
            {
                if (DesktopInputRouter.WasCloseModalPressed())
                    TryConsumeCancelForSubModal();
                return;
            }
            if (IsGemSocketOverlayOpen)
            {
                if (DesktopInputRouter.WasCloseModalPressed())
                {
                    TryConsumeCancelForSubModal();
                    return;
                }
                HandleGemSocketOverlayInput(); // SplitCharacterModalPanel.GemSockets.cs
                return;
            }
            if (IsSpeedStatModalOpen)
            {
                if (DesktopInputRouter.WasCloseModalPressed())
                {
                    TryConsumeCancelForSubModal();
                    return;
                }
                HandleSpeedStatModalInput(); // SplitCharacterModalPanel.SpeedStat.cs
                return;
            }
            if (_batchDeleteConfirmArmed && Time.unscaledTime - _batchDeleteConfirmArmedAt > BatchDeleteConfirmTimeoutSeconds)
            {
                DisarmBatchDeleteConfirm();
                if (!IsItemContextMenuOpen && _activeTab == CharacterModalTab.Inventory)
                    RebuildLeftContent();
            }
            if (IsItemContextMenuOpen)
            {
                if (DesktopInputRouter.WasCloseModalPressed())
                {
                    TryConsumeCancelForSubModal();
                    return;
                }
                if (!PlanetDiscover.Presentation.Input.GameInputBindings.IsListening
                    && !PlanetDiscover.Presentation.Input.GameInputBindings.IsTextInputFocused())
                {
                    HandleItemContextMenuHotkeyInput(kb);
                }
                return;
            }
            if (DesktopInputRouter.WasCloseModalPressed())
            {
                if (LevelUpPointsTutorial.IsMandatoryActive || LevelUpPointsTutorial.CancelConsumedFrame == Time.frameCount)
                    return;
                if (TryConsumeCancelForSubModal())
                    return;
                Close();
                return;
            }
            bool textFocused = PlanetDiscover.Presentation.Input.GameInputBindings.IsTextInputFocused();
            if (!textFocused)
            {
                HandleHoverTooltip3DInteraction(kb);
                HandleAstralPassivesHotkeyInput(kb);
            }
            if (!LevelUpPointsTutorial.IsMandatoryActive)
            {
                if (DesktopInputRouter.WasTabPrevPressed() || (!textFocused && kb != null && kb.qKey.wasPressedThisFrame))
                {
                    SelectPreviousTab();
                    return;
                }
                if (DesktopInputRouter.WasTabNextPressed() || (!textFocused && kb != null && kb.eKey.wasPressedThisFrame))
                {
                    SelectNextTab();
                    return;
                }
            }
            Vector2 rStick = DesktopInputRouter.GetRightStickVector();
            if (_activeTab == CharacterModalTab.Party && _partyFormationStage != null)
            {
                if (Mathf.Abs(rStick.x) > 0.05f)
                    _partyFormationStage.OrbitHorizontal(rStick.x * 110f * Time.unscaledDeltaTime);
                if (Mathf.Abs(rStick.y) > 0.12f)
                    _partyFormationStage.ZoomCamera(-rStick.y * 10f * Time.unscaledDeltaTime);
            }
            else if (_heroStage != null && (_activeTab == CharacterModalTab.Equipment || IsInspectingUnlockedProfession3D()))
            {
                if (Mathf.Abs(rStick.x) > 0.05f)
                    _heroStage.RotateCharacter(rStick.x * 130f * Time.unscaledDeltaTime);
                if (Mathf.Abs(rStick.y) > 0.12f)
                    _heroStage.ZoomCamera(-rStick.y * 12f * Time.unscaledDeltaTime);
            }
            if (IsPedestalPulseActive)
                _heroPedestalPulseOverlay?.MarkDirtyRepaint();
            SyncHeroStageEnvironmentWithCamera();
            // Garante redesenho contínuo do RenderTexture 3D no UI Toolkit mesmo com o mouse parado.
            _hero3DImage?.MarkDirtyRepaint();
            _professionDetail3DImage?.MarkDirtyRepaint();
            UpdatePartyFormationTabVisuals();
            if (_activeTab == CharacterModalTab.Clan)
                TickClanTabVisuals();
        }

        private void OnDisable()
        {
            HideHoverComparisonTooltip(force: true);
            CloseItemContextMenu();
            _activeInventoryComparisonFilter = InventoryComparisonFilter.All;
            _inventoryMultiSelectMode = false;
            _selectedBatchPlacementIds.Clear();
            _batchDeleteConfirmArmed = false;
            _farmDiscardConfirmArmed = false;
            _farmDiscardConfirmMode = string.Empty;
            _farmCardRefs.Clear();
            _farmVisibleStacks.Clear();
            _farmTabRoot = null;
            _farmInspectorHost = null;
            _selectedHistoricalItemId = string.Empty;
            _selectedHistoricalStackKey = null;
            _historicalTabRoot = null;
            _historicalInspectorHost = null;
            _historicalCardRefs?.Clear();
            _historicalVisibleStacks?.Clear();
            Item3DInspectionStage.ReleaseOwnerIfExists(HoverTooltip3DOwnerKey);
            Item3DInspectionStage.ReleaseOwnerIfExists(PetsTab3DOwnerKey);
            UnsubscribeFromSessionState();
            SetPartyFormationStageVisible(false);
            _heroStage?.SetStageVisible(false);
        }

        private void OnDestroy()
        {
            HideHoverComparisonTooltip(force: true);
            CloseItemContextMenu();
            _activeInventoryComparisonFilter = InventoryComparisonFilter.All;
            _inventoryMultiSelectMode = false;
            _selectedBatchPlacementIds.Clear();
            _batchDeleteConfirmArmed = false;
            _farmDiscardConfirmArmed = false;
            _farmDiscardConfirmMode = string.Empty;
            _farmCardRefs.Clear();
            _farmVisibleStacks.Clear();
            _farmTabRoot = null;
            _farmInspectorHost = null;
            _selectedHistoricalItemId = string.Empty;
            _selectedHistoricalStackKey = null;
            _historicalTabRoot = null;
            _historicalInspectorHost = null;
            _historicalCardRefs?.Clear();
            _historicalVisibleStacks?.Clear();
            Item3DInspectionStage.ReleaseOwnerIfExists(HoverTooltip3DOwnerKey);
            Item3DInspectionStage.ReleaseOwnerIfExists(PetsTab3DOwnerKey);
            UnsubscribeFromSessionState();
            SetPartyFormationStageVisible(false);
            _partyFormationStage?.ReleaseBackdropVideoResources();
            UnhookClanTabService();
            DisposeProfessionSilhouetteAuraResources();
        }

        private static bool IsAltModifierHeld()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed);
        }

        private void HandleHoverTooltip3DInteraction(UnityEngine.InputSystem.Keyboard kb)
        {
            if (!_hoverTooltipHas3D || _hoverCompareTooltip == null || _hoverCompareTooltip.style.display != DisplayStyle.Flex)
                return;

            bool altHeld = IsAltModifierHeld();
            if (altHeld && !_hoverTooltipPinned)
            {
                _hoverTooltipPinned = true;
                _hoverCompareTooltip.pickingMode = PickingMode.Position;
                Item3DViewportFactory.SetViewportInteractive(_hoverTooltip3DViewport, true);
            }
            else if (!altHeld && _hoverTooltipPinned && !_hoverTooltipPointerInside)
            {
                _hoverTooltipPinned = false;
                _hoverCompareTooltip.pickingMode = PickingMode.Ignore;
                Item3DViewportFactory.SetViewportInteractive(_hoverTooltip3DViewport, false);
            }

            if (kb == null) return;
            var stage = Item3DInspectionStage.Instance;
            if (stage == null) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float ox = 0f, oy = 0f;
            if (kb.leftArrowKey.isPressed) ox -= 220f * dt;
            if (kb.rightArrowKey.isPressed) ox += 220f * dt;
            if (kb.upArrowKey.isPressed) oy += 195f * dt;
            if (kb.downArrowKey.isPressed) oy -= 195f * dt;
            if (Mathf.Abs(ox) > 0.01f || Mathf.Abs(oy) > 0.01f)
                stage.AddOrbitDelta(ox, oy);

            if (kb.vKey.wasPressedThisFrame) stage.ToggleUndersideView();
            if (kb.rKey.wasPressedThisFrame) stage.ResetOrbit();
            if (kb.lKey.wasPressedThisFrame) stage.CycleLightingPreset();
            if (kb.fKey.wasPressedThisFrame && _hoverTooltipItemDef != null)
            {
                var captured = _hoverTooltipItemDef;
                Color accent = _hoverTooltipAccent;
                HideHoverComparisonTooltip(force: true);
                Item3DFullInspectorModal.OpenItem(captured, accent, enhanceLevel: BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(ResolveSession()?.WeaponEnchants, captured));
            }
        }

        /// <summary>
        /// Fecha apenas o sub-modal ativo dentro da Ficha (ex.: Escolher Slot de Uso Rápido, Auto Evolução,
        /// Confirmação de Magia, Profissão Ativada, Gemas, Speed, Menu de Contexto) sem fechar a Ficha inteira.
        /// Idempotente no mesmo frame para evitar que GameplayShortcutRouter.Poll e Update fechem os dois juntos.
        /// </summary>
        public bool TryConsumeCancelForSubModal()
        {
            if (_subModalClosedFrame == Time.frameCount) return true;
            if (PotionActivationAlertModal.IsAnyOpen) { PotionActivationAlertModal.DismissIfOpen(); _subModalClosedFrame = Time.frameCount; return true; }
            if (Time.frameCount <= PotionActivationAlertModal.LastDismissedFrame) { _subModalClosedFrame = Time.frameCount; return true; }
            if (Item3DFullInspectorModal.IsAnyOpen) { Item3DFullInspectorModal.Instance.Close(); _subModalClosedFrame = Time.frameCount; return true; }
            if (_hoverTooltipPinned) { HideHoverComparisonTooltip(force: true); _subModalClosedFrame = Time.frameCount; return true; }
            if (IsProfessionActivatedModalOpen) { CloseProfessionActivatedModal(); _subModalClosedFrame = Time.frameCount; return true; }
            if (IsAutoLevelUpModalOpen) { CloseAutoLevelUpDestinyModal(); _subModalClosedFrame = Time.frameCount; return true; }
            if (IsSkillHotbarPickerOpen) { CloseSkillHotbarPicker(); _subModalClosedFrame = Time.frameCount; return true; }
            if (IsSkillLevelUpModalOpen) { CancelPendingSkillUpgrade(); _subModalClosedFrame = Time.frameCount; return true; }
            if (IsProfessionUnlockPopupOpen) { CloseProfessionUnlockModal(); _subModalClosedFrame = Time.frameCount; return true; }
            if (IsGemSocketOverlayOpen) { CloseGemSocketOverlay(); _subModalClosedFrame = Time.frameCount; return true; }
            if (IsSpeedStatModalOpen) { CloseSpeedStatModal(); _subModalClosedFrame = Time.frameCount; return true; }
            if (IsQuickUseSlotPickerOpen) { CloseQuickUseSlotPicker(); _subModalClosedFrame = Time.frameCount; return true; }
            if (IsInventoryTypeFilterMenuOpen) { CloseInventoryTypeFilterMenu(); _subModalClosedFrame = Time.frameCount; return true; }
            if (IsInventoryRibbonDropdownOpen) { CloseInventoryRibbonDropdownMenus(); _subModalClosedFrame = Time.frameCount; return true; }
            if (IsItemContextMenuOpen) { CloseItemContextMenu(); _subModalClosedFrame = Time.frameCount; PlanetDiscover.Presentation.Input.UIInputBlocker.SwallowPointer(); return true; }
            if (_inventoryMultiSelectMode) { ExitInventoryMultiSelectMode(); _subModalClosedFrame = Time.frameCount; PlanetDiscover.Presentation.Input.UIInputBlocker.SwallowPointer(); return true; }
            if (_activeTab == CharacterModalTab.Equipment && _equipSlotDrawerOpen) { CloseRightSideEquipPicker(); _subModalClosedFrame = Time.frameCount; return true; }
            if (_activeTab == CharacterModalTab.SkillTree && !string.IsNullOrEmpty(_selectedSkillId))
            {
                _selectedSkillId = "";
                _lastSkillNodeClickedId = string.Empty;
                RefreshActiveTabContent();
                _subModalClosedFrame = Time.frameCount;
                return true;
            }
            return false;
        }

        public const int TotalCharacterModalTabs = 10;

        public void SelectPreviousTab()
        {
            int prev = ((int)_activeTab - 1 + TotalCharacterModalTabs) % TotalCharacterModalTabs;
            SelectTab((CharacterModalTab)prev);
        }

        public void SelectNextTab()
        {
            int next = ((int)_activeTab + 1) % TotalCharacterModalTabs;
            SelectTab((CharacterModalTab)next);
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

            // Header: "FICHA / INVENTÁRIO" + Peso (ícone vetorial procedural) + Soberanos (ícone oficial) + Fechar
            var header = new VisualElement();
            header.name = "character_modal_header";
            header.AddToClassList("pd-panel-header");
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.flexShrink = 0;
            header.style.minHeight = 46f;
            header.style.paddingTop = 6f;
            header.style.paddingBottom = 8f;
            header.style.marginBottom = 8f;
            header.style.overflow = Overflow.Visible;
            _modalHeader = header;

            var title = new Label("FICHA / INVENTÁRIO");
            title.AddToClassList("pd-title");
            title.AddToClassList(PDDesignSystem.TypoFixedClass);
            title.style.fontSize = 20;
            title.style.flexGrow = 0;
            title.style.flexShrink = 0;
            title.style.marginTop = 0;
            title.style.marginBottom = 0;
            title.style.paddingTop = 0;
            title.style.paddingBottom = 0;
            title.style.marginRight = CosmicTheme.Space16;
            title.style.whiteSpace = WhiteSpace.NoWrap;
            title.style.unityTextAlign = TextAnchor.MiddleLeft;
            title.style.alignSelf = Align.Center;
            title.style.overflow = Overflow.Visible;
            _modalHeaderTitle = title;

            var headerStatsRow = new VisualElement { name = "character_header_stats" };
            headerStatsRow.style.flexDirection = FlexDirection.Row;
            headerStatsRow.style.flexWrap = Wrap.Wrap;
            headerStatsRow.style.alignItems = Align.Center;
            headerStatsRow.style.alignContent = Align.Center;
            headerStatsRow.style.justifyContent = Justify.FlexStart;
            headerStatsRow.style.flexGrow = 1;
            headerStatsRow.style.flexShrink = 1;
            headerStatsRow.style.minWidth = 0;
            headerStatsRow.style.marginRight = 8f;
            headerStatsRow.style.overflow = Overflow.Visible;

            _headerWeightChip = BuildHeaderWeightChip(out _headerWeightLabel);
            _headerSovereignsChip = BuildHeaderSovereignsChip(out _headerSovereignsLabel);
            _headerOrganicChip = BuildHeaderOrganicChip(out _headerOrganicLabel);
            _headerMineralsChip = BuildHeaderMineralsChip(out _headerMineralsLabel);
            _headerCrystalsChip = BuildHeaderCrystalsChip(out _headerCrystalsLabel);
            _headerSkillSpentChip = BuildHeaderSkillBadgeChip("skill_tree_spent_badge", "EVOLUÇÃO: 0 / 0", CosmicTheme.Cyan, CosmicTheme.TextTitle, "Pontos evoluídos na árvore de habilidades", out _headerSkillSpentLabel);
            _headerSkillJpChip = BuildHeaderSkillBadgeChip("skill_tree_jp_badge", "0 JP DISPONÍVEIS", CosmicTheme.Gold, CosmicTheme.Gold, "Pontos de Classe (JP) disponíveis para evoluir habilidades", out _headerSkillJpLabel);
            _headerSkillSpentChip.style.display = DisplayStyle.None;
            _headerSkillJpChip.style.display = DisplayStyle.None;
            headerStatsRow.Add(_headerWeightChip);
            headerStatsRow.Add(_headerSovereignsChip);
            headerStatsRow.Add(_headerOrganicChip);
            headerStatsRow.Add(_headerMineralsChip);
            headerStatsRow.Add(_headerCrystalsChip);
            headerStatsRow.Add(_headerSkillSpentChip);
            headerStatsRow.Add(_headerSkillJpChip);

            var marketBtn = new Button(() =>
            {
                PlanetDiscover.Presentation.Input.UIInputBlocker.SwallowPointer();
                if (OnOpenGlobalMarketClicked != null)
                {
                    OnOpenGlobalMarketClicked.Invoke();
                    return;
                }

                var suite = FindFirstObjectByType<ExclusiveUISuiteController>();
                if (suite != null && suite.GlobalMarket != null)
                {
                    suite.OpenGlobalMarket(MarketCategory.All, 0);
                    return;
                }

                var marketPanel = FindFirstObjectByType<GlobalMarketPanel>();
                if (marketPanel != null)
                {
                    marketPanel.SetSession(_session);
                    marketPanel.OpenMarket(MarketCategory.All, 0);
                }
            }) { name = "split_header_market_btn", text = "", focusable = false };
            marketBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            marketBtn.AddToClassList(PDDesignSystem.TypoFixedClass);
            PlanetDiscover.Presentation.Input.UIInputBlocker.AllowFreeCursorModifierClicks(marketBtn);
            var marketBgIdle = new Color(0.07f, 0.07f, 0.07f, 0.94f);
            var marketBgHover = new Color(0.14f, 0.12f, 0.07f, 0.96f);
            var marketBorderIdle = new Color(0.84f, 0.70f, 0.36f, 0.72f);
            var marketBorderHover = new Color(1.00f, 0.88f, 0.50f, 0.96f);
            marketBtn.style.flexShrink = 0;
            marketBtn.style.minHeight = 32f;
            marketBtn.style.paddingTop = 4f;
            marketBtn.style.paddingBottom = 4f;
            marketBtn.style.paddingLeft = 10f;
            marketBtn.style.paddingRight = 10f;
            marketBtn.style.marginTop = 2f;
            marketBtn.style.marginBottom = 2f;
            marketBtn.style.marginLeft = 4f;
            marketBtn.style.marginRight = 4f;
            marketBtn.style.backgroundColor = marketBgIdle;
            marketBtn.style.borderTopWidth = marketBtn.style.borderBottomWidth =
                marketBtn.style.borderLeftWidth = marketBtn.style.borderRightWidth = 1f;
            marketBtn.style.borderTopColor = marketBtn.style.borderBottomColor =
                marketBtn.style.borderLeftColor = marketBtn.style.borderRightColor = marketBorderIdle;
            marketBtn.style.borderTopLeftRadius = marketBtn.style.borderTopRightRadius =
                marketBtn.style.borderBottomLeftRadius = marketBtn.style.borderBottomRightRadius = 5f;
            CosmicUi.SetButtonIconAndText(marketBtn, "Textures/UI/Market/icon_market_stall", "MERCADO", iconSizePx: 14f, gapPx: 5f);
            var marketBtnLbl = marketBtn.Q<Label>("pd_btn_png_label");
            if (marketBtnLbl != null)
            {
                marketBtnLbl.style.color = new Color(0.98f, 0.88f, 0.56f, 1f);
                marketBtnLbl.style.fontSize = 11f;
                marketBtnLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                marketBtnLbl.style.whiteSpace = WhiteSpace.NoWrap;
            }
            marketBtn.tooltip = "Abrir Mercado Global";
            marketBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                marketBtn.style.backgroundColor = marketBgHover;
                marketBtn.style.borderTopColor = marketBtn.style.borderBottomColor =
                    marketBtn.style.borderLeftColor = marketBtn.style.borderRightColor = marketBorderHover;
            });
            marketBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                marketBtn.style.backgroundColor = marketBgIdle;
                marketBtn.style.borderTopColor = marketBtn.style.borderBottomColor =
                    marketBtn.style.borderLeftColor = marketBtn.style.borderRightColor = marketBorderIdle;
            });

            var closeBtn = new Button(() => { if (!LevelUpPointsTutorial.IsMandatoryActive) Close(); }) { text = "FECHAR (ESC)" };
            closeBtn.AddToClassList("pd-btn-secondary");
            closeBtn.AddToClassList(PDDesignSystem.TypoFixedClass);
            closeBtn.style.flexShrink = 0;
            closeBtn.style.minHeight = 32f;
            closeBtn.style.paddingTop = 5f;
            closeBtn.style.paddingBottom = 5f;
            closeBtn.style.paddingLeft = 12f;
            closeBtn.style.paddingRight = 12f;
            closeBtn.style.marginTop = 2f;
            closeBtn.style.marginBottom = 2f;
            closeBtn.style.marginLeft = 4f;
            closeBtn.style.marginRight = 0f;
            closeBtn.style.whiteSpace = WhiteSpace.NoWrap;
            closeBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            _modalHeaderCloseBtn = closeBtn;

            header.Add(title);
            header.Add(headerStatsRow);
            header.Add(marketBtn);
            header.Add(closeBtn);
            panel.Add(header);

            // Astrolábio de Navegação Cósmica (Concept Art unificada: ponte alada panorâmica + trilho de energia viva + 7 emblemas cósmicos amplos)
            var tabsHeaderRow = new VisualElement { name = "character_tabs_shortcut_row" };
            EnsureCharacterNavBridgeStylesheet(tabsHeaderRow);

            var bridgeArt = new VisualElement { name = "character_nav_bridge_art", pickingMode = PickingMode.Ignore };
            bridgeArt.AddToClassList("pd-navbridge-art");
            var bridgeTex = Resources.Load<Texture2D>(CharacterNavBridgeArtResource);
            if (bridgeTex != null)
                bridgeArt.style.backgroundImage = new StyleBackground(bridgeTex);
            tabsHeaderRow.Add(bridgeArt);

            var energyRail = new VisualElement { name = "character_nav_energy_rail", pickingMode = PickingMode.Ignore };
            energyRail.AddToClassList("pd-navbridge-energy-rail");
            energyRail.generateVisualContent += ctx => PaintCharacterNavBridgeEnergyRail(ctx, energyRail.contentRect);
            _navBridgeEnergyRail = energyRail;
            tabsHeaderRow.Add(energyRail);

            var tabsBar = new VisualElement();
            tabsBar.name = "character_sidebar_tabs";
            tabsBar.AddToClassList("pd-tabs-bar");
            _navTabsBarContainer = tabsBar;

            CreateTabButton(tabsBar, CharacterModalTab.Inventory, "INVENTÁRIO", "Bolsa 10×8", "Textures/UI/Tabs/tab_inventory_icon");
            if (UiLang != GameLanguage.BR
                && _tabButtons.TryGetValue(CharacterModalTab.Inventory, out var invTabBtnInit)
                && invTabBtnInit != null)
            {
                var invSubInit = invTabBtnInit.Q<Label>("character_tab_subtitle");
                if (invSubInit != null)
                {
                    invSubInit.text = PetsTabLocalization.GetInventoryBagTabSubtitle(UiLang, _inventory != null && _inventory.InfiniteBackpack);
                    invSubInit.userData = PreLocalizedText.Marker;
                }
            }
            CreateTabButton(tabsBar, CharacterModalTab.Equipment, "EQUIP.", "11 espaços", "Textures/UI/Tabs/tab_equipment_icon");
            CreateTabButton(tabsBar, CharacterModalTab.Clan, "CLÃ", "Organização", ClanTabIconResource);
            CreateTabButton(tabsBar, CharacterModalTab.SkillTree, "MAGIAS", "Árvore astral", "Textures/UI/Tabs/tab_skilltree_icon");
            CreateTabButton(tabsBar, CharacterModalTab.Attributes, "NÍVEL", "Atributos", "Textures/UI/Tabs/tab_attributes_icon");
            CreateTabButton(tabsBar, CharacterModalTab.Professions, "PROFISSÕES", "22 Arcanos", "Textures/UI/Tabs/tab_professions_icon");
            CreateTabButton(tabsBar, CharacterModalTab.Party, "GRUPO", "Formação & IA", PartyTabIconResource);
            CreateTabButton(tabsBar, CharacterModalTab.Missions, "MISSÕES", "Crônicas", MissionsTabIconResource);
            CreateTabButton(tabsBar, CharacterModalTab.Passives, "PASSIVAS", "Matriz Astral", PassivesTabIconResource);
            var petTabLang = UiLang;
            CreateTabButton(
                tabsBar,
                CharacterModalTab.Pets,
                PetsTabLocalization.GetTabLabel(petTabLang),
                PetsTabLocalization.GetTabSubtitle(petTabLang, ComputeTotalOwnedPetsCountForUi()),
                "Textures/UI/Tabs/tab_pets_icon");
            if (petTabLang != GameLanguage.BR
                && _tabButtons.TryGetValue(CharacterModalTab.Pets, out var petsTabBtn)
                && petsTabBtn != null)
            {
                petsTabBtn.userData = PreLocalizedText.Marker;
                var petsTabLbl = petsTabBtn.Q<Label>("character_tab_label");
                if (petsTabLbl != null) petsTabLbl.userData = PreLocalizedText.Marker;
                var petsTabSub = petsTabBtn.Q<Label>("character_tab_subtitle");
                if (petsTabSub != null) petsTabSub.userData = PreLocalizedText.Marker;
            }

            tabsHeaderRow.Add(tabsBar);
            panel.Add(tabsHeaderRow);
            panel.Add(BuildPartyRosterSwitcherBar());

            // Corpo Full Screen em 2 colunas lado a lado: conteúdo amplo à esquerda + palco 3D majestoso do herói à direita
            var split = new VisualElement();
            split.name = "character_fullscreen_split";
            split.AddToClassList("pd-split-container");
            split.AddToClassList("pd-sidebar-split");
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;
            split.style.flexShrink = 1;
            split.style.flexBasis = 0;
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
            _leftContentContainer.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                if (evt.newRect.width < 100f || evt.newRect.height < 100f) return;
                Vector2 fitted = InventorySidebarLayout.CellSizeForContainer(evt.newRect.width, evt.newRect.height);
                if (!Mathf.Approximately(fitted.x, _inventoryCellSize.x) || !Mathf.Approximately(fitted.y, _inventoryCellSize.y))
                {
                    _inventoryCellSize = fitted;
                    _inventoryCellStep = Mathf.Min(fitted.x, fitted.y);
                    if (IsOpen && _activeTab == CharacterModalTab.Inventory && _activeInventoryCompartment == InventoryCompartment.Bag)
                        RebuildLeftContent();
                }
            });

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
            // Luz ambiental bem suave atrás do painel da ficha (backlight cósmico difuso)
            PDDesignSystem.AttachSoftModalBacklight(panel, null,
                new Color(0.28f, 0.78f, 1.00f, 1f),
                new Color(0.58f, 0.38f, 0.96f, 1f));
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
            ApplyHeroStageSquareSize(stageSize);
            ApplyInventoryCellSizeFromLayout(screenWidth, screenHeight);
            ApplyHeaderAndTabsResponsiveMetrics(screenWidth);
        }

        private void ApplyHeaderAndTabsResponsiveMetrics(float screenWidth)
        {
            bool ultraCompact = screenWidth < 1520f;
            bool compact = screenWidth < 1760f;

            if (_modalHeader != null)
            {
                _modalHeader.style.minHeight = ultraCompact ? 42f : (compact ? 44f : 48f);
                _modalHeader.style.paddingTop = ultraCompact ? 4f : 6f;
                _modalHeader.style.paddingBottom = ultraCompact ? 6f : 8f;
                _modalHeader.style.paddingLeft = ultraCompact ? 6f : 8f;
                _modalHeader.style.paddingRight = ultraCompact ? 6f : 8f;
                _modalHeader.style.marginBottom = ultraCompact ? 6f : 8f;
            }
            if (_modalHeaderTitle != null)
            {
                _modalHeaderTitle.style.fontSize = ultraCompact ? 16f : (compact ? 17.5f : 20f);
                _modalHeaderTitle.style.marginRight = ultraCompact ? 10f : (compact ? 12f : CosmicTheme.Space16);
            }
            if (_modalHeaderCloseBtn != null)
            {
                _modalHeaderCloseBtn.style.fontSize = ultraCompact ? 11.5f : (compact ? 12f : 13f);
                _modalHeaderCloseBtn.style.minHeight = ultraCompact ? 28f : (compact ? 30f : 32f);
                _modalHeaderCloseBtn.style.paddingLeft = _modalHeaderCloseBtn.style.paddingRight = ultraCompact ? 10f : 12f;
                _modalHeaderCloseBtn.style.paddingTop = _modalHeaderCloseBtn.style.paddingBottom = ultraCompact ? 4f : 5f;
            }

            float chipFont = ultraCompact ? 11.5f : (compact ? 12f : 13.5f);
            float chipIcon = ultraCompact ? 18f : (compact ? 19f : 22f);
            float chipPadL = compact ? 6f : 8f;
            float chipPadR = compact ? 8f : 10f;
            float chipPadV = compact ? 3f : 4f;
            float chipGapR = compact ? 6f : 8f;
            float iconGapR = compact ? 5f : 7f;

            ApplyHeaderChipMetrics(_headerWeightChip, _headerWeightLabel, "header_weight_icon", chipFont, chipIcon, chipPadL, chipPadR, chipPadV, chipGapR, iconGapR);
            ApplyHeaderChipMetrics(_headerSovereignsChip, _headerSovereignsLabel, "header_sovereigns_icon", chipFont, chipIcon, chipPadL, chipPadR, chipPadV, chipGapR, iconGapR);
            ApplyHeaderChipMetrics(_headerOrganicChip, _headerOrganicLabel, "header_organic_icon", chipFont, chipIcon, chipPadL, chipPadR, chipPadV, chipGapR, iconGapR);
            ApplyHeaderChipMetrics(_headerMineralsChip, _headerMineralsLabel, "header_minerals_icon", chipFont, chipIcon, chipPadL, chipPadR, chipPadV, chipGapR, iconGapR);
            ApplyHeaderChipMetrics(_headerCrystalsChip, _headerCrystalsLabel, "header_crystals_icon", chipFont, chipIcon, chipPadL, chipPadR, chipPadV, chipGapR, iconGapR);
            ApplyHeaderChipMetrics(_headerSkillSpentChip, _headerSkillSpentLabel, null, chipFont, 0f, chipPadR, chipPadR, chipPadV, chipGapR, 0f);
            ApplyHeaderChipMetrics(_headerSkillJpChip, _headerSkillJpLabel, null, chipFont, 0f, chipPadR, chipPadR, chipPadV, chipGapR, 0f);

            float tabIcon = ultraCompact ? 24f : (compact ? 32f : TabIconSize);
            float tabFont = ultraCompact ? 10.5f : (compact ? 12f : TabLabelFontSize);
            float tabSubFont = ultraCompact ? 8f : (compact ? 9f : 10f);
            float tabIconGap = ultraCompact ? 3f : (compact ? 4f : 7f);
            float tabPadH = ultraCompact ? 2f : (compact ? 3f : 6f);
            foreach (var kvp in _tabButtons)
            {
                var btn = kvp.Value;
                if (btn == null) continue;
                btn.style.paddingLeft = btn.style.paddingRight = tabPadH;
                var iconWrap = btn.Q("character_tab_icon_wrap");
                if (iconWrap != null)
                {
                    iconWrap.style.width = tabIcon;
                    iconWrap.style.height = tabIcon;
                    iconWrap.style.marginRight = tabIconGap;
                }
                var lbl = btn.Q<Label>("character_tab_label");
                if (lbl != null) lbl.style.fontSize = tabFont;
                var sub = btn.Q<Label>("character_tab_subtitle");
                if (sub != null) sub.style.fontSize = tabSubFont;
            }
        }

        private static void ApplyHeaderChipMetrics(
            VisualElement chip,
            Label label,
            string iconName,
            float fontSize,
            float iconSize,
            float padL,
            float padR,
            float padV,
            float marginRight,
            float iconGap)
        {
            if (chip == null) return;
            chip.style.flexShrink = 0;
            chip.style.marginLeft = 0f;
            chip.style.marginRight = marginRight;
            chip.style.marginTop = 2f;
            chip.style.marginBottom = 2f;
            chip.style.paddingLeft = padL;
            chip.style.paddingRight = padR;
            chip.style.paddingTop = padV;
            chip.style.paddingBottom = padV;
            if (label != null) label.style.fontSize = fontSize;
            if (!string.IsNullOrEmpty(iconName) && iconSize > 0f)
            {
                var icon = chip.Q(iconName);
                if (icon != null)
                {
                    icon.style.width = iconSize;
                    icon.style.height = iconSize;
                    icon.style.marginRight = iconGap;
                }
            }
        }

        private void UpdateHeroStageSizeForCurrentTab()
        {
            if (_heroStageSquare == null) return;
            float w = _overlay != null && _overlay.layout.width > 2f ? _overlay.layout.width : Screen.width;
            float h = _overlay != null && _overlay.layout.height > 2f ? _overlay.layout.height : Screen.height;
            if (w < 2f) w = 1920f;
            if (h < 2f) h = 1080f;
            float stageSize = InventorySidebarLayout.FullScreenHeroStageSize(w, h);
            ApplyHeroStageSquareSize(stageSize);
        }

        /// <summary>Escala mínima inviolável do fundo cósmico da aba EQUIP. (&gt;= 1.04 garante zero borda preta mesmo no zoom-out máximo + parallax).</summary>
        public const float MinSanctuaryBgScale = 1.06f;
        /// <summary>Escala de repouso do fundo cósmico no enquadramento 1x (permite parallax suave e recuo sutil sem jamais encolher abaixo de 1.06).</summary>
        public const float DefaultSanctuaryBgScale = 1.12f;
        /// <summary>Escala máxima do fundo cósmico no zoom-in máximo.</summary>
        public const float MaxSanctuaryBgScale = 1.85f;
        public const float EquipStageHeadViewportFromTop = 0.060f;
        public const float EquipStageFeetViewportFromTop = 0.840f;

        /// <summary>
        /// Calcula escala e parallax do fundo cósmico full-bleed (`hero_stage_sanctuary_bg`) garantindo matematicamente
        /// que `bgScale &gt;= MinSanctuaryBgScale` (&gt;= 1.06 &gt; 1.04) e que o deslocamento nunca exponha bordas pretas em nenhum
        /// nível de zoom (zoom-in ou zoom-out máximo), órbita horizontal ou pitch vertical.
        /// </summary>
        public static void ComputeHeroSanctuaryBackgroundTransform(
            float envZoomScale,
            float envOffsetViewportY,
            float yawDeltaDeg,
            float pitchDeg,
            float stageWidthPx,
            float stageHeightPx,
            out float bgScale,
            out float translateXPx,
            out float translateYPx)
        {
            float safeZoomScale = (float.IsNaN(envZoomScale) || float.IsInfinity(envZoomScale)) ? 1f : Mathf.Clamp(envZoomScale, 0.35f, 4f);
            float safeOffsetV = (float.IsNaN(envOffsetViewportY) || float.IsInfinity(envOffsetViewportY)) ? 0f : Mathf.Clamp(envOffsetViewportY, -1.5f, 1.5f);
            float safeW = (float.IsNaN(stageWidthPx) || stageWidthPx < 64f) ? 800f : stageWidthPx;
            float safeH = (float.IsNaN(stageHeightPx) || stageHeightPx < 64f) ? 800f : stageHeightPx;

            // Profundidade parallax AAA: fundo distante acompanha o zoom de forma sutil, jamais encolhendo abaixo de MinSanctuaryBgScale.
            float rawScale = safeZoomScale >= 1f
                ? DefaultSanctuaryBgScale + (safeZoomScale - 1f) * 0.42f
                : DefaultSanctuaryBgScale - (1f - safeZoomScale) * 0.35f;
            bgScale = Mathf.Clamp(rawScale, MinSanctuaryBgScale, MaxSanctuaryBgScale);

            // Margem real de sangria em pixels de cada lado (transform-origin 50% 50%) menos folga de segurança de 4 px.
            float maxSafeShiftX = Mathf.Max(0f, (bgScale - 1f) * 0.5f * safeW - 4f);
            float maxSafeShiftY = Mathf.Max(0f, (bgScale - 1f) * 0.5f * safeH - 4f);

            float desiredX = Mathf.Sin(yawDeltaDeg * Mathf.Deg2Rad) * 22f;
            float desiredY = Mathf.Clamp(pitchDeg * 0.45f, -14f, 14f) + safeOffsetV * safeH * 0.24f;

            translateXPx = Mathf.Clamp(desiredX, -maxSafeShiftX, maxSafeShiftX);
            translateYPx = Mathf.Clamp(desiredY, -maxSafeShiftY, maxSafeShiftY);
        }

        /// <summary>Força sincronização imediata do palco/fundo na aba EQUIP. (útil em testes EditMode sem Update).</summary>
        public void ForceSyncHeroStageEnvironment() => SyncHeroStageEnvironmentWithCamera();

        private void FitHeroStageToHost()
        {
            if (_heroStageSquare == null || _heroStageHost == null) return;
            float hostW = _heroStageHost.layout.width;
            float hostH = _heroStageHost.layout.height;
            if (hostW < 40f || hostH < 40f) return;

            _heroStageSquare.style.width = Length.Percent(100);
            _heroStageSquare.style.height = Length.Percent(100);
            SyncHeroPedestalPlatformMaskSize(hostW, hostH);

            if (_heroStage != null)
            {
                _heroStage.SetZoomOutLimit(Hero3DInspectionStage.EquipStageZoomOutLimit);
                bool resized = _heroStage.ResizeToViewport(hostW, hostH);
                if (resized && _hero3DImage != null && _heroStage.StageTexture != null)
                    _hero3DImage.image = _heroStage.StageTexture;
                // Personagem bem grande e nítido ocupando ~78% da altura total do palco full-bleed sem cortar cabeça/pés
                _heroStage.SetViewportFraming(EquipStageHeadViewportFromTop, EquipStageFeetViewportFromTop);
            }
            SyncHeroStageEnvironmentWithCamera();
        }

        private void ApplyHeroStageSquareSize(float fallbackSize)
        {
            if (_heroStageSquare == null) return;
            // Palco 3D AAA full-bleed: preenche 100% da coluna direita sem caixa quadrada estreita nem bordas mortas
            _heroStageSquare.style.width = Length.Percent(100);
            _heroStageSquare.style.height = Length.Percent(100);
            float w = _heroStageHost != null && _heroStageHost.layout.width > 40f ? _heroStageHost.layout.width : fallbackSize;
            float h = _heroStageHost != null && _heroStageHost.layout.height > 40f ? _heroStageHost.layout.height : fallbackSize;
            SyncHeroPedestalPlatformMaskSize(w, h);
            if (_heroStage != null && _heroStageHost != null && _heroStageHost.layout.width > 40f && _heroStageHost.layout.height > 40f)
            {
                _heroStage.SetZoomOutLimit(Hero3DInspectionStage.EquipStageZoomOutLimit);
                bool resized = _heroStage.ResizeToViewport(w, h);
                if (resized && _hero3DImage != null && _heroStage.StageTexture != null)
                    _hero3DImage.image = _heroStage.StageTexture;
                _heroStage.SetViewportFraming(EquipStageHeadViewportFromTop, EquipStageFeetViewportFromTop);
            }
            SyncHeroStageEnvironmentWithCamera();
        }

        /// <summary>
        /// A câmera 3D "voa": ao dar zoom, orbitar ou girar o herói, o pedestal/mandala/placa acompanham 1:1
        /// o enquadramento do herói enquanto o fundo cósmico full-bleed (`hero_stage_sanctuary_bg`) permanece
        /// SEMPRE &gt;= 1.06 com parallax suave e contido em `overflow: hidden` — zero borda preta ou caixa fantasma.
        /// </summary>
        private void SyncHeroStageEnvironmentWithCamera()
        {
            if (_heroStageEnvBack == null || _heroStage == null) return;
            if (!_heroStage.TryGetEnvironmentZoomTransform(out float rawScale, out float offsetV))
            {
                rawScale = 1f;
                offsetV = 0f;
            }
            float envScale = Mathf.Clamp(rawScale, 0.84f, 3.2f);
            float w = _heroStageSquare != null ? _heroStageSquare.layout.width : 0f;
            if (float.IsNaN(w) || w <= 1f) w = _heroStageHost != null && _heroStageHost.layout.width > 1f ? _heroStageHost.layout.width : 800f;
            float h = _heroStageSquare != null ? _heroStageSquare.layout.height : 0f;
            if (float.IsNaN(h) || h <= 1f) h = _heroStageHost != null && _heroStageHost.layout.height > 1f ? _heroStageHost.layout.height : 640f;
            float offsetPx = offsetV * h;
            if (Mathf.Abs(envScale - _appliedHeroEnvScale) > 0.0005f || Mathf.Abs(offsetPx - _appliedHeroEnvOffsetPx) > 0.25f || float.IsNaN(_appliedHeroEnvOffsetPx))
            {
                _appliedHeroEnvScale = envScale;
                _appliedHeroEnvOffsetPx = offsetPx;
                ApplyHeroEnvTransform(_heroStageEnvBack, envScale, offsetPx);
                ApplyHeroEnvTransform(_heroStageEnvFront, envScale, offsetPx);
            }

            // Giro + Parallax de profundidade: o anel zodiacal gira 1:1 com o herói e o fundo cósmico full-bleed
            // desliza em contra-parallax suave sempre com escala >= MinSanctuaryBgScale (1.06 >= 1.04).
            float targetYawDelta = Mathf.DeltaAngle(Hero3DInspectionStage.DefaultYawDegrees, _heroStage.YawDegrees);
            if (Application.isPlaying)
                _heroRingAngle = Mathf.MoveTowardsAngle(_heroRingAngle, targetYawDelta, Mathf.Max(60f, Mathf.Abs(Mathf.DeltaAngle(_heroRingAngle, targetYawDelta)) * 8f) * Time.unscaledDeltaTime);
            else
                _heroRingAngle = targetYawDelta;

            if (_heroStageRing != null)
            {
                if (float.IsNaN(_appliedHeroRingAngle) || Mathf.Abs(Mathf.DeltaAngle(_heroRingAngle, _appliedHeroRingAngle)) > 0.02f)
                {
                    _appliedHeroRingAngle = _heroRingAngle;
                    _heroStageRing.style.rotate = new Rotate(new Angle(-_heroRingAngle, AngleUnit.Degree));
                }
            }

            if (_heroStageSanctuaryBg != null)
            {
                ComputeHeroSanctuaryBackgroundTransform(
                    rawScale,
                    offsetV,
                    _heroRingAngle,
                    _heroStage.CurrentOrbitPitchDegrees,
                    w,
                    h,
                    out float bgScale,
                    out float parX,
                    out float parY);
                if (Mathf.Abs(bgScale - _appliedHeroBgScale) > 0.0005f
                    || float.IsNaN(_appliedHeroParallaxX)
                    || Mathf.Abs(parX - _appliedHeroParallaxX) > 0.15f
                    || Mathf.Abs(parY - _appliedHeroParallaxY) > 0.15f)
                {
                    _appliedHeroBgScale = bgScale;
                    _appliedHeroParallaxX = parX;
                    _appliedHeroParallaxY = parY;
                    _heroStageSanctuaryBg.style.scale = new Scale(new Vector3(bgScale, bgScale, 1f));
                    _heroStageSanctuaryBg.style.translate = new Translate(parX, parY, 0f);
                }
            }
        }

        private static void ApplyHeroEnvTransform(VisualElement layer, float scale, float offsetPx)
        {
            if (layer == null) return;
            layer.style.scale = new Scale(new Vector3(scale, scale, 1f));
            layer.style.translate = new Translate(0f, offsetPx, 0f);
        }

        private static VisualElement NewHeroEnvLayer(string layerName)
        {
            var layer = new VisualElement { name = layerName, pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = 0; layer.style.right = 0; layer.style.top = 0; layer.style.bottom = 0;
            layer.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50), 0f);
            return layer;
        }

        private void SyncHeroPedestalPlatformMaskSize(float stageWidth, float stageHeight)
        {
            var inner = _heroStageSquare?.Q<VisualElement>("hero_pedestal_platform_inner");
            if (inner != null)
            {
                float squareBase = Mathf.Clamp(Mathf.Min(stageWidth, stageHeight), 260f, 960f);
                inner.style.width = squareBase;
                inner.style.height = squareBase;
                inner.style.left = Mathf.Round((stageWidth - squareBase) * 0.5f);
            }
        }

        private void ApplyInventoryCellSizeFromLayout(float screenWidth, float screenHeight, bool allowRebuild = true)
        {
            bool containerResized = false;
            Vector2 newCellSize;
            if (_leftContentContainer != null && _leftContentContainer.layout.width > 100f && _leftContentContainer.layout.height > 100f)
            {
                float cw = _leftContentContainer.layout.width;
                float ch = _leftContentContainer.layout.height;
                containerResized = Mathf.Abs(cw - _lastInvContainerWidth) > 4f || Mathf.Abs(ch - _lastInvContainerHeight) > 4f;
                if (containerResized)
                {
                    _lastInvContainerWidth = cw;
                    _lastInvContainerHeight = ch;
                }
                newCellSize = InventorySidebarLayout.CellSizeForContainer(cw, ch);
            }
            else if (_activeTab != CharacterModalTab.Equipment)
            {
                float fullW = Mathf.Max(480f, screenWidth - 2f * InventorySidebarLayout.FullScreenPadding - 24f);
                float headerTabsH = _activeTab == CharacterModalTab.Inventory
                    ? InventorySidebarLayout.FullScreenHeaderAndTabsHeight - 56f
                    : InventorySidebarLayout.FullScreenHeaderAndTabsHeight;
                float bodyH = Mathf.Max(260f, screenHeight - headerTabsH - 2f * InventorySidebarLayout.FullScreenPadding);
                newCellSize = InventorySidebarLayout.CellSizeForContainer(fullW, bodyH);
            }
            else
            {
                newCellSize = InventorySidebarLayout.FullScreenCellSizeFor(screenWidth, screenHeight);
            }
            float newStep = Mathf.Min(newCellSize.x, newCellSize.y);
            bool cellChanged = !Mathf.Approximately(newCellSize.x, _inventoryCellSize.x) || !Mathf.Approximately(newCellSize.y, _inventoryCellSize.y);
            _inventoryCellSize = newCellSize;
            _inventoryCellStep = newStep;

            if (IsOpen)
                HudSafeArea.SetRightInset(0f);
            if (allowRebuild && (cellChanged || containerResized) && IsOpen && _activeTab == CharacterModalTab.Inventory && _activeInventoryCompartment == InventoryCompartment.Bag)
                RebuildLeftContent();
        }

        public const string CharacterNavBridgeStylesheetResource = "UI/CharacterNavBridge";
        public const string CharacterNavBridgeArtResource = "Textures/UI/Tabs/frame_character_nav_bridge";
        public const string CharacterNavActiveCrestResource = "Textures/UI/Tabs/frame_nav_tab_active_crest";
        public const string CharacterNavKeycapLeftResource = "Textures/UI/Tabs/btn_nav_keycap_left";
        public const string CharacterNavKeycapRightResource = "Textures/UI/Tabs/btn_nav_keycap_right";
        private static StyleSheet _characterNavBridgeSheet;
        private VisualElement _navBridgeEnergyRail;
        private VisualElement _navTabsBarContainer;
        private float _navBridgeActiveVisualCenterX = -1f;
        private float _navBridgeActiveVisualWidth = 0f;

        private static void EnsureCharacterNavBridgeStylesheet(VisualElement target)
        {
            if (target == null) return;
            if (_characterNavBridgeSheet == null)
                _characterNavBridgeSheet = Resources.Load<StyleSheet>(CharacterNavBridgeStylesheetResource);
            if (_characterNavBridgeSheet != null && !target.styleSheets.Contains(_characterNavBridgeSheet))
                target.styleSheets.Add(_characterNavBridgeSheet);
        }

        private void UpdateCharacterNavBridgeVfx()
        {
            if (_navBridgeEnergyRail != null && _navBridgeEnergyRail.panel != null)
            {
                if (_tabButtons.TryGetValue(_activeTab, out var activeBtn) && activeBtn != null && _navTabsBarContainer != null)
                {
                    Rect railRect = _navBridgeEnergyRail.contentRect;
                    if (railRect.width > 20f)
                    {
                        float targetCenterX;
                        float targetW;
                        if (activeBtn.layout.width > 10f && _navTabsBarContainer.layout.width > 10f)
                        {
                            float tabsOffsetX = _navTabsBarContainer.layout.x - _navBridgeEnergyRail.layout.x;
                            targetW = activeBtn.layout.width;
                            targetCenterX = tabsOffsetX + activeBtn.layout.x + targetW * 0.5f;
                        }
                        else
                        {
                            int tabCount = Mathf.Max(1, _navTabsBarContainer.childCount > 0 ? _navTabsBarContainer.childCount : _tabButtons.Count);
                            int idx = _navTabsBarContainer.IndexOf(activeBtn);
                            if (idx < 0) idx = Mathf.Clamp(GetOrderedTabIndex(_activeTab), 0, tabCount - 1);
                            float innerX = 2f;
                            float innerW = Mathf.Max(70f, railRect.width - 4f);
                            targetW = innerW / tabCount;
                            targetCenterX = innerX + (idx + 0.5f) * targetW;
                        }

                        if (_navBridgeActiveVisualCenterX < 0f)
                        {
                            _navBridgeActiveVisualCenterX = targetCenterX;
                            _navBridgeActiveVisualWidth = targetW;
                        }
                        else
                        {
                            float lerpK = Mathf.Clamp01(Time.unscaledDeltaTime * 14f);
                            _navBridgeActiveVisualCenterX = Mathf.Lerp(_navBridgeActiveVisualCenterX, targetCenterX, lerpK);
                            _navBridgeActiveVisualWidth = Mathf.Lerp(_navBridgeActiveVisualWidth, targetW, lerpK);
                        }
                    }
                }
                _navBridgeEnergyRail.MarkDirtyRepaint();
            }

            if (_tabButtons.TryGetValue(_activeTab, out var curActive) && curActive != null)
            {
                var glow = curActive.Q<VisualElement>("character_tab_glow");
                if (glow != null && glow.panel != null && glow.style.display == DisplayStyle.Flex)
                    glow.MarkDirtyRepaint();
            }
        }

        private static int GetOrderedTabIndex(CharacterModalTab tab)
        {
            switch (tab)
            {
                case CharacterModalTab.Inventory: return 0;
                case CharacterModalTab.Equipment: return 1;
                case CharacterModalTab.Clan: return 2;
                case CharacterModalTab.SkillTree: return 3;
                case CharacterModalTab.Attributes: return 4;
                case CharacterModalTab.Professions: return 5;
                case CharacterModalTab.Party: return 6;
                case CharacterModalTab.Missions: return 7;
                case CharacterModalTab.Passives: return 8;
                case CharacterModalTab.Pets: return 9;
                default: return 0;
            }
        }

        private void PaintCharacterNavBridgeEnergyRail(MeshGenerationContext ctx, Rect rect)
        {
            if (rect.width <= 40f || rect.height <= 12f) return;
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            float t = Application.isPlaying ? Time.unscaledTime : 0.35f;

            // Área útil interna ocupada dinamicamente por TODAS as abas montadas (7, 8, 9, 10+ abas)
            float tabsLeft = 2f;
            float tabsW = Mathf.Max(70f, rect.width - 4f);
            bool hasLiveTabsLayout = _navTabsBarContainer != null && _navTabsBarContainer.layout.width > 40f && _navBridgeEnergyRail != null;
            if (hasLiveTabsLayout)
            {
                tabsLeft = _navTabsBarContainer.layout.x - _navBridgeEnergyRail.layout.x;
                tabsW = _navTabsBarContainer.layout.width;
            }

            int tabCount = Mathf.Max(1, _navTabsBarContainer != null && _navTabsBarContainer.childCount > 0
                ? _navTabsBarContainer.childCount
                : Mathf.Max(1, _tabButtons.Count));
            int activeIdx = GetOrderedTabIndex(_activeTab);
            if (_navTabsBarContainer != null && _tabButtons.TryGetValue(_activeTab, out var activeTabEl) && activeTabEl != null)
            {
                int liveIdx = _navTabsBarContainer.IndexOf(activeTabEl);
                if (liveIdx >= 0) activeIdx = liveIdx;
            }
            activeIdx = Mathf.Clamp(activeIdx, 0, tabCount - 1);

            // 1) Divisores astronômicos sutis (fio hairline + micro-losango de ouro) entre cada slot
            float slotW = tabsW / tabCount;
            float topY = Mathf.Min(10f, rect.height * 0.22f);
            float botY = rect.height - topY;
            float midY = rect.height * 0.5f;
            for (int d = 1; d < tabCount; d++)
            {
                bool adjacentActive = (d == activeIdx || d == activeIdx + 1);
                float x = tabsLeft + d * slotW;
                if (hasLiveTabsLayout && d < _navTabsBarContainer.childCount)
                {
                    var child = _navTabsBarContainer[d];
                    if (child != null && child.layout.width > 4f)
                        x = tabsLeft + child.layout.x - 1f;
                }

                p.lineWidth = 1f;
                p.strokeColor = adjacentActive
                    ? new Color(0.95f, 0.78f, 0.36f, 0.14f)
                    : new Color(0.56f, 0.78f, 0.96f, 0.18f);
                p.BeginPath();
                p.MoveTo(new Vector2(x, topY));
                p.LineTo(new Vector2(x, botY));
                p.Stroke();

                if (!adjacentActive)
                {
                    float r = 2.2f;
                    p.fillColor = new Color(0.88f, 0.74f, 0.36f, 0.44f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, midY - r));
                    p.LineTo(new Vector2(x + r, midY));
                    p.LineTo(new Vector2(x, midY + r));
                    p.LineTo(new Vector2(x - r, midY));
                    p.ClosePath();
                    p.Fill();
                }
            }

            // 2) Micro-partículas estelares sutis deslizando ao longo do trilho cósmico superior e inferior
            for (int s = 0; s < 9; s++)
            {
                float speed = 0.045f + (s % 3) * 0.018f;
                float dir = (s % 2 == 0) ? 1f : -1f;
                float phase = Mathf.Repeat(t * speed * dir + s * 0.137f, 1f);
                float sx = tabsLeft + phase * tabsW;
                float sy = (s % 2 == 0) ? 3.0f : (rect.height - 3.0f);
                float alpha = 0.24f + 0.34f * Mathf.Sin(t * 2.2f + s * 1.7f);
                p.fillColor = (s % 3 == 0)
                    ? new Color(1.00f, 0.88f, 0.46f, alpha)
                    : new Color(0.46f, 0.94f, 1.00f, alpha);
                p.BeginPath();
                p.Arc(new Vector2(sx, sy), (s % 3 == 0) ? 1.5f : 1.15f, 0f, 360f);
                p.Fill();
            }

            // 3) Farol vivo deslizante sob a aba ativa (filamento ouro-ciano discreto integrado à borda da ponte)
            float cx = _navBridgeActiveVisualCenterX >= 0f
                ? _navBridgeActiveVisualCenterX
                : tabsLeft + (activeIdx + 0.5f) * slotW;
            float w = _navBridgeActiveVisualWidth > 10f ? _navBridgeActiveVisualWidth : slotW;
            float half = Mathf.Max(22f, w * 0.38f);
            float breath = 0.78f + 0.22f * Mathf.Sin(t * 2.8f);
            float baseY = rect.height - 1.5f;

            // Aura inferior quente suave
            p.lineWidth = 4.0f;
            p.strokeColor = new Color(0.98f, 0.78f, 0.28f, 0.16f * breath);
            p.BeginPath();
            p.MoveTo(new Vector2(cx - half, baseY));
            p.LineTo(new Vector2(cx + half, baseY));
            p.Stroke();

            // Filamento central ouro-ciano nítido
            p.lineWidth = 1.6f;
            p.strokeColor = new Color(1.00f, 0.88f, 0.48f, 0.88f * breath);
            p.BeginPath();
            p.MoveTo(new Vector2(cx - half * 0.78f, baseY));
            p.LineTo(new Vector2(cx + half * 0.78f, baseY));
            p.Stroke();

            // Brilho ciano no trilho superior alinhado à aba ativa
            p.lineWidth = 1.5f;
            p.strokeColor = new Color(0.38f, 0.94f, 1.00f, 0.55f * breath);
            p.BeginPath();
            p.MoveTo(new Vector2(cx - half * 0.52f, 1.5f));
            p.LineTo(new Vector2(cx + half * 0.52f, 1.5f));
            p.Stroke();
        }

        private static void PaintTabHoverAura(MeshGenerationContext ctx, Rect rect, bool hovered)
        {
            if (!hovered || rect.width <= 12f || rect.height <= 12f) return;
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;
            Vector2 c = rect.center;
            // Brilho energético horizontal estritamente contido na metade inferior da aba (sem vazar fora de rect)
            float outerH = Mathf.Min(Mathf.Min(10f, rect.height * 0.40f), rect.width * 0.72f);
            float outerHalf = Mathf.Max(0f, rect.width * 0.36f - outerH * 0.5f);
            float outerY = rect.height - 0.5f - outerH * 0.5f;
            p.lineWidth = outerH;
            p.strokeColor = new Color(0.24f, 0.78f, 1.00f, 0.065f);
            p.BeginPath(); p.MoveTo(new Vector2(c.x - outerHalf, outerY)); p.LineTo(new Vector2(c.x + outerHalf, outerY)); p.Stroke();

            float innerH = Mathf.Min(4f, rect.height * 0.20f);
            float innerHalf = Mathf.Max(0f, rect.width * 0.25f - innerH * 0.5f);
            float innerY = rect.height - 2.0f - innerH * 0.5f;
            p.lineWidth = innerH;
            p.strokeColor = new Color(0.36f, 0.86f, 1.00f, 0.085f);
            p.BeginPath(); p.MoveTo(new Vector2(c.x - innerHalf, innerY)); p.LineTo(new Vector2(c.x + innerHalf, innerY)); p.Stroke();

            // Filamento energético ciano sutil na base da aba em foco
            float halfW = rect.width * 0.34f;
            float y = rect.height - 2.0f;
            p.lineWidth = 3.2f;
            p.strokeColor = new Color(0.28f, 0.86f, 1.00f, 0.22f);
            p.BeginPath(); p.MoveTo(new Vector2(c.x - halfW, y)); p.LineTo(new Vector2(c.x + halfW, y)); p.Stroke();

            p.lineWidth = 1.5f;
            p.strokeColor = new Color(0.54f, 0.94f, 1.00f, 0.82f);
            p.BeginPath(); p.MoveTo(new Vector2(c.x - halfW * 0.82f, y)); p.LineTo(new Vector2(c.x + halfW * 0.82f, y)); p.Stroke();
        }

        private static void PaintActiveTabAstralHalo(MeshGenerationContext ctx, Rect rect)
        {
            if (rect.width <= 8f || rect.height <= 8f) return;
            var p = ctx.painter2D;
            Vector2 c = rect.center;
            // Halo contido no próprio retângulo do glow (que já fica antes da margem até o texto)
            float r = Mathf.Min(rect.width, rect.height) * 0.5f * TabHaloFit;
            float t = Application.isPlaying ? Time.unscaledTime : 0.4f;
            float breath = 0.78f + 0.22f * Mathf.Sin(t * 3.1f);

            // Halo difuso suave atrás do emblema ativo
            p.fillColor = new Color(0.98f, 0.80f, 0.34f, 0.14f * breath);
            p.BeginPath(); p.Arc(c, r, 0f, 360f); p.Fill();

            p.fillColor = new Color(0.36f, 0.94f, 1.00f, 0.12f * breath);
            p.BeginPath(); p.Arc(c, r * 0.75f, 0f, 360f); p.Fill();

            // Anel astrolábio fino rotacionando lentamente em torno do emblema ativo
            p.lineWidth = 1.1f;
            p.strokeColor = new Color(1.00f, 0.86f, 0.44f, 0.42f * breath);
            float baseAng = t * 24f;
            for (int k = 0; k < 2; k++)
            {
                float a0 = baseAng + k * 180f;
                p.BeginPath();
                p.Arc(c, r * 0.94f, a0, a0 + 112f);
                p.Stroke();
            }
        }

        private void CreateTabButton(VisualElement bar, CharacterModalTab tab, string label, string subtitle, string iconResourcePath)
        {
            var btn = new Button(() => SelectTab(tab))
            {
                name = $"char_tab_{tab.ToString().ToLowerInvariant()}",
                text = ""
            };
            btn.AddToClassList("pd-tab-btn");
            btn.tooltip = label;
            // Contrato de layout horizontal compacto (mantido inline para validação imediata em EditMode + USS blindada)
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.justifyContent = Justify.Center;
            btn.style.flexGrow = 1;
            btn.style.flexShrink = 1;
            btn.style.flexBasis = 0;
            btn.style.minWidth = 0;
            btn.style.minHeight = 48;
            btn.style.height = 48;

            // Realce atmosférico AAA no hover via Painter2D (aura suave + filete ciano inferior, ZERO retângulo duro)
            var tabBacklight = new VisualElement { name = "character_tab_backlight", pickingMode = PickingMode.Ignore };
            tabBacklight.style.position = Position.Absolute;
            tabBacklight.style.left = 2; tabBacklight.style.top = 1; tabBacklight.style.right = 2; tabBacklight.style.bottom = 1;
            tabBacklight.style.backgroundColor = Color.clear;
            tabBacklight.userData = false;
            tabBacklight.generateVisualContent += ctx =>
            {
                bool isHovered = tabBacklight.userData is bool h && h;
                PaintTabHoverAura(ctx, tabBacklight.contentRect, isHovered && !btn.ClassListContains("pd-tab-btn-active"));
            };
            btn.Add(tabBacklight);

            // Crista iluminada AAA exibida exclusivamente na aba ativa (frame_nav_tab_active_crest.png)
            var activeCrest = new VisualElement { name = "character_tab_active_crest", pickingMode = PickingMode.Ignore };
            activeCrest.AddToClassList("pd-navbridge-tab-crest");
            var crestTex = Resources.Load<Texture2D>(CharacterNavActiveCrestResource);
            if (crestTex != null)
                activeCrest.style.backgroundImage = new StyleBackground(crestTex);
            btn.Add(activeCrest);

            // Emblema cósmico unificado compacto 42x42 + halo astrolábio vivo quando ativa
            var iconWrap = new VisualElement { name = "character_tab_icon_wrap", pickingMode = PickingMode.Ignore };
            iconWrap.AddToClassList("pd-navbridge-tab-icon-wrap");
            iconWrap.style.width = TabIconSize;
            iconWrap.style.height = TabIconSize;

            var glow = new VisualElement { name = "character_tab_glow", pickingMode = PickingMode.Ignore };
            glow.style.position = Position.Absolute;
            // Expande só 3 px: com a escala 1.04 do emblema ativo, a borda direita fica em
            // (21+3)*1.04 = 24,96 px do centro, antes do texto (21 + 7 px de margem = 28 px).
            glow.style.left = -TabHaloExpand; glow.style.top = -TabHaloExpand;
            glow.style.right = -TabHaloExpand; glow.style.bottom = -TabHaloExpand;
            glow.style.overflow = Overflow.Hidden;
            glow.style.backgroundColor = Color.clear;
            glow.style.display = DisplayStyle.None;
            glow.generateVisualContent += ctx => PaintActiveTabAstralHalo(ctx, glow.contentRect);
            iconWrap.Add(glow);

            VisualElement iconEl = null;
            var iconTex = Resources.Load<Texture2D>(iconResourcePath);
            if (iconTex == null && tab == CharacterModalTab.Professions)
                iconTex = GetOrCreateFallbackProfessionsTabIcon();
            else if (iconTex == null && tab == CharacterModalTab.Pets)
                iconTex = Resources.Load<Texture2D>("Textures/UI/Equipment/silhouette_pet");
            if (iconTex != null)
            {
                iconEl = new VisualElement { name = "character_tab_icon", pickingMode = PickingMode.Ignore };
                iconEl.style.position = Position.Absolute;
                iconEl.style.left = 0; iconEl.style.top = 0; iconEl.style.right = 0; iconEl.style.bottom = 0;
                iconEl.style.backgroundImage = new StyleBackground(iconTex);
                iconEl.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                iconWrap.Add(iconEl);
            }
            btn.Add(iconWrap);

            // Coluna de texto limpa e perfeitamente centralizada ao lado do emblema (margens/paddings padrão zerados!)
            var textCol = new VisualElement { name = "character_tab_text_col", pickingMode = PickingMode.Ignore };
            textCol.style.flexDirection = FlexDirection.Column;
            textCol.style.justifyContent = Justify.Center;
            textCol.style.alignItems = Align.FlexStart;
            textCol.style.alignSelf = Align.Center;
            textCol.style.flexShrink = 1;
            textCol.style.minWidth = 0;
            textCol.style.marginTop = 0; textCol.style.marginBottom = 0;
            textCol.style.paddingTop = 0; textCol.style.paddingBottom = 0;

            var lbl = new Label(label) { name = "character_tab_label", pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = TabLabelFontSize;
            lbl.style.color = new Color(0.84f, 0.92f, 0.99f, 0.95f);
            lbl.style.marginTop = 0; lbl.style.marginBottom = 0; lbl.style.marginLeft = 0; lbl.style.marginRight = 0;
            lbl.style.paddingTop = 0; lbl.style.paddingBottom = 0; lbl.style.paddingLeft = 0; lbl.style.paddingRight = 0;
            textCol.Add(lbl);

            Label sub = null;
            if (!string.IsNullOrEmpty(subtitle))
            {
                sub = new Label(subtitle) { name = "character_tab_subtitle", pickingMode = PickingMode.Ignore };
                sub.style.color = new Color(0.56f, 0.70f, 0.86f, 0.88f);
                sub.style.marginTop = 1; sub.style.marginBottom = 0; sub.style.marginLeft = 0; sub.style.marginRight = 0;
                sub.style.paddingTop = 0; sub.style.paddingBottom = 0; sub.style.paddingLeft = 0; sub.style.paddingRight = 0;
                textCol.Add(sub);
            }
            btn.Add(textCol);

            btn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                tabBacklight.userData = true;
                tabBacklight.MarkDirtyRepaint();
                if (!btn.ClassListContains("pd-tab-btn-active"))
                {
                    if (iconEl != null) iconEl.style.unityBackgroundImageTintColor = Color.white;
                    lbl.style.color = Color.white;
                    if (sub != null) sub.style.color = new Color(0.68f, 0.88f, 1.00f, 0.94f);
                }
            });
            btn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                tabBacklight.userData = false;
                tabBacklight.MarkDirtyRepaint();
                if (!btn.ClassListContains("pd-tab-btn-active"))
                {
                    if (iconEl != null) iconEl.style.unityBackgroundImageTintColor = new Color(0.86f, 0.92f, 0.99f, 0.92f);
                    lbl.style.color = new Color(0.84f, 0.92f, 0.99f, 0.95f);
                    if (sub != null) sub.style.color = new Color(0.56f, 0.70f, 0.86f, 0.88f);
                }
            });

            bar.Add(btn);
            _tabButtons[tab] = btn;
        }

        public const float TabIconSize = 42f;
        /// <summary>Expansão do halo da aba ativa além do emblema (px). Limitada para nunca alcançar o texto.</summary>
        public const float TabHaloExpand = 3f;
        /// <summary>Fração do raio do glow usada pelo halo (deixa folga para o antialias do Painter2D).</summary>
        public const float TabHaloFit = 0.97f;
        public const float TabLabelFontSize = 15f;

        private static void SetRadius(VisualElement el, float r)
        {
            el.style.borderTopLeftRadius = r; el.style.borderTopRightRadius = r;
            el.style.borderBottomLeftRadius = r; el.style.borderBottomRightRadius = r;
        }

        /// <summary>
        /// Destaque da aba ativa no Astrolábio de Navegação Cósmica:
        /// crista iluminada + halo astrolábio rotativo no emblema + título ouro-champanhe radiante (zero caixas quadradas).
        /// </summary>
        private static void ApplyTabActiveVisual(VisualElement btn, bool active)
        {
            var glow = btn.Q<VisualElement>("character_tab_glow");
            if (glow != null)
            {
                glow.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
                if (active) glow.MarkDirtyRepaint();
            }
            var backlight = btn.Q<VisualElement>("character_tab_backlight");
            if (backlight != null)
            {
                backlight.style.backgroundColor = Color.clear;
                if (active) backlight.userData = false;
                backlight.MarkDirtyRepaint();
            }
            var icon = btn.Q<VisualElement>("character_tab_icon");
            if (icon != null)
                icon.style.unityBackgroundImageTintColor = active ? Color.white : new Color(0.86f, 0.92f, 0.99f, 0.92f);
            var lbl = btn.Q<Label>("character_tab_label");
            if (lbl != null)
            {
                lbl.style.color = active ? CosmicTheme.Hex(0xFFF2BE) : new Color(0.84f, 0.92f, 0.99f, 0.95f);
                lbl.style.textShadow = active
                    ? new TextShadow { offset = Vector2.zero, blurRadius = 10f, color = new Color(1.00f, 0.82f, 0.34f, 0.85f) }
                    : new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 4f, color = new Color(0f, 0f, 0f, 0.95f) };
            }
            var sub = btn.Q<Label>("character_tab_subtitle");
            if (sub != null)
            {
                sub.style.color = active
                    ? CosmicTheme.Hex(0xF5D27E)
                    : new Color(0.56f, 0.70f, 0.86f, 0.88f);
            }
            btn.style.borderTopColor = StyleKeyword.Null;
            btn.style.borderBottomColor = StyleKeyword.Null;
            btn.style.borderLeftColor = StyleKeyword.Null;
            btn.style.borderRightColor = StyleKeyword.Null;
        }

        public void SelectTab(CharacterModalTab tab)
        {
            CancelActiveBagDrag();
            HideHoverComparisonTooltip(force: true);
            CloseItemContextMenu();
            CloseInventoryTypeFilterMenu();
            CloseInventoryRibbonDropdownMenus();
            DisarmBatchDeleteConfirm();
            _farmDiscardConfirmArmed = false;
            _farmDiscardConfirmMode = string.Empty;
            CloseQuickUseSlotPicker();
            CloseSkillLevelUpModal();
            CloseSkillHotbarPicker();
            CloseProfessionActivatedModal();
            if (tab != CharacterModalTab.Professions)
                _inspectingProfessionClassId = "";
            if (tab != CharacterModalTab.Inventory)
            {
                _inventoryMultiSelectMode = false;
                _selectedBatchPlacementIds.Clear();
                _selectedBagPlacementId = string.Empty;
                DisarmBatchDeleteConfirm();
                RefreshInventoryMultiSelectToggleVisual();
                _farmTabRoot = null;
                _farmInspectorHost = null;
                _farmCardRefs.Clear();
                _farmVisibleStacks.Clear();
            }
            if (tab != CharacterModalTab.Missions)
            {
                _selectedHistoricalStackKey = null;
                _historicalTabRoot = null;
                _historicalInspectorHost = null;
                _historicalCardRefs?.Clear();
                _historicalVisibleStacks?.Clear();
            }
            if (tab != CharacterModalTab.Equipment)
            {
                _equipSlotDrawerOpen = false;
                _equipFilterBySlot = false;
                if (_equipSidePickerHost != null)
                    _equipSidePickerHost.style.display = DisplayStyle.None;
                if (_equipGemsDockHost != null)
                    _equipGemsDockHost.style.display = DisplayStyle.None;
            }
            if (tab != CharacterModalTab.Pets)
                Item3DInspectionStage.ReleaseOwnerIfExists(PetsTab3DOwnerKey);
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

        private void ApplyHeroColumnVisibilityForActiveTab()
        {
            // Personagem 3D lateral permanece EXCLUSIVAMENTE na aba EQUIPAMENTOS.
            // Todas as outras abas expandem para 100% da largura da tela!
            bool showRightHeroCol = _activeTab == CharacterModalTab.Equipment;
            bool isInventoryTab = _activeTab == CharacterModalTab.Inventory;
            if (_modalHeader != null)
                _modalHeader.style.display = isInventoryTab ? DisplayStyle.None : DisplayStyle.Flex;
            if (_combatPowerPlaque != null)
            {
                bool wasHidden = _combatPowerPlaque.Suspended;
                _combatPowerPlaque.Suspended = !showRightHeroCol;
                if (showRightHeroCol && wasHidden) _combatPowerPlaque.PlayOpen(Time.realtimeSinceStartup); // volta à 2ª tela: a contagem sobe de novo
            }
            if (_rightHeroContainer != null)
            {
                _rightHeroContainer.style.display = showRightHeroCol ? DisplayStyle.Flex : DisplayStyle.None;
                _rightHeroContainer.style.flexGrow = showRightHeroCol ? 1.25f : 1f;
            }

            if (_leftContentContainer != null)
            {
                // Na aba EQUIPAMENTOS o modal da lista fica mais compacto lateralmente, deixando o 3D e o seletor lateral bem confortáveis.
                _leftContentContainer.style.flexGrow = showRightHeroCol ? 0.88f : 1f;
                _leftContentContainer.style.maxWidth = showRightHeroCol ? new StyleLength(740f) : new StyleLength(StyleKeyword.None);
                _leftContentContainer.style.marginRight = showRightHeroCol ? 14f : 0f;
                _leftContentContainer.style.paddingLeft = isInventoryTab ? new StyleLength(4f) : new StyleLength(StyleKeyword.Null);
                _leftContentContainer.style.paddingRight = isInventoryTab ? new StyleLength(4f) : new StyleLength(StyleKeyword.Null);
                _leftContentContainer.style.borderRightWidth = isInventoryTab ? new StyleFloat(0f) : new StyleFloat(StyleKeyword.Null);
            }

            bool inspectingProfession3D = IsInspectingUnlockedProfession3D();
            if (_partyRosterBar != null)
                _partyRosterBar.style.display = (_activeTab == CharacterModalTab.Party || _activeTab == CharacterModalTab.Clan || _activeTab == CharacterModalTab.Missions) ? DisplayStyle.None : DisplayStyle.Flex;
            SetPartyFormationStageVisible(_activeTab == CharacterModalTab.Party && IsOpen);

            if (showRightHeroCol)
            {
                RestoreHeroStageToActiveUnitIfNeeded();
                EnsureHeroStageSyncedToCurrentUnitIfNeeded();
                if (_heroStage != null && IsOpen)
                {
                    _heroStage.SetZoomOutLimit(Hero3DInspectionStage.EquipStageZoomOutLimit);
                    if (_hero3DImage != null && _heroStage.StageTexture != null && _hero3DImage.image != _heroStage.StageTexture)
                        _hero3DImage.image = _heroStage.StageTexture;
                    _heroStage.SetStageVisible(true);
                    _heroStage.RenderSingleFrame();
                    SyncHeroStageEnvironmentWithCamera();
                }
            }
            else if (!inspectingProfession3D)
            {
                RestoreHeroStageToActiveUnitIfNeeded();
                _heroStage?.SetStageVisible(false);
            }
        }

        private void RefreshActiveTabContent()
        {
            if (_leftContentContainer == null) return;
            if (IsSpeedStatModalOpen) RebuildSpeedStatModal(); // +1/-1/salvar dentro do modal SPEED
            _leftContentContainer.Clear();
            _professionDetail3DImage = null;
            _partyFormation3DImage = null;
            _partyBackdropVideoImage = null;
            _farmTabRoot = null;
            _farmInspectorHost = null;
            _farmCardRefs.Clear();
            _farmVisibleStacks.Clear();
            _historicalTabRoot = null;
            _historicalInspectorHost = null;
            _historicalCardRefs?.Clear();
            _historicalVisibleStacks?.Clear();
            ClearProfessionSilhouetteAuraTarget();
            ClearSkillTreeVfxLayers();
            ClearAstralPassivesViewRefs();
            if (_activeTab != CharacterModalTab.Pets)
                Item3DInspectionStage.ReleaseOwnerIfExists(PetsTab3DOwnerKey);
            if (_inventory == null)
                _inventory = ResolveSession()?.Inventory;
            _inventory?.MigratePetsFromBag();
            _inventory?.MigrateFarmItemsFromBag();
            _inventory?.MigrateHistoricalItemsFromBag();
            RefreshHeroInfo();
            RefreshHeaderResourceIndicators();
            RefreshPartyRosterSwitcherBar();
            ApplyHeroColumnVisibilityForActiveTab();
            SyncOrbitalEquipmentColumns(_activeTab == CharacterModalTab.Equipment);
            UpdateHeroStageSizeForCurrentTab();

            SyncInventorySortForActiveTab();
            switch (_activeTab)
            {
                case CharacterModalTab.Inventory:
                    {
                        float w = _overlay != null && _overlay.layout.width > 2f ? _overlay.layout.width : Screen.width;
                        float h = _overlay != null && _overlay.layout.height > 2f ? _overlay.layout.height : Screen.height;
                        ApplyInventoryCellSizeFromLayout(w > 2f ? w : 1920f, h > 2f ? h : 1080f, allowRebuild: false);
                        BuildInventoryView(_leftContentContainer);
                    }
                    break;
                case CharacterModalTab.Equipment:
                    BuildEquipmentView(_leftContentContainer);
                    break;
                case CharacterModalTab.Clan:
                    BuildClanOrganizationView(_leftContentContainer);
                    break;
                case CharacterModalTab.SkillTree:
                    BuildSkillTreeView(_leftContentContainer);
                    break;
                case CharacterModalTab.Professions:
                    BuildProfessionsView(_leftContentContainer);
                    break;
                case CharacterModalTab.Party:
                    BuildPartyManagementView(_leftContentContainer);
                    break;
                case CharacterModalTab.Missions:
                    BuildMissionsView(_leftContentContainer);
                    break;
                case CharacterModalTab.Passives:
                    BuildPassivesView(_leftContentContainer);
                    break;
                case CharacterModalTab.Pets:
                    _lastRenderedInventoryRef = _inventory;
                    _lastRenderedInventoryGridHash = ComputeInventoryGridSignature(_inventory, _session);
                    BuildPetsTabView(_leftContentContainer);
                    break;
                case CharacterModalTab.Attributes:
                default:
                    BuildAttributesView(CreateTabScroll(_leftContentContainer));
                    break;
            }

            // Garante tipografia levemente maior e mais grossa/nítida em qualquer aba recém-construída (idempotente)
            PDDesignSystem.BoostMenuTypography(_leftContentContainer);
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
            int curHp = _unit != null ? _unit.CurrentHp : 0;
            int maxHp = _unit != null ? Mathf.Max(1, _unit.MaxHp) : 1;
            int curMp = _unit != null ? _unit.CurrentMp : 0;
            int maxMp = _unit != null ? Mathf.Max(1, _unit.MaxMp) : 1;
            _heroInfoVitals.text = _unit != null
                ? $"<color=#FF6B6B>HP</color> {curHp}/{maxHp}   ·   <color=#6CB8FF>MP</color> {curMp}/{maxMp}"
                : "";
            if (_heroHpBarFill != null)
                _heroHpBarFill.style.width = Length.Percent(Mathf.Clamp01((float)curHp / maxHp) * 100f);
            if (_heroMpBarFill != null)
                _heroMpBarFill.style.width = Length.Percent(Mathf.Clamp01((float)curMp / maxMp) * 100f);
            if (_heroHpBarValue != null)
                _heroHpBarValue.text = $"HP {curHp}/{maxHp}";
            if (_heroMpBarValue != null)
                _heroMpBarValue.text = $"MP {curMp}/{maxMp}";
            _combatPowerPlaque?.Refresh(Time.realtimeSinceStartup);
        }

        // =========================================================================
        // 1. ABA DE ATRIBUTOS & LEVEL UP — implementada em SplitCharacterModalPanel.Attributes.cs
        // =========================================================================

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
                case CoreAttributeType.Dharma: return "Darma";
                case CoreAttributeType.Resistance: return "Resistência";
                case CoreAttributeType.Wisdom: return "Sabedoria";
                case CoreAttributeType.Speed: return "Speed";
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
                case StatusEffectType.Pressagio: return "Presságio";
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
                case CoreAttributeType.Dharma:
                    return "Darma amplia a fortuna cósmica: cada ponto concede +0,1% de chance bônus de drop e +0,5% de chance de golpe crítico.";
                case CoreAttributeType.Resistance:
                    return "Resistência tempera o corpo contra o Éter: cada ponto concede +0,5% de resistência permanente a um elemento aleatório (Fogo, Gelo, Veneno, Raio ou Cósmico).";
                case CoreAttributeType.Wisdom:
                    return "Sabedoria aprofunda a sintonia arcana: cada ponto concede +0,2 de regeneração passiva de Mana por segundo.";
                case CoreAttributeType.Speed:
                    return LocalizationCatalog.T(
                        "Speed é o ritmo vivo do herói: cada ponto concede +1% de velocidade de movimento, +1,5% de velocidade de Estudo Arcano (aprender magias) e +2% de velocidade de mineração e produção da fazenda. Clique no cartão para ver as 3 barras.",
                        "Speed is the hero's living rhythm: each point grants +1% movement speed, +1.5% Arcane Study speed (learning spells) and +2% mining and farm production speed. Click the card to see the 3 bars.");
                default:
                    return "";
            }
        }

        // =========================================================================
        // 2. ABA DE HABILIDADES — ÁRVORE CÓSMICA DE EVOLUÇÃO (DUAL-TREE CONSTELLATION AAA)
        // =========================================================================
        public const float SkillTreeNodeSize = 148f;
        public const float SkillTreeCapstoneSize = 164f;
        private float _savedSkillTreeScrollY;

        public const string SkillTreeStylesheetResource = "UI/SkillTreeConstellation";
        public const string SkillTreeBgSanctumResource = "Textures/UI/SkillTree/bg_skilltree_abyssal_sanctum";
        public const string SkillTreeBranchCyanFrameResource = "Textures/UI/SkillTree/frame_skilltree_branch_cyan";
        public const string SkillTreeBranchGoldFrameResource = "Textures/UI/SkillTree/frame_skilltree_branch_gold";
        public const string SkillTreeNodeLockedFrameResource = "Textures/UI/SkillTree/frame_skill_node_socket_locked";
        public const string SkillTreeNodeActiveFrameResource = "Textures/UI/SkillTree/frame_skill_node_socket_active";
        public const string SkillTreeNodeCapstoneFrameResource = "Textures/UI/SkillTree/frame_skill_node_socket_capstone";
        public const string SkillTreeInspectorFrameResource = "Textures/UI/SkillTree/frame_skill_inspector_console";
        public const string SkillTreeEvolveBtnCyanResource = "Textures/UI/SkillTree/btn_skilltree_evolve_cyan";
        public const string SkillTreeRankPipFilledResource = "Textures/UI/SkillTree/skill_rank_pip_filled";
        public const string SkillTreeRankPipEmptyResource = "Textures/UI/SkillTree/skill_rank_pip_empty";
        public const string SkillTreeRankCapsuleFrameResource = "Textures/UI/SkillTree/frame_skill_rank_capsule";
        public const string SkillTreeNameplateIdleFrameResource = "Textures/UI/SkillTree/frame_skill_nameplate_idle";
        public const string SkillTreeNameplateSelectedFrameResource = "Textures/UI/SkillTree/frame_skill_nameplate_selected";

        /// <summary>
        /// True apenas quando a habilidade tiver sido transcendida (reservado para a mecânica de Transcendência;
        /// até lá, mesmo habilidades 5/5 ou capstones usam a borda simples azul).
        /// </summary>
        public static bool IsSkillNodeTranscended(CombatUnitState unit, SkillTreeNodeDefinition node)
            => unit != null && node != null && unit.IsSkillTranscended(node.SkillId);

        /// <summary>
        /// Resolve a moldura PNG do nó da Árvore de Habilidades:
        /// - Transcendida → borda dourada ornada com asas (<see cref="SkillTreeNodeCapstoneFrameResource"/>).
        /// - Bloqueada → borda escura simples (<see cref="SkillTreeNodeLockedFrameResource"/>).
        /// - Demais (disponível / aprendida / 5/5 / capstone não transcendida) → borda simples azul (<see cref="SkillTreeNodeActiveFrameResource"/>).
        /// </summary>
        public static string ResolveSkillNodeSocketResource(SkillTreeNodeDefinition node, SkillNodeUnlockState state, bool isTranscended)
        {
            if (isTranscended) return SkillTreeNodeCapstoneFrameResource;
            if (state == SkillNodeUnlockState.Locked) return SkillTreeNodeLockedFrameResource;
            return SkillTreeNodeActiveFrameResource;
        }
        private static StyleSheet _skillTreeConstellationSheet;
        private VisualElement _skillTreeStarfieldLayer;
        private readonly List<VisualElement> _skillTreeEdgeLayers = new List<VisualElement>(4);

        private static void EnsureSkillTreeStylesheet(VisualElement target)
        {
            if (target == null) return;
            if (_skillTreeConstellationSheet == null)
                _skillTreeConstellationSheet = Resources.Load<StyleSheet>(SkillTreeStylesheetResource);
            if (_skillTreeConstellationSheet != null && !target.styleSheets.Contains(_skillTreeConstellationSheet))
                target.styleSheets.Add(_skillTreeConstellationSheet);
        }

        private void ClearSkillTreeVfxLayers()
        {
            _skillTreeStarfieldLayer = null;
            _skillTreeEdgeLayers.Clear();
        }

        private void UpdateSkillTreeConstellationVfx()
        {
            if (_activeTab != CharacterModalTab.SkillTree)
                return;
            if (_skillTreeStarfieldLayer != null && _skillTreeStarfieldLayer.panel != null)
                _skillTreeStarfieldLayer.MarkDirtyRepaint();
            for (int i = 0; i < _skillTreeEdgeLayers.Count; i++)
            {
                var layer = _skillTreeEdgeLayers[i];
                if (layer != null && layer.panel != null)
                    layer.MarkDirtyRepaint();
            }
        }

        private static string FormatSkillRankWithPips(int curRank, int maxRank)
        {
            if (maxRank <= 0 || maxRank > 6)
                return $"{curRank}/{maxRank}";
            var sb = new System.Text.StringBuilder(maxRank + 8);
            for (int i = 0; i < maxRank; i++)
                sb.Append(i < curRank ? '◆' : '◇');
            sb.Append(' ');
            sb.Append(curRank);
            sb.Append('/');
            sb.Append(maxRank);
            return sb.ToString();
        }

        /// <summary>Tamanho (px) de cada gema de nível na cápsula da árvore de skills.</summary>
        public const float SkillRankPipSizePx = 15f;
        /// <summary>Largura fixa da placa de nome emoldurada (≈ 768px de arte × 0.25 de slice-scale: ornamentos sem distorção).</summary>
        public const float SkillNameplateFramedWidthPx = 190f;

        /// <summary>
        /// Cápsula de nível AAA: moldura dourada (9-slice) + N gemas PNG (cheias até o nível atual) + texto "cur/max".
        /// Sem arte disponível, cai no texto legado ◆◇ (nunca some a informação).
        /// </summary>
        private static VisualElement BuildSkillRankCapsule(string skillId, int curRank, int maxRank, SkillNodeUnlockState state, bool isSelected, Color borderColor)
        {
            Color textColor = state == SkillNodeUnlockState.Maxed
                ? CosmicTheme.Gold
                : (curRank > 0
                    ? new Color(0.42f, 0.98f, 0.80f, 1f)
                    : (state == SkillNodeUnlockState.Available ? CosmicTheme.Cyan : new Color(0.62f, 0.70f, 0.82f, 0.92f)));

            // Gemas e cápsula vetoriais do kit ornamentado cósmico (não dependem de textura)
            bool canUseArt = maxRank > 0 && maxRank <= 6;

            if (!canUseArt)
            {
                var legacy = new Label(FormatSkillRankWithPips(curRank, maxRank))
                {
                    pickingMode = PickingMode.Ignore,
                    name = $"skill_node_rank_{skillId}"
                };
                legacy.AddToClassList("pd-st-node-rank-pill");
                legacy.style.color = textColor;
                SetBorderColor(legacy.style, isSelected ? CosmicTheme.Gold : borderColor);
                return legacy;
            }

            var capsule = new VisualElement { pickingMode = PickingMode.Ignore, name = $"skill_node_rank_{skillId}" };
            capsule.AddToClassList("pd-st-node-rank-capsule");
            if (isSelected)
                capsule.AddToClassList("pd-st-node-rank-capsule--selected");
            bool locked = state == SkillNodeUnlockState.Locked;
            CosmicOrnateUi.Frame(capsule, CosmicOrnateStyle.Capsule, isSelected ? 1f : 0f, locked ? 0.55f : 0f);
            for (int i = 0; i < maxRank; i++)
            {
                bool filled = i < curRank;
                var pip = new CosmicGemElement(filled, locked && !filled ? 0.5f : 0f) { pickingMode = PickingMode.Ignore, name = $"skill_node_rank_pip_{skillId}_{i}" };
                pip.AddToClassList("pd-st-node-rank-pip");
                pip.AddToClassList(filled ? "pd-st-node-rank-pip--filled" : "pd-st-node-rank-pip--empty");
                pip.style.width = SkillRankPipSizePx * 0.80f;
                pip.style.height = SkillRankPipSizePx * 1.05f;
                capsule.Add(pip);
            }

            var rankLbl = new Label($"{curRank}/{maxRank}") { pickingMode = PickingMode.Ignore, name = $"skill_node_rank_text_{skillId}" };
            rankLbl.AddToClassList("pd-st-node-rank-text");
            rankLbl.style.color = textColor;
            capsule.Add(rankLbl);
            return capsule;
        }

        /// <summary>
        /// Placa do nome da skill como "botão" emoldurado (asas douradas + gemas), dourado quando selecionada.
        /// Sem arte, mantém a placa de vidro obsidiana do USS.
        /// </summary>
        private static void ApplySkillNameplateFrame(VisualElement nameplate, bool isSelected, bool isLocked)
        {
            if (nameplate == null) return;
            // Placa ornamentada vetorial: pontas facetadas, asas de ouro, gemas e borda dupla ouro + ciano
            nameplate.AddToClassList("pd-st-node-nameplate--framed");
            nameplate.style.width = SkillNameplateFramedWidthPx;
            CosmicOrnateUi.Frame(nameplate, CosmicOrnateStyle.Plate, isSelected ? 1f : 0f, isLocked && !isSelected ? 0.55f : 0f);
        }

        private void BuildSkillTreeView(VisualElement root)
        {
            var session = ResolveSession();
            bool isFemaleHero = session != null && session.Journey != null && session.Journey.HeroIsFemale;
            bool isFemaleForUnit = isFemaleHero;
            if (_unit != null)
            {
                if (string.Equals(_unit.UnitId, PlanetDiscover.Core.Characters.AvatarCustomizationData.CanonicalAllyUnitIdAelira, StringComparison.OrdinalIgnoreCase))
                    isFemaleForUnit = true;
                else if (string.Equals(_unit.UnitId, PlanetDiscover.Core.Characters.AvatarCustomizationData.CanonicalAllyUnitIdKael, StringComparison.OrdinalIgnoreCase))
                    isFemaleForUnit = false;
            }
            var branches = SkillTreeSystem.BuildDualTreeForUnit(_unit, isFemale: isFemaleForUnit);
            var allVisibleNodes = new List<SkillTreeNodeDefinition>();
            int totalSpent = 0;
            int totalMax = 0;
            for (int b = 0; b < branches.Count; b++)
            {
                totalSpent += branches[b].SpentPoints;
                totalMax += branches[b].MaxPoints;
                allVisibleNodes.AddRange(branches[b].Nodes);
            }

            // Garante seleção válida (raiz da classe ativa por padrão)
            // O painel de detalhes só aparece quando o jogador clica numa skill: sem seleção padrão.
            if (!string.IsNullOrEmpty(_selectedSkillId) && !allVisibleNodes.Exists(n => n.SkillId == _selectedSkillId))
                _selectedSkillId = "";

            // Atualiza os 2 selos da árvore direto no cabeçalho superior (ao lado de Peso e Soberanos)
            int jp = _unit != null ? _unit.JobPoints : 0;
            if (_headerSkillSpentLabel != null)
                _headerSkillSpentLabel.text = $"EVOLUÇÃO: {totalSpent} / {totalMax}";
            if (_headerSkillJpLabel != null)
                _headerSkillJpLabel.text = $"{jp} JP DISPONÍVEIS";
            if (_headerSkillSpentChip != null)
                _headerSkillSpentChip.style.display = DisplayStyle.Flex;
            if (_headerSkillJpChip != null)
                _headerSkillJpChip.style.display = DisplayStyle.Flex;

            // --- Host de rolagem da aba ("character_tab_scroll") envolvendo o Santuário Escuro AAA ---
            var tabScroll = new ScrollView(ScrollViewMode.Vertical) { name = "character_tab_scroll" };
            tabScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            tabScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            tabScroll.style.flexGrow = 1;
            tabScroll.style.flexShrink = 1;
            tabScroll.style.flexBasis = 0;
            tabScroll.style.minHeight = 0;
            tabScroll.contentContainer.style.height = Length.Percent(100);
            tabScroll.contentContainer.style.flexDirection = FlexDirection.Column;
            root.Add(tabScroll);

            // Santuário das Constelações Arcanas (fundo abissal bem escuro fixo + câmaras duplas + console telemetria)
            var sanctumRoot = new VisualElement { name = "skill_tree_sanctum_root" };
            EnsureSkillTreeStylesheet(sanctumRoot);
            tabScroll.contentContainer.Add(sanctumRoot);

            var bgSanctum = new VisualElement { name = "skill_tree_bg_sanctum", pickingMode = PickingMode.Ignore };
            bgSanctum.AddToClassList("pd-st-bg-sanctum");
            var sanctumTex = Resources.Load<Texture2D>(SkillTreeBgSanctumResource);
            if (sanctumTex != null)
                bgSanctum.style.backgroundImage = new StyleBackground(sanctumTex);
            sanctumRoot.Add(bgSanctum);

            var bgVignette = new VisualElement { pickingMode = PickingMode.Ignore };
            bgVignette.AddToClassList("pd-st-bg-vignette");
            sanctumRoot.Add(bgVignette);

            var treeScroll = new ScrollView(ScrollViewMode.Vertical) { name = "skill_tree_scroll" };
            treeScroll.style.flexGrow = 1;
            treeScroll.style.flexShrink = 1;
            treeScroll.style.flexBasis = 0;
            treeScroll.style.minHeight = 180;
            treeScroll.verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
            treeScroll.horizontalScrollerVisibility = ScrollerVisibility.Auto;
            treeScroll.mouseWheelScrollSize = 72f;
            treeScroll.contentContainer.style.flexDirection = FlexDirection.Column;
            treeScroll.contentContainer.style.flexGrow = 0;
            treeScroll.contentContainer.style.flexShrink = 0;

            // Preserva a rolagem vertical ao clicar/evoluir habilidades no fundo da árvore
            float restoreScrollY = _savedSkillTreeScrollY;
            treeScroll.verticalScroller.valueChanged += v => _savedSkillTreeScrollY = v;
            if (restoreScrollY > 0.5f)
            {
                treeScroll.schedule.Execute(() =>
                {
                    if (treeScroll.panel != null)
                        treeScroll.scrollOffset = new Vector2(0f, restoreScrollY);
                });
            }

            // --- Palco Principal Dual-Constellation sobre o Fundo Abissal ---
            var treeCanvasFrame = new VisualElement { name = "skill_tree_dual_canvas" };
            treeCanvasFrame.style.flexDirection = FlexDirection.Row;
            treeCanvasFrame.style.justifyContent = Justify.SpaceAround;
            treeCanvasFrame.style.alignItems = Align.Stretch;
            treeCanvasFrame.style.flexShrink = 0;
            treeCanvasFrame.style.overflow = Overflow.Visible;

            // Camada estelar viva + meridiano cósmico central com gemas runas pulsantes
            var starfieldBg = new VisualElement { name = "skill_tree_starfield_bg", pickingMode = PickingMode.Ignore };
            starfieldBg.style.position = Position.Absolute;
            starfieldBg.style.left = 0; starfieldBg.style.top = 0; starfieldBg.style.right = 0; starfieldBg.style.bottom = 0;
            bool hasDualBranches = branches.Count >= 2;
            starfieldBg.generateVisualContent += ctx => DrawCosmicSkillTreeBackdrop(ctx, starfieldBg.contentRect, hasDualBranches);
            _skillTreeStarfieldLayer = starfieldBg;
            treeCanvasFrame.Add(starfieldBg);

            for (int b = 0; b < branches.Count; b++)
            {
                if (b > 0)
                {
                    var midSpacer = new VisualElement { pickingMode = PickingMode.Ignore };
                    midSpacer.style.width = 24;
                    midSpacer.style.flexShrink = 0;
                    treeCanvasFrame.Add(midSpacer);
                }

                bool isPrimaryClassBranch = b == 0;
                Color branchAccent = isPrimaryClassBranch ? CosmicTheme.Cyan : CosmicTheme.Gold;
                treeCanvasFrame.Add(BuildSkillTreeBranchColumn(branches[b], branchAccent, b));
            }

            treeScroll.Add(treeCanvasFrame);
            // Clique em área vazia da árvore (fora dos nós e da barra de rolagem) fecha o painel de detalhes.
            treeScroll.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 || string.IsNullOrEmpty(_selectedSkillId)) return;
                if (evt.target is VisualElement tv && (tv is Scroller || tv.GetFirstAncestorOfType<Scroller>() != null)) return;
                _selectedSkillId = "";
                _lastSkillNodeClickedId = string.Empty;
                RefreshActiveTabContent();
            });
            sanctumRoot.Add(treeScroll);

            // --- Console Inferior de Telemetria & Evolução AAA (sempre fixo abaixo da rolagem) ---
            var selectedNode = string.IsNullOrEmpty(_selectedSkillId)
                ? null
                : allVisibleNodes.Find(s => s.SkillId == _selectedSkillId);
            if (selectedNode != null)
            {
                var inspector = BuildSkillTreeInspector(selectedNode, allVisibleNodes);
                inspector.style.flexShrink = 0;
                sanctumRoot.Add(inspector);
            }
        }

        private VisualElement BuildSkillTreeBranchColumn(SkillTreePanelBranch branch, Color accent, int branchIndex)
        {
            string clonePathSuffix = string.Empty;
            if (!string.IsNullOrEmpty(branch.ClonePathId))
            {
                if (string.Equals(branch.ClonePathId, ClonePathCatalog.PathSolId, StringComparison.OrdinalIgnoreCase))
                    clonePathSuffix = "sol";
                else if (string.Equals(branch.ClonePathId, ClonePathCatalog.PathVazioId, StringComparison.OrdinalIgnoreCase))
                    clonePathSuffix = "vazio";
                else if (string.Equals(branch.ClonePathId, ClonePathCatalog.PathEternoId, StringComparison.OrdinalIgnoreCase))
                    clonePathSuffix = "eterno";
            }
            if (!string.IsNullOrEmpty(branch.ThemeAccentHex) && ColorUtility.TryParseHtmlString(branch.ThemeAccentHex, out Color pathColor))
                accent = pathColor;

            bool isGoldBranch = string.IsNullOrEmpty(clonePathSuffix) && accent == CosmicTheme.Gold;
            var pane = new VisualElement { name = $"skill_tree_branch_{branchIndex}" };
            pane.AddToClassList("pd-st-branch-pane");
            if (!string.IsNullOrEmpty(clonePathSuffix))
                pane.AddToClassList($"pd-st-branch-pane--{clonePathSuffix}");
            else if (isGoldBranch)
                pane.AddToClassList("pd-st-branch-pane--gold");

            // Cabeçalho AAA com Estandarte Alado exclusivo (Raiz do Clone Sol/Vazio/Eterno, Ciano Linhagem ou Ouro Arcano) + Barra de Maestria
            var bHeader = new VisualElement { name = $"skill_tree_branch_banner_{branchIndex}" };
            bHeader.AddToClassList("pd-st-branch-banner");
            string bannerRes = !string.IsNullOrEmpty(branch.BannerResourcePath)
                ? branch.BannerResourcePath
                : (isGoldBranch ? SkillTreeBranchGoldFrameResource : SkillTreeBranchCyanFrameResource);
            var bannerTex = Resources.Load<Texture2D>(bannerRes)
                ?? Resources.Load<Texture2D>(isGoldBranch ? SkillTreeBranchGoldFrameResource : SkillTreeBranchCyanFrameResource);
            if (bannerTex != null)
                bHeader.style.backgroundImage = new StyleBackground(bannerTex);

            var bTitle = new Label(branch.TitlePt);
            bTitle.AddToClassList("pd-st-branch-title");
            if (!string.IsNullOrEmpty(clonePathSuffix))
                bTitle.AddToClassList($"pd-st-branch-title--{clonePathSuffix}");
            else if (isGoldBranch)
                bTitle.AddToClassList("pd-st-branch-title--gold");

            var metaRow = new VisualElement();
            metaRow.AddToClassList("pd-st-branch-meta-row");

            var bSub = new Label(branch.SubtitlePt);
            bSub.AddToClassList("pd-st-branch-sub");

            var bPts = new Label($"{branch.SpentPoints}/{branch.MaxPoints}");
            bPts.AddToClassList("pd-st-branch-pts");
            if (!string.IsNullOrEmpty(clonePathSuffix))
                bPts.AddToClassList($"pd-st-branch-pts--{clonePathSuffix}");
            else if (isGoldBranch)
                bPts.AddToClassList("pd-st-branch-pts--gold");

            metaRow.Add(bSub);
            metaRow.Add(bPts);

            float masteryPct = branch.MaxPoints > 0 ? Mathf.Clamp01((float)branch.SpentPoints / branch.MaxPoints) : 0f;
            var progTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            progTrack.AddToClassList("pd-st-branch-progress-track");
            if (!string.IsNullOrEmpty(clonePathSuffix))
                progTrack.AddToClassList($"pd-st-branch-progress-track--{clonePathSuffix}");
            else if (isGoldBranch)
                progTrack.AddToClassList("pd-st-branch-progress-track--gold");
            var progFill = new VisualElement { pickingMode = PickingMode.Ignore };
            progFill.AddToClassList("pd-st-branch-progress-fill");
            if (!string.IsNullOrEmpty(clonePathSuffix))
                progFill.AddToClassList($"pd-st-branch-progress-fill--{clonePathSuffix}");
            else if (isGoldBranch)
                progFill.AddToClassList("pd-st-branch-progress-fill--gold");
            progFill.style.width = Length.Percent(masteryPct * 100f);
            progTrack.Add(progFill);

            bHeader.Add(bTitle);
            bHeader.Add(metaRow);
            bHeader.Add(progTrack);
            pane.Add(bHeader);

            // Grade lógica de constelação com respiro AAA (148px normal / 164px Suprema + sem colisão de badges!)
            const float NodeSize = SkillTreeNodeSize;
            const float CapstoneSize = SkillTreeCapstoneSize;
            const float ColStep = 238f;
            const float RowStep = 252f;
            const float PadX = 52f;
            const float PadTop = 36f;
            const float PadBottom = 108f;

            int cols = Mathf.Max(3, branch.Columns);
            int rows = Mathf.Max(1, branch.Rows);
            float graphW = PadX * 2f + (cols - 1) * ColStep + NodeSize;
            float graphH = PadTop + (rows - 1) * RowStep + CapstoneSize + PadBottom;

            var graphSurface = new VisualElement { name = $"skill_tree_graph_{branch.BranchId}" };
            graphSurface.style.position = Position.Relative;
            graphSurface.style.width = graphW;
            graphSurface.style.height = graphH;
            graphSurface.style.flexShrink = 0;

            var centers = new Dictionary<string, Vector2>(StringComparer.OrdinalIgnoreCase);
            var sizesById = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < branch.Nodes.Count; i++)
            {
                var n = branch.Nodes[i];
                float cx = PadX + n.TreeCol * ColStep + NodeSize * 0.5f;
                float cy = PadTop + n.TreeRow * RowStep + NodeSize * 0.5f;
                centers[n.SkillId] = new Vector2(cx, cy);
                sizesById[n.SkillId] = n.IsCapstone ? CapstoneSize : NodeSize;
            }

            // Camada 1: Horizontes sutis de grau + Condutos curvos Bezier com pulsos de energia vivos
            var capturedUnit = _unit;
            var capturedBranchNodes = branch.Nodes;
            int capturedRows = rows;
            Color capturedAccent = accent;
            var edgeLayer = new VisualElement { name = $"skill_tree_edges_{branch.BranchId}", pickingMode = PickingMode.Ignore };
            edgeLayer.style.position = Position.Absolute;
            edgeLayer.style.left = 0; edgeLayer.style.top = 0; edgeLayer.style.right = 0; edgeLayer.style.bottom = 0;
            edgeLayer.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;
                Rect r = edgeLayer.contentRect;

                // Linhas de horizonte sutis marcando os andares da constelação
                for (int rowIdx = 0; rowIdx < capturedRows; rowIdx++)
                {
                    float ry = PadTop + rowIdx * RowStep + NodeSize * 0.5f;
                    p.lineWidth = 1f;
                    p.strokeColor = new Color(capturedAccent.r, capturedAccent.g, capturedAccent.b, 0.065f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(12f, ry));
                    p.LineTo(new Vector2(Mathf.Max(16f, r.width - 12f), ry));
                    p.Stroke();
                }

                float pulseTime = Application.isPlaying ? Time.unscaledTime : 0.35f;

                for (int i = 0; i < capturedBranchNodes.Count; i++)
                {
                    var child = capturedBranchNodes[i];
                    if (child.PrerequisiteSkillIds == null || child.PrerequisiteSkillIds.Count == 0) continue;
                    if (!centers.TryGetValue(child.SkillId, out var cPos)) continue;

                    int childRank = SkillTreeSystem.GetRank(capturedUnit, child.SkillId);
                    int reqRank = Mathf.Max(1, child.RequiredPrerequisiteRank);
                    float childRadius = sizesById.TryGetValue(child.SkillId, out float cSz) ? cSz * 0.5f : NodeSize * 0.5f;

                    for (int k = 0; k < child.PrerequisiteSkillIds.Count; k++)
                    {
                        string preId = child.PrerequisiteSkillIds[k];
                        if (!centers.TryGetValue(preId, out var pPos)) continue;

                        int preRank = SkillTreeSystem.GetRank(capturedUnit, preId);
                        bool preMet = preRank >= reqRank;
                        bool activeBeam = preMet && childRank > 0;
                        bool unlockBeam = preMet && childRank == 0;
                        float parentRadius = sizesById.TryGetValue(preId, out float pSz) ? pSz * 0.5f : NodeSize * 0.5f;

                        DrawSkillTreeEdge(p, pPos, cPos, parentRadius, childRadius, activeBeam, unlockBeam, pulseTime + (i * 0.27f + k * 0.19f));
                    }
                }
            };
            _skillTreeEdgeLayers.Add(edgeLayer);
            graphSurface.Add(edgeLayer);

            // Camada 2: Nós interativos com Relicário Forjado PNG, Aura de Seleção, Pips de Nível e Placa de Vidro
            for (int i = 0; i < branch.Nodes.Count; i++)
            {
                var node = branch.Nodes[i];
                if (!centers.TryGetValue(node.SkillId, out var pos)) continue;
                float size = node.IsCapstone ? CapstoneSize : NodeSize;
                graphSurface.Add(BuildSkillTreeNodeElement(node, pos, size));
            }

            // Camada 3: Selos de pré-requisito Nv.2+ ancorados acima da borda do nó-filho (ZERO colisão com nomes de nós superiores!)
            for (int i = 0; i < branch.Nodes.Count; i++)
            {
                var child = branch.Nodes[i];
                if (child.RequiredPrerequisiteRank <= 1 || child.PrerequisiteSkillIds == null) continue;
                if (!centers.TryGetValue(child.SkillId, out var cPos)) continue;
                float cHalf = sizesById.TryGetValue(child.SkillId, out float cSz) ? cSz * 0.5f : NodeSize * 0.5f;

                for (int k = 0; k < child.PrerequisiteSkillIds.Count; k++)
                {
                    string preId = child.PrerequisiteSkillIds[k];
                    if (!centers.TryGetValue(preId, out var pPos)) continue;
                    bool met = SkillTreeSystem.GetRank(_unit, preId) >= child.RequiredPrerequisiteRank;

                    // Posiciona junto à entrada do conduto logo acima do nó-filho (fora do rótulo do nó-pai!)
                    float dxSign = pPos.x < cPos.x - 10f ? -1f : (pPos.x > cPos.x + 10f ? 1f : 1f);
                    float tagX = Mathf.Lerp(pPos.x, cPos.x, 0.80f) + (dxSign * 14f) - 18f;
                    float tagY = cPos.y - cHalf - 28f;

                    var reqTag = new Label($"Nv.{child.RequiredPrerequisiteRank}") { pickingMode = PickingMode.Ignore };
                    reqTag.AddToClassList("pd-st-prereq-pill");
                    reqTag.style.left = tagX;
                    reqTag.style.top = tagY;
                    reqTag.style.color = met ? CosmicTheme.Gold : new Color(0.78f, 0.86f, 0.98f, 0.95f);
                    SetBorderColor(reqTag.style, met ? CosmicTheme.Gold : new Color(0.42f, 0.56f, 0.78f, 0.78f));
                    graphSurface.Add(reqTag);
                }
            }

            pane.Add(graphSurface);
            return pane;
        }

        private VisualElement BuildSkillTreeNodeElement(SkillTreeNodeDefinition node, Vector2 center, float size)
        {
            var capturedNode = node;
            int curRank = SkillTreeSystem.GetRank(_unit, node.SkillId);
            var state = SkillTreeSystem.GetNodeUnlockState(_unit, node);
            var shape = SkillTreeSystem.GetNodeVisualShape(node);
            bool isSelected = string.Equals(_selectedSkillId, node.SkillId, StringComparison.OrdinalIgnoreCase);

            float containerW = Mathf.Max(size + 24f, 208f);
            var wrapper = new VisualElement { name = $"skill_node_{node.SkillId}" };
            wrapper.AddToClassList("pd-st-node-wrapper");
            wrapper.style.left = center.x - containerW * 0.5f;
            wrapper.style.top = center.y - size * 0.5f;
            wrapper.style.width = containerW;

            // Caixa do ícone com Relicário Forjado PNG + Aura Painter2D de Seleção/Hover
            var nodeBox = new VisualElement { name = $"skill_node_box_{node.SkillId}" };
            nodeBox.AddToClassList("pd-st-node-box");
            nodeBox.style.width = size;
            nodeBox.style.height = size;
            nodeBox.tooltip = BuildSkillNodeHoverTooltip(node, curRank, state);

            bool isTranscended = IsSkillNodeTranscended(_unit, node);

            // Cores de estado (dourado da borda reservado para skills transcendidas)
            Color borderColor;
            Color glowColor;
            if (isTranscended)
            {
                borderColor = new Color(1.00f, 0.84f, 0.34f, 1.00f);
                glowColor = new Color(1.00f, 0.78f, 0.22f, 0.44f);
            }
            else
            {
                switch (state)
                {
                    case SkillNodeUnlockState.Maxed:
                    case SkillNodeUnlockState.Learned:
                        borderColor = new Color(0.28f, 0.94f, 1.00f, 0.96f);
                        glowColor = new Color(0.20f, 0.86f, 1.00f, 0.36f);
                        break;
                    case SkillNodeUnlockState.Available:
                        borderColor = new Color(0.32f, 1.00f, 0.78f, 1.00f);
                        glowColor = new Color(0.20f, 0.96f, 0.72f, 0.42f);
                        break;
                    case SkillNodeUnlockState.NeedJp:
                        borderColor = new Color(0.45f, 0.68f, 0.92f, 0.85f);
                        glowColor = new Color(0.30f, 0.56f, 0.90f, 0.20f);
                        break;
                    default:
                        borderColor = new Color(0.30f, 0.38f, 0.52f, 0.78f);
                        glowColor = new Color(0.196f, 0.196f, 0.196f, 0.10f);
                        break;
                }
            }

            // Aura externa luminosa + retículos de seleção atrás/em torno do relicário
            bool hovered = false;
            var frameOverlay = new VisualElement { pickingMode = PickingMode.Ignore };
            frameOverlay.style.position = Position.Absolute;
            frameOverlay.style.left = -14; frameOverlay.style.top = -14; frameOverlay.style.right = -14; frameOverlay.style.bottom = -14;
            frameOverlay.generateVisualContent += ctx =>
            {
                DrawSkillTreeNodeFrame(ctx, frameOverlay.contentRect, shape, borderColor, glowColor, isSelected, hovered);
            };
            nodeBox.Add(frameOverlay);

            // Arte da skill preenchendo o interior do relicário com borda limpa
            var iconClip = new VisualElement { pickingMode = PickingMode.Ignore };
            float inset = isTranscended ? 5f : 3f;
            iconClip.style.position = Position.Absolute;
            iconClip.style.left = inset;
            iconClip.style.top = inset;
            iconClip.style.right = inset;
            iconClip.style.bottom = inset;
            iconClip.style.overflow = Overflow.Hidden;
            SetBorderRadius(iconClip.style, 8f);
            iconClip.style.backgroundColor = new Color(0f, 0f, 0f, 0.98f);

            Texture2D skillTex = ResolveSkillIconTexture(node);
            if (skillTex != null)
            {
                iconClip.style.backgroundImage = new StyleBackground(skillTex);
                iconClip.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                iconClip.style.unityBackgroundImageTintColor = state == SkillNodeUnlockState.Locked
                    ? new Color(0.56f, 0.62f, 0.74f, 0.88f)
                    : Color.white;
            }
            nodeBox.Add(iconClip);

            // Moldura PNG Forjada AAA: simples azul para skills normais/5/5; dourada alada apenas quando a skill transcender.
            bool useCapstoneFrame = isTranscended;
            bool useLockedFrame = !useCapstoneFrame && state == SkillNodeUnlockState.Locked;
            string socketRes = ResolveSkillNodeSocketResource(node, state, isTranscended);
            var socketTex = Resources.Load<Texture2D>(socketRes);
            if (socketTex != null)
            {
                var socketFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                socketFrame.AddToClassList("pd-st-node-socket-frame");
                if (useCapstoneFrame)
                    socketFrame.AddToClassList("pd-st-node-socket-frame--capstone");
                else if (useLockedFrame)
                    socketFrame.AddToClassList("pd-st-node-socket-frame--locked");
                socketFrame.style.backgroundImage = new StyleBackground(socketTex);
                nodeBox.Add(socketFrame);
            }

            // Cadeado vetorial discreto no canto superior direito quando bloqueada
            if (state == SkillNodeUnlockState.Locked)
            {
                var lockGlyph = new VisualElement { name = $"skill_node_lock_{node.SkillId}", pickingMode = PickingMode.Ignore };
                lockGlyph.style.position = Position.Absolute;
                lockGlyph.style.right = 4;
                lockGlyph.style.top = 4;
                lockGlyph.style.width = 18;
                lockGlyph.style.height = 18;
                lockGlyph.generateVisualContent += ctx => DrawVectorLockIcon(ctx, lockGlyph.contentRect);
                nodeBox.Add(lockGlyph);
            }
            else if (state == SkillNodeUnlockState.Available)
            {
                var readyDot = new Label("+") { pickingMode = PickingMode.Ignore };
                readyDot.AddToClassList("pd-st-ready-orb");
                nodeBox.Add(readyDot);
            }

            AddSkillNodeHotkeyBadge(nodeBox, node); // selo da hotkey 1–8 (skill aprendida na barra)

            // Burst vetorial next-gen direto no nó quando evoluído por duplo clique rápido (2×)
            if (!string.IsNullOrEmpty(_quickSkillFxSkillId)
                && string.Equals(_quickSkillFxSkillId, node.SkillId, StringComparison.OrdinalIgnoreCase)
                && (Time.unscaledTime - _quickSkillFxStartTime) < QuickSkillFxDuration)
            {
                _quickSkillFxNodeBox = nodeBox;
                var quickBurst = new VisualElement { name = $"skill_node_quick_burst_{node.SkillId}", pickingMode = PickingMode.Ignore };
                quickBurst.style.position = Position.Absolute;
                quickBurst.style.left = -84; quickBurst.style.top = -84;
                quickBurst.style.right = -84; quickBurst.style.bottom = -84;
                quickBurst.generateVisualContent += ctx =>
                {
                    if (string.IsNullOrEmpty(_quickSkillFxSkillId)) return;
                    float el = Time.unscaledTime - _quickSkillFxStartTime;
                    if (el < 0f || el >= QuickSkillFxDuration) return;
                    Rect r = quickBurst.contentRect;
                    if (r.width < 16f || r.height < 16f) return;
                    float t = Mathf.Clamp01(el / QuickSkillFxDuration);
                    NextGenUpgradeCssVfx.PaintUpgradeBurst(
                        ctx.painter2D,
                        r,
                        new Vector2(r.width * 0.5f, r.height * 0.5f),
                        size * 0.54f,
                        t,
                        _quickSkillFxPalette,
                        _quickSkillFxSuccess,
                        1.05f);
                };
                nodeBox.Add(quickBurst);
                _quickSkillFxBurstOverlay = quickBurst;
            }

            // Cápsula de maestria AAA: gemas PNG (cheia = nível conquistado / vazia = a conquistar) + nível (ex.: 2/5)
            var rankPill = BuildSkillRankCapsule(node.SkillId, curRank, node.MaxRank, state, isSelected, borderColor);

            // Eventos: Hover, Clique esquerdo (1× seleciona / 2× rápido evolui direto!), Clique direito (aprendida: atalho; não aprendida: confirma aprender)
            nodeBox.RegisterCallback<PointerEnterEvent>(_ => { hovered = true; frameOverlay.MarkDirtyRepaint(); });
            nodeBox.RegisterCallback<PointerLeaveEvent>(_ => { hovered = false; frameOverlay.MarkDirtyRepaint(); });
            nodeBox.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 1)
                {
                    evt.StopPropagation();
                    _selectedSkillId = capturedNode.SkillId;
                    OnSkillNodeRightClicked(capturedNode);
                    return;
                }
                if (evt.button == 0)
                {
                    evt.StopPropagation();
                    float now = Time.unscaledTime;
                    bool sameNode = string.Equals(_lastSkillNodeClickedId, capturedNode.SkillId, StringComparison.OrdinalIgnoreCase);
                    bool isDoubleClick = evt.clickCount >= 2 || (sameNode && (now - _lastSkillNodeClickTime) <= 0.45f);
                    bool wasAlreadySelected = string.Equals(_selectedSkillId, capturedNode.SkillId, StringComparison.OrdinalIgnoreCase);
                    _selectedSkillId = capturedNode.SkillId;

                    if (isDoubleClick)
                    {
                        _lastSkillNodeClickedId = string.Empty;
                        _lastSkillNodeClickTime = 0f;
                        OnSkillNodeDoubleClicked(capturedNode);
                    }
                    else
                    {
                        _lastSkillNodeClickedId = capturedNode.SkillId;
                        _lastSkillNodeClickTime = now;
                        if (wasAlreadySelected) _selectedSkillId = ""; // clicar de novo na mesma skill fecha o painel
                        RefreshActiveTabContent();
                    }
                }
            });

            // Placa de vidro obsidiana para o nome da habilidade (contraste impecável sobre o fundo cósmico)
            var nameplate = new VisualElement { pickingMode = PickingMode.Ignore };
            nameplate.AddToClassList("pd-st-node-nameplate");
            if (isSelected)
                nameplate.AddToClassList("pd-st-node-nameplate--selected");
            ApplySkillNameplateFrame(nameplate, isSelected, state == SkillNodeUnlockState.Locked);

            var shortLbl = new Label(FormatShortSkillTreeLabel(SkillTreeSystem.GetLocalizedSkillTitle(node, UiLang))) { pickingMode = PickingMode.Ignore };
            shortLbl.userData = PreLocalizedText.Marker;
            shortLbl.AddToClassList("pd-st-node-label");
            shortLbl.style.maxWidth = containerW - 14f;
            shortLbl.style.unityFontStyleAndWeight = isSelected || curRank > 0 || state == SkillNodeUnlockState.Available ? FontStyle.Bold : FontStyle.Normal;
            shortLbl.style.color = isSelected
                ? CosmicTheme.Gold
                : (state == SkillNodeUnlockState.Locked
                    ? new Color(0.58f, 0.66f, 0.80f, 0.90f)
                    : CosmicTheme.TextTitle);
            nameplate.Add(shortLbl);

            wrapper.Add(nodeBox);
            wrapper.Add(rankPill);
            wrapper.Add(nameplate);
            return wrapper;
        }

        private VisualElement _skillLevelUpBackdrop;
        private VisualElement _skillUpgradeModalCard;
        private VisualElement _skillUpgradeIconFrame;
        private VisualElement _skillUpgradeBurstOverlay;
        private VisualElement _skillUpgradeCardSheenOverlay;
        private bool _skillUpgradeFxActive;
        private float _skillUpgradeFxStartTime;
        private const float SkillUpgradeFxDuration = 1.15f;
        private NextGenUpgradeCssVfx.UpgradePalette _skillUpgradeFxPalette;
        private string _quickSkillFxSkillId = "";
        private float _quickSkillFxStartTime;
        private const float QuickSkillFxDuration = 0.95f;
        private bool _quickSkillFxSuccess;
        private NextGenUpgradeCssVfx.UpgradePalette _quickSkillFxPalette;
        private VisualElement _quickSkillFxNodeBox;
        private VisualElement _quickSkillFxBurstOverlay;
        private SkillTreeNodeDefinition _pendingSkillUpgradeNode;
        private int _pendingSkillUpgradeOldRank;
        private bool _skillUpgradeConfirmBusy;
        private bool _skillUpgradeConsumed;

        public bool IsSkillLevelUpModalOpen => _skillLevelUpBackdrop != null && _skillLevelUpBackdrop.parent != null;
        public bool IsSkillUpgradeAwaitingConfirmation => IsSkillLevelUpModalOpen && !_skillUpgradeConsumed;

        public void CloseSkillLevelUpModal()
        {
            if (_skillLevelUpBackdrop != null)
            {
                _skillLevelUpBackdrop.RemoveFromHierarchy();
                _skillLevelUpBackdrop = null;
            }
            _skillUpgradeModalCard = null;
            _skillUpgradeIconFrame = null;
            _skillUpgradeBurstOverlay = null;
            _skillUpgradeCardSheenOverlay = null;
            _skillUpgradeFxActive = false;
            _pendingSkillUpgradeNode = null;
            _pendingSkillUpgradeOldRank = 0;
            _skillUpgradeConfirmBusy = false;
            _skillUpgradeConsumed = false;
        }

        private void TriggerQuickSkillNodeBurst(SkillTreeNodeDefinition node, bool success, bool isMaxOrCapstone)
        {
            if (node == null) return;
            _quickSkillFxSkillId = node.SkillId;
            _quickSkillFxStartTime = Time.unscaledTime;
            _quickSkillFxSuccess = success;
            Color accent = isMaxOrCapstone ? CosmicTheme.Gold : CosmicTheme.Cyan;
            _quickSkillFxPalette = NextGenUpgradeCssVfx.GetSkillUpgradePalette(accent, isMaxOrCapstone);
        }

        private void UpdateSkillUpgradeNextGenVfx()
        {
            // 1) Efeito no modal de confirmação (quando usado)
            if (_skillUpgradeFxActive && _skillLevelUpBackdrop != null)
            {
                float elapsed = Time.unscaledTime - _skillUpgradeFxStartTime;
                float t = Mathf.Clamp01(elapsed / SkillUpgradeFxDuration);

                if (_skillUpgradeIconFrame != null)
                {
                    float s = NextGenUpgradeCssVfx.EvaluateElasticPopScale(t, isSuccess: true);
                    _skillUpgradeIconFrame.style.scale = new Scale(new Vector3(s, s, 1f));
                }

                _skillUpgradeBurstOverlay?.MarkDirtyRepaint();
                _skillUpgradeCardSheenOverlay?.MarkDirtyRepaint();

                if (t > 0.80f && _skillLevelUpBackdrop != null)
                {
                    float fadeOut = Mathf.Clamp01(1f - (t - 0.80f) / 0.20f);
                    _skillLevelUpBackdrop.style.opacity = fadeOut;
                }

                if (elapsed >= SkillUpgradeFxDuration)
                    _skillUpgradeFxActive = false;
            }

            // 2) Efeito instantâneo direto no nó da árvore ao evoluir com duplo clique rápido (2×)
            if (!string.IsNullOrEmpty(_quickSkillFxSkillId))
            {
                float qElapsed = Time.unscaledTime - _quickSkillFxStartTime;
                if (qElapsed >= QuickSkillFxDuration)
                {
                    if (_quickSkillFxNodeBox != null)
                    {
                        _quickSkillFxNodeBox.style.scale = new Scale(Vector3.one);
                        _quickSkillFxNodeBox.style.translate = new Translate(0f, 0f, 0f);
                    }
                    _quickSkillFxSkillId = "";
                    _quickSkillFxNodeBox = null;
                    _quickSkillFxBurstOverlay = null;
                }
                else
                {
                    float qt = Mathf.Clamp01(qElapsed / QuickSkillFxDuration);
                    if (_quickSkillFxNodeBox != null)
                    {
                        float s = NextGenUpgradeCssVfx.EvaluateElasticPopScale(qt, _quickSkillFxSuccess);
                        float shakeX = _quickSkillFxSuccess ? 0f : NextGenUpgradeCssVfx.EvaluateErrorShakeX(qt);
                        _quickSkillFxNodeBox.style.scale = new Scale(new Vector3(s, s, 1f));
                        _quickSkillFxNodeBox.style.translate = new Translate(shakeX, 0f, 0f);
                    }
                    _quickSkillFxBurstOverlay?.MarkDirtyRepaint();
                }
            }
        }

        public void CancelPendingSkillUpgrade()
        {
            if (_skillUpgradeConsumed) return;
            CloseSkillLevelUpModal();
        }

        /// <summary>
        /// Abre o modal de confirmação (sim/não) antes de gastar JP. Não altera rank nem pontos.
        /// Usado no clique único em APRENDER/EVOLUIR ou clique direito em skill não aprendida.
        /// </summary>
        private void TryUpgradeSkillFromTree(SkillTreeNodeDefinition node)
        {
            if (node == null || _unit == null || _skillUpgradeConfirmBusy) return;
            if (!SkillTreeSystem.CanUnlockOrUpgrade(_unit, node.SkillId, UiLang, out string reason))
            {
                _feedback?.ShowToast(reason, CombatFeedbackStyle.NormalDamage, 1.5f);
                RefreshActiveTabContent();
                return;
            }

            ShowSkillUpgradeConfirmModal(node);
        }

        /// <summary>
        /// Duplo clique rápido (2×) na habilidade: faz o upgrade imediatamente (sem abrir modal de confirmação),
        /// gasta JP uma vez, sincroniza hotbar se recém-aprendida e dispara o burst vetorial next-gen direto no nó.
        /// </summary>
        public bool TryInstantUpgradeSkillFromTree(SkillTreeNodeDefinition node)
        {
            if (node == null || _unit == null || _skillUpgradeConfirmBusy)
                return false;

            _skillUpgradeConfirmBusy = true;
            var lang = UiLang;
            try
            {
                if (!SkillTreeSystem.CanUnlockOrUpgrade(_unit, node.SkillId, lang, out string reason))
                {
                    TriggerQuickSkillNodeBurst(node, success: false, isMaxOrCapstone: node.IsCapstone);
                    _feedback?.ShowToast(reason, CombatFeedbackStyle.NormalDamage, 1.6f);
                    RefreshActiveTabContent();
                    return false;
                }

                int oldRank = SkillTreeSystem.GetRank(_unit, node.SkillId);
                bool hadExplicitRankBefore = _unit.SkillRanks != null &&
                    _unit.SkillRanks.Exists(r => string.Equals(r.SkillId, node.SkillId, StringComparison.OrdinalIgnoreCase) && r.Rank > 0);

                bool ok;
                string msg;
                var session = ResolveSession();
                if (session != null && !string.IsNullOrEmpty(_unit.UnitId) && session.FindRosterUnit(_unit.UnitId) != null)
                {
                    var result = session.UnlockOrUpgradeUnitSkill(_unit.UnitId, node.SkillId);
                    ok = result != null && result.Ok;
                    msg = result != null ? result.Message : reason;
                    if (ok)
                    {
                        var rosterUnit = session.FindRosterUnit(_unit.UnitId);
                        if (rosterUnit != null && !ReferenceEquals(rosterUnit, _unit))
                            _unit = rosterUnit;
                    }
                }
                else
                {
                    ok = SkillTreeSystem.TryUnlockOrUpgrade(_unit, node.SkillId, lang, out msg);
                }

                if (!ok)
                {
                    TriggerQuickSkillNodeBurst(node, success: false, isMaxOrCapstone: node.IsCapstone);
                    _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 1.6f);
                    RefreshActiveTabContent();
                    return false;
                }

                int newRank = SkillTreeSystem.GetRank(_unit, node.SkillId);
                bool wasFirstLearn = oldRank <= 0;
                bool isMaxed = newRank >= node.MaxRank;
                string title = SkillTreeSystem.GetLocalizedSkillTitle(node, lang);

                if ((wasFirstLearn || !hadExplicitRankBefore) && node.Kind == SkillKind.Active)
                {
                    int boundSlot = SkillHotbarBindings.BindNewlyLearnedSkill(_unit, node.SkillId);
                    if (boundSlot >= 0)
                    {
                        _feedback?.ShowToast(
                            HL("hotbar.assign.done", title, boundSlot + 1),
                            CombatFeedbackStyle.AchievementToast,
                            2.0f);
                    }
                    else
                    {
                        _feedback?.ShowToast($"✦ {title} — Nv. {newRank}/{node.MaxRank}!", CombatFeedbackStyle.AchievementToast, 1.8f);
                    }
                }
                else
                {
                    _feedback?.ShowToast($"✦ {title} — Nv. {newRank}/{node.MaxRank}!", CombatFeedbackStyle.AchievementToast, 1.8f);
                }

                TriggerQuickSkillNodeBurst(node, success: true, isMaxOrCapstone: isMaxed || node.IsCapstone);
                TriggerPedestalEnergyPulse(EquipmentSlot.Weapon);
                RefreshHeaderResourceIndicators();
                RefreshActiveTabContent();
                return true;
            }
            finally
            {
                _skillUpgradeConfirmBusy = false;
            }
        }

        public void ShowSkillUpgradeConfirmModal(SkillTreeNodeDefinition node)
        {
            if (node == null || _unit == null) return;
            int oldRank = SkillTreeSystem.GetRank(_unit, node.SkillId);
            int newRank = Mathf.Min(node.MaxRank, oldRank + 1);
            if (oldRank >= node.MaxRank) return;
            ShowSkillLevelUpModal(node, oldRank, newRank);
        }

        /// <summary>
        /// Modal cósmico de confirmação para Ascensão Lendária (100.000 JP + 25.000.000 SOB).
        /// Nada é gasto até o jogador confirmar; ao confirmar, ativa o Modo Lendário e a borda dourada.
        /// </summary>
        public void ShowSkillAscensionConfirmModal(SkillTreeNodeDefinition node)
        {
            if (node == null || _unit == null || _overlay == null) return;
            var existing = _overlay.Q<VisualElement>("skill_ascension_confirm_backdrop");
            existing?.RemoveFromHierarchy();

            var leg = SkillLegendaryAscensionCatalog.GetProfile(node.SkillId);
            var session = ResolveSession();
            var inv = session != null ? session.Inventory : null;

            var backdrop = new VisualElement { name = "skill_ascension_confirm_backdrop" };
            backdrop.pickingMode = PickingMode.Position;
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.style.alignItems = Align.Center;
            backdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.80f);
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                {
                    evt.StopPropagation();
                    backdrop.RemoveFromHierarchy();
                }
            });

            var card = new VisualElement { name = "skill_ascension_confirm_modal" };
            card.pickingMode = PickingMode.Position;
            card.style.flexDirection = FlexDirection.Column;
            card.style.alignItems = Align.Center;
            card.style.width = 480;
            card.style.maxWidth = Length.Percent(92);
            card.style.paddingTop = 22;
            card.style.paddingBottom = 20;
            card.style.paddingLeft = 24;
            card.style.paddingRight = 24;
            card.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.98f);
            SetBorderWidth(card.style, 2f);
            SetBorderColor(card.style, new Color(1f, 0.84f, 0.34f, 0.92f));
            SetBorderRadius(card.style, 12f);

            var crownTex = Resources.Load<Texture2D>(SkillAscensionConstants.CrownIconResourcePath);
            if (crownTex != null)
            {
                var crown = new VisualElement { pickingMode = PickingMode.Ignore };
                crown.style.width = 64;
                crown.style.height = 64;
                crown.style.marginBottom = 8;
                crown.style.backgroundImage = new StyleBackground(crownTex);
                crown.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                card.Add(crown);
            }

            var header = new Label("ASCENSÃO AO MODO LENDÁRIO");
            header.style.fontSize = 11f;
            header.style.letterSpacing = 1.6f;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.color = CosmicTheme.Gold;
            header.style.marginBottom = 4;
            card.Add(header);

            var titleLbl = new Label(leg != null ? leg.LegendaryTitlePt : SkillTreeSystem.GetLocalizedSkillTitle(node, UiLang));
            titleLbl.style.fontSize = 18f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = Color.white;
            titleLbl.style.whiteSpace = WhiteSpace.Normal;
            titleLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            titleLbl.style.marginBottom = 6;
            card.Add(titleLbl);

            if (leg != null)
            {
                var effLbl = new Label(leg.EffectSummaryPt);
                effLbl.style.fontSize = 12.5f;
                effLbl.style.color = new Color(0.86f, 0.93f, 1f);
                effLbl.style.whiteSpace = WhiteSpace.Normal;
                effLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                effLbl.style.marginBottom = 10;
                card.Add(effLbl);
            }

            var bonusBox = new Label("+65% Dano Final · -18% Recarga · -15% Custo MP\n+2 Estágios Cinematográficos · Borda Dourada Permanente");
            bonusBox.style.fontSize = 12f;
            bonusBox.style.unityFontStyleAndWeight = FontStyle.Bold;
            bonusBox.style.color = new Color(0.45f, 0.98f, 0.78f);
            bonusBox.style.unityTextAlign = TextAnchor.MiddleCenter;
            bonusBox.style.whiteSpace = WhiteSpace.Normal;
            bonusBox.style.paddingLeft = bonusBox.style.paddingRight = 12;
            bonusBox.style.paddingTop = bonusBox.style.paddingBottom = 8;
            bonusBox.style.marginBottom = 12;
            bonusBox.style.backgroundColor = new Color(0.094f, 0.094f, 0.094f, 0.92f);
            SetBorderWidth(bonusBox.style, 1f);
            SetBorderColor(bonusBox.style, new Color(0.28f, 0.85f, 0.66f, 0.52f));
            SetBorderRadius(bonusBox.style, 8f);
            card.Add(bonusBox);

            var costLbl = new Label($"Custo: {SkillAscensionConstants.RequiredJp.ToString("N0", PtBr)} JP  +  {SkillAscensionConstants.RequiredSovereigns.ToString("N0", PtBr)} Soberanos");
            costLbl.style.fontSize = 13.5f;
            costLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            costLbl.style.color = CosmicTheme.Gold;
            costLbl.style.marginBottom = 14;
            card.Add(costLbl);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.Center;
            btnRow.style.alignItems = Align.Center;

            var cancelBtn = new Button(() => backdrop.RemoveFromHierarchy()) { name = "skill_ascend_cancel_btn", text = "CANCELAR" };
            cancelBtn.style.minWidth = 128;
            cancelBtn.style.minHeight = 38;
            cancelBtn.style.marginRight = 12;
            cancelBtn.style.fontSize = 13f;
            cancelBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            cancelBtn.style.color = CosmicTheme.TextMuted;
            cancelBtn.style.backgroundColor = new Color(0.060f, 0.060f, 0.060f, 0.95f);
            SetBorderWidth(cancelBtn.style, 1.2f);
            SetBorderColor(cancelBtn.style, new Color(0.45f, 0.56f, 0.72f, 0.58f));
            SetBorderRadius(cancelBtn.style, 8f);

            var confirmBtn = new Button(() =>
            {
                bool ok;
                string msg;
                if (session != null && !string.IsNullOrEmpty(_unit.UnitId) && session.FindRosterUnit(_unit.UnitId) != null)
                {
                    var res = session.AscendUnitSkill(_unit.UnitId, node.SkillId);
                    ok = res != null && res.Ok;
                    msg = res != null ? res.Message : "";
                    if (ok)
                    {
                        var rosterUnit = session.FindRosterUnit(_unit.UnitId);
                        if (rosterUnit != null && !ReferenceEquals(rosterUnit, _unit))
                            _unit = rosterUnit;
                    }
                }
                else
                {
                    ok = SkillTreeSystem.TryAscendSkill(_unit, inv, node.SkillId, UiLang, out msg);
                }

                backdrop.RemoveFromHierarchy();
                if (ok)
                {
                    TriggerQuickSkillNodeBurst(node, success: true, isMaxOrCapstone: true);
                    _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 3.0f);
                }
                else
                {
                    _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.0f);
                }
                RefreshActiveTabContent();
            }) { name = "skill_ascend_confirm_btn", text = "CONFIRMAR ASCENSÃO" };
            confirmBtn.style.minWidth = 186;
            confirmBtn.style.minHeight = 38;
            confirmBtn.style.fontSize = 13f;
            confirmBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            confirmBtn.style.color = new Color(0.08f, 0.05f, 0.01f);
            confirmBtn.style.backgroundColor = new Color(0.96f, 0.74f, 0.18f, 0.98f);
            SetBorderWidth(confirmBtn.style, 1.5f);
            SetBorderColor(confirmBtn.style, new Color(1f, 0.94f, 0.62f, 1f));
            SetBorderRadius(confirmBtn.style, 8f);

            btnRow.Add(cancelBtn);
            btnRow.Add(confirmBtn);
            card.Add(btnRow);
            backdrop.Add(card);
            _overlay.Add(backdrop);
        }

        /// <summary>
        /// Modal de confirmação antes do gasto de JP: título "Aprender X?" / "Evoluir X para o Nível N?",
        /// custo, melhorias atuais→próximo, botões CONFIRMAR e CANCELAR. Nada é gasto até confirmar.
        /// </summary>
        public void ShowSkillLevelUpModal(SkillTreeNodeDefinition node, int oldRank, int newRank)
        {
            if (node == null || _overlay == null) return;
            CloseSkillLevelUpModal();

            _pendingSkillUpgradeNode = node;
            _pendingSkillUpgradeOldRank = Math.Max(0, oldRank);
            _skillUpgradeConsumed = false;
            _skillUpgradeConfirmBusy = false;

            var lang = UiLang;
            var summary = SkillTreeSystem.BuildUpgradeSummary(_unit, node, oldRank, newRank, lang);
            bool isMaxed = summary.NewRank >= summary.MaxRank;
            Color primaryAccent = isMaxed || node.IsCapstone ? CosmicTheme.Gold : CosmicTheme.Cyan;

            var backdrop = new VisualElement { name = "skill_level_up_alert_backdrop" };
            backdrop.pickingMode = PickingMode.Position;
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.style.alignItems = Align.Center;
            backdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.74f);
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                {
                    evt.StopPropagation();
                    CancelPendingSkillUpgrade();
                }
            });

            var card = new VisualElement { name = "skill_level_up_alert_modal" };
            card.AddToClassList("pd-skill-upgrade-card");
            card.pickingMode = PickingMode.Position;
            card.style.position = Position.Relative;
            card.style.flexDirection = FlexDirection.Column;
            card.style.alignItems = Align.Center;
            card.style.width = 516;
            card.style.maxWidth = Length.Percent(94);
            card.style.paddingTop = 22;
            card.style.paddingBottom = 20;
            card.style.paddingLeft = 26;
            card.style.paddingRight = 26;
            card.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.97f);
            SetBorderWidth(card.style, 1.5f);
            SetBorderColor(card.style, new Color(primaryAccent.r, primaryAccent.g, primaryAccent.b, 0.72f));
            card.style.borderTopWidth = 2.5f;
            card.style.borderTopColor = primaryAccent;
            SetBorderRadius(card.style, 12f);
            _skillUpgradeModalCard = card;
            _skillUpgradeFxPalette = NextGenUpgradeCssVfx.GetSkillUpgradePalette(primaryAccent, isMaxed || node.IsCapstone);

            var cardSheen = new VisualElement { name = "skill_level_up_card_sheen", pickingMode = PickingMode.Ignore };
            cardSheen.style.position = Position.Absolute;
            cardSheen.style.left = 0; cardSheen.style.right = 0;
            cardSheen.style.top = 0; cardSheen.style.bottom = 0;
            cardSheen.style.overflow = Overflow.Hidden;
            SetBorderRadius(cardSheen.style, 12f);
            cardSheen.style.display = DisplayStyle.None;
            cardSheen.generateVisualContent += ctx =>
            {
                if (!_skillUpgradeFxActive) return;
                Rect r = cardSheen.contentRect;
                if (r.width < 20f || r.height < 20f) return;
                float t = Mathf.Clamp01((Time.unscaledTime - _skillUpgradeFxStartTime) / SkillUpgradeFxDuration);
                if (t >= 0.14f && t <= 0.72f)
                {
                    float u = (t - 0.14f) / 0.58f;
                    NextGenUpgradeCssVfx.PaintButtonSpecularSheen(ctx.painter2D, r, u, _skillUpgradeFxPalette.Primary, 1.15f);
                }
            };
            card.Add(cardSheen);
            _skillUpgradeCardSheenOverlay = cardSheen;

            PDDesignSystem.AttachSoftModalBacklight(
                backdrop,
                card,
                primaryAccent,
                new Color(0.56f, 0.38f, 0.96f, 1f));

            var kicker = new Label("✦  " + LocalizationCatalog.Get("skills.confirm.kicker", lang) + "  ✦")
            {
                name = "skill_level_up_kicker",
                userData = PreLocalizedText.Marker
            };
            kicker.style.fontSize = 10;
            kicker.style.letterSpacing = 2.2f;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.color = CosmicTheme.Cyan;
            kicker.style.marginBottom = 4;
            card.Add(kicker);

            if (summary.IsSpeciesSkill && !string.IsNullOrEmpty(summary.SpeciesChipLabel))
            {
                var speciesChip = new Label(summary.SpeciesChipLabel)
                {
                    name = "skill_level_up_species_chip",
                    userData = PreLocalizedText.Marker
                };
                speciesChip.style.fontSize = 10;
                speciesChip.style.unityFontStyleAndWeight = FontStyle.Bold;
                speciesChip.style.letterSpacing = 1.1f;
                speciesChip.style.color = CosmicTheme.Gold;
                speciesChip.style.backgroundColor = new Color(0.08f, 0.07f, 0.03f, 0.94f);
                speciesChip.style.paddingLeft = 10;
                speciesChip.style.paddingRight = 10;
                speciesChip.style.paddingTop = 2;
                speciesChip.style.paddingBottom = 2;
                speciesChip.style.marginBottom = 8;
                SetBorderWidth(speciesChip.style, 1f);
                SetBorderColor(speciesChip.style, new Color(CosmicTheme.Gold.r, CosmicTheme.Gold.g, CosmicTheme.Gold.b, 0.85f));
                SetBorderRadius(speciesChip.style, 8f);
                card.Add(speciesChip);
            }

            var headline = new Label(summary.Headline) { name = "skill_level_up_headline", userData = PreLocalizedText.Marker };
            headline.style.width = Length.Percent(100);
            headline.style.fontSize = 20;
            headline.style.unityFontStyleAndWeight = FontStyle.Bold;
            headline.style.color = new Color(1.00f, 0.93f, 0.66f, 1f);
            headline.style.unityTextAlign = TextAnchor.MiddleCenter;
            headline.style.whiteSpace = WhiteSpace.Normal;
            headline.style.marginBottom = 10;
            headline.style.textShadow = new TextShadow
            {
                offset = Vector2.zero,
                blurRadius = 8f,
                color = new Color(1.00f, 0.78f, 0.28f, 0.45f)
            };
            card.Add(headline);

            var levelPill = new Label(summary.LevelTransitionText) { name = "skill_level_up_transition", userData = PreLocalizedText.Marker };
            levelPill.style.fontSize = 11.5f;
            levelPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            levelPill.style.color = isMaxed ? CosmicTheme.Gold : CosmicTheme.TextTitle;
            levelPill.style.paddingLeft = 14; levelPill.style.paddingRight = 14;
            levelPill.style.paddingTop = 4; levelPill.style.paddingBottom = 4;
            levelPill.style.marginBottom = 10;
            levelPill.style.backgroundColor = new Color(0.032f, 0.032f, 0.032f, 0.92f);
            SetBorderWidth(levelPill.style, 1f);
            SetBorderColor(levelPill.style, new Color(primaryAccent.r, primaryAccent.g, primaryAccent.b, 0.55f));
            SetBorderRadius(levelPill.style, 12f);
            card.Add(levelPill);

            // Linha horizontal: Custo em JP + JP disponível lado a lado
            int availableJp = _unit != null ? Mathf.Max(0, _unit.JobPoints) : 0;
            bool hasEnoughJp = availableJp >= summary.JpCost;

            var jpRow = new VisualElement { name = "skill_level_up_jp_row", pickingMode = PickingMode.Ignore };
            jpRow.style.flexDirection = FlexDirection.Row;
            jpRow.style.alignItems = Align.Center;
            jpRow.style.justifyContent = Justify.Center;
            jpRow.style.marginBottom = 16;

            var costPill = new Label(summary.CostText) { name = "skill_level_up_jp_cost", userData = PreLocalizedText.Marker };
            costPill.style.fontSize = 12.5f;
            costPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            costPill.style.color = CosmicTheme.Gold;
            costPill.style.paddingLeft = 10; costPill.style.paddingRight = 10;
            costPill.style.paddingTop = 3; costPill.style.paddingBottom = 3;
            costPill.style.backgroundColor = new Color(0.11f, 0.09f, 0.03f, 0.88f);
            SetBorderWidth(costPill.style, 1f);
            SetBorderColor(costPill.style, new Color(CosmicTheme.Gold.r, CosmicTheme.Gold.g, CosmicTheme.Gold.b, 0.55f));
            SetBorderRadius(costPill.style, 8f);
            jpRow.Add(costPill);

            var jpSep = new Label("·") { pickingMode = PickingMode.Ignore };
            jpSep.style.fontSize = 14f;
            jpSep.style.unityFontStyleAndWeight = FontStyle.Bold;
            jpSep.style.color = new Color(0.55f, 0.72f, 0.90f, 0.65f);
            jpSep.style.marginLeft = 8;
            jpSep.style.marginRight = 8;
            jpRow.Add(jpSep);

            Color availAccent = hasEnoughJp
                ? new Color(0.38f, 0.96f, 0.76f, 1f)
                : new Color(1.00f, 0.48f, 0.44f, 1f);
            var availPill = new Label(LocalizationCatalog.Format("skills.confirm.available_jp", lang, availableJp))
            {
                name = "skill_level_up_jp_available",
                userData = PreLocalizedText.Marker
            };
            availPill.style.fontSize = 12.5f;
            availPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            availPill.style.color = availAccent;
            availPill.style.paddingLeft = 10; availPill.style.paddingRight = 10;
            availPill.style.paddingTop = 3; availPill.style.paddingBottom = 3;
            availPill.style.backgroundColor = hasEnoughJp
                ? new Color(0.094f, 0.094f, 0.094f, 0.88f)
                : new Color(0.16f, 0.04f, 0.05f, 0.88f);
            SetBorderWidth(availPill.style, 1f);
            SetBorderColor(availPill.style, new Color(availAccent.r, availAccent.g, availAccent.b, 0.55f));
            SetBorderRadius(availPill.style, 8f);
            jpRow.Add(availPill);

            card.Add(jpRow);

            // Ícone grande preenchendo o quadro (sem disco teal atrás)
            var iconStage = new VisualElement { name = "skill_level_up_icon_stage", pickingMode = PickingMode.Ignore };
            iconStage.style.width = 176;
            iconStage.style.height = 176;
            iconStage.style.position = Position.Relative;
            iconStage.style.justifyContent = Justify.Center;
            iconStage.style.alignItems = Align.Center;
            iconStage.style.marginBottom = 16;

            var iconFrame = new VisualElement { name = "skill_level_up_icon_frame", pickingMode = PickingMode.Ignore };
            iconFrame.AddToClassList("pd-skill-upgrade-icon-frame");
            iconFrame.style.width = 168;
            iconFrame.style.height = 168;
            iconFrame.style.paddingTop = iconFrame.style.paddingBottom = 0;
            iconFrame.style.paddingLeft = iconFrame.style.paddingRight = 0;
            iconFrame.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);
            iconFrame.style.overflow = Overflow.Hidden;
            SetBorderWidth(iconFrame.style, 2f);
            SetBorderColor(iconFrame.style, primaryAccent);
            SetBorderRadius(iconFrame.style, 12f);
            _skillUpgradeIconFrame = iconFrame;

            var skillIconEl = new VisualElement { name = "skill_level_up_icon_image", pickingMode = PickingMode.Ignore };
            skillIconEl.style.width = Length.Percent(100);
            skillIconEl.style.height = Length.Percent(100);
            SetBorderRadius(skillIconEl.style, 10f);
            var skillTex = ResolveSkillIconTexture(node);
            if (skillTex != null)
            {
                skillIconEl.style.backgroundImage = new StyleBackground(skillTex);
                skillIconEl.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            }
            iconFrame.Add(skillIconEl);
            iconStage.Add(iconFrame);

            var burst = new VisualElement { name = "skill_level_up_success_burst", pickingMode = PickingMode.Ignore };
            burst.style.position = Position.Absolute;
            burst.style.left = -124; burst.style.top = -124; burst.style.right = -124; burst.style.bottom = -124;
            burst.style.display = DisplayStyle.None;
            burst.generateVisualContent += ctx =>
            {
                if (!_skillUpgradeFxActive) return;
                Rect r = burst.contentRect;
                if (r.width < 16f || r.height < 16f) return;
                float t = Mathf.Clamp01((Time.unscaledTime - _skillUpgradeFxStartTime) / SkillUpgradeFxDuration);
                Vector2 c = new Vector2(r.width * 0.5f, r.height * 0.5f);
                NextGenUpgradeCssVfx.PaintUpgradeBurst(
                    ctx.painter2D,
                    r,
                    c,
                    88f,
                    t,
                    _skillUpgradeFxPalette,
                    isSuccess: true,
                    intensityScale: 1.08f);
            };
            iconStage.Add(burst);
            _skillUpgradeBurstOverlay = burst;

            var rankBadge = new Label($"Nv. {summary.NewRank}/{summary.MaxRank}")
            {
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            rankBadge.style.position = Position.Absolute;
            rankBadge.style.right = 6;
            rankBadge.style.bottom = 6;
            rankBadge.style.paddingLeft = 8; rankBadge.style.paddingRight = 8;
            rankBadge.style.paddingTop = 2; rankBadge.style.paddingBottom = 2;
            rankBadge.style.fontSize = 11;
            rankBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            rankBadge.style.color = isMaxed ? CosmicTheme.Gold : new Color(0.38f, 0.98f, 0.78f, 1f);
            rankBadge.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);
            SetBorderWidth(rankBadge.style, 1.2f);
            SetBorderColor(rankBadge.style, primaryAccent);
            SetBorderRadius(rankBadge.style, 6f);
            iconStage.Add(rankBadge);

            card.Add(iconStage);

            var upgradesBox = new VisualElement { name = "skill_level_up_improvements_box" };
            upgradesBox.style.width = Length.Percent(100);
            upgradesBox.style.paddingTop = 12;
            upgradesBox.style.paddingBottom = 12;
            upgradesBox.style.paddingLeft = 14;
            upgradesBox.style.paddingRight = 14;
            upgradesBox.style.marginBottom = 16;
            upgradesBox.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.90f);
            SetBorderWidth(upgradesBox.style, 1f);
            SetBorderColor(upgradesBox.style, new Color(0.28f, 0.56f, 0.84f, 0.36f));
            SetBorderRadius(upgradesBox.style, 8f);

            var upgradesTitle = new Label(LocalizationCatalog.Get("skills.confirm.improvements", lang))
            {
                name = "skill_level_up_improvements_title",
                userData = PreLocalizedText.Marker
            };
            upgradesTitle.style.fontSize = 10;
            upgradesTitle.style.letterSpacing = 1.4f;
            upgradesTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            upgradesTitle.style.color = CosmicTheme.Cyan;
            upgradesTitle.style.marginBottom = 7;
            upgradesBox.Add(upgradesTitle);

            for (int i = 0; i < summary.ImprovementLines.Count; i++)
            {
                string line = summary.ImprovementLines[i];
                bool isSpecial = line.StartsWith("★") || line.StartsWith("✦");
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.FlexStart;
                row.style.marginBottom = i < summary.ImprovementLines.Count - 1 ? 5 : 0;

                var bullet = new Label(isSpecial ? "" : "▲ ") { pickingMode = PickingMode.Ignore };
                bullet.style.fontSize = 11.5f;
                bullet.style.unityFontStyleAndWeight = FontStyle.Bold;
                bullet.style.color = new Color(0.28f, 0.96f, 0.62f, 1f);
                bullet.style.flexShrink = 0;

                var lineLbl = new Label(line) { pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
                lineLbl.style.fontSize = 12;
                lineLbl.style.unityFontStyleAndWeight = i == 0 || isSpecial ? FontStyle.Bold : FontStyle.Normal;
                lineLbl.style.color = isSpecial
                    ? CosmicTheme.Gold
                    : (i == 0 ? new Color(0.42f, 0.98f, 0.72f, 1f) : CosmicTheme.TextTitle);
                lineLbl.style.whiteSpace = WhiteSpace.Normal;
                lineLbl.style.flexShrink = 1;

                if (!isSpecial) row.Add(bullet);
                row.Add(lineLbl);
                upgradesBox.Add(row);
            }

            string desc = SkillTreeSystem.GetLocalizedSkillDescription(node, lang);
            if (!string.IsNullOrWhiteSpace(desc))
            {
                var descLbl = new Label(desc) { userData = PreLocalizedText.Marker };
                descLbl.style.fontSize = 10.5f;
                descLbl.style.color = CosmicTheme.TextMuted;
                descLbl.style.whiteSpace = WhiteSpace.Normal;
                descLbl.style.marginTop = 8;
                descLbl.style.paddingTop = 7;
                descLbl.style.borderTopWidth = 1;
                descLbl.style.borderTopColor = new Color(0.28f, 0.48f, 0.72f, 0.24f);
                upgradesBox.Add(descLbl);
            }

            card.Add(upgradesBox);

            var btnRow = new VisualElement { name = "skill_level_up_btn_row" };
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.Center;
            btnRow.style.alignItems = Align.Center;

            var cancelBtn = new Button(CancelPendingSkillUpgrade)
            {
                name = "skill_level_up_cancel_btn",
                text = LocalizationCatalog.Get("skills.confirm.cancel", lang),
                userData = PreLocalizedText.Marker
            };
            cancelBtn.style.width = 168;
            cancelBtn.style.height = 36;
            cancelBtn.style.marginRight = 14;
            cancelBtn.style.fontSize = 12.5f;
            cancelBtn.style.letterSpacing = 1.2f;
            cancelBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            cancelBtn.style.color = CosmicTheme.TextTitle;
            cancelBtn.style.backgroundColor = new Color(0.060f, 0.060f, 0.060f, 0.96f);
            SetBorderWidth(cancelBtn.style, 1.5f);
            SetBorderColor(cancelBtn.style, new Color(0.45f, 0.55f, 0.70f, 0.75f));
            SetBorderRadius(cancelBtn.style, 7f);

            var okBtn = new Button(() => ConfirmPendingSkillUpgrade())
            {
                name = "skill_level_up_confirm_btn",
                text = LocalizationCatalog.Get("skills.confirm.confirm", lang),
                userData = PreLocalizedText.Marker
            };
            okBtn.AddToClassList("pd-btn-primary");
            okBtn.style.width = 188;
            okBtn.style.height = 36;
            okBtn.style.fontSize = 12.5f;
            okBtn.style.letterSpacing = 1.4f;
            okBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            okBtn.style.color = Color.black;
            okBtn.style.backgroundColor = new Color(0.32f, 0.94f, 0.82f, 0.98f);
            SetBorderWidth(okBtn.style, 1.5f);
            SetBorderColor(okBtn.style, primaryAccent);
            SetBorderRadius(okBtn.style, 7f);

            btnRow.Add(cancelBtn);
            btnRow.Add(okBtn);
            card.Add(btnRow);
            PDDesignSystem.BoostMenuTypography(card);

            backdrop.Add(card);
            _overlay.Add(backdrop);
            backdrop.BringToFront();
            _skillLevelUpBackdrop = backdrop;
        }

        /// <summary>
        /// Confirma o aprendizado/evolução: gasta JP exatamente uma vez (sessão quando houver, senão fallback local).
        /// </summary>
        public bool ConfirmPendingSkillUpgrade()
        {
            if (!IsSkillLevelUpModalOpen || _skillUpgradeConsumed || _skillUpgradeConfirmBusy)
                return false;
            if (_pendingSkillUpgradeNode == null || _unit == null)
                return false;

            _skillUpgradeConfirmBusy = true;
            var node = _pendingSkillUpgradeNode;
            var lang = UiLang;
            try
            {
                if (!SkillTreeSystem.CanUnlockOrUpgrade(_unit, node.SkillId, lang, out string reason))
                {
                    _feedback?.ShowToast(reason, CombatFeedbackStyle.NormalDamage, 1.5f);
                    CloseSkillLevelUpModal();
                    RefreshActiveTabContent();
                    return false;
                }

                bool ok;
                string msg;
                bool hadExplicitRankBefore = _unit.SkillRanks != null &&
                    _unit.SkillRanks.Exists(r => string.Equals(r.SkillId, node.SkillId, StringComparison.OrdinalIgnoreCase) && r.Rank > 0);
                var session = ResolveSession();
                if (session != null && !string.IsNullOrEmpty(_unit.UnitId) && session.FindRosterUnit(_unit.UnitId) != null)
                {
                    var result = session.UnlockOrUpgradeUnitSkill(_unit.UnitId, node.SkillId);
                    ok = result != null && result.Ok;
                    msg = result != null ? result.Message : reason;
                    if (ok)
                    {
                        var rosterUnit = session.FindRosterUnit(_unit.UnitId);
                        if (rosterUnit != null && !ReferenceEquals(rosterUnit, _unit))
                            _unit = rosterUnit;
                    }
                }
                else
                {
                    ok = SkillTreeSystem.TryUnlockOrUpgrade(_unit, node.SkillId, lang, out msg);
                }

                if (!ok)
                {
                    _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 1.5f);
                    CloseSkillLevelUpModal();
                    RefreshActiveTabContent();
                    return false;
                }

                _skillUpgradeConsumed = true;
                bool wasFirstLearn = _pendingSkillUpgradeOldRank <= 0;
                if ((wasFirstLearn || !hadExplicitRankBefore) && node.Kind == SkillKind.Active)
                {
                    int boundSlot = SkillHotbarBindings.BindNewlyLearnedSkill(_unit, node.SkillId);
                    if (boundSlot >= 0)
                    {
                        _feedback?.ShowToast(
                            HL("hotbar.assign.done", SkillTreeSystem.GetLocalizedSkillTitle(node, lang), boundSlot + 1),
                            CombatFeedbackStyle.AchievementToast,
                            2.0f);
                    }
                }
                RefreshActiveTabContent();
                TriggerPedestalEnergyPulse(EquipmentSlot.Weapon);
                PlaySkillUpgradeSuccessFeedback(lang, wasFirstLearn);
                return true;
            }
            finally
            {
                _skillUpgradeConfirmBusy = false;
            }
        }

        private void PlaySkillUpgradeSuccessFeedback(GameLanguage lang, bool wasUnlock)
        {
            if (_skillLevelUpBackdrop == null) return;

            _skillUpgradeFxActive = true;
            _skillUpgradeFxStartTime = Time.unscaledTime;

            _skillUpgradeModalCard?.AddToClassList("pd-skill-upgrade-card--ignited");
            _skillUpgradeIconFrame?.AddToClassList("pd-skill-upgrade-icon-frame--ignited");

            var burst = _skillUpgradeBurstOverlay ?? _skillLevelUpBackdrop.Q("skill_level_up_success_burst");
            if (burst != null)
            {
                burst.style.display = DisplayStyle.Flex;
                burst.MarkDirtyRepaint();
            }

            if (_skillUpgradeCardSheenOverlay != null)
            {
                _skillUpgradeCardSheenOverlay.style.display = DisplayStyle.Flex;
                _skillUpgradeCardSheenOverlay.MarkDirtyRepaint();
            }

            var icon = _skillLevelUpBackdrop.Q("skill_level_up_icon_image");
            if (icon != null)
                icon.style.unityBackgroundImageTintColor = new Color(1.12f, 1.06f, 0.88f, 1f);

            var headline = _skillLevelUpBackdrop.Q<Label>("skill_level_up_headline");
            if (headline != null)
            {
                headline.text = LocalizationCatalog.Get(
                    wasUnlock ? "skills.confirm.success_learn" : "skills.confirm.success_upgrade", lang);
                headline.style.color = new Color(1.00f, 0.96f, 0.72f, 1f);
            }

            var cancelBtn = _skillLevelUpBackdrop.Q<Button>("skill_level_up_cancel_btn");
            if (cancelBtn != null)
                cancelBtn.style.display = DisplayStyle.None;

            var confirmBtn = _skillLevelUpBackdrop.Q<Button>("skill_level_up_confirm_btn");
            if (confirmBtn != null)
                confirmBtn.SetEnabled(false);

            var capturedBackdrop = _skillLevelUpBackdrop;
            capturedBackdrop.schedule.Execute(() =>
            {
                if (_skillLevelUpBackdrop == capturedBackdrop)
                {
                    CloseSkillLevelUpModal();
                    RefreshActiveTabContent();
                }
            }).ExecuteLater((long)(SkillUpgradeFxDuration * 1000f));
        }

        private VisualElement BuildSkillTreeInspector(SkillTreeNodeDefinition selectedNode, List<SkillTreeNodeDefinition> visibleNodes)
        {
            int curRank = SkillTreeSystem.GetRank(_unit, selectedNode.SkillId);
            int nextRank = Mathf.Min(selectedNode.MaxRank, curRank + 1);
            float curMult = SkillTreeSystem.GetRankPowerMultiplier(Mathf.Max(1, curRank));
            float nextMult = SkillTreeSystem.GetRankPowerMultiplier(nextRank);
            var state = SkillTreeSystem.GetNodeUnlockState(_unit, selectedNode);
            bool canUpgrade = SkillTreeSystem.CanUnlockOrUpgrade(_unit, selectedNode.SkillId, UiLang, out string reason);
            int availableJp = _unit != null ? _unit.JobPoints : 0;
            bool isMaxed = curRank >= selectedNode.MaxRank;
            bool hasEnoughJp = isMaxed || availableJp >= selectedNode.JpCostPerRank;

            var inspector = new VisualElement { name = "skill_tree_inspector" };
            inspector.style.minHeight = 0; // painel compacto (a regra do USS exigia 236 px)

            // 1) Fundo obsidiana encaixado atrás da moldura metálica do console
            var inspBg = new VisualElement { pickingMode = PickingMode.Ignore };
            inspBg.AddToClassList("pd-st-inspector-bg");
            inspector.Add(inspBg);

            // --- Coluna 1 (Esquerda): Arte Grande em Relicário Forjado (156x156) + Título + Descrição + Métricas ---
            var leftCol = new VisualElement();
            leftCol.name = "skill_inspector_col_left";
            leftCol.style.flexGrow = 1.6f;
            leftCol.style.flexShrink = 1;
            leftCol.style.flexBasis = 400;
            leftCol.style.minWidth = 300;
            leftCol.style.flexDirection = FlexDirection.Row;
            leftCol.style.flexWrap = Wrap.Wrap;
            leftCol.style.alignItems = Align.Center;
            leftCol.style.marginRight = 10;
            leftCol.style.marginTop = 2;
            leftCol.style.marginBottom = 2;

            var bigIconWrap = new VisualElement { name = "skill_inspector_icon" };
            bigIconWrap.AddToClassList("pd-st-insp-icon-wrap");
            bigIconWrap.style.width = 84;
            bigIconWrap.style.height = 84;
            bigIconWrap.style.marginRight = 14;

            var bigIconArt = new VisualElement { pickingMode = PickingMode.Ignore };
            bigIconArt.AddToClassList("pd-st-insp-icon-art");
            var iconTex = ResolveSkillIconTexture(selectedNode);
            if (iconTex != null)
            {
                bigIconArt.style.backgroundImage = new StyleBackground(iconTex);
                bigIconArt.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            }
            bigIconWrap.Add(bigIconArt);

            bool inspTranscended = IsSkillNodeTranscended(_unit, selectedNode);
            string inspSocketRes = ResolveSkillNodeSocketResource(selectedNode, state, inspTranscended);
            var inspSocketTex = Resources.Load<Texture2D>(inspSocketRes);
            if (inspSocketTex != null)
            {
                var inspSocket = new VisualElement { pickingMode = PickingMode.Ignore };
                inspSocket.AddToClassList("pd-st-insp-icon-socket");
                inspSocket.style.backgroundImage = new StyleBackground(inspSocketTex);
                bigIconWrap.Add(inspSocket);
            }

            var capturedSelected = selectedNode;
            bigIconWrap.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                evt.StopPropagation();
                float now = Time.unscaledTime;
                bool same = string.Equals(_lastSkillNodeClickedId, capturedSelected.SkillId, StringComparison.OrdinalIgnoreCase);
                bool isDoubleClick = evt.clickCount >= 2 || (same && (now - _lastSkillNodeClickTime) <= 0.45f);
                if (isDoubleClick)
                {
                    _lastSkillNodeClickedId = string.Empty;
                    _lastSkillNodeClickTime = 0f;
                    OnSkillNodeDoubleClicked(capturedSelected);
                }
                else
                {
                    _lastSkillNodeClickedId = capturedSelected.SkillId;
                    _lastSkillNodeClickTime = now;
                }
            });

            var textCol = new VisualElement();
            textCol.style.flexGrow = 1;
            textCol.style.flexShrink = 1;
            textCol.style.flexBasis = 230;
            textCol.style.minWidth = 200;
            textCol.style.flexDirection = FlexDirection.Column;
            textCol.style.justifyContent = Justify.Center;
            textCol.style.alignSelf = Align.Stretch;
            textCol.style.marginLeft = 4;

            var nameRow = new VisualElement();
            nameRow.style.flexDirection = FlexDirection.Row;
            nameRow.style.alignItems = Align.Center;
            nameRow.style.flexWrap = Wrap.Wrap;
            nameRow.style.marginBottom = 3;

            var tName = new Label(SkillTreeSystem.GetLocalizedSkillTitle(selectedNode, UiLang))
            {
                name = "skill_inspector_title",
                userData = PreLocalizedText.Marker
            };
            tName.AddToClassList("pd-st-insp-title");
            tName.style.fontSize = 18f;
            tName.style.whiteSpace = WhiteSpace.Normal;
            tName.style.flexShrink = 1;
            tName.style.minWidth = 0;
            tName.style.marginBottom = 2;

            string kindLabel = selectedNode.IsCapstone
                ? "SUPREMA"
                : (selectedNode.Kind == SkillKind.Passive ? "PASSIVA" : "ATIVA");
            var kindPill = new Label(kindLabel);
            kindPill.style.fontSize = 10.5f;
            kindPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            kindPill.style.letterSpacing = 1.0f;
            kindPill.style.color = selectedNode.IsCapstone ? CosmicTheme.Gold : CosmicTheme.Cyan;
            kindPill.style.backgroundColor = selectedNode.IsCapstone
                ? new Color(0.16f, 0.12f, 0.03f, 0.94f)
                : new Color(0.030f, 0.030f, 0.030f, 0.94f);
            kindPill.style.paddingLeft = kindPill.style.paddingRight = 8;
            kindPill.style.paddingTop = kindPill.style.paddingBottom = 2;
            SetBorderWidth(kindPill.style, 1.3f);
            SetBorderColor(kindPill.style, selectedNode.IsCapstone ? CosmicTheme.Gold : CosmicTheme.Cyan);
            SetBorderRadius(kindPill.style, 999f);
            kindPill.style.marginRight = 8;
            kindPill.style.marginBottom = 2;
            kindPill.style.flexShrink = 0;

            var rankBadge = new Label($"Nível {curRank}/{selectedNode.MaxRank}");
            rankBadge.style.fontSize = 12f;
            rankBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            Color rankCol = isMaxed ? CosmicTheme.Gold : new Color(0.45f, 0.98f, 0.78f, 1f);
            rankBadge.style.color = rankCol;
            rankBadge.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.92f);
            rankBadge.style.paddingLeft = rankBadge.style.paddingRight = 8;
            rankBadge.style.paddingTop = rankBadge.style.paddingBottom = 2;
            SetBorderWidth(rankBadge.style, 1.2f);
            SetBorderColor(rankBadge.style, new Color(rankCol.r, rankCol.g, rankCol.b, 0.58f));
            SetBorderRadius(rankBadge.style, 999f);
            rankBadge.style.marginBottom = 2;
            rankBadge.style.flexShrink = 0;

            nameRow.Add(tName);
            if (SkillTreeSystem.TryGetSkillFamilyChip(
                    LocalizationCatalog.IsPortuguese(UiLang) ? selectedNode.TitlePt : selectedNode.TitleEn,
                    UiLang, out string speciesChip))
            {
                var speciesPill = new Label(speciesChip) { name = "skill_inspector_species_chip", userData = PreLocalizedText.Marker };
                speciesPill.style.fontSize = 10.5f;
                speciesPill.style.unityFontStyleAndWeight = FontStyle.Bold;
                speciesPill.style.color = CosmicTheme.Gold;
                speciesPill.style.backgroundColor = new Color(0.10f, 0.08f, 0.03f, 0.95f);
                speciesPill.style.paddingLeft = speciesPill.style.paddingRight = 8;
                speciesPill.style.paddingTop = speciesPill.style.paddingBottom = 2;
                speciesPill.style.marginRight = 8;
                speciesPill.style.marginBottom = 2;
                speciesPill.style.flexShrink = 0;
                SetBorderWidth(speciesPill.style, 1.3f);
                SetBorderColor(speciesPill.style, CosmicTheme.Gold);
                SetBorderRadius(speciesPill.style, 999f);
                nameRow.Add(speciesPill);
            }
            nameRow.Add(kindPill);
            nameRow.Add(rankBadge);

            if (ClonePathCatalog.TryGetSkill(selectedNode.SkillId, out var cloneSpec))
            {
                var pathDef = ClonePathCatalog.GetPath(cloneSpec.PathId);
                string exText = SkillPlayerTooltipText.CloneExclusiveTag(cloneSpec.SkillId,
                    LocalizationCatalog.IsPortuguese(UiLang) ? cloneSpec.ExclusiveTagPt : cloneSpec.ExclusiveTagEn,
                    LocalizationCatalog.IsPortuguese(UiLang), UiLang);
                var exChip = new Label($"✦ {exText}") { name = "skill_inspector_clone_exclusive_chip", userData = PreLocalizedText.Marker };
                exChip.AddToClassList("pd-st-insp-exclusive-chip");
                Color exCol = CosmicTheme.Cyan;
                if (pathDef != null && ColorUtility.TryParseHtmlString(pathDef.AccentHex, out Color parsedEx))
                    exCol = parsedEx;
                exChip.style.color = exCol;
                SetBorderColor(exChip.style, new Color(exCol.r, exCol.g, exCol.b, 0.72f));
                nameRow.Add(exChip);
            }

            var tDesc = new Label(SkillTreeSystem.GetLocalizedSkillDescription(selectedNode, UiLang))
            {
                name = "skill_inspector_desc",
                userData = PreLocalizedText.Marker
            };
            tDesc.AddToClassList("pd-st-insp-desc");
            tDesc.style.fontSize = 12.5f;
            tDesc.style.marginBottom = 4;
            tDesc.style.whiteSpace = WhiteSpace.Normal;
            tDesc.style.flexShrink = 1;
            tDesc.style.minWidth = 0;

            // Faixa inferior de métricas destacadas (Poder, MP, Recarga, Custo em JP)
            var metricsRow = new VisualElement();
            metricsRow.style.flexDirection = FlexDirection.Row;
            metricsRow.style.flexWrap = Wrap.Wrap;
            metricsRow.style.alignItems = Align.Center;

            VisualElement MakeMetricChip(string text, Color fg, Color bg, Color border)
            {
                var lbl = new Label(text);
                lbl.style.fontSize = 12f;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.color = fg;
                lbl.style.backgroundColor = bg;
                lbl.style.paddingLeft = lbl.style.paddingRight = 8;
                lbl.style.paddingTop = lbl.style.paddingBottom = 2;
                lbl.style.marginRight = 6;
                lbl.style.marginBottom = 3;
                lbl.style.whiteSpace = WhiteSpace.Normal;
                lbl.style.flexShrink = 1;
                lbl.style.minWidth = 0;
                SetBorderWidth(lbl.style, 1.2f);
                SetBorderColor(lbl.style, border);
                SetBorderRadius(lbl.style, 6f);
                return lbl;
            }

            // Dano base (mesma fórmula do combate no mundo) + tipo de dano, na cor do tipo.
            {
                var dmgType = selectedNode.DamageType;
                Color dmgCol = PDDesignSystem.DamageTypeColor(dmgType);
                string typeLabel = selectedNode.Kind == SkillKind.Passive
                    ? LocalizationCatalog.Get("skills.dmgtype.passive", UiLang)
                    : LocalizationCatalog.Get(SkillDamageTypeRules.LocalizationKey(dmgType), UiLang);
                string dmgText = typeLabel;
                if (dmgType.DealsDamage() && selectedNode.Kind != SkillKind.Passive)
                {
                    string curDmgTxt = SkillDamageTypeRules.PreviewBaseDamage(_unit, selectedNode.SkillId, selectedNode.Element, Mathf.Max(1, curRank)).ToString("N0", PtBr);
                    if (isMaxed)
                        dmgText = LocalizationCatalog.Format("skills.dmg.chip", UiLang, curDmgTxt, typeLabel);
                    else
                    {
                        string nextDmgTxt = SkillDamageTypeRules.PreviewBaseDamage(_unit, selectedNode.SkillId, selectedNode.Element, nextRank).ToString("N0", PtBr);
                        dmgText = LocalizationCatalog.Format("skills.dmg.chip_next", UiLang, curDmgTxt, typeLabel, nextRank, nextDmgTxt);
                    }
                }
                var dmgChip = MakeMetricChip("■ " + dmgText, dmgCol, PDDesignSystem.DamageTypeFill(dmgType), PDDesignSystem.DamageTypeBorder(dmgType));
                dmgChip.name = "skill_inspector_damage_chip";
                dmgChip.userData = PreLocalizedText.Marker;
                metricsRow.Add(dmgChip);
            }

            bool isAscendedNow = isMaxed && IsSkillNodeTranscended(_unit, selectedNode);
            var legProfile = isMaxed ? SkillLegendaryAscensionCatalog.GetProfile(selectedNode.SkillId) : null;
            float effPowerMult = isAscendedNow ? curMult * SkillAscensionConstants.LegendaryPowerMultiplier : curMult;
            var ascSession = ResolveSession();
            int availSob = ascSession != null && ascSession.Inventory != null ? ascSession.Inventory.Gold : 0;
            int ascAvailJp = isMaxed ? SkillTreeSystem.GetAscensionAvailableJp(_unit, selectedNode) : availableJp;
            bool ascJpOk = ascAvailJp >= SkillAscensionConstants.RequiredJp;
            bool ascSobOk = availSob >= SkillAscensionConstants.RequiredSovereigns;
            string ascReason = "";
            bool canAscend = isMaxed && !isAscendedNow && SkillTreeSystem.CanAscendSkill(
                _unit, ascSession != null ? ascSession.Inventory : null, selectedNode.SkillId, UiLang, out ascReason);

            string powerText = isAscendedNow
                ? $"Poder Lendário: x{effPowerMult.ToString("F2", PtBr)}"
                : (isMaxed
                    ? $"Poder no ápice: x{curMult.ToString("F2", PtBr)}"
                    : $"Próximo nível ({nextRank}): poder x{nextMult.ToString("F2", PtBr)}");
            metricsRow.Add(MakeMetricChip(
                powerText,
                isAscendedNow ? CosmicTheme.Gold : new Color(0.45f, 0.98f, 0.78f, 1f),
                isAscendedNow ? new Color(0.16f, 0.11f, 0.02f, 0.95f) : new Color(0.109f, 0.109f, 0.109f, 0.92f),
                isAscendedNow ? new Color(1f, 0.84f, 0.34f, 0.82f) : new Color(0.28f, 0.85f, 0.66f, 0.56f)));

            if (selectedNode.Kind == SkillKind.Passive)
            {
                metricsRow.Add(MakeMetricChip(
                    "Passiva permanente",
                    CosmicTheme.Cyan,
                    new Color(0.094f, 0.094f, 0.094f, 0.92f),
                    new Color(0.26f, 0.76f, 0.96f, 0.56f)));
            }
            else
            {
                int baseMp = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, selectedNode.MpCost);
                float baseCd = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, selectedNode.CooldownSeconds);
                int displayMp = isAscendedNow ? SkillTreeSystem.GetEffectiveMpCost(_unit, selectedNode.SkillId, baseMp) : baseMp;
                float displayCd = isAscendedNow ? SkillTreeSystem.GetEffectiveCooldown(_unit, selectedNode.SkillId, baseCd) : baseCd;
                string cdStr = (displayCd - (int)displayCd) < 0.05f ? $"{(int)displayCd}s" : $"{displayCd:0.#}s";
                metricsRow.Add(MakeMetricChip(
                    $"Custo: {displayMp} MP · Recarga: {cdStr}",
                    CosmicTheme.Cyan,
                    new Color(0.094f, 0.094f, 0.094f, 0.92f),
                    new Color(0.26f, 0.76f, 0.96f, 0.56f)));
            }

            if (!isMaxed)
            {
                metricsRow.Add(MakeMetricChip(
                    $"Evoluir custa {selectedNode.JpCostPerRank} JP",
                    CosmicTheme.Gold,
                    new Color(0.14f, 0.10f, 0.03f, 0.92f),
                    new Color(0.95f, 0.78f, 0.28f, 0.62f)));
            }

            textCol.Add(nameRow);
            textCol.Add(tDesc);
            textCol.Add(metricsRow);

            leftCol.Add(bigIconWrap);
            leftCol.Add(textCol);

            // --- Coluna 2 (Centro): Cofre de JP + Requisitos OU Campo de Ascensão Lendária (quando nível máximo!) ---
            var centerCol = new VisualElement();
            centerCol.AddToClassList("pd-st-insp-divider-col");
            centerCol.name = "skill_inspector_col_center";
            centerCol.style.flexGrow = 1f;
            centerCol.style.flexShrink = 1;
            centerCol.style.flexBasis = 240;
            centerCol.style.minWidth = 210;
            centerCol.style.maxWidth = 440;
            centerCol.style.marginTop = 2;
            centerCol.style.marginBottom = 2;
            centerCol.style.flexDirection = FlexDirection.Column;
            centerCol.style.justifyContent = Justify.Center;

            if (isMaxed && legProfile != null)
            {
                var ascPanel = new VisualElement { name = "skill_ascension_panel" };
                ascPanel.style.flexDirection = FlexDirection.Column;
                ascPanel.style.paddingLeft = ascPanel.style.paddingRight = 10;
                ascPanel.style.paddingTop = ascPanel.style.paddingBottom = 7;
                ascPanel.style.backgroundColor = isAscendedNow
                    ? new Color(0.16f, 0.11f, 0.02f, 0.96f)
                    : new Color(0.030f, 0.030f, 0.030f, 0.96f);
                SetBorderWidth(ascPanel.style, 1.5f);
                SetBorderColor(ascPanel.style, isAscendedNow
                    ? new Color(1f, 0.84f, 0.34f, 0.95f)
                    : (canAscend ? new Color(1f, 0.82f, 0.32f, 0.85f) : new Color(0.46f, 0.62f, 0.86f, 0.56f)));
                SetBorderRadius(ascPanel.style, 8f);

                var ascHeaderRow = new VisualElement();
                ascHeaderRow.style.flexDirection = FlexDirection.Row;
                ascHeaderRow.style.alignItems = Align.Center;
                ascHeaderRow.style.marginBottom = 4;

                var crownTex = Resources.Load<Texture2D>(SkillAscensionConstants.CrownIconResourcePath);
                if (crownTex != null)
                {
                    var crownImg = new VisualElement { name = "skill_ascension_crown_icon", pickingMode = PickingMode.Ignore };
                    crownImg.style.width = 28;
                    crownImg.style.height = 28;
                    crownImg.style.marginRight = 8;
                    crownImg.style.flexShrink = 0;
                    crownImg.style.backgroundImage = new StyleBackground(crownTex);
                    crownImg.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    ascHeaderRow.Add(crownImg);
                }

                var ascHeaderText = new VisualElement();
                ascHeaderText.style.flexDirection = FlexDirection.Column;
                ascHeaderText.style.flexShrink = 1;
                ascHeaderText.style.minWidth = 0;

                var ascTitleLbl = new Label(isAscendedNow ? "LENDÁRIA · ASCENDIDA" : "ASCENSÃO · MODO LENDÁRIO")
                {
                    name = "skill_ascension_title"
                };
                ascTitleLbl.style.fontSize = 11.5f;
                ascTitleLbl.style.letterSpacing = 1.0f;
                ascTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                ascTitleLbl.style.color = CosmicTheme.Gold;
                ascHeaderText.Add(ascTitleLbl);

                var ascSubLbl = new Label(legProfile.LegendaryTitlePt);
                ascSubLbl.style.fontSize = 11.5f;
                ascSubLbl.style.whiteSpace = WhiteSpace.Normal;
                ascSubLbl.style.color = new Color(0.92f, 0.96f, 1f);
                ascHeaderText.Add(ascSubLbl);

                ascHeaderRow.Add(ascHeaderText);
                ascPanel.Add(ascHeaderRow);

                if (isAscendedNow)
                {
                    var effLbl = new Label(legProfile.EffectSummaryPt);
                    effLbl.style.fontSize = 11f;
                    effLbl.style.whiteSpace = WhiteSpace.Normal;
                    effLbl.style.color = new Color(1f, 0.92f, 0.68f);
                    effLbl.style.marginBottom = 3;
                    ascPanel.Add(effLbl);

                    var bonusPill = new Label("+65% Dano · -18% Recarga · -15% MP · Efeito Lendário Ativo");
                    bonusPill.style.fontSize = 10.5f;
                    bonusPill.style.unityFontStyleAndWeight = FontStyle.Bold;
                    bonusPill.style.whiteSpace = WhiteSpace.Normal;
                    bonusPill.style.color = new Color(0.45f, 0.98f, 0.78f);
                    ascPanel.Add(bonusPill);
                }
                else
                {
                    var costRow = new VisualElement();
                    costRow.style.flexDirection = FlexDirection.Row;
                    costRow.style.flexWrap = Wrap.Wrap;
                    costRow.style.marginBottom = 3;

                    var jpPill = MakeMetricChip(
                        $"JP: {ascAvailJp.ToString("N0", PtBr)} / {SkillAscensionConstants.RequiredJp.ToString("N0", PtBr)}",
                        ascJpOk ? new Color(0.48f, 0.98f, 0.78f) : new Color(1f, 0.56f, 0.56f),
                        ascJpOk ? new Color(0.115f, 0.115f, 0.115f, 0.92f) : new Color(0.18f, 0.05f, 0.07f, 0.92f),
                        ascJpOk ? new Color(0.28f, 0.85f, 0.62f, 0.62f) : new Color(0.95f, 0.40f, 0.42f, 0.68f));
                    jpPill.name = "skill_ascension_jp_req";
                    costRow.Add(jpPill);

                    var sobPill = MakeMetricChip(
                        $"SOB: {availSob.ToString("N0", PtBr)} / {SkillAscensionConstants.RequiredSovereigns.ToString("N0", PtBr)}",
                        ascSobOk ? new Color(0.48f, 0.98f, 0.78f) : new Color(1f, 0.56f, 0.56f),
                        ascSobOk ? new Color(0.115f, 0.115f, 0.115f, 0.92f) : new Color(0.18f, 0.05f, 0.07f, 0.92f),
                        ascSobOk ? new Color(0.28f, 0.85f, 0.62f, 0.62f) : new Color(0.95f, 0.40f, 0.42f, 0.68f));
                    sobPill.name = "skill_ascension_sob_req";
                    costRow.Add(sobPill);

                    ascPanel.Add(costRow);

                    var legDesc = new Label($"{legProfile.RealityEffectTagPt} · +65% Dano · -18% Recarga · -15% MP");
                    legDesc.style.fontSize = 10.5f;
                    legDesc.style.whiteSpace = WhiteSpace.Normal;
                    legDesc.style.color = new Color(0.76f, 0.88f, 1f);
                    ascPanel.Add(legDesc);
                }

                centerCol.Add(ascPanel);
            }
            else
            {
                var jpBalanceBox = new VisualElement { name = "skill_inspector_jp_box" };
                jpBalanceBox.AddToClassList("pd-st-insp-jp-card");
                jpBalanceBox.style.paddingTop = jpBalanceBox.style.paddingBottom = 4;
                jpBalanceBox.style.marginBottom = 5;
                jpBalanceBox.style.backgroundColor = hasEnoughJp
                    ? new Color(0.030f, 0.030f, 0.030f, 0.95f)
                    : new Color(0.16f, 0.05f, 0.08f, 0.95f);
                SetBorderColor(jpBalanceBox.style, hasEnoughJp
                    ? new Color(0.96f, 0.80f, 0.30f, 0.66f)
                    : new Color(0.96f, 0.42f, 0.44f, 0.74f));

                jpBalanceBox.style.flexWrap = Wrap.Wrap;
                var jpLeft = new VisualElement();
                jpLeft.style.flexDirection = FlexDirection.Column;
                jpLeft.style.flexShrink = 0;
                jpLeft.style.marginRight = 10;

                var jpHeader = new Label("SALDO DISPONÍVEL (JP)");
                jpHeader.style.fontSize = 10f;
                jpHeader.style.whiteSpace = WhiteSpace.Normal;
                jpHeader.style.letterSpacing = 1.1f;
                jpHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
                jpHeader.style.color = CosmicTheme.TextMuted;
                jpHeader.style.marginBottom = 1;

                var jpValue = new Label($"{availableJp.ToString("N0", PtBr)} JP") { name = "skill_inspector_jp_value" };
                jpValue.style.fontSize = 17f;
                jpValue.style.unityFontStyleAndWeight = FontStyle.Bold;
                jpValue.style.color = hasEnoughJp ? CosmicTheme.Gold : new Color(0.98f, 0.50f, 0.50f, 1f);

                jpLeft.Add(jpHeader);
                jpLeft.Add(jpValue);

                string jpStatusText = hasEnoughJp
                    ? $"✓ Restam {(availableJp - selectedNode.JpCostPerRank).ToString("N0", PtBr)} JP"
                    : $"Faltam {(selectedNode.JpCostPerRank - availableJp).ToString("N0", PtBr)} JP";
                var jpStatus = new Label(jpStatusText) { name = "skill_inspector_jp_status" };
                jpStatus.style.fontSize = 12f;
                jpStatus.style.unityFontStyleAndWeight = FontStyle.Bold;
                jpStatus.style.unityTextAlign = TextAnchor.MiddleRight;
                jpStatus.style.whiteSpace = WhiteSpace.Normal;
                jpStatus.style.flexShrink = 1;
                jpStatus.style.flexGrow = 1;
                jpStatus.style.minWidth = 0;
                jpStatus.style.color = hasEnoughJp ? new Color(0.45f, 0.98f, 0.78f, 1f) : new Color(0.98f, 0.52f, 0.52f, 1f);

                jpBalanceBox.Add(jpLeft);
                jpBalanceBox.Add(jpStatus);
                centerCol.Add(jpBalanceBox);

                // Requisitos de evolução estruturados em cápsulas legíveis
                var reqContainer = new VisualElement();
                reqContainer.style.flexDirection = FlexDirection.Column;
                reqContainer.style.flexGrow = 1;
                reqContainer.style.flexShrink = 1;
                reqContainer.style.minHeight = 0;
                reqContainer.style.justifyContent = Justify.Center;

                var reqHeader = new Label("REQUISITOS DE EVOLUÇÃO");
                reqHeader.style.fontSize = 10.5f;
                reqHeader.style.whiteSpace = WhiteSpace.Normal;
                reqHeader.style.letterSpacing = 1.2f;
                reqHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
                reqHeader.style.color = CosmicTheme.Cyan;
                reqHeader.style.marginBottom = 3;
                reqContainer.Add(reqHeader);

                var reqList = new ScrollView(ScrollViewMode.Vertical) { name = "skill_inspector_req_scroll" };
                reqList.AddToClassList("pd-st-insp-req-scroll");
                reqList.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                reqList.verticalScrollerVisibility = ScrollerVisibility.Auto;
                reqList.style.flexGrow = 0;
                reqList.style.flexShrink = 1;
                reqList.style.maxHeight = 148f;
                reqContainer.Add(reqList);

                int heroLv = _unit != null ? _unit.Level : 1;
                bool lvOk = heroLv >= selectedNode.RequiredLevel;
                var lvRow = new VisualElement();
                lvRow.AddToClassList("pd-st-insp-req-pill");
                SetBorderColor(lvRow.style, lvOk ? new Color(0.28f, 0.85f, 0.62f, 0.44f) : new Color(0.96f, 0.44f, 0.44f, 0.46f));
                var lvLbl = new Label($"{(lvOk ? "✓" : "✗")} Nível mínimo do herói: {selectedNode.RequiredLevel} (atual: {heroLv})");
                lvLbl.style.fontSize = 12f;
                lvLbl.style.whiteSpace = WhiteSpace.Normal;
                lvLbl.style.flexShrink = 1;
                lvLbl.style.minWidth = 0;
                lvLbl.style.color = lvOk ? new Color(0.48f, 0.98f, 0.78f, 1f) : new Color(0.98f, 0.54f, 0.54f, 1f);
                lvRow.Add(lvLbl);
                reqList.Add(lvRow);

                if (selectedNode.PrerequisiteSkillIds != null && selectedNode.PrerequisiteSkillIds.Count > 0)
                {
                    int reqPreRank = Mathf.Max(1, selectedNode.RequiredPrerequisiteRank);
                    for (int i = 0; i < selectedNode.PrerequisiteSkillIds.Count; i++)
                    {
                        string preId = selectedNode.PrerequisiteSkillIds[i];
                        var preNode = SkillTreeSystem.GetNode(preId);
                        string preTitle = preNode != null ? SkillTreeSystem.GetLocalizedSkillTitle(preNode, UiLang) : preId;
                        int preCur = SkillTreeSystem.GetRank(_unit, preId);
                        bool preOk = preCur >= reqPreRank;

                        var preBox = new VisualElement();
                        preBox.AddToClassList("pd-st-insp-req-pill");
                        SetBorderColor(preBox.style, preOk ? new Color(0.28f, 0.85f, 0.62f, 0.44f) : new Color(0.96f, 0.76f, 0.34f, 0.50f));

                        var preRow = new Label($"{(preOk ? "✓" : "▸")} Requer: {preTitle} (Nv. {preCur}/{reqPreRank})");
                        preRow.style.fontSize = 12f;
                        preRow.style.whiteSpace = WhiteSpace.Normal;
                        preRow.style.flexShrink = 1;
                        preRow.style.minWidth = 0;
                        preRow.style.color = preOk ? new Color(0.48f, 0.98f, 0.78f, 1f) : new Color(0.98f, 0.80f, 0.40f, 1f);
                        preBox.Add(preRow);

                        if (!preOk && visibleNodes.Exists(n => n.SkillId == preId))
                        {
                            string jumpId = preId;
                            preBox.tooltip = "Clique para ir até a habilidade anterior";
                            preBox.RegisterCallback<ClickEvent>(_ =>
                            {
                                _selectedSkillId = jumpId;
                                RefreshActiveTabContent();
                            });
                        }
                        reqList.Add(preBox);
                    }
                }
                else
                {
                    var rootBox = new VisualElement();
                    rootBox.AddToClassList("pd-st-insp-req-pill");
                    SetBorderColor(rootBox.style, new Color(0.28f, 0.85f, 0.62f, 0.44f));
                    var rootLbl = new Label("✓ Habilidade inicial do ramo (sem pré-requisito)");
                    rootLbl.style.fontSize = 12f;
                    rootLbl.style.whiteSpace = WhiteSpace.Normal;
                    rootLbl.style.flexShrink = 1;
                    rootLbl.style.minWidth = 0;
                    rootLbl.style.color = new Color(0.48f, 0.98f, 0.78f, 1f);
                    rootBox.Add(rootLbl);
                    reqList.Add(rootBox);
                }

                centerCol.Add(reqContainer);
            }

            ScrollView reqListResponsive = centerCol.Q<ScrollView>("skill_inspector_req_scroll");

            // --- Coluna 3 (Direita): Ação Principal (Evoluir OU Ascender ao Modo Lendário!) ---
            var rightCol = new VisualElement();
            rightCol.AddToClassList("pd-st-insp-divider-col");
            rightCol.name = "skill_inspector_col_right";
            rightCol.style.flexGrow = 0.8f;
            rightCol.style.flexShrink = 1;
            rightCol.style.flexBasis = 210;
            rightCol.style.minWidth = 190;
            rightCol.style.maxWidth = 320;
            rightCol.style.marginTop = 2;
            rightCol.style.marginBottom = 2;
            rightCol.style.flexDirection = FlexDirection.Column;
            rightCol.style.justifyContent = Justify.Center;
            rightCol.style.alignItems = Align.Stretch;

            string progressHeaderText = isAscendedNow
                ? "Ascensão Concluída"
                : (isMaxed
                    ? "Domínio Máximo Atingido"
                    : $"Nível {curRank} → Nível {nextRank} (máx. {selectedNode.MaxRank})");
            var progressLbl = new Label(progressHeaderText);
            progressLbl.style.fontSize = 13f;
            progressLbl.style.whiteSpace = WhiteSpace.Normal;
            progressLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            progressLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            progressLbl.style.color = isMaxed ? CosmicTheme.Gold : CosmicTheme.TextTitle;
            progressLbl.style.marginBottom = 4;

            Button actionBtn;
            string hintText;
            if (isMaxed)
            {
                string ascBtnText = isAscendedNow
                    ? "MODO LENDÁRIO ATIVO"
                    : "ASCENDER";
                var capturedAscNode = selectedNode;
                actionBtn = new Button(() =>
                {
                    if (isAscendedNow) return;
                    if (!canAscend)
                    {
                        _feedback?.ShowToast(ascReason, CombatFeedbackStyle.NormalDamage, 2.0f);
                        return;
                    }
                    ShowSkillAscensionConfirmModal(capturedAscNode);
                }) { name = "skill_tree_ascend_btn", text = ascBtnText };
                actionBtn.style.whiteSpace = WhiteSpace.Normal;
                actionBtn.style.minHeight = 40;
                actionBtn.style.paddingTop = actionBtn.style.paddingBottom = 5;
                actionBtn.style.fontSize = 14f;
                actionBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                actionBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
                SetBorderWidth(actionBtn.style, 1.8f);
                SetBorderRadius(actionBtn.style, 8f);

                if (isAscendedNow)
                {
                    actionBtn.style.backgroundColor = new Color(0.24f, 0.16f, 0.03f, 0.96f);
                    actionBtn.style.color = CosmicTheme.Gold;
                    SetBorderColor(actionBtn.style, new Color(1f, 0.86f, 0.36f, 0.95f));
                    hintText = "Borda dourada e Modo Lendário ativos";
                }
                else if (canAscend)
                {
                    actionBtn.style.backgroundColor = new Color(0.95f, 0.72f, 0.18f, 0.96f);
                    actionBtn.style.color = new Color(0.08f, 0.05f, 0.01f);
                    SetBorderColor(actionBtn.style, new Color(1f, 0.92f, 0.56f, 1f));
                    hintText = "Desbloqueia o Modo Lendário e a borda dourada";
                }
                else
                {
                    actionBtn.style.backgroundColor = new Color(0.055f, 0.055f, 0.055f, 0.95f);
                    actionBtn.style.color = new Color(0.88f, 0.76f, 0.44f);
                    SetBorderColor(actionBtn.style, new Color(0.76f, 0.58f, 0.24f, 0.65f));
                    actionBtn.tooltip = ascReason;
                    hintText = ascReason;
                }
            }
            else
            {
                string btnText = canUpgrade
                    ? (curRank == 0 ? $"APRENDER ({selectedNode.JpCostPerRank} JP)" : $"EVOLUIR ({selectedNode.JpCostPerRank} JP)")
                    : "BLOQUEADA";
                actionBtn = new Button(() => TryUpgradeSkillFromTree(selectedNode)) { name = "skill_tree_upgrade_btn", text = btnText };
                actionBtn.style.whiteSpace = WhiteSpace.Normal;
                actionBtn.style.minHeight = 36;
                actionBtn.style.paddingTop = actionBtn.style.paddingBottom = 4;
                actionBtn.style.fontSize = 14f;
                actionBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
                actionBtn.style.color = canUpgrade ? Color.black : CosmicTheme.TextMuted;
                actionBtn.style.textShadow = canUpgrade
                    ? new TextShadow { offset = Vector2.zero, blurRadius = 0f, color = Color.clear }
                    : default;

                if (canUpgrade)
                {
                    var evolveBtnTex = Resources.Load<Texture2D>(SkillTreeEvolveBtnCyanResource);
                    if (evolveBtnTex != null)
                        actionBtn.style.backgroundImage = new StyleBackground(evolveBtnTex);
                    else
                        CosmicSkin.Attach(actionBtn, CosmicSurface.Energy, CosmicTheme.Cyan).Chamfer = CosmicTheme.ChamferButton;
                }
                else
                {
                    actionBtn.AddToClassList("pd-st-btn-locked");
                }
                if (!canUpgrade && !string.IsNullOrEmpty(reason))
                    actionBtn.tooltip = reason;

                hintText = canUpgrade
                    ? "Dica: duplo clique no ícone evolui direto"
                    : (!string.IsNullOrEmpty(reason) ? reason : "Cumpra os requisitos de evolução");
            }

            var hintLbl = new Label(hintText);
            hintLbl.style.fontSize = 11f;
            hintLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            hintLbl.style.whiteSpace = WhiteSpace.Normal;
            hintLbl.style.marginTop = 3;
            hintLbl.style.color = (!canUpgrade && !isMaxed) || (isMaxed && !isAscendedNow && !canAscend)
                ? new Color(0.98f, 0.72f, 0.50f, 0.96f)
                : CosmicTheme.TextMuted;

            rightCol.Add(progressLbl);
            rightCol.Add(actionBtn);
            rightCol.Add(hintLbl);

            inspector.Add(leftCol);
            inspector.Add(centerCol);
            inspector.Add(rightCol);

            // Moldura Ornada AAA do Console por cima das bordas externas (100% click-through)
            var inspFrame = new VisualElement { name = "skill_tree_inspector_frame_art", pickingMode = PickingMode.Ignore };
            inspFrame.AddToClassList("pd-st-inspector-frame");
            var inspFrameTex = Resources.Load<Texture2D>(SkillTreeInspectorFrameResource);
            if (inspFrameTex != null)
            {
                // 9-slice: cantoneiras/gemas mantêm a proporção e só o miolo estica (antes a arte inteira era esticada
                // em 100%x100% e a moldura engolia o conteúdo). Fatias em px da textura 1440x448.
                inspFrame.style.backgroundImage = new StyleBackground(inspFrameTex);
                inspFrame.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                inspFrame.style.unitySliceLeft = InspectorFrameSliceX;
                inspFrame.style.unitySliceRight = InspectorFrameSliceX;
                inspFrame.style.unitySliceTop = InspectorFrameSliceY;
                inspFrame.style.unitySliceBottom = InspectorFrameSliceY;
                inspFrame.style.unitySliceScale = InspectorFrameSliceScaleMax;
            }
            inspector.Add(inspFrame);

            // Responsividade: o padding acompanha a espessura REAL da moldura (que escala com a largura) e as colunas
            // quebram de linha quando falta espaço. Recalcula só quando a largura muda (sem laço de layout).
            float lastInspW = -1f;
            inspector.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float w = inspector.layout.width;
                if (float.IsNaN(w) || w < 40f) return;
                if (Mathf.Abs(w - lastInspW) > 0.5f)
                {
                    lastInspW = w;
                    ApplyInspectorResponsiveMetrics(inspector, inspFrame, inspBg, bigIconWrap, reqListResponsive, inspFrameTex != null, w);
                }
                UpdateInspectorColumnDividers(leftCol, centerCol, rightCol);
            });

            return inspector;
        }

        // Geometria da textura frame_skill_inspector_console (1440x448): faixa superior/inferior ~78px até a borda interna,
        // laterais ~60px, cantoneira com gema ~100px. Margem transparente externa ~6-20px.
        private const int InspectorFrameSliceX = 100;
        private const int InspectorFrameSliceY = 100;
        private const float InspectorFrameSliceScaleMax = 0.30f;
        private const float InspectorFrameSliceScaleMin = 0.24f;

        private static void ApplyInspectorResponsiveMetrics(
            VisualElement inspector, VisualElement frame, VisualElement bg, VisualElement iconWrap, ScrollView reqList, bool hasFrameArt, float width)
        {
            // Escala da moldura: 0.24 em janelas estreitas até 0.30 em telas largas.
            float scale = Mathf.Clamp(width / 4000f, InspectorFrameSliceScaleMin, InspectorFrameSliceScaleMax);
            if (hasFrameArt)
                frame.style.unitySliceScale = scale;

            // Espessura interna da moldura em px na tela + folga para o conteúdo nunca encostar nas bordas/gemas.
            float padX = hasFrameArt ? Mathf.Ceil(60f * scale) + 12f : 16f;
            float padY = hasFrameArt ? Mathf.Ceil(78f * scale) + 6f : 10f;
            inspector.style.paddingLeft = padX;
            inspector.style.paddingRight = padX;
            inspector.style.paddingTop = padY;
            inspector.style.paddingBottom = padY;

            // Fundo escuro encaixa exatamente na abertura interna da moldura.
            float bgX = hasFrameArt ? Mathf.Ceil(60f * scale) : 0f;
            float bgY = hasFrameArt ? Mathf.Ceil(78f * scale) : 0f;
            bg.style.left = bgX;
            bg.style.right = bgX;
            bg.style.top = bgY;
            bg.style.bottom = bgY;

            // Ícone um pouco menor em telas estreitas para sobrar espaço ao texto.
            float icon = width < 900f ? 72f : 88f;
            iconWrap.style.width = icon;
            iconWrap.style.height = icon;

            if (reqList != null)
                reqList.style.maxHeight = width < 1300f ? 116f : 148f;
        }

        /// <summary>Divisor lateral só nas colunas que NÃO abrem uma linha (quando quebram de linha o divisor some).</summary>
        private static void UpdateInspectorColumnDividers(params VisualElement[] cols)
        {
            float firstX = float.MaxValue;
            for (int i = 0; i < cols.Length; i++)
                firstX = Mathf.Min(firstX, cols[i].layout.x);
            for (int i = 1; i < cols.Length; i++)
            {
                var c = cols[i];
                bool startsRow = c.layout.x <= firstX + 2f;
                c.style.borderLeftWidth = startsRow ? 0f : 1f;
                c.style.paddingLeft = startsRow ? 4f : 20f;
                c.style.paddingRight = startsRow ? 4f : 18f;
            }
        }

        private static string FormatShortSkillTreeLabel(string title)
        {
            if (string.IsNullOrEmpty(title)) return "";
            string s = SkillTreeSystem.StripTitlePrefixTags(title)
                .Replace("[★ T1] ", "T1 · ")
                .Replace("[★★ T2] ", "T2 · ")
                .Replace("[★★★ T3] ", "T3 · ")
                .Replace(" (24h)", "")
                .Replace(" (48h)", "")
                .Replace(" (78h)", "");
            return s.Length > 26 ? s.Substring(0, 25) + "…" : s;
        }

        private string BuildSkillNodeHoverTooltip(SkillTreeNodeDefinition node, int curRank, SkillNodeUnlockState state)
        {
            string status = state == SkillNodeUnlockState.Maxed ? "Nível máximo"
                : (state == SkillNodeUnlockState.Learned ? $"Nível {curRank}/{node.MaxRank}"
                : (state == SkillNodeUnlockState.Available ? "Pronta para evoluir (confirmação)"
                : (state == SkillNodeUnlockState.NeedJp ? $"Precisa de {node.JpCostPerRank} JP"
                : "Bloqueada — veja os requisitos abaixo")));
            return $"{node.TitlePt} · {status}\nNível exigido: {node.RequiredLevel} · {node.JpCostPerRank} JP";
        }

        private static void DrawCosmicSkillTreeBackdrop(MeshGenerationContext ctx, Rect rect, bool drawCenterDivider)
        {
            if (rect.width <= 4f || rect.height <= 4f) return;
            var p = ctx.painter2D;
            float t = Application.isPlaying ? Time.unscaledTime : 0.4f;

            // Transparente sobre o Santuário Abissal (bg_skilltree_abyssal_sanctum.png) — apenas poeira estelar viva e meridiano!
            for (int i = 0; i < 54; i++)
            {
                float sx = ((i * 73 + 19) % 100) * 0.01f * rect.width;
                float sy = ((i * 41 + 11) % 100) * 0.01f * rect.height;
                float twinkle = 0.55f + 0.45f * Mathf.Sin(t * (1.2f + (i % 5) * 0.35f) + i * 1.9f);
                float sr = (i % 7 == 0) ? 2.0f : ((i % 3 == 0) ? 1.35f : 0.9f);
                float sa = ((i % 4 == 0) ? 0.52f : 0.24f) * twinkle;
                if (i % 6 == 0)
                    p.fillColor = new Color(0.98f, 0.84f, 0.44f, sa);
                else if (i % 3 == 0)
                    p.fillColor = new Color(0.38f, 0.92f, 1.00f, sa);
                else
                    p.fillColor = new Color(0.84f, 0.92f, 1.00f, sa);

                p.BeginPath();
                p.Arc(new Vector2(sx, sy), sr, 0f, 360f);
                p.Fill();
            }

            // Meridiano cósmico esculpido entre Linhagem (Ciano) e Arcano Ativo (Ouro) com gemas pulsantes
            if (drawCenterDivider)
            {
                float mx = rect.width * 0.5f;
                p.lineCap = LineCap.Round;

                // Halo duplo sutil (ciano à esquerda, ouro à direita)
                p.lineWidth = 5.5f;
                p.strokeColor = new Color(0.24f, 0.78f, 1.00f, 0.10f);
                p.BeginPath();
                p.MoveTo(new Vector2(mx - 1.5f, 18f));
                p.LineTo(new Vector2(mx - 1.5f, rect.height - 18f));
                p.Stroke();

                p.lineWidth = 5.5f;
                p.strokeColor = new Color(0.96f, 0.78f, 0.32f, 0.10f);
                p.BeginPath();
                p.MoveTo(new Vector2(mx + 1.5f, 18f));
                p.LineTo(new Vector2(mx + 1.5f, rect.height - 18f));
                p.Stroke();

                // Eixo central dourado-ciano
                p.lineWidth = 1.3f;
                p.strokeColor = new Color(0.72f, 0.84f, 0.96f, 0.34f);
                p.BeginPath();
                p.MoveTo(new Vector2(mx, 18f));
                p.LineTo(new Vector2(mx, rect.height - 18f));
                p.Stroke();

                // 3 losangos rúnicos ao longo do meridiano
                float[] ratios = { 0.16f, 0.50f, 0.84f };
                for (int i = 0; i < ratios.Length; i++)
                {
                    float ny = Mathf.Lerp(28f, rect.height - 28f, ratios[i]);
                    float pulse = 0.65f + 0.35f * Mathf.Sin(t * 2.1f + i * 1.4f);
                    float d = 6.5f;

                    p.fillColor = new Color(0.020f, 0.020f, 0.020f, 0.96f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(mx, ny - d));
                    p.LineTo(new Vector2(mx + d, ny));
                    p.LineTo(new Vector2(mx, ny + d));
                    p.LineTo(new Vector2(mx - d, ny));
                    p.ClosePath();
                    p.Fill();

                    p.lineWidth = 1.3f;
                    p.strokeColor = new Color(0.96f, 0.82f, 0.42f, 0.52f * pulse + 0.25f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(mx, ny - d));
                    p.LineTo(new Vector2(mx + d, ny));
                    p.LineTo(new Vector2(mx, ny + d));
                    p.LineTo(new Vector2(mx - d, ny));
                    p.ClosePath();
                    p.Stroke();

                    p.fillColor = new Color(0.46f, 0.95f, 1.00f, 0.78f * pulse);
                    p.BeginPath();
                    p.Arc(new Vector2(mx, ny), 2.1f, 0f, 360f);
                    p.Fill();
                }
            }
        }

        private static Vector2 EvalCubicBezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            float tt = t * t;
            float uu = u * u;
            return (uu * u) * p0 + (3f * uu * t) * p1 + (3f * u * tt) * p2 + (tt * t) * p3;
        }

        private static void DrawSkillTreeEdge(
            Painter2D p,
            Vector2 from,
            Vector2 to,
            float parentRadius,
            float childRadius,
            bool activeBeam,
            bool unlockBeam,
            float pulseTime)
        {
            float dx = to.x - from.x;
            float dy = to.y - from.y;
            if (dy < 8f && Mathf.Abs(dx) < 8f) return;

            // Diagonais saem do ombro inferior do nó-pai para contornar o nome/selo sem jamais riscar texto!
            bool isDiagonal = Mathf.Abs(dx) > 36f;
            Vector2 start = isDiagonal
                ? new Vector2(from.x + Mathf.Sign(dx) * (parentRadius * 0.78f), from.y + parentRadius * 0.56f)
                : new Vector2(from.x, from.y + parentRadius + 58f);
            Vector2 end = new Vector2(to.x, to.y - childRadius - 14f);

            if (end.y <= start.y + 4f)
                start = new Vector2(from.x, from.y + parentRadius + 10f);

            float spanY = Mathf.Max(26f, end.y - start.y);
            Vector2 cp1 = isDiagonal
                ? new Vector2(Mathf.Lerp(start.x, end.x, 0.52f), start.y + spanY * 0.34f)
                : new Vector2(start.x, start.y + spanY * 0.40f);
            Vector2 cp2 = isDiagonal
                ? new Vector2(end.x, end.y - spanY * 0.52f)
                : new Vector2(end.x, end.y - spanY * 0.40f);

            const int Segs = 18;
            void TraceCurve()
            {
                p.BeginPath();
                p.MoveTo(start);
                for (int s = 1; s <= Segs; s++)
                    p.LineTo(EvalCubicBezier(start, cp1, cp2, end, s / (float)Segs));
            }

            if (activeBeam)
            {
                p.lineWidth = 8.5f;
                p.strokeColor = new Color(0.98f, 0.78f, 0.24f, 0.20f);
                TraceCurve(); p.Stroke();

                p.lineWidth = 3.2f;
                p.strokeColor = new Color(1.00f, 0.84f, 0.36f, 0.94f);
                TraceCurve(); p.Stroke();

                p.lineWidth = 1.2f;
                p.strokeColor = new Color(1.00f, 0.98f, 0.86f, 0.92f);
                TraceCurve(); p.Stroke();
            }
            else if (unlockBeam)
            {
                p.lineWidth = 7.5f;
                p.strokeColor = new Color(0.20f, 0.92f, 1.00f, 0.22f);
                TraceCurve(); p.Stroke();

                p.lineWidth = 2.6f;
                p.strokeColor = new Color(0.36f, 0.96f, 1.00f, 0.92f);
                TraceCurve(); p.Stroke();

                p.lineWidth = 1.0f;
                p.strokeColor = new Color(0.84f, 0.99f, 1.00f, 0.84f);
                TraceCurve(); p.Stroke();
            }
            else
            {
                p.lineWidth = 3.2f;
                p.strokeColor = new Color(0.136f, 0.136f, 0.136f, 0.65f);
                TraceCurve(); p.Stroke();

                p.lineWidth = 1.6f;
                p.strokeColor = new Color(0.38f, 0.50f, 0.72f, 0.42f);
                TraceCurve(); p.Stroke();
            }

            // Orbe luminoso de energia viajando pelo conduto quando ativo ou pronto para desbloqueio!
            if (activeBeam || unlockBeam)
            {
                float flowT = Mathf.Repeat(pulseTime * 0.42f, 1f);
                Vector2 orbPos = EvalCubicBezier(start, cp1, cp2, end, flowT);
                Vector2 tailPos = EvalCubicBezier(start, cp1, cp2, end, Mathf.Max(0f, flowT - 0.10f));
                Color orbHalo = activeBeam
                    ? new Color(1.00f, 0.84f, 0.32f, 0.34f)
                    : new Color(0.28f, 0.96f, 1.00f, 0.36f);
                Color orbCore = activeBeam
                    ? new Color(1.00f, 0.98f, 0.84f, 0.98f)
                    : new Color(0.88f, 1.00f, 1.00f, 0.98f);

                p.lineWidth = 3.2f;
                p.strokeColor = orbHalo;
                p.BeginPath(); p.MoveTo(tailPos); p.LineTo(orbPos); p.Stroke();

                p.fillColor = orbHalo;
                p.BeginPath(); p.Arc(orbPos, 6.2f, 0f, 360f); p.Fill();

                p.fillColor = orbCore;
                p.BeginPath(); p.Arc(orbPos, 2.6f, 0f, 360f); p.Fill();
            }

            // Seta/gema direcional limpa junto à entrada superior do nó-filho
            Vector2 pPrev = EvalCubicBezier(start, cp1, cp2, end, 0.84f);
            Vector2 tip = EvalCubicBezier(start, cp1, cp2, end, 0.96f);
            Vector2 dir = (tip - pPrev).sqrMagnitude > 0.001f ? (tip - pPrev).normalized : Vector2.down;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            Vector2 wingL = tip - dir * 8.0f + perp * 5.2f;
            Vector2 wingR = tip - dir * 8.0f - perp * 5.2f;
            Vector2 back = tip - dir * 5.2f;

            p.fillColor = activeBeam
                ? new Color(1.00f, 0.88f, 0.42f, 0.98f)
                : (unlockBeam ? new Color(0.38f, 0.98f, 1.00f, 0.96f) : new Color(0.46f, 0.58f, 0.78f, 0.62f));
            p.BeginPath();
            p.MoveTo(tip);
            p.LineTo(wingL);
            p.LineTo(back);
            p.LineTo(wingR);
            p.ClosePath();
            p.Fill();
        }

        private static void DrawSkillTreeNodeFrame(
            MeshGenerationContext ctx,
            Rect rect,
            SkillNodeVisualShape shape,
            Color borderColor,
            Color glowColor,
            bool isSelected,
            bool hovered)
        {
            if (rect.width <= 4f || rect.height <= 4f) return;
            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            float pad = 12f;
            var box = new Rect(pad, pad, rect.width - pad * 2f, rect.height - pad * 2f);

            void TraceChamferBox(Rect r, float c)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMin + c, r.yMin));
                p.LineTo(new Vector2(r.xMax - c, r.yMin));
                p.LineTo(new Vector2(r.xMax, r.yMin + c));
                p.LineTo(new Vector2(r.xMax, r.yMax - c));
                p.LineTo(new Vector2(r.xMax - c, r.yMax));
                p.LineTo(new Vector2(r.xMin + c, r.yMax));
                p.LineTo(new Vector2(r.xMin, r.yMax - c));
                p.LineTo(new Vector2(r.xMin, r.yMin + c));
                p.ClosePath();
            }

            // Halo ambiental suave atrás do relicário forjado
            p.lineWidth = isSelected ? 12f : (hovered ? 9.5f : 6.5f);
            p.strokeColor = isSelected
                ? new Color(1.00f, 0.84f, 0.34f, 0.36f)
                : (hovered ? new Color(borderColor.r, borderColor.g, borderColor.b, 0.38f) : glowColor);
            TraceChamferBox(box, 10f);
            p.Stroke();

            // Moldura fina secundária para reforçar silhueta quando selecionada ou em hover
            if (isSelected || hovered)
            {
                var outer = new Rect(box.x - 4f, box.y - 4f, box.width + 8f, box.height + 8f);
                p.lineWidth = isSelected ? 2.4f : 1.6f;
                p.strokeColor = isSelected
                    ? new Color(1.00f, 0.90f, 0.48f, 0.95f)
                    : new Color(borderColor.r, borderColor.g, borderColor.b, 0.80f);
                TraceChamferBox(outer, 12f);
                p.Stroke();
            }

            // Retículos dourados nos 4 cantos para a habilidade atualmente selecionada
            if (isSelected)
            {
                float ext = 8f;
                float arm = 16f;
                float x0 = box.xMin - ext;
                float y0 = box.yMin - ext;
                float x1 = box.xMax + ext;
                float y1 = box.yMax + ext;

                p.lineWidth = 2.6f;
                p.strokeColor = new Color(1.00f, 0.92f, 0.52f, 0.98f);

                p.BeginPath(); p.MoveTo(new Vector2(x0, y0 + arm)); p.LineTo(new Vector2(x0, y0)); p.LineTo(new Vector2(x0 + arm, y0)); p.Stroke();
                p.BeginPath(); p.MoveTo(new Vector2(x1 - arm, y0)); p.LineTo(new Vector2(x1, y0)); p.LineTo(new Vector2(x1, y0 + arm)); p.Stroke();
                p.BeginPath(); p.MoveTo(new Vector2(x0, y1 - arm)); p.LineTo(new Vector2(x0, y1)); p.LineTo(new Vector2(x0 + arm, y1)); p.Stroke();
                p.BeginPath(); p.MoveTo(new Vector2(x1 - arm, y1)); p.LineTo(new Vector2(x1, y1)); p.LineTo(new Vector2(x1, y1 - arm)); p.Stroke();
            }
        }

        private static void DrawVectorLockIcon(MeshGenerationContext ctx, Rect rect)
        {
            if (rect.width <= 4f || rect.height <= 4f) return;
            var p = ctx.painter2D;
            Vector2 c = rect.center;

            // Fundo circular escuro
            p.fillColor = new Color(0f, 0f, 0f, 1f);
            p.BeginPath();
            p.Arc(c, rect.width * 0.48f, 0f, 360f);
            p.Fill();

            p.lineWidth = 1.2f;
            p.strokeColor = new Color(0.55f, 0.64f, 0.80f, 0.85f);
            p.BeginPath();
            p.Arc(c, rect.width * 0.46f, 0f, 360f);
            p.Stroke();

            // Arco do cadeado
            p.lineWidth = 1.5f;
            p.strokeColor = new Color(0.76f, 0.82f, 0.94f, 0.95f);
            p.BeginPath();
            p.Arc(new Vector2(c.x, c.y - 1.5f), 2.6f, 180f, 360f);
            p.Stroke();

            // Corpo do cadeado
            p.fillColor = new Color(0.76f, 0.82f, 0.94f, 0.95f);
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - 3.6f, c.y - 1.2f));
            p.LineTo(new Vector2(c.x + 3.6f, c.y - 1.2f));
            p.LineTo(new Vector2(c.x + 3.6f, c.y + 4.0f));
            p.LineTo(new Vector2(c.x - 3.6f, c.y + 4.0f));
            p.ClosePath();
            p.Fill();
        }

        private VisualElement BuildHeaderWeightChip(out Label valueLabel)
        {
            var chip = new VisualElement { name = "header_weight_chip" };
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.flexShrink = 0;
            chip.style.marginLeft = 0;
            chip.style.marginRight = CosmicTheme.Space8;
            chip.style.marginTop = chip.style.marginBottom = 2;
            chip.style.paddingLeft = CosmicTheme.Space8;
            chip.style.paddingRight = CosmicTheme.Space12;
            chip.style.paddingTop = chip.style.paddingBottom = CosmicTheme.Space4;
            chip.tooltip = "Peso da mochila";
            CosmicSkin.Attach(chip, CosmicSurface.Badge, CosmicTheme.Cyan).Chamfer = CosmicTheme.ChamferBadge;

            // Desenho vetorial procedural do ícone de Peso (haltere/peso cósmico chanfrado) via Painter2D (sem imagem externa)
            var weightIcon = CreateProceduralWeightIcon(22f);
            weightIcon.style.marginRight = CosmicTheme.Space8;
            chip.Add(weightIcon);

            valueLabel = new Label("0,0 / 175 kg") { name = "header_weight_label" };
            valueLabel.AddToClassList(PDDesignSystem.TypoFixedClass);
            valueLabel.style.fontSize = CosmicTheme.FontValue;
            valueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            valueLabel.style.color = CosmicTheme.TextTitle;
            valueLabel.style.whiteSpace = WhiteSpace.NoWrap;
            valueLabel.style.marginTop = valueLabel.style.marginBottom = 0;
            chip.Add(valueLabel);

            return chip;
        }

        private VisualElement BuildHeaderSovereignsChip(out Label valueLabel)
        {
            var chip = new VisualElement { name = "header_sovereigns_chip" };
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.flexShrink = 0;
            chip.style.marginLeft = 0;
            chip.style.marginRight = CosmicTheme.Space8;
            chip.style.marginTop = chip.style.marginBottom = 2;
            chip.style.paddingLeft = CosmicTheme.Space8;
            chip.style.paddingRight = CosmicTheme.Space12;
            chip.style.paddingTop = chip.style.paddingBottom = CosmicTheme.Space4;
            chip.tooltip = "SOB";
            CosmicSkin.Attach(chip, CosmicSurface.Badge, CosmicTheme.Gold).Chamfer = CosmicTheme.ChamferBadge;

            var coinIcon = CosmicUi.ResourceIcon(CosmicTheme.IconSovereigns, 22f, CosmicTheme.Gold);
            coinIcon.name = "header_sovereigns_icon";
            coinIcon.style.marginRight = CosmicTheme.Space8;
            chip.Add(coinIcon);

            valueLabel = new Label("0 SOB") { name = "header_sovereigns_label" };
            valueLabel.AddToClassList(PDDesignSystem.TypoFixedClass);
            valueLabel.style.fontSize = CosmicTheme.FontValue;
            valueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            valueLabel.style.color = CosmicTheme.Gold;
            valueLabel.style.whiteSpace = WhiteSpace.NoWrap;
            valueLabel.style.marginTop = valueLabel.style.marginBottom = 0;
            chip.Add(valueLabel);

            return chip;
        }

        private VisualElement BuildHeaderOrganicChip(out Label valueLabel)
        {
            var lang = UiLang;
            Color organicAccent = CosmicTheme.Hex(0x4ADE80);
            var chip = new VisualElement { name = "header_organic_chip" };
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.flexShrink = 0;
            chip.style.marginLeft = 0;
            chip.style.marginRight = CosmicTheme.Space8;
            chip.style.marginTop = chip.style.marginBottom = 2;
            chip.style.paddingLeft = CosmicTheme.Space8;
            chip.style.paddingRight = CosmicTheme.Space12;
            chip.style.paddingTop = chip.style.paddingBottom = CosmicTheme.Space4;
            chip.tooltip = MultiLanguageTextCatalog.Translate("Matéria Orgânica", lang, "Organic Matter");
            CosmicSkin.Attach(chip, CosmicSurface.Badge, organicAccent).Chamfer = CosmicTheme.ChamferBadge;

            var orgIcon = CosmicUi.ResourceIcon(CosmicTheme.IconOrganic, 22f, organicAccent);
            orgIcon.name = "header_organic_icon";
            orgIcon.style.marginRight = CosmicTheme.Space8;
            chip.Add(orgIcon);

            valueLabel = new Label($"0 {MultiLanguageTextCatalog.Translate("Orgânicos", lang, "Organics")}") { name = "header_organic_label" };
            if (lang != GameLanguage.BR)
                valueLabel.userData = PreLocalizedText.Marker;
            valueLabel.AddToClassList(PDDesignSystem.TypoFixedClass);
            valueLabel.style.fontSize = CosmicTheme.FontValue;
            valueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            valueLabel.style.color = organicAccent;
            valueLabel.style.whiteSpace = WhiteSpace.NoWrap;
            valueLabel.style.marginTop = valueLabel.style.marginBottom = 0;
            chip.Add(valueLabel);

            return chip;
        }

        private VisualElement BuildHeaderMineralsChip(out Label valueLabel)
        {
            var lang = UiLang;
            Color mineralAccent = CosmicTheme.Cyan;
            var chip = new VisualElement { name = "header_minerals_chip" };
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.flexShrink = 0;
            chip.style.marginLeft = 0;
            chip.style.marginRight = CosmicTheme.Space8;
            chip.style.marginTop = chip.style.marginBottom = 2;
            chip.style.paddingLeft = CosmicTheme.Space8;
            chip.style.paddingRight = CosmicTheme.Space12;
            chip.style.paddingTop = chip.style.paddingBottom = CosmicTheme.Space4;
            chip.tooltip = MultiLanguageTextCatalog.Translate("Minerais", lang, "Minerals");
            CosmicSkin.Attach(chip, CosmicSurface.Badge, mineralAccent).Chamfer = CosmicTheme.ChamferBadge;

            var minIcon = CosmicUi.ResourceIcon(CosmicTheme.IconMinerals, 22f, mineralAccent);
            minIcon.name = "header_minerals_icon";
            minIcon.style.marginRight = CosmicTheme.Space8;
            chip.Add(minIcon);

            valueLabel = new Label($"0 {MultiLanguageTextCatalog.Translate("Minerais", lang, "Minerals")}") { name = "header_minerals_label" };
            if (lang != GameLanguage.BR)
                valueLabel.userData = PreLocalizedText.Marker;
            valueLabel.AddToClassList(PDDesignSystem.TypoFixedClass);
            valueLabel.style.fontSize = CosmicTheme.FontValue;
            valueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            valueLabel.style.color = mineralAccent;
            valueLabel.style.whiteSpace = WhiteSpace.NoWrap;
            valueLabel.style.marginTop = valueLabel.style.marginBottom = 0;
            chip.Add(valueLabel);

            return chip;
        }

        private VisualElement BuildHeaderCrystalsChip(out Label valueLabel)
        {
            var lang = UiLang;
            Color crystalAccent = CosmicTheme.Hex(0xC27BFF);
            var chip = new VisualElement { name = "header_crystals_chip" };
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.flexShrink = 0;
            chip.style.marginLeft = 0;
            chip.style.marginRight = CosmicTheme.Space8;
            chip.style.marginTop = chip.style.marginBottom = 2;
            chip.style.paddingLeft = CosmicTheme.Space8;
            chip.style.paddingRight = CosmicTheme.Space12;
            chip.style.paddingTop = chip.style.paddingBottom = CosmicTheme.Space4;
            chip.tooltip = MultiLanguageTextCatalog.Translate(
                "Pó de Estrela — usado para evoluir o nível das armas (+0 → +17)",
                lang,
                "Star Dust — used to upgrade weapon levels (+0 → +17)");
            CosmicSkin.Attach(chip, CosmicSurface.Badge, crystalAccent).Chamfer = CosmicTheme.ChamferBadge;

            var crysIcon = CosmicUi.ResourceIcon(CosmicTheme.IconCrystalDust, 22f, crystalAccent);
            crysIcon.name = "header_crystals_icon";
            crysIcon.style.marginRight = CosmicTheme.Space8;
            chip.Add(crysIcon);

            valueLabel = new Label($"0 {MultiLanguageTextCatalog.Translate("Pó de Estrela", lang, "Star Dust")}") { name = "header_crystals_label" };
            if (lang != GameLanguage.BR)
                valueLabel.userData = PreLocalizedText.Marker;
            valueLabel.AddToClassList(PDDesignSystem.TypoFixedClass);
            valueLabel.style.fontSize = CosmicTheme.FontValue;
            valueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            valueLabel.style.color = crystalAccent;
            valueLabel.style.whiteSpace = WhiteSpace.NoWrap;
            valueLabel.style.marginTop = valueLabel.style.marginBottom = 0;
            chip.Add(valueLabel);

            return chip;
        }

        private VisualElement BuildHeaderSkillBadgeChip(
            string chipName,
            string initialText,
            Color borderAccent,
            Color textColor,
            string tooltipText,
            out Label valueLabel)
        {
            var chip = new VisualElement { name = chipName };
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.flexShrink = 0;
            chip.style.marginLeft = 0;
            chip.style.marginRight = CosmicTheme.Space8;
            chip.style.marginTop = chip.style.marginBottom = 2;
            chip.style.paddingLeft = CosmicTheme.Space12;
            chip.style.paddingRight = CosmicTheme.Space12;
            chip.style.paddingTop = chip.style.paddingBottom = CosmicTheme.Space4;
            chip.tooltip = tooltipText;
            CosmicSkin.Attach(chip, CosmicSurface.Badge, borderAccent).Chamfer = CosmicTheme.ChamferBadge;

            valueLabel = new Label(initialText);
            valueLabel.AddToClassList(PDDesignSystem.TypoFixedClass);
            valueLabel.style.fontSize = CosmicTheme.FontValue;
            valueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            valueLabel.style.color = textColor;
            valueLabel.style.whiteSpace = WhiteSpace.NoWrap;
            valueLabel.style.marginTop = valueLabel.style.marginBottom = 0;
            chip.Add(valueLabel);

            return chip;
        }

        /// <summary>Ícone vetorial procedural de Peso (kettlebell/peso cósmico metálico com aro ciano, 100% código Painter2D).</summary>
        private static VisualElement CreateProceduralWeightIcon(float size)
        {
            var icon = new VisualElement { name = "header_weight_icon", pickingMode = PickingMode.Ignore };
            icon.style.width = size;
            icon.style.height = size;
            icon.style.flexShrink = 0;
            icon.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D;
                float w = icon.contentRect.width;
                float h = icon.contentRect.height;
                if (w < 4f || h < 4f) return;

                // Alça superior do peso (arco metálico brilhante)
                p.strokeColor = CosmicTheme.Cyan;
                p.lineWidth = Mathf.Max(1.8f, w * 0.11f);
                p.BeginPath();
                p.Arc(new Vector2(w * 0.50f, h * 0.30f), w * 0.21f, new Angle(185f), new Angle(355f));
                p.Stroke();

                // Corpo trapezoidal chanfrado do peso (titânio escuro com borda luminosa ciano)
                p.fillColor = new Color(0.212f, 0.212f, 0.212f, 0.98f);
                p.strokeColor = new Color(0.68f, 0.92f, 1.00f, 0.95f);
                p.lineWidth = Mathf.Max(1.2f, w * 0.07f);
                p.BeginPath();
                p.MoveTo(new Vector2(w * 0.25f, h * 0.36f));
                p.LineTo(new Vector2(w * 0.75f, h * 0.36f));
                p.LineTo(new Vector2(w * 0.88f, h * 0.84f));
                p.LineTo(new Vector2(w * 0.80f, h * 0.92f));
                p.LineTo(new Vector2(w * 0.20f, h * 0.92f));
                p.LineTo(new Vector2(w * 0.12f, h * 0.84f));
                p.ClosePath();
                p.Fill();
                p.Stroke();

                // Detalhe luminoso interno (barra energética no centro do peso)
                p.strokeColor = CosmicTheme.Gold;
                p.lineWidth = Mathf.Max(1.2f, w * 0.08f);
                p.BeginPath();
                p.MoveTo(new Vector2(w * 0.34f, h * 0.64f));
                p.LineTo(new Vector2(w * 0.66f, h * 0.64f));
                p.Stroke();
            };
            return icon;
        }

        private void RefreshHeaderResourceIndicators()
        {
            if (_inventory == null)
                _inventory = ResolveSession()?.Inventory;
            var lang = UiLang;
            float curWeight = _inventory != null ? _inventory.CurrentWeight : 0f;
            float maxWeight = _inventory != null ? _inventory.MaxWeight : 175f;
            int gold = _inventory != null ? _inventory.Gold : 0;

            if (_headerWeightLabel != null)
            {
                bool isInfinite = _inventory != null && _inventory.InfiniteBackpack;
                _headerWeightLabel.text = isInfinite ? $"{curWeight:F1} / ∞ kg" : $"{curWeight:F1} / {maxWeight:F0} kg";
                _headerWeightLabel.style.color = isInfinite
                    ? CosmicTheme.Cyan
                    : (curWeight > maxWeight ? CosmicTheme.Life : CosmicTheme.TextTitle);
            }
            if (_headerWeightChip != null)
            {
                var activePack = ResolveMedicalBackpack(ResolveSession());
                _headerWeightChip.tooltip = activePack != null
                    ? LocalizationCatalog.T(
                        $"Peso da mochila · Mochila Médica Nv.{activePack.Tier} ({activePack.UsedCount}/{activePack.Capacity})",
                        $"Backpack weight · Healing Backpack Lv.{activePack.Tier} ({activePack.UsedCount}/{activePack.Capacity})")
                    : LocalizationCatalog.T("Peso da mochila", "Backpack weight");
            }
            if (_tabButtons.TryGetValue(CharacterModalTab.Inventory, out var invTabBtn) && invTabBtn != null)
            {
                var invSub = invTabBtn.Q<Label>("character_tab_subtitle");
                if (invSub != null)
                {
                    bool isInfiniteBag = _inventory != null && _inventory.InfiniteBackpack;
                    string bagSubtitle = PetsTabLocalization.GetInventoryBagTabSubtitle(lang, isInfiniteBag);
                    if (string.IsNullOrEmpty(bagSubtitle))
                        bagSubtitle = isInfiniteBag ? "Bolsa ∞" : "Bolsa 10×8";
                    invSub.text = bagSubtitle;
                    invSub.userData = lang != GameLanguage.BR ? PreLocalizedText.Marker : null;
                }
            }
            UpdatePetsTabSubtitleIfPresent();
            if (_headerSovereignsLabel != null)
            {
                _headerSovereignsLabel.text = $"{gold:N0} SOB";
            }
            if (_headerOrganicChip != null)
                _headerOrganicChip.tooltip = MultiLanguageTextCatalog.Translate("Matéria Orgânica", lang, "Organic Matter");
            if (_headerOrganicLabel != null)
            {
                int organic = _session?.ResourceMine != null ? _session.ResourceMine.OrganicMatter : 0;
                _headerOrganicLabel.text = $"{organic:N0} {MultiLanguageTextCatalog.Translate("Orgânicos", lang, "Organics")}";
                _headerOrganicLabel.userData = lang != GameLanguage.BR ? PreLocalizedText.Marker : null;
            }
            if (_headerMineralsChip != null)
                _headerMineralsChip.tooltip = MultiLanguageTextCatalog.Translate("Minerais", lang, "Minerals");
            if (_headerMineralsLabel != null)
            {
                int minerals = _session?.ResourceMine != null ? _session.ResourceMine.Minerals : 0;
                _headerMineralsLabel.text = $"{minerals:N0} {MultiLanguageTextCatalog.Translate("Minerais", lang, "Minerals")}";
                _headerMineralsLabel.userData = lang != GameLanguage.BR ? PreLocalizedText.Marker : null;
            }
            if (_headerCrystalsChip != null)
                _headerCrystalsChip.tooltip = MultiLanguageTextCatalog.Translate(
                    "Pó de Estrela — usado para evoluir o nível das armas (+0 → +17)",
                    lang,
                    "Star Dust — used to upgrade weapon levels (+0 → +17)");
            if (_headerCrystalsLabel != null)
            {
                int crystalDust = _session != null ? _session.CrystalDust : 0;
                _headerCrystalsLabel.text = $"{crystalDust:N0} {MultiLanguageTextCatalog.Translate("Pó de Estrela", lang, "Star Dust")}";
                _headerCrystalsLabel.userData = lang != GameLanguage.BR ? PreLocalizedText.Marker : null;
            }

            bool showSkillHeaderBadges = _activeTab == CharacterModalTab.SkillTree;
            if (_headerSkillSpentChip != null)
                _headerSkillSpentChip.style.display = showSkillHeaderBadges ? DisplayStyle.Flex : DisplayStyle.None;
            if (_headerSkillJpChip != null)
                _headerSkillJpChip.style.display = showSkillHeaderBadges ? DisplayStyle.Flex : DisplayStyle.None;
            if (showSkillHeaderBadges && _headerSkillJpLabel != null && _unit != null)
                _headerSkillJpLabel.text = $"{_unit.JobPoints} JP DISPONÍVEIS";
        }

        // =========================================================================
        // 3. ABA DE INVENTÁRIO EM GRADE 10x8 PREENCHENDO TODA A ÁREA + MENU CONTEXTO
        // =========================================================================
        public void SelectInventoryComparisonFilter(InventoryComparisonFilter filter)
        {
            _activeInventoryComparisonFilter = filter;
            CloseInventoryTypeFilterMenu();
            CloseInventoryRibbonDropdownMenus();
            HideHoverComparisonTooltip(force: true);
            if (IsOpen && _activeTab == CharacterModalTab.Inventory)
                RefreshActiveTabContent();
        }

        private static int CountNonFarmBagComparisonPlacements(
            InventorySystem inv,
            CombatUnitState unit,
            InventoryItemTypeFilter typeFilter,
            InventoryComparisonFilter compFilter)
        {
            if (inv == null || inv.GridPlacements == null) return 0;
            int count = 0;
            for (int i = 0; i < inv.GridPlacements.Count; i++)
            {
                var p = inv.GridPlacements[i];
                if (p == null || p.Quantity <= 0 || string.IsNullOrEmpty(p.ItemId)) continue;
                if (InventorySystem.IsPetItem(p.ItemId) || InventorySystem.IsFarmItem(p.ItemId) || InventorySystem.IsHistoricalItem(p.ItemId)) continue;
                var def = ItemCatalog.Get(p.ItemId);
                if (typeFilter != InventoryItemTypeFilter.All && !InventorySystem.MatchesTypeFilter(def, typeFilter))
                    continue;
                if (compFilter != InventoryComparisonFilter.All && !ItemHoverComparisonEngine.MatchesComparisonFilter(def, unit, compFilter))
                    continue;
                count++;
            }
            return count;
        }

        private void BuildInventoryView(VisualElement root)
        {
            if (_inventory == null)
                _inventory = ResolveSession()?.Inventory;
            _inventory?.MigratePetsFromBag();
            _inventory?.MigrateFarmItemsFromBag();
            _inventory?.MigrateHistoricalItemsFromBag();
            _inventory?.EnsureGridSynchronized();
            _lastRenderedInventoryRef = _inventory;
            _lastRenderedInventoryGridHash = ComputeInventoryGridSignature(_inventory, _session);
            RefreshHeaderResourceIndicators();

            CancelActiveBagDrag();
            HideHoverComparisonTooltip(force: true);
            CloseItemContextMenu();
            CloseInventoryRibbonDropdownMenus();

            if (_activeInventoryCompartment == InventoryCompartment.Farm)
            {
                if (IsFarmInventoryMenuAvailable())
                {
                    BuildFarmInventoryView(root);
                    return;
                }
                _activeInventoryCompartment = InventoryCompartment.Bag;
            }
            if (_activeInventoryCompartment == InventoryCompartment.Historical)
            {
                _activeInventoryCompartment = InventoryCompartment.Bag;
            }

            // Grade Tetris 10x8 preenchendo TODA a área útil do painel esquerdo com faixa unificada de compartimentos + filtros
            Vector2 cellSize = _inventoryCellSize.x > 10f && _inventoryCellSize.y > 10f
                ? _inventoryCellSize
                : InventorySidebarLayout.FullScreenCellSizeFor(1920f, 1080f);
            float cellStepX = cellSize.x;
            float cellStepY = cellSize.y;

            var activeTypeFilter = GameSettingsManager.InventoryTypeFilter;
            if (activeTypeFilter == InventoryItemTypeFilter.Farming)
                activeTypeFilter = InventoryItemTypeFilter.All;
            bool isFilteringByType = activeTypeFilter != InventoryItemTypeFilter.All;
            var activeCompFilter = _activeInventoryComparisonFilter;
            bool isFilteringByComparison = activeCompFilter != InventoryComparisonFilter.All;
            int totalPlacements = CountNonFarmBagPlacements(_inventory, InventoryItemTypeFilter.All);
            int filteredMatchCount = isFilteringByType
                ? CountNonFarmBagPlacements(_inventory, activeTypeFilter)
                : totalPlacements;
            int comparisonMatchCount = isFilteringByComparison
                ? CountNonFarmBagComparisonPlacements(_inventory, _unit, activeTypeFilter, activeCompFilter)
                : totalPlacements;

            int overflowItemQty = 0;
            int overflowEntryCount = 0;
            if (_inventory != null && _inventory.OverflowMailbox != null && _inventory.OverflowMailbox.Count > 0)
            {
                for (int oi = 0; oi < _inventory.OverflowMailbox.Count; oi++)
                {
                    var st = _inventory.OverflowMailbox[oi];
                    if (st != null && st.Quantity > 0
                        && !InventorySystem.IsPetItem(st.ItemId)
                        && !InventorySystem.IsFarmItem(st.ItemId)
                        && !InventorySystem.IsHistoricalItem(st.ItemId))
                    {
                        overflowEntryCount++;
                        overflowItemQty += st.Quantity;
                    }
                }
            }
            bool hasOverflowItems = overflowEntryCount > 0 && overflowItemQty > 0;
            bool showStatusBannerRow = hasOverflowItems;

            float w = _overlay != null && _overlay.layout.width > 2f ? _overlay.layout.width : Screen.width;
            float containerAvailableW = (_leftContentContainer != null && _leftContentContainer.contentRect.width > 120f)
                ? _leftContentContainer.contentRect.width - 8f
                : (w > 2f ? w - 48f : 1860f);
            float bodyHeightAvail = (_leftContentContainer != null && _leftContentContainer.contentRect.height > 120f)
                ? _leftContentContainer.contentRect.height
                : (cellSize.y * InventorySystem.GridRows + 40f);

            int activeBannerCount = hasOverflowItems ? 1 : 0;
            float bannerReserveH = 0f;
            if (showStatusBannerRow)
            {
                if (activeBannerCount >= 3 || (activeBannerCount == 2 && containerAvailableW < 980f))
                    bannerReserveH += 68f;
                else if (activeBannerCount == 2)
                    bannerReserveH += 44f;
                else
                    bannerReserveH += 38f;
            }
            if (_inventoryMultiSelectMode)
                bannerReserveH += containerAvailableW < 520f ? 112f : (containerAvailableW < 860f ? 80f : 48f);

            int totalRows = _inventory != null ? _inventory.EffectiveGridRows : InventorySystem.GridRows;
            var ribbon = BuildInventoryCompartmentAndFilterRibbon(containerAvailableW, out float ribbonReserveH);
            float totalReserveH = ribbonReserveH + bannerReserveH + 4f;
            const float gridChromeH = 28f;
            float availGridH = Mathf.Max(
                InventorySidebarLayout.FullScreenMinCellStep * InventorySystem.GridRows,
                bodyHeightAvail - totalReserveH - gridChromeH);
            cellStepY = Mathf.Clamp(
                Mathf.Floor(availGridH / InventorySystem.GridRows),
                InventorySidebarLayout.FullScreenMinCellStep,
                176f);
            bool willScrollVert = totalRows > InventorySystem.GridRows || cellStepY * totalRows + totalReserveH + 28f > bodyHeightAvail;
            const float gridChromeW = 28f;
            float horizChrome = willScrollVert ? gridChromeW + 24f : gridChromeW;
            cellStepX = Mathf.Max(
                InventorySidebarLayout.FullScreenMinCellStep,
                Mathf.Floor((containerAvailableW - horizChrome) / InventorySystem.GridColumns));
            float updatedGridRowWidth = InventorySystem.GridColumns * cellStepX + 24f;
            float barMaxWidth = Mathf.Max(updatedGridRowWidth, containerAvailableW);
            if (ribbon != null)
            {
                ribbon.style.width = Length.Percent(100);
                ribbon.style.maxWidth = containerAvailableW;
            }

            var fillHost = new VisualElement { name = "inventory_full_area_host" };
            fillHost.style.flexDirection = FlexDirection.Column;
            fillHost.style.flexGrow = 1;
            fillHost.style.flexShrink = 1;
            fillHost.style.width = Length.Percent(100);
            fillHost.style.height = Length.Percent(100);
            fillHost.style.justifyContent = Justify.Center;
            fillHost.style.alignItems = Align.Center;
            fillHost.style.overflow = Overflow.Hidden;

            if (ribbon != null)
                fillHost.Add(ribbon);

            if (showStatusBannerRow)
            {
                var statusRow = BuildInventoryStatusBannerRow(
                    activeTypeFilter,
                    isFilteringByType: false,
                    filteredMatchCount,
                    activeCompFilter,
                    isFilteringByComparison: false,
                    comparisonMatchCount,
                    totalPlacements,
                    hasOverflowItems,
                    overflowItemQty,
                    overflowEntryCount,
                    barMaxWidth);
                fillHost.Add(statusRow);
            }

            if (_inventoryMultiSelectMode)
            {
                InventoryMultiSelectRules.PruneMissingPlacements(_selectedBatchPlacementIds, _inventory);
                var batchSummary = InventoryMultiSelectRules.SummarizeSelection(_selectedBatchPlacementIds, _inventory);
                if (batchSummary.DeletableSlots == 0)
                    DisarmBatchDeleteConfirm();
                fillHost.Add(BuildInventoryBatchActionBar(batchSummary, barMaxWidth));
            }

            // Moldura Cósmica Neon AAA envolvendo toda a grade 10x8 (chanfrada, com nebulosa, estrelas e cometas)
            var gridFrame = CosmicUi.Panel(CosmicTheme.Cyan, "inventory_cosmic_frame");
            CosmicUi.SetPadding(gridFrame, CosmicTheme.Space8, CosmicTheme.Space8);
            gridFrame.style.alignSelf = Align.Center;
            gridFrame.style.justifyContent = Justify.Center;
            gridFrame.style.alignItems = Align.Center;

            var gridWrapper = new VisualElement { name = "inventory_grid_wrapper" };
            gridWrapper.style.position = Position.Relative;
            gridWrapper.style.alignSelf = Align.Center;
            _activeGridWrapper = gridWrapper;

            var gridBox = new VisualElement();
            gridBox.AddToClassList("pd-tetris-grid");
            // Fundo 100% preto puro (#000000) com bordas neon destacadas (mantendo a moldura externa gridFrame intacta!)
            gridBox.style.backgroundColor = Color.black;
            SetBorderWidth(gridBox.style, 1.5f);
            SetBorderColor(gridBox.style, new Color(0.16f, 0.92f, 1.00f, 0.78f));
            SetBorderRadius(gridBox.style, 6f);

            for (int r = 0; r < totalRows; r++)
            {
                var rowEl = new VisualElement();
                rowEl.AddToClassList("pd-tetris-row");

                for (int c = 0; c < InventorySystem.GridColumns; c++)
                {
                    var cell = new VisualElement();
                    cell.AddToClassList("pd-tetris-cell");
                    cell.style.width = cellStepX - 2f;
                    cell.style.height = cellStepY - 2f;
                    cell.style.backgroundColor = Color.black;
                    SetBorderWidth(cell.style, 1f);
                    SetBorderColor(cell.style, new Color(0.16f, 0.88f, 1.00f, 0.44f));
                    SetBorderRadius(cell.style, 4f);
                    // Células vazias mantêm preto puro com contorno neon nítido;
                    // células ocupadas NÃO mostram bordas internas para jamais dividir itens 1x2 ou 2x2!
                    bool isOccupied = _inventory != null && _inventory.IsCellOccupied(c, r);
                    if (isOccupied)
                    {
                        cell.style.backgroundColor = Color.black;
                        SetBorderWidth(cell.style, 0f);
                    }

                    int cellX = c;
                    int cellY = r;
                    cell.RegisterCallback<ClickEvent>(evt =>
                    {
                        if (_isActivelyDragging) return;
                        CloseItemContextMenu();
                        CloseInventoryTypeFilterMenu();
                        if (_inventoryMultiSelectMode) return;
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

                        if (_inventory != null && !_inventory.InfiniteBackpack && _inventory.CurrentWeight >= _inventory.MaxWeight)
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

            // Camada de Miniaturas 2D dos Itens posicionados na grade 10x8 preenchendo toda a célula (cellStepX x cellStepY)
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
                    if (InventorySystem.IsPetItem(p.ItemId) || InventorySystem.IsFarmItem(p.ItemId) || InventorySystem.IsHistoricalItem(p.ItemId)) continue;
                    var def = ItemCatalog.Get(p.ItemId);
                    int pw = Mathf.Max(1, p.Width);
                    int ph = Mathf.Max(1, p.Height);
                    bool matchesTypeFilter = !isFilteringByType || InventorySystem.MatchesTypeFilter(def, activeTypeFilter);
                    bool matchesCompFilter = !isFilteringByComparison || ItemHoverComparisonEngine.MatchesComparisonFilter(def, _unit, activeCompFilter);
                    bool matchesAllFilters = matchesTypeFilter && matchesCompFilter;

                    var itemBox = new VisualElement();
                    itemBox.style.position = Position.Absolute;
                    itemBox.style.left = p.GridX * cellStepX + 1;
                    itemBox.style.top = p.GridY * cellStepY + 1;
                    itemBox.style.width = pw * cellStepX - 2;
                    itemBox.style.height = ph * cellStepY - 2;
                    itemBox.style.backgroundColor = Color.black;
                    itemBox.style.overflow = Overflow.Hidden;
                    itemBox.style.opacity = matchesAllFilters ? 1f : 0.16f;
                    SetBorderWidth(itemBox.style, 1.5f);
                    SetBorderColor(itemBox.style, new Color(0.84f, 0.70f, 0.33f, 0.85f));
                    SetBorderRadius(itemBox.style, 4);
                    SetPadding(itemBox.style, 0);
                    itemBox.style.justifyContent = Justify.Center;
                    itemBox.style.alignItems = Align.Center;
                    ApplyTierHighlightStyling(itemBox, def, showTierPill: true);
                    bool isBatchSelected = _inventoryMultiSelectMode
                                        && !string.IsNullOrEmpty(p.PlacementId)
                                        && _selectedBatchPlacementIds.Contains(p.PlacementId);
                    bool isSelected = !string.IsNullOrEmpty(_selectedBagPlacementId)
                                   && string.Equals(_selectedBagPlacementId, p.PlacementId, StringComparison.OrdinalIgnoreCase);
                    if (isBatchSelected)
                    {
                        SetBorderWidth(itemBox.style, 2f);
                        SetBorderColor(itemBox.style, CosmicTheme.Gold);
                    }
                    else if (isSelected)
                    {
                        SetBorderWidth(itemBox.style, 2.5f);
                        SetBorderColor(itemBox.style, new Color(0.25f, 0.96f, 1.00f, 1.00f));
                    }

                    Texture2D itemTex = ResolveItemIconTexture(p.ItemId);
                    if (itemTex != null)
                    {
                        float iconPct = (pw >= 2 || ph >= 2) ? 96f : 95f;
                        var img = new Image { image = itemTex, scaleMode = ScaleMode.ScaleToFit };
                        img.style.width = Length.Percent(iconPct);
                        img.style.height = Length.Percent(iconPct);
                        img.style.backgroundColor = Color.clear;
                        img.pickingMode = PickingMode.Ignore;
                        itemBox.Add(img);
                        TryAttachSkillNecklaceBadge(itemBox, def, badgeSize: 16);
                        TryAttachEquipComparisonArrow(itemBox, def, _unit, isLargeTile: pw >= 2 || ph >= 2);
                    }
                    else
                    {
                        var fallbackLbl = new Label(def != null ? def.Name : p.ItemId);
                        fallbackLbl.style.fontSize = 10;
                        fallbackLbl.style.color = Color.white;
                        fallbackLbl.style.whiteSpace = WhiteSpace.Normal;
                        fallbackLbl.pickingMode = PickingMode.Ignore;
                        itemBox.Add(fallbackLbl);
                        TryAttachEquipComparisonArrow(itemBox, def, _unit, isLargeTile: pw >= 2 || ph >= 2);
                    }

                    if (p.Quantity > 1)
                    {
                        var qtyChip = new VisualElement { pickingMode = PickingMode.Ignore };
                        qtyChip.style.position = Position.Absolute;
                        qtyChip.style.right = 3;
                        qtyChip.style.bottom = 3;
                        qtyChip.style.paddingLeft = 5;
                        qtyChip.style.paddingRight = 5;
                        qtyChip.style.paddingTop = 1;
                        qtyChip.style.paddingBottom = 1;
                        qtyChip.style.backgroundColor = new Color(0f, 0f, 0f, 0.88f);
                        SetBorderWidth(qtyChip.style, 1f);
                        SetBorderColor(qtyChip.style, new Color(1f, 0.83f, 0.42f, 0.55f));
                        SetBorderRadius(qtyChip.style, 4f);

                        var qtyLbl = new Label($"x{p.Quantity}") { pickingMode = PickingMode.Ignore };
                        qtyLbl.style.fontSize = 11;
                        qtyLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                        qtyLbl.style.color = CosmicTheme.Gold;
                        qtyLbl.style.marginTop = qtyLbl.style.marginBottom = 0;
                        qtyLbl.style.paddingTop = qtyLbl.style.paddingBottom = 0;
                        qtyChip.Add(qtyLbl);
                        itemBox.Add(qtyChip);
                    }

                    if (_inventoryMultiSelectMode && !string.IsNullOrEmpty(p.PlacementId))
                    {
                        var checkbox = new VisualElement
                        {
                            name = $"inv_checkbox_{p.PlacementId}",
                            pickingMode = PickingMode.Ignore
                        };
                        checkbox.style.position = Position.Absolute;
                        checkbox.style.left = 3f;
                        checkbox.style.top = 3f;
                        checkbox.style.width = 20f;
                        checkbox.style.height = 20f;
                        checkbox.style.justifyContent = Justify.Center;
                        checkbox.style.alignItems = Align.Center;
                        checkbox.style.backgroundColor = isBatchSelected
                            ? new Color(0.031f, 0.031f, 0.031f, 0.96f)
                            : new Color(0f, 0f, 0f, 0.88f);
                        SetBorderWidth(checkbox.style, 1.6f);
                        SetBorderColor(checkbox.style, isBatchSelected
                            ? CosmicTheme.Gold
                            : new Color(0.16f, 0.92f, 1.00f, 0.78f));
                        SetBorderRadius(checkbox.style, 4f);

                        if (isBatchSelected)
                        {
                            var checkTex = GetBatchCheckIconTexture();
                            if (checkTex != null)
                            {
                                var checkImg = new Image
                                {
                                    image = checkTex,
                                    scaleMode = ScaleMode.ScaleToFit,
                                    pickingMode = PickingMode.Ignore
                                };
                                checkImg.style.width = 16f;
                                checkImg.style.height = 16f;
                                checkImg.tintColor = Color.white;
                                checkbox.Add(checkImg);
                            }
                            else
                            {
                                var innerGold = new VisualElement { pickingMode = PickingMode.Ignore };
                                innerGold.style.width = 10f;
                                innerGold.style.height = 10f;
                                innerGold.style.backgroundColor = CosmicTheme.Gold;
                                SetBorderRadius(innerGold.style, 2f);
                                checkbox.Add(innerGold);
                            }
                        }

                        itemBox.Add(checkbox);
                    }

                    bool isAnyFilterActive = isFilteringByType || isFilteringByComparison;
                    Color activeMatchBorderCol = isFilteringByComparison
                        ? (activeCompFilter == InventoryComparisonFilter.Better
                            ? new Color(0.22f, 1.00f, 0.60f, 0.96f)
                            : (activeCompFilter == InventoryComparisonFilter.Worse
                                ? new Color(1.00f, 0.30f, 0.38f, 0.96f)
                                : new Color(1.00f, 0.80f, 0.28f, 0.96f)))
                        : new Color(0.24f, 0.96f, 1.00f, 0.96f);
                    Color idleBorderColor = isAnyFilterActive
                        ? (matchesAllFilters ? activeMatchBorderCol : new Color(0.35f, 0.42f, 0.52f, 0.40f))
                        : GetNeonInventoryBorderColor(def);
                    float idleBorderWidth = isAnyFilterActive && matchesAllFilters
                        ? 2.2f
                        : (def != null && (def.IsHistorical || def.RarityTier >= EquipmentRarityTier.Epic) ? 2.2f : 1.8f);
                    if (!isSelected && !isBatchSelected)
                    {
                        SetBorderWidth(itemBox.style, idleBorderWidth);
                        SetBorderColor(itemBox.style, idleBorderColor);
                    }

                    var capturedPlacement = p;
                    var capturedDef = def;
                    var capturedBox = itemBox;
                    bool capturedSelected = isSelected;
                    bool capturedBatchSelected = isBatchSelected;
                    Color capturedIdleBorder = idleBorderColor;
                    float capturedIdleWidth = idleBorderWidth;

                    // HOVER: borda neon elétrica destacada + comparação ao vivo com item equipado!
                    itemBox.RegisterCallback<PointerEnterEvent>(evt =>
                    {
                        if (!capturedSelected && !capturedBatchSelected)
                        {
                            SetBorderWidth(capturedBox.style, 2.5f);
                            SetBorderColor(capturedBox.style, new Color(0.26f, 1.00f, 1.00f, 1.00f));
                        }
                        if (_isActivelyDragging || IsItemContextMenuOpen || capturedDef == null) return;
                        ShowHoverComparisonTooltip(capturedDef, capturedPlacement.Quantity, evt.position);
                    });
                    itemBox.RegisterCallback<PointerMoveEvent>(evt =>
                    {
                        if (!_inventoryMultiSelectMode)
                        {
                            if (_isActivelyDragging)
                            {
                                UpdateActiveBagDrag(evt.position, cellStepX, cellStepY);
                                return;
                            }
                            if (_draggingPlacement != null && capturedPlacement == _draggingPlacement)
                            {
                                if (Vector2.Distance(evt.position, _dragStartPointerPos) >= 6f)
                                {
                                    BeginActiveBagDrag(capturedPlacement, capturedDef, capturedBox, evt.position, cellStepX, cellStepY);
                                }
                                return;
                            }
                        }
                        if (!IsItemContextMenuOpen && _hoverCompareTooltip != null && _hoverCompareTooltip.style.display == DisplayStyle.Flex)
                            PositionHoverTooltip(evt.position);
                    });
                    itemBox.RegisterCallback<PointerLeaveEvent>(evt =>
                    {
                        if (!capturedSelected && !capturedBatchSelected)
                        {
                            SetBorderWidth(capturedBox.style, capturedIdleWidth);
                            SetBorderColor(capturedBox.style, capturedIdleBorder);
                        }
                        if (!_isActivelyDragging)
                            HideHoverComparisonTooltip();
                    });

                    // CLIQUE DIREITO: abre modal de contexto logo acima do mouse (Utilizar / Uso Rápido / Descartar)
                    // CLIQUE ESQUERDO: Seleção em lote (modo Checkbox / Ctrl+Clique) OU Drag-and-Drop + Duplo-Clique
                    itemBox.RegisterCallback<PointerDownEvent>(evt =>
                    {
                        if (evt.button == 1)
                        {
                            evt.StopPropagation();
                            HideHoverComparisonTooltip();
                            _selectedBagPlacementId = capturedPlacement.PlacementId;
                            OpenItemContextMenuForPlacement(capturedPlacement, evt.position);
                            return;
                        }
                        if (evt.button != 0) return;
                        if (_inventoryMultiSelectMode || evt.ctrlKey || evt.commandKey)
                        {
                            evt.StopPropagation();
                            HideHoverComparisonTooltip();
                            CloseItemContextMenu();
                            CloseInventoryTypeFilterMenu();
                            ToggleBatchPlacementSelection(capturedPlacement.PlacementId);
                            return;
                        }
                        CloseItemContextMenu();
                        CloseInventoryTypeFilterMenu();
                        evt.StopPropagation();
                        _draggingPlacement = capturedPlacement;
                        _dragStartPointerPos = evt.position;
                        _isActivelyDragging = false;
                        capturedBox.CapturePointer(evt.pointerId);
                    });

                    itemBox.RegisterCallback<ContextClickEvent>(evt => evt.StopPropagation());

                    itemBox.RegisterCallback<PointerUpEvent>(evt =>
                    {
                        if (evt.button != 0) return;
                        evt.StopPropagation();
                        if (capturedBox.HasPointerCapture(evt.pointerId))
                            capturedBox.ReleasePointer(evt.pointerId);

                        if (_inventoryMultiSelectMode)
                        {
                            _draggingPlacement = null;
                            return;
                        }

                        if (_isActivelyDragging && _draggingPlacement != null)
                        {
                            FinishActiveBagDrag(evt.position, cellStepX, cellStepY);
                            return;
                        }

                        _draggingPlacement = null;

                        // Duplo-clique rápido (<= 0.50s): equipa direto se for equipamento; usa poção, comida ou bebida direto com Modal Alert AAA (Ativado / Já Ativo / Indisponível); demais itens abrem o modal detalhado!
                        float now = Time.unscaledTime;
                        bool samePlacement = string.Equals(_lastBagClickedPlacementId, capturedPlacement.PlacementId, StringComparison.OrdinalIgnoreCase);
                        bool isDoubleClick = samePlacement && ((now - _lastBagItemClickTime) <= 0.50f || evt.clickCount >= 2);
                        _lastBagClickedPlacementId = isDoubleClick ? string.Empty : capturedPlacement.PlacementId;
                        _lastBagItemClickTime = now;

                        if (isDoubleClick && capturedDef != null)
                        {
                            if (HandleBagItemDoubleClick(capturedPlacement, evt.position))
                                return;
                        }

                        // Clique simples: alterna seleção silenciosamente (para mover por clique sem barra inferior)
                        _selectedBagPlacementId = string.Equals(_selectedBagPlacementId, capturedPlacement.PlacementId, StringComparison.OrdinalIgnoreCase)
                            ? string.Empty
                            : capturedPlacement.PlacementId;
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

            const float gridFrameChromeH = 28f;
            bool gridOverflowsHeight = cellStepY * totalRows + totalReserveH + gridFrameChromeH > bodyHeightAvail;
            if (totalRows > InventorySystem.GridRows || gridOverflowsHeight)
            {
                float maxScrollBudgetH = Mathf.Max(
                    InventorySidebarLayout.FullScreenMinCellStep * 4f,
                    bodyHeightAvail - totalReserveH - 20f);
                float clampedScrollMaxH = Mathf.Min(InventorySystem.GridRows * cellStepY + 12f, maxScrollBudgetH);
                if (totalReserveH + 22f + clampedScrollMaxH > bodyHeightAvail)
                    fillHost.style.justifyContent = Justify.FlexStart;

                var infiniteScroll = new ScrollView(ScrollViewMode.Vertical) { name = "inventory_infinite_scroll" };
                infiniteScroll.style.maxHeight = clampedScrollMaxH;
                infiniteScroll.style.width = InventorySystem.GridColumns * cellStepX + 34f;
                infiniteScroll.style.flexShrink = 1f;
                infiniteScroll.style.minHeight = InventorySidebarLayout.FullScreenMinCellStep * 2f;
                infiniteScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
                infiniteScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                infiniteScroll.Add(gridWrapper);
                gridFrame.style.flexShrink = 1f;
                gridFrame.style.minHeight = 0f;
                gridFrame.Add(infiniteScroll);
            }
            else
            {
                gridFrame.Add(gridWrapper);
            }
            fillHost.Add(gridFrame);
            fillHost.tooltip = "Clique direito no item para opções (Utilizar / Uso Rápido / Descartar) · Arraste para mover/trocar";
            root.Add(fillHost);
        }

        private static Texture2D GetBatchCheckIconTexture()
        {
            if (_cachedBatchCheckIconTex == null)
                _cachedBatchCheckIconTex = Resources.Load<Texture2D>("Textures/UI/AureaNexo/icon_aurea_check");
            return _cachedBatchCheckIconTex;
        }

        public void ToggleInventoryMultiSelectMode()
        {
            _inventoryMultiSelectMode = !_inventoryMultiSelectMode;
            CloseItemContextMenu();
            CloseInventoryTypeFilterMenu();
            HideHoverComparisonTooltip();
            CancelActiveBagDrag();
            if (!_inventoryMultiSelectMode)
            {
                _selectedBatchPlacementIds.Clear();
                DisarmBatchDeleteConfirm();
            }
            else
            {
                _selectedBagPlacementId = string.Empty;
            }
            RefreshInventoryMultiSelectToggleVisual();
            RefreshActiveTabContent();
        }

        private void ExitInventoryMultiSelectMode()
        {
            _inventoryMultiSelectMode = false;
            _selectedBatchPlacementIds.Clear();
            DisarmBatchDeleteConfirm();
            RefreshInventoryMultiSelectToggleVisual();
            RefreshActiveTabContent();
        }

        private void DisarmBatchDeleteConfirm()
        {
            _batchDeleteConfirmArmed = false;
        }

        public void SelectAllVisibleBatchItems()
        {
            if (_inventory != null && _inventory.GridPlacements != null)
            {
                var filter = GameSettingsManager.InventoryTypeFilter;
                if (filter == InventoryItemTypeFilter.Farming)
                    filter = InventoryItemTypeFilter.All;
                for (int i = 0; i < _inventory.GridPlacements.Count; i++)
                {
                    var p = _inventory.GridPlacements[i];
                    if (p == null || string.IsNullOrEmpty(p.PlacementId) || string.IsNullOrEmpty(p.ItemId) || p.Quantity <= 0)
                        continue;
                    if (InventorySystem.IsPetItem(p.ItemId) || InventorySystem.IsFarmItem(p.ItemId) || InventorySystem.IsHistoricalItem(p.ItemId))
                        continue;
                    if (InventorySystem.MatchesTypeFilter(p.ItemId, filter)
                        && ItemHoverComparisonEngine.MatchesComparisonFilter(ItemCatalog.Get(p.ItemId), _unit, _activeInventoryComparisonFilter))
                    {
                        _selectedBatchPlacementIds.Add(p.PlacementId);
                    }
                }
            }
            DisarmBatchDeleteConfirm();
            RebuildLeftContent();
        }

        public void ClearBatchSelection()
        {
            _selectedBatchPlacementIds.Clear();
            DisarmBatchDeleteConfirm();
            RebuildLeftContent();
        }

        public void ToggleBatchPlacementSelection(string placementId)
        {
            if (string.IsNullOrEmpty(placementId)) return;
            if (!_inventoryMultiSelectMode)
            {
                _inventoryMultiSelectMode = true;
                _selectedBagPlacementId = string.Empty;
                CancelActiveBagDrag();
            }
            if (!_selectedBatchPlacementIds.Add(placementId))
                _selectedBatchPlacementIds.Remove(placementId);
            DisarmBatchDeleteConfirm();
            RefreshInventoryMultiSelectToggleVisual();
            RebuildLeftContent();
        }

        private void ExecuteBatchUseSelected()
        {
            if (_batchUseInProgress || _inventory == null || _selectedBatchPlacementIds.Count == 0) return;
            _batchUseInProgress = true;
            try
            {
                DisarmBatchDeleteConfirm();
                var lang = UiLang;
                var result = InventoryMultiSelectRules.ExecuteBatchUse(
                    _selectedBatchPlacementIds,
                    _inventory,
                    (itemId, placementId) =>
                    {
                        bool ok = TryConsumeItemFromPlacement(itemId, placementId, out string msg);
                        return (ok, msg);
                    });

                var session = ResolveSession();
                if (result.PotionsUsed > 0 && session != null && ReferenceEquals(session.Inventory, _inventory))
                    session.NotifyWorldPotionUsed(result.PotionsUsed, fireStateChanged: false);
                if (result.TotalUsed > 0)
                    NotifyUnitEquipmentChanged();
                session?.NotifyStateChanged();

                string toast = InventorySortFilterLocalization.GetBatchUseResultToast(result.TotalUsed, result.TotalSkipped, lang);
                if ((result.TotalUsed == 0 || result.TotalSkipped > 0) && !string.IsNullOrEmpty(result.LastBlockReason))
                    toast = $"{toast} — {result.LastBlockReason}";
                _feedback?.ShowToast(
                    toast,
                    result.TotalUsed > 0 ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage,
                    result.TotalUsed > 0 ? 2.4f : 2.6f);
                RefreshHeaderResourceIndicators();
                RefreshActiveTabContent();
            }
            finally
            {
                _batchUseInProgress = false;
            }
        }

        private void ExecuteBatchDeleteSelected()
        {
            if (_inventory == null || _selectedBatchPlacementIds.Count == 0) return;
            if (!_batchDeleteConfirmArmed)
            {
                _batchDeleteConfirmArmed = true;
                _batchDeleteConfirmArmedAt = Time.unscaledTime;
                RebuildLeftContent();
                return;
            }
            if ((Time.unscaledTime - _batchDeleteConfirmArmedAt) < BatchDeleteConfirmMinArmSeconds)
                return;

            DisarmBatchDeleteConfirm();
            var lang = UiLang;
            var result = InventoryMultiSelectRules.ExecuteBatchDelete(_selectedBatchPlacementIds, _inventory);
            var session = ResolveSession();

            if (result.RemovedItems != null)
            {
                for (int i = 0; i < result.RemovedItems.Count; i++)
                {
                    var entry = result.RemovedItems[i];
                    if (string.IsNullOrEmpty(entry.ItemId) || entry.Quantity <= 0) continue;
                    WorldGroundDroppedItemsController.DropDiscardedItemForActiveScene(
                        entry.ItemId,
                        entry.Quantity,
                        entry.Quality,
                        session);
                }
            }

            if (result.RemovedStacks > 0)
                _selectedBagPlacementId = string.Empty;

            session?.NotifyStateChanged();
            RefreshHeaderResourceIndicators();
            _feedback?.ShowToast(
                InventorySortFilterLocalization.GetBatchDeleteResultToast(result.RemovedStacks, result.RemovedUnits, result.SkippedProtected, lang),
                result.RemovedStacks > 0 ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage,
                2.5f);
            RefreshInventoryMultiSelectToggleVisual();
            RebuildLeftContent();
        }

        private VisualElement BuildInventoryBatchActionBar(InventoryBatchSummary summary, float maxRowWidth)
        {
            var lang = UiLang;
            var bar = new VisualElement { name = "inventory_batch_action_bar" };
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.flexWrap = Wrap.Wrap;
            bar.style.justifyContent = Justify.Center;
            bar.style.alignItems = Align.Center;
            bar.style.flexShrink = 0;
            bar.style.alignSelf = Align.Center;
            bar.style.maxWidth = maxRowWidth;
            bar.style.backgroundColor = new Color(0.031f, 0.031f, 0.031f, 0.96f);
            bar.style.paddingLeft = 10f;
            bar.style.paddingRight = 10f;
            bar.style.paddingTop = 6f;
            bar.style.paddingBottom = 6f;
            bar.style.marginBottom = 6f;
            SetBorderWidth(bar.style, 1.3f);
            SetBorderColor(bar.style, new Color(1.00f, 0.827f, 0.420f, 0.48f));
            SetBorderRadius(bar.style, 6f);

            var countLbl = new Label(InventorySortFilterLocalization.GetBatchSelectedCountText(summary.SelectedSlots, summary.ProtectedSlots, lang))
            {
                name = "inventory_batch_count_label",
                pickingMode = PickingMode.Ignore
            };
            countLbl.style.fontSize = 11.5f;
            countLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            countLbl.style.color = summary.SelectedSlots > 0 ? CosmicTheme.Gold : CosmicTheme.TextBody;
            countLbl.style.whiteSpace = WhiteSpace.NoWrap;
            countLbl.style.marginRight = 10f;
            countLbl.style.marginTop = countLbl.style.marginBottom = 0f;
            countLbl.style.paddingTop = countLbl.style.paddingBottom = 0f;
            bar.Add(countLbl);

            var selectAllBtn = new Button(SelectAllVisibleBatchItems)
            {
                name = "btn_inventory_batch_select_all",
                text = InventorySortFilterLocalization.GetSelectAllVisibleLabel(lang)
            };
            PDDesignSystem.ApplyButtonStyle(selectAllBtn, PDButtonStyle.Sapphire, height: 26f);
            selectAllBtn.style.fontSize = 11f;
            selectAllBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            selectAllBtn.style.paddingLeft = 10f;
            selectAllBtn.style.paddingRight = 10f;
            selectAllBtn.style.marginTop = selectAllBtn.style.marginBottom = 0f;
            selectAllBtn.style.marginRight = 6f;
            selectAllBtn.style.whiteSpace = WhiteSpace.NoWrap;
            bar.Add(selectAllBtn);

            bool hasAnySelected = summary.SelectedSlots > 0;
            var clearBtn = new Button(ClearBatchSelection)
            {
                name = "btn_inventory_batch_clear",
                text = InventorySortFilterLocalization.GetClearSelectionLabel(lang)
            };
            PDDesignSystem.ApplyButtonStyle(clearBtn, PDButtonStyle.Neutral, height: 26f);
            clearBtn.style.fontSize = 11f;
            clearBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            clearBtn.style.paddingLeft = 10f;
            clearBtn.style.paddingRight = 10f;
            clearBtn.style.marginTop = clearBtn.style.marginBottom = 0f;
            clearBtn.style.marginRight = 8f;
            clearBtn.style.whiteSpace = WhiteSpace.NoWrap;
            clearBtn.SetEnabled(hasAnySelected);
            clearBtn.style.opacity = hasAnySelected ? 1f : 0.42f;
            bar.Add(clearBtn);

            bool canUse = summary.UsableSlots > 0;
            var useBtn = new Button(ExecuteBatchUseSelected)
            {
                name = "btn_inventory_batch_use",
                text = InventorySortFilterLocalization.GetBatchUseLabel(summary.UsableUnits, lang)
            };
            PDDesignSystem.ApplyButtonStyle(useBtn, PDButtonStyle.Gold, height: 26f);
            useBtn.style.fontSize = 11f;
            useBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            useBtn.style.paddingLeft = 10f;
            useBtn.style.paddingRight = 10f;
            useBtn.style.marginTop = useBtn.style.marginBottom = 0f;
            useBtn.style.marginRight = 6f;
            useBtn.style.whiteSpace = WhiteSpace.NoWrap;
            if (canUse)
            {
                SetBorderWidth(useBtn.style, 1.3f);
                SetBorderColor(useBtn.style, new Color(0.24f, 0.96f, 1.00f, 0.85f));
            }
            useBtn.SetEnabled(canUse);
            useBtn.style.opacity = canUse ? 1f : 0.42f;
            bar.Add(useBtn);

            bool canDelete = summary.DeletableSlots > 0;
            bool armed = _batchDeleteConfirmArmed && canDelete;
            var deleteBtn = new Button(ExecuteBatchDeleteSelected)
            {
                name = "btn_inventory_batch_delete",
                text = armed
                    ? InventorySortFilterLocalization.GetBatchDeleteConfirmLabel(summary.DeletableUnits, lang)
                    : InventorySortFilterLocalization.GetBatchDeleteLabel(summary.DeletableUnits, lang)
            };
            PDDesignSystem.ApplyButtonStyle(deleteBtn, PDButtonStyle.Danger, height: 26f);
            deleteBtn.style.fontSize = 11f;
            deleteBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            deleteBtn.style.paddingLeft = 10f;
            deleteBtn.style.paddingRight = 10f;
            deleteBtn.style.marginTop = deleteBtn.style.marginBottom = 0f;
            deleteBtn.style.whiteSpace = WhiteSpace.NoWrap;
            if (armed)
            {
                deleteBtn.style.backgroundColor = new Color(0.84f, 0.22f, 0.32f, 0.98f);
                SetBorderWidth(deleteBtn.style, 1.6f);
                SetBorderColor(deleteBtn.style, CosmicTheme.Gold);
            }
            deleteBtn.SetEnabled(canDelete);
            deleteBtn.style.opacity = canDelete ? 1f : 0.42f;
            bar.Add(deleteBtn);

            return bar;
        }

        private VisualElement BuildInventoryStatusBannerRow(
            InventoryItemTypeFilter activeTypeFilter,
            bool isFilteringByType,
            int filteredMatchCount,
            InventoryComparisonFilter activeComparisonFilter,
            bool isFilteringByComparison,
            int comparisonMatchCount,
            int totalPlacements,
            bool hasOverflowItems,
            int overflowItemQty,
            int overflowEntryCount,
            float maxRowWidth)
        {
            var lang = UiLang;
            var row = new VisualElement { name = "inventory_status_banners_row" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.justifyContent = Justify.Center;
            row.style.alignItems = Align.Center;
            row.style.flexShrink = 0;
            row.style.alignSelf = Align.Center;
            row.style.maxWidth = maxRowWidth;
            row.style.marginBottom = 6f;

            if (isFilteringByType)
            {
                bool zeroMatchesWithItems = filteredMatchCount == 0 && totalPlacements > 0;
                Color filterAccent = zeroMatchesWithItems ? CosmicTheme.Gold : CosmicTheme.Cyan;

                var filterBanner = new VisualElement { name = "inventory_active_filter_banner" };
                filterBanner.style.flexDirection = FlexDirection.Row;
                filterBanner.style.alignItems = Align.Center;
                filterBanner.style.flexShrink = 0;
                filterBanner.style.marginLeft = 4f;
                filterBanner.style.marginRight = 4f;
                filterBanner.style.marginBottom = 2f;
                filterBanner.style.paddingLeft = 10f;
                filterBanner.style.paddingRight = 6f;
                filterBanner.style.paddingTop = 3f;
                filterBanner.style.paddingBottom = 3f;
                filterBanner.style.backgroundColor = zeroMatchesWithItems
                    ? new Color(0.18f, 0.12f, 0.03f, 0.94f)
                    : new Color(0.024f, 0.024f, 0.024f, 0.94f);
                SetBorderWidth(filterBanner.style, 1.2f);
                SetBorderColor(filterBanner.style, CosmicTheme.WithAlpha(filterAccent, 0.86f));
                SetBorderRadius(filterBanner.style, 6f);

                var filterLbl = new Label(BuildActiveInventoryFilterBannerText(activeTypeFilter, filteredMatchCount, totalPlacements, lang))
                {
                    name = "inventory_active_filter_label",
                    pickingMode = PickingMode.Ignore
                };
                filterLbl.style.fontSize = 11f;
                filterLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                filterLbl.style.color = zeroMatchesWithItems ? CosmicTheme.Gold : CosmicTheme.TextTitle;
                filterLbl.style.whiteSpace = WhiteSpace.NoWrap;
                filterLbl.style.marginTop = filterLbl.style.marginBottom = 0f;
                filterLbl.style.paddingTop = filterLbl.style.paddingBottom = 0f;
                filterBanner.Add(filterLbl);

                var clearBtn = new Button(() => SelectInventoryTypeFilter(InventoryItemTypeFilter.All))
                {
                    name = "btn_inventory_clear_type_filter",
                    text = GetInventoryClearFilterButtonLabel(lang)
                };
                clearBtn.style.fontSize = 10f;
                clearBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                clearBtn.style.color = filterAccent;
                clearBtn.style.backgroundColor = new Color(0.055f, 0.055f, 0.055f, 0.96f);
                clearBtn.style.marginLeft = 8f;
                clearBtn.style.marginTop = clearBtn.style.marginBottom = 0f;
                clearBtn.style.paddingLeft = clearBtn.style.paddingRight = 8f;
                clearBtn.style.paddingTop = clearBtn.style.paddingBottom = 2f;
                clearBtn.style.whiteSpace = WhiteSpace.NoWrap;
                SetBorderWidth(clearBtn.style, 1f);
                SetBorderColor(clearBtn.style, CosmicTheme.WithAlpha(filterAccent, 0.78f));
                SetBorderRadius(clearBtn.style, 4f);
                filterBanner.Add(clearBtn);

                row.Add(filterBanner);
            }

            if (isFilteringByComparison)
            {
                bool zeroCompMatchesWithItems = comparisonMatchCount == 0 && totalPlacements > 0;
                Color compAccent = zeroCompMatchesWithItems
                    ? CosmicTheme.Gold
                    : (activeComparisonFilter == InventoryComparisonFilter.Better
                        ? new Color(0.22f, 1.00f, 0.60f, 1f)
                        : (activeComparisonFilter == InventoryComparisonFilter.Worse
                            ? new Color(1.00f, 0.30f, 0.38f, 1f)
                            : new Color(1.00f, 0.80f, 0.28f, 1f)));

                var compBanner = new VisualElement { name = "inventory_active_comparison_banner" };
                compBanner.style.flexDirection = FlexDirection.Row;
                compBanner.style.alignItems = Align.Center;
                compBanner.style.flexShrink = 0;
                compBanner.style.marginLeft = 4f;
                compBanner.style.marginRight = 4f;
                compBanner.style.marginBottom = 2f;
                compBanner.style.paddingLeft = 10f;
                compBanner.style.paddingRight = 6f;
                compBanner.style.paddingTop = 3f;
                compBanner.style.paddingBottom = 3f;
                compBanner.style.backgroundColor = zeroCompMatchesWithItems
                    ? new Color(0.18f, 0.12f, 0.03f, 0.94f)
                    : new Color(0.024f, 0.024f, 0.024f, 0.94f);
                SetBorderWidth(compBanner.style, 1.2f);
                SetBorderColor(compBanner.style, CosmicTheme.WithAlpha(compAccent, 0.86f));
                SetBorderRadius(compBanner.style, 6f);

                ItemComparisonType bannerIconType = activeComparisonFilter == InventoryComparisonFilter.Better
                    ? ItemComparisonType.Better
                    : (activeComparisonFilter == InventoryComparisonFilter.Worse
                        ? ItemComparisonType.Worse
                        : ItemComparisonType.Equal);
                Texture2D compIconTex = GetEquipCompareBadgeTexture(bannerIconType);
                if (compIconTex != null)
                {
                    var compIconImg = new Image
                    {
                        name = "inventory_active_comparison_icon",
                        image = compIconTex,
                        scaleMode = ScaleMode.ScaleToFit,
                        pickingMode = PickingMode.Ignore
                    };
                    compIconImg.style.width = 14f;
                    compIconImg.style.height = 14f;
                    compIconImg.style.marginRight = 6f;
                    compIconImg.style.flexShrink = 0;
                    compIconImg.style.backgroundColor = Color.clear;
                    compBanner.Add(compIconImg);
                }

                var compLbl = new Label(ItemComparisonLocalization.GetActiveComparisonFilterBannerText(activeComparisonFilter, comparisonMatchCount, totalPlacements, lang))
                {
                    name = "inventory_active_comparison_label",
                    pickingMode = PickingMode.Ignore
                };
                if (lang != GameLanguage.BR)
                    compLbl.userData = PreLocalizedText.Marker;
                compLbl.style.fontSize = 11f;
                compLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                compLbl.style.color = zeroCompMatchesWithItems ? CosmicTheme.Gold : compAccent;
                compLbl.style.whiteSpace = WhiteSpace.NoWrap;
                compLbl.style.marginTop = compLbl.style.marginBottom = 0f;
                compLbl.style.paddingTop = compLbl.style.paddingBottom = 0f;
                compBanner.Add(compLbl);

                var compClearBtn = new Button(() => SelectInventoryComparisonFilter(InventoryComparisonFilter.All))
                {
                    name = "btn_inventory_clear_compare_filter",
                    text = GetInventoryClearFilterButtonLabel(lang)
                };
                if (lang != GameLanguage.BR)
                    compClearBtn.userData = PreLocalizedText.Marker;
                compClearBtn.style.fontSize = 10f;
                compClearBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                compClearBtn.style.color = compAccent;
                compClearBtn.style.backgroundColor = new Color(0.08f, 0.08f, 0.08f, 0.96f);
                compClearBtn.style.marginLeft = 8f;
                compClearBtn.style.marginTop = compClearBtn.style.marginBottom = 0f;
                compClearBtn.style.paddingLeft = compClearBtn.style.paddingRight = 8f;
                compClearBtn.style.paddingTop = compClearBtn.style.paddingBottom = 2f;
                compClearBtn.style.whiteSpace = WhiteSpace.NoWrap;
                SetBorderWidth(compClearBtn.style, 1f);
                SetBorderColor(compClearBtn.style, CosmicTheme.WithAlpha(compAccent, 0.78f));
                SetBorderRadius(compClearBtn.style, 4f);
                compBanner.Add(compClearBtn);

                row.Add(compBanner);
            }

            if (hasOverflowItems)
            {
                var overflowBanner = new VisualElement { name = "inventory_overflow_warning_banner" };
                overflowBanner.style.flexDirection = FlexDirection.Row;
                overflowBanner.style.alignItems = Align.Center;
                overflowBanner.style.flexShrink = 0;
                overflowBanner.style.marginLeft = 4f;
                overflowBanner.style.marginRight = 4f;
                overflowBanner.style.marginBottom = 2f;
                overflowBanner.style.paddingLeft = 10f;
                overflowBanner.style.paddingRight = 10f;
                overflowBanner.style.paddingTop = 3f;
                overflowBanner.style.paddingBottom = 3f;
                overflowBanner.style.backgroundColor = new Color(0.20f, 0.10f, 0.03f, 0.94f);
                overflowBanner.tooltip = BuildInventoryOverflowTooltip(overflowItemQty, overflowEntryCount, lang);
                SetBorderWidth(overflowBanner.style, 1.2f);
                SetBorderColor(overflowBanner.style, new Color(1.00f, 0.68f, 0.24f, 0.88f));
                SetBorderRadius(overflowBanner.style, 6f);

                var warnIcon = CosmicUi.CreateInlineImageIcon(CosmicUi.IconUiWarningOverload, 15f, "inventory_overflow_warning_icon");
                if (warnIcon != null)
                {
                    warnIcon.style.marginRight = 6f;
                    overflowBanner.Add(warnIcon);
                }

                var overflowLbl = new Label(BuildInventoryOverflowBannerText(overflowItemQty, lang))
                {
                    name = "inventory_overflow_warning_label",
                    pickingMode = PickingMode.Ignore
                };
                overflowLbl.style.fontSize = 11f;
                overflowLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                overflowLbl.style.color = new Color(1.00f, 0.88f, 0.62f, 1f);
                overflowLbl.style.whiteSpace = WhiteSpace.NoWrap;
                overflowLbl.style.marginTop = overflowLbl.style.marginBottom = 0f;
                overflowLbl.style.paddingTop = overflowLbl.style.paddingBottom = 0f;
                overflowBanner.Add(overflowLbl);

                row.Add(overflowBanner);
            }

            return row;
        }

        private static string BuildActiveInventoryFilterBannerText(
            InventoryItemTypeFilter filter,
            int matchCount,
            int totalCount,
            GameLanguage lang)
        {
            string filterName = InventorySortFilterLocalization.GetTypeFilterLabel(filter, lang);
            bool zeroWithItems = matchCount == 0 && totalCount > 0;
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    if (zeroWithItems)
                        return totalCount == 1
                            ? $"FILTRO ATIVO: {filterName} (0) · 1 item atenuado"
                            : $"FILTRO ATIVO: {filterName} (0) · {totalCount} itens atenuados";
                    return $"FILTRO ATIVO: {filterName} ({matchCount}) · Outros itens atenuados";
                case GameLanguage.EN:
                    if (zeroWithItems)
                        return totalCount == 1
                            ? $"ACTIVE FILTER: {filterName} (0) · 1 item dimmed"
                            : $"ACTIVE FILTER: {filterName} (0) · {totalCount} items dimmed";
                    return $"ACTIVE FILTER: {filterName} ({matchCount}) · Other items dimmed";
                case GameLanguage.FR:
                    if (zeroWithItems)
                        return totalCount == 1
                            ? $"FILTRE ACTIF : {filterName} (0) · 1 objet atténué"
                            : $"FILTRE ACTIF : {filterName} (0) · {totalCount} objets atténués";
                    return $"FILTRE ACTIF : {filterName} ({matchCount}) · Autres objets atténués";
                case GameLanguage.AL:
                    if (zeroWithItems)
                        return totalCount == 1
                            ? $"AKTIVER FILTER: {filterName} (0) · 1 Gegenstand gedimmt"
                            : $"AKTIVER FILTER: {filterName} (0) · {totalCount} Gegenstände gedimmt";
                    return $"AKTIVER FILTER: {filterName} ({matchCount}) · Andere gedimmt";
                case GameLanguage.CH:
                    return zeroWithItems
                        ? $"当前筛选: {filterName} (0) · {totalCount} 件物品已变暗"
                        : $"当前筛选: {filterName} ({matchCount}) · 其他物品已变暗";
                case GameLanguage.AR:
                    return zeroWithItems
                        ? $"التصفية النشطة: {filterName} (0) · {totalCount} عناصر باهتة"
                        : $"التصفية النشطة: {filterName} ({matchCount}) · العناصر الأخرى باهتة";
                default:
                    return BuildActiveInventoryFilterBannerText(filter, matchCount, totalCount, GameLanguage.BR);
            }
        }

        private static string GetInventoryClearFilterButtonLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "MOSTRAR TODOS";
                case GameLanguage.EN: return "SHOW ALL";
                case GameLanguage.FR: return "TOUT AFFICHER";
                case GameLanguage.AL: return "ALLE ZEIGEN";
                case GameLanguage.CH: return "显示全部";
                case GameLanguage.AR: return "عرض الكل";
                default:              return "MOSTRAR TODOS";
            }
        }

        private static string BuildInventoryOverflowBannerText(int overflowQty, GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return overflowQty == 1
                        ? "Transbordo: 1 item aguardando espaço na mochila."
                        : $"Transbordo: {overflowQty} itens aguardando espaço na mochila.";
                case GameLanguage.EN:
                    return overflowQty == 1
                        ? "Overflow: 1 item waiting for bag space."
                        : $"Overflow: {overflowQty} items waiting for bag space.";
                case GameLanguage.FR:
                    return overflowQty == 1
                        ? "Surplus : 1 objet en attente de place dans le sac."
                        : $"Surplus : {overflowQty} objets en attente de place dans le sac.";
                case GameLanguage.AL:
                    return overflowQty == 1
                        ? "Überlauf: 1 Gegenstand wartet auf Platz in der Tasche."
                        : $"Überlauf: {overflowQty} Gegenstände warten auf Platz in der Tasche.";
                case GameLanguage.CH:
                    return $"暂存区: {overflowQty} 件物品等待背包空间。";
                case GameLanguage.AR:
                    return overflowQty == 1
                        ? "الفائض: عنصر واحد ينتظر مساحة في الحقيبة."
                        : $"الفائض: {overflowQty} عناصر تنتظر مساحة في الحقيبة.";
                default:
                    return BuildInventoryOverflowBannerText(overflowQty, GameLanguage.BR);
            }
        }

        private static string BuildInventoryOverflowTooltip(int overflowQty, int entryCount, GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return $"Há {overflowQty} item(ns) ({entryCount} pilha(s)) protegido(s) no transbordo. Libere espaço na grade 10×8 para que retornem automaticamente.";
                case GameLanguage.EN:
                    return $"There are {overflowQty} item(s) ({entryCount} stack(s)) safely held in overflow. Free space on the 10×8 grid so they return automatically.";
                case GameLanguage.FR:
                    return $"{overflowQty} objet(s) ({entryCount} pile(s)) en sécurité dans le surplus. Libérez de la place dans la grille 10×8 pour un retour automatique.";
                case GameLanguage.AL:
                    return $"{overflowQty} Gegenstand/Gegenstände ({entryCount} Stapel) sicher im Überlauf. Schaffe Platz im 10×8-Raster für automatische Rückkehr.";
                case GameLanguage.CH:
                    return $"暂存区安全保留了 {overflowQty} 件物品（{entryCount} 组）。腾出 10×8 背包空格后将自动取回。";
                case GameLanguage.AR:
                    return $"يوجد {overflowQty} عنصر ({entryCount} رزمة) محفوظة في الفائض. أفرغ مساحة في الشبكة 10×8 للعودة التلقائية.";
                default:
                    return BuildInventoryOverflowTooltip(overflowQty, entryCount, GameLanguage.BR);
            }
        }

        // =========================================================================
        // MENU DE CONTEXTO NO CLIQUE DIREITO (LOGO ACIMA DO MOUSE)
        // =========================================================================
        private bool TryEquipItemWithStatBanner(string itemId, out string reason, EquipmentSlot targetSlot = EquipmentSlot.None)
        {
            reason = string.Empty;
            if (_unit == null || string.IsNullOrEmpty(itemId)) return false;

            var inv = _inventory ?? ResolveSession()?.Inventory;
            if (_inventory == null && inv != null)
                _inventory = inv;
            var def = ItemCatalog.Get(itemId);
            var before = EquipStatSnapshot.Capture(_unit);
            if (!EquipmentManager.EquipItemInSlot(_unit, itemId, targetSlot, inv, out reason))
                return false;

            ResolveSession()?.SyncSquadWeaponMasteryBonuses();
            var after = EquipStatSnapshot.Capture(_unit);
            var deltas = EquipStatSnapshot.ComputeDeltas(before, after);
            if (def != null)
            {
                EquipmentEquipBannerOverlay.ShowEquipped(def, deltas);
                TriggerPedestalEnergyPulse(targetSlot != EquipmentSlot.None ? targetSlot : def.EquipSlot);
            }
            NotifyUnitEquipmentChanged();
            return true;
        }

        public static bool IsMedicalBackpackItem(ItemDefinition def)
        {
            return def != null && def.EquipSlot == EquipmentSlot.Backpack && def.BackpackTier > 0;
        }

        private MedicalBackpackState ResolveMedicalBackpack(GameSession session)
        {
            if (session != null && ReferenceEquals(session.Inventory, _inventory) && session.MedicalBackpack != null)
            {
                _backpack = session.MedicalBackpack;
                return _backpack;
            }
            return _backpack;
        }

        private bool TryEquipMedicalBackpack(string backpackItemId, out string reason)
        {
            reason = string.Empty;
            if (string.IsNullOrEmpty(backpackItemId))
            {
                reason = LocalizationCatalog.T("Mochila inválida.", "Invalid backpack.");
                return false;
            }

            var def = ItemCatalog.Get(backpackItemId);
            if (!IsMedicalBackpackItem(def))
            {
                reason = LocalizationCatalog.T(
                    "Este item não é uma Mochila de Cura válida.",
                    "This item is not a valid Healing Backpack.");
                return false;
            }

            var session = ResolveSession();
            bool useSession = session != null
                && ReferenceEquals(session.Inventory, _inventory)
                && session.MedicalBackpack != null;
            int oldTier = useSession ? session.MedicalBackpack.Tier : (_backpack != null ? _backpack.Tier : 1);

            if (useSession)
            {
                var res = session.EquipMedicalBackpack(backpackItemId);
                _backpack = session.MedicalBackpack;
                reason = res.Message;
                if (!res.Ok) return false;
            }
            else
            {
                if (_backpack == null || _inventory == null)
                {
                    reason = LocalizationCatalog.T(
                        "Mochila Médica indisponível neste contexto.",
                        "Medical Backpack is unavailable in this context.");
                    return false;
                }
                if (!_backpack.TryEquipBackpack(backpackItemId, _inventory, out reason))
                    return false;
                if (!_inventory.InfiniteBackpack)
                {
                    float weightDelta = (Math.Max(0, _backpack.Tier - 1) - Math.Max(0, oldTier - 1)) * 25f;
                    _inventory.MaxWeight = Math.Max(0f, _inventory.MaxWeight + weightDelta);
                }
            }

            _feedback?.ShowToast(reason, CombatFeedbackStyle.AchievementToast, 2.6f, ResolveItemIconForHolder(backpackItemId, _unit));
            TriggerPedestalEnergyPulse(EquipmentSlot.Backpack);
            RefreshHeaderResourceIndicators();
            NotifyUnitEquipmentChanged();
            return true;
        }

        public static bool IsPotionInventoryItem(ItemDefinition def)
        {
            if (def == null) return false;
            return PotionBuffSystem.IsBuffPotion(def.Id) || def.IsMedicalSupply;
        }

        /// <summary>
        /// Poções elegíveis para ativação imediata por duplo-clique (2×) no inventário.
        /// Mantém a Poção do Esquecimento (<c>pot_oblivion</c>) protegida no menu detalhado para evitar reset acidental de atributos.
        /// </summary>
        public static bool IsDirectDoubleClickPotion(ItemDefinition def)
        {
            return IsPotionInventoryItem(def)
                   && !string.Equals(def.Id, "pot_oblivion", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Comidas e bebidas elegíveis para consumo imediato no duplo-clique (2×) do inventário.</summary>
        public static bool IsDirectDoubleClickFoodOrDrink(ItemDefinition def)
        {
            return ConsumableAndFoodRules.IsDirectDoubleClickFoodOrDrink(def);
        }

        /// <summary>Qualquer poção elegível, suprimento médico, comida ou bebida com uso imediato no duplo-clique (2×).</summary>
        public static bool IsDirectDoubleClickConsumable(ItemDefinition def)
        {
            return ConsumableAndFoodRules.IsDirectDoubleClickConsumable(def);
        }

        public static bool IsUsableInventoryItem(ItemDefinition def)
        {
            if (def == null) return false;
            return PotionBuffSystem.IsBuffPotion(def.Id)
                   || def.IsMedicalSupply
                   || def.Category == ItemCategory.Food;
        }

        public static bool CanAssignToQuickUse(ItemDefinition def)
        {
            return IsUsableInventoryItem(def) && def.CanAssignToQuickUse;
        }

        /// <summary>
        /// Ativa uma poção do inventário diretamente no herói selecionado e exibe o Modal Alert AAA:
        /// - Se já estiver ativa (mesma poção ou categoria em vigor): NÃO consome e abre o Modal Alert de "POÇÃO JÁ ESTÁ ATIVA!".
        /// - Se ativar com sucesso: consome 1 unidade, atualiza inventário/HUD e abre o Modal de "POÇÃO ATIVADA!".
        /// - Se estiver indisponível (ex.: HP/MP no máximo ou herói caído): NÃO consome e abre o aviso correspondente.
        /// </summary>
        public bool TryUsePotionWithModal(string itemId, out PotionAlertStatus outcome)
        {
            outcome = PotionAlertStatus.Unavailable;
            if (string.IsNullOrEmpty(itemId)) return false;

            var def = ItemCatalog.Get(itemId);
            int qtyBefore = (_inventory?.GetCount(itemId) ?? 0) + (_backpack?.GetItemCount(itemId) ?? 0);

            // 1) Se já existe poção ativa do mesmo tipo/categoria no herói, bloqueia sem consumir e abre o Modal Alert!
            if (_unit != null && PotionBuffSystem.TryGetActiveSameTypeBuff(_unit, itemId, out var existingBuff))
            {
                outcome = PotionAlertStatus.AlreadyActive;
                PotionActivationAlertModal.ShowAlreadyActive(def, _unit, existingBuff, qtyBefore);
                return false;
            }

            // 2) Tenta consumir e aplicar a poção
            if (TryConsumeItem(itemId, out string msg))
            {
                var session = ResolveSession();
                if (session != null && ReferenceEquals(session.Inventory, _inventory))
                {
                    session.NotifyWorldPotionUsed(1);
                }

                if (_inventory == null || _inventory.GetCount(itemId) <= 0)
                    _selectedBagPlacementId = string.Empty;

                RefreshHeaderResourceIndicators();
                NotifyUnitEquipmentChanged();
                RebuildLeftContent();

                int qtyAfter = (_inventory?.GetCount(itemId) ?? 0) + (_backpack?.GetItemCount(itemId) ?? 0);
                ActivePotionBuff activeBuff = null;
                if (_unit != null)
                    PotionBuffSystem.TryGetActiveSameTypeBuff(_unit, itemId, out activeBuff);

                outcome = PotionAlertStatus.Activated;
                PotionActivationAlertModal.ShowActivated(def, _unit, activeBuff, msg, qtyAfter);
                return true;
            }

            // 3) Não pôde ser usada (defensivo: checa novamente se bloqueou por efeito já ativo)
            int qtyNow = (_inventory?.GetCount(itemId) ?? 0) + (_backpack?.GetItemCount(itemId) ?? 0);
            if (_unit != null && PotionBuffSystem.TryGetActiveSameTypeBuff(_unit, itemId, out var existingAfter))
            {
                outcome = PotionAlertStatus.AlreadyActive;
                PotionActivationAlertModal.ShowAlreadyActive(def, _unit, existingAfter, qtyNow);
                return false;
            }

            outcome = PotionAlertStatus.Unavailable;
            PotionActivationAlertModal.ShowUnavailable(def, _unit, msg, qtyNow);
            return false;
        }

        /// <summary>
        /// Consome imediatamente uma comida ou bebida do inventário no herói selecionado (mesma fluidez das poções no 2×):
        /// - Se consumir com sucesso: aplica Fome/Sede/HP/Escudo de Hidratação/Buff, atualiza inventário/HUD e abre o Modal AAA.
        /// - Se o buff da mesma família já estiver ativo (e herói satisfeito/hidratado): NÃO consome e abre alerta de "Já Ativo/Ativa".
        /// - Se o herói já estiver 100% satisfeito/hidratado sem ganho: NÃO consome e exibe aviso Indisponível.
        /// </summary>
        public bool TryUseFoodOrDrinkWithModal(string itemId, out PotionAlertStatus outcome)
        {
            outcome = PotionAlertStatus.Unavailable;
            if (string.IsNullOrEmpty(itemId)) return false;

            var def = ItemCatalog.Get(itemId);
            if (TryConsumeItem(itemId, out string msg))
            {
                if (_inventory == null || _inventory.GetCount(itemId) <= 0)
                    _selectedBagPlacementId = string.Empty;

                RefreshHeaderResourceIndicators();
                NotifyUnitEquipmentChanged();
                RebuildLeftContent();

                int qtyAfter = _inventory?.GetCount(itemId) ?? 0;
                ActiveFoodBuff activeFoodBuff = null;
                if (_unit != null)
                    ConsumableAndFoodRules.TryGetActiveSameFamilyFoodBuff(_unit, itemId, out activeFoodBuff);

                outcome = PotionAlertStatus.Activated;
                PotionActivationAlertModal.ShowFoodOrDrinkActivated(def, _unit, activeFoodBuff, msg, qtyAfter);
                return true;
            }

            int qtyNow = _inventory?.GetCount(itemId) ?? 0;
            if (_unit != null && _unit.IsAlive && qtyNow > 0
                && ConsumableAndFoodRules.TryGetActiveSameFamilyFoodBuff(_unit, itemId, out var existingFood))
            {
                outcome = PotionAlertStatus.AlreadyActive;
                PotionActivationAlertModal.ShowFoodOrDrinkAlreadyActive(def, _unit, existingFood, msg, qtyNow);
                return false;
            }

            outcome = PotionAlertStatus.Unavailable;
            PotionActivationAlertModal.ShowFoodOrDrinkUnavailable(def, _unit, msg, qtyNow);
            return false;
        }

        public bool HandleBagItemDoubleClick(InventoryGridPlacement placement, Vector2 pointerPos)
        {
            if (placement == null || string.IsNullOrEmpty(placement.ItemId)) return false;
            var def = ItemCatalog.Get(placement.ItemId);
            if (def == null) return false;

            if (IsMedicalBackpackItem(def))
            {
                if (TryEquipMedicalBackpack(placement.ItemId, out string bpMsg))
                {
                    _selectedBagPlacementId = string.Empty;
                    HideHoverComparisonTooltip();
                    _heroStage?.RefreshEquippedLoadout(_unit);
                    RebuildLeftContent();
                    return true;
                }
                HideHoverComparisonTooltip();
                string errMsg = string.IsNullOrEmpty(bpMsg)
                    ? LocalizationCatalog.T("Não foi possível equipar esta mochila.", "Could not equip this backpack.")
                    : bpMsg;
                PotionActivationAlertModal.ShowEquipmentActionBlocked(def, _unit, _inventory, errMsg, isUnequip: false);
                _feedback?.ShowToast(errMsg, CombatFeedbackStyle.NormalDamage, 2.4f);
                return false;
            }

            bool isEquipmentItem = def.EquipSlot != EquipmentSlot.None && def.EquipSlot != EquipmentSlot.Backpack;
            if (isEquipmentItem)
            {
                string eqMsg = string.Empty;
                EquipmentSlot quickSlot = _unit != null
                    ? EquipmentManager.ResolveQuickEquipTargetSlot(_unit, def)
                    : EquipmentSlot.None;
                if (_unit != null && TryEquipItemWithStatBanner(placement.ItemId, out eqMsg, quickSlot))
                {
                    _selectedBagPlacementId = string.Empty;
                    HideHoverComparisonTooltip();
                    _heroStage?.RefreshEquippedLoadout(_unit);
                    RebuildLeftContent();
                    return true;
                }
                HideHoverComparisonTooltip();
                string errMsg = string.IsNullOrEmpty(eqMsg)
                    ? LocalizationCatalog.T("Não foi possível equipar este item.", "Could not equip this item.")
                    : eqMsg;
                PotionActivationAlertModal.ShowEquipmentActionBlocked(def, _unit, _inventory, errMsg, isUnequip: false);
                _feedback?.ShowToast(errMsg, CombatFeedbackStyle.NormalDamage, 2.0f);
                return false;
            }

            // Duplo-clique em Poção: ativa imediatamente se não estiver ativa (abrindo modal de Poção Ativada)
            // ou abre Modal Alert avisando que já está ativa sem consumir nenhuma unidade!
            if (IsDirectDoubleClickPotion(def))
            {
                HideHoverComparisonTooltip();
                CloseItemContextMenu();
                TryUsePotionWithModal(placement.ItemId, out _);
                return true;
            }

            // Duplo-clique em Comida ou Bebida: consome imediatamente no herói selecionado (mesma fluidez da poção)!
            if (IsDirectDoubleClickFoodOrDrink(def))
            {
                HideHoverComparisonTooltip();
                CloseItemContextMenu();
                TryUseFoodOrDrinkWithModal(placement.ItemId, out _);
                return true;
            }

            // Outros itens não-equipamento (materiais, relíquias, Poção do Esquecimento): abre o modal detalhado
            HideHoverComparisonTooltip();
            _selectedBagPlacementId = placement.PlacementId;
            OpenItemContextMenuForPlacement(placement, pointerPos);
            return true;
        }

        public void OpenItemContextMenuForPlacement(InventoryGridPlacement placement, Vector2 pointerPos)
        {
            if (_overlay == null || placement == null || string.IsNullOrEmpty(placement.ItemId)) return;
            var def = ItemCatalog.Get(placement.ItemId);
            int qty = Mathf.Max(1, placement.Quantity);

            HideHoverComparisonTooltip();
            CloseInventoryRibbonDropdownMenus();
            EnsureItemContextMenuOverlay();
            _itemContextMenu.Clear();
            _itemContextLastPointerPos = pointerPos;

            Color tierCol = def != null ? GetAaaItemTitleColor(def) : CosmicTheme.Cyan;
            _itemContextAccent = tierCol;
            _itemContextMenu.MarkDirtyRepaint();

            // ── 1. CABEÇALHO COM IMAGEM GRANDE DO PRODUTO (96×96) + TÍTULO + METADADOS ──
            var hdr = new VisualElement { name = "ctx_header" };
            hdr.style.flexDirection = FlexDirection.Row;
            hdr.style.alignItems = Align.Center;
            hdr.style.marginBottom = 12;
            hdr.style.flexShrink = 0;

            Item3DInspectionStage.UiHolderContext = _unit;
            var ctxOpts = Item3DViewportOptions.CreateDefault(ContextMenu3DOwnerKey, tierCol);
            ctxOpts.Interactive = true;
            ctxOpts.ShowCompactToolbar = true;
            ctxOpts.ImageElementName = "ctx_item_image_large";
            var ctx3DViewport = def != null ? Item3DViewportFactory.TryCreateInteractive3DViewport(def, ctxOpts) : null;
            bool ctxHas3D = ctx3DViewport != null;
            float imgBoxW = ctxHas3D ? 216f : 108f;
            float imgBoxH = ctxHas3D ? 152f : 108f;

            var imgBox = new VisualElement
            {
                name = "ctx_item_image_box",
                pickingMode = ctxHas3D ? PickingMode.Position : PickingMode.Ignore
            };
            imgBox.style.width = imgBoxW;
            imgBox.style.height = imgBoxH;
            imgBox.style.marginRight = 14;
            imgBox.style.flexShrink = 0;
            imgBox.style.overflow = Overflow.Hidden;
            imgBox.style.justifyContent = Justify.Center;
            imgBox.style.alignItems = Align.Center;
            Color capturedHalo = tierCol;
            imgBox.generateVisualContent += ctx => PaintAaaShowcaseSocket(ctx.painter2D, imgBox.contentRect, capturedHalo);

            if (ctxHas3D)
            {
                imgBox.style.paddingTop = 3;
                imgBox.style.paddingBottom = 3;
                imgBox.style.paddingLeft = 3;
                imgBox.style.paddingRight = 3;
                imgBox.Add(ctx3DViewport);
            }
            else
            {
                Item3DInspectionStage.ReleaseOwnerIfExists(ContextMenu3DOwnerKey);
                Texture2D tex = ResolveItemIconTexture(placement.ItemId);
                if (tex != null)
                {
                    var ico = new Image { name = "ctx_item_image_large", image = tex, scaleMode = ScaleMode.ScaleToFit };
                    ico.style.width = 98;
                    ico.style.height = 98;
                    ico.pickingMode = PickingMode.Ignore;
                    imgBox.Add(ico);
                }
            }
            hdr.Add(imgBox);

            var titleCol = new VisualElement();
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;
            titleCol.style.minWidth = 0;

            int ctxWpnLv = (def != null && BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(def))
                ? (ResolveSession()?.WeaponEnchants?.GetEnhanceLevel(def.Id) ?? 0)
                : 0;
            bool isPetCtx = HistoricalItemRules.IsPet(def);
            string ctxDisplayName = def != null
                ? (def.IsHistorical
                    ? HistoricalInventoryLocalization.GetItemName(def, UiLang)
                    : (isPetCtx ? PetsTabLocalization.ResolveLocalizedPetDisplayName(def, UiLang) : def.Name))
                : placement.ItemId;
            string ctxNameText = def != null
                ? (ctxWpnLv > 0 ? $"{ctxDisplayName} +{ctxWpnLv}" : ctxDisplayName)
                : placement.ItemId;
            var nameLbl = new Label(ctxNameText) { name = "ctx_item_name" };
            if (def != null && (def.IsHistorical || (isPetCtx && UiLang != GameLanguage.BR)))
                nameLbl.userData = PreLocalizedText.Marker;
            nameLbl.style.fontSize = 22f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = tierCol;
            nameLbl.style.whiteSpace = WhiteSpace.Normal;
            nameLbl.style.marginBottom = 5;
            titleCol.Add(nameLbl);

            string catLabel = HistoricalInventoryLocalization.FormatEquipmentCategoryLabel(def, UiLang);
            string rarityLabel = (def != null && def.IsHistorical)
                ? HistoricalItemRules.TierLabel(UiLang)
                : (isPetCtx
                    ? PetsTabLocalization.GetRarityLabel(UiLang, def.RarityTier.ToString())
                    : (def != null ? FormatRarityPtBr(def.RarityTier) : "Comum"));
            var subMeta = new Label($"{catLabel}  ·  {rarityLabel}") { name = "ctx_item_category" };
            if (def != null && (def.IsHistorical || (isPetCtx && UiLang != GameLanguage.BR)))
                subMeta.userData = PreLocalizedText.Marker;
            subMeta.style.fontSize = 14.5f;
            subMeta.style.unityFontStyleAndWeight = FontStyle.Bold;
            subMeta.style.whiteSpace = WhiteSpace.Normal;
            subMeta.style.color = new Color(0.68f, 0.80f, 0.91f, 0.96f);
            subMeta.style.marginBottom = 5;
            titleCol.Add(subMeta);

            float totalWeight = def != null ? Mathf.Max(0f, def.Weight) * qty : 0f;
            int sellEach = def != null ? Mathf.Max(1, Mathf.RoundToInt(def.BasePrice * 0.25f)) : 1;
            string qtyPrefix = HistoricalInventoryLocalization.FormatContextMenuQtyLabel(UiLang);
            string statsMetaText;
            if (def != null && (def.IsSellProtected || isPetCtx))
            {
                if (isPetCtx)
                    statsMetaText = $"{qtyPrefix}: ×{qty}  ·  {PetsTabLocalization.GetZeroWeightSpaceBadge(UiLang)}";
                else if (def.IsHistorical)
                    statsMetaText = $"{qtyPrefix}: ×{qty}  ·  {HistoricalInventoryLocalization.GetZeroWeightZeroSpaceBadge(UiLang)}";
                else
                    statsMetaText = $"{qtyPrefix}: ×{qty}  ·  {totalWeight:F1} kg";
            }
            else
            {
                statsMetaText = $"{qtyPrefix}: ×{qty}  ·  {totalWeight:F1} kg  ·  Venda: {sellEach:N0} SOB";
            }
            var statsMeta = new Label(statsMetaText) { name = "ctx_item_meta" };
            if (def != null && (def.IsHistorical || isPetCtx))
                statsMeta.userData = PreLocalizedText.Marker;
            statsMeta.style.fontSize = 14f;
            statsMeta.style.unityFontStyleAndWeight = FontStyle.Bold;
            statsMeta.style.color = new Color(0.92f, 0.84f, 0.58f, 0.96f);
            statsMeta.style.whiteSpace = WhiteSpace.Normal;
            titleCol.Add(statsMeta);

            hdr.Add(titleCol);
            _itemContextMenu.Add(hdr);

            // Divisor dourado/ciano com entalhe central (mesma assinatura visual do 2º Print)
            _itemContextMenu.Add(BuildAaaNotchedDivider(new Color(0.90f, 0.76f, 0.36f, 0.78f), 10f));

            // Barra Personalizada CSS/Painter2D de XP & Maestria por Tipo de Arma (+0 → +17)
            var ctxMasteryCard = WeaponMasteryXpBarView.Build(ResolveSession()?.WeaponEnchants, def, WeaponMasteryBarSize.FullCard);
            if (ctxMasteryCard != null)
            {
                ctxMasteryCard.style.marginTop = 0;
                ctxMasteryCard.style.marginBottom = 10;
                _itemContextMenu.Add(ctxMasteryCard);
            }

            // ── 2. BLOCO DETALHADO: TUDO QUE O ITEM FAZ ──
            var detailsBox = new VisualElement { name = "ctx_item_details" };
            detailsBox.style.flexDirection = FlexDirection.Column;
            detailsBox.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.84f);
            SetBorderWidth(detailsBox.style, 1f);
            SetBorderColor(detailsBox.style, new Color(0.24f, 0.74f, 0.92f, 0.34f));
            SetBorderRadius(detailsBox.style, 6f);
            detailsBox.style.paddingTop = 11;
            detailsBox.style.paddingBottom = 11;
            detailsBox.style.paddingLeft = 13;
            detailsBox.style.paddingRight = 13;
            detailsBox.style.marginBottom = 14;
            detailsBox.style.flexShrink = 1;
            detailsBox.style.flexGrow = 0;
            detailsBox.style.minHeight = 96;

            var detailsHeader = new Label("✦ O QUE ESTE ITEM FAZ") { name = "ctx_details_title" };
            detailsHeader.style.fontSize = 14f;
            detailsHeader.style.letterSpacing = 1.2f;
            detailsHeader.style.flexShrink = 0;
            detailsHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            detailsHeader.style.color = new Color(0.96f, 0.84f, 0.46f, 1f);
            detailsHeader.style.marginBottom = 8;
            detailsBox.Add(detailsHeader);

            // Conteúdo longo rola dentro da moldura (nunca empurra os botões para fora)
            var detailsScroll = new ScrollView(ScrollViewMode.Vertical) { name = "ctx_item_details_scroll" };
            detailsScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            detailsScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            detailsScroll.style.flexShrink = 1;
            detailsScroll.style.flexGrow = 0;
            detailsScroll.style.minHeight = 0;
            detailsScroll.mouseWheelScrollSize = 48f;
            detailsBox.Add(detailsScroll);

            s_gemDetailsUnit = _unit; var effectLines = BuildDetailedItemEffectLines(def);
            for (int i = 0; i < effectLines.Count; i++)
            {
                var (text, color, bold) = effectLines[i];
                var lineLbl = new Label(text);
                if (ShouldMarkEffectLinePreLocalized(def, text, UiLang))
                {
                    lineLbl.userData = PreLocalizedText.Marker;
                }
                lineLbl.style.fontSize = 16f;
                lineLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lineLbl.style.color = color;
                lineLbl.style.whiteSpace = WhiteSpace.Normal;
                lineLbl.style.marginBottom = i < effectLines.Count - 1 ? 6 : 0;
                detailsScroll.Add(lineLbl);
            }

            bool isBackpackItem = IsMedicalBackpackItem(def);
            if (isBackpackItem)
            {
                var activePack = ResolveMedicalBackpack(ResolveSession());
                if (activePack != null)
                {
                    var curPackLbl = new Label(LocalizationCatalog.T(
                        $"Mochila equipada atual: Tier {activePack.Tier} ({activePack.UsedCount}/{activePack.Capacity} itens de cura).",
                        $"Currently equipped backpack: Tier {activePack.Tier} ({activePack.UsedCount}/{activePack.Capacity} healing items)."))
                    {
                        name = "ctx_backpack_current_capacity"
                    };
                    curPackLbl.style.fontSize = 15f;
                    curPackLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    curPackLbl.style.color = new Color(0.92f, 0.84f, 0.58f, 0.96f);
                    curPackLbl.style.whiteSpace = WhiteSpace.Normal;
                    curPackLbl.style.marginTop = effectLines.Count > 0 ? 7 : 0;
                    detailsScroll.Add(curPackLbl);
                }
            }

            string ctxDesc = def != null
                ? (def.IsHistorical
                    ? HistoricalInventoryLocalization.GetItemDescription(def, UiLang)
                    : (isPetCtx && UiLang != GameLanguage.BR
                        ? ResolveLocalizedPetDescription(def, UiLang)
                        : def.Description))
                : string.Empty;
            if (def != null && !string.IsNullOrWhiteSpace(ctxDesc))
            {
                bool alreadyRepeated = effectLines.Count == 1 && string.Equals(effectLines[0].Text, ctxDesc, StringComparison.OrdinalIgnoreCase);
                if (!alreadyRepeated)
                {
                    var descLbl = new Label(ctxDesc) { name = "ctx_item_description" };
                    if (def.IsHistorical || (isPetCtx && UiLang != GameLanguage.BR))
                        descLbl.userData = PreLocalizedText.Marker;
                    descLbl.style.fontSize = 15f;
                    descLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    descLbl.style.color = new Color(0.76f, 0.84f, 0.92f, 0.94f);
                    descLbl.style.whiteSpace = WhiteSpace.Normal;
                    descLbl.style.marginTop = effectLines.Count > 0 ? 9 : 0;
                    detailsScroll.Add(descLbl);
                }
            }

            _itemContextMenu.Add(detailsBox);

            // ── 3. LISTA VERTICAL COM OS 3 BOTÕES DE AÇÃO EMBAIXO ──
            var actionsList = new VisualElement { name = "ctx_actions_list" };
            actionsList.style.flexDirection = FlexDirection.Column;
            actionsList.style.flexShrink = 0;
            _itemContextHotkeyActions.Clear();

            string capturedItemId = placement.ItemId;
            ItemQuality capturedQuality = placement.Quality;
            int capturedQty = qty;
            bool isUsable = IsUsableInventoryItem(def);
            bool isEquippable = def != null && def.EquipSlot != EquipmentSlot.None && def.EquipSlot != EquipmentSlot.Backpack;
            bool isGem = def != null && GemSocketManager.IsGem(def);

            if (isBackpackItem)
            {
                int bpActionNo = 1;
                int equipPackKey = bpActionNo;
                Action equipPackAction = () =>
                {
                    CloseItemContextMenu();
                    string eqMsg = string.Empty;
                    if (TryEquipMedicalBackpack(capturedItemId, out eqMsg))
                    {
                        _selectedBagPlacementId = string.Empty;
                        _heroStage?.RefreshEquippedLoadout(_unit);
                        RebuildLeftContent();
                    }
                    else
                    {
                        string errMsg = string.IsNullOrEmpty(eqMsg)
                            ? LocalizationCatalog.T("Não foi possível equipar esta mochila.", "Could not equip this backpack.")
                            : eqMsg;
                        PotionActivationAlertModal.ShowEquipmentActionBlocked(def, _unit, _inventory, errMsg, isUnequip: false);
                        _feedback?.ShowToast(errMsg, CombatFeedbackStyle.NormalDamage, 2.4f);
                    }
                };
                var equipPackBtn = CreateCleanContextButton($"{bpActionNo++}. Equipar", "pd-ctx-btn-gold", equipPackAction, height: 50f);
                equipPackBtn.name = "ctx_btn_equip";
                StyleItemContextButton(equipPackBtn);
                equipPackBtn.style.marginBottom = 8;
                actionsList.Add(equipPackBtn);
                RegisterItemContextMenuHotkey(equipPackKey, equipPackBtn, equipPackAction);

                int discardPackKey = bpActionNo;
                Action discardPackAction = () =>
                {
                    CloseItemContextMenu();
                    if (DiscardInventoryItem(capturedItemId, 1, out string dMsg, capturedQuality))
                    {
                        _selectedBagPlacementId = string.Empty;
                        _feedback?.ShowToast(dMsg, CombatFeedbackStyle.AchievementToast, 2.2f, ResolveItemIconForHolder(capturedItemId, _unit));
                        RebuildLeftContent();
                    }
                    else
                    {
                        _feedback?.ShowToast(dMsg, CombatFeedbackStyle.NormalDamage, 2.0f);
                    }
                };
                var discardPackBtn = CreateCleanContextButton($"{bpActionNo}. Descartar", "pd-ctx-btn-crimson", discardPackAction, height: 50f);
                discardPackBtn.name = "ctx_btn_discard";
                StyleItemContextButton(discardPackBtn);
                var discardDef = ItemCatalog.Get(capturedItemId);
                if (HistoricalItemRules.CanDiscard(discardDef))
                {
                    actionsList.Add(discardPackBtn);
                    RegisterItemContextMenuHotkey(discardPackKey, discardPackBtn, discardPackAction);
                }
                else if (discardDef != null) actionsList.Add(BuildHistoricalSeal(discardDef));
            }
            else if (isEquippable)
            {
                int eqActionNo = 1;
                bool isOneHandWeapon = EquipmentManager.IsOneHandWeapon(def);
                int primaryEquipKey = eqActionNo;
                string primaryEquipLabel = isOneHandWeapon
                    ? $"{eqActionNo++}. Equipar na Mão Direita"
                    : $"{eqActionNo++}. Equipar";
                EquipmentSlot primaryEquipSlot = isOneHandWeapon ? EquipmentSlot.Weapon : EquipmentSlot.None;

                // 1. Equipar (Mão Direita para armas de 1 mão; slot padrão para os demais)
                Action primaryEquipAction = () =>
                {
                    CloseItemContextMenu();
                    string eqMsg = string.Empty;
                    if (_unit != null && TryEquipItemWithStatBanner(capturedItemId, out eqMsg, primaryEquipSlot))
                    {
                        _selectedBagPlacementId = string.Empty;
                        _heroStage?.RefreshEquippedLoadout(_unit);
                        RebuildLeftContent();
                    }
                    else
                    {
                        string errMsg = string.IsNullOrEmpty(eqMsg)
                            ? LocalizationCatalog.T("Não foi possível equipar este item.", "Could not equip this item.")
                            : eqMsg;
                        PotionActivationAlertModal.ShowEquipmentActionBlocked(def, _unit, _inventory, errMsg, isUnequip: false);
                        _feedback?.ShowToast(errMsg, CombatFeedbackStyle.NormalDamage, 2.0f);
                    }
                };
                var equipBtn = CreateCleanContextButton(primaryEquipLabel, "pd-ctx-btn-gold", primaryEquipAction, height: 50f);
                equipBtn.name = "ctx_btn_equip";
                StyleItemContextButton(equipBtn);
                equipBtn.style.marginBottom = 8;
                actionsList.Add(equipBtn);
                RegisterItemContextMenuHotkey(primaryEquipKey, equipBtn, primaryEquipAction);

                // 2. Equipar na Mão Esquerda — sempre visível para TODA arma de 1 mão!
                if (_unit != null && isOneHandWeapon)
                {
                    bool canOffhand = EquipmentManager.CanEquipInSlot(_unit, def, EquipmentSlot.Shield, out string offhandRejectReason);
                    int offhandEquipKey = eqActionNo;
                    Action offhandEquipAction = () =>
                    {
                        CloseItemContextMenu();
                        string eqMsg = string.Empty;
                        if (_unit != null && TryEquipItemWithStatBanner(capturedItemId, out eqMsg, EquipmentSlot.Shield))
                        {
                            _selectedBagPlacementId = string.Empty;
                            _heroStage?.RefreshEquippedLoadout(_unit);
                            RebuildLeftContent();
                        }
                        else
                        {
                            string errMsg = string.IsNullOrEmpty(eqMsg)
                                ? LocalizationCatalog.T("Não foi possível equipar na Mão Esquerda.", "Could not equip in Left Hand.")
                                : eqMsg;
                            PotionActivationAlertModal.ShowEquipmentActionBlocked(def, _unit, _inventory, errMsg, isUnequip: false);
                            _feedback?.ShowToast(errMsg, CombatFeedbackStyle.NormalDamage, 2.4f);
                        }
                    };
                    var equipOffhandBtn = CreateCleanContextButton($"{eqActionNo++}. Equipar na Mão Esquerda", "pd-ctx-btn-cyan", offhandEquipAction, height: 50f);
                    equipOffhandBtn.name = "ctx_btn_equip_offhand";
                    StyleItemContextButton(equipOffhandBtn);
                    if (!canOffhand && !string.IsNullOrEmpty(offhandRejectReason))
                        equipOffhandBtn.tooltip = offhandRejectReason;
                    equipOffhandBtn.style.marginBottom = 8;
                    actionsList.Add(equipOffhandBtn);
                    RegisterItemContextMenuHotkey(offhandEquipKey, equipOffhandBtn, offhandEquipAction);
                }

                // 2. Evolução de armas/escudos é exclusiva na oficina do Anão Ferreiro (aviso não clicável)
                if (BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(def))
                {
                    var hintLang = UiLang;
                    var dwarfOnlyHint = new Label(PlanetDiscover.Core.Story.ShipDwarfWorkshopTutorialCatalog.GetDwarfOnlyUpgradeHint(hintLang))
                    {
                        name = "ctx_hint_upgrade_dwarf_only",
                        pickingMode = PickingMode.Ignore,
                        userData = PreLocalizedText.Marker
                    };
                    dwarfOnlyHint.style.fontSize = 13.5f;
                    dwarfOnlyHint.style.unityFontStyleAndWeight = FontStyle.Normal;
                    dwarfOnlyHint.style.color = new Color(0.84f, 0.72f, 0.44f, 0.92f);
                    dwarfOnlyHint.style.backgroundColor = new Color(0.06f, 0.06f, 0.06f, 0.94f);
                    SetBorderWidth(dwarfOnlyHint.style, 1f);
                    SetBorderColor(dwarfOnlyHint.style, new Color(0.68f, 0.54f, 0.28f, 0.48f));
                    SetBorderRadius(dwarfOnlyHint.style, 6f);
                    dwarfOnlyHint.style.unityTextAlign = TextAnchor.MiddleCenter;
                    dwarfOnlyHint.style.whiteSpace = WhiteSpace.Normal;
                    dwarfOnlyHint.style.paddingTop = 8;
                    dwarfOnlyHint.style.paddingBottom = 8;
                    dwarfOnlyHint.style.paddingLeft = 12;
                    dwarfOnlyHint.style.paddingRight = 12;
                    dwarfOnlyHint.style.marginBottom = 8;
                    dwarfOnlyHint.style.flexShrink = 0;
                    if (hintLang == GameLanguage.CH || hintLang == GameLanguage.AR)
                        dwarfOnlyHint.style.letterSpacing = 0f;
                    actionsList.Add(dwarfOnlyHint);
                }

                // Ver na Aba Equipamentos
                int inspectKey = eqActionNo;
                Action inspectAction = () =>
                {
                    CloseItemContextMenu();
                    if (def != null)
                        _selectedEquipSlot = def.EquipSlot;
                    _equipFilterBySlot = true;
                    _equipSlotDrawerOpen = true;
                    SelectTab(CharacterModalTab.Equipment);
                };
                var inspectBtn = CreateCleanContextButton($"{eqActionNo++}. Ver na Aba Equip.", "pd-ctx-btn-cyan", inspectAction, height: 50f);
                inspectBtn.name = "ctx_btn_inspect_equip";
                StyleItemContextButton(inspectBtn);
                inspectBtn.style.marginBottom = 8;
                actionsList.Add(inspectBtn);
                RegisterItemContextMenuHotkey(inspectKey, inspectBtn, inspectAction);

                // Descartar (cai fisicamente em 3D no chão do mapa atual; limpo ao sair do mapa)
                int discardKey = eqActionNo;
                Action discardAction = () =>
                {
                    CloseItemContextMenu();
                    if (DiscardInventoryItem(capturedItemId, 1, out string dMsg, capturedQuality))
                    {
                        _selectedBagPlacementId = string.Empty;
                        _feedback?.ShowToast(dMsg, CombatFeedbackStyle.AchievementToast, 2.2f, ResolveItemIconForHolder(capturedItemId, _unit));
                        RebuildLeftContent();
                    }
                    else
                    {
                        _feedback?.ShowToast(dMsg, CombatFeedbackStyle.NormalDamage, 2.0f);
                    }
                };
                var discardBtn = CreateCleanContextButton($"{eqActionNo}. Descartar", "pd-ctx-btn-crimson", discardAction, height: 50f);
                discardBtn.name = "ctx_btn_discard";
                StyleItemContextButton(discardBtn);
                var discardDef = ItemCatalog.Get(capturedItemId);
                if (HistoricalItemRules.CanDiscard(discardDef))
                {
                    actionsList.Add(discardBtn);
                    RegisterItemContextMenuHotkey(discardKey, discardBtn, discardAction);
                }
                else if (discardDef != null) actionsList.Add(BuildHistoricalSeal(discardDef)); // histórico/Pet: sem "Descartar"
            }
            else
            {
                // Só mostra ações válidas: itens não utilizáveis (relíquias, materiais, espólios) NÃO exibem Utilizar/Uso Rápido apagados.
                int actionNo = 1;
                if (isUsable || isGem)
                {
                // 1º Utilizar (consumíveis/poções/comida usam direto; gemas abrem encaixe)
                int useKey = actionNo;
                string btn1Label = isGem ? $"{actionNo}. Encaixar Gema" : $"{actionNo}. Utilizar";
                actionNo++;
                Action useAction = () =>
                {
                    CloseItemContextMenu();
                    if (isUsable)
                    {
                        if (IsPotionInventoryItem(def))
                        {
                            TryUsePotionWithModal(capturedItemId, out _);
                        }
                        else if (IsDirectDoubleClickFoodOrDrink(def))
                        {
                            TryUseFoodOrDrinkWithModal(capturedItemId, out _);
                        }
                        else if (TryConsumeItem(capturedItemId, out string msg))
                        {
                            _selectedBagPlacementId = string.Empty;
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 2.2f, ResolveItemIconForHolder(capturedItemId, _unit));
                            RebuildLeftContent();
                        }
                        else
                        {
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.0f);
                        }
                    }
                    else if (isGem)
                    {
                        _selectedGemIdForSocket = capturedItemId;
                        _equipShowGemsSubView = true;
                        SelectTab(CharacterModalTab.Equipment);
                    }
                    else
                    {
                        string hintMsg = BuildNonUsableActionHint(def);
                        _feedback?.ShowToast(hintMsg, CombatFeedbackStyle.NormalDamage, 2.4f);
                    }
                };
                var useBtn = CreateCleanContextButton(btn1Label, "pd-ctx-btn-gold", useAction, height: 50f);
                useBtn.name = "ctx_btn_use";
                StyleItemContextButton(useBtn);
                useBtn.style.marginBottom = 8;
                actionsList.Add(useBtn);
                RegisterItemContextMenuHotkey(useKey, useBtn, useAction);
                }

                // 2º Uso Rápido (abre seletor de slot R/T/G/V mostrando ocupados e aviso de substituição)
                if (CanAssignToQuickUse(def))
                {
                int quickKey = actionNo;
                Action quickAction = () =>
                {
                    CloseItemContextMenu();
                    OpenQuickUseSlotPicker(capturedItemId);
                };
                var quickBtn = CreateCleanContextButton($"{actionNo}. Uso Rápido", "pd-ctx-btn-cyan", quickAction, height: 50f);
                quickBtn.name = "ctx_btn_quick_use";
                StyleItemContextButton(quickBtn);
                quickBtn.style.marginBottom = 8;
                actionsList.Add(quickBtn);
                RegisterItemContextMenuHotkey(quickKey, quickBtn, quickAction);
                actionNo++;
                }

                // Descartar (cai fisicamente em 3D no chão do mapa atual; limpo ao sair do mapa)
                int discardKey = actionNo;
                string singleDiscardLabel = capturedQty > 1 ? $"{actionNo}. Descartar (1x)" : $"{actionNo}. Descartar";
                Action discardAction = () =>
                {
                    CloseItemContextMenu();
                    if (DiscardInventoryItem(capturedItemId, 1, out string dMsg, capturedQuality))
                    {
                        _selectedBagPlacementId = string.Empty;
                        _feedback?.ShowToast(dMsg, CombatFeedbackStyle.AchievementToast, 2.2f, ResolveItemIconForHolder(capturedItemId, _unit));
                        RebuildLeftContent();
                    }
                    else
                    {
                        _feedback?.ShowToast(dMsg, CombatFeedbackStyle.NormalDamage, 2.0f);
                    }
                };
                var discardBtn = CreateCleanContextButton(singleDiscardLabel, "pd-ctx-btn-crimson", discardAction, height: 50f);
                discardBtn.name = "ctx_btn_discard";
                StyleItemContextButton(discardBtn);
                var discardDef = ItemCatalog.Get(capturedItemId);
                if (HistoricalItemRules.CanDiscard(discardDef))
                {
                    if (capturedQty > 1)
                        discardBtn.style.marginBottom = 8;
                    actionsList.Add(discardBtn);
                    RegisterItemContextMenuHotkey(discardKey, discardBtn, discardAction);

                    if (capturedQty > 1)
                    {
                        int discardStackKey = actionNo + 1;
                        Action discardStackAction = () =>
                        {
                            CloseItemContextMenu();
                            if (DiscardInventoryItem(capturedItemId, capturedQty, out string dMsg, capturedQuality))
                            {
                                _selectedBagPlacementId = string.Empty;
                                _feedback?.ShowToast(dMsg, CombatFeedbackStyle.AchievementToast, 2.2f, ResolveItemIconForHolder(capturedItemId, _unit));
                                RebuildLeftContent();
                            }
                            else
                            {
                                _feedback?.ShowToast(dMsg, CombatFeedbackStyle.NormalDamage, 2.0f);
                            }
                        };
                        var discardStackBtn = CreateCleanContextButton($"{actionNo + 1}. Descartar Pilha (×{capturedQty})", "pd-ctx-btn-crimson", discardStackAction, height: 46f);
                        discardStackBtn.name = "ctx_btn_discard_stack";
                        StyleItemContextButton(discardStackBtn);
                        actionsList.Add(discardStackBtn);
                        RegisterItemContextMenuHotkey(discardStackKey, discardStackBtn, discardStackAction);
                    }
                }
                else if (discardDef != null) actionsList.Add(BuildHistoricalSeal(discardDef)); // histórico/Pet: sem "Descartar"
            }

            _itemContextMenu.Add(actionsList);

            _itemContextBackdrop.style.display = DisplayStyle.Flex;
            _itemContextMenu.style.display = DisplayStyle.Flex;
            _itemContextBackdrop.BringToFront();
            _itemContextMenu.BringToFront();
            PlanetDiscover.Presentation.Input.UIInputBlocker.SetModalOpen(ItemContextMenuModalOwnerId, true);
            var priorFocused = _overlay.panel?.focusController?.focusedElement;
            if (priorFocused != null && priorFocused != _itemContextMenu)
                priorFocused.Blur();
            _itemContextMenu.Focus();

            PositionItemContextMenu(pointerPos);
        }

        private void RegisterItemContextMenuHotkey(int keyNumber, Button button, Action invokeAction)
        {
            if (button == null || invokeAction == null) return;
            _itemContextHotkeyActions.Add(new ItemContextMenuHotkeyEntry(keyNumber, button, invokeAction));
        }

        public bool TryTriggerItemContextMenuHotkey(int keyNumber)
        {
            if (!IsItemContextMenuOpen) return false;

            bool found = false;
            ItemContextMenuHotkeyEntry entry = default;
            if (ItemContextMenuHotkeyRules.TryResolveActionIndex(keyNumber, _itemContextHotkeyActions.Count, out int idx)
                && idx >= 0 && idx < _itemContextHotkeyActions.Count
                && _itemContextHotkeyActions[idx].KeyNumber == keyNumber)
            {
                entry = _itemContextHotkeyActions[idx];
                found = true;
            }
            else
            {
                for (int i = 0; i < _itemContextHotkeyActions.Count; i++)
                {
                    if (_itemContextHotkeyActions[i].KeyNumber == keyNumber)
                    {
                        entry = _itemContextHotkeyActions[i];
                        found = true;
                        break;
                    }
                }
            }

            if (!found) return false;

            if (entry.Button == null
                || !entry.Button.enabledSelf
                || !entry.Button.enabledInHierarchy
                || !entry.Button.visible
                || entry.Button.resolvedStyle.display == DisplayStyle.None)
            {
                return false;
            }

            _subModalClosedFrame = Time.frameCount;
            PlanetDiscover.Presentation.Input.UIInputBlocker.SwallowPointer();
            entry.InvokeAction?.Invoke();
            return true;
        }

        private void HandleItemContextMenuHotkeyInput(UnityEngine.InputSystem.Keyboard kb)
        {
            if (kb == null || _itemContextHotkeyActions.Count == 0) return;
            if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed
                || kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed
                || kb.leftAltKey.isPressed || kb.rightAltKey.isPressed)
                return;

            for (int i = 0; i < ItemContextMenuDigitKeys.Length; i++)
            {
                if (PlanetDiscover.Presentation.Input.GameInputBindings.KeyWasPressed(kb, ItemContextMenuDigitKeys[i]))
                {
                    TryTriggerItemContextMenuHotkey(i + 1);
                    return;
                }
            }
        }

        public void CloseItemContextMenu()
        {
            _itemContextHotkeyActions.Clear();
            PlanetDiscover.Presentation.Input.UIInputBlocker.SetModalOpen(ItemContextMenuModalOwnerId, false);
            if (_itemContextMenu != null && _overlay?.panel?.focusController?.focusedElement == _itemContextMenu)
                _itemContextMenu.Blur();
            if (_itemContextBackdrop != null) _itemContextBackdrop.style.display = DisplayStyle.None;
            if (_itemContextMenu != null) _itemContextMenu.style.display = DisplayStyle.None;
            Item3DInspectionStage.ReleaseOwnerIfExists(ContextMenu3DOwnerKey);
        }

        private void EnsureItemContextMenuOverlay()
        {
            if (_itemContextBackdrop == null)
            {
                _itemContextBackdrop = new VisualElement { name = "inventory_item_context_backdrop" };
                _itemContextBackdrop.style.position = Position.Absolute;
                _itemContextBackdrop.style.left = 0;
                _itemContextBackdrop.style.top = 0;
                _itemContextBackdrop.style.right = 0;
                _itemContextBackdrop.style.bottom = 0;
                _itemContextBackdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.42f);
                _itemContextBackdrop.style.display = DisplayStyle.None;
                _itemContextBackdrop.RegisterCallback<PointerDownEvent>(evt =>
                {
                    CloseItemContextMenu();
                    evt.StopPropagation();
                });
                _overlay.Add(_itemContextBackdrop);
            }

            if (_itemContextMenu == null)
            {
                _itemContextMenu = new VisualElement { name = "inventory_item_context_menu" };
                _itemContextMenu.focusable = true;
                _itemContextMenu.tabIndex = -1;
                _itemContextMenu.style.position = Position.Absolute;
                _itemContextMenu.style.width = ItemContextMenuWidthFor(1920f);
                _itemContextMenu.style.minWidth = 360;
                _itemContextMenu.style.flexDirection = FlexDirection.Column;
                _itemContextMenu.style.display = DisplayStyle.None;
                _itemContextMenu.style.paddingTop = 24;
                _itemContextMenu.style.paddingBottom = 24;
                _itemContextMenu.style.paddingLeft = 24;
                _itemContextMenu.style.paddingRight = 24;
                _itemContextMenu.generateVisualContent += ctx =>
                    PaintAaaCosmicCardFrame(ctx.painter2D, BorderBoxOf(_itemContextMenu), _itemContextAccent);
                _itemContextMenu.RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    _itemContextMenu.MarkDirtyRepaint();
                    if (IsItemContextMenuOpen)
                        PositionItemContextMenu(_itemContextLastPointerPos);
                });
                _overlay.Add(_itemContextMenu);
            }
        }

        /// <summary>
        /// Retângulo da caixa inteira (borda a borda) do elemento. <c>contentRect</c> NÃO serve para pintar a moldura:
        /// ele desconta o padding mas o Painter2D desenha a partir do canto da caixa, então a moldura ficava menor que o
        /// conteúdo e os botões vazavam para fora dela.
        /// </summary>
        private static Rect BorderBoxOf(VisualElement ve)
        {
            return ve == null ? default : new Rect(0f, 0f, ve.layout.width, ve.layout.height);
        }

        /// <summary>Largura responsiva do modal de item (em unidades do painel 1920x1080 ScaleWithScreenSize).</summary>
        public static float ItemContextMenuWidthFor(float overlayW)
        {
            return Mathf.Clamp(overlayW * 0.27f, 400f, 580f);
        }

        /// <summary>Altura máxima do modal: nunca ultrapassa a tela (margem de 16 px em cima/embaixo).</summary>
        public static float ItemContextMenuMaxHeightFor(float overlayH)
        {
            return Mathf.Max(260f, overlayH - 32f);
        }

        private Button CreateCleanContextButton(string text, string variantClass, Action onClick, float height = 50f)
        {
            var b = new Button(() =>
            {
                if (!IsItemContextMenuOpen) return;
                onClick?.Invoke();
            }) { text = string.Empty };
            b.AddToClassList("pd-ctx-btn");
            if (!string.IsNullOrEmpty(variantClass))
                b.AddToClassList(variantClass);
            b.style.height = height;
            b.style.flexShrink = 0;

            var lbl = new Label(text) { name = "BtnLabel", pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = 18.5f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.letterSpacing = 0.6f;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.flexShrink = 1;
            lbl.style.marginTop = lbl.style.marginBottom = 0;
            lbl.style.paddingTop = lbl.style.paddingBottom = 0;
            b.Add(lbl);
            return b;
        }

        private static void StyleItemContextButton(Button b)
        {
            if (b == null) return;
            b.style.flexShrink = 0;
            b.style.paddingLeft = b.style.paddingRight = 16;
            var lbl = b.Q<Label>("BtnLabel");
            if (lbl == null) return;
            lbl.style.fontSize = 18.5f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.letterSpacing = 0.6f;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.flexShrink = 1;
        }

        private void PositionItemContextMenu(Vector2 pointerPos)
        {
            if (_itemContextMenu == null || _overlay == null) return;
            Vector2 local = _overlay.WorldToLocal(pointerPos);
            float overlayW = _overlay.layout.width > 100f ? _overlay.layout.width : 1920f;
            float overlayH = _overlay.layout.height > 100f ? _overlay.layout.height : 1080f;

            float menuW = Mathf.Min(ItemContextMenuWidthFor(overlayW), overlayW - 28f);
            float maxH = ItemContextMenuMaxHeightFor(overlayH);
            if (!Mathf.Approximately(_itemContextMenu.style.width.value.value, menuW) || _itemContextMenu.style.width.value.unit != LengthUnit.Pixel)
                _itemContextMenu.style.width = menuW;
            _itemContextMenu.style.maxHeight = maxH;
            float menuH = _itemContextMenu.layout.height > 80f ? Mathf.Min(_itemContextMenu.layout.height, maxH) : Mathf.Min(520f, maxH);

            // Posiciona próximo ao cursor sem jamais vazar para fora da tela
            float x = local.x + 14f;
            if (x + menuW > overlayW - 14f)
                x = local.x - menuW - 14f;
            x = Mathf.Clamp(x, 14f, Mathf.Max(14f, overlayW - menuW - 14f));

            float y = local.y - menuH * 0.45f;
            y = Mathf.Clamp(y, 14f, Mathf.Max(14f, overlayH - menuH - 14f));
            _itemContextMenu.style.left = x;
            _itemContextMenu.style.top = y;
        }

        private static string FormatItemCategoryPtBr(ItemDefinition def)
        {
            if (def == null) return "Item";
            if (GemSocketManager.IsGem(def)) return "Gema de Encaixe";
            if (EquipmentManager.IsOneHandWeapon(def)) return "Arma 1 Mão (Dir. / Esq.)";
            if (def.EquipSlot != EquipmentSlot.None)
                return EquipmentManager.GetSlotDisplayName(def.EquipSlot);
            if (TryFormatSpecializedItemCategoryPtBr(def, out string specCat))
                return specCat;
            switch (def.Category)
            {
                case ItemCategory.Consumable:    return PotionBuffSystem.IsBuffPotion(def.Id) ? "Elixir / Poção de Buff" : "Poção / Consumível";
                case ItemCategory.Food:
                    if (def.IsDrink)
                        return def.IsSpecialFood ? "Bebida Especial" : $"Bebida ({DrinkAndHydrationSystem.GetBeverageKindLabel(def.BeverageKind, english: false)})";
                    return def.IsSpecialFood ? "Refeição Especial" : "Alimento";
                case ItemCategory.Seed:          return "Semente Agrícola";
                case ItemCategory.Crop:          return "Colheita Orgânica";
                case ItemCategory.AnimalProduct: return "Produto Animal";
                case ItemCategory.Ore:           return "Minério / Metal";
                case ItemCategory.MonsterDrop:   return "Espólio de Monstro";
                case ItemCategory.ShipPart:      return "Componente de Nave";
                case ItemCategory.Equipment:     return "Equipamento";
                default:                         return "Recurso";
            }
        }

        private static string FormatRarityPtBr(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Rare:           return "Raro";
                case EquipmentRarityTier.Epic:           return "Épico";
                case EquipmentRarityTier.Legendary:      return "Lendário";
                case EquipmentRarityTier.UltraLegendary: return "Ultra Lendário";
                case EquipmentRarityTier.Unique:         return "Único";
                case EquipmentRarityTier.BossUnique:     return BossUniqueItemRules.TierLabelPt;
                default:                                 return "Comum";
            }
        }

        /// <summary>Selo da camada HISTÓRICO / ÚNICO (ou do Pet) + "Não pode ser vendido ou descartado".</summary>
        private static VisualElement BuildHistoricalSeal(ItemDefinition def)
        {
            GameLanguage lang = UiLang;
            var rose = new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            var gold = new Color(HistoricalItemRules.AccentR, HistoricalItemRules.AccentG, HistoricalItemRules.AccentB, 1f);
            var seal = new VisualElement { name = "item_historical_seal", pickingMode = PickingMode.Ignore };
            seal.style.flexDirection = FlexDirection.Row;
            seal.style.flexWrap = Wrap.Wrap;
            seal.style.alignItems = Align.Center;
            seal.style.marginTop = 3;
            seal.style.marginBottom = 2;
            if (def != null && def.IsHistorical)
            {
                var tag = new Label("◆ " + HistoricalItemRules.TierLabel(lang))
                {
                    name = "item_historical_tier",
                    pickingMode = PickingMode.Ignore,
                    userData = PreLocalizedText.Marker
                };
                tag.style.fontSize = 11f;
                tag.style.unityFontStyleAndWeight = FontStyle.Bold;
                tag.style.color = rose;
                tag.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 1f);
                tag.style.paddingLeft = 6; tag.style.paddingRight = 6; tag.style.paddingTop = 1; tag.style.paddingBottom = 1;
                tag.style.marginRight = 6;
                SetBorderWidth(tag.style, 1f);
                SetBorderColor(tag.style, gold);
                SetBorderRadius(tag.style, 4f);
                seal.Add(tag);
            }
            var note = new Label(HistoricalInventoryLocalization.GetHistoricalSealLockTag(lang) + " " + HistoricalItemRules.NoSellNote(lang))
            {
                name = "item_historical_note",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            note.style.fontSize = 10.5f;
            note.style.color = gold;
            seal.Add(note);
            return seal;
        }

        private static Color GetAaaItemTitleColor(ItemDefinition def)
        {
            if (def == null) return new Color(0.24f, 0.86f, 1.00f, 1f);
            if (def.IsHistorical) return new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            if (def.RarityTier >= EquipmentRarityTier.Epic)
                return CosmicTheme.RarityColor(def.RarityTier);
            if (def.EquipSlot != EquipmentSlot.None && def.EquipSlot != EquipmentSlot.Backpack)
                return new Color(0.24f, 0.86f, 1.00f, 1f);
            if (def.Category == ItemCategory.Consumable || def.Category == ItemCategory.Food)
                return new Color(0.32f, 0.90f, 1.00f, 1f);
            return CosmicTheme.RarityColor(def.RarityTier);
        }

        private static string BuildNonUsableActionHint(ItemDefinition def)
        {
            if (def == null) return "Este item não pode ser usado diretamente da mochila.";
            if (TryBuildSpecializedNonUsableHint(def, out string specHint))
                return specHint;
            if (!string.IsNullOrEmpty(def.PlantsCropId))
                return $"{def.Name} é uma semente — plante nos canteiros da Base Principal.";
            if (def.EquipSlot == EquipmentSlot.Backpack)
                return $"{def.Name} expande a Mochila Médica automaticamente ao ser equipada.";
            if (def.Category == ItemCategory.ShipPart)
                return $"{def.Name} é um componente de Nave — instale no Hangar / Console da Nave.";
            return $"{def.Name} é um recurso de criação — use na Forja, Alquimia ou venda em lojas.";
        }

        private static string LocalizedColon(GameLanguage lang)
        {
            if (lang == GameLanguage.FR) return " : ";
            if (lang == GameLanguage.CH) return "：";
            return ": ";
        }

        private static string PickPetDetailLang(
            GameLanguage lang,
            string br,
            string pt,
            string en,
            string fr,
            string al,
            string ch,
            string ar)
        {
            switch (lang)
            {
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default:              return br;
            }
        }

        private static bool ShouldMarkEffectLinePreLocalized(ItemDefinition def, string text, GameLanguage lang)
        {
            if (def == null || string.IsNullOrEmpty(text))
                return false;
            if (def.IsHistorical && (text[0] == '★' || DestinyCrystalGems.IsDestinyCrystal(def.Id)))
                return true;
            if (HistoricalItemRules.IsPet(def) && lang != GameLanguage.BR)
                return true;
            return false;
        }

        private static string ResolveLocalizedPetDescription(ItemDefinition def, GameLanguage lang)
        {
            if (def == null)
                return string.Empty;
            if (lang == GameLanguage.BR)
                return def.Description ?? string.Empty;

            string raw = def.Description;
            if (!string.IsNullOrWhiteSpace(raw))
            {
                string translated = MultiLanguageTextCatalog.Translate(raw, lang);
                if (!string.IsNullOrWhiteSpace(translated)
                    && (lang == GameLanguage.PT || !string.Equals(translated, raw, StringComparison.Ordinal)))
                    return translated;
            }

            var passive = PetPassiveEffectsSystem.GetForPet(def.Id);
            if (passive != null)
            {
                string pName = PetsTabLocalization.GetPassiveName(def.Id, lang, passive.NamePt);
                string pDesc = PetsTabLocalization.GetPassiveDescription(def.Id, lang, passive.DescriptionPt);
                if (!string.IsNullOrWhiteSpace(pName) && !string.IsNullOrWhiteSpace(pDesc))
                    return $"{pName}{LocalizedColon(lang)}{pDesc}";
                if (!string.IsNullOrWhiteSpace(pDesc))
                    return pDesc;
                if (!string.IsNullOrWhiteSpace(pName))
                    return pName;
            }

            if (!string.IsNullOrWhiteSpace(def.SpecialEffect))
            {
                string eff = MultiLanguageTextCatalog.Translate(def.SpecialEffect, lang);
                if (!string.IsNullOrWhiteSpace(eff))
                    return eff;
            }

            return raw ?? string.Empty;
        }

        private static string ResolveLocalizedPetPassiveLine(ItemDefinition def, GameLanguage lang)
        {
            if (def == null)
                return string.Empty;

            string passiveTitle = PetsTabLocalization.GetPassiveSectionTitle(lang);
            string colon = LocalizedColon(lang);
            var passive = PetPassiveEffectsSystem.GetForPet(def.Id);
            if (passive != null)
            {
                string pName = PetsTabLocalization.GetPassiveName(def.Id, lang, passive.NamePt);
                string pDesc = PetsTabLocalization.GetPassiveDescription(def.Id, lang, passive.DescriptionPt);
                if (!string.IsNullOrWhiteSpace(pName) && !string.IsNullOrWhiteSpace(pDesc))
                    return $"★ {passiveTitle}{colon}{pName} — {pDesc}";
                if (!string.IsNullOrWhiteSpace(pDesc))
                    return $"★ {passiveTitle}{colon}{pDesc}";
                if (!string.IsNullOrWhiteSpace(pName))
                    return $"★ {passiveTitle}{colon}{pName}";
            }

            if (!string.IsNullOrEmpty(def.UniqueArmorAbilityName))
            {
                string abName = lang == GameLanguage.BR
                    ? def.UniqueArmorAbilityName
                    : MultiLanguageTextCatalog.Translate(def.UniqueArmorAbilityName, lang);
                if (!string.IsNullOrWhiteSpace(abName))
                    return $"★ {passiveTitle}{colon}{abName}";
            }

            if (!string.IsNullOrEmpty(def.SpecialEffect))
            {
                string spEff = lang == GameLanguage.BR
                    ? def.SpecialEffect
                    : MultiLanguageTextCatalog.Translate(def.SpecialEffect, lang);
                if (!string.IsNullOrWhiteSpace(spEff))
                    return $"★ {passiveTitle}{colon}{spEff}";
            }

            return string.Empty;
        }

        private static string ResolveLocalizedPetTooltipNote(
            ItemDefinition def,
            ItemHoverComparisonReport report,
            GameLanguage lang)
        {
            if (def == null)
                return string.Empty;

            string rawDesc = def.Description ?? string.Empty;
            string rawIntro = rawDesc;
            int passiveTagIdx = rawDesc.IndexOf(" Passiva ", StringComparison.Ordinal);
            if (passiveTagIdx > 0)
                rawIntro = rawDesc.Substring(0, passiveTagIdx).Trim();
            else if (rawDesc.StartsWith("Passiva ", StringComparison.Ordinal))
                rawIntro = string.Empty;

            string locIntro = string.IsNullOrWhiteSpace(rawIntro)
                ? string.Empty
                : (lang == GameLanguage.BR ? rawIntro : MultiLanguageTextCatalog.Translate(rawIntro, lang));

            string locPassive = ResolveLocalizedPetPassiveLine(def, lang);

            if (!string.IsNullOrEmpty(locIntro) && !string.IsNullOrEmpty(locPassive)
                && !string.Equals(locIntro, locPassive, StringComparison.OrdinalIgnoreCase))
            {
                return $"{locIntro}\n{locPassive}";
            }

            if (!string.IsNullOrEmpty(locPassive))
                return locPassive;

            if (!string.IsNullOrEmpty(locIntro))
                return locIntro;

            string fallback = report != null && !string.IsNullOrEmpty(report.PassiveOrEffectNote)
                ? report.PassiveOrEffectNote
                : def.SpecialEffect;
            if (string.IsNullOrWhiteSpace(fallback))
                return string.Empty;

            return lang == GameLanguage.BR ? fallback : MultiLanguageTextCatalog.Translate(fallback, lang);
        }

        private static string BuildLocalizedPetShortBonusText(ItemDefinition def, GameLanguage lang)
        {
            return BuildLocalizedPetShortBonusText(def, lang, UniqueWeaponScalingSystem.MaxCharacterLevel);
        }

        private static string BuildLocalizedPetShortBonusText(ItemDefinition def, GameLanguage lang, int holderLevel)
        {
            if (def == null) return string.Empty;
            var parts = new List<string>(10);
            void AddInt(string key, int val)
            {
                if (val == 0) return;
                string lbl = PetsTabLocalization.GetStatShortLabel(lang, key);
                string num = val > 0
                    ? "+" + val.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : val.ToString(System.Globalization.CultureInfo.InvariantCulture);
                parts.Add($"{lbl} {num}");
            }
            void AddPct(string key, float ratio)
            {
                if (ratio <= 0.0001f) return;
                string lbl = PetsTabLocalization.GetStatShortLabel(lang, key);
                string pct = (ratio * 100f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                parts.Add($"{lbl} +{pct}%");
            }

            AddInt("ATK", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusAtk, holderLevel));
            AddInt("MAG", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMag, holderLevel));
            AddInt("DEF", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusDef, holderLevel));
            AddInt("MDEF", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMDef, holderLevel));
            AddInt("VEL", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusSpeed, holderLevel));
            AddInt("HP", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMaxHp, holderLevel));
            AddInt("MP", UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMaxMp, holderLevel));
            AddPct("CRIT", UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusCritChance, holderLevel));
            AddPct("ACC", UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusHitChance, holderLevel));
            AddInt("RANGE", def.BonusRange);

            return string.Join("  ", parts);
        }

        private static string ResolveLocalizedGemName(string gemId, GameLanguage lang)
        {
            if (string.IsNullOrWhiteSpace(gemId))
                return string.Empty;

            string clean = gemId.Trim();
            if (GemSocketManager.TryParseGemId(clean, out GemFamily fam, out int tier))
            {
                string famName;
                switch (fam)
                {
                    case GemFamily.Rubi:
                        famName = PickPetDetailLang(lang, "Rubi", "Rubi", "Ruby", "Rubis", "Rubin", "红宝石", "ياقوت");
                        break;
                    case GemFamily.Safira:
                        famName = PickPetDetailLang(lang, "Safira", "Safira", "Sapphire", "Saphir", "Saphir", "蓝宝石", "ياقوت أزرق");
                        break;
                    case GemFamily.Esmeralda:
                        famName = PickPetDetailLang(lang, "Esmeralda", "Esmeralda", "Emerald", "Émeraude", "Smaragd", "祖母绿", "زمرد");
                        break;
                    case GemFamily.Diamante:
                        famName = PickPetDetailLang(lang, "Diamante", "Diamante", "Diamond", "Diamant", "Diamant", "钻石", "ألماس");
                        break;
                    case GemFamily.Ametista:
                        famName = PickPetDetailLang(lang, "Ametista", "Ametista", "Amethyst", "Améthyste", "Amethyst", "紫水晶", "جمشت");
                        break;
                    default:
                        famName = PickPetDetailLang(lang, "Opala", "Opala", "Opal", "Opale", "Opal", "蛋白石", "أوبال");
                        break;
                }
                return $"{famName} T{tier}";
            }

            string rawName = ItemCatalog.Get(clean)?.Name ?? clean;
            return lang == GameLanguage.BR ? rawName : MultiLanguageTextCatalog.Translate(rawName, lang);
        }

        private static void AppendLocalizedPetGemSocketDetailLines(
            List<(string Text, Color Color, bool Bold)> lines,
            ItemDefinition def,
            Color cosmicCol,
            Color neutral,
            GameLanguage lang)
        {
            if (lines == null || def == null || def.GemSlots <= 0)
                return;

            string gemsTitle = PetsTabLocalization.GetGemsSectionTitle(lang);
            string colon = LocalizedColon(lang);
            string equippedId = s_gemDetailsUnit != null
                ? EquipmentManager.GetEquippedItemId(s_gemDetailsUnit, EquipmentSlot.Pet)
                : null;
            bool isEquippedOnUnit = !string.IsNullOrWhiteSpace(equippedId)
                && string.Equals(equippedId.Trim(), def.Id, StringComparison.OrdinalIgnoreCase);

            if (!isEquippedOnUnit)
            {
                string summary = PetsTabLocalization.GetSlotSummaryTag(lang, def.GemSlots);
                lines.Add(($"◆ {gemsTitle}{colon}{summary}", cosmicCol, false));
                return;
            }

            var views = GemSocketRules.GetSocketViews(s_gemDetailsUnit, EquipmentSlot.Pet);
            var parts = new List<string>(views.Count);
            int filled = 0;
            string emptyTok = PickPetDetailLang(lang, "vazio", "vazio", "empty", "vide", "leer", "空", "فارغ");
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                if (v == null) continue;
                if (!v.Unlocked)
                    parts.Add(PetsTabLocalization.GetLevelShortBadge(lang, v.UnlockLevel));
                else if (v.IsEmpty)
                    parts.Add("◇ " + emptyTok);
                else
                {
                    filled++;
                    parts.Add("◆ " + ResolveLocalizedGemName(v.GemItemId, lang));
                }
            }

            lines.Add(($"◆ {gemsTitle} ({filled}/{views.Count}){colon}{string.Join(" · ", parts)}", cosmicCol, true));
            if (filled > 0)
            {
                string manageHint = PickPetDetailLang(
                    lang,
                    "▸ Gerencie as gemas na aba Pets ou Equipamentos.",
                    "▸ Gira as gemas no separador Pets ou Equipamentos.",
                    "▸ Manage gems in the Pets or Equipment tab.",
                    "▸ Gérez les gemmes dans l'onglet Familiers ou Équipement.",
                    "▸ Verwalte Edelsteine im Begleiter- oder Ausrüstungs-Tab.",
                    "▸ 可在宠物或装备标签页中管理宝石。",
                    "▸ أدر الأحجار في تبويب المرافقين أو العتاد.");
                lines.Add((manageHint, neutral, false));
            }
        }

        private static List<(string Text, Color Color, bool Bold)> BuildDetailedItemEffectLines(ItemDefinition def)
        {
            var lines = new List<(string Text, Color Color, bool Bold)>(8);
            if (def == null) return lines;

            Color healCol   = new Color(0.30f, 0.96f, 0.62f, 1f);
            Color manaCol   = new Color(0.36f, 0.86f, 1.00f, 1f);
            Color goldCol   = new Color(0.98f, 0.84f, 0.42f, 1f);
            Color buffCol   = new Color(0.96f, 0.72f, 0.34f, 1f);
            Color cosmicCol = new Color(0.84f, 0.66f, 1.00f, 1f);
            Color neutral   = new Color(0.86f, 0.92f, 0.97f, 1f);

            // 1. Poções de Vida Escalonadas (T1..T6 com cura contínua % HP + % MP)
            var healSpec = CombatEarlyGameBalanceSystem.GetHealingPotionSpec(def.Id);
            if (healSpec != null)
            {
                lines.Add(($"Cura Contínua: +{healSpec.HealPercentPerSecond * 100f:0.#}% HP Máx./s por {healSpec.DurationSeconds:0}s (Total: +{healSpec.TotalPercentRestored * 100f:0}% HP)", healCol, true));
                if (healSpec.ManaPercentPerSecond > 0f)
                    lines.Add(($"✦ Mana Contínua: +{healSpec.ManaPercentPerSecond * 100f:0.##}% MP Máx./s por {healSpec.ManaDurationSeconds:0}s (Total: +{healSpec.TotalManaPercentRestored * 100f:0.#}% MP)", manaCol, true));
            }

            // 2. Restauração instantânea direta no ItemDefinition
            if (def.HealHp > 0 && healSpec == null)
                lines.Add(($"Recupera +{def.HealHp} de Vida (HP) instantaneamente", healCol, true));
            if (def.RestoreMp > 0)
                lines.Add(($"✦ Recupera +{def.RestoreMp} de Mana (MP) instantaneamente", manaCol, true));
            if (def.CtBoost > 0f)
                lines.Add(($"Acelera a barra de turno em +{(int)Mathf.Round(def.CtBoost * 100f)}% CT", goldCol, true));

            // 3. Poções de Buff / Elixires registrados no PotionBuffSystem
            var buffDef = PotionBuffSystem.Get(def.Id);
            if (buffDef != null)
            {
                if (buffDef.InstantHealHp > 0 && def.HealHp <= 0)
                    lines.Add(($"Cura instantânea: +{buffDef.InstantHealHp} HP", healCol, true));
                if (buffDef.InstantRestoreMp > 0 && def.RestoreMp <= 0)
                    lines.Add(($"✦ Mana instantânea: +{buffDef.InstantRestoreMp} MP", manaCol, true));
                if (buffDef.InstantCtBoost > 0f && def.CtBoost <= 0f)
                    lines.Add(($"Impulso de Turno: +{(int)Mathf.Round(buffDef.InstantCtBoost * 100f)}% CT", goldCol, true));
                if (buffDef.CleanseAllDebuffs)
                    lines.Add(("✦ Purifica imediatamente todos os efeitos negativos (Debuffs)", manaCol, true));
                if (buffDef.CanReviveDowned)
                    lines.Add(("★ Pode ressuscitar aliado caído em combate", goldCol, true));

                if (buffDef.BonusAtkFlat > 0 || buffDef.BonusAtkPercent > 0f)
                    lines.Add(($"✦ Ataque (ATQ): {(buffDef.BonusAtkFlat > 0 ? $"+{buffDef.BonusAtkFlat} " : "")}{(buffDef.BonusAtkPercent > 0f ? $"(+{buffDef.BonusAtkPercent * 100f:0}%)" : "")}".Trim(), buffCol, true));
                if (buffDef.BonusMagFlat > 0 || buffDef.BonusMagPercent > 0f)
                    lines.Add(($"✦ Magia (MAG): {(buffDef.BonusMagFlat > 0 ? $"+{buffDef.BonusMagFlat} " : "")}{(buffDef.BonusMagPercent > 0f ? $"(+{buffDef.BonusMagPercent * 100f:0}%)" : "")}".Trim(), cosmicCol, true));
                if (buffDef.BonusDefFlat > 0 || buffDef.DamageReductionPct > 0f)
                    lines.Add(($"Defesa: {(buffDef.BonusDefFlat > 0 ? $"+{buffDef.BonusDefFlat} DEF " : "")}{(buffDef.DamageReductionPct > 0f ? $"(-{buffDef.DamageReductionPct * 100f:0}% dano recebido)" : "")}".Trim(), manaCol, true));
                if (buffDef.BonusSpeedFlat > 0 || buffDef.BonusHastePct > 0f)
                    lines.Add(($"Velocidade: {(buffDef.BonusSpeedFlat > 0 ? $"+{buffDef.BonusSpeedFlat} VEL " : "")}{(buffDef.BonusHastePct > 0f ? $"(+{buffDef.BonusHastePct * 100f:0}% Aceleração)" : "")}".Trim(), goldCol, true));
                if (buffDef.BonusMoveRange > 0)
                    lines.Add(($"▸ Alcance de Movimento: +{buffDef.BonusMoveRange} célula(s)", neutral, false));
                if (buffDef.BonusMaxHp > 0)
                    lines.Add(($"Vida Máxima Temporária: +{buffDef.BonusMaxHp} HP", healCol, true));
                if (buffDef.BonusMaxMp > 0)
                    lines.Add(($"✦ Mana Máxima Temporária: +{buffDef.BonusMaxMp} MP", manaCol, true));
                if (buffDef.BonusCritChance > 0f || buffDef.BonusCritDamage > 0f || buffDef.BonusHitChance > 0f)
                {
                    var parts = new List<string>(3);
                    if (buffDef.BonusCritChance > 0f) parts.Add($"+{buffDef.BonusCritChance * 100f:0}% Crítico");
                    if (buffDef.BonusCritDamage > 0f) parts.Add($"+{buffDef.BonusCritDamage * 100f:0}% Dano Crítico");
                    if (buffDef.BonusHitChance > 0f)  parts.Add($"+{buffDef.BonusHitChance * 100f:0}% Precisão");
                    lines.Add(($"● Precisão Tática: {string.Join(" · ", parts)}", goldCol, true));
                }
                if (buffDef.RegenHpPercentPerSecond > 0f)
                    lines.Add(($"Regeneração: +{buffDef.RegenHpPercentPerSecond * 100f:0.#}% HP Máx./s", healCol, true));
                else if (buffDef.RegenHpPerSecond > 0f)
                    lines.Add(($"Regeneração: +{buffDef.RegenHpPerSecond:0.#} HP/s", healCol, true));
                if (buffDef.GrantsDebuffImmunity)
                    lines.Add(("Imunidade total a efeitos negativos enquanto ativo", manaCol, true));
                if (buffDef.XpMultiplierBonus > 0f)
                    lines.Add(($"★ Bônus de Experiência: +{buffDef.XpMultiplierBonus * 100f:0}% XP", goldCol, true));
                if (buffDef.JpMultiplierBonus > 0f)
                    lines.Add(($"★ Bônus de Pontos de Classe: +{buffDef.JpMultiplierBonus * 100f:0}% JP", goldCol, true));
                if (buffDef.GoldMultiplierBonus > 0f)
                    lines.Add(($"★ Bônus de SOB: +{buffDef.GoldMultiplierBonus * 100f:0}%", goldCol, true));
                if (buffDef.CrystalDustMultiplierBonus > 0f)
                    lines.Add(($"★ Bônus de Pó de Estrela: +{buffDef.CrystalDustMultiplierBonus * 100f:0}%", cosmicCol, true));

                if (buffDef.DurationSeconds > 0f)
                    lines.Add(($"Duração: {PotionBuffSystem.FormatDurationLabel(buffDef.DurationSeconds)}", neutral, false));
            }

            // 4. Alimentos, Bebidas & Sobrevivência (Fome & Sede)
            SurvivalNeedsSystem.ResolveNutritionValues(def, out float restoreHunger, out float restoreThirst);
            if (restoreHunger > 0.5f)
                lines.Add(($"★ Nutrição: +{restoreHunger:0} Fome (evita morte por inanição)", new Color(0.98f, 0.68f, 0.24f, 1f), true));
            if (restoreThirst > 0.5f)
                lines.Add(($"✦ Hidratação: +{restoreThirst:0} Sede (evita morte por desidratação)", new Color(0.24f, 0.88f, 1.00f, 1f), true));

            if (def.IsDrink)
            {
                DrinkAndHydrationSystem.ResolveHydrationShield(def, out float shRed, out float shHrs);
                if (shRed > 0.001f && shHrs > 0.1f)
                    lines.Add(($"Escudo de Hidratação: -{(int)Math.Round(shRed * 100f)}% drenagem de Sede por {shHrs:0}h (+1 VEL · +4% Acerto)", new Color(0.32f, 0.96f, 1.00f, 1f), true));
                if (def.CtBoost > 0.5f)
                    lines.Add(($"Impulso Estimulante: +{def.CtBoost:0}% CT imediato", goldCol, true));
                string cleanseTxt = DrinkAndHydrationSystem.GetCleanseModeSummary(def.DrinkCleanse, english: false);
                if (!string.IsNullOrEmpty(cleanseTxt))
                    lines.Add(($"✦ Purificação: {cleanseTxt}", healCol, true));
            }

            if (def.Category == ItemCategory.Food)
            {
                var foodParts = new List<string>(8);
                if (def.BuffAtk > 0) foodParts.Add($"+{def.BuffAtk} ATQ");
                if (def.BuffMag > 0) foodParts.Add($"+{def.BuffMag} MAG");
                if (def.BuffDef > 0) foodParts.Add($"+{def.BuffDef} DEF");
                if (def.BuffSpeed > 0) foodParts.Add($"+{def.BuffSpeed} VEL");
                if (def.BuffMaxHp > 0) foodParts.Add($"+{def.BuffMaxHp} HP Máx.");
                if (def.BuffMaxMp > 0) foodParts.Add($"+{def.BuffMaxMp} MP Máx.");
                if (def.BuffCritChance > 0f) foodParts.Add($"+{def.BuffCritChance * 100f:0}% Crít.");
                if (def.BuffHitChance > 0f) foodParts.Add($"+{def.BuffHitChance * 100f:0}% Prec.");
                if (foodParts.Count > 0)
                {
                    string buffPrefix = def.IsDrink ? "★ Buff de Bebida (empilha com comida):" : "★ Buff Alimentar:";
                    lines.Add(($"{buffPrefix} {string.Join(" · ", foodParts)}", def.IsDrink ? manaCol : buffCol, true));
                }
                if (def.BuffDurationSeconds > 0f)
                    lines.Add(($"Duração: {PotionBuffSystem.FormatDurationLabel(def.BuffDurationSeconds)}", neutral, false));
            }

            // 5. Gemas de Encaixe
            if (GemSocketManager.IsGem(def))
            {
                if (GemSocketManager.TryParseGemId(def.Id, out GemFamily fam, out int tier))
                    lines.Add(($"Família {GemSocketCatalog.GetFamilyDisplayName(fam)} · Grau {tier}", cosmicCol, true));
                string bonusSummary = BuildItemShortBonusText(def);
                if (!string.IsNullOrEmpty(bonusSummary))
                    lines.Add(($"✦ Bônus ao Encaixar: {bonusSummary}", goldCol, true));
                lines.Add(("▸ Encaixe em armas/armaduras na aba Equipamentos (+ Gemas) ou funda na Forja.", neutral, false));
            }

            // 6. Sementes
            if (!string.IsNullOrEmpty(def.PlantsCropId))
            {
                var cropDef = ItemCatalog.Get(ResolveCropItemId(def.PlantsCropId));
                string cropName = cropDef != null ? cropDef.Name : def.PlantsCropId;
                lines.Add(($"✦ Cultivo: produz '{cropName}' nos canteiros da Base Principal.", healCol, true));
            }

            // 7. Mochila Médica
            if (def.EquipSlot == EquipmentSlot.Backpack && def.BackpackCapacity > 0)
            {
                lines.Add(($"✦ Expande a Mochila Médica para {def.BackpackCapacity} unidades (Tier {def.BackpackTier}).", manaCol, true));
                int weightBonus = Math.Max(0, def.BackpackTier - 1) * 25;
                if (weightBonus > 0)
                    lines.Add(($"+{weightBonus} kg de capacidade máxima de peso na bolsa.", goldCol, true));
            }

            // 8. Equipamento aberto pelo clique direito
            if (def.EquipSlot != EquipmentSlot.None && def.EquipSlot != EquipmentSlot.Backpack)
            {
                bool isPet = HistoricalItemRules.IsPet(def);
                GameLanguage lang = UiLang;
                int holderLevel = s_gemDetailsUnit != null ? s_gemDetailsUnit.Level : UniqueWeaponScalingSystem.MaxCharacterLevel;
                if (isPet && lang != GameLanguage.BR)
                {
                    string petBonusSummary = BuildLocalizedPetShortBonusText(def, lang, holderLevel);
                    if (!string.IsNullOrEmpty(petBonusSummary))
                        lines.Add(($"✦ {PetsTabLocalization.GetStatsSectionTitle(lang)}{LocalizedColon(lang)}{petBonusSummary}", manaCol, true));

                    string petPassiveLine = ResolveLocalizedPetPassiveLine(def, lang);
                    if (!string.IsNullOrEmpty(petPassiveLine))
                        lines.Add((petPassiveLine, goldCol, true));

                    AppendLocalizedPetGemSocketDetailLines(lines, def, cosmicCol, neutral, lang);
                }
                else
                {
                    string bonusSummary = BuildItemShortBonusText(def, holderLevel);
                    if (!string.IsNullOrEmpty(bonusSummary))
                        lines.Add(($"✦ Atributos: {bonusSummary}", manaCol, true));
                    if (!string.IsNullOrEmpty(def.UniqueArmorAbilityName))
                        lines.Add(($"★ Passiva Única: {def.UniqueArmorAbilityName}", goldCol, true));
                    else if (isPet)
                    {
                        string petPassiveLine = ResolveLocalizedPetPassiveLine(def, GameLanguage.BR);
                        if (!string.IsNullOrEmpty(petPassiveLine))
                            lines.Add((petPassiveLine, goldCol, true));
                    }
                    else if (!string.IsNullOrEmpty(def.SpecialEffect))
                    {
                        string spEff = def.IsHistorical
                            ? HistoricalInventoryLocalization.GetItemSpecialEffect(def, UiLang)
                            : def.SpecialEffect;
                        if (!string.IsNullOrEmpty(spEff))
                            lines.Add((def.IsHistorical ? $"★ {spEff}" : $"★ Efeito Especial: {spEff}", goldCol, true));
                    }
                    var setPrev = ArmorSetEvaluator.BuildCandidatePreview(s_gemDetailsUnit, def);
                    if (setPrev != null)
                    {
                        lines.Add(($"◆ {setPrev.SetName} · {setPrev.ArchetypeLabelPt} ({setPrev.CurrentPieces}/{setPrev.TotalPieces})", goldCol, true));
                        lines.Add(($"(2 peças): {setPrev.TwoPiece.SummaryPt}", setPrev.CurrentPieces >= 2 ? healCol : neutral, setPrev.CurrentPieces >= 2));
                        lines.Add(($"(3 peças): {setPrev.ThreePiece.SummaryPt}", setPrev.CurrentPieces >= 3 ? healCol : neutral, setPrev.CurrentPieces >= 3));
                        lines.Add(($"(5 peças): {setPrev.FivePiece.SummaryPt}", setPrev.CurrentPieces >= 5 ? goldCol : neutral, setPrev.CurrentPieces >= 5));
                    }
                    AppendGemSocketDetailLines(lines, def, cosmicCol, neutral); // encaixes reais (GemSockets.cs)
                }
            }

            if (def.IsMedicalSupply)
            {
                string medLine = def.CanAssignToQuickUse
                    ? "+ Compatível com a Mochila Médica e a Barra de Uso Rápido."
                    : "+ Uso exclusivo no Inventário ou na aba Atributos (sem Uso Rápido).";
                lines.Add((medLine, new Color(0.62f, 0.88f, 0.98f, 0.92f), false));
            }

            if (DestinyCrystalGems.IsDestinyCrystal(def.Id))
            {
                string[] crystalEffects = HistoricalInventoryLocalization.GetCrystalEffectLines(def.Id, UiLang);
                for (int i = 0; i < crystalEffects.Length; i++)
                    lines.Add(($"✦ {crystalEffects[i]}", goldCol, true));
            }

            if (lines.Count == 0 && string.IsNullOrWhiteSpace(def.Description))
            {
                if (HistoricalItemRules.IsPet(def) && UiLang != GameLanguage.BR)
                    lines.Add((PetsTabLocalization.GetMetaWeightSpaceLine(UiLang), neutral, false));
                else
                    lines.Add(("Item de exploração — útil para criação, comércio ou missões.", neutral, false));
            }

            return lines;
        }

        public bool AttachItemToQuickUseMenu(string itemId, out string message)
        {
            var def = ItemCatalog.Get(itemId);
            string displayName = def != null ? def.Name : itemId;
            if (!CanAssignToQuickUse(def))
            {
                message = $"{displayName} não pode ser anexado ao Uso Rápido.";
                return false;
            }

            bool assignedAny = false;
            string boundKey = "";

            var sideDocks = UnityEngine.Object.FindObjectsByType<HudSideItemsDock>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < sideDocks.Length; i++)
            {
                if (sideDocks[i] != null && sideDocks[i].AssignToQuickUse(itemId, out _, out string k))
                {
                    assignedAny = true;
                    if (string.IsNullOrEmpty(boundKey)) boundKey = k;
                }
            }

            var quickBars = UnityEngine.Object.FindObjectsByType<HudConsumableQuickBar>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < quickBars.Length; i++)
            {
                if (quickBars[i] != null && quickBars[i].AssignToQuickUse(itemId, out _, out string k))
                {
                    assignedAny = true;
                    if (string.IsNullOrEmpty(boundKey)) boundKey = k;
                }
            }

            if (assignedAny)
            {
                message = string.IsNullOrEmpty(boundKey)
                    ? $"{displayName} anexado ao menu de Uso Rápido!"
                    : $"{displayName} anexado ao Uso Rápido [{boundKey}]!";
                return true;
            }

            message = $"{displayName} marcado para Uso Rápido (sem barra rápida ativa nesta cena).";
            return false;
        }

        private VisualElement _quickUseSlotPickerBackdrop;
        public bool IsQuickUseSlotPickerOpen => _quickUseSlotPickerBackdrop != null && _quickUseSlotPickerBackdrop.parent != null;

        public void CloseQuickUseSlotPicker()
        {
            if (_quickUseSlotPickerBackdrop != null)
            {
                _quickUseSlotPickerBackdrop.RemoveFromHierarchy();
                _quickUseSlotPickerBackdrop = null;
            }
        }

        private readonly struct QuickUseSlotSnapshot
        {
            public readonly int Index;
            public readonly string Keycap;
            public readonly string ItemId;
            public readonly int Count;

            public QuickUseSlotSnapshot(int index, string keycap, string itemId, int count)
            {
                Index = index;
                Keycap = keycap;
                ItemId = itemId;
                Count = count;
            }
        }

        private List<QuickUseSlotSnapshot> ResolveCurrentQuickUseSlots()
        {
            int slotCount = HudConsumableQuickBar.SlotCount;
            var result = new List<QuickUseSlotSnapshot>(slotCount);

            HudSideItemsDock activeSideDock = null;
            var sideDocks = UnityEngine.Object.FindObjectsByType<HudSideItemsDock>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < sideDocks.Length; i++)
            {
                if (sideDocks[i] != null)
                {
                    activeSideDock = sideDocks[i];
                    break;
                }
            }

            HudConsumableQuickBar activeQuickBar = null;
            if (activeSideDock == null)
            {
                var quickBars = UnityEngine.Object.FindObjectsByType<HudConsumableQuickBar>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < quickBars.Length; i++)
                {
                    if (quickBars[i] != null)
                    {
                        activeQuickBar = quickBars[i];
                        break;
                    }
                }
            }

            for (int i = 0; i < slotCount; i++)
            {
                string keycap = activeSideDock != null
                    ? HudSideItemsDock.KeycapFor(i)
                    : (i < HudConsumableQuickBar.DefaultKeycaps.Length ? HudConsumableQuickBar.DefaultKeycaps[i] : (i + 1).ToString());
                string curId = activeSideDock != null
                    ? activeSideDock.ItemAt(i)
                    : (activeQuickBar != null ? activeQuickBar.ItemIdAt(i) : null);
                int count = (!string.IsNullOrEmpty(curId) && _session != null)
                    ? HudConsumableQuickBar.CountOf(_session, curId)
                    : (!string.IsNullOrEmpty(curId) && _inventory != null ? _inventory.GetCount(curId) : 0);
                if (count <= 0) curId = null;
                result.Add(new QuickUseSlotSnapshot(i, keycap, curId, count));
            }
            return result;
        }

        public bool AttachItemToQuickUseSlot(string itemId, int slotIndex, out string replacedItemId, out string keycap, out string message)
        {
            replacedItemId = "";
            keycap = "";
            var def = ItemCatalog.Get(itemId);
            string displayName = def != null ? def.Name : itemId;
            bool pt = GemUiPt;
            if (!pt && !string.IsNullOrEmpty(displayName))
                displayName = PlanetDiscover.Core.EnglishTextCatalog.Translate(displayName);

            if (!CanAssignToQuickUse(def))
            {
                message = pt
                    ? $"{displayName} não pode ser anexado ao Uso Rápido."
                    : $"{displayName} cannot be assigned to Quick Use.";
                return false;
            }

            bool assignedAny = false;
            string boundKey = "";
            string firstReplaced = "";

            var sideDocks = UnityEngine.Object.FindObjectsByType<HudSideItemsDock>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < sideDocks.Length; i++)
            {
                if (sideDocks[i] != null && sideDocks[i].AssignSlot(slotIndex, itemId, out string rep, out string k))
                {
                    assignedAny = true;
                    if (string.IsNullOrEmpty(boundKey)) boundKey = k;
                    if (string.IsNullOrEmpty(firstReplaced) && !string.IsNullOrEmpty(rep)) firstReplaced = rep;
                }
            }

            var quickBars = UnityEngine.Object.FindObjectsByType<HudConsumableQuickBar>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < quickBars.Length; i++)
            {
                if (quickBars[i] != null)
                {
                    string prev = quickBars[i].ItemIdAt(slotIndex);
                    if (string.IsNullOrEmpty(firstReplaced) && !string.IsNullOrEmpty(prev) && !string.Equals(prev, itemId, StringComparison.OrdinalIgnoreCase))
                        firstReplaced = prev;
                    quickBars[i].AssignSlot(slotIndex, itemId);
                    assignedAny = true;
                    if (string.IsNullOrEmpty(boundKey))
                        boundKey = slotIndex >= 0 && slotIndex < HudConsumableQuickBar.DefaultKeycaps.Length
                            ? HudConsumableQuickBar.DefaultKeycaps[slotIndex]
                            : (slotIndex + 1).ToString();
                }
            }

            replacedItemId = firstReplaced;
            keycap = boundKey;

            if (assignedAny)
            {
                if (!string.IsNullOrEmpty(firstReplaced))
                {
                    var repDef = ItemCatalog.Get(firstReplaced);
                    string repName = repDef != null ? repDef.Name : firstReplaced;
                    if (!pt && !string.IsNullOrEmpty(repName))
                        repName = PlanetDiscover.Core.EnglishTextCatalog.Translate(repName);
                    message = pt
                        ? $"{displayName} colocado em [{boundKey}] (substituiu {repName})."
                        : $"{displayName} assigned to [{boundKey}] (replaced {repName}).";
                }
                else
                {
                    message = pt
                        ? $"{displayName} colocado no slot [{boundKey}]!"
                        : $"{displayName} assigned to slot [{boundKey}]!";
                }
                return true;
            }

            message = pt
                ? $"{displayName} marcado para Uso Rápido (sem barra rápida ativa nesta cena)."
                : $"{displayName} marked for Quick Use (no active quick bar in this scene).";
            return false;
        }

        public void OpenQuickUseSlotPicker(string itemId)
        {
            CloseQuickUseSlotPicker();
            if (_overlay == null || string.IsNullOrEmpty(itemId)) return;

            var def = ItemCatalog.Get(itemId);
            if (!CanAssignToQuickUse(def))
            {
                bool ptErr = GemUiPt;
                string errName = def != null ? def.Name : itemId;
                _feedback?.ShowToast(
                    ptErr ? $"{errName} não pode ser anexado ao Uso Rápido." : $"{errName} cannot be assigned to Quick Use.",
                    CombatFeedbackStyle.NormalDamage, 2.0f);
                return;
            }

            bool pt = GemUiPt;
            string itemName = def != null ? def.Name : itemId;
            if (!pt && !string.IsNullOrEmpty(itemName))
                itemName = PlanetDiscover.Core.EnglishTextCatalog.Translate(itemName);
            int itemQty = _session != null ? HudConsumableQuickBar.CountOf(_session, itemId) : (_inventory != null ? _inventory.GetCount(itemId) : 0);

            var backdrop = new VisualElement { name = "quick_use_slot_picker_backdrop" };
            backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            backdrop.pickingMode = PickingMode.Position;
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.RegisterCallback<MouseDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                {
                    CloseQuickUseSlotPicker();
                    evt.StopPropagation();
                }
            });

            var card = new VisualElement { name = "quick_use_slot_picker_card" };
            card.AddToClassList(CosmicThemeApplier.SkipClass);
            card.style.width = 740;
            card.style.maxWidth = Length.Percent(94);
            card.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.99f);
            SetBorderWidth(card.style, 2f);
            SetBorderColor(card.style, new Color(0.32f, 0.84f, 0.98f, 0.92f));
            SetBorderRadius(card.style, 14f);
            card.style.paddingLeft = 28; card.style.paddingRight = 28;
            card.style.paddingTop = 22; card.style.paddingBottom = 22;
            card.style.flexDirection = FlexDirection.Column;

            var title = new Label(pt ? "ESCOLHER SLOT DE USO RÁPIDO" : "CHOOSE QUICK USE SLOT");
            title.style.fontSize = 21;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(0.98f, 0.86f, 0.44f, 1f);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 5;
            card.Add(title);

            var subtitle = new Label(pt
                ? "Selecione em qual atalho do HUD este item ficará. Slots ocupados serão substituídos."
                : "Choose which HUD shortcut slot to place this item in. Occupied slots will be replaced.");
            subtitle.style.fontSize = 13f;
            subtitle.style.color = new Color(0.74f, 0.84f, 0.94f, 1f);
            subtitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            subtitle.style.whiteSpace = WhiteSpace.Normal;
            subtitle.style.marginBottom = 16;
            card.Add(subtitle);

            // Faixa do item sendo equipado
            var selectedRow = new VisualElement();
            selectedRow.style.flexDirection = FlexDirection.Row;
            selectedRow.style.alignItems = Align.Center;
            selectedRow.style.backgroundColor = new Color(0.055f, 0.055f, 0.055f, 0.96f);
            SetBorderWidth(selectedRow.style, 1.4f);
            SetBorderColor(selectedRow.style, new Color(0.28f, 0.78f, 0.96f, 0.78f));
            SetBorderRadius(selectedRow.style, 10f);
            selectedRow.style.paddingLeft = 16; selectedRow.style.paddingRight = 16;
            selectedRow.style.paddingTop = 12; selectedRow.style.paddingBottom = 12;
            selectedRow.style.marginBottom = 16;

            var selThumb = new VisualElement();
            selThumb.style.width = 76; selThumb.style.height = 76;
            selThumb.style.flexShrink = 0;
            selThumb.style.marginRight = 16;
            selThumb.style.backgroundColor = new Color(0f, 0f, 0f, 1f);
            selThumb.style.overflow = Overflow.Hidden;
            SetBorderWidth(selThumb.style, 1.5f);
            SetBorderColor(selThumb.style, new Color(0.36f, 0.86f, 1f, 0.75f));
            SetBorderRadius(selThumb.style, 8f);
            var selTex = ResolveItemIconTexture(itemId);
            if (selTex != null)
            {
                var selImg = new Image { image = selTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                selImg.style.width = Length.Percent(100); selImg.style.height = Length.Percent(100);
                selThumb.Add(selImg);
            }
            selectedRow.Add(selThumb);

            var selInfo = new VisualElement();
            selInfo.style.flexGrow = 1;
            var selTag = new Label(pt ? "ITEM SELECIONADO" : "SELECTED ITEM");
            selTag.style.fontSize = 11.5f;
            selTag.style.unityFontStyleAndWeight = FontStyle.Bold;
            selTag.style.color = new Color(0.45f, 0.90f, 1f, 1f);
            selTag.style.marginBottom = 3;
            selInfo.Add(selTag);

            var selNameLbl = new Label($"{itemName}  (x{Mathf.Max(1, itemQty)})");
            selNameLbl.style.fontSize = 17f;
            selNameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            selNameLbl.style.color = Color.white;
            selInfo.Add(selNameLbl);
            selectedRow.Add(selInfo);
            card.Add(selectedRow);

            // Lista dos 4 slots disponíveis (R, T, G, V)
            var slots = ResolveCurrentQuickUseSlots();
            var listWrap = new VisualElement();
            listWrap.style.flexDirection = FlexDirection.Column;
            listWrap.style.marginBottom = 16;

            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                bool isEmpty = string.IsNullOrEmpty(slot.ItemId);
                bool isSameItem = !isEmpty && string.Equals(slot.ItemId, itemId, StringComparison.OrdinalIgnoreCase);
                bool willReplace = !isEmpty && !isSameItem;

                string occupiedName = "";
                if (!isEmpty)
                {
                    var occDef = ItemCatalog.Get(slot.ItemId);
                    occupiedName = occDef != null ? occDef.Name : slot.ItemId;
                    if (!pt && !string.IsNullOrEmpty(occupiedName))
                        occupiedName = PlanetDiscover.Core.EnglishTextCatalog.Translate(occupiedName);
                }

                int capturedSlotIndex = slot.Index;
                var rowBtn = new Button(() =>
                {
                    CloseQuickUseSlotPicker();
                    bool ok = AttachItemToQuickUseSlot(itemId, capturedSlotIndex, out _, out _, out string qMsg);
                    _feedback?.ShowToast(qMsg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.2f);
                    RebuildLeftContent();
                });
                rowBtn.name = $"quick_use_slot_option_{slot.Index}";
                rowBtn.AddToClassList(CosmicThemeApplier.SkipClass);
                rowBtn.style.flexDirection = FlexDirection.Row;
                rowBtn.style.alignItems = Align.Center;
                rowBtn.style.justifyContent = Justify.SpaceBetween;
                rowBtn.style.minHeight = 96;
                rowBtn.style.marginBottom = 10;
                rowBtn.style.paddingLeft = 16; rowBtn.style.paddingRight = 16;
                rowBtn.style.paddingTop = 10; rowBtn.style.paddingBottom = 10;
                rowBtn.style.backgroundImage = StyleKeyword.None;

                Color baseBg = isSameItem
                    ? new Color(0.11f, 0.14f, 0.08f, 0.96f)
                    : (willReplace ? new Color(0.14f, 0.085f, 0.055f, 0.96f) : new Color(0.032f, 0.032f, 0.032f, 0.96f));
                Color borderCol = isSameItem
                    ? new Color(0.95f, 0.80f, 0.32f, 0.90f)
                    : (willReplace ? new Color(0.96f, 0.56f, 0.22f, 0.90f) : new Color(0.28f, 0.86f, 0.96f, 0.85f));
                Color hoverBg = isSameItem
                    ? new Color(0.16f, 0.20f, 0.10f, 1f)
                    : (willReplace ? new Color(0.20f, 0.115f, 0.065f, 1f) : new Color(0.065f, 0.065f, 0.065f, 1f));

                rowBtn.style.backgroundColor = baseBg;
                SetBorderWidth(rowBtn.style, 1.6f);
                SetBorderColor(rowBtn.style, borderCol);
                SetBorderRadius(rowBtn.style, 10f);
                rowBtn.RegisterCallback<MouseEnterEvent>(_ => rowBtn.style.backgroundColor = hoverBg);
                rowBtn.RegisterCallback<MouseLeaveEvent>(_ => rowBtn.style.backgroundColor = baseBg);

                var leftWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                leftWrap.style.flexDirection = FlexDirection.Row;
                leftWrap.style.alignItems = Align.Center;
                leftWrap.style.flexGrow = 1;
                leftWrap.style.minWidth = 0;

                // Badge do atalho ([R], [T], [G], [V])
                var keyBadge = new Label($"[{slot.Keycap}]") { pickingMode = PickingMode.Ignore };
                keyBadge.style.width = 54;
                keyBadge.style.height = 54;
                keyBadge.style.flexShrink = 0;
                keyBadge.style.marginRight = 14;
                keyBadge.style.unityTextAlign = TextAnchor.MiddleCenter;
                keyBadge.style.fontSize = 18;
                keyBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                keyBadge.style.color = new Color(0.98f, 0.92f, 0.62f, 1f);
                keyBadge.style.backgroundColor = new Color(0f, 0f, 0f, 1f);
                SetBorderWidth(keyBadge.style, 1.5f);
                SetBorderColor(keyBadge.style, borderCol);
                SetBorderRadius(keyBadge.style, 8f);
                leftWrap.Add(keyBadge);

                // Miniatura grande e bem visível do item atual do slot (ou vazio)
                var curThumb = new VisualElement { pickingMode = PickingMode.Ignore };
                curThumb.style.width = 76; curThumb.style.height = 76;
                curThumb.style.flexShrink = 0;
                curThumb.style.marginRight = 16;
                curThumb.style.backgroundColor = new Color(0f, 0f, 0f, 1f);
                curThumb.style.overflow = Overflow.Hidden;
                curThumb.style.alignItems = Align.Center;
                curThumb.style.justifyContent = Justify.Center;
                SetBorderWidth(curThumb.style, 1.4f);
                SetBorderColor(curThumb.style, new Color(0.36f, 0.50f, 0.66f, 0.72f));
                SetBorderRadius(curThumb.style, 8f);
                if (!isEmpty)
                {
                    var occTex = ResolveItemIconTexture(slot.ItemId);
                    if (occTex != null)
                    {
                        var occImg = new Image { image = occTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        occImg.style.width = Length.Percent(100); occImg.style.height = Length.Percent(100);
                        curThumb.Add(occImg);
                    }
                }
                else
                {
                    var plusLbl = new Label("+") { pickingMode = PickingMode.Ignore };
                    plusLbl.style.fontSize = 28;
                    plusLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    plusLbl.style.color = new Color(0.34f, 0.86f, 0.96f, 0.72f);
                    curThumb.Add(plusLbl);
                }
                leftWrap.Add(curThumb);

                // Texto central: Slot + item atual + aviso de substituição
                var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
                textCol.style.flexDirection = FlexDirection.Column;
                textCol.style.alignItems = Align.FlexStart;
                textCol.style.flexShrink = 1;
                textCol.style.minWidth = 0;

                var slotHeaderLbl = new Label(pt
                    ? $"Slot {slot.Index + 1}  ·  Tecla [{slot.Keycap}]"
                    : $"Slot {slot.Index + 1}  ·  Key [{slot.Keycap}]") { pickingMode = PickingMode.Ignore };
                slotHeaderLbl.style.fontSize = 12.5f;
                slotHeaderLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                slotHeaderLbl.style.color = new Color(0.72f, 0.84f, 0.96f, 1f);
                slotHeaderLbl.style.marginBottom = 2;
                textCol.Add(slotHeaderLbl);

                if (isEmpty)
                {
                    var emptyLbl = new Label(pt ? "Slot vazio — disponível" : "Empty slot — available") { pickingMode = PickingMode.Ignore };
                    emptyLbl.style.fontSize = 15.5f;
                    emptyLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    emptyLbl.style.color = new Color(0.34f, 0.96f, 0.68f, 1f);
                    textCol.Add(emptyLbl);
                }
                else if (isSameItem)
                {
                    var curLbl = new Label($"{occupiedName} (x{slot.Count})") { pickingMode = PickingMode.Ignore };
                    curLbl.style.fontSize = 15.5f;
                    curLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    curLbl.style.color = new Color(0.98f, 0.88f, 0.44f, 1f);
                    textCol.Add(curLbl);
                }
                else
                {
                    var curLbl = new Label($"{occupiedName} (x{slot.Count})") { pickingMode = PickingMode.Ignore };
                    curLbl.style.fontSize = 15.5f;
                    curLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    curLbl.style.color = Color.white;
                    textCol.Add(curLbl);

                    var warnLbl = new Label(pt
                        ? $"Vai substituir: {occupiedName}"
                        : $"Will replace: {occupiedName}") { pickingMode = PickingMode.Ignore };
                    warnLbl.style.fontSize = 12.5f;
                    warnLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    warnLbl.style.color = new Color(1.0f, 0.66f, 0.28f, 1f);
                    warnLbl.style.marginTop = 2;
                    textCol.Add(warnLbl);
                }

                leftWrap.Add(textCol);
                rowBtn.Add(leftWrap);

                // Badge à direita com a ação
                var actionPill = new Label(isSameItem
                    ? (pt ? "✦ ATUAL" : "✦ CURRENT")
                    : (willReplace ? (pt ? "SUBSTITUIR" : "REPLACE") : (pt ? "+ COLOCAR" : "+ PLACE"))) { pickingMode = PickingMode.Ignore };
                actionPill.style.fontSize = 12.5f;
                actionPill.style.unityFontStyleAndWeight = FontStyle.Bold;
                actionPill.style.paddingLeft = 12; actionPill.style.paddingRight = 12;
                actionPill.style.paddingTop = 7; actionPill.style.paddingBottom = 7;
                actionPill.style.marginLeft = 12;
                actionPill.style.flexShrink = 0;
                actionPill.style.color = isSameItem
                    ? new Color(0.98f, 0.88f, 0.44f, 1f)
                    : (willReplace ? new Color(1.0f, 0.76f, 0.42f, 1f) : new Color(0.42f, 0.96f, 0.74f, 1f));
                actionPill.style.backgroundColor = isSameItem
                    ? new Color(0.24f, 0.20f, 0.06f, 0.95f)
                    : (willReplace ? new Color(0.30f, 0.14f, 0.05f, 0.95f) : new Color(0.183f, 0.183f, 0.183f, 0.95f));
                SetBorderWidth(actionPill.style, 1f);
                SetBorderColor(actionPill.style, borderCol);
                SetBorderRadius(actionPill.style, 6f);
                rowBtn.Add(actionPill);

                listWrap.Add(rowBtn);
            }
            card.Add(listWrap);

            var cancelBtn = new Button(CloseQuickUseSlotPicker)
            {
                text = pt ? "CANCELAR (Esc)" : "CANCEL (Esc)"
            };
            cancelBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            cancelBtn.style.height = 44;
            cancelBtn.style.alignSelf = Align.Center;
            cancelBtn.style.minWidth = 220;
            cancelBtn.style.fontSize = 14.5f;
            cancelBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            cancelBtn.style.color = new Color(0.90f, 0.94f, 0.98f, 1f);
            cancelBtn.style.backgroundImage = StyleKeyword.None;
            cancelBtn.style.backgroundColor = new Color(0.060f, 0.060f, 0.060f, 0.98f);
            SetBorderWidth(cancelBtn.style, 1.3f);
            SetBorderColor(cancelBtn.style, new Color(0.42f, 0.56f, 0.74f, 0.85f));
            SetBorderRadius(cancelBtn.style, 7f);
            card.Add(cancelBtn);

            backdrop.Add(card);
            _quickUseSlotPickerBackdrop = backdrop;
            _overlay.Add(backdrop);
        }

        public bool DiscardInventoryItem(string itemId, out string message)
        {
            return DiscardInventoryItem(itemId, 1, out message, exactQuality: null);
        }

        public bool DiscardInventoryItem(string itemId, int quantity, out string message, ItemQuality? exactQuality = null)
        {
            if (_inventory == null || string.IsNullOrEmpty(itemId) || quantity <= 0)
            {
                message = GemUiPt ? "Não foi possível descartar o item." : "Could not discard the item.";
                return false;
            }
            var def = ItemCatalog.Get(itemId);
            string displayName = def != null ? def.Name : itemId;
            if (def != null && !def.CanDiscard)
            {
                var lang = UiLang;
                message = HistoricalItemRules.DiscardRefusal(def, lang);
                if (lang != GameLanguage.BR && !string.IsNullOrEmpty(def.Name))
                    message = message.Replace(def.Name, MultiLanguageTextCatalog.Translate(def.Name, lang));
                return false;
            }

            int available = _inventory.GetCount(itemId, exactQuality);
            if (available <= 0)
            {
                message = GemUiPt ? $"Não foi possível descartar {displayName}." : $"Could not discard {displayName}.";
                return false;
            }

            int dropQty = Mathf.Clamp(quantity, 1, available);
            if (_inventory.RemoveItem(itemId, dropQty, exactQuality))
            {
                var session = ResolveSession();
                session?.NotifyStateChanged();
                RefreshHeaderResourceIndicators();

                var dropped = WorldGroundDroppedItemsController.DropDiscardedItemForActiveScene(
                    itemId,
                    dropQty,
                    exactQuality ?? ItemQuality.Normal,
                    session);

                if (dropped != null)
                {
                    message = GemUiPt
                        ? $"Descartado no chão: {displayName} ({dropQty}x)."
                        : $"Dropped on ground: {displayName} ({dropQty}x).";
                }
                else
                {
                    message = GemUiPt
                        ? $"Descartado: {displayName} ({dropQty}x)."
                        : $"Discarded: {displayName} ({dropQty}x).";
                }
                return true;
            }
            message = GemUiPt ? $"Não foi possível descartar {displayName}." : $"Could not discard {displayName}.";
            return false;
        }

        // =========================================================================
        // DRAG-AND-DROP REAL & TOOLTIP DE COMPARAÇÃO NO HOVER (GRADE 10×8)
        // =========================================================================
        private void BeginActiveBagDrag(InventoryGridPlacement placement, ItemDefinition def, VisualElement sourceBox, Vector2 pointerPos, float cellStepX, float cellStepY)
        {
            _isActivelyDragging = true;
            GameCursorTheme.SetUiDragging(true);
            HideHoverComparisonTooltip();
            CloseItemContextMenu();
            if (sourceBox != null) sourceBox.style.opacity = 0.35f;

            if (_dragGhostEl != null)
            {
                _dragGhostEl.Clear();
                int pw = Mathf.Max(1, placement.Width);
                int ph = Mathf.Max(1, placement.Height);
                _dragGhostEl.style.width = pw * cellStepX - 2;
                _dragGhostEl.style.height = ph * cellStepY - 2;
                _dragGhostEl.style.backgroundColor = new Color(0.055f, 0.055f, 0.055f, 0.88f);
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
            UpdateActiveBagDrag(pointerPos, cellStepX, cellStepY);
        }

        private void UpdateActiveBagDrag(Vector2 pointerPos, float cellStepX, float cellStepY)
        {
            if (!_isActivelyDragging || _draggingPlacement == null || _activeGridWrapper == null) return;
            Vector2 local = _activeGridWrapper.WorldToLocal(pointerPos);
            int pw = Mathf.Max(1, _draggingPlacement.Width);
            int ph = Mathf.Max(1, _draggingPlacement.Height);

            if (_dragGhostEl != null)
            {
                _dragGhostEl.style.left = local.x - (pw * cellStepX * 0.5f);
                _dragGhostEl.style.top = local.y - (ph * cellStepY * 0.5f);
            }

            int gx = Mathf.FloorToInt((local.x - 4f - (pw - 1) * cellStepX * 0.5f) / cellStepX);
            int gy = Mathf.FloorToInt((local.y - 4f - (ph - 1) * cellStepY * 0.5f) / cellStepY);
            int maxRows = _inventory != null ? _inventory.EffectiveGridRows : InventorySystem.GridRows;
            gx = Mathf.Clamp(gx, 0, InventorySystem.GridColumns - pw);
            gy = Mathf.Clamp(gy, 0, Math.Max(0, maxRows - ph));

            if (_dragDropPreviewEl != null && _inventory != null)
            {
                bool canDrop = _inventory.CanMoveOrSwapPreview(_draggingPlacement.PlacementId, gx, gy, out bool willSwap);
                _dragDropPreviewEl.style.left = 4f + gx * cellStepX + 1f;
                _dragDropPreviewEl.style.top = 4f + gy * cellStepY + 1f;
                _dragDropPreviewEl.style.width = pw * cellStepX - 2f;
                _dragDropPreviewEl.style.height = ph * cellStepY - 2f;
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

        private void FinishActiveBagDrag(Vector2 pointerPos, float cellStepX, float cellStepY)
        {
            var dragged = _draggingPlacement;
            var wrapper = _activeGridWrapper;
            CancelActiveBagDrag();
            if (dragged == null || wrapper == null || _inventory == null) return;

            Vector2 local = wrapper.WorldToLocal(pointerPos);
            int pw = Mathf.Max(1, dragged.Width);
            int ph = Mathf.Max(1, dragged.Height);
            int gx = Mathf.FloorToInt((local.x - 4f - (pw - 1) * cellStepX * 0.5f) / cellStepX);
            int gy = Mathf.FloorToInt((local.y - 4f - (ph - 1) * cellStepY * 0.5f) / cellStepY);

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
            GameCursorTheme.SetUiDragging(false);
            if (_dragGhostEl != null) _dragGhostEl.style.display = DisplayStyle.None;
            if (_dragDropPreviewEl != null) _dragDropPreviewEl.style.display = DisplayStyle.None;
        }

        public void ShowHoverComparisonForItem(ItemDefinition def, int quantity, Vector2 pointerPos, EquipmentSlot forcedCompareSlot = EquipmentSlot.None)
        {
            ShowHoverComparisonTooltipForSlot(def, quantity, pointerPos, forcedCompareSlot);
        }

        private void ShowHoverComparisonTooltip(ItemDefinition def, int quantity, Vector2 pointerPos)
        {
            ShowHoverComparisonTooltipForSlot(def, quantity, pointerPos, EquipmentSlot.None);
        }

        private void ShowHoverComparisonTooltipForSlot(ItemDefinition def, int quantity, Vector2 pointerPos, EquipmentSlot forcedCompareSlot)
        {
            Item3DInspectionStage.UiHolderContext = _unit;
            if (_overlay == null || def == null) return;
            EquipmentSlot effectiveCompareSlot = forcedCompareSlot;
            if (effectiveCompareSlot == EquipmentSlot.None && _unit != null && EquipmentManager.IsOneHandWeapon(def))
                effectiveCompareSlot = EquipmentManager.ResolveQuickEquipTargetSlot(_unit, def);
            var report = ItemHoverComparisonEngine.BuildComparison(def, _unit, quantity, effectiveCompareSlot);
            if (report == null) return;

            if (_hoverCompareTooltip == null)
            {
                _hoverCompareTooltip = new VisualElement { name = "inventory_hover_compare_tooltip" };
                _hoverCompareTooltip.AddToClassList("pd-item-tooltip");
                var ss = Item3DViewportFactory.GetShowcaseStyleSheet();
                if (ss != null && !_hoverCompareTooltip.styleSheets.Contains(ss))
                    _hoverCompareTooltip.styleSheets.Add(ss);

                _hoverCompareTooltip.style.position = Position.Absolute;
                _hoverCompareTooltip.style.flexDirection = FlexDirection.Row;   // texto à esquerda | vitrine ampla à direita
                _hoverCompareTooltip.style.alignItems = Align.Stretch;
                _hoverCompareTooltip.style.paddingTop = 14;
                _hoverCompareTooltip.style.paddingBottom = 14;
                _hoverCompareTooltip.style.paddingLeft = 16;
                _hoverCompareTooltip.style.paddingRight = 16;
                _hoverCompareTooltip.pickingMode = PickingMode.Ignore;
                _hoverCompareTooltip.generateVisualContent += ctx =>
                    PaintAaaCosmicCardFrame(ctx.painter2D, BorderBoxOf(_hoverCompareTooltip), _hoverTooltipAccent);
                _hoverCompareTooltip.RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    _hoverCompareTooltip?.MarkDirtyRepaint();
                    if (_hoverCompareTooltip != null && _hoverCompareTooltip.style.display == DisplayStyle.Flex)
                        PositionHoverTooltip(_hoverLastPointerPos);
                });
                _hoverCompareTooltip.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    _hoverTooltipPointerInside = true;
                });
                _hoverCompareTooltip.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    _hoverTooltipPointerInside = false;
                    if (_hoverTooltipPinned && !IsAltModifierHeld())
                        HideHoverComparisonTooltip(force: true);
                });
                _overlay.Add(_hoverCompareTooltip);
            }

            _hoverCompareTooltip.Clear();
            _hoverCompareTooltip.pickingMode = PickingMode.Ignore;
            _hoverTooltipPinned = false;
            _hoverTooltipPointerInside = false;
            _hoverTooltipItemDef = def;
            _hoverTooltip3DViewport = null;
            _hoverTooltipHas3D = false;
            _hoverLastPointerPos = pointerPos;

            bool isEquip = report.IsEquippable;
            bool hasUi3D = Item3DModelResolver.HasUi3DPreview(def);
            _hoverCompareTooltip.EnableInClassList("pd-item-tooltip--3d", hasUi3D);
            _hoverCompareTooltip.EnableInClassList("pd-item-tooltip--2d", !hasUi3D);

            float overlayW = _overlay.layout.width > 100f ? _overlay.layout.width : 1920f;
            ComputeItemTooltipMetrics(isEquip, hasUi3D, overlayW, out float tipW, out float contentW, out float artW);
            _hoverCompareTooltip.style.width = tipW;
            _hoverCompareTooltip.style.maxWidth = Mathf.Max(320f, overlayW - 24f);

            // Coluna esquerda: cabeçalho futurista, veredito tático, matriz 2-colunas em vidro obsidiana e passiva
            var body = new VisualElement { name = "hover_tooltip_body", pickingMode = PickingMode.Ignore };
            body.AddToClassList("pd-tip-body");
            body.style.flexDirection = FlexDirection.Column;
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.minWidth = 0;
            body.style.width = contentW;
            Color titleCol = GetAaaItemTitleColor(def);
            _hoverTooltipAccent = titleCol;
            _hoverCompareTooltip.MarkDirtyRepaint();

            // ── 1. CABEÇALHO FUTURISTA: TÍTULO + PÍLULA DE RARIDADE + METADADOS EM MICRO-CHIPS ──
            var headerRow = new VisualElement { name = "hover_tooltip_header", pickingMode = PickingMode.Ignore };
            headerRow.AddToClassList("pd-tip-header");
            headerRow.style.flexDirection = FlexDirection.Column;
            headerRow.style.marginBottom = 8;

            var titleRow = new VisualElement { pickingMode = PickingMode.Ignore };
            titleRow.AddToClassList("pd-tip-title-row");
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;
            titleRow.style.justifyContent = Justify.SpaceBetween;
            titleRow.style.flexWrap = Wrap.Wrap;
            titleRow.style.marginBottom = 3;

            int candWpnLv = BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(ResolveSession()?.WeaponEnchants, def);
            bool safeRich = candWpnLv > 0 && report.CandidateName != null && report.CandidateName.IndexOf('<') < 0;
            string titleText = safeRich
                ? $"{report.CandidateName} <color=#FFE675>+{candWpnLv}</color>"
                : BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(report.CandidateName, candWpnLv);
            if (def.IsHistorical)
            {
                string locHistName = HistoricalInventoryLocalization.GetItemName(def, UiLang);
                if (!string.IsNullOrEmpty(locHistName))
                {
                    safeRich = candWpnLv > 0 && locHistName.IndexOf('<') < 0;
                    titleText = safeRich
                        ? $"{locHistName} <color=#FFE675>+{candWpnLv}</color>"
                        : BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(locHistName, candWpnLv);
                }
            }
            else if (HistoricalItemRules.IsPet(def))
            {
                string locPetName = PetsTabLocalization.ResolveLocalizedPetDisplayName(def, UiLang);
                if (!string.IsNullOrEmpty(locPetName))
                {
                    safeRich = candWpnLv > 0 && locPetName.IndexOf('<') < 0;
                    titleText = safeRich
                        ? $"{locPetName} <color=#FFE675>+{candWpnLv}</color>"
                        : BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(locPetName, candWpnLv);
                }
            }
            var titleLbl = new Label(titleText) { name = "hover_tooltip_title", pickingMode = PickingMode.Ignore };
            if (def.IsHistorical || (HistoricalItemRules.IsPet(def) && UiLang != GameLanguage.BR))
                titleLbl.userData = PreLocalizedText.Marker;
            titleLbl.enableRichText = safeRich;
            titleLbl.AddToClassList("pd-tip-title");
            if (!isEquip) titleLbl.AddToClassList("pd-tip-title--compact");
            titleLbl.style.fontSize = isEquip ? 16.5f : 15f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = titleCol;
            titleLbl.style.whiteSpace = WhiteSpace.Normal;
            titleLbl.style.flexShrink = 1;
            titleRow.Add(titleLbl);

            if (def.IsHistorical || isEquip || def.RarityTier > EquipmentRarityTier.Normal)
            {
                string pillText = def.IsHistorical
                    ? HistoricalItemRules.TierLabel(UiLang).ToUpperInvariant()
                    : (HistoricalItemRules.IsPet(def)
                        ? PetsTabLocalization.GetRarityLabel(UiLang, def.RarityTier.ToString()).ToUpperInvariant()
                        : FormatRarityPtBr(def.RarityTier).ToUpperInvariant());
                var rarityPill = new Label(pillText)
                {
                    name = "hover_tooltip_rarity_pill",
                    pickingMode = PickingMode.Ignore
                };
                if (def.IsHistorical || (HistoricalItemRules.IsPet(def) && UiLang != GameLanguage.BR))
                    rarityPill.userData = PreLocalizedText.Marker;
                rarityPill.AddToClassList("pd-tip-rarity-pill");
                rarityPill.style.fontSize = 9.5f;
                rarityPill.style.unityFontStyleAndWeight = FontStyle.Bold;
                rarityPill.style.color = titleCol;
                rarityPill.style.backgroundColor = new Color(titleCol.r * 0.14f + 0.02f, titleCol.g * 0.14f + 0.03f, titleCol.b * 0.14f + 0.06f, 0.92f);
                SetBorderWidth(rarityPill.style, 1f);
                SetBorderColor(rarityPill.style, new Color(titleCol.r, titleCol.g, titleCol.b, 0.62f));
                SetBorderRadius(rarityPill.style, 4f);
                rarityPill.style.paddingLeft = 7; rarityPill.style.paddingRight = 7;
                rarityPill.style.paddingTop = 2; rarityPill.style.paddingBottom = 2;
                rarityPill.style.marginLeft = 6;
                titleRow.Add(rarityPill);
            }
            headerRow.Add(titleRow);

            string slotOrCat = (def != null && def.IsHistorical) || !isEquip
                ? HistoricalInventoryLocalization.FormatEquipmentCategoryLabel(def, UiLang)
                : report.TargetSlotDisplayName;
            bool sellProtected = def != null && def.IsSellProtected;
            bool isPetTooltip = HistoricalItemRules.IsPet(def);
            string metaText;
            if (isPetTooltip)
            {
                metaText = PetsTabLocalization.GetMetaWeightSpaceLine(UiLang);
            }
            else if (def != null && def.IsHistorical)
            {
                metaText = $"{slotOrCat}  ·  {HistoricalInventoryLocalization.GetTooltipMetaWeightSpaceSuffix(UiLang)}";
            }
            else if (sellProtected)
            {
                metaText = $"{slotOrCat}  ·  {report.TotalWeightKg:F1} kg";
            }
            else
            {
                metaText = $"{slotOrCat}  ·  {report.TotalWeightKg:F1} kg  ·  Venda: {report.SellPriceSovereigns:N0} SOB";
            }
            var metaLbl = new Label(metaText)
            {
                name = "hover_tooltip_meta",
                pickingMode = PickingMode.Ignore
            };
            if ((def != null && (def.IsHistorical || HistoricalItemRules.IsPet(def))) && UiLang != GameLanguage.BR)
                metaLbl.userData = PreLocalizedText.Marker;
            metaLbl.AddToClassList("pd-tip-meta");
            metaLbl.style.fontSize = 11f;
            metaLbl.style.color = new Color(0.66f, 0.78f, 0.89f, 0.95f);
            metaLbl.style.whiteSpace = WhiteSpace.Normal;
            headerRow.Add(metaLbl);

            // Micro-chips horizontais compactos (Nv. Mín., Gemas, Proteção de venda) sem empilhar altura extra
            bool hasMicroTags = sellProtected || (isEquip && (def.RequiredLevel > 1 || def.GemSlots > 0));
            if (hasMicroTags)
            {
                var tagsRow = new VisualElement { name = "hover_tooltip_tags_row", pickingMode = PickingMode.Ignore };
                tagsRow.AddToClassList("pd-tip-tags-row");
                tagsRow.style.flexDirection = FlexDirection.Row;
                tagsRow.style.flexWrap = Wrap.Wrap;
                tagsRow.style.alignItems = Align.Center;
                tagsRow.style.marginTop = 6;
                tagsRow.style.marginBottom = 4;

                if (isEquip && def.RequiredLevel > 1)
                {
                    var lvChip = isPetTooltip && UiLang != GameLanguage.BR
                        ? BuildTooltipMicroChip(PetsTabLocalization.GetLevelShortBadge(UiLang, def.RequiredLevel), isGold: false)
                        : BuildTooltipMicroChip($"NV. MÍN. {def.RequiredLevel}", isGold: false);
                    if (isPetTooltip && UiLang != GameLanguage.BR)
                        lvChip.userData = PreLocalizedText.Marker;
                    tagsRow.Add(lvChip);
                }
                if (isEquip && def.GemSlots > 0)
                {
                    var gemChip = isPetTooltip && UiLang != GameLanguage.BR
                        ? BuildTooltipMicroChip("◆ " + PetsTabLocalization.GetSlotSummaryTag(UiLang, def.GemSlots), isGold: false)
                        : BuildTooltipMicroChip($"◆ {def.GemSlots} GEMA(S)", isGold: false);
                    if (isPetTooltip && UiLang != GameLanguage.BR)
                        gemChip.userData = PreLocalizedText.Marker;
                    tagsRow.Add(gemChip);
                }
                if (sellProtected)
                {
                    var seal = BuildHistoricalSeal(def);
                    seal.style.marginTop = 1;
                    tagsRow.Add(seal);
                }
                headerRow.Add(tagsRow);
            }

            body.Add(headerRow);

            // Barra de XP & Maestria por Tipo de Arma (+0 → +17) no hover de qualquer arma/escudo
            var hoverMasteryBar = WeaponMasteryXpBarView.Build(ResolveSession()?.WeaponEnchants, def, WeaponMasteryBarSize.Compact);
            if (hoverMasteryBar != null)
            {
                hoverMasteryBar.pickingMode = PickingMode.Ignore;
                hoverMasteryBar.style.marginTop = 0;
                hoverMasteryBar.style.marginBottom = 6;
                body.Add(hoverMasteryBar);
            }

            // ── 2. COMPARAÇÃO DE EQUIPAMENTO (COMPACTA, ORGANIZADA E FUTURISTA) ──
            if (isEquip)
            {
                ItemDefinition eqDef = report.HasEquippedItem && !string.IsNullOrEmpty(report.EquippedItemId)
                    ? ItemCatalog.Get(report.EquippedItemId)
                    : null;
                string eqDisplayName = report.HasEquippedItem
                    ? BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(report.EquippedName, ResolveSession()?.WeaponEnchants, eqDef)
                    : null;
                if (report.HasEquippedItem && eqDef != null && eqDef.IsHistorical)
                {
                    string locEqName = HistoricalInventoryLocalization.GetItemName(eqDef, UiLang);
                    if (!string.IsNullOrEmpty(locEqName))
                        eqDisplayName = BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(locEqName, ResolveSession()?.WeaponEnchants, eqDef);
                }
                else if (report.HasEquippedItem && eqDef != null && HistoricalItemRules.IsPet(eqDef) && UiLang != GameLanguage.BR)
                {
                    string locPetEqName = PetsTabLocalization.ResolveLocalizedPetDisplayName(eqDef, UiLang);
                    if (!string.IsNullOrEmpty(locPetEqName))
                        eqDisplayName = BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(locPetEqName, ResolveSession()?.WeaponEnchants, eqDef);
                }
                else if (report.HasEquippedItem && !string.IsNullOrEmpty(eqDisplayName) && (eqDef == null || !eqDef.IsHistorical) && UiLang != GameLanguage.BR)
                {
                    string rawBaseName = !string.IsNullOrEmpty(report.EquippedName) ? report.EquippedName : eqDef?.Name;
                    if (!string.IsNullOrEmpty(rawBaseName))
                    {
                        string locEqName = MultiLanguageTextCatalog.Translate(rawBaseName, UiLang);
                        if (!string.IsNullOrEmpty(locEqName))
                            eqDisplayName = BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(locEqName, ResolveSession()?.WeaponEnchants, eqDef);
                    }
                    else
                    {
                        eqDisplayName = MultiLanguageTextCatalog.Translate(eqDisplayName, UiLang);
                    }
                }
                string eqText = ItemComparisonLocalization.GetCurrentlyEquippedLine(report, eqDisplayName, UiLang);
                var eqLbl = new Label(eqText) { name = "hover_tooltip_equipped_line", pickingMode = PickingMode.Ignore };
                if (UiLang != GameLanguage.BR)
                    eqLbl.userData = PreLocalizedText.Marker;
                eqLbl.AddToClassList("pd-tip-equipped-line");
                eqLbl.style.fontSize = 11.5f;
                eqLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                eqLbl.style.color = new Color(0.95f, 0.85f, 0.56f, 0.96f);
                eqLbl.style.marginBottom = 5;
                eqLbl.style.whiteSpace = WhiteSpace.Normal;
                body.Add(eqLbl);

                Color verdictCol = report.Verdict == ItemComparisonVerdict.Upgrade ? new Color(0.24f, 0.96f, 0.56f, 1f)
                    : (report.Verdict == ItemComparisonVerdict.Downgrade ? new Color(1.00f, 0.38f, 0.46f, 1f)
                    : (report.Verdict == ItemComparisonVerdict.EmptySlotEquip ? new Color(0.30f, 0.92f, 1.00f, 1f)
                    : new Color(1.00f, 0.82f, 0.30f, 1f)));

                // Faixa tática compacta com filete lateral luminoso e entalhe central em V
                var verdictBanner = new VisualElement { name = "hover_tooltip_verdict_banner", pickingMode = PickingMode.Ignore };
                verdictBanner.AddToClassList("pd-tip-verdict-banner");
                verdictBanner.style.flexDirection = FlexDirection.Row;
                verdictBanner.style.alignItems = Align.Center;
                verdictBanner.style.minHeight = 30;
                verdictBanner.style.flexShrink = 0;
                verdictBanner.style.alignSelf = Align.Stretch;
                verdictBanner.style.paddingTop = 5;
                verdictBanner.style.paddingBottom = 8;
                verdictBanner.style.paddingLeft = 11;
                verdictBanner.style.paddingRight = 10;
                verdictBanner.style.marginBottom = 8;
                Color capturedVerdictCol = verdictCol;
                verdictBanner.generateVisualContent += ctx =>
                    PaintAaaVerdictBanner(ctx.painter2D, BorderBoxOf(verdictBanner), capturedVerdictCol);

                Texture2D verdictBadgeTex = GetEquipCompareBadgeTexture(report.ComparisonType);
                if (verdictBadgeTex != null)
                {
                    var verdictIcon = new Image
                    {
                        name = "hover_tooltip_verdict_icon",
                        image = verdictBadgeTex,
                        scaleMode = ScaleMode.ScaleToFit,
                        pickingMode = PickingMode.Ignore
                    };
                    verdictIcon.style.width = 14f;
                    verdictIcon.style.height = 14f;
                    verdictIcon.style.marginRight = 6f;
                    verdictIcon.style.flexShrink = 0;
                    verdictIcon.style.backgroundColor = Color.clear;
                    verdictBanner.Add(verdictIcon);
                }

                string verdictText = ItemComparisonLocalization.GetVerdictBannerLabel(report, UiLang);
                var verdictLbl = new Label(verdictText) { name = "hover_tooltip_verdict", pickingMode = PickingMode.Ignore };
                if (UiLang != GameLanguage.BR)
                    verdictLbl.userData = PreLocalizedText.Marker;
                verdictLbl.AddToClassList("pd-tip-verdict-label");
                verdictLbl.style.fontSize = 11.5f;
                verdictLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                verdictLbl.style.color = verdictCol;
                verdictLbl.style.whiteSpace = WhiteSpace.Normal;
                verdictLbl.style.flexShrink = 1;
                verdictLbl.style.flexGrow = 1;
                verdictLbl.style.minWidth = 0;
                verdictBanner.Add(verdictLbl);
                body.Add(verdictBanner);

                // Matriz futurista de 2 colunas equilibrada (células em vidro obsidiana com barra lateral de status)
                if (report.StatLines.Count > 0)
                {
                    var leftStats = new List<ItemStatDiffLine>(8);
                    var rightStats = new List<ItemStatDiffLine>(8);

                    for (int i = 0; i < report.StatLines.Count; i++)
                    {
                        var line = report.StatLines[i];
                        if (IsRightColumnVitalOrAttrStat(line.StatLabel))
                            rightStats.Add(line);
                        else
                            leftStats.Add(line);
                    }

                    // Equilibra automaticamente em 2 colunas sempre que um lado ficar muito mais alto que o outro
                    if (rightStats.Count == 0 && leftStats.Count >= 4)
                    {
                        int split = (leftStats.Count + 1) / 2;
                        for (int i = split; i < leftStats.Count; i++)
                            rightStats.Add(leftStats[i]);
                        leftStats.RemoveRange(split, leftStats.Count - split);
                    }
                    else if (leftStats.Count == 0 && rightStats.Count >= 4)
                    {
                        int split = (rightStats.Count + 1) / 2;
                        for (int i = split; i < rightStats.Count; i++)
                            leftStats.Add(rightStats[i]);
                        rightStats.RemoveRange(split, rightStats.Count - split);
                    }
                    else if (leftStats.Count - rightStats.Count >= 3)
                    {
                        int moveCount = (leftStats.Count - rightStats.Count) / 2;
                        int startIdx = leftStats.Count - moveCount;
                        for (int i = startIdx; i < leftStats.Count; i++)
                            rightStats.Add(leftStats[i]);
                        leftStats.RemoveRange(startIdx, moveCount);
                    }

                    var statsGrid = new VisualElement { name = "hover_tooltip_stat_grid", pickingMode = PickingMode.Ignore };
                    statsGrid.AddToClassList("pd-tip-stat-grid");
                    statsGrid.style.flexDirection = FlexDirection.Row;
                    statsGrid.style.alignItems = Align.FlexStart;
                    statsGrid.style.marginBottom = 6;

                    var leftCol = new VisualElement { name = "hover_tooltip_stat_col_left", pickingMode = PickingMode.Ignore };
                    leftCol.AddToClassList("pd-tip-stat-col");
                    leftCol.AddToClassList("pd-tip-stat-col--left");
                    leftCol.style.flexDirection = FlexDirection.Column;
                    leftCol.style.flexGrow = 1;
                    leftCol.style.flexBasis = 0;
                    leftCol.style.paddingRight = rightStats.Count > 0 ? 5 : 0;

                    for (int i = 0; i < leftStats.Count; i++)
                        leftCol.Add(BuildAaaHoverStatRow(leftStats[i], isPetTooltip, UiLang));
                    statsGrid.Add(leftCol);

                    if (rightStats.Count > 0)
                    {
                        var rightCol = new VisualElement { name = "hover_tooltip_stat_col_right", pickingMode = PickingMode.Ignore };
                        rightCol.AddToClassList("pd-tip-stat-col");
                        rightCol.AddToClassList("pd-tip-stat-col--right");
                        rightCol.style.flexDirection = FlexDirection.Column;
                        rightCol.style.flexGrow = 1;
                        rightCol.style.flexBasis = 0;
                        rightCol.style.paddingLeft = 5;

                        for (int i = 0; i < rightStats.Count; i++)
                            rightCol.Add(BuildAaaHoverStatRow(rightStats[i], isPetTooltip, UiLang));
                        statsGrid.Add(rightCol);
                    }

                    body.Add(statsGrid);
                }

                // Cartão dourado compacto para Passiva Única / Descrição do Pet ou Equipamento
                string passiveText = report.PassiveOrEffectNote;
                if (def.IsHistorical)
                {
                    string locDesc = HistoricalInventoryLocalization.GetItemDescription(def, UiLang);
                    string locEffect = HistoricalInventoryLocalization.GetItemSpecialEffect(def, UiLang);
                    if (!string.IsNullOrEmpty(locDesc) && !string.IsNullOrEmpty(locEffect)
                        && !string.Equals(locDesc, locEffect, StringComparison.OrdinalIgnoreCase))
                        passiveText = $"{locDesc}\n★ {locEffect}";
                    else
                        passiveText = !string.IsNullOrEmpty(locEffect) ? $"★ {locEffect}" : locDesc;
                }
                else if (isPetTooltip)
                {
                    passiveText = ResolveLocalizedPetTooltipNote(def, report, UiLang);
                }
                else if (string.IsNullOrEmpty(passiveText) && !string.IsNullOrEmpty(def.SpecialEffect))
                {
                    passiveText = $"✦ Efeito Especial: {def.SpecialEffect}";
                }

                if (!string.IsNullOrEmpty(passiveText))
                {
                    var passiveBox = new VisualElement { name = "hover_tooltip_passive_box", pickingMode = PickingMode.Ignore };
                    passiveBox.AddToClassList("pd-tip-passive-card");
                    passiveBox.style.backgroundColor = new Color(0.085f, 0.068f, 0.030f, 0.68f);
                    SetBorderWidth(passiveBox.style, 1f);
                    SetBorderColor(passiveBox.style, new Color(0.95f, 0.78f, 0.34f, 0.30f));
                    passiveBox.style.borderLeftWidth = 2.5f;
                    passiveBox.style.borderLeftColor = new Color(0.99f, 0.84f, 0.38f, 0.88f);
                    SetBorderRadius(passiveBox.style, 6f);
                    passiveBox.style.paddingTop = 6; passiveBox.style.paddingBottom = 6;
                    passiveBox.style.paddingLeft = 9; passiveBox.style.paddingRight = 9;
                    passiveBox.style.marginTop = 3;

                    var noteLbl = new Label(passiveText) { name = "hover_tooltip_passive", pickingMode = PickingMode.Ignore };
                    if (def.IsHistorical || (isPetTooltip && UiLang != GameLanguage.BR))
                        noteLbl.userData = PreLocalizedText.Marker;
                    noteLbl.AddToClassList("pd-tip-passive-text");
                    noteLbl.style.fontSize = 11.5f;
                    noteLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    noteLbl.style.color = new Color(0.98f, 0.85f, 0.45f, 1f);
                    noteLbl.style.whiteSpace = WhiteSpace.Normal;
                    passiveBox.Add(noteLbl);
                    body.Add(passiveBox);
                }

                // Bloco AAA de Conjunto de Armadura (5 espaços + patamares 2p / 3p / 5p + alerta de quebra)
                if (report.SetPreview != null)
                {
                    body.Add(BuildAaaHoverArmorSetBox(report.SetPreview));
                }

                if (EquipmentManager.IsOneHandWeapon(def) && effectiveCompareSlot == EquipmentSlot.Shield)
                {
                    var dwHint = new Label("✦ Duplo-clique (2×): equipa na Mão Esquerda (Empunhadura Dupla) · Clique direito: escolher mão")
                    {
                        name = "hover_tooltip_dual_wield_hint",
                        pickingMode = PickingMode.Ignore
                    };
                    dwHint.style.fontSize = 10.5f;
                    dwHint.style.unityFontStyleAndWeight = FontStyle.Bold;
                    dwHint.style.color = new Color(0.46f, 0.94f, 1.00f, 0.98f);
                    dwHint.style.whiteSpace = WhiteSpace.Normal;
                    dwHint.style.marginTop = 5;
                    body.Add(dwHint);
                }
            }
            else
            {
                // ── 3. PREVIEW FUTURISTA COMPACTO PARA ITENS COMUNS, POÇÕES, COMIDAS E MATERIAIS (SEM 3D) ──
                body.Add(BuildAaaNotchedDivider(new Color(0.36f, 0.82f, 0.98f, 0.56f), 5f));

                var effectCard = new VisualElement { name = "hover_tooltip_effect_card", pickingMode = PickingMode.Ignore };
                effectCard.AddToClassList("pd-tip-effect-card");
                effectCard.style.flexDirection = FlexDirection.Column;
                effectCard.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.74f);
                SetBorderWidth(effectCard.style, 1f);
                SetBorderColor(effectCard.style, new Color(0.28f, 0.74f, 0.94f, 0.24f));
                SetBorderRadius(effectCard.style, 6f);
                effectCard.style.paddingTop = 7; effectCard.style.paddingBottom = 7;
                effectCard.style.paddingLeft = 9; effectCard.style.paddingRight = 9;
                effectCard.style.marginBottom = 6;

                s_gemDetailsUnit = _unit; var effectLines = BuildDetailedItemEffectLines(def);
                int maxPreview = Mathf.Min(4, effectLines.Count);
                for (int i = 0; i < maxPreview; i++)
                {
                    var (txt, col, bold) = effectLines[i];
                    var elLbl = new Label(txt) { pickingMode = PickingMode.Ignore };
                    if (ShouldMarkEffectLinePreLocalized(def, txt, UiLang))
                        elLbl.userData = PreLocalizedText.Marker;
                    elLbl.style.fontSize = 11.5f;
                    elLbl.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
                    elLbl.style.color = col;
                    elLbl.style.whiteSpace = WhiteSpace.Normal;
                    elLbl.style.marginBottom = i < maxPreview - 1 ? 3 : 0;
                    effectCard.Add(elLbl);
                }

                string tipDesc = def.IsHistorical
                    ? HistoricalInventoryLocalization.GetItemDescription(def, UiLang)
                    : (isPetTooltip && UiLang != GameLanguage.BR
                        ? ResolveLocalizedPetDescription(def, UiLang)
                        : def.Description);
                if (!string.IsNullOrWhiteSpace(tipDesc) && maxPreview < 3)
                {
                    var descLbl = new Label(tipDesc) { pickingMode = PickingMode.Ignore };
                    if (def.IsHistorical || (isPetTooltip && UiLang != GameLanguage.BR))
                        descLbl.userData = PreLocalizedText.Marker;
                    descLbl.style.fontSize = 11f;
                    descLbl.style.color = new Color(0.76f, 0.86f, 0.94f, 0.94f);
                    descLbl.style.whiteSpace = WhiteSpace.Normal;
                    descLbl.style.marginTop = maxPreview > 0 ? 4 : 0;
                    effectCard.Add(descLbl);
                }
                body.Add(effectCard);

                var hintBox = new VisualElement { pickingMode = PickingMode.Ignore };
                hintBox.AddToClassList("pd-tip-hint-strip");
                bool isDirectPotion = IsDirectDoubleClickPotion(def);
                bool isDirectFoodOrDrink = IsDirectDoubleClickFoodOrDrink(def);
                ActivePotionBuff activePotBuff = null;
                bool potionAlreadyActive = isDirectPotion && _unit != null
                    && PotionBuffSystem.TryGetActiveSameTypeBuff(_unit, def.Id, out activePotBuff);
                ActiveFoodBuff activeFoodBuff = null;
                bool foodAlreadyActive = isDirectFoodOrDrink && _unit != null
                    && ConsumableAndFoodRules.TryGetActiveSameFamilyFoodBuff(_unit, def.Id, out activeFoodBuff);

                string hintText;
                Color hintBg;
                Color hintBorder;
                Color hintFg;
                if (potionAlreadyActive)
                {
                    int remSecs = Mathf.Max(1, Mathf.CeilToInt(activePotBuff.RemainingSeconds));
                    hintText = $"Poção já ativa ({PotionActivationAlertModal.FormatDurationCompact(remSecs)})  ·  2× para ver alerta  ·  Clique direito para opções";
                    hintBg = new Color(0.220f, 0.082f, 0.056f, 0.86f);
                    hintBorder = new Color(1.00f, 0.56f, 0.34f, 0.52f);
                    hintFg = new Color(1.00f, 0.78f, 0.52f, 0.98f);
                }
                else if (isDirectPotion)
                {
                    hintText = "✦ 2× para usar poção agora  ·  Clique direito para opções";
                    hintBg = new Color(0.120f, 0.120f, 0.120f, 0.84f);
                    hintBorder = new Color(0.32f, 0.95f, 0.74f, 0.46f);
                    hintFg = new Color(0.46f, 0.98f, 0.82f, 0.98f);
                }
                else if (foodAlreadyActive)
                {
                    int remSecs = Mathf.Max(1, Mathf.CeilToInt(activeFoodBuff.RemainingSeconds));
                    string kindLabel = def.IsDrink ? "Bebida já ativa" : "Alimento já ativo";
                    hintText = $"{kindLabel} ({PotionActivationAlertModal.FormatDurationCompact(remSecs)})  ·  2× para usar/ver alerta  ·  Clique direito para opções";
                    hintBg = new Color(0.220f, 0.082f, 0.056f, 0.86f);
                    hintBorder = new Color(1.00f, 0.56f, 0.34f, 0.52f);
                    hintFg = new Color(1.00f, 0.78f, 0.52f, 0.98f);
                }
                else if (isDirectFoodOrDrink)
                {
                    hintText = def.IsDrink
                        ? "✦ 2× para beber agora  ·  Clique direito para opções"
                        : "✦ 2× para comer agora  ·  Clique direito para opções";
                    hintBg = def.IsDrink
                        ? new Color(0.109f, 0.109f, 0.109f, 0.84f)
                        : new Color(0.120f, 0.120f, 0.120f, 0.84f);
                    hintBorder = def.IsDrink
                        ? new Color(0.28f, 0.88f, 1.00f, 0.48f)
                        : new Color(0.32f, 0.95f, 0.74f, 0.46f);
                    hintFg = def.IsDrink
                        ? new Color(0.48f, 0.94f, 1.00f, 0.98f)
                        : new Color(0.46f, 0.98f, 0.82f, 0.98f);
                }
                else
                {
                    hintText = "Clique direito ou 2× para ver detalhes e ações";
                    hintBg = new Color(0.024f, 0.024f, 0.024f, 0.78f);
                    hintBorder = new Color(0.26f, 0.80f, 0.98f, 0.30f);
                    hintFg = new Color(0.48f, 0.89f, 1.00f, 0.96f);
                }

                hintBox.style.backgroundColor = hintBg;
                SetBorderWidth(hintBox.style, 1f);
                SetBorderColor(hintBox.style, hintBorder);
                SetBorderRadius(hintBox.style, 5f);
                hintBox.style.paddingTop = 4; hintBox.style.paddingBottom = 4;
                hintBox.style.paddingLeft = 8; hintBox.style.paddingRight = 8;
                hintBox.style.marginTop = 2;

                var hintLbl = new Label(hintText) { name = "hover_tooltip_action_hint", pickingMode = PickingMode.Ignore };
                hintLbl.style.whiteSpace = WhiteSpace.Normal;
                hintLbl.style.fontSize = 10.5f;
                hintLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                hintLbl.style.color = hintFg;
                hintBox.Add(hintLbl);
                body.Add(hintBox);
            }

            _hoverCompareTooltip.Add(body);
            _hoverCompareTooltip.Add(BuildItemTooltipArtColumn(def, titleCol, artW, out _hoverTooltip3DViewport));
            _hoverTooltipHas3D = _hoverTooltip3DViewport != null;
            if (!_hoverTooltipHas3D)
                Item3DInspectionStage.ReleaseOwnerIfExists(HoverTooltip3DOwnerKey);

            _hoverCompareTooltip.style.display = DisplayStyle.Flex;
            _hoverCompareTooltip.BringToFront();
            PositionHoverTooltip(pointerPos);
        }

        private static VisualElement BuildTooltipMicroChip(string text, bool isGold)
        {
            var chip = new Label(text) { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("pd-tip-micro-chip");
            if (isGold) chip.AddToClassList("pd-tip-micro-chip--gold");
            chip.style.fontSize = 9.5f;
            chip.style.unityFontStyleAndWeight = FontStyle.Bold;
            chip.style.color = isGold ? new Color(1.00f, 0.87f, 0.50f, 0.98f) : new Color(0.55f, 0.88f, 1.00f, 0.96f);
            chip.style.backgroundColor = isGold ? new Color(0.15f, 0.11f, 0.04f, 0.86f) : new Color(0.028f, 0.028f, 0.028f, 0.84f);
            SetBorderWidth(chip.style, 1f);
            SetBorderColor(chip.style, isGold ? new Color(0.95f, 0.77f, 0.34f, 0.48f) : new Color(0.29f, 0.77f, 0.96f, 0.36f));
            SetBorderRadius(chip.style, 4f);
            chip.style.paddingLeft = 7; chip.style.paddingRight = 7;
            chip.style.paddingTop = 2; chip.style.paddingBottom = 2;
            chip.style.marginRight = 6; chip.style.marginTop = 3; chip.style.marginBottom = 2;
            chip.style.whiteSpace = WhiteSpace.NoWrap;
            chip.style.flexShrink = 0;
            return chip;
        }

        private static VisualElement BuildAaaHoverArmorSetBox(ArmorSetCandidatePreview sp)
        {
            var box = new VisualElement { name = "hover_tooltip_set_box", pickingMode = PickingMode.Ignore };
            box.AddToClassList("pd-tip-set-card");
            box.style.flexDirection = FlexDirection.Column;
            box.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.76f);
            SetBorderWidth(box.style, 1f);
            SetBorderColor(box.style, new Color(0.95f, 0.78f, 0.34f, 0.34f));
            SetBorderRadius(box.style, 6f);
            box.style.paddingTop = 6; box.style.paddingBottom = 6;
            box.style.paddingLeft = 8; box.style.paddingRight = 8;
            box.style.marginTop = 6;

            bool advances = !sp.IsAlreadyEquipped && sp.ProjectedPieces > sp.CurrentPieces;
            string countStr = advances
                ? $"({sp.CurrentPieces}/{sp.TotalPieces} → {sp.ProjectedPieces}/{sp.TotalPieces})"
                : $"({sp.CurrentPieces}/{sp.TotalPieces})";

            var headLbl = new Label($"◆ {sp.SetName} · {sp.ArchetypeLabelPt} {countStr}")
            {
                name = "hover_tooltip_set_header",
                pickingMode = PickingMode.Ignore
            };
            headLbl.style.fontSize = 11.5f;
            headLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            headLbl.style.color = advances
                ? new Color(0.28f, 0.96f, 0.62f, 1f)
                : (sp.CurrentPieces >= 2 ? new Color(0.98f, 0.85f, 0.44f, 1f) : new Color(0.68f, 0.86f, 0.98f, 0.96f));
            headLbl.style.whiteSpace = WhiteSpace.Normal;
            headLbl.style.marginBottom = 4;
            box.Add(headLbl);

            // Faixa visual dos 5 espaços (Cabeça / Peitoral / Luvas / Pernas / Botas)
            var slotRow = new VisualElement { name = "hover_tooltip_set_slots", pickingMode = PickingMode.Ignore };
            slotRow.style.flexDirection = FlexDirection.Row;
            slotRow.style.flexWrap = Wrap.Wrap;
            slotRow.style.marginBottom = 4;
            for (int i = 0; i < sp.Slots.Length; i++)
            {
                var sl = sp.Slots[i];
                string prefix = sl.IsEquippedInSet ? "✓" : (sl.IsCandidateSlot ? "◆" : "○");
                var chip = new Label($"{prefix} {sl.SlotShortNamePt}") { pickingMode = PickingMode.Ignore };
                chip.style.fontSize = 9.5f;
                chip.style.unityFontStyleAndWeight = (sl.IsEquippedInSet || sl.IsCandidateSlot) ? FontStyle.Bold : FontStyle.Normal;
                chip.style.paddingLeft = 5;
                chip.style.paddingRight = 5;
                chip.style.paddingTop = 1;
                chip.style.paddingBottom = 1;
                chip.style.marginRight = 4;
                chip.style.marginBottom = 2;
                SetBorderRadius(chip.style, 4f);
                SetBorderWidth(chip.style, 1f);

                if (sl.IsCandidateSlot && !sl.IsEquippedInSet)
                {
                    chip.style.color = new Color(0.28f, 0.96f, 0.62f, 1f);
                    chip.style.backgroundColor = new Color(0.178f, 0.178f, 0.178f, 0.92f);
                    SetBorderColor(chip.style, new Color(0.28f, 0.96f, 0.62f, 0.72f));
                }
                else if (sl.IsEquippedInSet)
                {
                    chip.style.color = new Color(0.98f, 0.86f, 0.44f, 1f);
                    chip.style.backgroundColor = new Color(0.18f, 0.14f, 0.04f, 0.90f);
                    SetBorderColor(chip.style, new Color(0.96f, 0.78f, 0.34f, 0.62f));
                }
                else
                {
                    chip.style.color = new Color(0.56f, 0.66f, 0.78f, 0.80f);
                    chip.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.78f);
                    SetBorderColor(chip.style, new Color(0.28f, 0.44f, 0.66f, 0.32f));
                }
                slotRow.Add(chip);
            }
            box.Add(slotRow);

            // Patamares (2 peças), (3 peças), (5 peças)
            AddHoverSetThresholdRow(box, sp.TwoPiece, sp.TwoPieceState);
            AddHoverSetThresholdRow(box, sp.ThreePiece, sp.ThreePieceState);
            AddHoverSetThresholdRow(box, sp.FivePiece, sp.FivePieceState);

            // Alerta caso equipar esta peça quebre um bônus de outro conjunto atualmente ativo
            for (int i = 0; i < sp.LostOtherSetNotes.Count; i++)
            {
                var warn = new Label(sp.LostOtherSetNotes[i]) { pickingMode = PickingMode.Ignore };
                warn.style.fontSize = 10f;
                warn.style.unityFontStyleAndWeight = FontStyle.Bold;
                warn.style.color = new Color(1.00f, 0.44f, 0.48f, 1f);
                warn.style.whiteSpace = WhiteSpace.Normal;
                warn.style.marginTop = 3;
                box.Add(warn);
            }

            return box;
        }

        private static void AddHoverSetThresholdRow(VisualElement parent, ArmorSetThresholdBonus th, ArmorSetThresholdPreviewState state)
        {
            if (th == null) return;
            string prefix;
            Color col;
            bool bold;
            switch (state)
            {
                case ArmorSetThresholdPreviewState.WillActivate:
                    prefix = $"▲ ATIVA ({th.RequiredPieces} peças): ";
                    col = new Color(0.28f, 0.96f, 0.62f, 1f);
                    bold = true;
                    break;
                case ArmorSetThresholdPreviewState.Active:
                    prefix = $"✓ ({th.RequiredPieces} peças): ";
                    col = new Color(0.98f, 0.86f, 0.44f, 1f);
                    bold = true;
                    break;
                case ArmorSetThresholdPreviewState.WillDeactivate:
                    prefix = $"▼ PERDE ({th.RequiredPieces} peças): ";
                    col = new Color(1.00f, 0.44f, 0.48f, 1f);
                    bold = true;
                    break;
                default:
                    prefix = $"○ ({th.RequiredPieces} peças): ";
                    col = new Color(0.60f, 0.70f, 0.82f, 0.84f);
                    bold = false;
                    break;
            }

            var lbl = new Label(prefix + th.SummaryPt) { pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = 10.5f;
            lbl.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            lbl.style.color = col;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.marginBottom = 2;
            parent.Add(lbl);
        }

        // ── Tooltip de item: métricas responsivas widescreen + vitrine 3D larga/baixa ou 2D compacta ──
        public const float ItemTooltipArtMinShare = 0.35f;

        /// <summary>Sobrecarga compatível (assume 3D quando é equipamento elegível): texto à esquerda, vitrine ampla à direita (≥ 35% da largura total).</summary>
        public static void ComputeItemTooltipMetrics(bool isEquip, float overlayWidth, out float totalWidth, out float contentWidth, out float artWidth)
        {
            ComputeItemTooltipMetrics(isEquip, has3DPreview: isEquip, overlayWidth, out totalWidth, out contentWidth, out artWidth);
        }

        /// <summary>
        /// Métricas responsivas do Tooltip AAA (px lógicos 1920×1080):
        /// - Itens com 3D (Armas, Armaduras e Pets): vitrine 3D larga (384px = ~47.6% da largura!) com altura compacta widescreen;
        /// - Equipamentos sem 3D (Anéis, Colares, Relíquias, Nave): vitrine 2D limpa (220px = ~35.4%);
        /// - Itens comuns, poções e comidas: cartão compacto 2D (198px = ~35.4%).
        /// </summary>
        public static void ComputeItemTooltipMetrics(bool isEquip, bool has3DPreview, float overlayWidth, out float totalWidth, out float contentWidth, out float artWidth)
        {
            const float padX = 16f * 2f, gap = 14f;
            if (has3DPreview)
            {
                contentWidth = 376f;
                artWidth = 416f;   // vitrine 3D maior: o item inteiro cabe com respiro
            }
            else if (isEquip)
            {
                contentWidth = 356f;
                artWidth = 220f;
            }
            else
            {
                contentWidth = 316f;
                artWidth = 198f;
            }

            totalWidth = padX + contentWidth + gap + artWidth;
            float maxW = Mathf.Max(320f, overlayWidth - 24f);
            if (totalWidth > maxW)
            {
                float f = (maxW - padX - gap) / (contentWidth + artWidth);
                contentWidth *= f; artWidth *= f;
                totalWidth = maxW;
            }
        }

        /// <summary>
        /// Coluna da direita do tooltip: exibe a vitrine 3D widescreen (larga e altura harmonizada) SOMENTE para
        /// Armas, Armaduras em geral e Pets; todos os demais itens (anéis, colares, poções, comidas, recursos)
        /// exibem sua arte 2D nítida (ScaleToFit) em moldura compacta sem inflar a altura do tooltip.
        /// </summary>
        private VisualElement BuildItemTooltipArtColumn(ItemDefinition def, Color tierCol, float artWidth, out VisualElement created3DViewport)
        {
            created3DViewport = null;
            var artCol = new VisualElement { name = "hover_tooltip_art_col", pickingMode = PickingMode.Ignore };
            artCol.AddToClassList("pd-tip-art-col");
            artCol.style.width = artWidth;
            artCol.style.minWidth = artWidth;
            artCol.style.flexShrink = 0;
            artCol.style.marginLeft = 14;

            var frame = new VisualElement { name = "hover_tooltip_art_frame", pickingMode = PickingMode.Ignore };
            frame.AddToClassList("pd-tip-art-frame");
            frame.style.flexGrow = 1;
            frame.style.position = Position.Relative;
            frame.style.backgroundColor = new Color(0f, 0f, 0f, 1f);   // 100% opaco
            SetBorderWidth(frame.style, 1.5f);
            SetBorderColor(frame.style, new Color(tierCol.r, tierCol.g, tierCol.b, 0.68f));
            SetBorderRadius(frame.style, 9f);
            frame.style.overflow = Overflow.Hidden;
            frame.style.justifyContent = Justify.Center;
            frame.style.alignItems = Align.Stretch;

            if (def != null && Item3DModelResolver.IsEligibleForUi3DPreview(def))
            {
                var opts = Item3DViewportOptions.CreateDefault(HoverTooltip3DOwnerKey, tierCol);
                opts.Interactive = false;
                opts.ShowCompactToolbar = true;
                opts.ImageElementName = "hover_tooltip_art";
                opts.PassiveHintText = "[ALT] Girar 3D · [V] Base · [F] Tela Cheia";
                ItemDefinition capturedDef = def;
                Color capturedCol = tierCol;
                opts.OnExpandRequested = () =>
                {
                    HideHoverComparisonTooltip(force: true);
                    Item3DFullInspectorModal.OpenItem(capturedDef, capturedCol, enhanceLevel: BlacksmithEnchantAndDismantleSystem.ResolveWeaponEnhanceLevel(ResolveSession()?.WeaponEnchants, capturedDef));
                };
                created3DViewport = Item3DViewportFactory.TryCreateInteractive3DViewport(def, opts);
            }

            if (created3DViewport != null)
            {
                // Vitrine 3D larga + altura harmonizada (~1.5:1 widescreen — zero corredor vertical vazio!)
                // ~1.3:1 (próximo do RenderTexture 1024x720): a vitrine 3D fica mais alta, sem letterbox nem corte do item
                artCol.style.minHeight = Mathf.Round(artWidth * 0.80f);
                frame.style.paddingTop = 4; frame.style.paddingBottom = 4;
                frame.style.paddingLeft = 4; frame.style.paddingRight = 4;
                frame.Add(created3DViewport);
            }
            else
            {
                // Vitrine 2D futurista compacta (para anéis, colares, poções, comidas e itens comuns)
                artCol.style.minHeight = Mathf.Round(artWidth * 0.86f);
                frame.style.paddingTop = 8; frame.style.paddingBottom = 8;
                frame.style.paddingLeft = 8; frame.style.paddingRight = 8;

                Color capturedAccent = tierCol;
                frame.generateVisualContent += ctx => PaintAaa2DItemShowcaseBackdrop(ctx.painter2D, frame.contentRect, capturedAccent);

                // Camada absoluta impede que texturas 512x512 inflem a altura natural do tooltip no Yoga!
                var iconFill = new VisualElement { name = "hover_tooltip_art_fill", pickingMode = PickingMode.Ignore };
                iconFill.style.position = Position.Absolute;
                iconFill.style.left = 8; iconFill.style.right = 8;
                iconFill.style.top = 8; iconFill.style.bottom = 8;
                iconFill.style.justifyContent = Justify.Center;
                iconFill.style.alignItems = Align.Stretch;

                Texture2D tex = ResolveItemIconForHolder(def != null ? def.Id : null, _unit);
                if (tex != null)
                {
                    var img = new Image { name = "hover_tooltip_art", image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.style.flexGrow = 1;
                    img.style.flexShrink = 1;
                    img.style.minWidth = 0;
                    img.style.minHeight = 0;
                    iconFill.Add(img);
                }
                else
                {
                    string nm = def != null && !string.IsNullOrEmpty(def.Name) ? def.Name : "?";
                    var fb = new Label(nm.Substring(0, Mathf.Min(2, nm.Length)).ToUpperInvariant()) { name = "hover_tooltip_art_fallback", pickingMode = PickingMode.Ignore };
                    fb.style.flexGrow = 1;
                    fb.style.unityTextAlign = TextAnchor.MiddleCenter;
                    fb.style.fontSize = artWidth * 0.28f;
                    fb.style.unityFontStyleAndWeight = FontStyle.Bold;
                    fb.style.color = tierCol;
                    iconFill.Add(fb);
                }
                frame.Add(iconFill);
            }
            artCol.Add(frame);
            return artCol;
        }

        private static void PaintAaa2DItemShowcaseBackdrop(Painter2D p, Rect r, Color accent)
        {
            if (r.width < 16f || r.height < 16f) return;
            float w = r.width;
            float h = r.height;

            // Gradiente sutil de estúdio escuro obsidiana em 8 camadas (sem disco/halo circular)
            const int bands = 8;
            float bandH = h / bands;
            for (int i = 0; i < bands; i++)
            {
                float t = (i + 0.5f) / bands;
                float dist = Mathf.Abs(t - 0.48f) * 2f;
                float lift = Mathf.Clamp01(1f - dist * dist);
                p.fillColor = new Color(
                    lift * 0.032f + accent.r * lift * 0.045f,
                    lift * 0.032f + accent.g * lift * 0.045f,
                    lift * 0.032f + accent.b * lift * 0.045f,
                    1f);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, i * bandH));
                p.LineTo(new Vector2(w, i * bandH));
                p.LineTo(new Vector2(w, (i + 1) * bandH + 1f));
                p.LineTo(new Vector2(0f, (i + 1) * bandH + 1f));
                p.ClosePath();
                p.Fill();
            }

            // Cantoneiras finas HUD + filete luminoso de raridade na base
            float m = 6f;
            float leg = Mathf.Min(11f, Mathf.Min(w, h) * 0.09f);
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.36f);
            p.lineWidth = 1.1f;
            p.BeginPath();
            p.MoveTo(new Vector2(m, m + leg)); p.LineTo(new Vector2(m, m)); p.LineTo(new Vector2(m + leg, m));
            p.MoveTo(new Vector2(w - m - leg, m)); p.LineTo(new Vector2(w - m, m)); p.LineTo(new Vector2(w - m, m + leg));
            p.MoveTo(new Vector2(m, h - m - leg)); p.LineTo(new Vector2(m, h - m)); p.LineTo(new Vector2(m + leg, h - m));
            p.MoveTo(new Vector2(w - m - leg, h - m)); p.LineTo(new Vector2(w - m, h - m)); p.LineTo(new Vector2(w - m, h - m - leg));
            p.Stroke();

            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.56f);
            p.lineWidth = 1.6f;
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.24f, h - 2.5f));
            p.LineTo(new Vector2(w * 0.76f, h - 2.5f));
            p.Stroke();
        }

        private static bool IsRightColumnVitalOrAttrStat(string statLabel)
        {
            return string.Equals(statLabel, "HP", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statLabel, "MP", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statLabel, "FOR", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statLabel, "INT", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statLabel, "DES", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statLabel, "VIT", StringComparison.OrdinalIgnoreCase);
        }

        private static VisualElement BuildAaaHoverStatRow(
            ItemStatDiffLine line,
            bool localizePetStats = false,
            GameLanguage petLang = GameLanguage.BR)
        {
            bool isUp = line.Direction == ItemStatComparisonDirection.Upgrade;
            bool isDown = line.Direction == ItemStatComparisonDirection.Downgrade;
            bool preLocalized = localizePetStats && petLang != GameLanguage.BR;

            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("pd-tip-stat-cell");
            if (isUp) row.AddToClassList("pd-tip-stat-cell--upgrade");
            else if (isDown) row.AddToClassList("pd-tip-stat-cell--downgrade");
            else row.AddToClassList("pd-tip-stat-cell--equal");

            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.backgroundColor = isUp
                ? new Color(0.097f, 0.097f, 0.097f, 0.78f)
                : (isDown ? new Color(0.132f, 0.038f, 0.068f, 0.76f) : new Color(0.06f, 0.05f, 0.02f, 0.78f));
            SetBorderWidth(row.style, 1f);
            SetBorderColor(row.style, isUp
                ? new Color(0.22f, 0.92f, 0.56f, 0.26f)
                : (isDown ? new Color(1.00f, 0.34f, 0.42f, 0.26f) : new Color(1.00f, 0.80f, 0.30f, 0.28f)));
            row.style.borderLeftWidth = 2.5f;
            row.style.borderLeftColor = isUp
                ? new Color(0.24f, 0.96f, 0.56f, 0.92f)
                : (isDown ? new Color(1.00f, 0.36f, 0.44f, 0.92f) : new Color(1.00f, 0.80f, 0.30f, 0.86f));
            SetBorderRadius(row.style, 5f);
            row.style.paddingLeft = 7; row.style.paddingRight = 6;
            row.style.paddingTop = 3; row.style.paddingBottom = 3;
            row.style.marginBottom = 4;

            string statLabel = line.StatLabel;
            if (preLocalized)
                statLabel = PetsTabLocalization.GetStatShortLabel(petLang, line.StatLabel);
            string colon = preLocalized ? LocalizedColon(petLang) : ": ";
            string valStr = line.IsPercent
                ? $"{statLabel}{colon}+{(int)Mathf.Round(line.CandidateValue)}%"
                : $"{statLabel}{colon}{(line.CandidateValue >= 0f ? "+" : "")}{(int)Mathf.Round(line.CandidateValue)}";

            var valLbl = new Label(valStr) { pickingMode = PickingMode.Ignore };
            if (preLocalized)
                valLbl.userData = PreLocalizedText.Marker;
            valLbl.AddToClassList("pd-tip-stat-val");
            if (isUp || isDown) valLbl.AddToClassList("pd-tip-stat-val--bold");
            valLbl.style.fontSize = 12f;
            valLbl.style.unityFontStyleAndWeight = (isUp || isDown) ? FontStyle.Bold : FontStyle.Normal;
            valLbl.style.color = new Color(0.91f, 0.95f, 0.99f, 1f);
            valLbl.style.marginRight = 5;
            row.Add(valLbl);

            int d = Mathf.RoundToInt(line.Delta);
            string diffStr = d > 0
                ? (line.IsPercent ? $"▲ +{d}%" : $"▲ +{d}")
                : (d < 0
                    ? (line.IsPercent ? $"▼ {d}%" : $"▼ {d}")
                    : "=");

            var diffLbl = new Label(diffStr) { pickingMode = PickingMode.Ignore };
            if (preLocalized)
                diffLbl.userData = PreLocalizedText.Marker;
            diffLbl.AddToClassList("pd-tip-stat-delta");
            diffLbl.AddToClassList(isUp ? "pd-tip-stat-delta--up" : (isDown ? "pd-tip-stat-delta--down" : "pd-tip-stat-delta--neutral"));
            diffLbl.style.fontSize = 11f;
            diffLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            diffLbl.style.color = isUp
                ? new Color(0.25f, 0.97f, 0.58f, 1f)
                : (isDown ? new Color(1.00f, 0.40f, 0.46f, 1f) : new Color(1.00f, 0.84f, 0.38f, 1f));
            diffLbl.style.backgroundColor = isUp
                ? new Color(0.194f, 0.194f, 0.194f, 0.72f)
                : (isDown ? new Color(0.260f, 0.055f, 0.095f, 0.72f) : new Color(0.14f, 0.11f, 0.03f, 0.72f));
            SetBorderRadius(diffLbl.style, 3f);
            diffLbl.style.paddingLeft = 4; diffLbl.style.paddingRight = 4;
            diffLbl.style.paddingTop = 1; diffLbl.style.paddingBottom = 1;
            row.Add(diffLbl);

            return row;
        }

        private static VisualElement BuildAaaNotchedDivider(Color lineColor, float marginBottom)
        {
            var div = new VisualElement { pickingMode = PickingMode.Ignore };
            div.style.height = 10;
            div.style.marginBottom = marginBottom;
            div.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D;
                var r = div.contentRect;
                if (r.width < 20f) return;
                float midX = r.width * 0.5f;
                float y = 3f;

                p.strokeColor = lineColor;
                p.lineWidth = 1.15f;
                p.BeginPath();
                p.MoveTo(new Vector2(0f, y));
                p.LineTo(new Vector2(midX - 6f, y));
                p.LineTo(new Vector2(midX, y + 5f));
                p.LineTo(new Vector2(midX + 6f, y));
                p.LineTo(new Vector2(r.width, y));
                p.Stroke();
            };
            return div;
        }

        /// <summary>
        /// Moldura cósmica sci-fi AAA (inspirada no 2º Print oficial):
        /// fundo obsidiana espacial profundo, borda chanfrada ciano luminosa, cantos dourados reforçados à esquerda,
        /// cantos prata-ciano à direita, barra de telemetria no topo direito, estrelas de bússola e micro-código de barras.
        /// </summary>
        private static void PaintAaaCosmicCardFrame(Painter2D p, Rect r, Color accentColor)
        {
            if (r.width < 32f || r.height < 32f) return;
            float w = r.width;
            float h = r.height;
            float c = 14f; // chanfro externo

            // 1. Fundo obsidiana-espacial profundo com contorno chanfrado (100% opaco e limpo)
            p.fillColor = new Color(0f, 0f, 0f, 1f);
            p.BeginPath();
            p.MoveTo(new Vector2(c, 1f));
            p.LineTo(new Vector2(w - c, 1f));
            p.LineTo(new Vector2(w - 1f, c));
            p.LineTo(new Vector2(w - 1f, h - c));
            p.LineTo(new Vector2(w - c, h - 1f));
            p.LineTo(new Vector2(c, h - 1f));
            p.LineTo(new Vector2(1f, h - c));
            p.LineTo(new Vector2(1f, c));
            p.ClosePath();
            p.Fill();

            // 2. Borda externa ciano-luminosa + micro-chanfro interno recuado discreto (sem poluir a vitrine 3D)
            p.strokeColor = new Color(0.30f, 0.84f, 0.98f, 0.78f);
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.MoveTo(new Vector2(c, 1.5f));
            p.LineTo(new Vector2(w - c, 1.5f));
            p.LineTo(new Vector2(w - 1.5f, c));
            p.LineTo(new Vector2(w - 1.5f, h - c));
            p.LineTo(new Vector2(w - c, h - 1.5f));
            p.LineTo(new Vector2(c, h - 1.5f));
            p.LineTo(new Vector2(1.5f, h - c));
            p.LineTo(new Vector2(1.5f, c));
            p.ClosePath();
            p.Stroke();

            float ins = 5.5f;
            float ic = 9.5f;
            p.strokeColor = new Color(0.38f, 0.86f, 1.00f, 0.16f);
            p.lineWidth = 1f;
            p.BeginPath();
            p.MoveTo(new Vector2(ic, ins));
            p.LineTo(new Vector2(w - ic, ins));
            p.LineTo(new Vector2(w - ins, ic));
            p.LineTo(new Vector2(w - ins, h - ic));
            p.LineTo(new Vector2(w - ic, h - ins));
            p.LineTo(new Vector2(ic, h - ins));
            p.LineTo(new Vector2(ins, h - ic));
            p.LineTo(new Vector2(ins, ic));
            p.ClosePath();
            p.Stroke();

            // 3. Cantoneiras metálicas DOURADAS reforçadas à esquerda (topo-esquerdo e base-esquerdo)
            Color goldOuter = new Color(0.92f, 0.75f, 0.36f, 0.96f);
            Color goldInner = new Color(1.00f, 0.92f, 0.66f, 0.84f);
            float arm = 26f;

            // Topo-Esquerdo (Dourado)
            p.strokeColor = goldOuter;
            p.lineWidth = 2.8f;
            p.BeginPath();
            p.MoveTo(new Vector2(2f, arm));
            p.LineTo(new Vector2(2f, c));
            p.LineTo(new Vector2(c, 2f));
            p.LineTo(new Vector2(arm + 8f, 2f));
            p.Stroke();

            p.strokeColor = goldInner;
            p.lineWidth = 1f;
            p.BeginPath();
            p.MoveTo(new Vector2(4.2f, arm - 4f));
            p.LineTo(new Vector2(4.2f, c + 1f));
            p.LineTo(new Vector2(c + 1f, 4.2f));
            p.LineTo(new Vector2(arm + 4f, 4.2f));
            p.Stroke();

            // Base-Esquerdo (Dourado)
            p.strokeColor = goldOuter;
            p.lineWidth = 2.8f;
            p.BeginPath();
            p.MoveTo(new Vector2(2f, h - arm));
            p.LineTo(new Vector2(2f, h - c));
            p.LineTo(new Vector2(c, h - 2f));
            p.LineTo(new Vector2(arm + 8f, h - 2f));
            p.Stroke();

            p.strokeColor = goldInner;
            p.lineWidth = 1f;
            p.BeginPath();
            p.MoveTo(new Vector2(4.2f, h - arm + 4f));
            p.LineTo(new Vector2(4.2f, h - c - 1f));
            p.LineTo(new Vector2(c + 1f, h - 4.2f));
            p.LineTo(new Vector2(arm + 4f, h - 4.2f));
            p.Stroke();

            // 4. Cantoneiras metálicas PRATA-CIANO à direita (topo-direito e base-direito)
            Color silverOuter = new Color(0.62f, 0.84f, 0.94f, 0.92f);
            Color silverInner = new Color(0.84f, 0.96f, 1.00f, 0.78f);

            // Topo-Direito
            p.strokeColor = silverOuter;
            p.lineWidth = 2.8f;
            p.BeginPath();
            p.MoveTo(new Vector2(w - arm - 8f, 2f));
            p.LineTo(new Vector2(w - c, 2f));
            p.LineTo(new Vector2(w - 2f, c));
            p.LineTo(new Vector2(w - 2f, arm));
            p.Stroke();

            p.strokeColor = silverInner;
            p.lineWidth = 1f;
            p.BeginPath();
            p.MoveTo(new Vector2(w - arm - 4f, 4.2f));
            p.LineTo(new Vector2(w - c - 1f, 4.2f));
            p.LineTo(new Vector2(w - 4.2f, c + 1f));
            p.LineTo(new Vector2(w - 4.2f, arm - 4f));
            p.Stroke();

            // Base-Direito
            p.strokeColor = silverOuter;
            p.lineWidth = 2.8f;
            p.BeginPath();
            p.MoveTo(new Vector2(w - arm - 8f, h - 2f));
            p.LineTo(new Vector2(w - c, h - 2f));
            p.LineTo(new Vector2(w - 2f, h - c));
            p.LineTo(new Vector2(w - 2f, h - arm));
            p.Stroke();

            // 5. Barra de telemetria ciano na borda superior direita (sempre fora da área interna)
            float barRight = w - 40f;
            float barW = 54f;
            float barX = barRight - barW;
            if (barX > 120f)
            {
                p.fillColor = new Color(accentColor.r * 0.45f + 0.18f, accentColor.g * 0.45f + 0.48f, accentColor.b * 0.45f + 0.54f, 0.88f);
                p.BeginPath();
                p.MoveTo(new Vector2(barX, 2f));
                p.LineTo(new Vector2(barX + barW * 0.64f, 2f));
                p.LineTo(new Vector2(barX + barW * 0.64f, 5f));
                p.LineTo(new Vector2(barX, 5f));
                p.ClosePath();
                p.Fill();

                p.strokeColor = new Color(0.52f, 0.90f, 1.00f, 0.58f);
                p.lineWidth = 1f;
                p.BeginPath();
                p.MoveTo(new Vector2(barX, 2f));
                p.LineTo(new Vector2(barRight, 2f));
                p.LineTo(new Vector2(barRight, 5f));
                p.LineTo(new Vector2(barX, 5f));
                p.ClosePath();
                p.Stroke();

                // 3 barras diagonais "///" à esquerda da telemetria
                p.strokeColor = new Color(0.52f, 0.90f, 1.00f, 0.80f);
                p.lineWidth = 1.3f;
                for (int s = 0; s < 3; s++)
                {
                    float sx = barX - 8f - s * 5f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(sx, 5f));
                    p.LineTo(new Vector2(sx + 3f, 2f));
                    p.Stroke();
                }
            }

            // 6. Filetes luminosos de energia na cor de raridade (topo central e base central)
            p.strokeColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.62f);
            p.lineWidth = 2f;
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.24f, 1.5f));
            p.LineTo(new Vector2(w * 0.54f, 1.5f));
            p.MoveTo(new Vector2(w * 0.28f, h - 1.5f));
            p.LineTo(new Vector2(w * 0.72f, h - 1.5f));
            p.Stroke();
        }

        private static void PaintCompassStar(Painter2D p, Vector2 center, float radius, Color color)
        {
            p.strokeColor = color;
            p.lineWidth = 1.15f;
            p.BeginPath();
            p.MoveTo(new Vector2(center.x - radius, center.y));
            p.LineTo(new Vector2(center.x + radius, center.y));
            p.MoveTo(new Vector2(center.x, center.y - radius));
            p.LineTo(new Vector2(center.x, center.y + radius));
            float diag = radius * 0.45f;
            p.MoveTo(new Vector2(center.x - diag, center.y - diag));
            p.LineTo(new Vector2(center.x + diag, center.y + diag));
            p.MoveTo(new Vector2(center.x + diag, center.y - diag));
            p.LineTo(new Vector2(center.x - diag, center.y + diag));
            p.Stroke();
        }

        private static void PaintAaaShowcaseSocket(Painter2D p, Rect r, Color haloColor)
        {
            if (r.width < 16f || r.height < 16f) return;
            float w = r.width;
            float h = r.height;
            float c = 9f;

            p.fillColor = new Color(0f, 0f, 0f, 1f);
            p.BeginPath();
            p.MoveTo(new Vector2(c, 1f));
            p.LineTo(new Vector2(w - c, 1f));
            p.LineTo(new Vector2(w - 1f, c));
            p.LineTo(new Vector2(w - 1f, h - c));
            p.LineTo(new Vector2(w - c, h - 1f));
            p.LineTo(new Vector2(c, h - 1f));
            p.LineTo(new Vector2(1f, h - c));
            p.LineTo(new Vector2(1f, c));
            p.ClosePath();
            p.Fill();

            // (sem disco/halo circular atrás da arte: o item flutua limpo sobre o painel sólido)

            // Contorno chanfrado ciano/raridade
            p.strokeColor = new Color(haloColor.r, haloColor.g, haloColor.b, 0.58f);
            p.lineWidth = 1.3f;
            p.BeginPath();
            p.MoveTo(new Vector2(c, 1f));
            p.LineTo(new Vector2(w - c, 1f));
            p.LineTo(new Vector2(w - 1f, c));
            p.LineTo(new Vector2(w - 1f, h - c));
            p.LineTo(new Vector2(w - c, h - 1f));
            p.LineTo(new Vector2(c, h - 1f));
            p.LineTo(new Vector2(1f, h - c));
            p.LineTo(new Vector2(1f, c));
            p.ClosePath();
            p.Stroke();
        }

        private static void PaintAaaVerdictBanner(Painter2D p, Rect r, Color verdictColor)
        {
            if (r.width < 20f || r.height < 12f) return;
            float w = r.width;
            float h = r.height;
            float midX = w * 0.5f;
            float bottomY = h - 4.5f;

            // Base 100% opaca + tinta futurista na cor do veredito
            p.fillColor = new Color(0.020f, 0.020f, 0.020f, 1f);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 0f));
            p.LineTo(new Vector2(w, 0f));
            p.LineTo(new Vector2(w, bottomY));
            p.LineTo(new Vector2(0f, bottomY));
            p.ClosePath();
            p.Fill();

            p.fillColor = new Color(verdictColor.r, verdictColor.g, verdictColor.b, 0.16f);
            p.BeginPath();
            p.MoveTo(new Vector2(3f, 1f));
            p.LineTo(new Vector2(w, 1f));
            p.LineTo(new Vector2(w, bottomY));
            p.LineTo(new Vector2(3f, bottomY));
            p.ClosePath();
            p.Fill();

            // Barra lateral esquerda luminosa (accent bar AAA sci-fi)
            p.fillColor = new Color(verdictColor.r, verdictColor.g, verdictColor.b, 0.94f);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 1f));
            p.LineTo(new Vector2(3.5f, 1f));
            p.LineTo(new Vector2(3.5f, bottomY));
            p.LineTo(new Vector2(0f, bottomY));
            p.ClosePath();
            p.Fill();

            // Linha superior fina
            p.strokeColor = new Color(verdictColor.r, verdictColor.g, verdictColor.b, 0.44f);
            p.lineWidth = 1f;
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 1f));
            p.LineTo(new Vector2(w, 1f));
            p.Stroke();

            // Linha inferior com entalhe central em V
            p.strokeColor = new Color(verdictColor.r, verdictColor.g, verdictColor.b, 0.72f);
            p.lineWidth = 1.15f;
            p.BeginPath();
            p.MoveTo(new Vector2(0f, bottomY));
            p.LineTo(new Vector2(midX - 5.5f, bottomY));
            p.LineTo(new Vector2(midX, h - 0.5f));
            p.LineTo(new Vector2(midX + 5.5f, bottomY));
            p.LineTo(new Vector2(w, bottomY));
            p.Stroke();
        }

        private void PositionHoverTooltip(Vector2 worldPointerPos)
        {
            if (_hoverCompareTooltip == null || _overlay == null) return;
            if (_hoverTooltipPinned) return;
            _hoverLastPointerPos = worldPointerPos;
            Vector2 local = _overlay.WorldToLocal(worldPointerPos);
            float overlayW = _overlay.layout.width > 100f ? _overlay.layout.width : 1920f;
            float overlayH = _overlay.layout.height > 100f ? _overlay.layout.height : 1080f;

            float tipW = _hoverCompareTooltip.layout.width > 60f
                ? _hoverCompareTooltip.layout.width
                : (_hoverCompareTooltip.style.width.value.value > 60f ? _hoverCompareTooltip.style.width.value.value : 448f);
            float tipH = _hoverCompareTooltip.layout.height > 60f ? _hoverCompareTooltip.layout.height : 360f;

            // Abre à direita do cursor; se não couber, vira limpo para a esquerda!
            float x = local.x + 22f;
            if (x + tipW > overlayW - 14f)
                x = local.x - tipW - 20f;
            x = Mathf.Clamp(x, 12f, Mathf.Max(12f, overlayW - tipW - 12f));

            float y = Mathf.Clamp(local.y - 24f, 12f, Mathf.Max(12f, overlayH - tipH - 12f));
            _hoverCompareTooltip.style.left = x;
            _hoverCompareTooltip.style.top = y;
        }

        private void HideHoverComparisonTooltip(bool force = false)
        {
            if (!force && _hoverTooltipPinned && (_hoverTooltipPointerInside || IsAltModifierHeld()))
                return;

            _hoverTooltipPinned = false;
            _hoverTooltipPointerInside = false;
            _hoverTooltipHas3D = false;
            _hoverTooltip3DViewport = null;
            _hoverTooltipItemDef = null;

            if (_hoverCompareTooltip != null)
            {
                _hoverCompareTooltip.pickingMode = PickingMode.Ignore;
                _hoverCompareTooltip.style.display = DisplayStyle.None;
            }
            Item3DInspectionStage.ReleaseOwnerIfExists(HoverTooltip3DOwnerKey);
        }

        private void PlayOverloadVoiceLine()
        {
            if (_voiceService != null)
            {
                _voiceService.PlayLocalizedOverweightLine(GameSettingsManager.CurrentLanguage);
            }
        }

        // =========================================================================
        // 4. ABA DE EQUIPAMENTOS (ORBITAL / PAPER DOLL) — implementada em SplitCharacterModalPanel.Equipment.cs
        // =========================================================================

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
                    var lockPill = new Label($"Nv.{reqLv}");
                    lockPill.style.fontSize = 9;
                    lockPill.style.color = new Color(0.62f, 0.56f, 0.42f);
                    lockPill.style.backgroundColor = new Color(0.036f, 0.036f, 0.036f, 0.85f);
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
                        if (!PassMenuGemGate(GemWorkbenchOperation.Unsocket)) return;
                        if (GemSocketManager.UnsocketGem(_unit, capturedSlot, capturedIdx, _inventory, out string msg))
                        {
                            GemWorkbenchAccess.RecordMutation(GemWorkbenchVenue.MenuAnywhere);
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
                        if (!PassMenuGemGate(GemWorkbenchOperation.Socket)) return;
                        if (GemSocketManager.SocketGem(_unit, capturedSlot, capturedIdx, targetGem, _inventory, out string msg))
                        {
                            GemWorkbenchAccess.RecordMutation(GemWorkbenchVenue.MenuAnywhere);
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
                    addBtn.style.backgroundColor = new Color(0.055f, 0.055f, 0.055f, 0.90f);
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

            var header = new Label($"✦ GEMAS / RUNAS NA BOLSA & COMBINAÇÃO 2→1 ({gems.Count} tipos · {_inventory.Gold} SOB)");
            header.AddToClassList("pd-subtitle");
            header.style.color = new Color(0.45f, 0.94f, 1.00f);
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.fontSize = 14f;
            header.style.marginTop = 12;
            header.style.marginBottom = 8;
            parent.Add(header);

            float vitrineSize = gems.Count <= 2 ? 112f : 88f;

            foreach (var (gemId, def, qty, tier) in gems)
            {
                bool isActive = string.Equals(activeGemId, gemId, StringComparison.OrdinalIgnoreCase);
                Color gemAccent = ResolveGemVisualAccent(gemId, def);
                Color rarityColor = GetTierHighlightColor(def.RarityTier);

                var row = new VisualElement { name = $"gem_workshop_row_{gemId}" };
                row.AddToClassList("pd-attr-row");
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.backgroundColor = isActive ? GemCardHoverBg : GemCardSolidBg;
                row.style.paddingLeft = 10; row.style.paddingRight = 12;
                row.style.paddingTop = 9; row.style.paddingBottom = 9;
                row.style.marginBottom = 7;
                SetBorderWidth(row.style, isActive ? 2f : 1.4f);
                SetBorderColor(row.style, isActive ? CosmicTheme.Gold : CosmicTheme.WithAlpha(gemAccent, 0.62f));
                SetBorderRadius(row.style, 9f);

                Texture2D gTex = ResolveItemIconTexture(gemId);
                var gThumb = BuildGemShowcaseVitrine(gTex, vitrineSize, gemAccent, isActive, $"T{Mathf.Clamp(tier, 1, 6)}", $"×{qty}");
                gThumb.style.marginRight = 14;
                row.Add(gThumb);

                var gInfo = new VisualElement();
                gInfo.style.flexGrow = 1;
                gInfo.style.flexShrink = 1;
                gInfo.style.minWidth = 0;
                gInfo.style.marginRight = 10;
                var gName = new Label($"{def.Name}  ×{qty}");
                gName.style.fontSize = gems.Count <= 2 ? 16f : 14.5f;
                gName.style.unityFontStyleAndWeight = FontStyle.Bold;
                gName.style.color = rarityColor;
                gName.style.textShadow = CosmicUi.Glow(gemAccent, 5f, 0.35f);
                gName.style.whiteSpace = WhiteSpace.Normal;
                gName.style.marginBottom = 6;
                gInfo.Add(gName);
                gInfo.Add(BuildGemBonusPlate(GemSocketManager.BuildGemShortBonusText(def), isActive ? CosmicTheme.Gold : gemAccent, gems.Count <= 2 ? 13.5f : 12.5f, centered: false));
                row.Add(gInfo);

                var actionsCol = new VisualElement();
                actionsCol.style.flexDirection = FlexDirection.Column;
                actionsCol.style.alignItems = Align.Stretch;
                actionsCol.style.flexShrink = 0;

                string capturedGemId = gemId;
                var selectBtn = new Button(() =>
                {
                    _selectedGemIdForSocket = capturedGemId;
                    _feedback?.ShowToast($"Gema ativa para engaste: {def.Name}", CombatFeedbackStyle.AchievementToast, 1.8f, ResolveItemIconTexture(capturedGemId));
                    RefreshActiveTabContent();
                }) { text = isActive ? "✓ ATIVA" : "USAR" };
                selectBtn.AddToClassList(isActive ? "pd-btn-primary" : "pd-btn-secondary");
                selectBtn.style.fontSize = 11;
                selectBtn.style.paddingTop = 5;
                selectBtn.style.paddingBottom = 5;
                selectBtn.style.paddingLeft = 10;
                selectBtn.style.paddingRight = 10;
                selectBtn.style.marginBottom = 4;
                selectBtn.style.flexShrink = 0;
                actionsCol.Add(selectBtn);

                if (qty >= GemSocketManager.FusionRequiredCount && tier < GemSocketCatalog.TierCount)
                {
                    int sovereignCost = GemSocketManager.GetFusionSovereignCost(tier);
                    int chancePct = GemSocketManager.GetFusionSuccessChancePercent(tier);
                    var fuseBtn = new Button(() =>
                    {
                        if (!PassMenuGemGate(GemWorkbenchOperation.Fuse)) return;
                        var outcome = GemSocketManager.TryFuseTwoGems(capturedGemId, _inventory, out string upgradedId, out string msg);
                        if (outcome != GemFusionOutcome.Invalid) GemWorkbenchAccess.RecordMutation(GemWorkbenchVenue.MenuAnywhere);
                        if (outcome == GemFusionOutcome.Succeeded)
                        {
                            _selectedGemIdForSocket = upgradedId;
                            _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 2.4f, ResolveItemIconTexture(upgradedId));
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
                    }) { text = $"COMBINAR 2→1 · {chancePct}% ({sovereignCost} SOB)" };
                    fuseBtn.AddToClassList("pd-btn-gold");
                    fuseBtn.style.fontSize = 10.5f;
                    fuseBtn.style.paddingTop = 5;
                    fuseBtn.style.paddingBottom = 5;
                    fuseBtn.style.paddingLeft = 10;
                    fuseBtn.style.paddingRight = 10;
                    fuseBtn.style.flexShrink = 0;
                    actionsCol.Add(fuseBtn);
                }

                row.Add(actionsCol);
                parent.Add(row);
            }
        }

        // A antiga aba ITENS (Poções e cura) foi removida e substituída pela aba CLÃ (SplitCharacterModalPanel.ClanTab.cs).
        // TryConsumeItem permanece ativo para o menu de contexto (clique direito) na grade do Inventário 10×8.
        private bool TryConsumeItem(string itemId, out string msg)
        {
            if (_unit == null)
            {
                msg = "Nenhum herói selecionado.";
                return false;
            }
            if (PotionBuffSystem.IsBuffPotion(itemId))
                return PotionBuffSystem.DrinkBuffPotion(_unit, itemId, _backpack, _inventory, out msg);

            var def = ItemCatalog.Get(itemId);
            if (def != null && def.Category == ItemCategory.Food)
                return ConsumableAndFoodRules.EatBuffFood(_unit, itemId, _inventory, out msg);

            return ConsumableAndFoodRules.UseMedicalItem(itemId, _unit, _backpack, _inventory, requireBackpackOnly: false, out msg);
        }

        private bool TryConsumeItemFromPlacement(string itemId, string placementId, out string msg)
        {
            if (_unit == null)
            {
                msg = "Nenhum herói selecionado.";
                return false;
            }
            if (PotionBuffSystem.IsBuffPotion(itemId))
                return PotionBuffSystem.DrinkBuffPotion(
                    _unit, itemId, _backpack, _inventory, out msg,
                    preferMainInventoryOverBackpack: true, preferredPlacementId: placementId);

            var def = ItemCatalog.Get(itemId);
            if (def != null && def.Category == ItemCategory.Food)
                return ConsumableAndFoodRules.EatBuffFood(
                    _unit, itemId, _inventory, out msg, preferredPlacementId: placementId);

            return ConsumableAndFoodRules.UseMedicalItem(
                itemId, _unit, _backpack, _inventory, requireBackpackOnly: false, out msg,
                preferMainInventoryOverBackpack: true, preferredPlacementId: placementId);
        }

        private static string BuildItemShortBonusText(ItemDefinition def)
        {
            return BuildItemShortBonusText(def, UniqueWeaponScalingSystem.MaxCharacterLevel);
        }

        private static string BuildItemShortBonusText(ItemDefinition def, int holderLevel)
        {
            if (def == null) return "";
            int atk = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusAtk, holderLevel);
            int mag = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMag, holderLevel);
            int defense = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusDef, holderLevel);
            int mdef = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMDef, holderLevel);
            int speed = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusSpeed, holderLevel);
            int maxHp = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMaxHp, holderLevel);
            int maxMp = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMaxMp, holderLevel);
            float atkSpd = UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusAttackSpeedPercent, holderLevel);
            float elemRes = UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusElementalResistPercent, holderLevel);
            float debuffRes = UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusDebuffResistPercent, holderLevel);

            var sb = new System.Text.StringBuilder();
            if (atk != 0) sb.Append($"ATQ +{atk}  ");
            if (mag != 0) sb.Append($"MAG +{mag}  ");
            if (defense != 0) sb.Append($"DEF +{defense}  ");
            if (mdef != 0) sb.Append($"DEF.M +{mdef}  ");
            if (speed != 0) sb.Append($"VEL +{speed}  ");
            if (maxHp != 0) sb.Append($"HP +{maxHp}  ");
            if (maxMp != 0) sb.Append($"MP +{maxMp}  ");
            if (atkSpd > 0f) sb.Append($"{AttackSpeedRules.ShortPt} {AttackSpeedRules.FormatSigned(AttackSpeedRules.PercentBonusAsAttacksPerSecond(atkSpd), PlanetDiscover.Core.GameLanguage.BR)}  ");
            if (elemRes > 0f) sb.Append($"Res. Elem. +{(int)Math.Round(elemRes * 100f)}%  ");
            if (debuffRes > 0f) sb.Append($"Res. Efeitos +{(int)Math.Round(debuffRes * 100f)}%  ");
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
            if (g.BonusAttackSpeedPercent > 0f) parts.Append($"{AttackSpeedRules.ShortPt} {AttackSpeedRules.FormatSigned(AttackSpeedRules.PercentBonusAsAttacksPerSecond(g.BonusAttackSpeedPercent), PlanetDiscover.Core.GameLanguage.BR)}  ");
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
            return parts.Length > 0 ? $"Passivas Ativas: {parts.ToString().Trim()}" : "";
        }

        private static readonly Dictionary<string, Texture2D> ItemIconCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Ícone considerando o portador (Espada do Destino mostra a lâmina-borboleta só no Kael).</summary>
        public static Texture2D ResolveItemIconForHolder(string itemId, CombatUnitState holder)
        {
            var ov = KaelButterflySwordVisual.ResolveIconOverride(itemId, holder, KaelButterflySwordVisual.ProtagonistIsFemale());
            return ov != null ? ov : ResolveItemIconTexture(itemId);
        }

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
            if (low.StartsWith("gem_rubi_")) return "frag_02_vida";      // cristal rubi-âmbar (arte 2)
            if (low.StartsWith("gem_safira_")) return "frag_03_energia";  // pilar azul-ciano (arte 3)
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
            if (low.StartsWith("luv_"))
            {
                if (low.Contains("_t6")) return "luv_t6_manoplas_chi_primordial";
                if (low.Contains("_t5")) return "luv_t5_luvas_arquiteto";
                if (low.Contains("_t4")) return "luv_t4_manoplas_ouro_solar";
                if (low.Contains("_t3")) return "luv_t3_luvas_conduite";
                if (low.Contains("_t2")) return "luv_t2_manoplas_titanio";
                return "luv_t1_luvas_taticas";
            }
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
                    case EquipmentSlot.Forearm: return "eq_forearm_bracer";
                    case EquipmentSlot.Arm: return "eq_arm_vambrace";
                    case EquipmentSlot.Gloves: return "luv_t1_luvas_taticas";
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
        // 5. COLUNA DA DIREITA (FULL SCREEN AAA): HERÓI 3D GIGANTE EM SANTUÁRIO FULL-BLEED RESPONSIVO
        // =========================================================================
        private void BuildRightHeroColumn(VisualElement rightCol)
        {
            rightCol.Clear();
            rightCol.style.position = Position.Relative;
            rightCol.style.paddingLeft = 0;
            rightCol.style.paddingRight = 0;
            rightCol.style.paddingTop = 0;
            rightCol.style.paddingBottom = 0;

            // Container full-bleed 100% × 100%: palco ocupa a coluna inteira de ponta a ponta; nome e controles flutuam sobre o santuário
            var pedestalBox = new VisualElement { name = "hero_preview_box" };
            _heroPedestalBox = pedestalBox;
            pedestalBox.style.position = Position.Relative;
            pedestalBox.style.flexDirection = FlexDirection.Column;
            pedestalBox.style.alignItems = Align.Stretch;
            pedestalBox.style.justifyContent = Justify.Center;
            pedestalBox.style.width = Length.Percent(100);
            pedestalBox.style.height = Length.Percent(100);
            pedestalBox.style.flexGrow = 1;
            pedestalBox.style.flexShrink = 1;
            pedestalBox.style.minHeight = 0;
            pedestalBox.style.paddingTop = 0;
            pedestalBox.style.paddingBottom = 0;
            pedestalBox.style.overflow = Overflow.Hidden;
            SetBorderRadius(pedestalBox.style, 10f);

            // Identidade flutuante limpa no topo (APENAS o nome dourado do personagem — Nível e HP/MP removidos visualmente)
            var infoCol = new VisualElement { name = "hero_preview_info", pickingMode = PickingMode.Ignore };
            infoCol.style.position = Position.Absolute;
            infoCol.style.top = 10;
            infoCol.style.left = 0;
            infoCol.style.right = 0;
            infoCol.style.flexDirection = FlexDirection.Column;
            infoCol.style.alignItems = Align.Center;
            infoCol.style.flexShrink = 0;

            _heroInfoName = new Label { pickingMode = PickingMode.Ignore };
            _heroInfoName.AddToClassList("pd-title");
            CosmicNameStyle.Apply(_heroInfoName, 32f);
            _heroInfoName.style.unityTextAlign = TextAnchor.MiddleCenter;
            _heroInfoName.style.marginBottom = 0;
            _heroInfoName.style.whiteSpace = WhiteSpace.Normal;
            _heroInfoName.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 10f, color = new Color(0f, 0f, 0f, 0.92f) };

            // Nível e barras HP/MP ocultos na vitrine AAA (mantidos populados silenciosamente apenas para compatibilidade interna)
            _heroInfoLevel = new Label { pickingMode = PickingMode.Ignore };
            _heroInfoLevel.style.display = DisplayStyle.None;
            _heroInfoVitals = new Label { pickingMode = PickingMode.Ignore };
            _heroInfoVitals.enableRichText = true;
            _heroInfoVitals.style.display = DisplayStyle.None;
            var vitalsBarsRow = BuildHeroShowcaseVitalBars();
            vitalsBarsRow.style.display = DisplayStyle.None;

            infoCol.Add(_heroInfoName);
            infoCol.Add(_heroInfoLevel);
            infoCol.Add(vitalsBarsRow);
            infoCol.Add(_heroInfoVitals);

            var stage = new VisualElement { name = "hero_preview_stage" };
            _heroStageSquare = stage;
            float initialStageSize = InventorySidebarLayout.FullScreenHeroStageSize(1920f, 1080f);
            stage.style.width = Length.Percent(100);
            stage.style.height = Length.Percent(100);
            stage.style.flexGrow = 1;
            stage.style.flexShrink = 1;
            stage.style.position = Position.Relative;
            stage.style.overflow = Overflow.Hidden;
            stage.tooltip = "Arraste para girar/orbitar o personagem 3D · Scroll para zoom";
            stage.style.backgroundColor = new Color(0f, 0f, 0f, 1f);

            var sanctuaryTex = Resources.Load<Texture2D>("Textures/UI/party/bg_party_formation_sanctuary");
            var pedestalTex = Resources.Load<Texture2D>("Textures/UI/panels/bg_hero_pedestal_sidebar");

            // CAMADA 0 (FUNDO FULL-BLEED INVARIANTEMENTE >= 1.06 COM PARALLAX): vive direto em `stage` (com overflow: hidden),
            // desacoplado de `envBack` para JAMAIS encolher ou revelar bordas pretas no zoom-out máximo!
            var sanctuaryBg = new VisualElement { name = "hero_stage_sanctuary_bg", pickingMode = PickingMode.Ignore };
            _heroStageSanctuaryBg = sanctuaryBg;
            sanctuaryBg.style.position = Position.Absolute;
            sanctuaryBg.style.left = 0;
            sanctuaryBg.style.right = 0;
            sanctuaryBg.style.top = 0;
            sanctuaryBg.style.bottom = 0;
            sanctuaryBg.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50), 0f);
            sanctuaryBg.style.scale = new Scale(new Vector3(DefaultSanctuaryBgScale, DefaultSanctuaryBgScale, 1f));
            sanctuaryBg.style.translate = new Translate(0f, 0f, 0f);
            if (sanctuaryTex != null)
            {
                sanctuaryBg.style.backgroundImage = new StyleBackground(sanctuaryTex);
                sanctuaryBg.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                sanctuaryBg.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                sanctuaryBg.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            }
            else if (pedestalTex != null)
            {
                sanctuaryBg.style.backgroundImage = new StyleBackground(pedestalTex);
                sanctuaryBg.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }
            stage.Add(sanctuaryBg);

            // CAMADA 0.5: Véu atmosférico 100% full-bleed fixo em `stage` (nunca encolhe -> elimina caixa retangular fantasma interna!)
            var atmoScrim = new VisualElement { name = "hero_stage_atmo_scrim", pickingMode = PickingMode.Ignore };
            atmoScrim.style.position = Position.Absolute;
            atmoScrim.style.left = 0; atmoScrim.style.right = 0; atmoScrim.style.top = 0; atmoScrim.style.bottom = 0;
            atmoScrim.style.backgroundColor = new Color(0f, 0f, 0f, 0.24f);
            stage.Add(atmoScrim);

            // Cenário de primeiro plano (mandala + plataforma): escala 1:1 com a câmera 3D para manter os pés cravados no disco
            var envBack = NewHeroEnvLayer("hero_stage_env_back");
            _heroStageEnvBack = envBack;
            stage.Add(envBack);

            // CAMADA 1 (ATRÁS DA PLATAFORMA E DO PERSONAGEM): Mandala zodiacal giratória sincronizada com o giro 3D
            _heroStageRing = BuildHeroCosmicConstellationHalo();
            envBack.Add(_heroStageRing);

            // CAMADA 2 (NA FRENTE DA MANDALA, EMBAIXO DOS PÉS): Plataforma física do pedestal centralizada nos pés
            var platformLayer = new VisualElement { name = "hero_pedestal_platform_layer", pickingMode = PickingMode.Ignore };
            platformLayer.style.position = Position.Absolute;
            platformLayer.style.left = 0;
            platformLayer.style.right = 0;
            platformLayer.style.bottom = 0;
            platformLayer.style.backgroundColor = Color.clear;
            var isolatedPlatformTex = pedestalTex ?? Resources.Load<Texture2D>("Textures/UI/panels/bg_hero_pedestal_sidebar");
            if (isolatedPlatformTex != null)
            {
                platformLayer.style.height = Length.Percent(24);
                platformLayer.style.overflow = Overflow.Hidden;
                var innerPlatform = new VisualElement { name = "hero_pedestal_platform_inner", pickingMode = PickingMode.Ignore };
                innerPlatform.style.position = Position.Absolute;
                innerPlatform.style.left = 0;
                innerPlatform.style.bottom = 0;
                innerPlatform.style.width = initialStageSize;
                innerPlatform.style.height = initialStageSize;
                innerPlatform.style.backgroundImage = new StyleBackground(isolatedPlatformTex);
                innerPlatform.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                innerPlatform.style.opacity = 0.88f;
                platformLayer.Add(innerPlatform);
            }
            envBack.Add(platformLayer);

            // Arrastar com o botão esquerdo ou direito diretamente sobre o santuário orbita o herói 3D e move o parallax do fundo
            stage.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 && evt.button != 1) return;
                _isDraggingHeroStage = true;
                _lastHeroDragX = evt.position.x;
                _lastHeroDragY = evt.position.y;
                stage.CapturePointer(evt.pointerId);
            });
            stage.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_isDraggingHeroStage || _heroStage == null) return;
                float dx = evt.position.x - _lastHeroDragX;
                float dy = evt.position.y - _lastHeroDragY;
                _lastHeroDragX = evt.position.x;
                _lastHeroDragY = evt.position.y;
                if (Mathf.Abs(dx) > 0.05f || Mathf.Abs(dy) > 0.05f)
                    _heroStage.OrbitCamera(-dx * 0.55f, dy * 0.25f);
            });
            stage.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!_isDraggingHeroStage) return;
                _isDraggingHeroStage = false;
                if (stage.HasPointerCapture(evt.pointerId))
                    stage.ReleasePointer(evt.pointerId);
            });

            // CAMADA 3 (EM CIMA DA PLATAFORMA): Modelo 3D GIGANTE 100% transparente sem distorcer (RT acompanha aspecto 1:1 do viewport)
            _hero3DImage = new Image { name = "hero_preview_rt" };
            _hero3DImage.scaleMode = ScaleMode.ScaleToFit;
            _hero3DImage.pickingMode = PickingMode.Ignore;
            _hero3DImage.style.position = Position.Absolute;
            _hero3DImage.style.left = 0;
            _hero3DImage.style.right = 0;
            _hero3DImage.style.top = 0;
            _hero3DImage.style.bottom = 0;
            _hero3DImage.style.backgroundColor = Color.clear;
            _hero3DImage.style.borderTopWidth = 0;
            _hero3DImage.style.borderBottomWidth = 0;
            _hero3DImage.style.borderLeftWidth = 0;
            _hero3DImage.style.borderRightWidth = 0;
            _hero3DImage.style.borderTopColor = Color.clear;
            _hero3DImage.style.borderBottomColor = Color.clear;
            _hero3DImage.style.borderLeftColor = Color.clear;
            _hero3DImage.style.borderRightColor = Color.clear;
            if (_heroStage != null && _heroStage.StageTexture != null)
                _hero3DImage.image = _heroStage.StageTexture;
            stage.Add(_hero3DImage);

            // Camada frontal (pulso das runas + placa de Poder de Combate): grudada na plataforma no zoom
            var envFront = NewHeroEnvLayer("hero_stage_env_front");
            _heroStageEnvFront = envFront;
            stage.Add(envFront);

            // CAMADA 4: Pulso ascendente de energia pelas runas do pedestal ao equipar qualquer peça
            _heroPedestalPulseOverlay = new VisualElement { name = "hero_pedestal_energy_pulse", pickingMode = PickingMode.Ignore };
            _heroPedestalPulseOverlay.style.position = Position.Absolute;
            _heroPedestalPulseOverlay.style.left = 0; _heroPedestalPulseOverlay.style.right = 0;
            _heroPedestalPulseOverlay.style.top = 0; _heroPedestalPulseOverlay.style.bottom = 0;
            _heroPedestalPulseOverlay.generateVisualContent += ctx => PaintPedestalEquipEnergyPulse(ctx, _heroPedestalPulseOverlay.contentRect);
            envFront.Add(_heroPedestalPulseOverlay);

            // CAMADA 5: PLACA DE PODER DE COMBATE gravada na base do pedestal; faísca passa atrás do herói
            _combatPowerPlaque = new CombatPowerPlaque(() => _unit);
            _combatPowerPlaque.AttachTo(stage, _hero3DImage);
            envBack.Add(_combatPowerPlaque.SparkLayer);
            envFront.Add(_combatPowerPlaque);
            _appliedHeroEnvScale = -1f;
            _appliedHeroEnvOffsetPx = float.NaN;
            _appliedHeroBgScale = -1f;
            _appliedHeroParallaxX = float.NaN;
            _appliedHeroParallaxY = float.NaN;
            _heroRingAngle = 0f;
            _appliedHeroRingAngle = float.NaN;

            // Coluna direita full-bleed: palco ocupa 100% da largura e 100% da altura da coluna
            _orbitalLeftCol = null;
            _orbitalRightCol = null;
            var stageHost = new VisualElement { name = "hero_showcase_stage_host" };
            _heroStageHost = stageHost;
            stageHost.style.position = Position.Relative;
            stageHost.style.flexDirection = FlexDirection.Row;
            stageHost.style.alignItems = Align.Stretch;
            stageHost.style.justifyContent = Justify.Center;
            stageHost.style.flexGrow = 1;
            stageHost.style.flexShrink = 1;
            stageHost.style.minHeight = 0;
            stageHost.style.width = Length.Percent(100);
            stageHost.style.height = Length.Percent(100);
            stageHost.style.overflow = Overflow.Hidden;
            stageHost.Add(stage);
            stageHost.RegisterCallback<GeometryChangedEvent>(_ => FitHeroStageToHost());
            // Rolar o scroll do mouse sobre o santuário aproxima/afasta o zoom da câmera 3D junto com o cenário
            stageHost.RegisterCallback<WheelEvent>(evt =>
            {
                if (_heroStage == null || Mathf.Approximately(evt.delta.y, 0f)) return;
                _heroStage.ZoomCamera(evt.delta.y);
                SyncHeroStageEnvironmentWithCamera();
                _hero3DImage?.MarkDirtyRepaint();
                evt.StopPropagation();
            }, TrickleDown.TrickleDown);

            // Controles de rotação translúcidos flutuando na borda inferior (sem roubar altura do fundo full-bleed)
            var rotCol = new VisualElement { name = "hero_preview_rotate", pickingMode = PickingMode.Ignore };
            rotCol.style.position = Position.Absolute;
            rotCol.style.left = 0;
            rotCol.style.right = 0;
            rotCol.style.bottom = 8;
            rotCol.style.flexShrink = 0;
            rotCol.style.flexDirection = FlexDirection.Row;
            rotCol.style.justifyContent = Justify.Center;
            rotCol.style.alignItems = Align.Center;

            var rotLeft = new Button(() =>
            {
                if (_heroStage != null) _heroStage.RotateCharacter(-20f);
            }) { text = "◂  Girar" };
            rotLeft.AddToClassList("pd-btn-secondary");
            rotLeft.style.marginRight = 8;
            rotLeft.style.height = 30;
            rotLeft.style.paddingLeft = 14;
            rotLeft.style.paddingRight = 14;
            rotLeft.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.80f);
            rotLeft.tooltip = "Girar esquerda";

            var rotReset = new Button(() =>
            {
                _heroStage?.ResetCameraOrbit();
                SyncHeroStageEnvironmentWithCamera();
            }) { text = "Frente" };
            rotReset.AddToClassList("pd-btn-secondary");
            rotReset.style.marginRight = 8;
            rotReset.style.height = 30;
            rotReset.style.paddingLeft = 12;
            rotReset.style.paddingRight = 12;
            rotReset.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.80f);
            rotReset.tooltip = "Centralizar frente";

            var rotRight = new Button(() =>
            {
                if (_heroStage != null) _heroStage.RotateCharacter(20f);
            }) { text = "Girar  ▸" };
            rotRight.AddToClassList("pd-btn-secondary");
            rotRight.style.height = 30;
            rotRight.style.paddingLeft = 14;
            rotRight.style.paddingRight = 14;
            rotRight.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.80f);
            rotRight.tooltip = "Girar direita";

            rotCol.Add(rotLeft);
            rotCol.Add(rotReset);
            rotCol.Add(rotRight);

            pedestalBox.Add(stageHost);
            pedestalBox.Add(infoCol);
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
                case EquipmentRarityTier.BossUnique:     return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1.00f); // T7 Único de Chefe
                default:                                 return new Color(0.85f, 0.72f, 0.32f, 0.85f);
            }
        }

        private static Color GetTierGlowBackground(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Normal:         return new Color(0.167f, 0.167f, 0.167f, 0.78f);
                case EquipmentRarityTier.Rare:           return new Color(0.180f, 0.180f, 0.180f, 0.84f);
                case EquipmentRarityTier.Epic:           return new Color(0.128f, 0.128f, 0.128f, 0.86f);
                case EquipmentRarityTier.Legendary:      return new Color(0.30f, 0.19f, 0.05f, 0.88f);
                case EquipmentRarityTier.UltraLegendary: return new Color(0.32f, 0.06f, 0.16f, 0.90f);
                case EquipmentRarityTier.Unique:         return new Color(0.34f, 0.27f, 0.07f, 0.94f);
                case EquipmentRarityTier.BossUnique:     return new Color(BossUniqueItemRules.BgR, BossUniqueItemRules.BgG, BossUniqueItemRules.BgB, 0.96f);
                default:                                 return new Color(0.114f, 0.114f, 0.114f, 0.72f);
            }
        }

        private static Color GetNeonInventoryBorderColor(ItemDefinition def)
        {
            if (def == null)
                return new Color(0.18f, 0.92f, 1.00f, 1.00f);
            if (def.IsHistorical)
                return new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1.00f);

            switch (def.RarityTier)
            {
                case EquipmentRarityTier.BossUnique:
                    return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1.00f);
                case EquipmentRarityTier.Unique:
                    return new Color(0.14f, 1.00f, 0.90f, 1.00f); // Turquesa Prismático Neon
                case EquipmentRarityTier.UltraLegendary:
                    return new Color(1.00f, 0.30f, 0.44f, 1.00f); // Carmesim Solar Neon
                case EquipmentRarityTier.Legendary:
                    return new Color(1.00f, 0.84f, 0.22f, 1.00f); // Ouro Solar Neon
                case EquipmentRarityTier.Epic:
                    return new Color(0.84f, 0.34f, 1.00f, 1.00f); // Magenta-Violeta Neon
                case EquipmentRarityTier.Rare:
                    return new Color(0.22f, 0.74f, 1.00f, 1.00f); // Azul Elétrico Neon
                default:
                    if (def.Category == ItemCategory.Consumable)
                        return new Color(0.18f, 0.94f, 1.00f, 0.95f); // Ciano Neon vivo para poções/consumíveis
                    return new Color(0.24f, 0.88f, 1.00f, 0.86f);     // Ciano Neon nítido sobre fundo preto
            }
        }

        private static void ApplyTierHighlightStyling(VisualElement container, ItemDefinition def, bool showTierPill)
        {
            if (container == null || def == null || def.Category != ItemCategory.Equipment) return;

            Color accent = def.IsHistorical
                ? new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1.00f)
                : GetTierHighlightColor(def.RarityTier);
            float borderW = def.RarityTier >= EquipmentRarityTier.Unique ? 2.5f
                          : (def.RarityTier >= EquipmentRarityTier.Legendary ? 2.0f
                          : (def.RarityTier >= EquipmentRarityTier.Rare ? 1.5f : 1.0f));
            if (def.IsHistorical)
                borderW = Mathf.Max(2.0f, borderW);

            // Mantém FUNDO PRETO PURO 100% opaco (zero grade cortando o meio de itens 1x2 ou 2x2!)
            container.style.backgroundColor = Color.black;
            SetBorderWidth(container.style, borderW);
            SetBorderColor(container.style, accent);

            if (showTierPill && (def.IsHistorical || def.EquipSlot == EquipmentSlot.Necklace || def.RarityTier >= EquipmentRarityTier.Rare))
            {
                int tierNum = Mathf.Clamp((int)def.RarityTier, 1, 7);
                string tagText = def.IsHistorical
                    ? HistoricalItemRules.TierLabel(UiLang)
                    : (def.RarityTier == EquipmentRarityTier.BossUnique
                        ? "T7★"
                        : (tierNum == 6 ? "T6★" : $"T{tierNum}"));
                var pill = new Label(tagText);
                if (def.IsHistorical)
                {
                    pill.userData = PreLocalizedText.Marker;
                    pill.style.maxWidth = Length.Percent(96);
                    pill.style.overflow = Overflow.Hidden;
                    pill.style.whiteSpace = WhiteSpace.NoWrap;
                }
                pill.style.position = Position.Absolute;
                pill.style.left = 1;
                pill.style.top = 1;
                pill.style.fontSize = 8;
                pill.style.unityFontStyleAndWeight = FontStyle.Bold;
                pill.style.color = (tierNum >= 4 || def.IsHistorical) ? new Color(0.06f, 0.06f, 0.06f, 1f) : Color.white;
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

        private static Texture2D _equipCompareArrowUpTex;
        private static Texture2D _equipCompareArrowDownTex;
        private static Texture2D _equipCompareArrowEqualTex;

        internal static Texture2D GetEquipCompareBadgeTexture(ItemComparisonType type)
        {
            switch (type)
            {
                case ItemComparisonType.Better:
                    if (_equipCompareArrowUpTex == null)
                        _equipCompareArrowUpTex = Resources.Load<Texture2D>(ItemComparisonLocalization.IconBetterPath);
                    return _equipCompareArrowUpTex;
                case ItemComparisonType.Worse:
                    if (_equipCompareArrowDownTex == null)
                        _equipCompareArrowDownTex = Resources.Load<Texture2D>(ItemComparisonLocalization.IconWorsePath);
                    return _equipCompareArrowDownTex;
                case ItemComparisonType.Equal:
                    if (_equipCompareArrowEqualTex == null)
                        _equipCompareArrowEqualTex = Resources.Load<Texture2D>(ItemComparisonLocalization.IconEqualPath);
                    return _equipCompareArrowEqualTex;
                default:
                    return null;
            }
        }

        private static Texture2D GetEquipCompareArrowTexture(bool isUpgrade)
            => GetEquipCompareBadgeTexture(isUpgrade ? ItemComparisonType.Better : ItemComparisonType.Worse);

        /// <summary>
        /// Exibe o indicador dos 3 tipos de comparação (PNG real transparente: verde ▲ para melhor,
        /// ouro-âmbar = para igual, vermelha ▼ para pior) no canto superior direito, sobre a imagem 2D do equipamento.
        /// </summary>
        internal static void TryAttachEquipComparisonArrow(
            VisualElement container,
            ItemDefinition def,
            CombatUnitState unit,
            bool isLargeTile,
            EquipmentSlot compareSlot = EquipmentSlot.None,
            bool compactOverlay = false)
        {
            if (container == null || def == null || unit == null) return;
            var compType = ItemHoverComparisonEngine.ResolveInventoryComparisonType(def, unit, compareSlot);
            if (compType == ItemComparisonType.None) return;
            AttachEquipComparisonBadgePill(container, compType, isLargeTile, compactOverlay);
        }

        internal static void AttachEquipComparisonBadgePill(
            VisualElement container,
            ItemComparisonType compType,
            bool isLargeTile,
            bool compactOverlay = false,
            GameLanguage? langOverride = null)
        {
            if (container == null || compType == ItemComparisonType.None) return;
            Texture2D arrowTex = GetEquipCompareBadgeTexture(compType);
            if (arrowTex == null) return;

            float pillSize = compactOverlay ? 16f : (isLargeTile ? 24f : 20f);
            float iconSize = compactOverlay ? 11f : (isLargeTile ? 17f : 14f);
            float edgeOffset = compactOverlay ? 2f : (isLargeTile ? 6f : 4f);

            string badgeName;
            string modifierClass;
            Color borderColor;
            switch (compType)
            {
                case ItemComparisonType.Better:
                    badgeName = "equip_compare_arrow_up";
                    modifierClass = "pd-equip-compare-badge--better";
                    borderColor = new Color(0.22f, 1.00f, 0.60f, 0.64f);
                    break;
                case ItemComparisonType.Worse:
                    badgeName = "equip_compare_arrow_down";
                    modifierClass = "pd-equip-compare-badge--worse";
                    borderColor = new Color(1.00f, 0.30f, 0.38f, 0.64f);
                    break;
                case ItemComparisonType.Equal:
                    badgeName = "equip_compare_arrow_equal";
                    modifierClass = "pd-equip-compare-badge--equal";
                    borderColor = new Color(1.00f, 0.80f, 0.28f, 0.72f);
                    break;
                default:
                    return;
            }

            var badge = new VisualElement
            {
                name = badgeName,
                pickingMode = PickingMode.Ignore,
                tooltip = ItemComparisonLocalization.GetBadgeTooltip(compType, langOverride ?? GameSettingsManager.CurrentLanguage)
            };
            badge.AddToClassList("pd-equip-compare-badge");
            badge.AddToClassList(modifierClass);
            badge.style.position = Position.Absolute;
            badge.style.right = edgeOffset;
            badge.style.top = edgeOffset;
            badge.style.width = pillSize;
            badge.style.height = pillSize;
            badge.style.justifyContent = Justify.Center;
            badge.style.alignItems = Align.Center;
            badge.style.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
            SetBorderWidth(badge.style, 1f);
            SetBorderColor(badge.style, borderColor);
            SetBorderRadius(badge.style, pillSize * 0.5f);

            var arrowImg = new Image { image = arrowTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            arrowImg.style.width = iconSize;
            arrowImg.style.height = iconSize;
            arrowImg.style.backgroundColor = Color.clear;
            badge.Add(arrowImg);

            container.Add(badge);
        }

        private static readonly Dictionary<string, Texture2D> SkillIconCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private static Texture2D ResolveSkillIconTexture(SkillTreeNodeDefinition node)
        {
            if (node == null || string.IsNullOrEmpty(node.SkillId)) return null;
            if (SkillIconCache.TryGetValue(node.SkillId, out var cached)) return cached;

            // t822u: caminho canônico com aliases (Coroa/Sobrecarga usam os ícones novos por nome novo)
            string canonicalPath = SkillTreeSystem.ResolveUniqueSkillThumbnailPath(node.SkillId);
            Texture2D tex = !string.IsNullOrEmpty(canonicalPath) ? Resources.Load<Texture2D>(canonicalPath) : null;
            if (tex == null) tex = Resources.Load<Texture2D>($"Textures/UI/Skills/{node.SkillId}");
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
                ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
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
