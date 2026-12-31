using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation
{
    public enum BaseBuildToolMode
    {
        Build = 0,
        Move = 1,
        Demolish = 2
    }

    /// <summary>
    /// Modo Construção da Base AAA Multi-Colônia (estilo StarCraft · TerraNovaBaseAaa.uss):
    /// - Qualquer colônia conquistada via ActivePlanet (sem hardcode "TERRA NOVA").
    /// - Palete paginado (13 estruturas: 6 base + 7 defesas Drive via BaseBuildingCatalog.ExpandedPalette).
    /// - 3 modos integrados: CONSTRUIR, MOVER (grátis) e DEMOLIR (modal de confirmação, reembolso 50%).
    /// - Ghost exibe raio de revelação exato (RevealRadiusTiles), ResourceLinks para minas/relés/QG e upgrade inline de módulo.
    /// - Zero emojis ou glifos-ícone Unicode quebrados (100% PNGs reais via CosmicUi) e 7 idiomas via ConquestLocalization.
    /// </summary>
    public sealed class BaseBuildModeController : MonoBehaviour
    {
        public const Key ToggleKey = Key.B;
        public const Key RotateKey = Key.Space;
        public const string RotateKeyLabel = "Espaço";
        public const string StylesheetResourcePath = "UI/TerraNovaBaseAaa";
        public const string ConfirmBuildSfxResource = "Audio/SFX/ui/sfx_base_build_confirm";
        public const string HoverSfxResource = "Audio/SFX/ui/sfx_ui_hover_01";
        public const string RotateSfxResource = "Audio/SFX/ui/sfx_ui_tab_01";
        public const string ErrorSfxResource = "Audio/SFX/ui/sfx_ui_error_01";

        private const string RuntimeThemeResourcePath = "UI/UnityDefaultRuntimeTheme";
        private const string DemolishConfirmModalOwner = "BaseBuildDemolishConfirm";
        private const string TutorialPrefsPrefix = "pd_base_build_tut_done_";
        private const int TutorialStepCount = 5;

        private const string BaseBuildArtRoot = "Textures/UI/BaseBuild/";
        private const string BgBaseBuildPanelPath = BaseBuildArtRoot + "bg_base_build_panel";
        private const string FrameBaseBuildModalPath = BaseBuildArtRoot + "frame_base_build_modal";
        private const string PcIconsRoot = "Textures/UI/PlanetaryConquest/Icons/";
        private const string IconBuildPath = PcIconsRoot + "icon_pc_build";
        private const string IconMovePath = PcIconsRoot + "icon_pc_move";
        private const string IconDemolishPath = PcIconsRoot + "icon_pc_cancel";
        private const string IconUpgradePath = PcIconsRoot + "icon_pc_upgrade";
        private const string IconClosePath = PcIconsRoot + "icon_pc_close";
        private const string IconCheckPath = PcIconsRoot + "icon_pc_check";
        private const string IconWarningPath = PcIconsRoot + "icon_pc_warning";
        private const string IconRotatePath = "Textures/UI/Icons/icon_ui_orbit_spin";
        private const string IconHelpPath = "Textures/UI/MotherShipReactor/icon_reactor_help";
        private const string IconPagePrevPath = "Textures/UI/Tabs/btn_nav_keycap_left";
        private const string IconPageNextPath = "Textures/UI/Tabs/btn_nav_keycap_right";
        private const string IconWalletSobPath = "Textures/UI/GemSanctuary/icon_sob";
        private const string IconWalletMetalPath = PcIconsRoot + "icon_pc_metal";
        private const string IconWalletMineralPath = PcIconsRoot + "icon_pc_crystal";
        private const string IconWalletOrganicPath = PcIconsRoot + "icon_pc_organic";
        private const int CardsPerPage = 6;
        private const int MaxResourceLinks = 6;

        private static string Loc(string key, string fallbackPt, string fallbackEn) =>
            ConquestLocalization.T(key, fallbackPt, fallbackEn);

        private static string LocFmt(string key, string fallbackPt, string fallbackEn, params object[] args) =>
            ConquestLocalization.Format(key, fallbackPt, fallbackEn, args);

        private static string GetBuildingName(BaseBuildingDefinition def)
        {
            if (def == null) return string.Empty;
            return Loc($"base_build.bldg.{def.Id}.name", def.NamePt, def.NameEn);
        }

        private static string GetBuildingRole(BaseBuildingDefinition def)
        {
            if (def == null) return string.Empty;
            return Loc($"base_build.bldg.{def.Id}.role", def.RolePt, def.RoleEn);
        }

        private static string GetModuleDisplayName(BaseModuleType mod)
        {
            string fallbackPt = BaseUpgradeManager.Catalog.TryGetValue(mod, out var def) ? def.Name : mod.ToString();
            string fallbackEn;
            switch (mod)
            {
                case BaseModuleType.Silo: fallbackEn = "Cargo Silo & Hangar"; break;
                case BaseModuleType.Barn: fallbackEn = "Automated Barn"; break;
                case BaseModuleType.Greenhouse: fallbackEn = "Climate Greenhouse"; break;
                case BaseModuleType.ArmoryLab: fallbackEn = "Forge & Bio-Tactical Lab"; break;
                case BaseModuleType.WarpDock: fallbackEn = "Warp Dock & Fleet Command"; break;
                case BaseModuleType.PlanetaryShield: fallbackEn = "Embassy & Galactic Radar"; break;
                default: fallbackEn = fallbackPt; break;
            }
            return Loc($"base_build.module.{mod}", fallbackPt, fallbackEn);
        }

        private static readonly Key[] PaletteHotkeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6
        };

        private struct RevealCircle
        {
            public float CenterX;
            public float CenterZ;
            public float RadiusSq;
        }

        private struct ResourceLinkTarget
        {
            public Vector3 WorldPos;
            public float DistSq;
            public bool IsStructureLink;
        }

        private const float GroundY = 0.45f;
        private const float GhostLift = 0.03f;

        private GameSession _session;
        private PlanetSurfaceRenderer _surface;
        private Action<string, bool> _toast;
        private Action _onPlaced;

        private const string HoloScanModelResourcePath = "Models/TerraNova/tn_build_ghost_holo";
        private const string BasePadModelResourcePath = "Models/TerraNova/tn_base_pad";

        private GameObject _host;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private VisualElement _root;
        private VisualElement _panel;
        private ScrollView _paletteScroll;
        private VisualElement _palette;
        private VisualElement _confirmOverlay;
        private Label _confirmTitle;
        private Label _confirmMeta;
        private Label _confirmBody;
        private Button _confirmCycleBtn;
        private string _pendingDemolishId;
        private bool _hasPendingDemolishOrigin;
        private int _pendingDemolishOriginX;
        private int _pendingDemolishOriginZ;
        private int _pendingDemolishInstanceIdx;
        private Label _kickerLbl;
        private Label _titleLbl;
        private Button _prevPageBtn;
        private Button _nextPageBtn;
        private Label _pageLbl;
        private Button _tabBuildBtn;
        private Button _tabMoveBtn;
        private Button _tabDemolishBtn;
        private Button _tutorialReplayBtn;
        private Button _rotateBtn;
        private Button _closeBtn;
        private Button _confirmCancelBtn;
        private Button _confirmYesBtn;
        private Label _progressLabel;
        private VisualElement _progressFill;
        private Label _walletSob;
        private Label _walletMet;
        private Label _walletMin;
        private Label _walletOrg;
        private Label _status;
        private Label _roleDesc;
        private VisualElement _moduleRow;
        private Label _moduleNameLbl;
        private Label _moduleCostLbl;
        private Button _moduleUpgradeBtn;
        private Label _hint;

        // 5-step onboarding tutorial card
        private VisualElement _tutorialCard;
        private Label _tutorialStepLbl;
        private Label _tutorialTitleLbl;
        private Label _tutorialBodyLbl;
        private Button _tutorialSkipBtn;
        private Button _tutorialBackBtn;
        private Button _tutorialNextBtn;
        private bool _tutorialVisible;
        private int _tutorialStep;

        private readonly List<(BaseBuildingDefinition def, Button card, Label hotkeyLbl, Label nameLbl, Label costLbl, Label stateLbl)> _cards =
            new List<(BaseBuildingDefinition, Button, Label, Label, Label, Label)>();
        private int _currentPage;
        private GameLanguage _lastRenderedLang;
        private string _activeDetailBuildingId = BaseBuildingCatalog.HeadquartersId;
        private int _cycleInstanceIndex;
        private string _lastCycledBuildingId;

        private Transform _ghostRoot;
        private GameObject _ghostModel;
        private float _ghostModelYOffset;
        private readonly List<GameObject> _ghostTiles = new List<GameObject>();
        private LineRenderer _revealRing;
        private Material _revealRingMat;
        private readonly List<LineRenderer> _resourceLinkLines = new List<LineRenderer>();
        private Material _resourceLinkNodeMat;
        private Material _resourceLinkStructMat;
        private readonly List<ResourceLinkTarget> _linkScratch = new List<ResourceLinkTarget>(16);
        private GameObject _revealOverlay;
        private Mesh _revealMesh;
        private readonly List<Vector3> _revealVerts = new List<Vector3>(1024);
        private readonly List<int> _revealTris = new List<int>(1536);
        private readonly List<RevealCircle> _revealCircles = new List<RevealCircle>(32);
        private long _lastRevealHash;
        private bool _hasRevealHash;
        private bool _revealOverlayDirty = true;
        private Material _validMat;
        private Material _invalidMat;
        private Material _ghostModelMat;
        private Material _revealMat;
        private static Mesh _cachedBasePadMesh;
        private static Mesh _cachedProceduralPadMesh;
        private static Mesh _cachedHoloColumnMesh;
        private static Mesh _cachedProceduralHoloColumnMesh;

        private BaseBuildToolMode _toolMode = BaseBuildToolMode.Build;
        private BaseBuildingDefinition _selected;
        private bool _hasSelectedSourceOrigin;
        private int _selectedSourceOriginX;
        private int _selectedSourceOriginZ;
        private int _selectedInstanceIndex;
        private int _selectedInstanceCount;
        private int _rotation;
        private BaseFootprintGrid _footprint;
        private BaseFootprintGrid _revealFootprint;
        private BasePlacementEvaluation _lastEval;
        private bool _pointerOverMainPanel;
        private bool _pointerOverConfirmOverlay;
        private bool _pointerOverTutorialCard;
        private bool _hasLastCursorTile;
        private int _lastCursorX;
        private int _lastCursorZ;
        private bool _ghostCacheValid;
        private int _ghostCacheCursorX;
        private int _ghostCacheCursorZ;
        private int _ghostCacheRotation;
        private BaseBuildToolMode _ghostCacheToolMode;
        private string _ghostCacheBuildingId;
        private bool _ghostCacheHasSourceOrigin;
        private int _ghostCacheSourceOriginX;
        private int _ghostCacheSourceOriginZ;
        private BaseFootprintGrid _ghostCacheFootprint;
        private bool _ghostCacheCanAfford;
        private GameLanguage _ghostCacheLang;

        public bool IsOpen { get; private set; }
        public bool IsTutorialVisible => _tutorialVisible;
        public int TutorialStepIndex => _tutorialStep;
        public BaseBuildToolMode ActiveToolMode => _toolMode;
        public BaseBuildingDefinition Selected => _selected;
        public int RotationQuarterTurns => _rotation;
        public BasePlacementEvaluation LastEvaluation => _lastEval;

        private string ActiveColonyName =>
            !string.IsNullOrWhiteSpace(_session?.ActivePlanet?.Name)
                ? _session.ActivePlanet.Name
                : (!string.IsNullOrWhiteSpace(_session?.CurrentSaveLocationLabel)
                    ? _session.CurrentSaveLocationLabel
                    : Loc("base_build.default_colony", "Colônia", "Colony"));

        public void Initialize(GameSession session, PlanetSurfaceRenderer surface, Action<string, bool> toast, Action onPlaced)
        {
            _session = session;
            _surface = surface;
            _toast = toast;
            _onPlaced = onPlaced;
        }

        public void Toggle()
        {
            if (IsOpen)
            {
                if (!string.IsNullOrEmpty(_pendingDemolishId))
                {
                    HideDemolishConfirmation();
                    return;
                }
                Close();
            }
            else
            {
                Open();
            }
        }

        private void ResetHoverState()
        {
            _pointerOverMainPanel = false;
            _pointerOverConfirmOverlay = false;
            _pointerOverTutorialCard = false;
        }

        private bool IsPointerOverOwnUi() =>
            _pointerOverMainPanel
            || (_pointerOverConfirmOverlay && _confirmOverlay != null && _confirmOverlay.style.display != DisplayStyle.None)
            || (_pointerOverTutorialCard && _tutorialCard != null && _tutorialCard.style.display != DisplayStyle.None);

        private static bool IsExternalModalBlocking()
        {
            if (UIInputBlocker.IsSoftMenuOpen) return true;
            if (!UIInputBlocker.IsModalOpen) return false;
            int ownCount = UIInputBlocker.IsModalOpenFor(DemolishConfirmModalOwner) ? 1 : 0;
            return UIInputBlocker.GateState.OpenCount > ownCount;
        }

        private void InvalidateGhostCache()
        {
            _ghostCacheValid = false;
            _ghostCacheBuildingId = null;
            _ghostCacheFootprint = null;
        }

        public void Open()
        {
            if (_session == null || _session.CurrentMode != GameModeState.FarmAndExplore || !_session.IsActivePlanetConquered)
            {
                if (_session != null && !_session.IsActivePlanetConquered)
                {
                    string msg = Loc("base_build.fail.colony_not_founded",
                        "Pouse a Nave-Mãe e funde a colônia antes de construir.",
                        "Land the Mothership and found the colony before building.");
                    _toast?.Invoke(msg, false);
                    GameAudioManager.PlaySfxResourceGlobal(ErrorSfxResource, 0.72f);
                }
                if (IsOpen) Close();
                return;
            }
            EnsureBuilt();
            IsOpen = true;
            ResetHoverState();
            _hasLastCursorTile = false;
            InvalidateGhostCache();
            _toolMode = BaseBuildToolMode.Build;
            _activeDetailBuildingId = BaseBuildingCatalog.HeadquartersId;
            _cycleInstanceIndex = 0;
            _lastCycledBuildingId = null;
            _selectedInstanceIndex = 0;
            _selectedInstanceCount = 0;
            HideDemolishConfirmation();
            _root.style.display = DisplayStyle.Flex;
            UIInputBlocker.RegisterPanelRoot(_root);
            _lastRenderedLang = LocalizationCatalog.ActiveLanguage;
            RefreshHeaderTitles();
            RefreshLocalizedStaticLabels();
            RefreshFootprint(forceRebuild: true);
            RefreshModeTabs();
            RefreshWalletAndProgress();
            RefreshCards();
            RefreshRotateButton();
            RefreshModuleUpgradeRow(_activeDetailBuildingId);
            SetStatus(
                Loc("base_build.status.pick_structure",
                    "Escolha uma estrutura [1-6] no palete para projetar na colônia.",
                    "Pick a structure [1-6] in the palette to project it on the colony."),
                true);
            SetRoleDesc(Loc("base_build.role.overview",
                "Use as abas acima para Construir, Mover gratuitamente ou Demolir (reembolso de 50%).",
                "Use the tabs above to Build, Move for free, or Demolish (50% refund)."));

            if (Application.isPlaying && ShouldAutoShowTutorial())
                ShowTutorial(0);
            else
                HideTutorial(markCompleted: false);

            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiOpenModal, 0.72f);
        }

        public void Close()
        {
            bool wasOpen = IsOpen;
            IsOpen = false;
            ResetHoverState();
            _hasLastCursorTile = false;
            InvalidateGhostCache();
            HideDemolishConfirmation();
            HideTutorial(markCompleted: false);
            CancelSelection(playSfx: false);
            if (_root != null)
            {
                UIInputBlocker.UnregisterPanelRoot(_root);
                _root.style.display = DisplayStyle.None;
            }
            if (_revealOverlay != null) _revealOverlay.SetActive(false);
            if (wasOpen) GameAudioManager.PlaySfxGlobal(GameSfxKind.UiCloseModal, 0.65f);
        }

        public void SetToolMode(BaseBuildToolMode mode)
        {
            if (_toolMode == mode && _selected == null) return;
            _toolMode = mode;
            _cycleInstanceIndex = 0;
            _lastCycledBuildingId = null;
            InvalidateGhostCache();
            HideDemolishConfirmation();
            CancelSelection(playSfx: false);
            RefreshModeTabs();
            RefreshCards();
            RefreshRotateButton();
            RefreshModuleUpgradeRow(_activeDetailBuildingId);
            switch (_toolMode)
            {
                case BaseBuildToolMode.Build:
                    SetStatus(Loc("base_build.status.mode_build",
                        "Modo CONSTRUIR: selecione uma estrutura disponível para posicionar.",
                        "BUILD mode: choose an available structure to place."), true);
                    SetRoleDesc(LocFmt("base_build.role.mode_build",
                        "Prédios novos ampliam a área revelada da colônia em {0}.",
                        "New structures expand the revealed area of {0}.",
                        ActiveColonyName));
                    break;
                case BaseBuildToolMode.Move:
                    SetStatus(Loc("base_build.status.mode_move",
                        "Modo MOVER: clique em um prédio construído (repita para alternar instâncias).",
                        "MOVE mode: click a built structure (repeat card click to cycle instances)."), true);
                    SetRoleDesc(Loc("base_build.role.mode_move",
                        "Você pode girar com [Espaço] e realocar quantas vezes quiser sem custo extra.",
                        "Rotate with [Space] and relocate as often as needed for free."));
                    break;
                case BaseBuildToolMode.Demolish:
                    SetStatus(Loc("base_build.status.mode_demolish",
                        "Modo DEMOLIR: clique em um prédio construído para confirmar reembolso de 50%.",
                        "DEMOLISH mode: click a built structure to confirm 50% refund."), false);
                    SetRoleDesc(Loc("base_build.role.mode_demolish",
                        "O Quartel General é o núcleo da colônia e permanece sempre protegido.",
                        "The Headquarters is the colony core and stays protected."));
                    break;
            }
            GameAudioManager.PlaySfxResourceGlobal(RotateSfxResource, 0.62f);
        }

        public void Select(string buildingId) => SelectInternal(buildingId, hasOrigin: false, 0, 0);

        public void Select(string buildingId, int originX, int originZ) => SelectInternal(buildingId, hasOrigin: true, originX, originZ);

        private List<PlacedBaseBuilding> GetSortedInstances(string buildingId)
        {
            var list = new List<PlacedBaseBuilding>();
            if (_footprint == null || string.IsNullOrWhiteSpace(buildingId)) return list;
            for (int i = 0; i < _footprint.Buildings.Count; i++)
            {
                var b = _footprint.Buildings[i];
                if (string.Equals(b.BuildingId, buildingId, StringComparison.OrdinalIgnoreCase))
                    list.Add(b);
            }
            list.Sort((a, b) =>
            {
                int cmpZ = a.OriginZ.CompareTo(b.OriginZ);
                return cmpZ != 0 ? cmpZ : a.OriginX.CompareTo(b.OriginX);
            });
            return list;
        }

        private string FormatInstanceTag(int index, int count, int originX, int originZ)
        {
            if (count <= 0) return string.Empty;
            if (count == 1)
                return LocFmt("base_build.instance_coords_fmt", " @ ({0}, {1})", " @ ({0}, {1})", originX, originZ);
            return LocFmt("base_build.instance_fmt",
                " [Instância #{0}/{1} @ ({2}, {3})]",
                " [Instance #{0}/{1} @ ({2}, {3})]",
                index + 1, count, originX, originZ);
        }

        private string FormatPlacementMessage(BaseBuildingDefinition def, BasePlacementEvaluation ev)
        {
            if (ev == null) return string.Empty;
            string name = GetBuildingName(def);
            switch (ev.Failure)
            {
                case BasePlacementFailure.None:
                    return LocFmt("base_build.fail.none",
                        "{0}: posição livre. Clique para confirmar.",
                        "{0}: valid position. Click to confirm.",
                        name);
                case BasePlacementFailure.ColonyNotFounded:
                    return Loc("base_build.fail.colony_not_founded",
                        "Pouse a Nave-Mãe e funde a colônia antes de construir.",
                        "Land the Mothership and found the colony before building.");
                case BasePlacementFailure.HeadquartersMissing:
                    return Loc("base_build.fail.hq_missing",
                        "A base precisa do Quartel General para construir.",
                        "The base requires a Headquarters before building.");
                case BasePlacementFailure.LimitReached:
                    return def != null && def.MaxCount > 1
                        ? LocFmt("base_build.fail.limit_multi",
                            "Limite atingido para {0} ({1}/{1}).",
                            "Limit reached for {0} ({1}/{1}).",
                            name, def.MaxCount)
                        : LocFmt("base_build.fail.limit_single",
                            "{0} já foi construído nesta base.",
                            "{0} is already built in this base.",
                            name);
                case BasePlacementFailure.OutOfZone:
                    return Loc("base_build.fail.out_of_zone",
                        "Fora da área construível da base.",
                        "Outside the buildable colony zone.");
                case BasePlacementFailure.NotRevealed:
                    return Loc("base_build.fail.not_revealed",
                        "Terreno não revelado: construa perto do QG ou de outro prédio.",
                        "Unrevealed ground: build near the HQ or another structure.");
                case BasePlacementFailure.BlockedGround:
                    return Loc("base_build.fail.blocked_ground",
                        "Chão impróprio (água, fazenda, plantação ou recurso).",
                        "Blocked terrain (water, farm, crop, or resource node).");
                case BasePlacementFailure.Overlap:
                    return Loc("base_build.fail.overlap",
                        "Sobrepõe outra construção.",
                        "Overlaps another structure.");
                case BasePlacementFailure.CannotAfford:
                    return LocFmt("base_build.fail.cannot_afford",
                        "Recursos insuficientes: {0}.",
                        "Insufficient resources: {0}.",
                        def != null ? BaseBuildingCatalog.FormatCost(def.Cost) : string.Empty);
                default:
                    return !string.IsNullOrEmpty(ev.Message)
                        ? ev.Message
                        : Loc("base_build.fail.unknown", "Prédio desconhecido.", "Unknown structure.");
            }
        }

        private void SelectInternal(string buildingId, bool hasOrigin, int originX, int originZ)
        {
            if (!BaseBuildingCatalog.TryGet(buildingId, out var def) || def.IsHeadquarters) return;
            _activeDetailBuildingId = def.Id;
            int maxCount = Math.Max(1, def.MaxCount);
            var instances = GetSortedInstances(def.Id);
            int currentCount = instances.Count;
            bool hasAnyBuilt = currentCount > 0;
            bool atLimit = currentCount >= maxCount;
            string name = GetBuildingName(def);
            string role = GetBuildingRole(def);
            string modSuffix = FormatLinkedUpgradeSuffix(def.Id);

            if (_toolMode == BaseBuildToolMode.Demolish)
            {
                if (!hasAnyBuilt)
                {
                    SetStatus(LocFmt("base_build.status.not_built_demolish",
                        "{0} ainda não foi construído para demolir.",
                        "{0} is not built yet.",
                        name), false);
                    RefreshModuleUpgradeRow(def.Id);
                    GameAudioManager.PlaySfxResourceGlobal(ErrorSfxResource, 0.72f);
                    return;
                }
                int targetIdx = 0;
                int tx = originX;
                int tz = originZ;
                if (hasOrigin)
                {
                    for (int i = 0; i < instances.Count; i++)
                    {
                        if (instances[i].OriginX == originX && instances[i].OriginZ == originZ)
                        {
                            targetIdx = i;
                            break;
                        }
                    }
                }
                else
                {
                    if (string.Equals(_lastCycledBuildingId, def.Id, StringComparison.OrdinalIgnoreCase))
                        targetIdx = (_cycleInstanceIndex + 1) % instances.Count;
                    tx = instances[targetIdx].OriginX;
                    tz = instances[targetIdx].OriginZ;
                }
                _cycleInstanceIndex = targetIdx;
                _lastCycledBuildingId = def.Id;
                ShowDemolishConfirmation(def, hasOrigin: true, tx, tz, targetIdx, instances.Count);
                RefreshModuleUpgradeRow(def.Id);
                return;
            }

            if (_toolMode == BaseBuildToolMode.Move)
            {
                if (!hasAnyBuilt)
                {
                    SetStatus(LocFmt("base_build.status.not_built_move",
                        "{0} ainda não está na base. Mude para CONSTRUIR para erguê-lo.",
                        "{0} is not placed yet. Switch to BUILD.",
                        name), false);
                    RefreshModuleUpgradeRow(def.Id);
                    GameAudioManager.PlaySfxResourceGlobal(ErrorSfxResource, 0.72f);
                    return;
                }
                int targetIdx = 0;
                int resolvedX = originX;
                int resolvedZ = originZ;
                if (hasOrigin)
                {
                    for (int i = 0; i < instances.Count; i++)
                    {
                        if (instances[i].OriginX == originX && instances[i].OriginZ == originZ)
                        {
                            targetIdx = i;
                            break;
                        }
                    }
                }
                else
                {
                    if (_selected != null
                        && string.Equals(_selected.Id, def.Id, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(_lastCycledBuildingId, def.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        targetIdx = (_cycleInstanceIndex + 1) % instances.Count;
                    }
                    else
                    {
                        targetIdx = 0;
                    }
                    resolvedX = instances[targetIdx].OriginX;
                    resolvedZ = instances[targetIdx].OriginZ;
                }

                _cycleInstanceIndex = targetIdx;
                _lastCycledBuildingId = def.Id;
                _selected = def;
                _hasSelectedSourceOrigin = true;
                _selectedSourceOriginX = resolvedX;
                _selectedSourceOriginZ = resolvedZ;
                _selectedInstanceIndex = targetIdx;
                _selectedInstanceCount = instances.Count;
                _rotation = GetExistingRotation(def.Id, hasOrigin: true, resolvedX, resolvedZ);
                RebuildGhostModel();
                if (_ghostModel != null)
                    _ghostModel.transform.localRotation = Quaternion.Euler(0f, 90f * _rotation, 0f) * _ghostModelBaseRotation;
                UpdateRevealFootprintForCurrentSelection();
                RebuildRevealOverlay(forceRebuild: false);
                InvalidateGhostCache();
                if (_hasLastCursorTile)
                    UpdateGhostAtTile(_lastCursorX, _lastCursorZ);
                RefreshCards();
                RefreshRotateButton();
                RefreshModuleUpgradeRow(def.Id);
                string instTag = FormatInstanceTag(targetIdx, instances.Count, resolvedX, resolvedZ);
                SetStatus(LocFmt("base_build.status.moving",
                    "Realocando {0}{1} ({2}x{3}) - clique em um tile verde.",
                    "Moving {0}{1} ({2}x{3}) - click a green tile.",
                    name, instTag, def.Width, def.Depth), true);
                SetRoleDesc($"{role}{instTag}{modSuffix}");
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.78f);
                return;
            }

            if (atLimit)
            {
                SetStatus(maxCount > 1
                    ? LocFmt("base_build.status.limit_multi",
                        "Limite de {0} atingido ({1}/{2}). Use MOVER ou DEMOLIR.",
                        "{0} limit reached ({1}/{2}). Use MOVE or DEMOLISH.",
                        name, currentCount, maxCount)
                    : LocFmt("base_build.status.limit_single",
                        "{0} já está construído. Use a aba MOVER para reposicioná-lo.",
                        "{0} is already built. Use MOVE to relocate it.",
                        name), true);
                RefreshModuleUpgradeRow(def.Id);
                return;
            }

            _selected = def;
            _hasSelectedSourceOrigin = false;
            _selectedSourceOriginX = 0;
            _selectedSourceOriginZ = 0;
            _selectedInstanceIndex = 0;
            _selectedInstanceCount = currentCount;
            _lastCycledBuildingId = null;
            _rotation = 0;
            InvalidateGhostCache();
            RebuildGhostModel();
            UpdateRevealFootprintForCurrentSelection();
            RebuildRevealOverlay(forceRebuild: false);
            RefreshCards();
            RefreshRotateButton();
            RefreshModuleUpgradeRow(def.Id);
            string countTag = maxCount > 1 ? $" [{currentCount}/{maxCount}]" : string.Empty;
            SetStatus(LocFmt("base_build.status.selected",
                "{0}{1} ({2}x{3}) selecionado - posicione na área revelada.",
                "{0}{1} ({2}x{3}) selected - place inside revealed area.",
                name, countTag, def.Width, def.Depth), true);
            SetRoleDesc($"{role}{modSuffix}  |  {Loc("base_build.reveal_label", "Revelação", "Reveal")}: {def.RevealRadiusTiles}t  |  {Loc("base_build.cost_label", "Custo", "Cost")}: {BaseBuildingCatalog.FormatCost(def.Cost)}");
            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.78f);
        }

        public void CancelSelection() => CancelSelection(playSfx: true);

        private void CancelSelection(bool playSfx)
        {
            bool hadSelection = _selected != null;
            bool wasMoving = hadSelection && _toolMode == BaseBuildToolMode.Move;
            _selected = null;
            _hasSelectedSourceOrigin = false;
            _selectedSourceOriginX = 0;
            _selectedSourceOriginZ = 0;
            _selectedInstanceIndex = 0;
            _selectedInstanceCount = 0;
            _lastEval = null;
            InvalidateGhostCache();
            if (_ghostModel != null) SafeDestroy(_ghostModel);
            _ghostModel = null;
            _ghostModelYOffset = 0f;
            if (_revealRing != null) _revealRing.gameObject.SetActive(false);
            HideResourceLinks();
            SetGhostTileCount(0);
            if (wasMoving && _footprint != null)
            {
                _revealFootprint = _footprint;
                _revealOverlayDirty = true;
                if (IsOpen) RebuildRevealOverlay(forceRebuild: false);
            }
            RefreshCards();
            RefreshRotateButton();
            if (playSfx && hadSelection) GameAudioManager.PlaySfxGlobal(GameSfxKind.UiCloseModal, 0.55f);
        }

        public void Rotate()
        {
            if (_selected == null) return;
            _rotation = BasePlacementRules.NormalizeRotation(_rotation + 1);
            InvalidateGhostCache();
            if (_ghostModel != null)
                _ghostModel.transform.localRotation = Quaternion.Euler(0f, 90f * _rotation, 0f) * _ghostModelBaseRotation;
            if (_hasLastCursorTile)
                UpdateGhostAtTile(_lastCursorX, _lastCursorZ);
            RefreshRotateButton();
            GameAudioManager.PlaySfxResourceGlobal(RotateSfxResource, 0.72f);
        }

        private float GetSurfaceY(int tx, int tz)
        {
            var grid = _session?.ActiveGrid;
            if (_surface != null && grid != null)
                return _surface.GetWorldSurfaceY(grid, tx, tz);
            if (grid != null)
            {
                var cell = grid.PeekTile(tx, tz);
                float h = Mathf.Max(0.25f, cell.Height * PlanetSurfaceRenderer.HeightStep);
                return cell.Ground == GroundType.Water || cell.Ground == GroundType.LavaCrust ? 0.18f : h;
            }
            return GroundY;
        }

        /// <summary>Avalia o fantasma com o cursor neste tile (com cache por tile/estado; usado pelo Update e pelos testes).</summary>
        public BasePlacementEvaluation UpdateGhostAtTile(int cursorX, int cursorZ)
        {
            _hasLastCursorTile = true;
            _lastCursorX = cursorX;
            _lastCursorZ = cursorZ;
            if (_selected == null || _session == null)
            {
                InvalidateGhostCache();
                return null;
            }

            bool canAfford = _toolMode == BaseBuildToolMode.Move || _session.CanAffordBaseBuilding(_selected);
            var lang = LocalizationCatalog.ActiveLanguage;
            if (_ghostCacheValid
                && _lastEval != null
                && _ghostCacheCursorX == cursorX
                && _ghostCacheCursorZ == cursorZ
                && _ghostCacheRotation == _rotation
                && _ghostCacheToolMode == _toolMode
                && string.Equals(_ghostCacheBuildingId, _selected.Id, StringComparison.OrdinalIgnoreCase)
                && _ghostCacheHasSourceOrigin == _hasSelectedSourceOrigin
                && (!_hasSelectedSourceOrigin || (_ghostCacheSourceOriginX == _selectedSourceOriginX && _ghostCacheSourceOriginZ == _selectedSourceOriginZ))
                && ReferenceEquals(_ghostCacheFootprint, _footprint)
                && _ghostCacheCanAfford == canAfford
                && _ghostCacheLang == lang)
            {
                return _lastEval;
            }

            BasePlacementRules.RotatedSize(_selected, _rotation, out int w, out int d);
            var origin = BasePlacementRules.OriginFromCursor(cursorX, cursorZ, w, d);
            _lastEval = _toolMode == BaseBuildToolMode.Move
                ? (_hasSelectedSourceOrigin
                    ? _session.EvaluateBaseBuildingMove(_selected.Id, origin.X, origin.Z, _rotation, _footprint, _selectedSourceOriginX, _selectedSourceOriginZ)
                    : _session.EvaluateBaseBuildingMove(_selected.Id, origin.X, origin.Z, _rotation, _footprint))
                : _session.EvaluateBaseBuildingPlacement(_selected.Id, origin.X, origin.Z, _rotation, _footprint);
            DrawGhost(_lastEval);
            SetStatus(FormatPlacementMessage(_selected, _lastEval), _lastEval.IsValid);

            _ghostCacheValid = true;
            _ghostCacheCursorX = cursorX;
            _ghostCacheCursorZ = cursorZ;
            _ghostCacheRotation = _rotation;
            _ghostCacheToolMode = _toolMode;
            _ghostCacheBuildingId = _selected.Id;
            _ghostCacheHasSourceOrigin = _hasSelectedSourceOrigin;
            _ghostCacheSourceOriginX = _selectedSourceOriginX;
            _ghostCacheSourceOriginZ = _selectedSourceOriginZ;
            _ghostCacheFootprint = _footprint;
            _ghostCacheCanAfford = canAfford;
            _ghostCacheLang = lang;
            return _lastEval;
        }

        public bool ConfirmPlacement()
        {
            if (_selected == null || _lastEval == null || _session == null) return false;
            var placedEval = _lastEval;
            var res = _toolMode == BaseBuildToolMode.Move
                ? (_hasSelectedSourceOrigin
                    ? _session.MoveBaseBuilding(_selected.Id, placedEval.OriginX, placedEval.OriginZ, _rotation, _selectedSourceOriginX, _selectedSourceOriginZ)
                    : _session.MoveBaseBuilding(_selected.Id, placedEval.OriginX, placedEval.OriginZ, _rotation))
                : _session.PlaceBaseBuilding(_selected.Id, placedEval.OriginX, placedEval.OriginZ, _rotation);
            _toast?.Invoke(res.Message, res.Ok);
            if (!res.Ok)
            {
                GameAudioManager.PlaySfxResourceGlobal(ErrorSfxResource, 0.80f);
                return false;
            }

            float s = PlanetSurfaceRenderer.TileScale;
            float baseY = GetSurfaceY(placedEval.OriginX, placedEval.OriginZ);
            Vector3 worldCenter = new Vector3(
                (placedEval.OriginX + (placedEval.Width - 1) * 0.5f) * s,
                baseY + 0.04f,
                (placedEval.OriginZ + (placedEval.Depth - 1) * 0.5f) * s);
            SpawnConstructionVfx(worldCenter, placedEval.Width, placedEval.Depth, isDemolish: false);
            GameAudioManager.PlaySfxResourceGlobal(ConfirmBuildSfxResource, 0.90f);

            CancelSelection(playSfx: false);
            RefreshFootprint(forceRebuild: true);
            RefreshWalletAndProgress();
            RefreshCards();
            RefreshModuleUpgradeRow(_activeDetailBuildingId);
            SetStatus(res.Message, true);
            _onPlaced?.Invoke();
            if (Application.isPlaying)
                InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "BaseBuildModeController.ConfirmPlacement");
            return true;
        }

        public bool DemolishBuilding(string buildingId) => DemolishBuildingInternal(buildingId, hasOrigin: false, 0, 0);

        public bool DemolishBuilding(string buildingId, int originX, int originZ) => DemolishBuildingInternal(buildingId, hasOrigin: true, originX, originZ);

        private bool DemolishBuildingInternal(string buildingId, bool hasOrigin, int originX, int originZ)
        {
            if (_session == null) return false;
            PlacedBaseBuilding target = default;
            bool hadPos = _footprint != null && (hasOrigin
                ? BasePlacementRules.CanDemolish(_footprint, buildingId, originX, originZ, out target, out _)
                : BasePlacementRules.CanDemolish(_footprint, buildingId, out target, out _));

            var res = hasOrigin
                ? _session.DemolishBaseBuilding(buildingId, originX, originZ)
                : _session.DemolishBaseBuilding(buildingId);
            _toast?.Invoke(res.Message, res.Ok);
            if (!res.Ok)
            {
                SetStatus(res.Message, false);
                GameAudioManager.PlaySfxResourceGlobal(ErrorSfxResource, 0.80f);
                return false;
            }

            if (hadPos)
            {
                float s = PlanetSurfaceRenderer.TileScale;
                float baseY = GetSurfaceY(target.OriginX, target.OriginZ);
                Vector3 worldCenter = new Vector3(
                    (target.OriginX + (target.Width - 1) * 0.5f) * s,
                    baseY + 0.04f,
                    (target.OriginZ + (target.Depth - 1) * 0.5f) * s);
                SpawnConstructionVfx(worldCenter, target.Width, target.Depth, isDemolish: true);
            }

            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiCloseModal, 0.82f);
            CancelSelection(playSfx: false);
            RefreshFootprint(forceRebuild: true);
            RefreshWalletAndProgress();
            RefreshCards();
            RefreshModuleUpgradeRow(_activeDetailBuildingId);
            SetStatus(res.Message, true);
            _onPlaced?.Invoke();
            return true;
        }

        private int GetExistingRotation(string buildingId, bool hasOrigin = false, int originX = 0, int originZ = 0)
        {
            if (_footprint == null) return 0;
            if (hasOrigin)
            {
                for (int i = 0; i < _footprint.Buildings.Count; i++)
                {
                    var b = _footprint.Buildings[i];
                    if (string.Equals(b.BuildingId, buildingId, StringComparison.OrdinalIgnoreCase)
                        && b.OriginX == originX && b.OriginZ == originZ)
                        return b.RotationQuarterTurns;
                }
            }
            for (int i = 0; i < _footprint.Buildings.Count; i++)
                if (string.Equals(_footprint.Buildings[i].BuildingId, buildingId, StringComparison.OrdinalIgnoreCase))
                    return _footprint.Buildings[i].RotationQuarterTurns;
            return 0;
        }

        private StructureOccupancy FindBuildingAtTile(int tx, int tz)
        {
            var grid = _session?.ActiveGrid;
            if (grid == null) return null;
            var cell = grid.PeekTile(tx, tz);
            var st = cell?.Structure;
            return st != null && !string.IsNullOrEmpty(st.BuildingId) ? st : null;
        }

        private void Update()
        {
            if (!IsOpen || _session == null) return;
            if (_session.CurrentMode != GameModeState.FarmAndExplore || !_session.IsActivePlanetConquered)
            {
                Close();
                return;
            }

            if (LocalizationCatalog.ActiveLanguage != _lastRenderedLang)
            {
                _lastRenderedLang = LocalizationCatalog.ActiveLanguage;
                InvalidateGhostCache();
                RefreshHeaderTitles();
                RefreshLocalizedStaticLabels();
                RefreshWalletAndProgress();
                RefreshCards();
                RefreshRotateButton();
                RefreshModuleUpgradeRow(_activeDetailBuildingId);
                if (_tutorialVisible) RefreshTutorialStepUi();
                if (_selected != null && _hasLastCursorTile)
                    UpdateGhostAtTile(_lastCursorX, _lastCursorZ);
            }

            if (IsExternalModalBlocking()) return;

            var kb = Keyboard.current;
            if (kb != null && !GameInputBindings.IsTextInputFocused())
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (UIInputBlocker.AreConfirmKeysBlocked && !UIInputBlocker.IsModalOpenFor(DemolishConfirmModalOwner))
                        return;
                    if (!string.IsNullOrEmpty(_pendingDemolishId)) { HideDemolishConfirmation(); return; }
                    if (_selected != null) CancelSelection();
                    else Close();
                    return;
                }

                if (!string.IsNullOrEmpty(_pendingDemolishId))
                {
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                    {
                        ConfirmPendingDemolish();
                    }
                    else if (kb[ToggleKey].wasPressedThisFrame)
                    {
                        // [B] fecha apenas a confirmação em vez de encerrar o modo construção direto
                        HideDemolishConfirmation();
                    }
                    return;
                }

                if (!UIInputBlocker.AreGameplayKeysBlocked && !GameInputBindings.IsListening)
                {
                    if (kb[RotateKey].wasPressedThisFrame) Rotate();
                    if (kb.pageUpKey.wasPressedThisFrame || kb.leftBracketKey.wasPressedThisFrame) ChangePalettePage(-1);
                    if (kb.pageDownKey.wasPressedThisFrame || kb.rightBracketKey.wasPressedThisFrame) ChangePalettePage(1);

                    int pageStart = _currentPage * CardsPerPage;
                    for (int i = 0; i < PaletteHotkeys.Length; i++)
                    {
                        int idx = pageStart + i;
                        if (idx >= _cards.Count) break;
                        if (kb[PaletteHotkeys[i]].wasPressedThisFrame)
                        {
                            Select(_cards[idx].def.Id);
                            break;
                        }
                    }
                }
            }

            if (!string.IsNullOrEmpty(_pendingDemolishId)) return;

            var mouse = Mouse.current;
            if (mouse == null) return;
            bool ownUiHovered = IsPointerOverOwnUi();
            bool worldPointerBlocked = UIInputBlocker.IsWorldPointerBlocked;
            bool swallowing = UIInputBlocker.GateState.IsSwallowing(Time.frameCount, Time.unscaledTime);
            if (swallowing || (worldPointerBlocked && !ownUiHovered)) return;

            if (mouse.middleButton.wasPressedThisFrame) Rotate();
            if (mouse.rightButton.wasPressedThisFrame)
            {
                if (_selected != null) CancelSelection();
                else Close();
                return;
            }

            if (ownUiHovered || worldPointerBlocked) return;
            var cam = Camera.main;
            if (cam == null) return;
            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            int tx;
            int tz;
            TileColliderTag tileTag = null;
            var tileHits = Physics.RaycastAll(ray, 220f, SolidWorldPropColliders.GroundPickLayerMask, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            for (int i = 0; i < tileHits.Length; i++)
            {
                var col = tileHits[i].collider;
                if (col == null || tileHits[i].distance >= bestDist)
                    continue;
                var candidate = col.GetComponent<TileColliderTag>() ?? col.GetComponentInParent<TileColliderTag>();
                if (candidate == null)
                    continue;
                tileTag = candidate;
                bestDist = tileHits[i].distance;
            }
            if (tileTag != null)
            {
                tx = tileTag.Tx;
                tz = tileTag.Tz;
            }
            else
            {
                float fallbackY = GroundY;
                if (_session?.ActiveGrid != null)
                    fallbackY = GetSurfaceY(Mathf.RoundToInt(_session.HeroWorldX), Mathf.RoundToInt(_session.HeroWorldZ));
                var plane = new Plane(Vector3.up, new Vector3(0f, fallbackY, 0f));
                if (!plane.Raycast(ray, out float dist)) return;
                Vector3 p = ray.GetPoint(dist);
                tx = Mathf.RoundToInt(p.x / PlanetSurfaceRenderer.TileScale);
                tz = Mathf.RoundToInt(p.z / PlanetSurfaceRenderer.TileScale);
                // Refinamento em 2 passos pela altura real do tile alvo (ex.: colinas/terraços)
                float refinedY = GetSurfaceY(tx, tz);
                if (Mathf.Abs(refinedY - fallbackY) > 0.05f)
                {
                    var refinedPlane = new Plane(Vector3.up, new Vector3(0f, refinedY, 0f));
                    if (refinedPlane.Raycast(ray, out float refinedDist))
                    {
                        Vector3 rp = ray.GetPoint(refinedDist);
                        tx = Mathf.RoundToInt(rp.x / PlanetSurfaceRenderer.TileScale);
                        tz = Mathf.RoundToInt(rp.z / PlanetSurfaceRenderer.TileScale);
                    }
                }
            }

            if (_selected != null)
            {
                UpdateGhostAtTile(tx, tz);
                if (mouse.leftButton.wasPressedThisFrame) ConfirmPlacement();
            }
            else if (mouse.leftButton.wasPressedThisFrame && (_toolMode == BaseBuildToolMode.Move || _toolMode == BaseBuildToolMode.Demolish))
            {
                var hit = FindBuildingAtTile(tx, tz);
                if (hit != null && !string.IsNullOrEmpty(hit.BuildingId))
                {
                    if (string.Equals(hit.BuildingId, BaseBuildingCatalog.HeadquartersId, StringComparison.OrdinalIgnoreCase))
                    {
                        SetStatus(Loc("base_build.status.hq_protected",
                            "O Quartel General é o núcleo fixo da colônia e não pode ser movido ou demolido.",
                            "The Headquarters is the colony core and cannot be moved or demolished."), false);
                        GameAudioManager.PlaySfxResourceGlobal(ErrorSfxResource, 0.72f);
                    }
                    else
                    {
                        Select(hit.BuildingId, hit.OriginX, hit.OriginZ);
                    }
                }
            }
        }

        private void OnDestroy()
        {
            if (_root != null)
                UIInputBlocker.UnregisterPanelRoot(_root);
            UIInputBlocker.GateState.ForceCloseOwner(DemolishConfirmModalOwner);
            if (_ghostRoot != null) SafeDestroy(_ghostRoot.gameObject);
            _ghostRoot = null;
            _ghostModel = null;
            _revealRing = null;
            SafeDestroy(_revealRingMat);
            _revealRingMat = null;
            _resourceLinkLines.Clear();
            SafeDestroy(_resourceLinkNodeMat);
            _resourceLinkNodeMat = null;
            SafeDestroy(_resourceLinkStructMat);
            _resourceLinkStructMat = null;
            _linkScratch.Clear();
            _ghostTiles.Clear();
            _revealOverlay = null;
            _revealVerts.Clear();
            _revealTris.Clear();
            _revealCircles.Clear();
            SafeDestroy(_revealMesh);
            _revealMesh = null;
            SafeDestroy(_validMat);
            _validMat = null;
            SafeDestroy(_invalidMat);
            _invalidMat = null;
            SafeDestroy(_ghostModelMat);
            _ghostModelMat = null;
            SafeDestroy(_revealMat);
            _revealMat = null;
            SafeDestroy(_panelSettings);
            _panelSettings = null;
            if (_host != null) SafeDestroy(_host);
            _host = null;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static Mesh GetHoloColumnMesh()
        {
            if (_cachedHoloColumnMesh != null) return _cachedHoloColumnMesh;
            var prefab = Resources.Load<GameObject>(HoloScanModelResourcePath);
            if (prefab != null)
            {
                var mf = prefab.GetComponentInChildren<MeshFilter>(true);
                if (mf != null && mf.sharedMesh != null)
                {
                    _cachedHoloColumnMesh = mf.sharedMesh;
                    return _cachedHoloColumnMesh;
                }
            }
            if (_cachedProceduralHoloColumnMesh == null)
                _cachedProceduralHoloColumnMesh = BuildProceduralHoloColumnMesh();
            return _cachedProceduralHoloColumnMesh;
        }

        private static Mesh GetBasePadMesh()
        {
            if (_cachedBasePadMesh != null) return _cachedBasePadMesh;
            var prefab = Resources.Load<GameObject>(BasePadModelResourcePath);
            if (prefab != null)
            {
                var mf = prefab.GetComponentInChildren<MeshFilter>(true);
                if (mf != null && mf.sharedMesh != null)
                {
                    _cachedBasePadMesh = mf.sharedMesh;
                    return _cachedBasePadMesh;
                }
            }
            if (_cachedProceduralPadMesh == null)
                _cachedProceduralPadMesh = BuildProceduralFlatPadMesh();
            return _cachedProceduralPadMesh;
        }

        private static Mesh BuildProceduralHoloColumnMesh()
        {
            const int segs = 12;
            var verts = new Vector3[segs * 2];
            var uvs = new Vector2[segs * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a) * 0.5f;
                float s = Mathf.Sin(a) * 0.5f;
                verts[i] = new Vector3(c, 0f, s);
                verts[segs + i] = new Vector3(c * 0.85f, 1f, s * 0.85f);
                uvs[i] = new Vector2(i / (float)segs, 0f);
                uvs[segs + i] = new Vector2(i / (float)segs, 1f);
                int ni = (i + 1) % segs;
                int t = i * 6;
                tris[t] = i;
                tris[t + 1] = segs + i;
                tris[t + 2] = segs + ni;
                tris[t + 3] = i;
                tris[t + 4] = segs + ni;
                tris[t + 5] = ni;
            }
            var mesh = new Mesh { name = "ProceduralHoloColumnMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildProceduralFlatPadMesh()
        {
            var mesh = new Mesh { name = "ProceduralBasePadMesh" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0.02f, -0.5f),
                new Vector3(-0.5f, 0.02f,  0.5f),
                new Vector3( 0.5f, 0.02f,  0.5f),
                new Vector3( 0.5f, 0.02f, -0.5f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ VFX de confirmação / demolição AAA

        private static void SpawnConstructionVfx(Vector3 center, int widthTiles, int depthTiles, bool isDemolish)
        {
            if (!Application.isPlaying) return;
            var fxGo = new GameObject(isDemolish ? "BaseBuildDemolishVfx" : "BaseBuildConstructionVfx");
            fxGo.transform.position = center;
            var fx = fxGo.AddComponent<BaseBuildConstructionFx>();
            float radius = Mathf.Max(widthTiles, depthTiles) * PlanetSurfaceRenderer.TileScale * 0.56f;
            fx.Launch(radius, isDemolish);
        }

        private sealed class BaseBuildConstructionFx : MonoBehaviour
        {
            private const float Duration = 1.35f;
            private float _elapsed;
            private float _baseRadius;
            private bool _isDemolish;
            private LineRenderer _ring;
            private Transform _beam;
            private Material _beamMat;
            private Material _ringMat;
            private Material _particleMat;
            private const int RingSegments = 48;

            public void Launch(float radius, bool isDemolish)
            {
                _baseRadius = Mathf.Max(1.4f, radius);
                _isDemolish = isDemolish;

                Color cStart = isDemolish ? new Color(1.0f, 0.36f, 0.32f, 0.95f) : new Color(0.20f, 0.95f, 0.86f, 0.95f);
                Color cAccent = isDemolish ? new Color(1.0f, 0.65f, 0.28f, 0.95f) : new Color(1.0f, 0.85f, 0.38f, 0.95f);

                // 1. Anel holográfico expansivo no chão
                var ringGo = new GameObject("HoloRing");
                ringGo.transform.SetParent(transform, false);
                _ring = ringGo.AddComponent<LineRenderer>();
                _ring.useWorldSpace = false;
                _ring.loop = true;
                _ring.positionCount = RingSegments;
                _ring.startWidth = 0.22f;
                _ring.endWidth = 0.22f;
                _ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ring.receiveShadows = false;
                _ringMat = MakeTransparent(cStart);
                _ring.sharedMaterial = _ringMat;
                UpdateRingRadius(_baseRadius * 0.55f);

                // 2. Coluna de projeção holográfica ascendente AAA (Models/TerraNova/tn_build_ghost_holo, ancorada Y ∈ [0,1])
                var beamGo = new GameObject("HoloScanBeam");
                beamGo.transform.SetParent(transform, false);
                beamGo.transform.localPosition = Vector3.zero;
                beamGo.transform.localScale = new Vector3(_baseRadius * 1.45f, 1.0f, _baseRadius * 1.45f);
                var bmf = beamGo.AddComponent<MeshFilter>();
                bmf.sharedMesh = GetHoloColumnMesh();
                var bmr = beamGo.AddComponent<MeshRenderer>();
                bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bmr.receiveShadows = false;
                _beamMat = MakeTransparent(new Color(cAccent.r, cAccent.g, cAccent.b, 0.34f));
                int subCount = bmf.sharedMesh != null ? Mathf.Max(1, bmf.sharedMesh.subMeshCount) : 1;
                var bmats = new Material[subCount];
                for (int i = 0; i < subCount; i++) bmats[i] = _beamMat;
                bmr.sharedMaterials = bmats;
                _beam = beamGo.transform;

                // 3. Partículas leves ascendentes
                var psGo = new GameObject("HoloSparks");
                psGo.transform.SetParent(transform, false);
                var ps = psGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.duration = 0.65f;
                main.loop = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
                main.startColor = new ParticleSystem.MinMaxGradient(cStart, cAccent);
                main.gravityModifier = isDemolish ? 0.20f : -0.25f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 40;

                var emission = ps.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = _baseRadius * 0.85f;
                shape.rotation = new Vector3(90f, 0f, 0f);

                var colOverLife = ps.colorOverLifetime;
                colOverLife.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(cStart, 1f) },
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
                colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

                var psr = psGo.GetComponent<ParticleSystemRenderer>();
                var pSh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                       ?? Shader.Find("Particles/Standard Unlit")
                       ?? Shader.Find("Sprites/Default");
                if (pSh != null && !InteractableVisualGuard.IsErrorShader(pSh))
                {
                    _particleMat = new Material(pSh);
                    _particleMat.SetColor("_BaseColor", Color.white);
                    _particleMat.color = Color.white;
                    psr.sharedMaterial = _particleMat;
                }
                ps.Play();
            }

            private void UpdateRingRadius(float r)
            {
                if (_ring == null) return;
                for (int i = 0; i < RingSegments; i++)
                {
                    float a = (i / (float)RingSegments) * Mathf.PI * 2f;
                    _ring.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0.08f, Mathf.Sin(a) * r));
                }
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(_elapsed / Duration);
                float easeOut = 1f - (1f - u) * (1f - u);

                if (_ring != null && _ringMat != null)
                {
                    UpdateRingRadius(Mathf.Lerp(_baseRadius * 0.55f, _baseRadius * 1.65f, easeOut));
                    float width = Mathf.Lerp(0.24f, 0.03f, u);
                    _ring.startWidth = width;
                    _ring.endWidth = width;
                    var rc = _isDemolish
                        ? Color.Lerp(new Color(1.0f, 0.44f, 0.34f, 0.95f), new Color(1.0f, 0.25f, 0.22f, 0f), u)
                        : Color.Lerp(new Color(1.0f, 0.86f, 0.40f, 0.95f), new Color(0.20f, 0.94f, 0.88f, 0f), u);
                    _ringMat.SetColor("_BaseColor", rc);
                    _ringMat.color = rc;
                }

                if (_beam != null && _beamMat != null)
                {
                    float bu = Mathf.Clamp01(_elapsed / (Duration * 0.72f));
                    float h = Mathf.Lerp(1.0f, 4.2f, bu);
                    float w = Mathf.Lerp(_baseRadius * 1.45f, _baseRadius * 0.95f, bu);
                    _beam.localPosition = Vector3.zero;
                    _beam.localScale = new Vector3(w, h, w);
                    _beam.Rotate(0f, 55f * Time.deltaTime, 0f, Space.Self);
                    var bc = _isDemolish
                        ? new Color(1.0f, 0.38f, 0.32f, Mathf.Lerp(0.32f, 0f, bu * bu))
                        : new Color(0.24f, 0.92f, 0.88f, Mathf.Lerp(0.32f, 0f, bu * bu));
                    _beamMat.SetColor("_BaseColor", bc);
                    _beamMat.color = bc;
                }

                if (_elapsed >= Duration) SafeDestroy(gameObject);
            }

            private void OnDestroy()
            {
                SafeDestroy(_ringMat);
                _ringMat = null;
                SafeDestroy(_beamMat);
                _beamMat = null;
                SafeDestroy(_particleMat);
                _particleMat = null;
            }
        }

        // ------------------------------------------------------------------ fantasma

        private Quaternion _ghostModelBaseRotation = Quaternion.identity;

        private void RebuildGhostModel()
        {
            EnsureGhostRoot();
            if (_ghostModel != null) SafeDestroy(_ghostModel);
            _ghostModel = null;
            _ghostModelYOffset = 0f;
            if (_selected == null) return;

            bool usedFallbackHolo = false;
            var prefab = string.IsNullOrEmpty(_selected.ModelResourcePath)
                ? null
                : Resources.Load<GameObject>(_selected.ModelResourcePath);
            if (prefab == null)
            {
                prefab = Resources.Load<GameObject>(HoloScanModelResourcePath);
                usedFallbackHolo = true;
            }

            if (prefab != null)
            {
                _ghostModel = Instantiate(prefab, _ghostRoot);
                _ghostModel.name = "BuildGhost_" + _selected.Id;
                _ghostModelBaseRotation = prefab.transform.localRotation;
                _ghostModel.transform.localPosition = Vector3.zero;
                _ghostModel.transform.localRotation = _ghostModelBaseRotation;
                if (usedFallbackHolo)
                {
                    float s = PlanetSurfaceRenderer.TileScale;
                    _ghostModel.transform.localScale = new Vector3(_selected.Width * s * 0.88f, 2.2f, _selected.Depth * s * 0.88f);
                }
                else
                {
                    float recommendedScale = AAAVisualMaterialUpgrader.GetRecommendedWorldScale("Struct_" + _selected.Id, _selected.ModelResourcePath);
                    float appliedScale = !Mathf.Approximately(recommendedScale, 1.0f) ? recommendedScale : _selected.ModelScale;
                    _ghostModel.transform.localScale = Vector3.Scale(prefab.transform.localScale, Vector3.one * appliedScale);
                }
            }
            else
            {
                float s = PlanetSurfaceRenderer.TileScale;
                _ghostModel = new GameObject("BuildGhost_" + _selected.Id);
                _ghostModel.transform.SetParent(_ghostRoot, false);
                _ghostModelBaseRotation = Quaternion.identity;
                _ghostModel.transform.localScale = new Vector3(_selected.Width * s * 0.88f, 2.2f, _selected.Depth * s * 0.88f);
                var mf = _ghostModel.AddComponent<MeshFilter>();
                mf.sharedMesh = GetHoloColumnMesh();
                _ghostModel.AddComponent<MeshRenderer>();
            }

            foreach (var col in _ghostModel.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);

            bool hasBounds = false;
            Bounds totalBounds = default;
            foreach (var r in _ghostModel.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                int slotCount = r.sharedMaterials != null && r.sharedMaterials.Length > 0 ? r.sharedMaterials.Length : 1;
                var mats = new Material[slotCount];
                for (int i = 0; i < mats.Length; i++) mats[i] = _ghostModelMat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (!hasBounds) { totalBounds = r.bounds; hasBounds = true; }
                else totalBounds.Encapsulate(r.bounds);
            }
            if (hasBounds)
            {
                float dy = _ghostModel.transform.position.y - totalBounds.min.y;
                if (Mathf.Abs(dy) > 0.002f && Mathf.Abs(dy) < 12f)
                    _ghostModelYOffset = dy;
            }
        }

        private void DrawGhost(BasePlacementEvaluation ev)
        {
            EnsureGhostRoot();
            SetGhostTileCount(ev.Tiles.Count);
            float s = PlanetSurfaceRenderer.TileScale;
            for (int i = 0; i < ev.Tiles.Count; i++)
            {
                var t = ev.Tiles[i];
                var q = _ghostTiles[i];
                float ty = GetSurfaceY(t.X, t.Z);
                q.transform.position = new Vector3(t.X * s, ty + GhostLift, t.Z * s);
                var qmr = q.GetComponent<MeshRenderer>();
                if (qmr != null)
                {
                    var mat = ev.TileValid[i] && ev.IsValid ? _validMat : _invalidMat;
                    int sc = qmr.sharedMaterials != null && qmr.sharedMaterials.Length > 0 ? qmr.sharedMaterials.Length : 1;
                    if (sc == 1) qmr.sharedMaterial = mat;
                    else
                    {
                        var arr = new Material[sc];
                        for (int m = 0; m < sc; m++) arr[m] = mat;
                        qmr.sharedMaterials = arr;
                    }
                }
            }
            if (_ghostModel != null)
            {
                float cx = (ev.OriginX + (ev.Width - 1) * 0.5f) * s;
                float cz = (ev.OriginZ + (ev.Depth - 1) * 0.5f) * s;
                float baseY = GetSurfaceY(ev.OriginX, ev.OriginZ);
                Vector3 ghostCenterWorld = new Vector3(cx, baseY + GhostLift + 0.35f, cz);
                _ghostModel.transform.position = new Vector3(cx, baseY + GhostLift + _ghostModelYOffset, cz);
                if (_ghostModelMat != null)
                {
                    var tint = ev.IsValid
                        ? (_toolMode == BaseBuildToolMode.Move ? new Color(0.28f, 0.84f, 1f, 0.45f) : new Color(0.24f, 0.96f, 0.74f, 0.45f))
                        : new Color(1f, 0.30f, 0.28f, 0.45f);
                    if (_ghostModelMat.HasProperty("_BaseColor"))
                        _ghostModelMat.SetColor("_BaseColor", tint);
                    _ghostModelMat.color = tint;
                }

                // Anel holográfico exibindo exatamente o raio usado por BasePlacementRules.IsRevealed
                EnsureRevealRing();
                if (_revealRing != null && _selected != null)
                {
                    int radTiles = Mathf.Max(1, _selected.RevealRadiusTiles);
                    float r = (radTiles + Math.Max(ev.Width, ev.Depth) * 0.5f) * s;
                    _revealRing.gameObject.SetActive(true);
                    _revealRing.transform.position = new Vector3(cx, baseY + GhostLift + 0.08f, cz);
                    const int segs = 48;
                    _revealRing.positionCount = segs;
                    for (int si = 0; si < segs; si++)
                    {
                        float ang = (si / (float)segs) * Mathf.PI * 2f;
                        _revealRing.SetPosition(si, new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r));
                    }
                    if (_revealRingMat != null)
                    {
                        var rc = ev.IsValid ? new Color(0.18f, 0.94f, 0.84f, 0.78f) : new Color(1f, 0.32f, 0.28f, 0.78f);
                        if (_revealRingMat.HasProperty("_BaseColor")) _revealRingMat.SetColor("_BaseColor", rc);
                        _revealRingMat.color = rc;
                    }
                }

                // ResourceLinks holográficos ligando o fantasma a nós de recurso, minas, relés e QG
                UpdateResourceLinks(ghostCenterWorld, ev);
            }
            else
            {
                HideResourceLinks();
            }
        }

        private void EnsureRevealRing()
        {
            if (_revealRing != null) return;
            EnsureGhostRoot();
            var go = new GameObject("BuildRevealRadiusRing");
            go.transform.SetParent(_ghostRoot, false);
            _revealRing = go.AddComponent<LineRenderer>();
            _revealRing.useWorldSpace = false;
            _revealRing.loop = true;
            _revealRing.startWidth = 0.16f;
            _revealRing.endWidth = 0.16f;
            _revealRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _revealRing.receiveShadows = false;
            _revealRingMat = MakeTransparent(new Color(0.18f, 0.94f, 0.84f, 0.78f));
            _revealRing.sharedMaterial = _revealRingMat;
            go.SetActive(false);
        }

        private void HideResourceLinks()
        {
            for (int i = 0; i < _resourceLinkLines.Count; i++)
            {
                var lr = _resourceLinkLines[i];
                if (lr != null && lr.gameObject.activeSelf)
                    lr.gameObject.SetActive(false);
            }
        }

        private void UpdateResourceLinks(Vector3 originWorld, BasePlacementEvaluation ev)
        {
            _linkScratch.Clear();
            var grid = _session?.ActiveGrid;
            var fp = _revealFootprint ?? _footprint;
            float s = PlanetSurfaceRenderer.TileScale;
            float ghostCx = ev.OriginX + (ev.Width - 1) * 0.5f;
            float ghostCz = ev.OriginZ + (ev.Depth - 1) * 0.5f;
            int radTiles = _selected != null ? Mathf.Max(4, _selected.RevealRadiusTiles) : 6;

            // 1. Estruturas de logística/visão próximas (QG, Mina Planetária, Relé ANU)
            if (fp != null)
            {
                float maxStructDistSq = (radTiles + 12f) * (radTiles + 12f);
                const float maxHqDistSq = 30f * 30f;
                for (int i = 0; i < fp.Buildings.Count; i++)
                {
                    var b = fp.Buildings[i];
                    bool isHq = string.Equals(b.BuildingId, BaseBuildingCatalog.HeadquartersId, StringComparison.OrdinalIgnoreCase);
                    bool isMine = string.Equals(b.BuildingId, "planetary_mine", StringComparison.OrdinalIgnoreCase);
                    bool isRelay = string.Equals(b.BuildingId, "anu_relay_beacon", StringComparison.OrdinalIgnoreCase);
                    if (!isHq && !isMine && !isRelay) continue;
                    float dx = b.CenterX - ghostCx;
                    float dz = b.CenterZ - ghostCz;
                    float distSq = dx * dx + dz * dz;
                    if (distSq < 0.25f) continue;
                    if (distSq > (isHq ? maxHqDistSq : maxStructDistSq)) continue;
                    float wy = GetSurfaceY(Mathf.RoundToInt(b.CenterX), Mathf.RoundToInt(b.CenterZ)) + 0.55f;
                    _linkScratch.Add(new ResourceLinkTarget
                    {
                        WorldPos = new Vector3(b.CenterX * s, wy, b.CenterZ * s),
                        DistSq = distSq,
                        IsStructureLink = true
                    });
                }
            }

            // 2. Nós de recurso próximos no grid (minérios, cristais, meteoros, ervas)
            if (grid != null)
            {
                int scanR = Mathf.Clamp(radTiles, 5, 10);
                int minX = Mathf.RoundToInt(ghostCx) - scanR;
                int maxX = Mathf.RoundToInt(ghostCx) + scanR;
                int minZ = Mathf.RoundToInt(ghostCz) - scanR;
                int maxZ = Mathf.RoundToInt(ghostCz) + scanR;
                float maxNodeDistSq = scanR * scanR;
                for (int tz = minZ; tz <= maxZ; tz++)
                {
                    for (int tx = minX; tx <= maxX; tx++)
                    {
                        var cell = grid.PeekTile(tx, tz);
                        if (cell == null || cell.ResourceNode == ResourceNodeType.None) continue;
                        float dx = tx - ghostCx;
                        float dz = tz - ghostCz;
                        float distSq = dx * dx + dz * dz;
                        if (distSq > maxNodeDistSq) continue;
                        _linkScratch.Add(new ResourceLinkTarget
                        {
                            WorldPos = new Vector3(tx * s, GetSurfaceY(tx, tz) + 0.48f, tz * s),
                            DistSq = distSq,
                            IsStructureLink = false
                        });
                    }
                }
            }

            _linkScratch.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));
            int count = Math.Min(MaxResourceLinks, _linkScratch.Count);
            if (count == 0)
            {
                HideResourceLinks();
                return;
            }

            EnsureGhostRoot();
            while (_resourceLinkLines.Count < count)
            {
                var go = new GameObject("BaseBuildResourceLink_" + _resourceLinkLines.Count);
                go.transform.SetParent(_ghostRoot, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 3;
                lr.startWidth = 0.14f;
                lr.endWidth = 0.09f;
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                _resourceLinkLines.Add(lr);
            }

            for (int i = 0; i < _resourceLinkLines.Count; i++)
            {
                var lr = _resourceLinkLines[i];
                if (lr == null) continue;
                bool active = i < count;
                if (lr.gameObject.activeSelf != active) lr.gameObject.SetActive(active);
                if (!active) continue;
                var target = _linkScratch[i];
                Vector3 mid = (originWorld + target.WorldPos) * 0.5f;
                mid.y += 0.55f;
                lr.SetPosition(0, originWorld);
                lr.SetPosition(1, mid);
                lr.SetPosition(2, target.WorldPos);
                if (target.IsStructureLink)
                {
                    lr.sharedMaterial = _resourceLinkStructMat;
                    lr.startColor = new Color(0.24f, 0.96f, 0.84f, 0.92f);
                    lr.endColor = new Color(0.96f, 0.80f, 0.30f, 0.92f);
                }
                else
                {
                    lr.sharedMaterial = _resourceLinkNodeMat;
                    lr.startColor = new Color(0.28f, 0.96f, 1.0f, 0.95f);
                    lr.endColor = new Color(1.0f, 0.86f, 0.34f, 0.88f);
                }
            }
        }

        private void SetGhostTileCount(int n)
        {
            EnsureGhostRoot();
            var padMesh = GetBasePadMesh();
            while (_ghostTiles.Count < n)
            {
                var q = new GameObject("BuildGhostTile");
                q.transform.SetParent(_ghostRoot, false);
                q.transform.localRotation = Quaternion.identity;
                q.transform.localScale = new Vector3(PlanetSurfaceRenderer.TileScale * 0.95f, 1f, PlanetSurfaceRenderer.TileScale * 0.95f);
                var mf = q.AddComponent<MeshFilter>();
                mf.sharedMesh = padMesh;
                var mr = q.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _ghostTiles.Add(q);
            }
            for (int i = 0; i < _ghostTiles.Count; i++) _ghostTiles[i].SetActive(i < n);
        }

        private void UpdateRevealFootprintForCurrentSelection()
        {
            if (_footprint == null)
            {
                _revealFootprint = null;
                return;
            }
            if (_toolMode == BaseBuildToolMode.Move && _selected != null)
            {
                _revealFootprint = _hasSelectedSourceOrigin
                    ? BasePlacementRules.CloneWithoutBuilding(_footprint, _selected.Id, _selectedSourceOriginX, _selectedSourceOriginZ)
                    : BasePlacementRules.CloneWithoutBuilding(_footprint, _selected.Id);
            }
            else
            {
                _revealFootprint = _footprint;
            }
        }

        private long ComputeRevealSignature(BaseFootprintGrid fp)
        {
            unchecked
            {
                long h = -3750763034362895579L;
                const long prime = 1099511628211L;
                string pid = _session?.ActivePlanet?.PlanetId ?? string.Empty;
                for (int i = 0; i < pid.Length; i++) { h ^= pid[i]; h *= prime; }
                if (fp == null) return h;
                h ^= fp.Zone.MinX; h *= prime;
                h ^= fp.Zone.MaxX; h *= prime;
                h ^= fp.Zone.MinZ; h *= prime;
                h ^= fp.Zone.MaxZ; h *= prime;
                var list = fp.Buildings;
                h ^= list.Count; h *= prime;
                for (int i = 0; i < list.Count; i++)
                {
                    var b = list[i];
                    string bid = b.BuildingId ?? string.Empty;
                    for (int k = 0; k < bid.Length; k++) { h ^= bid[k]; h *= prime; }
                    h ^= b.OriginX; h *= prime;
                    h ^= b.OriginZ; h *= prime;
                    h ^= b.Width; h *= prime;
                    h ^= b.Depth; h *= prime;
                }
                return h;
            }
        }

        /// <summary>Overlay verde-água dos tiles construíveis e revelados (dirty-gated + raios pré-calculados).</summary>
        private void RebuildRevealOverlay(bool forceRebuild)
        {
            var fp = _revealFootprint ?? _footprint;
            if (fp == null) return;
            EnsureGhostRoot();
            if (_revealOverlay == null)
            {
                _revealOverlay = new GameObject("BuildRevealOverlay");
                _revealOverlay.transform.SetParent(_ghostRoot, false);
                _revealOverlay.AddComponent<MeshFilter>();
                var mr = _revealOverlay.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _revealMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                forceRebuild = true;
            }

            long sig = ComputeRevealSignature(fp);
            if (!forceRebuild && !_revealOverlayDirty && _hasRevealHash && sig == _lastRevealHash)
            {
                _revealOverlay.SetActive(IsOpen);
                return;
            }

            _hasRevealHash = true;
            _lastRevealHash = sig;
            _revealOverlayDirty = false;

            _revealCircles.Clear();
            var buildings = fp.Buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                var b = buildings[i];
                int radius = BaseBuildingCatalog.TryGet(b.BuildingId, out var def) ? def.RevealRadiusTiles : 4;
                float r = radius + Math.Max(b.Width, b.Depth) * 0.5f;
                _revealCircles.Add(new RevealCircle
                {
                    CenterX = b.CenterX,
                    CenterZ = b.CenterZ,
                    RadiusSq = r * r
                });
            }

            _revealVerts.Clear();
            _revealTris.Clear();
            float s = PlanetSurfaceRenderer.TileScale, halfTile = s * 0.46f;
            var z0 = fp.Zone;
            int circleCount = _revealCircles.Count;
            for (int z = z0.MinZ; z <= z0.MaxZ; z++)
            {
                for (int x = z0.MinX; x <= z0.MaxX; x++)
                {
                    if (!fp.IsGroundBuildable(x, z) || fp.IsOccupied(x, z)) continue;
                    bool revealed = false;
                    for (int ci = 0; ci < circleCount; ci++)
                    {
                        var c = _revealCircles[ci];
                        float dx = x - c.CenterX;
                        float dz = z - c.CenterZ;
                        if (dx * dx + dz * dz <= c.RadiusSq)
                        {
                            revealed = true;
                            break;
                        }
                    }
                    if (!revealed) continue;
                    int b = _revealVerts.Count;
                    float cx = x * s, cz = z * s;
                    float y = GetSurfaceY(x, z) + 0.014f;
                    _revealVerts.Add(new Vector3(cx - halfTile, y, cz - halfTile));
                    _revealVerts.Add(new Vector3(cx - halfTile, y, cz + halfTile));
                    _revealVerts.Add(new Vector3(cx + halfTile, y, cz + halfTile));
                    _revealVerts.Add(new Vector3(cx + halfTile, y, cz - halfTile));
                    _revealTris.Add(b); _revealTris.Add(b + 1); _revealTris.Add(b + 2);
                    _revealTris.Add(b); _revealTris.Add(b + 2); _revealTris.Add(b + 3);
                }
            }
            if (_revealMesh == null)
                _revealMesh = new Mesh { name = "BuildRevealOverlayMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            else
                _revealMesh.Clear();
            _revealMesh.SetVertices(_revealVerts);
            _revealMesh.SetTriangles(_revealTris, 0);
            _revealMesh.RecalculateNormals();
            _revealMesh.RecalculateBounds();
            _revealOverlay.GetComponent<MeshFilter>().sharedMesh = _revealMesh;
            _revealOverlay.SetActive(IsOpen);
        }

        private void RefreshFootprint(bool forceRebuild = false)
        {
            _footprint = _session != null ? _session.GetActiveBaseFootprint() : new BaseFootprintGrid(BaseBuildZone.Default);
            InvalidateGhostCache();
            UpdateRevealFootprintForCurrentSelection();
            if (forceRebuild) _revealOverlayDirty = true;
            RebuildRevealOverlay(forceRebuild);
        }

        private void EnsureGhostRoot()
        {
            if (_ghostRoot != null) return;
            _ghostRoot = new GameObject("BaseBuildGhostRoot").transform;
            _ghostRoot.SetParent(transform, false);
            _validMat = MakeTransparent(new Color(0.18f, 0.94f, 0.78f, 0.46f));
            _invalidMat = MakeTransparent(new Color(1f, 0.22f, 0.22f, 0.50f));
            _ghostModelMat = MakeTransparent(new Color(0.24f, 0.96f, 0.74f, 0.44f));
            _revealMat = MakeTransparent(new Color(0.16f, 0.90f, 0.84f, 0.14f));
            _resourceLinkNodeMat = MakeTransparent(new Color(0.36f, 0.96f, 1.0f, 0.88f));
            _resourceLinkStructMat = MakeTransparent(new Color(0.24f, 0.96f, 0.84f, 0.88f));
        }

        private static Material MakeTransparent(Color c)
        {
            var template = Resources.Load<Material>("HD2D_TransparentTemplate");
            Material m;
            if (template != null && template.shader != null && !InteractableVisualGuard.IsErrorShader(template.shader))
            {
                m = new Material(template);
            }
            else
            {
                var sh = Shader.Find("Universal Render Pipeline/Unlit")
                      ?? Shader.Find("Sprites/Default")
                      ?? Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Standard");
                if (sh == null || InteractableVisualGuard.IsErrorShader(sh))
                    return null;
                m = new Material(sh);
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
                if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
        }

        // ------------------------------------------------------------------ UI do palete AAA (TerraNovaBaseAaa.uss)

        private void EnsureBuilt()
        {
            if (_host != null) return;
            _host = new GameObject("BaseBuildModeUI");
            _host.transform.SetParent(transform, false);
            _document = _host.AddComponent<UIDocument>();
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            var defaultTheme = Resources.Load<ThemeStyleSheet>(RuntimeThemeResourcePath);
            if (defaultTheme != null)
                _panelSettings.themeStyleSheet = defaultTheme;
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = 260;
            _document.panelSettings = _panelSettings;

            _root = _document.rootVisualElement;
            _root.pickingMode = PickingMode.Ignore;
            _root.AddToClassList("tn-hud-root");

            var uss = Resources.Load<StyleSheet>(StylesheetResourcePath);
            if (uss != null) _root.styleSheets.Add(uss);

            var dock = new VisualElement { name = "base_build_dock" };
            dock.AddToClassList("tn-build-dock");
            dock.pickingMode = PickingMode.Ignore;
            _root.Add(dock);

            // Cartão do tutorial de 5 passos (acima do painel principal)
            BuildTutorialCard(dock);

            _panel = new VisualElement { name = "base_build_panel" };
            _panel.AddToClassList("tn-build-panel");
            _panel.AddToClassList("tn-build-panel--main");
            _panel.RegisterCallback<PointerEnterEvent>(_ => _pointerOverMainPanel = true);
            _panel.RegisterCallback<PointerLeaveEvent>(_ => _pointerOverMainPanel = false);

            var bgTex = Resources.Load<Texture2D>(BgBaseBuildPanelPath);
            if (bgTex != null)
            {
                _panel.style.backgroundImage = new StyleBackground(bgTex);
                _panel.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            }
            dock.Add(_panel);

            // Frame 9-slice real sobre o painel (se presente em disco)
            var frameTex = Resources.Load<Texture2D>(FrameBaseBuildModalPath);
            if (frameTex != null)
            {
                var frameEl = new VisualElement { name = "base_build_frame_overlay", pickingMode = PickingMode.Ignore };
                frameEl.style.position = Position.Absolute;
                frameEl.style.left = -4; frameEl.style.top = -4;
                frameEl.style.right = -4; frameEl.style.bottom = -4;
                frameEl.style.backgroundImage = new StyleBackground(frameTex);
                frameEl.style.unitySliceLeft = 48; frameEl.style.unitySliceRight = 48;
                frameEl.style.unitySliceTop = 48; frameEl.style.unitySliceBottom = 48;
                _panel.Add(frameEl);
            }

            // Header: Título Multi-Colônia + Abas de Modo + Tutorial + Girar + Fechar (100% PNG icons!)
            var header = new VisualElement();
            header.AddToClassList("tn-build-header");
            header.style.flexShrink = 0;

            var titleBlock = new VisualElement();
            titleBlock.AddToClassList("tn-build-title-block");
            _kickerLbl = new Label();
            _kickerLbl.AddToClassList("tn-build-kicker");
            _titleLbl = new Label();
            _titleLbl.AddToClassList("tn-build-title");
            titleBlock.Add(_kickerLbl);
            titleBlock.Add(_titleLbl);
            header.Add(titleBlock);

            var modeTabs = new VisualElement { name = "base_build_mode_tabs" };
            modeTabs.AddToClassList("tn-build-mode-tabs");
            _tabBuildBtn = CreateModeTab(IconBuildPath, string.Empty, () => SetToolMode(BaseBuildToolMode.Build), "base_build_tab_build");
            _tabMoveBtn = CreateModeTab(IconMovePath, string.Empty, () => SetToolMode(BaseBuildToolMode.Move), "base_build_tab_move");
            _tabDemolishBtn = CreateModeTab(IconDemolishPath, string.Empty, () => SetToolMode(BaseBuildToolMode.Demolish), "base_build_tab_demolish");
            modeTabs.Add(_tabBuildBtn);
            modeTabs.Add(_tabMoveBtn);
            modeTabs.Add(_tabDemolishBtn);
            header.Add(modeTabs);

            var headerActions = new VisualElement();
            headerActions.AddToClassList("tn-build-header-actions");

            _tutorialReplayBtn = new Button(() => ShowTutorial(0)) { name = "base_build_help_btn" };
            _tutorialReplayBtn.AddToClassList("tn-btn");
            _tutorialReplayBtn.AddToClassList("tn-btn--neutral");
            _tutorialReplayBtn.AddToClassList("tn-build-help-btn");
            CosmicUi.SetButtonIconAndText(_tutorialReplayBtn, IconHelpPath, "?", 14f, 4f);
            headerActions.Add(_tutorialReplayBtn);

            _rotateBtn = new Button(Rotate) { name = "base_build_rotate_btn" };
            _rotateBtn.AddToClassList("tn-btn");
            _rotateBtn.AddToClassList("tn-btn--aqua");
            headerActions.Add(_rotateBtn);

            _closeBtn = new Button(Close) { name = "base_build_close_btn" };
            _closeBtn.AddToClassList("tn-btn");
            _closeBtn.AddToClassList("tn-btn--danger");
            headerActions.Add(_closeBtn);

            header.Add(headerActions);
            _panel.Add(header);

            // Faixa de Progresso Unificado (Core x/6 | Defesas y/54) + Paginação PNG + Estoque ao Vivo
            var walletBar = new VisualElement { name = "base_build_wallet_bar" };
            walletBar.AddToClassList("tn-build-wallet-bar");
            walletBar.style.flexShrink = 0;

            var progWrap = new VisualElement();
            progWrap.AddToClassList("tn-progress-wrap");
            _progressLabel = new Label("0/6 | 0/54");
            _progressLabel.AddToClassList("tn-progress-label");
            progWrap.Add(_progressLabel);
            var progTrack = new VisualElement();
            progTrack.AddToClassList("tn-progress-track");
            _progressFill = new VisualElement();
            _progressFill.AddToClassList("tn-progress-fill");
            progTrack.Add(_progressFill);
            progWrap.Add(progTrack);
            walletBar.Add(progWrap);

            // Controles de paginação com keycaps PNG oficiais (sem ASCII "<"/">")
            var pageWrap = new VisualElement();
            pageWrap.AddToClassList("tn-page-bar");
            _prevPageBtn = CreatePageIconButton(() => ChangePalettePage(-1), "base_build_prev_page", IconPagePrevPath);
            _pageLbl = new Label("1/3");
            _pageLbl.AddToClassList("tn-progress-label");
            _pageLbl.AddToClassList("tn-page-label");
            _nextPageBtn = CreatePageIconButton(() => ChangePalettePage(1), "base_build_next_page", IconPageNextPath);
            pageWrap.Add(_prevPageBtn);
            pageWrap.Add(_pageLbl);
            pageWrap.Add(_nextPageBtn);
            walletBar.Add(pageWrap);

            var resStrip = new VisualElement();
            resStrip.AddToClassList("tn-resource-strip");
            resStrip.Add(CreateWalletChip(IconWalletSobPath, "0 SOB", "tn-res-chip-item--sob", out _walletSob));
            resStrip.Add(CreateWalletChip(IconWalletMetalPath, "0M", "tn-res-chip-item--met", out _walletMet));
            resStrip.Add(CreateWalletChip(IconWalletMineralPath, "0Min", "tn-res-chip-item--min", out _walletMin));
            resStrip.Add(CreateWalletChip(IconWalletOrganicPath, "0 Org", "tn-res-chip-item--org", out _walletOrg, isLast: true));
            walletBar.Add(resStrip);
            _panel.Add(walletBar);

            // ScrollView vertical para segurança em viewports estreitos / 32:9 ultrawide (logicalH=764px)
            _paletteScroll = new ScrollView(ScrollViewMode.Vertical) { name = "base_build_palette_scroll" };
            _paletteScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _paletteScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _paletteScroll.style.flexGrow = 0;
            _paletteScroll.style.flexShrink = 1;
            _paletteScroll.style.minWidth = 0;
            _paletteScroll.style.minHeight = 0;
            _paletteScroll.style.width = Length.Percent(100);
            _paletteScroll.contentContainer.style.minWidth = 0;
            _paletteScroll.contentContainer.style.width = Length.Percent(100);
            _paletteScroll.contentContainer.style.alignItems = Align.Center;
            _panel.Add(_paletteScroll);

            // Palete paginado de Cards (ExpandedPalette = 13 estruturas)
            _palette = new VisualElement { name = "base_build_palette" };
            _palette.AddToClassList("tn-build-palette");
            _palette.style.width = Length.Percent(100);
            _palette.style.paddingTop = 4;
            _palette.style.paddingBottom = 2;
            _paletteScroll.Add(_palette);

            var paletteDefs = BaseBuildingCatalog.ExpandedPalette();
            for (int i = 0; i < paletteDefs.Count; i++)
                _palette.Add(BuildCard(paletteDefs[i], (i % CardsPerPage) + 1));

            // Rodapé de Status + Descrição da Estrutura + Upgrade inline de Módulo + Atalhos
            var detailStrip = new VisualElement();
            detailStrip.AddToClassList("tn-build-detail-strip");
            detailStrip.style.flexShrink = 0;

            _status = new Label();
            _status.AddToClassList("tn-build-status");
            detailStrip.Add(_status);

            _roleDesc = new Label();
            _roleDesc.AddToClassList("tn-build-role-desc");
            detailStrip.Add(_roleDesc);

            _moduleRow = new VisualElement { name = "base_build_module_row" };
            _moduleRow.AddToClassList("tn-build-module-row");
            var modInfo = new VisualElement();
            modInfo.AddToClassList("tn-build-module-info");
            _moduleNameLbl = new Label();
            _moduleNameLbl.AddToClassList("tn-build-module-name");
            _moduleCostLbl = new Label();
            _moduleCostLbl.AddToClassList("tn-build-module-cost");
            modInfo.Add(_moduleNameLbl);
            modInfo.Add(_moduleCostLbl);
            _moduleUpgradeBtn = new Button(OnUpgradeActiveModuleClicked) { name = "base_build_module_upgrade_btn" };
            _moduleUpgradeBtn.AddToClassList("tn-btn");
            _moduleUpgradeBtn.AddToClassList("tn-btn--gold");
            _moduleUpgradeBtn.AddToClassList("tn-build-module-btn");
            _moduleRow.Add(modInfo);
            _moduleRow.Add(_moduleUpgradeBtn);
            detailStrip.Add(_moduleRow);

            _hint = new Label();
            _hint.AddToClassList("tn-build-hint");
            detailStrip.Add(_hint);
            _panel.Add(detailStrip);

            // Modal interno de confirmação de Demolição (UI Toolkit)
            _confirmOverlay = new VisualElement { name = "base_build_demolish_confirm" };
            _confirmOverlay.AddToClassList("tn-build-demolish-backdrop");
            _confirmOverlay.style.display = DisplayStyle.None;
            _confirmOverlay.RegisterCallback<PointerEnterEvent>(_ => _pointerOverConfirmOverlay = true);
            _confirmOverlay.RegisterCallback<PointerLeaveEvent>(_ => _pointerOverConfirmOverlay = false);

            var cCard = new VisualElement();
            cCard.AddToClassList("tn-build-panel");
            cCard.AddToClassList("tn-build-panel--demolish");
            cCard.AddToClassList("tn-build-demolish-card");

            var cHead = new VisualElement();
            cHead.AddToClassList("tn-build-demolish-head");
            var warnIcon = CosmicUi.CreateInlineImageIcon(IconWarningPath, 20f, "demolish_warn_icon");
            if (warnIcon != null) { warnIcon.style.marginRight = 8; cHead.Add(warnIcon); }
            _confirmTitle = new Label();
            _confirmTitle.AddToClassList("tn-build-title");
            cHead.Add(_confirmTitle);
            cCard.Add(cHead);

            _confirmMeta = new Label();
            _confirmMeta.AddToClassList("tn-build-demolish-meta");
            cCard.Add(_confirmMeta);

            _confirmBody = new Label();
            _confirmBody.AddToClassList("tn-build-role-desc");
            cCard.Add(_confirmBody);

            var cBtns = new VisualElement();
            cBtns.AddToClassList("tn-build-demolish-actions");
            _confirmCycleBtn = new Button(CyclePendingDemolishInstance) { name = "demolish_cycle_btn" };
            _confirmCycleBtn.AddToClassList("tn-btn");
            _confirmCycleBtn.AddToClassList("tn-btn--aqua");
            _confirmCancelBtn = new Button(HideDemolishConfirmation) { name = "demolish_cancel_btn" };
            _confirmCancelBtn.AddToClassList("tn-btn");
            _confirmCancelBtn.AddToClassList("tn-btn--neutral");
            _confirmYesBtn = new Button(ConfirmPendingDemolish) { name = "demolish_confirm_btn" };
            _confirmYesBtn.AddToClassList("tn-btn");
            _confirmYesBtn.AddToClassList("tn-btn--danger");
            cBtns.Add(_confirmCycleBtn);
            cBtns.Add(_confirmCancelBtn);
            cBtns.Add(_confirmYesBtn);
            cCard.Add(cBtns);
            _confirmOverlay.Add(cCard);
            _root.Add(_confirmOverlay);

            RefreshHeaderTitles();
            RefreshLocalizedStaticLabels();
            RefreshRotateButton();
            RefreshModuleUpgradeRow(_activeDetailBuildingId);
        }

        private void BuildTutorialCard(VisualElement dock)
        {
            _tutorialCard = new VisualElement { name = "base_build_tutorial_card" };
            _tutorialCard.AddToClassList("tn-build-tut-card");
            _tutorialCard.style.display = DisplayStyle.None;
            _tutorialCard.RegisterCallback<PointerEnterEvent>(_ => _pointerOverTutorialCard = true);
            _tutorialCard.RegisterCallback<PointerLeaveEvent>(_ => _pointerOverTutorialCard = false);

            var head = new VisualElement();
            head.AddToClassList("tn-build-tut-head");

            var headLeft = new VisualElement();
            headLeft.AddToClassList("tn-build-tut-head-left");
            var helpIcon = CosmicUi.CreateInlineImageIcon(IconHelpPath, 16f, "tut_help_icon");
            if (helpIcon != null) { helpIcon.style.marginRight = 6; headLeft.Add(helpIcon); }
            _tutorialStepLbl = new Label("1/5");
            _tutorialStepLbl.AddToClassList("tn-build-tut-step");
            headLeft.Add(_tutorialStepLbl);
            _tutorialTitleLbl = new Label();
            _tutorialTitleLbl.AddToClassList("tn-build-tut-title");
            headLeft.Add(_tutorialTitleLbl);
            head.Add(headLeft);
            _tutorialCard.Add(head);

            _tutorialBodyLbl = new Label();
            _tutorialBodyLbl.AddToClassList("tn-build-tut-body");
            _tutorialCard.Add(_tutorialBodyLbl);

            var actions = new VisualElement();
            actions.AddToClassList("tn-build-tut-actions");
            _tutorialSkipBtn = new Button(() => HideTutorial(markCompleted: true)) { name = "base_build_tut_skip" };
            _tutorialSkipBtn.AddToClassList("tn-btn");
            _tutorialSkipBtn.AddToClassList("tn-btn--neutral");
            _tutorialSkipBtn.AddToClassList("tn-build-tut-btn");
            _tutorialSkipBtn.AddToClassList("tn-build-tut-btn--skip");
            actions.Add(_tutorialSkipBtn);

            var nav = new VisualElement();
            nav.AddToClassList("tn-build-tut-nav");
            _tutorialBackBtn = new Button(() => ShowTutorial(_tutorialStep - 1)) { name = "base_build_tut_back" };
            _tutorialBackBtn.AddToClassList("tn-btn");
            _tutorialBackBtn.AddToClassList("tn-btn--neutral");
            _tutorialBackBtn.AddToClassList("tn-build-tut-btn");
            _tutorialNextBtn = new Button(AdvanceTutorialStep) { name = "base_build_tut_next" };
            _tutorialNextBtn.AddToClassList("tn-btn");
            _tutorialNextBtn.AddToClassList("tn-btn--gold");
            _tutorialNextBtn.AddToClassList("tn-build-tut-btn");
            nav.Add(_tutorialBackBtn);
            nav.Add(_tutorialNextBtn);
            actions.Add(nav);
            _tutorialCard.Add(actions);

            dock.Add(_tutorialCard);
        }

        private string GetTutorialPrefsKey()
        {
            string scope = !string.IsNullOrEmpty(_session?.CampaignId) ? _session.CampaignId : "default";
            return TutorialPrefsPrefix + scope;
        }

        private bool ShouldAutoShowTutorial()
        {
            if (_session == null || !_session.IsActivePlanetConquered) return false;
            string pid = _session.ActivePlanet?.PlanetId;
            if (string.IsNullOrWhiteSpace(pid)) return false;
            // Habilita o tutorial de 5 passos em qualquer colônia conquistada (Terra Nova case-insensitive
            // ou demais colônias), exibido automaticamente apenas uma vez por campanha.
            bool isTerraNova = TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(pid);
            if (!isTerraNova && _session.ActivePlanetConquestRecord?.IsConquered != true)
                return false;
            return PlayerPrefs.GetInt(GetTutorialPrefsKey(), 0) == 0;
        }

        public void ShowTutorial(int stepIndex)
        {
            if (_tutorialCard == null) return;
            _tutorialStep = Mathf.Clamp(stepIndex, 0, TutorialStepCount - 1);
            _tutorialVisible = true;
            _tutorialCard.style.display = DisplayStyle.Flex;
            RefreshTutorialStepUi();
        }

        public void AdvanceTutorialStep()
        {
            if (_tutorialStep + 1 >= TutorialStepCount)
                HideTutorial(markCompleted: true);
            else
                ShowTutorial(_tutorialStep + 1);
        }

        public void HideTutorial(bool markCompleted)
        {
            _tutorialVisible = false;
            _pointerOverTutorialCard = false;
            if (_tutorialCard != null) _tutorialCard.style.display = DisplayStyle.None;
            if (markCompleted && Application.isPlaying)
            {
                PlayerPrefs.SetInt(GetTutorialPrefsKey(), 1);
                PlayerPrefs.Save();
            }
        }

        private void RefreshTutorialStepUi()
        {
            if (_tutorialCard == null) return;
            _tutorialStepLbl.text = $"{_tutorialStep + 1}/{TutorialStepCount}";

            string title;
            string body;
            switch (_tutorialStep)
            {
                case 0:
                    title = Loc("base_build.tut.step0.title",
                        "Modo Base & Atalho [B]",
                        "Base Mode & [B] Shortcut");
                    body = Loc("base_build.tut.step0.body",
                        "Pressione [B] a qualquer momento em uma colônia conquistada para abrir ou fechar o Modo Construção. Use as abas CONSTRUIR, MOVER (grátis) e DEMOLIR (reembolso de 50%; o QG é protegido).",
                        "Press [B] anytime inside a conquered colony to open or close Build Mode. Use BUILD, MOVE (free), and DEMOLISH (50% refund; the Headquarters stays protected).");
                    break;
                case 1:
                    title = Loc("base_build.tut.step1.title",
                        "Seleção & Rotação [Space]",
                        "Selection & Rotation [Space]");
                    body = Loc("base_build.tut.step1.body",
                        "Escolha uma estrutura com [1-6] ou clicando no card. Gire em 90 graus com [Espaço] ou botão do meio do mouse. Clique esquerdo confirma em tiles verdes; botão direito ou [Esc] cancela.",
                        "Pick a structure with [1-6] or by clicking its card. Rotate 90 deg with [Space] or middle-click. Left-click confirms on green tiles; right-click or [Esc] cancels.");
                    break;
                case 2:
                    title = Loc("base_build.tut.step2.title",
                        "Paginação & Defesas da Colônia",
                        "Pagination & Colony Defenses");
                    body = Loc("base_build.tut.step2.body",
                        "Use [PageUp]/[PageDown], [ ] ou as setas para navegar entre os 6 prédios principais e as 7 fortificações/defesas ANU. Em MOVER ou DEMOLIR, repita o clique no card para alternar entre instâncias.",
                        "Use [PageUp]/[PageDown], [ ] or the arrows to browse all 6 core buildings and 7 ANU defenses/fortifications. In MOVE or DEMOLISH, repeat card clicks to cycle through instances.");
                    break;
                case 3:
                    title = Loc("base_build.tut.step3.title",
                        "Área Revelada & ResourceLinks",
                        "Reveal Radius & ResourceLinks");
                    body = Loc("base_build.tut.step3.body",
                        "O anel holográfico mostra exatamente o RevealRadiusTiles real que cada estrutura libera. Posicione novos prédios dentro da área verde-água; as linhas brilhantes ligam o fantasma a nós de recurso, minas, relés e QG.",
                        "The holographic ring displays the exact RevealRadiusTiles perimeter each structure opens. Place new buildings inside the teal overlay; luminous lines link your ghost to resource nodes, mines, relays, and HQ.");
                    break;
                default:
                    title = Loc("base_build.tut.step4.title",
                        "Coletores & Upgrades de Módulo",
                        "Harvesters & Module Upgrades");
                    body = Loc("base_build.tut.step4.body",
                        "Robôs e coletores da colônia abastecem SOB, Metais e Minerais continuamente. Clique em Evoluir Módulo no rodapé para fortalecer o módulo vinculado (Silo, Celeiro, Estufa, Forja, Doca ou Radar) sem sair do Modo Base!",
                        "Colony workers and harvesters continuously supply SOB, Metals, and Minerals. Click Upgrade Module in the bottom strip to strengthen the linked module (Silo, Barn, Greenhouse, Forge, Warp Dock, or Radar) right inside Base Mode!");
                    break;
            }

            _tutorialTitleLbl.text = title;
            _tutorialBodyLbl.text = body;
            CosmicUi.SetButtonIconAndText(_tutorialSkipBtn, IconClosePath,
                Loc("base_build.tut.skip", "PULAR", "SKIP"), 11f, 4f);
            _tutorialBackBtn.style.display = _tutorialStep > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            CosmicUi.SetButtonIconAndText(_tutorialBackBtn, IconPagePrevPath,
                Loc("base_build.tut.back", "ANTERIOR", "BACK"), 11f, 4f);
            bool isLast = _tutorialStep + 1 >= TutorialStepCount;
            CosmicUi.SetButtonIconAndText(_tutorialNextBtn, isLast ? IconCheckPath : IconPageNextPath,
                isLast
                    ? Loc("base_build.tut.done", "CONCLUIR", "FINISH")
                    : Loc("base_build.tut.next", "PRÓXIMO", "NEXT"),
                11f, 4f);
        }

        private static Button CreatePageIconButton(Action onClick, string name, string iconPath)
        {
            var btn = new Button(onClick) { name = name, text = string.Empty };
            btn.AddToClassList("tn-btn");
            btn.AddToClassList("tn-btn--neutral");
            btn.AddToClassList("tn-page-btn");
            var icon = CosmicUi.CreateInlineImageIcon(iconPath, 16f, name + "_icon");
            if (icon != null)
            {
                icon.AddToClassList("tn-page-icon");
                btn.Add(icon);
            }
            return btn;
        }

        private void RefreshHeaderTitles()
        {
            if (_kickerLbl != null)
                _kickerLbl.text = Loc("base_build.kicker", "ARQUITETURA COLONIAL | ANU", "COLONIAL ARCHITECTURE | ANU");
            if (_titleLbl != null)
                _titleLbl.text = LocFmt("base_build.title_fmt",
                    "MODO CONSTRUÇÃO | BASE {0}",
                    "BUILD MODE | {0}",
                    ActiveColonyName.ToUpperInvariant());
        }

        private void RefreshLocalizedStaticLabels()
        {
            if (_tabBuildBtn != null)
                CosmicUi.SetButtonIconAndText(_tabBuildBtn, IconBuildPath,
                    Loc("base_build.tab.build", "CONSTRUIR", "BUILD"), 13f, 5f);
            if (_tabMoveBtn != null)
                CosmicUi.SetButtonIconAndText(_tabMoveBtn, IconMovePath,
                    Loc("base_build.tab.move", "MOVER (GRÁTIS)", "MOVE (FREE)"), 13f, 5f);
            if (_tabDemolishBtn != null)
                CosmicUi.SetButtonIconAndText(_tabDemolishBtn, IconDemolishPath,
                    Loc("base_build.tab.demolish", "DEMOLIR (50%)", "DEMOLISH (50%)"), 13f, 5f);
            if (_tutorialReplayBtn != null)
            {
                CosmicUi.SetButtonIconAndText(_tutorialReplayBtn, IconHelpPath,
                    Loc("base_build.btn.tutorial", "AJUDA", "GUIDE"), 13f, 4f);
                _tutorialReplayBtn.tooltip = Loc("base_build.btn.tutorial_tip",
                    "Rever o tutorial de 5 passos do Modo Base.",
                    "Replay the 5-step Base Mode tutorial.");
            }
            if (_closeBtn != null)
                CosmicUi.SetButtonIconAndText(_closeBtn, IconClosePath,
                    Loc("base_build.btn.close", "FECHAR [ESC]", "CLOSE [ESC]"), 13f, 5f);
            if (_prevPageBtn != null)
                _prevPageBtn.tooltip = Loc("base_build.page_prev_tip",
                    "Página anterior [PageUp / []",
                    "Previous page [PageUp / []");
            if (_nextPageBtn != null)
                _nextPageBtn.tooltip = Loc("base_build.page_next_tip",
                    "Próxima página [PageDown / ]]",
                    "Next page [PageDown / ]]");
            if (_hint != null)
            {
                string spaceKey = Loc("base_build.key_space", RotateKeyLabel, "Space");
                _hint.text = LocFmt("base_build.hint",
                    "[1-6] Selecionar  |  [PageUp/Down] Página  |  Clique esq.: confirmar  |  [{0}]/MMB: girar 90°  |  Dir./[Esc]: cancelar",
                    "[1-6] Select  |  [PageUp/Down] Page  |  LMB: confirm  |  [{0}]/MMB: rotate 90°  |  RMB/[Esc]: cancel",
                    spaceKey);
            }
            if (_confirmTitle != null && string.IsNullOrEmpty(_pendingDemolishId))
                _confirmTitle.text = Loc("base_build.demolish.title_default", "CONFIRMAR DEMOLIÇÃO", "CONFIRM DEMOLITION");
            if (_confirmCancelBtn != null)
                CosmicUi.SetButtonIconAndText(_confirmCancelBtn, IconClosePath,
                    Loc("base_build.btn.cancel", "CANCELAR", "CANCEL"), 13f, 5f);
            if (_confirmYesBtn != null)
                CosmicUi.SetButtonIconAndText(_confirmYesBtn, IconCheckPath,
                    Loc("base_build.btn.demolish_confirm", "DEMOLIR [ENTER]", "DEMOLISH [ENTER]"), 13f, 5f);
            if (_tutorialVisible)
                RefreshTutorialStepUi();
        }

        private void ClearPendingDemolishState()
        {
            _pendingDemolishId = null;
            _hasPendingDemolishOrigin = false;
            _pendingDemolishOriginX = 0;
            _pendingDemolishOriginZ = 0;
            _pendingDemolishInstanceIdx = 0;
        }

        private void ShowDemolishConfirmation(
            BaseBuildingDefinition def,
            bool hasOrigin = false,
            int originX = 0,
            int originZ = 0,
            int instanceIdx = 0,
            int instanceCount = 1)
        {
            if (_confirmOverlay == null || def == null)
            {
                if (def != null)
                    DemolishBuildingInternal(def.Id, hasOrigin, originX, originZ);
                return;
            }
            string name = GetBuildingName(def);
            var refund = BasePlacementRules.ComputeDemolishRefund(def);
            _pendingDemolishId = def.Id;
            _hasPendingDemolishOrigin = hasOrigin;
            _pendingDemolishOriginX = originX;
            _pendingDemolishOriginZ = originZ;
            _pendingDemolishInstanceIdx = instanceIdx;
            _confirmTitle.text = LocFmt("base_build.demolish.title_fmt",
                "DEMOLIR {0}?",
                "DEMOLISH {0}?",
                name.ToUpperInvariant());
            if (_confirmMeta != null)
            {
                if (hasOrigin)
                {
                    _confirmMeta.style.display = DisplayStyle.Flex;
                    _confirmMeta.text = instanceCount > 1
                        ? LocFmt("base_build.demolish.meta_multi",
                            "Instância #{0}/{1} em ({2}, {3})",
                            "Instance #{0}/{1} at ({2}, {3})",
                            instanceIdx + 1, instanceCount, originX, originZ)
                        : LocFmt("base_build.demolish.meta_single",
                            "Coordenadas: ({0}, {1})",
                            "Coordinates: ({0}, {1})",
                            originX, originZ);
                }
                else
                {
                    _confirmMeta.style.display = DisplayStyle.None;
                }
            }
            if (_confirmCycleBtn != null)
            {
                bool showCycle = instanceCount > 1;
                _confirmCycleBtn.style.display = showCycle ? DisplayStyle.Flex : DisplayStyle.None;
                if (showCycle)
                {
                    int nextNum = ((instanceIdx + 1) % instanceCount) + 1;
                    CosmicUi.SetButtonIconAndText(_confirmCycleBtn, IconPageNextPath,
                        LocFmt("base_build.btn.next_instance", "INSTÂNCIA #{0}/{1}", "INSTANCE #{0}/{1}", nextNum, instanceCount),
                        12f, 4f);
                }
            }
            _confirmBody.text = LocFmt("base_build.demolish.body_fmt",
                "Você receberá reembolso de 50% dos recursos:\n+{0:N0} SOB | +{1}M | +{2}Min",
                "You will receive a 50% refund:\n+{0:N0} SOB | +{1}M | +{2}Min",
                refund.Sovereigns, refund.Metals, refund.Minerals);
            UIInputBlocker.SetModalOpen(DemolishConfirmModalOwner, true);
            _confirmOverlay.style.display = DisplayStyle.Flex;
        }

        private void CyclePendingDemolishInstance()
        {
            if (string.IsNullOrEmpty(_pendingDemolishId)) return;
            if (!BaseBuildingCatalog.TryGet(_pendingDemolishId, out var def)) return;
            var instances = GetSortedInstances(def.Id);
            if (instances.Count <= 1) return;
            int nextIdx = (_pendingDemolishInstanceIdx + 1) % instances.Count;
            _cycleInstanceIndex = nextIdx;
            _lastCycledBuildingId = def.Id;
            var target = instances[nextIdx];
            ShowDemolishConfirmation(def, hasOrigin: true, target.OriginX, target.OriginZ, nextIdx, instances.Count);
            GameAudioManager.PlaySfxResourceGlobal(RotateSfxResource, 0.52f);
        }

        private void HideDemolishConfirmation()
        {
            ClearPendingDemolishState();
            _pointerOverConfirmOverlay = false;
            UIInputBlocker.SetModalOpen(DemolishConfirmModalOwner, false);
            if (_confirmOverlay != null) _confirmOverlay.style.display = DisplayStyle.None;
        }

        private void ConfirmPendingDemolish()
        {
            string id = _pendingDemolishId;
            bool hasOrigin = _hasPendingDemolishOrigin;
            int ox = _pendingDemolishOriginX;
            int oz = _pendingDemolishOriginZ;
            HideDemolishConfirmation();
            if (!string.IsNullOrEmpty(id))
                DemolishBuildingInternal(id, hasOrigin, ox, oz);
        }

        private void ChangePalettePage(int delta)
        {
            int totalPages = Mathf.Max(1, Mathf.CeilToInt(_cards.Count / (float)CardsPerPage));
            _currentPage = (_currentPage + delta + totalPages) % totalPages;
            if (_paletteScroll != null) _paletteScroll.scrollOffset = Vector2.zero;
            RefreshCards();
            GameAudioManager.PlaySfxResourceGlobal(RotateSfxResource, 0.55f);
        }

        private static Button CreateModeTab(string iconPath, string text, Action onClick, string name)
        {
            var btn = new Button(onClick) { name = name };
            btn.AddToClassList("tn-mode-tab");
            CosmicUi.SetButtonIconAndText(btn, iconPath, text, 13f, 5f);
            return btn;
        }

        private static VisualElement CreateWalletChip(string iconPath, string text, string variantClass, out Label valueLabel, bool isLast = false)
        {
            var chip = new VisualElement();
            chip.pickingMode = PickingMode.Ignore;
            chip.AddToClassList("tn-res-chip-item");
            chip.AddToClassList(variantClass);
            if (isLast) chip.AddToClassList("tn-res-chip-item--last");

            var icon = CosmicUi.CreateInlineImageIcon(iconPath, 13f, null);
            if (icon != null)
            {
                icon.AddToClassList("tn-res-chip-icon");
                chip.Add(icon);
            }

            valueLabel = new Label(text);
            valueLabel.pickingMode = PickingMode.Ignore;
            valueLabel.AddToClassList("tn-res-chip-text");
            chip.Add(valueLabel);
            return chip;
        }

        private VisualElement BuildCard(BaseBuildingDefinition def, int hotkeyNum)
        {
            string name = GetBuildingName(def);
            string role = GetBuildingRole(def);

            var card = new Button(() => Select(def.Id)) { name = "card_" + def.Id, text = string.Empty };
            card.AddToClassList("tn-build-card");
            card.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (!card.enabledSelf) return;
                string curName = GetBuildingName(def);
                string curRole = GetBuildingRole(def);
                SetRoleDesc($"{curName} ({def.Width}x{def.Depth}) - {curRole}{FormatLinkedUpgradeSuffix(def.Id)}");
                if (_selected == null)
                {
                    _activeDetailBuildingId = def.Id;
                    RefreshModuleUpgradeRow(def.Id);
                }
                GameAudioManager.PlaySfxResourceGlobal(HoverSfxResource, 0.42f);
            });

            var thumb = new VisualElement();
            thumb.AddToClassList("tn-card-thumb");
            var tex = Resources.Load<Texture2D>(def.ThumbnailResourcePath);
            if (tex != null)
            {
                thumb.style.backgroundImage = new StyleBackground(tex);
                thumb.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            }
            else
            {
                var glyph = new Label(Initials(name));
                glyph.style.fontSize = 26;
                glyph.style.unityFontStyleAndWeight = FontStyle.Bold;
                glyph.style.color = new Color(0.55f, 0.94f, 0.92f, 0.95f);
                thumb.Add(glyph);
            }

            var hotkeyBadge = new Label($"[{hotkeyNum}]");
            hotkeyBadge.AddToClassList("tn-card-hotkey");
            thumb.Add(hotkeyBadge);

            var sizeBadge = new Label($"{def.Width}x{def.Depth}");
            sizeBadge.AddToClassList("tn-card-size-badge");
            thumb.Add(sizeBadge);
            card.Add(thumb);

            var nameLbl = new Label(name);
            nameLbl.AddToClassList("tn-card-name");
            card.Add(nameLbl);

            var costLbl = new Label($"{def.Cost.Sovereigns:N0} SOB\n{def.Cost.Metals}M | {def.Cost.Minerals}Min");
            costLbl.AddToClassList("tn-card-cost");
            card.Add(costLbl);

            var stateLbl = new Label();
            stateLbl.AddToClassList("tn-card-state");
            card.Add(stateLbl);

            card.tooltip = $"{name} ({def.Width}x{def.Depth}) - {role}{FormatLinkedUpgradeSuffix(def.Id)}";
            _cards.Add((def, card, hotkeyBadge, nameLbl, costLbl, stateLbl));
            return card;
        }

        private string FormatLinkedUpgradeSuffix(string buildingId)
        {
            var mod = BaseUpgradeManager.GetUpgradeModuleForBuilding(buildingId);
            if (!mod.HasValue || _session?.Upgrades == null) return string.Empty;
            int lv = _session.Upgrades.GetLevel(mod.Value);
            string modName = GetModuleDisplayName(mod.Value);
            return LocFmt("base_build.module_suffix_fmt",
                "  |  Módulo: {0} Nv.{1}",
                "  |  Module: {0} Lv.{1}",
                modName, lv);
        }

        private void OnUpgradeActiveModuleClicked()
        {
            if (_session?.Upgrades == null) return;
            var mod = BaseUpgradeManager.GetUpgradeModuleForBuilding(_activeDetailBuildingId);
            if (!mod.HasValue) return;
            var res = _session.UpgradeBaseModule(mod.Value);
            _toast?.Invoke(res.Message, res.Ok);
            SetStatus(res.Message, res.Ok);
            if (res.Ok)
            {
                GameAudioManager.PlaySfxResourceGlobal(ConfirmBuildSfxResource, 0.85f);
                RefreshWalletAndProgress();
                RefreshCards();
                RefreshModuleUpgradeRow(_activeDetailBuildingId);
                _onPlaced?.Invoke();
            }
            else
            {
                GameAudioManager.PlaySfxResourceGlobal(ErrorSfxResource, 0.78f);
                RefreshModuleUpgradeRow(_activeDetailBuildingId);
            }
        }

        private void GetWalletCounts(out int gold, out int metals, out int minerals, out int organic)
        {
            gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;
            metals = _session?.ResourceMine != null
                ? _session.ResourceMine.Metals
                : (_session?.Inventory != null ? _session.Inventory.GetCount("res_metals") : 0);
            minerals = _session?.ResourceMine != null
                ? _session.ResourceMine.Minerals
                : (_session?.Inventory != null ? _session.Inventory.GetCount("res_minerals") : 0);
            organic = _session?.ResourceMine != null
                ? _session.ResourceMine.OrganicMatter
                : (_session?.Inventory != null ? _session.Inventory.GetCount("res_organic") : 0);
        }

        private void RefreshModuleUpgradeRow(string buildingId)
        {
            if (_moduleRow == null) return;
            var mod = BaseUpgradeManager.GetUpgradeModuleForBuilding(buildingId);
            if (!mod.HasValue || _session?.Upgrades == null || !BaseUpgradeManager.Catalog.TryGetValue(mod.Value, out var def))
            {
                _moduleRow.style.display = DisplayStyle.None;
                return;
            }
            _moduleRow.style.display = DisplayStyle.Flex;
            int lv = _session.Upgrades.GetLevel(mod.Value);
            string modName = GetModuleDisplayName(mod.Value);
            _moduleNameLbl.text = LocFmt("base_build.module_row_title",
                "Módulo: {0}  Nv.{1}/{2}",
                "Module: {0}  Lv.{1}/{2}",
                modName, lv, def.MaxLevel);

            if (lv >= def.MaxLevel)
            {
                _moduleCostLbl.text = Loc("base_build.module_max", "Nível máximo atingido", "Maximum level reached");
                _moduleUpgradeBtn.SetEnabled(false);
                CosmicUi.SetButtonIconAndText(_moduleUpgradeBtn, IconCheckPath,
                    Loc("base_build.btn.module_max", "MÁXIMO", "MAX"), 12f, 4f);
                return;
            }

            var (goldCost, metCost, orgCost, minCost) = _session.Upgrades.GetNextUpgradeCost(mod.Value);
            GetWalletCounts(out int haveGold, out int haveMet, out int haveMin, out int haveOrg);
            bool afford = haveGold >= goldCost && haveMet >= metCost && haveMin >= minCost && (orgCost <= 0 || haveOrg >= orgCost);

            _moduleCostLbl.text = orgCost > 0
                ? LocFmt("base_build.module_next_cost_org",
                    "Próximo nível: {0:N0} SOB | {1}M | {2}Min | {3}Org",
                    "Next level: {0:N0} SOB | {1}M | {2}Min | {3}Org",
                    goldCost, metCost, minCost, orgCost)
                : LocFmt("base_build.module_next_cost",
                    "Próximo nível: {0:N0} SOB | {1}M | {2}Min",
                    "Next level: {0:N0} SOB | {1}M | {2}Min",
                    goldCost, metCost, minCost);
            _moduleUpgradeBtn.SetEnabled(afford);
            CosmicUi.SetButtonIconAndText(_moduleUpgradeBtn, IconUpgradePath,
                Loc("base_build.btn.upgrade_module", "EVOLUIR MÓDULO", "UPGRADE MODULE"), 12f, 4f);
            _moduleUpgradeBtn.tooltip = afford
                ? _moduleCostLbl.text
                : Loc("base_build.module_insufficient", "Recursos insuficientes para evoluir este módulo.", "Insufficient resources to upgrade this module.");
        }

        private void RefreshModeTabs()
        {
            if (_panel == null) return;
            _panel.EnableInClassList("tn-build-panel--move", _toolMode == BaseBuildToolMode.Move);
            _panel.EnableInClassList("tn-build-panel--demolish", _toolMode == BaseBuildToolMode.Demolish);

            _tabBuildBtn?.EnableInClassList("tn-mode-tab--active", _toolMode == BaseBuildToolMode.Build);
            _tabMoveBtn?.EnableInClassList("tn-mode-tab--active-move", _toolMode == BaseBuildToolMode.Move);
            _tabDemolishBtn?.EnableInClassList("tn-mode-tab--active-demolish", _toolMode == BaseBuildToolMode.Demolish);
        }

        private void RefreshWalletAndProgress()
        {
            if (_session == null || _walletSob == null) return;
            GetWalletCounts(out int gold, out int metals, out int minerals, out int organic);

            _walletSob.text = $"{gold:N0} {Loc("res.sovereigns", "SOB", "SOB")}";
            _walletMet.text = $"{metals} {Loc("res.metals", "Metais", "Metals")}";
            _walletMin.text = $"{minerals} {Loc("res.minerals", "Minerais", "Minerals")}";
            if (_walletOrg != null)
                _walletOrg.text = $"{organic} {Loc("res.organic", "Orgânico", "Organic")}";

            // Contagem unificada via fonte única em Core (zero alocações): núcleo (x/6) + defesas (y/54)
            var prog = BaseBuildingCatalog.ComputeColonyBuildProgress(_footprint);
            float pct = prog.TotalMax > 0 ? Mathf.Clamp01(prog.TotalBuilt / (float)prog.TotalMax) * 100f : 0f;
            bool allComplete = prog.TotalMax > 0 && prog.IsCoreComplete && prog.DefensesBuilt >= prog.DefensesMax;
            _progressLabel.text = allComplete
                ? LocFmt("base_build.progress_complete",
                    "BASE {0} COMPLETA ({1}/{2} | {3}/{4})",
                    "{0} COMPLETE ({1}/{2} | {3}/{4})",
                    ActiveColonyName.ToUpperInvariant(), prog.CoreBuilt, prog.CoreMax, prog.DefensesBuilt, prog.DefensesMax)
                : LocFmt("base_build.progress_fmt",
                    "NÚCLEO {0}/{1} | DEFESAS {2}/{3}",
                    "CORE {0}/{1} | DEF {2}/{3}",
                    prog.CoreBuilt, prog.CoreMax, prog.DefensesBuilt, prog.DefensesMax);
            _progressFill.style.width = Length.Percent(pct);
        }

        private void RefreshRotateButton()
        {
            if (_rotateBtn == null) return;
            bool hasSel = _selected != null && _toolMode != BaseBuildToolMode.Demolish;
            _rotateBtn.SetEnabled(hasSel);
            int deg = BasePlacementRules.NormalizeRotation(_rotation) * 90;
            string spaceKey = Loc("base_build.key_space", RotateKeyLabel, "SPC");
            string lbl = hasSel
                ? LocFmt("base_build.btn.rotate_deg", "GIRAR ({0}°) [{1}]", "ROTATE ({0}°) [{1}]", deg, spaceKey)
                : LocFmt("base_build.btn.rotate_default", "GIRAR 90° [{0}]", "ROTATE 90° [{0}]", spaceKey);
            CosmicUi.SetButtonIconAndText(_rotateBtn, IconRotatePath, lbl, 13f, 5f);
        }

        private void RefreshCards()
        {
            if (_session == null) return;
            int totalPages = Mathf.Max(1, Mathf.CeilToInt(_cards.Count / (float)CardsPerPage));
            _currentPage = Mathf.Clamp(_currentPage, 0, totalPages - 1);
            int pageStart = _currentPage * CardsPerPage;
            int pageEnd = pageStart + CardsPerPage;

            if (_pageLbl != null) _pageLbl.text = $"{_currentPage + 1}/{totalPages}";
            if (_prevPageBtn != null) _prevPageBtn.SetEnabled(totalPages > 1);
            if (_nextPageBtn != null) _nextPageBtn.SetEnabled(totalPages > 1);

            for (int i = 0; i < _cards.Count; i++)
            {
                var (def, card, hotkeyLbl, nameLbl, costLbl, stateLbl) = _cards[i];
                bool onPage = i >= pageStart && i < pageEnd;
                card.style.display = onPage ? DisplayStyle.Flex : DisplayStyle.None;
                if (!onPage) continue;

                string name = GetBuildingName(def);
                string role = GetBuildingRole(def);
                nameLbl.text = name;
                card.tooltip = $"{name} ({def.Width}x{def.Depth}) - {role}{FormatLinkedUpgradeSuffix(def.Id)}";
                hotkeyLbl.text = $"[{(i - pageStart) + 1}]";

                int maxCount = Math.Max(1, def.MaxCount);
                int currentCount = _footprint != null ? _footprint.CountOf(def.Id) : 0;
                bool hasAnyBuilt = currentCount > 0;
                bool atLimit = currentCount >= maxCount;
                bool afford = _session.CanAffordBaseBuilding(def);
                bool selected = _selected == def;

                card.RemoveFromClassList("tn-build-card--selected");
                card.RemoveFromClassList("tn-build-card--built");
                card.RemoveFromClassList("tn-build-card--built-demolish");
                card.RemoveFromClassList("tn-build-card--locked");

                stateLbl.RemoveFromClassList("tn-card-state--avail");
                stateLbl.RemoveFromClassList("tn-card-state--selected");
                stateLbl.RemoveFromClassList("tn-card-state--built");
                stateLbl.RemoveFromClassList("tn-card-state--lack");
                stateLbl.RemoveFromClassList("tn-card-state--move");
                stateLbl.RemoveFromClassList("tn-card-state--demolish");

                if (_toolMode == BaseBuildToolMode.Build)
                {
                    costLbl.text = $"{def.Cost.Sovereigns:N0} SOB\n{def.Cost.Metals}M | {def.Cost.Minerals}Min";
                    costLbl.EnableInClassList("tn-card-cost--lack", !atLimit && !afford);

                    if (atLimit)
                    {
                        card.AddToClassList("tn-build-card--built");
                        stateLbl.text = maxCount > 1
                            ? LocFmt("base_build.card.max_multi", "MÁX ({0}/{1})", "MAX ({0}/{1})", currentCount, maxCount)
                            : Loc("base_build.card.built", "CONSTRUÍDO", "BUILT");
                        stateLbl.AddToClassList("tn-card-state--built");
                        card.SetEnabled(false);
                    }
                    else if (selected)
                    {
                        card.AddToClassList("tn-build-card--selected");
                        stateLbl.text = maxCount > 1
                            ? LocFmt("base_build.card.placing_multi", "POSIC. ({0}/{1})", "PLACING ({0}/{1})", currentCount, maxCount)
                            : Loc("base_build.card.placing", "POSICIONANDO", "PLACING");
                        stateLbl.AddToClassList("tn-card-state--selected");
                        card.SetEnabled(true);
                    }
                    else if (afford)
                    {
                        stateLbl.text = maxCount > 1
                            ? LocFmt("base_build.card.avail_multi", "DISP. ({0}/{1})", "AVAIL ({0}/{1})", currentCount, maxCount)
                            : Loc("base_build.card.avail", "DISPONÍVEL", "AVAILABLE");
                        stateLbl.AddToClassList("tn-card-state--avail");
                        card.SetEnabled(true);
                    }
                    else
                    {
                        stateLbl.text = maxCount > 1
                            ? LocFmt("base_build.card.lack_multi", "FALTA ({0}/{1})", "LOW RES ({0}/{1})", currentCount, maxCount)
                            : Loc("base_build.card.lack", "SEM RECURSOS", "LOW RESOURCES");
                        stateLbl.AddToClassList("tn-card-state--lack");
                        card.SetEnabled(true);
                    }
                }
                else if (_toolMode == BaseBuildToolMode.Move)
                {
                    string spaceKey = Loc("base_build.key_space", RotateKeyLabel, "Space");
                    costLbl.text = hasAnyBuilt
                        ? LocFmt("base_build.card.move_hint", "Realocação grátis\n[{0}] girar 90°", "Free relocation\n[{0}] rotate 90°", spaceKey)
                        : Loc("base_build.card.not_built", "Não construído", "Not built");
                    costLbl.EnableInClassList("tn-card-cost--lack", false);

                    if (!hasAnyBuilt)
                    {
                        card.AddToClassList("tn-build-card--locked");
                        stateLbl.text = Loc("base_build.card.unavailable", "INDISPONÍVEL", "UNAVAILABLE");
                        stateLbl.AddToClassList("tn-card-state--lack");
                        card.SetEnabled(false);
                    }
                    else if (selected)
                    {
                        card.AddToClassList("tn-build-card--selected");
                        stateLbl.text = _selectedInstanceCount > 1
                            ? LocFmt("base_build.card.moving_idx", "MOV. #{0}/{1}", "MOVING #{0}/{1}", _selectedInstanceIndex + 1, _selectedInstanceCount)
                            : Loc("base_build.card.moving", "REALOCANDO", "MOVING");
                        stateLbl.AddToClassList("tn-card-state--selected");
                        card.SetEnabled(true);
                    }
                    else
                    {
                        card.AddToClassList("tn-build-card--built");
                        stateLbl.text = maxCount > 1
                            ? LocFmt("base_build.card.move_multi", "MOVER ({0}/{1})", "MOVE ({0}/{1})", currentCount, maxCount)
                            : Loc("base_build.card.click_move", "CLIQUE P/ MOVER", "CLICK TO MOVE");
                        stateLbl.AddToClassList("tn-card-state--move");
                        card.SetEnabled(true);
                    }
                }
                else
                {
                    var refund = BasePlacementRules.ComputeDemolishRefund(def);
                    costLbl.text = hasAnyBuilt
                        ? $"+{refund.Sovereigns:N0} SOB\n+{refund.Metals}M | +{refund.Minerals}Min"
                        : Loc("base_build.card.not_built", "Não construído", "Not built");
                    costLbl.EnableInClassList("tn-card-cost--lack", false);

                    if (!hasAnyBuilt)
                    {
                        card.AddToClassList("tn-build-card--locked");
                        stateLbl.text = Loc("base_build.card.unavailable", "INDISPONÍVEL", "UNAVAILABLE");
                        stateLbl.AddToClassList("tn-card-state--lack");
                        card.SetEnabled(false);
                    }
                    else
                    {
                        card.AddToClassList("tn-build-card--built-demolish");
                        stateLbl.text = maxCount > 1
                            ? LocFmt("base_build.card.demolish_multi", "DEMOLIR ({0}/{1})", "DEMOLISH ({0}/{1})", currentCount, maxCount)
                            : Loc("base_build.card.demolish", "DEMOLIR (50%)", "DEMOLISH (50%)");
                        stateLbl.AddToClassList("tn-card-state--demolish");
                        card.SetEnabled(true);
                    }
                }
            }
        }

        private void SetStatus(string text, bool ok)
        {
            if (_status == null) return;
            _status.text = text ?? string.Empty;
            _status.EnableInClassList("tn-build-status--err", !ok);
        }

        private void SetRoleDesc(string text)
        {
            if (_roleDesc == null) return;
            _roleDesc.text = text ?? string.Empty;
        }

        private static string Initials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            var parts = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string a = parts[0].Substring(0, 1);
            string b = parts.Length > 1 ? parts[parts.Length - 1].Substring(0, 1) : string.Empty;
            return (a + b).ToUpperInvariant();
        }
    }
}
