using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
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
    /// - Ghost exibe raio de revelação (RevealRadiusTiles) e vínculo ao módulo de upgrade (BaseUpgradeManager).
    /// - Zero emojis ou glifos-ícone Unicode quebrados (100% PNGs reais via CosmicUi) e PT/EN.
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

        private const string BaseBuildArtRoot = "Textures/UI/BaseBuild/";
        private const string BgBaseBuildPanelPath = BaseBuildArtRoot + "bg_base_build_panel";
        private const string FrameBaseBuildModalPath = BaseBuildArtRoot + "frame_base_build_modal";
        private const string PcIconsRoot = "Textures/UI/PlanetaryConquest/Icons/";
        private const string IconBuildPath = PcIconsRoot + "icon_pc_build";
        private const string IconUpgradePath = PcIconsRoot + "icon_pc_upgrade";
        private const string IconClosePath = PcIconsRoot + "icon_pc_close";
        private const string IconCheckPath = PcIconsRoot + "icon_pc_check";
        private const string IconStarPath = PcIconsRoot + "icon_pc_star";
        private const string IconWarningPath = PcIconsRoot + "icon_pc_warning";
        private const int CardsPerPage = 6;

        private static bool IsEnglish => GameSettingsManager.CurrentLanguage == GameLanguage.EN;

        private static readonly Key[] PaletteHotkeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6
        };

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
        private VisualElement _palette;
        private VisualElement _confirmOverlay;
        private Label _confirmTitle;
        private Label _confirmBody;
        private string _pendingDemolishId;
        private bool _hasPendingDemolishOrigin;
        private int _pendingDemolishOriginX;
        private int _pendingDemolishOriginZ;
        private Label _kickerLbl;
        private Label _titleLbl;
        private Button _prevPageBtn;
        private Button _nextPageBtn;
        private Label _pageLbl;
        private Button _tabBuildBtn;
        private Button _tabMoveBtn;
        private Button _tabDemolishBtn;
        private Button _rotateBtn;
        private Button _closeBtn;
        private Button _confirmCancelBtn;
        private Button _confirmYesBtn;
        private Label _progressLabel;
        private VisualElement _progressFill;
        private Label _walletSob;
        private Label _walletMet;
        private Label _walletMin;
        private Label _status;
        private Label _roleDesc;
        private Label _hint;

        private readonly List<(BaseBuildingDefinition def, Button card, Label hotkeyLbl, Label nameLbl, Label costLbl, Label stateLbl)> _cards =
            new List<(BaseBuildingDefinition, Button, Label, Label, Label, Label)>();
        private int _currentPage;

        private Transform _ghostRoot;
        private GameObject _ghostModel;
        private float _ghostModelYOffset;
        private readonly List<GameObject> _ghostTiles = new List<GameObject>();
        private LineRenderer _revealRing;
        private Material _revealRingMat;
        private GameObject _revealOverlay;
        private Mesh _revealMesh;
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
        private int _rotation;
        private BaseFootprintGrid _footprint;
        private BasePlacementEvaluation _lastEval;
        private bool _pointerOverUi;
        private bool _hasLastCursorTile;
        private int _lastCursorX;
        private int _lastCursorZ;

        public bool IsOpen { get; private set; }
        public BaseBuildToolMode ActiveToolMode => _toolMode;
        public BaseBuildingDefinition Selected => _selected;
        public int RotationQuarterTurns => _rotation;
        public BasePlacementEvaluation LastEvaluation => _lastEval;

        private string ActiveColonyName =>
            !string.IsNullOrWhiteSpace(_session?.ActivePlanet?.Name)
                ? _session.ActivePlanet.Name
                : (!string.IsNullOrWhiteSpace(_session?.CurrentSaveLocationLabel) ? _session.CurrentSaveLocationLabel : "Colônia");

        public void Initialize(GameSession session, PlanetSurfaceRenderer surface, Action<string, bool> toast, Action onPlaced)
        {
            _session = session;
            _surface = surface;
            _toast = toast;
            _onPlaced = onPlaced;
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            EnsureBuilt();
            IsOpen = true;
            _pointerOverUi = false;
            _hasLastCursorTile = false;
            _toolMode = BaseBuildToolMode.Build;
            _pendingDemolishId = null;
            _hasPendingDemolishOrigin = false;
            _pendingDemolishOriginX = 0;
            _pendingDemolishOriginZ = 0;
            if (_confirmOverlay != null) _confirmOverlay.style.display = DisplayStyle.None;
            _root.style.display = DisplayStyle.Flex;
            RefreshHeaderTitles();
            RefreshLocalizedStaticLabels();
            RefreshFootprint();
            RefreshModeTabs();
            RefreshWalletAndProgress();
            RefreshCards();
            RefreshRotateButton();
            bool en = IsEnglish;
            SetStatus(en ? "Pick a structure [1-6] in the palette to project it on the colony." : "Escolha uma estrutura [1-6] no palete para projetar na colônia.", true);
            SetRoleDesc(en ? "Use the tabs above to Build, Move for free, or Demolish (50% refund)." : "Use as abas acima para Construir, Mover gratuitamente ou Demolir (reembolso de 50%).");
            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiOpenModal, 0.72f);
        }

        public void Close()
        {
            bool wasOpen = IsOpen;
            IsOpen = false;
            _pointerOverUi = false;
            _hasLastCursorTile = false;
            _pendingDemolishId = null;
            _hasPendingDemolishOrigin = false;
            _pendingDemolishOriginX = 0;
            _pendingDemolishOriginZ = 0;
            if (_confirmOverlay != null) _confirmOverlay.style.display = DisplayStyle.None;
            CancelSelection(playSfx: false);
            if (_root != null) _root.style.display = DisplayStyle.None;
            if (_revealOverlay != null) _revealOverlay.SetActive(false);
            if (wasOpen) GameAudioManager.PlaySfxGlobal(GameSfxKind.UiCloseModal, 0.65f);
        }

        public void SetToolMode(BaseBuildToolMode mode)
        {
            if (_toolMode == mode && _selected == null) return;
            _toolMode = mode;
            _pendingDemolishId = null;
            _hasPendingDemolishOrigin = false;
            _pendingDemolishOriginX = 0;
            _pendingDemolishOriginZ = 0;
            if (_confirmOverlay != null) _confirmOverlay.style.display = DisplayStyle.None;
            CancelSelection(playSfx: false);
            RefreshModeTabs();
            RefreshCards();
            RefreshRotateButton();
            bool en = IsEnglish;
            switch (_toolMode)
            {
                case BaseBuildToolMode.Build:
                    SetStatus(en ? "BUILD mode: choose an available structure to place." : "Modo CONSTRUIR: selecione uma estrutura disponível para posicionar.", true);
                    SetRoleDesc(en ? $"New structures expand the revealed area of {ActiveColonyName}." : $"Prédios novos ampliam a área revelada da colônia em {ActiveColonyName}.");
                    break;
                case BaseBuildToolMode.Move:
                    SetStatus(en ? "MOVE mode: click a built structure to relocate for free." : "Modo MOVER: clique em um prédio construído para realocar grátis.", true);
                    SetRoleDesc(en ? "Rotate with [Space] and relocate as often as needed." : "Você pode girar com [Espaço] e realocar quantas vezes quiser sem custo extra.");
                    break;
                case BaseBuildToolMode.Demolish:
                    SetStatus(en ? "DEMOLISH mode: click a built structure to confirm 50% refund." : "Modo DEMOLIR: clique em um prédio construído para confirmar reembolso de 50%.", false);
                    SetRoleDesc(en ? "The Headquarters is the colony core and stays protected." : "O Quartel General é o núcleo da colônia e permanece sempre protegido.");
                    break;
            }
            GameAudioManager.PlaySfxResourceGlobal(RotateSfxResource, 0.62f);
        }

        public void Select(string buildingId) => SelectInternal(buildingId, hasOrigin: false, 0, 0);

        public void Select(string buildingId, int originX, int originZ) => SelectInternal(buildingId, hasOrigin: true, originX, originZ);

        private void SelectInternal(string buildingId, bool hasOrigin, int originX, int originZ)
        {
            if (!BaseBuildingCatalog.TryGet(buildingId, out var def) || def.IsHeadquarters) return;
            int maxCount = Math.Max(1, def.MaxCount);
            int currentCount = _footprint != null ? _footprint.CountOf(def.Id) : 0;
            bool hasAnyBuilt = currentCount > 0;
            bool atLimit = currentCount >= maxCount;
            bool en = IsEnglish;
            string name = en && !string.IsNullOrEmpty(def.NameEn) ? def.NameEn : def.NamePt;
            string role = en && !string.IsNullOrEmpty(def.RoleEn) ? def.RoleEn : def.RolePt;
            string modSuffix = FormatLinkedUpgradeSuffix(def.Id, en);

            if (_toolMode == BaseBuildToolMode.Demolish)
            {
                if (!hasAnyBuilt)
                {
                    SetStatus(en ? $"{name} is not built yet." : $"{name} ainda não foi construído para demolir.", false);
                    GameAudioManager.PlaySfxResourceGlobal(ErrorSfxResource, 0.72f);
                    return;
                }
                ShowDemolishConfirmation(def, hasOrigin, originX, originZ);
                return;
            }

            if (_toolMode == BaseBuildToolMode.Move)
            {
                if (!hasAnyBuilt)
                {
                    SetStatus(en ? $"{name} is not placed yet. Switch to BUILD." : $"{name} ainda não está na base. Mude para CONSTRUIR para erguê-lo.", false);
                    GameAudioManager.PlaySfxResourceGlobal(ErrorSfxResource, 0.72f);
                    return;
                }
                _selected = def;
                _hasSelectedSourceOrigin = hasOrigin;
                _selectedSourceOriginX = originX;
                _selectedSourceOriginZ = originZ;
                _rotation = GetExistingRotation(def.Id, hasOrigin, originX, originZ);
                RebuildGhostModel();
                if (_ghostModel != null)
                    _ghostModel.transform.localRotation = Quaternion.Euler(0f, 90f * _rotation, 0f) * _ghostModelBaseRotation;
                RefreshCards();
                RefreshRotateButton();
                SetStatus(en ? $"Moving {name} ({def.Width}x{def.Depth}) - click a green tile." : $"Realocando {name} ({def.Width}x{def.Depth}) - clique em uma área verde para mover.", true);
                SetRoleDesc($"{role}{modSuffix}");
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.78f);
                return;
            }

            if (atLimit)
            {
                SetStatus(maxCount > 1
                    ? (en ? $"{name} limit reached ({currentCount}/{maxCount}). Use MOVE or DEMOLISH." : $"Limite de {name} atingido ({currentCount}/{maxCount}). Use MOVER ou DEMOLIR.")
                    : (en ? $"{name} is already built. Use MOVE to relocate it." : $"{name} já está construído. Use a aba MOVER para reposicioná-lo."), true);
                return;
            }

            _selected = def;
            _hasSelectedSourceOrigin = false;
            _selectedSourceOriginX = 0;
            _selectedSourceOriginZ = 0;
            _rotation = 0;
            RebuildGhostModel();
            RefreshCards();
            RefreshRotateButton();
            string countTag = maxCount > 1 ? $" [{currentCount}/{maxCount}]" : string.Empty;
            SetStatus(en ? $"{name}{countTag} ({def.Width}x{def.Depth}) selected - place inside revealed area." : $"{name}{countTag} ({def.Width}x{def.Depth}) selecionado - posicione na área revelada.", true);
            SetRoleDesc($"{role}{modSuffix}  |  {(en ? "Reveal" : "Revelação")}: {def.RevealRadiusTiles}t  |  {(en ? "Cost" : "Custo")}: {BaseBuildingCatalog.FormatCost(def.Cost)}");
            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.78f);
        }

        public void CancelSelection() => CancelSelection(playSfx: true);

        private void CancelSelection(bool playSfx)
        {
            bool hadSelection = _selected != null;
            _selected = null;
            _hasSelectedSourceOrigin = false;
            _selectedSourceOriginX = 0;
            _selectedSourceOriginZ = 0;
            _lastEval = null;
            if (_ghostModel != null) SafeDestroy(_ghostModel);
            _ghostModel = null;
            _ghostModelYOffset = 0f;
            if (_revealRing != null) _revealRing.gameObject.SetActive(false);
            SetGhostTileCount(0);
            RefreshCards();
            RefreshRotateButton();
            if (playSfx && hadSelection) GameAudioManager.PlaySfxGlobal(GameSfxKind.UiCloseModal, 0.55f);
        }

        public void Rotate()
        {
            if (_selected == null) return;
            _rotation = BasePlacementRules.NormalizeRotation(_rotation + 1);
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

        /// <summary>Avalia o fantasma com o cursor neste tile (usado pelo Update e pelos testes).</summary>
        public BasePlacementEvaluation UpdateGhostAtTile(int cursorX, int cursorZ)
        {
            _hasLastCursorTile = true;
            _lastCursorX = cursorX;
            _lastCursorZ = cursorZ;
            if (_selected == null || _session == null) return null;
            BasePlacementRules.RotatedSize(_selected, _rotation, out int w, out int d);
            var origin = BasePlacementRules.OriginFromCursor(cursorX, cursorZ, w, d);
            _lastEval = _toolMode == BaseBuildToolMode.Move
                ? (_hasSelectedSourceOrigin
                    ? _session.EvaluateBaseBuildingMove(_selected.Id, origin.X, origin.Z, _rotation, _footprint, _selectedSourceOriginX, _selectedSourceOriginZ)
                    : _session.EvaluateBaseBuildingMove(_selected.Id, origin.X, origin.Z, _rotation, _footprint))
                : _session.EvaluateBaseBuildingPlacement(_selected.Id, origin.X, origin.Z, _rotation, _footprint);
            DrawGhost(_lastEval);
            SetStatus(_lastEval.Message, _lastEval.IsValid);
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
            RefreshFootprint();
            RefreshWalletAndProgress();
            RefreshCards();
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
            RefreshFootprint();
            RefreshWalletAndProgress();
            RefreshCards();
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

            var kb = Keyboard.current;
            if (kb != null && !PlanetDiscover.Presentation.Input.GameInputBindings.IsTextInputFocused())
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (!string.IsNullOrEmpty(_pendingDemolishId)) { HideDemolishConfirmation(); return; }
                    if (_selected != null) CancelSelection();
                    else Close();
                    return;
                }
                if (!string.IsNullOrEmpty(_pendingDemolishId)) return;

                if (!PlanetDiscover.Presentation.Input.UIInputBlocker.AreGameplayKeysBlocked
                    && !PlanetDiscover.Presentation.Input.GameInputBindings.IsListening)
                {
                    if (kb[RotateKey].wasPressedThisFrame) Rotate();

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
            if (mouse.middleButton.wasPressedThisFrame) Rotate();
            if (mouse.rightButton.wasPressedThisFrame)
            {
                if (_selected != null) CancelSelection();
                else Close();
                return;
            }

            if (_pointerOverUi) return;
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
                        SetStatus(IsEnglish
                            ? "The Headquarters is the colony core and cannot be moved or demolished."
                            : "O Quartel General é o núcleo fixo da colônia e não pode ser movido ou demolido.", false);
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
            if (_ghostRoot != null) SafeDestroy(_ghostRoot.gameObject);
            _ghostRoot = null;
            _ghostModel = null;
            _revealRing = null;
            SafeDestroy(_revealRingMat);
            _revealRingMat = null;
            _ghostTiles.Clear();
            _revealOverlay = null;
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

                // Anel holografico exibindo RevealRadiusTiles ao vivo
                EnsureRevealRing();
                if (_revealRing != null && _selected != null)
                {
                    int radTiles = Mathf.Max(1, _selected.RevealRadiusTiles);
                    float r = radTiles * s;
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

        /// <summary>Overlay verde-água dos tiles construíveis e revelados (a "névoa" da base que o QG e os prédios abrem).</summary>
        private void RebuildRevealOverlay()
        {
            EnsureGhostRoot();
            if (_revealOverlay == null)
            {
                _revealOverlay = new GameObject("BuildRevealOverlay");
                _revealOverlay.transform.SetParent(_ghostRoot, false);
                _revealOverlay.AddComponent<MeshFilter>();
                var mr = _revealOverlay.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _revealMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float s = PlanetSurfaceRenderer.TileScale, h = s * 0.46f;
            var z0 = _footprint.Zone;
            for (int z = z0.MinZ; z <= z0.MaxZ; z++)
            {
                for (int x = z0.MinX; x <= z0.MaxX; x++)
                {
                    if (!_footprint.IsGroundBuildable(x, z) || _footprint.IsOccupied(x, z)) continue;
                    if (!BasePlacementRules.IsRevealed(_footprint, x, z)) continue;
                    int b = verts.Count;
                    float cx = x * s, cz = z * s;
                    float y = GetSurfaceY(x, z) + 0.014f;
                    verts.Add(new Vector3(cx - h, y, cz - h));
                    verts.Add(new Vector3(cx - h, y, cz + h));
                    verts.Add(new Vector3(cx + h, y, cz + h));
                    verts.Add(new Vector3(cx + h, y, cz - h));
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                }
            }
            if (_revealMesh == null)
            {
                _revealMesh = new Mesh { name = "BuildRevealOverlayMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            }
            else
            {
                _revealMesh.Clear();
            }
            _revealMesh.SetVertices(verts);
            _revealMesh.SetTriangles(tris, 0);
            _revealMesh.RecalculateNormals();
            _revealMesh.RecalculateBounds();
            _revealOverlay.GetComponent<MeshFilter>().sharedMesh = _revealMesh;
            _revealOverlay.SetActive(IsOpen);
        }

        private void RefreshFootprint()
        {
            _footprint = _session != null ? _session.GetActiveBaseFootprint() : new BaseFootprintGrid(BaseBuildZone.Default);
            RebuildRevealOverlay();
        }

        private void EnsureGhostRoot()
        {
            if (_ghostRoot != null) return;
            _ghostRoot = new GameObject("BaseBuildGhostRoot").transform;
            _validMat = MakeTransparent(new Color(0.18f, 0.94f, 0.78f, 0.46f));
            _invalidMat = MakeTransparent(new Color(1f, 0.22f, 0.22f, 0.50f));
            _ghostModelMat = MakeTransparent(new Color(0.24f, 0.96f, 0.74f, 0.44f));
            _revealMat = MakeTransparent(new Color(0.16f, 0.90f, 0.84f, 0.14f));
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
            bool en = IsEnglish;
            _host = new GameObject("BaseBuildModeUI");
            _host.transform.SetParent(transform, false);
            _document = _host.AddComponent<UIDocument>();
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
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

            _panel = new VisualElement { name = "base_build_panel" };
            _panel.AddToClassList("tn-build-panel");
            _panel.RegisterCallback<PointerEnterEvent>(_ => _pointerOverUi = true);
            _panel.RegisterCallback<PointerLeaveEvent>(_ => _pointerOverUi = false);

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

            // Header: Título Multi-Colônia + Abas de Modo + Girar + Fechar (100% PNG icons!)
            var header = new VisualElement();
            header.AddToClassList("tn-build-header");

            var titleBlock = new VisualElement();
            titleBlock.AddToClassList("tn-build-title-block");
            _kickerLbl = new Label(en ? "COLONIAL ARCHITECTURE | ANU" : "ARQUITETURA COLONIAL | ANU");
            _kickerLbl.AddToClassList("tn-build-kicker");
            _titleLbl = new Label($"BASE {ActiveColonyName.ToUpperInvariant()}");
            _titleLbl.AddToClassList("tn-build-title");
            titleBlock.Add(_kickerLbl);
            titleBlock.Add(_titleLbl);
            header.Add(titleBlock);

            var modeTabs = new VisualElement { name = "base_build_mode_tabs" };
            modeTabs.AddToClassList("tn-build-mode-tabs");
            _tabBuildBtn = CreateModeTab(IconBuildPath, en ? "BUILD" : "CONSTRUIR", () => SetToolMode(BaseBuildToolMode.Build), "base_build_tab_build");
            _tabMoveBtn = CreateModeTab(IconUpgradePath, en ? "MOVE (FREE)" : "MOVER (GRÁTIS)", () => SetToolMode(BaseBuildToolMode.Move), "base_build_tab_move");
            _tabDemolishBtn = CreateModeTab(IconClosePath, en ? "DEMOLISH (50%)" : "DEMOLIR (50%)", () => SetToolMode(BaseBuildToolMode.Demolish), "base_build_tab_demolish");
            modeTabs.Add(_tabBuildBtn);
            modeTabs.Add(_tabMoveBtn);
            modeTabs.Add(_tabDemolishBtn);
            header.Add(modeTabs);

            var headerActions = new VisualElement();
            headerActions.AddToClassList("tn-build-header-actions");

            _rotateBtn = new Button(Rotate) { name = "base_build_rotate_btn" };
            _rotateBtn.AddToClassList("tn-btn");
            _rotateBtn.AddToClassList("tn-btn--aqua");
            CosmicUi.SetButtonIconAndText(_rotateBtn, IconStarPath, en ? "ROTATE 90 [SPC]" : $"GIRAR 90 [{RotateKeyLabel}]", 13f, 5f);
            headerActions.Add(_rotateBtn);

            _closeBtn = new Button(Close) { name = "base_build_close_btn" };
            _closeBtn.AddToClassList("tn-btn");
            _closeBtn.AddToClassList("tn-btn--danger");
            CosmicUi.SetButtonIconAndText(_closeBtn, IconClosePath, en ? "CLOSE [ESC]" : "FECHAR [ESC]", 13f, 5f);
            headerActions.Add(_closeBtn);

            header.Add(headerActions);
            _panel.Add(header);

            // Faixa de Progresso + Paginação + Estoque ao Vivo
            var walletBar = new VisualElement { name = "base_build_wallet_bar" };
            walletBar.AddToClassList("tn-build-wallet-bar");

            var progWrap = new VisualElement();
            progWrap.AddToClassList("tn-progress-wrap");
            _progressLabel = new Label("0/13");
            _progressLabel.AddToClassList("tn-progress-label");
            progWrap.Add(_progressLabel);
            var progTrack = new VisualElement();
            progTrack.AddToClassList("tn-progress-track");
            _progressFill = new VisualElement();
            _progressFill.AddToClassList("tn-progress-fill");
            progTrack.Add(_progressFill);
            progWrap.Add(progTrack);
            walletBar.Add(progWrap);

            // Controles de paginação (< 1/3 >) para as 13 estruturas de ExpandedPalette
            var pageWrap = new VisualElement();
            pageWrap.style.flexDirection = FlexDirection.Row;
            pageWrap.style.alignItems = Align.Center;
            pageWrap.style.marginRight = 10;
            _prevPageBtn = new Button(() => ChangePalettePage(-1)) { name = "base_build_prev_page", text = "<" };
            _prevPageBtn.AddToClassList("tn-btn");
            _prevPageBtn.AddToClassList("tn-btn--neutral");
            _prevPageBtn.style.height = 24; _prevPageBtn.style.paddingLeft = 8; _prevPageBtn.style.paddingRight = 8;
            _pageLbl = new Label("1/1");
            _pageLbl.AddToClassList("tn-progress-label");
            _pageLbl.style.marginLeft = 6; _pageLbl.style.marginRight = 6;
            _nextPageBtn = new Button(() => ChangePalettePage(1)) { name = "base_build_next_page", text = ">" };
            _nextPageBtn.AddToClassList("tn-btn");
            _nextPageBtn.AddToClassList("tn-btn--neutral");
            _nextPageBtn.style.height = 24; _nextPageBtn.style.paddingLeft = 8; _nextPageBtn.style.paddingRight = 8;
            pageWrap.Add(_prevPageBtn);
            pageWrap.Add(_pageLbl);
            pageWrap.Add(_nextPageBtn);
            walletBar.Add(pageWrap);

            var resStrip = new VisualElement();
            resStrip.AddToClassList("tn-resource-strip");
            _walletSob = CreateWalletChip("0 SOB", "tn-res-chip--sob");
            _walletMet = CreateWalletChip("0M", "tn-res-chip--met");
            _walletMin = CreateWalletChip("0Min", "tn-res-chip--min");
            resStrip.Add(_walletSob);
            resStrip.Add(_walletMet);
            resStrip.Add(_walletMin);
            walletBar.Add(resStrip);
            _panel.Add(walletBar);

            // Palete paginado de Cards (ExpandedPalette = 13 estruturas)
            _palette = new VisualElement { name = "base_build_palette" };
            _palette.AddToClassList("tn-build-palette");
            _panel.Add(_palette);

            var paletteDefs = BaseBuildingCatalog.ExpandedPalette();
            for (int i = 0; i < paletteDefs.Count; i++)
                _palette.Add(BuildCard(paletteDefs[i], (i % CardsPerPage) + 1));

            // Rodapé de Status + Descrição da Estrutura + Atalhos
            var detailStrip = new VisualElement();
            detailStrip.AddToClassList("tn-build-detail-strip");

            _status = new Label();
            _status.AddToClassList("tn-build-status");
            detailStrip.Add(_status);

            _roleDesc = new Label();
            _roleDesc.AddToClassList("tn-build-role-desc");
            detailStrip.Add(_roleDesc);

            _hint = new Label();
            _hint.AddToClassList("tn-build-hint");
            detailStrip.Add(_hint);
            _panel.Add(detailStrip);

            // Modal interno de confirmação de Demolição (UI Toolkit)
            _confirmOverlay = new VisualElement { name = "base_build_demolish_confirm" };
            _confirmOverlay.style.position = Position.Absolute;
            _confirmOverlay.style.left = 0; _confirmOverlay.style.top = 0;
            _confirmOverlay.style.right = 0; _confirmOverlay.style.bottom = 0;
            _confirmOverlay.style.backgroundColor = new Color(0.02f, 0.01f, 0.03f, 0.78f);
            _confirmOverlay.style.alignItems = Align.Center;
            _confirmOverlay.style.justifyContent = Justify.Center;
            _confirmOverlay.style.display = DisplayStyle.None;
            _confirmOverlay.RegisterCallback<PointerEnterEvent>(_ => _pointerOverUi = true);
            _confirmOverlay.RegisterCallback<PointerLeaveEvent>(_ => _pointerOverUi = false);

            var cCard = new VisualElement();
            cCard.AddToClassList("tn-build-panel");
            cCard.AddToClassList("tn-build-panel--demolish");
            cCard.style.minWidth = 460;
            cCard.style.maxWidth = 540;
            cCard.style.alignItems = Align.Center;

            var cHead = new VisualElement();
            cHead.style.flexDirection = FlexDirection.Row;
            cHead.style.alignItems = Align.Center;
            cHead.style.marginBottom = 8;
            var warnIcon = CosmicUi.CreateInlineImageIcon(IconWarningPath, 20f, "demolish_warn_icon");
            if (warnIcon != null) { warnIcon.style.marginRight = 8; cHead.Add(warnIcon); }
            _confirmTitle = new Label();
            _confirmTitle.AddToClassList("tn-build-title");
            cHead.Add(_confirmTitle);
            cCard.Add(cHead);

            _confirmBody = new Label();
            _confirmBody.AddToClassList("tn-build-role-desc");
            _confirmBody.style.marginBottom = 14;
            cCard.Add(_confirmBody);

            var cBtns = new VisualElement();
            cBtns.style.flexDirection = FlexDirection.Row;
            cBtns.style.justifyContent = Justify.Center;
            _confirmCancelBtn = new Button(HideDemolishConfirmation) { name = "demolish_cancel_btn" };
            _confirmCancelBtn.AddToClassList("tn-btn");
            _confirmCancelBtn.AddToClassList("tn-btn--neutral");
            _confirmYesBtn = new Button(ConfirmPendingDemolish) { name = "demolish_confirm_btn" };
            _confirmYesBtn.AddToClassList("tn-btn");
            _confirmYesBtn.AddToClassList("tn-btn--danger");
            cBtns.Add(_confirmCancelBtn);
            cBtns.Add(_confirmYesBtn);
            cCard.Add(cBtns);
            _confirmOverlay.Add(cCard);
            _root.Add(_confirmOverlay);

            RefreshLocalizedStaticLabels();
        }

        private void RefreshHeaderTitles()
        {
            bool en = IsEnglish;
            if (_kickerLbl != null)
                _kickerLbl.text = en ? "COLONIAL ARCHITECTURE | ANU" : "ARQUITETURA COLONIAL | ANU";
            if (_titleLbl != null)
                _titleLbl.text = en
                    ? $"BUILD MODE | {ActiveColonyName.ToUpperInvariant()}"
                    : $"MODO CONSTRUÇÃO | BASE {ActiveColonyName.ToUpperInvariant()}";
        }

        private void RefreshLocalizedStaticLabels()
        {
            bool en = IsEnglish;
            if (_tabBuildBtn != null)
                CosmicUi.SetButtonIconAndText(_tabBuildBtn, IconBuildPath, en ? "BUILD" : "CONSTRUIR", 13f, 5f);
            if (_tabMoveBtn != null)
                CosmicUi.SetButtonIconAndText(_tabMoveBtn, IconUpgradePath, en ? "MOVE (FREE)" : "MOVER (GRÁTIS)", 13f, 5f);
            if (_tabDemolishBtn != null)
                CosmicUi.SetButtonIconAndText(_tabDemolishBtn, IconClosePath, en ? "DEMOLISH (50%)" : "DEMOLIR (50%)", 13f, 5f);
            if (_closeBtn != null)
                CosmicUi.SetButtonIconAndText(_closeBtn, IconClosePath, en ? "CLOSE [ESC]" : "FECHAR [ESC]", 13f, 5f);
            if (_hint != null)
                _hint.text = en
                    ? "[1-6] Select  |  LMB: confirm  |  [Space]/MMB: rotate 90 deg  |  RMB/[Esc]: cancel"
                    : $"[1-6] Selecionar  |  Clique esq.: confirmar  |  [{RotateKeyLabel}]/meio: girar 90 graus  |  Dir./[Esc]: cancelar";
            if (_confirmTitle != null && string.IsNullOrEmpty(_pendingDemolishId))
                _confirmTitle.text = en ? "CONFIRM DEMOLITION" : "CONFIRMAR DEMOLIÇÃO";
            if (_confirmCancelBtn != null)
                CosmicUi.SetButtonIconAndText(_confirmCancelBtn, IconClosePath, en ? "CANCEL" : "CANCELAR", 13f, 5f);
            if (_confirmYesBtn != null)
                CosmicUi.SetButtonIconAndText(_confirmYesBtn, IconCheckPath, en ? "DEMOLISH (50%)" : "DEMOLIR (50%)", 13f, 5f);
        }

        private void ShowDemolishConfirmation(BaseBuildingDefinition def, bool hasOrigin = false, int originX = 0, int originZ = 0)
        {
            if (_confirmOverlay == null || def == null)
            {
                if (def != null)
                    DemolishBuildingInternal(def.Id, hasOrigin, originX, originZ);
                return;
            }
            bool en = IsEnglish;
            string name = en && !string.IsNullOrEmpty(def.NameEn) ? def.NameEn : def.NamePt;
            var refund = BasePlacementRules.ComputeDemolishRefund(def);
            _pendingDemolishId = def.Id;
            _hasPendingDemolishOrigin = hasOrigin;
            _pendingDemolishOriginX = originX;
            _pendingDemolishOriginZ = originZ;
            _confirmTitle.text = en ? $"DEMOLISH {name.ToUpperInvariant()}?" : $"DEMOLIR {name.ToUpperInvariant()}?";
            _confirmBody.text = en
                ? $"You will receive a 50% refund:\n+{refund.Sovereigns:N0} SOB | +{refund.Metals}M | +{refund.Minerals}Min"
                : $"Você receberá reembolso de 50% dos recursos:\n+{refund.Sovereigns:N0} SOB | +{refund.Metals}M | +{refund.Minerals}Min";
            _confirmOverlay.style.display = DisplayStyle.Flex;
        }

        private void HideDemolishConfirmation()
        {
            _pendingDemolishId = null;
            _hasPendingDemolishOrigin = false;
            _pendingDemolishOriginX = 0;
            _pendingDemolishOriginZ = 0;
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

        private static Label CreateWalletChip(string text, string variantClass)
        {
            var lbl = new Label(text);
            lbl.AddToClassList("tn-res-chip");
            lbl.AddToClassList(variantClass);
            return lbl;
        }

        private VisualElement BuildCard(BaseBuildingDefinition def, int hotkeyNum)
        {
            bool en = IsEnglish;
            string name = en && !string.IsNullOrEmpty(def.NameEn) ? def.NameEn : def.NamePt;
            string role = en && !string.IsNullOrEmpty(def.RoleEn) ? def.RoleEn : def.RolePt;

            var card = new Button(() => Select(def.Id)) { name = "card_" + def.Id, text = string.Empty };
            card.AddToClassList("tn-build-card");
            card.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (!card.enabledSelf) return;
                bool curEn = IsEnglish;
                string curName = curEn && !string.IsNullOrEmpty(def.NameEn) ? def.NameEn : def.NamePt;
                string curRole = curEn && !string.IsNullOrEmpty(def.RoleEn) ? def.RoleEn : def.RolePt;
                SetRoleDesc($"{curName} ({def.Width}x{def.Depth}) - {curRole}{FormatLinkedUpgradeSuffix(def.Id, curEn)}");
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

            card.tooltip = $"{name} ({def.Width}x{def.Depth}) - {role}{FormatLinkedUpgradeSuffix(def.Id, en)}";
            _cards.Add((def, card, hotkeyBadge, nameLbl, costLbl, stateLbl));
            return card;
        }

        private string FormatLinkedUpgradeSuffix(string buildingId, bool en)
        {
            var mod = BaseUpgradeManager.GetUpgradeModuleForBuilding(buildingId);
            if (!mod.HasValue || _session?.Upgrades == null) return "";
            int lv = _session.Upgrades.GetLevel(mod.Value);
            return en ? $"  |  Module: {mod.Value} Lv.{lv}" : $"  |  Módulo: {mod.Value} Nv.{lv}";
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
            bool en = IsEnglish;
            int gold = _session.Inventory != null ? _session.Inventory.Gold : 0;
            int metals = _session.ResourceMine != null ? _session.ResourceMine.Metals : 0;
            int minerals = _session.ResourceMine != null ? _session.ResourceMine.Minerals : 0;

            _walletSob.text = $"{gold:N0} SOB";
            _walletMet.text = en ? $"{metals} Metals" : $"{metals} Metais";
            _walletMin.text = en ? $"{minerals} Minerals" : $"{minerals} Minerais";

            int builtCount = 0;
            int total = 0;
            for (int i = 0; i < _cards.Count; i++)
            {
                int cap = Math.Max(1, _cards[i].def.MaxCount);
                total += cap;
                if (_footprint != null)
                    builtCount += Math.Min(cap, _footprint.CountOf(_cards[i].def.Id));
            }
            float pct = total > 0 ? Mathf.Clamp01(builtCount / (float)total) * 100f : 0f;
            _progressLabel.text = total > 0 && builtCount >= total
                ? (en ? $"{ActiveColonyName.ToUpperInvariant()} COMPLETE ({builtCount}/{total})" : $"BASE {ActiveColonyName.ToUpperInvariant()} COMPLETA ({builtCount}/{total})")
                : (en ? $"STRUCTURES: {builtCount}/{total}" : $"ESTRUTURAS: {builtCount}/{total}");
            _progressFill.style.width = Length.Percent(pct);
        }

        private void RefreshRotateButton()
        {
            if (_rotateBtn == null) return;
            bool en = IsEnglish;
            bool hasSel = _selected != null && _toolMode != BaseBuildToolMode.Demolish;
            _rotateBtn.SetEnabled(hasSel);
            int deg = BasePlacementRules.NormalizeRotation(_rotation) * 90;
            string lbl = hasSel
                ? (en ? $"ROTATE ({deg} deg) [SPC]" : $"GIRAR ({deg}°) [{RotateKeyLabel}]")
                : (en ? "ROTATE 90 [SPC]" : $"GIRAR 90 [{RotateKeyLabel}]");
            CosmicUi.SetButtonIconAndText(_rotateBtn, IconStarPath, lbl, 13f, 5f);
        }

        private void RefreshCards()
        {
            if (_session == null) return;
            bool en = IsEnglish;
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

                string name = en && !string.IsNullOrEmpty(def.NameEn) ? def.NameEn : def.NamePt;
                string role = en && !string.IsNullOrEmpty(def.RoleEn) ? def.RoleEn : def.RolePt;
                nameLbl.text = name;
                card.tooltip = $"{name} ({def.Width}x{def.Depth}) - {role}{FormatLinkedUpgradeSuffix(def.Id, en)}";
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
                            ? (en ? $"MAX ({currentCount}/{maxCount})" : $"MÁX ({currentCount}/{maxCount})")
                            : (en ? "BUILT" : "CONSTRUÍDO");
                        stateLbl.AddToClassList("tn-card-state--built");
                        card.SetEnabled(false);
                    }
                    else if (selected)
                    {
                        card.AddToClassList("tn-build-card--selected");
                        stateLbl.text = maxCount > 1
                            ? (en ? $"PLACING ({currentCount}/{maxCount})" : $"POSIC. ({currentCount}/{maxCount})")
                            : (en ? "PLACING" : "POSICIONANDO");
                        stateLbl.AddToClassList("tn-card-state--selected");
                        card.SetEnabled(true);
                    }
                    else if (afford)
                    {
                        stateLbl.text = maxCount > 1
                            ? (en ? $"AVAIL ({currentCount}/{maxCount})" : $"DISP. ({currentCount}/{maxCount})")
                            : (en ? "AVAILABLE" : "DISPONÍVEL");
                        stateLbl.AddToClassList("tn-card-state--avail");
                        card.SetEnabled(true);
                    }
                    else
                    {
                        stateLbl.text = maxCount > 1
                            ? (en ? $"LOW RES ({currentCount}/{maxCount})" : $"FALTA ({currentCount}/{maxCount})")
                            : (en ? "LOW RESOURCES" : "SEM RECURSOS");
                        stateLbl.AddToClassList("tn-card-state--lack");
                        card.SetEnabled(true);
                    }
                }
                else if (_toolMode == BaseBuildToolMode.Move)
                {
                    costLbl.text = hasAnyBuilt
                        ? (en ? "Free relocation\n[Space] rotate 90" : $"Realocação grátis\n[{RotateKeyLabel}] girar 90")
                        : (en ? "Not built" : "Não construído");
                    costLbl.EnableInClassList("tn-card-cost--lack", false);

                    if (!hasAnyBuilt)
                    {
                        card.AddToClassList("tn-build-card--locked");
                        stateLbl.text = en ? "UNAVAILABLE" : "INDISPONÍVEL";
                        stateLbl.AddToClassList("tn-card-state--lack");
                        card.SetEnabled(false);
                    }
                    else if (selected)
                    {
                        card.AddToClassList("tn-build-card--selected");
                        stateLbl.text = maxCount > 1
                            ? (en ? $"MOVING ({currentCount}/{maxCount})" : $"MOVENDO ({currentCount}/{maxCount})")
                            : (en ? "MOVING" : "REALOCANDO");
                        stateLbl.AddToClassList("tn-card-state--selected");
                        card.SetEnabled(true);
                    }
                    else
                    {
                        card.AddToClassList("tn-build-card--built");
                        stateLbl.text = maxCount > 1
                            ? (en ? $"MOVE ({currentCount}/{maxCount})" : $"MOVER ({currentCount}/{maxCount})")
                            : (en ? "CLICK TO MOVE" : "CLIQUE P/ MOVER");
                        stateLbl.AddToClassList("tn-card-state--move");
                        card.SetEnabled(true);
                    }
                }
                else
                {
                    var refund = BasePlacementRules.ComputeDemolishRefund(def);
                    costLbl.text = hasAnyBuilt
                        ? $"+{refund.Sovereigns:N0} SOB\n+{refund.Metals}M | +{refund.Minerals}Min"
                        : (en ? "Not built" : "Não construído");
                    costLbl.EnableInClassList("tn-card-cost--lack", false);

                    if (!hasAnyBuilt)
                    {
                        card.AddToClassList("tn-build-card--locked");
                        stateLbl.text = en ? "UNAVAILABLE" : "INDISPONÍVEL";
                        stateLbl.AddToClassList("tn-card-state--lack");
                        card.SetEnabled(false);
                    }
                    else
                    {
                        card.AddToClassList("tn-build-card--built-demolish");
                        stateLbl.text = maxCount > 1
                            ? (en ? $"DEMOLISH ({currentCount}/{maxCount})" : $"DEMOLIR ({currentCount}/{maxCount})")
                            : (en ? "DEMOLISH (50%)" : "DEMOLIR (50%)");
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
