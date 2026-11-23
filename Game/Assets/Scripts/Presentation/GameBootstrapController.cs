using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.PvP;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador principal de inicialização e loop em tempo real do jogo HD-2D no Unity.
    /// Liga Entrada (Mouse/Teclado InputSystem) -> GameSession -> Renderizadores 3D/HD-2D -> HUD.
    /// </summary>
    public class GameBootstrapController : MonoBehaviour
    {
        public GameSession Session { get; private set; }
        public LocalJsonSaveRepository SaveRepo { get; private set; }

        public TileCoord HoverTile { get; private set; } = new TileCoord(0, 0);
        public string SelectedFarmTool { get; private set; } = "till";
        public string SelectedSeedId { get; private set; } = "seed_turnip";
        public string ActiveCombatUnitId { get; private set; } = "hero_captain";
        public string SelectedJobsUnitId { get; private set; } = "hero_captain";
        public string CombatActionMode { get; private set; } = "move"; // "move" | "skill"
        public string SelectedCombatSkillId { get; private set; } = "skill_basic_strike";

        private bool _hasPendingSkillChoreography;
        private string _pendingSkillUnitId;
        private string _pendingSkillId;
        private Vector3 _pendingSkillTargetWorld;
        public string SelectedStarMapPlanetId { get; private set; } = "planet_terra_verde";
        public bool PvPBalancedLevel10 { get; private set; } = true;
        public string NearbyBuildingId { get; private set; }
        public TileCoord NearbyBuildingTile { get; private set; }
        public string NearbyBuildingDisplayName => GetBuildingDisplayName(NearbyBuildingId);
        public PvPOnlineClient OnlineClient { get; private set; }
        public ExclusiveUISuiteController ExclusiveUI { get; private set; }
        public List<(string name, int elo, int wins, int losses)> CachedLeaderboard { get; } = new List<(string, int, int, int)>();

        private PixelArtGenerator _art;
        private HD2DCameraRig _cameraRig;
        private HD2DEnvironmentController _env;
        private PlanetSurfaceRenderer _surfaceRenderer;
        private StarMapRenderer _starMapRenderer;
        private OrbitalCombatRenderer _orbitalRenderer;
        private GameHUDController _hud;

        private float _moveCooldown;
        private float _clockUiTimer;
        private bool _dirtyVisual = true;
        private float _lastRawInputX;
        private float _lastRawInputZ;
        private Vector3 _heroMoveVelocity;

        private static readonly string[] SeedCycle = { "seed_turnip", "seed_moonwheat", "seed_solarpepper", "seed_crystalberry" };

        private void Start()
        {
            Session = new GameSession(7742);
            SaveRepo = new LocalJsonSaveRepository();
            _art = new PixelArtGenerator();

            OnlineClient = gameObject.AddComponent<PvPOnlineClient>();
            OnlineClient.Initialize(Session, SaveRepo);
            OnlineClient.OnLeaderboardReceived += list =>
            {
                CachedLeaderboard.Clear();
                CachedLeaderboard.AddRange(list);
                _hud?.RefreshAll();
            };

            _cameraRig = FindFirstObjectByType<HD2DCameraRig>();
            if (_cameraRig == null)
            {
                var cam = Camera.main;
                if (cam == null)
                {
                    var camGo = new GameObject("Main Camera");
                    cam = camGo.AddComponent<Camera>();
                    camGo.tag = "MainCamera";
                }
                _cameraRig = cam.gameObject.AddComponent<HD2DCameraRig>();
                _cameraRig.TargetCamera = cam;
            }

            _env = gameObject.AddComponent<HD2DEnvironmentController>();
            _env.EnsureSetup();

            _surfaceRenderer = gameObject.AddComponent<PlanetSurfaceRenderer>();
            _surfaceRenderer.Initialize(_art);

            _starMapRenderer = gameObject.AddComponent<StarMapRenderer>();
            _starMapRenderer.Initialize(_art);

            _orbitalRenderer = gameObject.AddComponent<OrbitalCombatRenderer>();
            _orbitalRenderer.Initialize(_art);

            _hud = gameObject.AddComponent<GameHUDController>();
            _hud.Initialize(this);

            ExclusiveUI = gameObject.AddComponent<ExclusiveUISuiteController>();
            ExclusiveUI.Initialize(this);

            Session.ConfigureSaveRepository(SaveRepo);
            Session.SetLanguage(GameSettingsManager.CurrentLanguage);
            ExclusiveUI.VoiceService?.SetSfxVolume(GameSettingsManager.SfxVolume);
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
            Session.OnInventoryOverloaded += HandleInventoryOverloaded;

            Session.OnStateChanged += () => _dirtyVisual = true;
            Session.OnLogAdded += _ => _hud.RefreshAll();
            Session.OnPotionBuffApplied += (unitId, vfxSkillId) =>
            {
                if (_surfaceRenderer == null) return;
                float hy = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveCombatOrSurfaceGrid, Session.HeroMapTile.X, Session.HeroMapTile.Z);
                Vector3 pos = PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, hy);
                _surfaceRenderer.PlayUnitSkillChoreography(unitId, vfxSkillId, pos);
            };

            _cameraRig.SnapToFocus(new Vector3(Session.HeroMapTile.X, 0.6f, Session.HeroMapTile.Z));
            RefreshVisualsNow();
        }

        private void Update()
        {
            if (Session == null) return;

            HandleKeyboardShortcuts();
            HandleHeroMovement(Time.deltaTime);
            HandleMouseHoverAndClick();

            Session.Tick(Time.deltaTime);

            _clockUiTimer += Time.deltaTime;
            if (_clockUiTimer >= 1.0f)
            {
                _clockUiTimer = 0f;
                _hud.RefreshAll();
            }

            bool eclipse = Session.Events.CurrentEvent?.EventType == SpecialEventType.SolarEclipse;
            _env.UpdateAtmosphere(
                Session.Clock.NormalizedTimeOfDay,
                Session.ActivePlanet.Biome,
                Session.CurrentMode == GameModeState.StarMap,
                eclipse,
                Session.IsWhiteboxSandboxArena);

            if (Session.CurrentMode == GameModeState.FreeRoamArenaCombat && Session.ArenaCombat != null)
            {
                HandleFreeRoamArenaInput(Time.deltaTime);
                var leader = Session.ArenaCombat.Get(Session.ArenaLeaderUnitId);
                if (leader != null)
                {
                    float baseY = Session.IsWhiteboxSandboxArena
                        ? 0f
                        : _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, Mathf.RoundToInt(leader.PositionX), Mathf.RoundToInt(leader.PositionZ));
                    float fy = baseY + leader.ElevationY * 0.65f;
                    _cameraRig.SetFocus(PlanetSurfaceRenderer.TileToWorldPos(leader.PositionX, leader.PositionZ, fy));
                }
                _surfaceRenderer.UpdateFreeRoamArenaTransforms(Session, Time.deltaTime);
                _hud.RefreshAll();
            }
            else if (Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena)
            {
                var active = Session.Combat.Units.Find(u => u.UnitId == ActiveCombatUnitId && u.IsAlive)
                             ?? Session.Combat.Units.Find(u => u.IsAlive);
                if (active != null)
                {
                    float fy = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveCombatOrSurfaceGrid, active.Position.X, active.Position.Z);
                    _cameraRig.SetFocus(PlanetSurfaceRenderer.TileToWorldPos(active.Position.X, active.Position.Z, fy));
                }
                _hud.RefreshAll();
            }
            else if (Session.CurrentMode == GameModeState.FarmAndExplore)
            {
                bool isHeroWalking = Keyboard.current != null &&
                    (Keyboard.current.leftAltKey.isPressed || Keyboard.current.rightAltKey.isPressed || Keyboard.current.leftCtrlKey.isPressed);
                float hy = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, Session.HeroMapTile.X, Session.HeroMapTile.Z);
                _cameraRig.SetFocus(PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, hy));
                _surfaceRenderer.UpdateFreeHeroTransform(Session, _lastRawInputX, _lastRawInputZ, Time.deltaTime, isHeroWalking);
                _surfaceRenderer.UpdateLiveWorldAnimations(Session, Time.deltaTime);
                UpdateNearbyBuildingDetection();
            }
            else if (Session.CurrentMode == GameModeState.OrbitalCombat && Session.ActiveOrbitalBattle != null)
            {
                _cameraRig.SetFocus(new Vector3(0f, 1.5f, 0f));
                var targetPlanet = Session.Galaxy.GetPlanet(Session.ActiveOrbitalBattle.TargetPlanetId);
                _orbitalRenderer.BuildOrSync(Session.ActiveOrbitalBattle, targetPlanet);
                _hud.RefreshAll();
            }
            else if (Session.CurrentMode == GameModeState.StarMap && _starMapRenderer != null && _cameraRig != null)
            {
                var prevPhase = _starMapRenderer.CurrentPhase;
                _starMapRenderer.SetZoomDistance(_cameraRig.Distance);
                if (_starMapRenderer.CurrentPhase != prevPhase)
                {
                    Session.Log($"[Mapa Cósmico] {StarMapRenderer.GetPhaseTitle(_starMapRenderer.CurrentPhase)}");
                }
            }

            if (_dirtyVisual)
            {
                _dirtyVisual = false;
                RefreshVisualsNow();
            }
        }

        private void HandleKeyboardShortcuts()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (Session.CurrentMode == GameModeState.FarmAndExplore)
            {
                if (kb.digit1Key.wasPressedThisFrame) SelectFarmTool("till");
                if (kb.digit2Key.wasPressedThisFrame) SelectFarmTool("plant");
                if (kb.digit3Key.wasPressedThisFrame) SelectFarmTool("water");
                if (kb.digit4Key.wasPressedThisFrame) SelectFarmTool("fertilize");
                if (kb.digit5Key.wasPressedThisFrame) SelectFarmTool("harvest");
                if (kb.digit6Key.wasPressedThisFrame) SelectFarmTool("mine");
                if (kb.fKey.wasPressedThisFrame) InteractWithNearbyBuilding();
                if (kb.lKey.wasPressedThisFrame && _surfaceRenderer != null && _surfaceRenderer.MothershipController != null)
                {
                    var ms = _surfaceRenderer.MothershipController;
                    float hoverY = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, HoverTile.X, HoverTile.Z);
                    Vector3 targetPos = PlanetSurfaceRenderer.TileToWorldPos(HoverTile.X, HoverTile.Z, hoverY);
                    if (!ms.IsSelectingLandingZone)
                    {
                        ms.BeginPlanetaryConquestHover(targetPos);
                        Session.Log("[Conquista] Nave-Mãe (Gota d'Água) em voo! Mova o cursor e clique (ou aperte L) para pousar e transformar no Quartel General!");
                    }
                    else
                    {
                        ms.ConfirmLandingAtSelectedLocation(targetPos);
                        Session.Log("[Conquista] Pouso confirmado! Transformando Nave-Mãe em Quartel General Central...");
                    }
                }
            }
            else if (Session.CurrentMode == GameModeState.StarMap && _cameraRig != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) SetCosmicMapPhase(CosmicZoomPhase.Phase1_LocalSolarSystem);
                if (kb.digit2Key.wasPressedThisFrame) SetCosmicMapPhase(CosmicZoomPhase.Phase2_NeighborSolarSystems);
                if (kb.digit3Key.wasPressedThisFrame) SetCosmicMapPhase(CosmicZoomPhase.Phase3_GalaxyCluster);
                if (kb.digit4Key.wasPressedThisFrame) SetCosmicMapPhase(CosmicZoomPhase.Phase4_UniversalQuadrant);
                if (kb.digit5Key.wasPressedThisFrame) SetCosmicMapPhase(CosmicZoomPhase.Phase5_FullUniverseMystery);
            }
            else if (Session.CurrentMode == GameModeState.FreeRoamArenaCombat)
            {
                if (kb.spaceKey.wasPressedThisFrame) ToggleFreeRoamArenaPause();
                if (kb.digit1Key.wasPressedThisFrame) TriggerArenaWeaponSkill("ws_savage_blade");
                if (kb.digit2Key.wasPressedThisFrame) TriggerArenaMagic(ElementType.Fire);
                if (kb.digit3Key.wasPressedThisFrame) SwapArenaGearSet(EquipsetContext.DamageTaken);
                if (kb.digit4Key.wasPressedThisFrame) TriggerArenaSneakTrick();
                if (kb.digit5Key.wasPressedThisFrame) TriggerArenaUtsusemi();
                if (kb.digit6Key.wasPressedThisFrame) TriggerArenaRollback();
                if (kb.digit7Key.wasPressedThisFrame) TriggerArenaKnockback();
            }
            else if (Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena)
            {
                if (kb.spaceKey.wasPressedThisFrame) ToggleTacticalPause();
                if (kb.tabKey.wasPressedThisFrame) CycleActiveCombatUnit();
            }

            if (kb.mKey.wasPressedThisFrame)
                SwitchMode(Session.CurrentMode == GameModeState.StarMap ? GameModeState.FarmAndExplore : GameModeState.StarMap);
            if (kb.cKey.wasPressedThisFrame)
            {
                if (ExclusiveUI != null && ExclusiveUI.SplitCharacterModal != null)
                    ExclusiveUI.SplitCharacterModal.Toggle(PlanetDiscover.Presentation.UI.CharacterModalTab.Attributes);
                else
                    ToggleCharacterModal();
            }
            if (kb.nKey.wasPressedThisFrame)
                _hud?.Minimap?.CycleMapState();
            if (kb.iKey.wasPressedThisFrame)
                ExclusiveUI?.SplitCharacterModal?.Toggle(PlanetDiscover.Presentation.UI.CharacterModalTab.Inventory);
            if (kb.kKey.wasPressedThisFrame)
                ExclusiveUI?.SplitCharacterModal?.Toggle(PlanetDiscover.Presentation.UI.CharacterModalTab.SkillTree);
            if (kb.pKey.wasPressedThisFrame)
                ExclusiveUI?.SplitCharacterModal?.Toggle(PlanetDiscover.Presentation.UI.CharacterModalTab.Attributes);
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (_hud.CharacterModal != null && _hud.CharacterModal.IsOpen)
                    _hud.CharacterModal.Close();
                else if (_hud.HeaderBar != null && (_hud.HeaderBar.IsOptionsOpen || _hud.HeaderBar.IsSystemsMenuOpen))
                    _hud.HeaderBar.CloseAllMenus();
                else
                    _hud.HeaderBar?.ToggleOptionsModal();
            }
        }

        public void SetCosmicMapPhase(CosmicZoomPhase phase)
        {
            if (_cameraRig == null || _starMapRenderer == null) return;
            float targetDist = StarMapRenderer.GetTargetCameraDistanceForPhase(phase);
            _cameraRig.SetStarMapZoomDistance(targetDist);
            _starMapRenderer.SetZoomDistance(targetDist);
            Session?.Log($"[Mapa Cósmico] {StarMapRenderer.GetPhaseTitle(phase)} (Scroll do mouse ou teclas 1-5 para zoom)");
            _hud?.RefreshAll();
        }

        /// <summary>
        /// Movimentação livre em 360º contínua na Fazenda/Exploração (com rotação suave do modelo 3D),
        /// enquanto o combate mantém o posicionamento em grade tática estilo Final Fantasy Tactics!
        /// </summary>
        private void HandleHeroMovement(float dt)
        {
            if (Session.CurrentMode != GameModeState.FarmAndExplore)
            {
                _heroMoveVelocity = Vector3.zero;
                return;
            }
            var kb = Keyboard.current;
            if (kb == null) return;

            float inputX = 0f, inputZ = 0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) inputZ += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) inputZ -= 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) inputX -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) inputX += 1f;

            _lastRawInputX = inputX;
            _lastRawInputZ = inputZ;

            const float walkSpeed = 1.5f;
            const float runSpeed = 3.5f;
            const float sprintSpeed = 5.5f;
            bool isWalking = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed || kb.leftCtrlKey.isPressed;
            bool isSprinting = !isWalking && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            float waterMult = _surfaceRenderer != null && _surfaceRenderer.WaterController != null
                ? _surfaceRenderer.WaterController.WaterMovementSpeedMultiplier
                : 1.0f;
            float moveSpeed = (isWalking ? walkSpeed : (isSprinting ? sprintSpeed : runSpeed)) * waterMult;
            const float accelRate = 28.0f;
            const float brakeDecelRate = 11.0f; // Desaceleracao fisica (~0.42s) sincronizada com masculinocorreepara!

            Vector2 rawInput = new Vector2(inputX, inputZ);
            if (rawInput.sqrMagnitude >= 0.001f)
            {
                rawInput.Normalize();

                // Calcula vetor de direção em 360º alinhado com a câmera orbital
                Vector3 fwd = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
                Vector3 right = Camera.main != null ? Camera.main.transform.right : Vector3.right;
                fwd.y = 0f; right.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                if (right.sqrMagnitude < 0.001f) right = Vector3.right;

                Vector3 moveDir = (fwd.normalized * rawInput.y + right.normalized * rawInput.x).normalized;

                // Rotação suave em 360º do protagonista na direção do movimento
                float targetYaw = Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg;
                Session.HeroYawDegrees = Mathf.MoveTowardsAngle(Session.HeroYawDegrees, targetYaw, 720f * dt);

                _heroMoveVelocity = Vector3.MoveTowards(_heroMoveVelocity, moveDir * moveSpeed, accelRate * dt);
            }
            else
            {
                // Inércia suave de frenagem para acompanhar os passos finais de masculinocorreepara sem patinar!
                _heroMoveVelocity = Vector3.MoveTowards(_heroMoveVelocity, Vector3.zero, brakeDecelRate * dt);
                if (_heroMoveVelocity.sqrMagnitude < 0.0004f)
                {
                    _heroMoveVelocity = Vector3.zero;
                    return;
                }
            }

            float nextX = Session.HeroWorldX + _heroMoveVelocity.x * dt;
            float nextZ = Session.HeroWorldZ + _heroMoveVelocity.z * dt;

            // Deslizamento suave por eixo respeitando obstáculos e água do grid
            int candTileX = Mathf.RoundToInt(nextX);
            int currTileZ = Mathf.RoundToInt(Session.HeroWorldZ);
            if (Session.ActiveGrid.IsWalkable(candTileX, currTileZ))
                Session.HeroWorldX = nextX;
            else
                _heroMoveVelocity.x = 0f;

            int currTileX = Mathf.RoundToInt(Session.HeroWorldX);
            int candTileZ = Mathf.RoundToInt(nextZ);
            if (Session.ActiveGrid.IsWalkable(currTileX, candTileZ))
                Session.HeroWorldZ = nextZ;
            else
                _heroMoveVelocity.z = 0f;

            var snappedTile = new TileCoord(Mathf.RoundToInt(Session.HeroWorldX), Mathf.RoundToInt(Session.HeroWorldZ));
            if (snappedTile != Session.HeroMapTile)
            {
                int stepX = snappedTile.X - Session.HeroMapTile.X;
                int stepZ = snappedTile.Z - Session.HeroMapTile.Z;
                Session.HeroMapTile = snappedTile;
                Session.HeroFacing = WorldMath.DirectionFromDelta(stepX, stepZ, Session.HeroFacing);
                _dirtyVisual = true; // Atualiza janela de chunks/blocos ao mudar de tile
            }
        }

        private void HandleMouseHoverAndClick()
        {
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null) return;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (!Physics.Raycast(ray, out RaycastHit hit, 120f))
                return;

            if (Session.CurrentMode == GameModeState.StarMap)
            {
                var pTag = hit.collider.GetComponent<PlanetMarkerTag>();
                if (pTag != null && mouse.leftButton.wasPressedThisFrame)
                {
                    SelectPlanetOnMap(pTag.PlanetId);
                }
                return;
            }

            var charTag = hit.collider.GetComponent<CharacterClickTag>();
            if (charTag != null)
            {
                bool openInExplore = Session.CurrentMode == GameModeState.FarmAndExplore && mouse.leftButton.wasPressedThisFrame;
                bool openInBattle = (Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena)
                                    && mouse.rightButton.wasPressedThisFrame;
                if (openInExplore || openInBattle)
                {
                    OpenCharacterModal(charTag.UnitId);
                    return;
                }
            }

            var tag = hit.collider.GetComponent<TileColliderTag>();
            if (tag == null) return;

            var tile = new TileCoord(tag.Tx, tag.Tz);
            if (tile != HoverTile)
            {
                HoverTile = tile;
                if (_surfaceRenderer != null && _surfaceRenderer.MothershipController != null && _surfaceRenderer.MothershipController.IsSelectingLandingZone)
                {
                    float ty = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, tile.X, tile.Z);
                    _surfaceRenderer.MothershipController.UpdateHoverTargetTile(PlanetSurfaceRenderer.TileToWorldPos(tile.X, tile.Z, ty));
                }
                _hud.RefreshTileInspector();
                _dirtyVisual = true;
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                OnTileClicked(tile);
            }
        }

        private void OnTileClicked(TileCoord tile)
        {
            if (Session.CurrentMode == GameModeState.FarmAndExplore)
            {
                if (_surfaceRenderer != null && _surfaceRenderer.MothershipController != null && _surfaceRenderer.MothershipController.IsSelectingLandingZone)
                {
                    float ty = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, tile.X, tile.Z);
                    _surfaceRenderer.MothershipController.ConfirmLandingAtSelectedLocation(PlanetSurfaceRenderer.TileToWorldPos(tile.X, tile.Z, ty));
                    Session.Log("[Conquista] Pouso confirmado! Transformando Nave-Mãe em Quartel General Central...");
                    _hud.RefreshAll();
                    return;
                }
                _surfaceRenderer.LiveHeroAnimator?.TriggerActionById(SelectedFarmTool);
                var res = Session.PerformFarmTool(SelectedFarmTool, tile.X, tile.Z, SelectedSeedId);
                if (!res.Ok) Session.Log(res.Message);
                _dirtyVisual = true;
                _hud.RefreshAll();
            }
            else if (Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena)
            {
                if (CombatActionMode == "move")
                {
                    var res = Session.PlayerMoveUnit(ActiveCombatUnitId, tile);
                    if (!res.Ok) Session.Log(res.Message);
                }
                else
                {
                    float targetY = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, tile.X, tile.Z);
                    Vector3 targetWorld = PlanetSurfaceRenderer.TileToWorldPos(tile.X, tile.Z, targetY);
                    var res = Session.PlayerUseSkill(ActiveCombatUnitId, SelectedCombatSkillId, tile);
                    if (res.Ok)
                    {
                        _hasPendingSkillChoreography = true;
                        _pendingSkillUnitId = ActiveCombatUnitId;
                        _pendingSkillId = SelectedCombatSkillId;
                        _pendingSkillTargetWorld = targetWorld;
                    }
                    else
                    {
                        Session.Log(res.Message);
                    }
                }
                _dirtyVisual = true;
                _hud.RefreshAll();
            }
        }

        private void RefreshVisualsNow()
        {
            bool isStarMap = Session.CurrentMode == GameModeState.StarMap;
            bool isOrbital = Session.CurrentMode == GameModeState.OrbitalCombat;
            _cameraRig.IsStarMapView = isStarMap || isOrbital;
            if (!isStarMap && !isOrbital)
            {
                _cameraRig.SetMonsterMapCameraLock(true, 48f, 19.5f);
            }
            _surfaceRenderer.SetVisible(!isStarMap && !isOrbital);
            _starMapRenderer.SetVisible(isStarMap);
            _orbitalRenderer.SetVisible(isOrbital);

            if (isStarMap)
            {
                _starMapRenderer.BuildOrRefresh(Session.Galaxy, SelectedStarMapPlanetId);
            }
            else if (isOrbital && Session.ActiveOrbitalBattle != null)
            {
                var targetPlanet = Session.Galaxy.GetPlanet(Session.ActiveOrbitalBattle.TargetPlanetId);
                _orbitalRenderer.BuildOrSync(Session.ActiveOrbitalBattle, targetPlanet);
            }
            else
            {
                List<TileCoord> moveTiles = null, atkTiles = null, aoeTiles = null;
                TileCoord focus = Session.HeroMapTile;

                if (Session.CurrentMode == GameModeState.FreeRoamArenaCombat && Session.ArenaCombat != null)
                {
                    var leader = Session.ArenaCombat.Get(Session.ArenaLeaderUnitId);
                    if (leader != null)
                        focus = new TileCoord(Mathf.RoundToInt(leader.PositionX), Mathf.RoundToInt(leader.PositionZ));
                }
                else if (Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena)
                {
                    var unit = Session.Combat.Units.Find(u => u.UnitId == ActiveCombatUnitId && u.IsAlive)
                               ?? Session.Combat.Units.Find(u => u.IsAlive);
                    if (unit != null)
                    {
                        focus = unit.Position;
                        if (CombatActionMode == "move")
                        {
                            moveTiles = Session.Combat.GetReachableTiles(unit);
                        }
                        else
                        {
                            var sk = JobCatalog.GetSkill(SelectedCombatSkillId);
                            if (sk != null)
                            {
                                int maxR = Session.Combat.GetEffectiveSkillMaxRange(unit, sk);
                                atkTiles = new List<TileCoord>();
                                for (int dz = -maxR; dz <= maxR; dz++)
                                {
                                    for (int dx = -maxR; dx <= maxR; dx++)
                                    {
                                        int d = Math.Abs(dx) + Math.Abs(dz);
                                        if (d >= sk.RangeMin && d <= maxR)
                                            atkTiles.Add(new TileCoord(unit.Position.X + dx, unit.Position.Z + dz));
                                    }
                                }
                                aoeTiles = Session.Combat.GetAffectedTiles(HoverTile, sk);
                            }
                        }
                    }
                }

                _surfaceRenderer.Rebuild(Session, focus, HoverTile, moveTiles, atkTiles, aoeTiles);

                if (_hasPendingSkillChoreography)
                {
                    _hasPendingSkillChoreography = false;
                    _surfaceRenderer.PlayUnitSkillChoreography(_pendingSkillUnitId, _pendingSkillId, _pendingSkillTargetWorld);
                }
            }

            _hud.RefreshAll();
        }

        // --- Interação com Construções na Tecla F ---
        public static string GetBuildingDisplayName(string buildingId)
        {
            switch (buildingId)
            {
                case "hangar_building":  return "Hangar Cyberpunk (Naves & Upgrades)";
                case "base_hub":         return "Quartel General (Upgrades da Base)";
                case "barn_building":    return "Celeiro Cósmico (Animais)";
                case "starship_pad":     return "Plataforma Estelar (Mapa da Galáxia)";
                case "planetary_mine":   return "Mina Planetária (Minerar & Robôs)";
                case "barracks_factory": return "Quartel & Fábrica de Tropas";
                case "embassy_comms":    return "Embaixada & Torre de Comércio";
                default:                 return string.IsNullOrEmpty(buildingId) ? "" : buildingId;
            }
        }

        private void UpdateNearbyBuildingDetection()
        {
            var grid = Session.ActiveGrid;
            if (grid == null) return;

            int hx = Mathf.RoundToInt(Session.HeroWorldX);
            int hz = Mathf.RoundToInt(Session.HeroWorldZ);
            string bestId = null;
            TileCoord bestTile = default;
            float bestDistSq = 3.25f * 3.25f;

            for (int dz = -3; dz <= 3; dz++)
            {
                for (int dx = -3; dx <= 3; dx++)
                {
                    int tx = hx + dx;
                    int tz = hz + dz;
                    var cell = grid.PeekTile(tx, tz);
                    if (cell.Structure == null) continue;
                    string bid = cell.Structure.BuildingId;
                    if (string.IsNullOrEmpty(bid) || bid == "bridge") continue;

                    float ddx = tx - Session.HeroWorldX;
                    float ddz = tz - Session.HeroWorldZ;
                    float dSq = ddx * ddx + ddz * ddz;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestId = bid;
                        bestTile = new TileCoord(tx, tz);
                    }
                }
            }

            if (bestId != NearbyBuildingId || bestTile != NearbyBuildingTile)
            {
                NearbyBuildingId = bestId;
                NearbyBuildingTile = bestTile;
                _hud?.RefreshInteractPrompt();
            }
        }

        public void InteractWithNearbyBuilding()
        {
            if (Session == null || Session.CurrentMode != GameModeState.FarmAndExplore) return;
            UpdateNearbyBuildingDetection();

            if (string.IsNullOrEmpty(NearbyBuildingId))
            {
                Session.Log("[F] Aproxime-se de uma construção para interagir.");
                return;
            }

            switch (NearbyBuildingId)
            {
                case "hangar_building":
                    _surfaceRenderer.LiveHeroAnimator?.TriggerActionAnimation(HeroMotionState.PickupFactoryItems, 0.9f);
                    _hud.ToggleTab(HudTab.Hangar);
                    Session.Log("[F] Interagindo com o Hangar Cyberpunk (Naves, Andares & Equipamentos).");
                    break;

                case "base_hub":
                    _surfaceRenderer.LiveHeroAnimator?.TriggerActionAnimation(HeroMotionState.PickupFactoryItems, 0.9f);
                    _hud.ToggleTab(HudTab.BaseUpgrades);
                    Session.Log("[F] Interagindo com o Quartel General (Base & Upgrades).");
                    break;

                case "barn_building":
                    _surfaceRenderer.LiveHeroAnimator?.TriggerActionAnimation(HeroMotionState.PickupFactoryItems, 0.9f);
                    _hud.ToggleTab(HudTab.Animals);
                    Session.Log("[F] Interagindo com o Celeiro Cósmico (Animais & Produção).");
                    break;

                case "starship_pad":
                    _surfaceRenderer.LiveHeroAnimator?.TriggerActionAnimation(HeroMotionState.PickupFactoryItems, 0.8f);
                    SwitchMode(GameModeState.StarMap);
                    Session.Log("[F] Plataforma Estelar ativada: Abrindo Mapa da Galáxia!");
                    break;

                case "planetary_mine":
                    _surfaceRenderer.LiveHeroAnimator?.TriggerActionAnimation(HeroMotionState.StrikeObject, 1.0f);
                    var mineRes = Session.PerformFarmTool("mine", NearbyBuildingTile.X, NearbyBuildingTile.Z, SelectedSeedId);
                    if (!string.IsNullOrEmpty(mineRes.Message))
                        Session.Log($"[F] Mina Planetária: {mineRes.Message}");
                    _hud.OpenTabIfClosed(HudTab.BaseUpgrades);
                    _dirtyVisual = true;
                    break;

                case "barracks_factory":
                    _surfaceRenderer.LiveHeroAnimator?.TriggerActionAnimation(HeroMotionState.TroopTraining1, 1.0f);
                    _hud.ToggleTab(HudTab.BaseUpgrades);
                    Session.Log("[F] Interagindo com o Quartel & Fábrica de Tropas.");
                    break;

                case "embassy_comms":
                    _surfaceRenderer.LiveHeroAnimator?.TriggerActionAnimation(HeroMotionState.Negotiating, 1.0f);
                    _hud.ToggleTab(HudTab.TradeAndDiplomacy);
                    Session.Log("[F] Interagindo com a Embaixada & Torre de Comércio.");
                    break;

                default:
                    _surfaceRenderer.LiveHeroAnimator?.TriggerActionAnimation(HeroMotionState.PickupFactoryItems, 0.9f);
                    _hud.ToggleTab(HudTab.BaseUpgrades);
                    Session.Log($"[F] Interagindo com {NearbyBuildingDisplayName}.");
                    break;
            }

            _hud.RefreshAll();
        }

        // --- Métodos acionados pela HUD ---
        public void SwitchMode(GameModeState mode)
        {
            if ((Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena) &&
                mode != Session.CurrentMode)
            {
                Session.Log("Termine ou abandone o combate antes de sair da arena.");
                return;
            }
            Session.CurrentMode = mode;
            if (mode == GameModeState.StarMap)
                SelectedStarMapPlanetId = Session.ActivePlanet.PlanetId;
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void SelectFarmTool(string tool)
        {
            SelectedFarmTool = tool;
            Session.Log($"Ferramenta selecionada: {tool}");
            _hud.RefreshAll();
        }

        public void CycleSelectedSeed()
        {
            int idx = Array.IndexOf(SeedCycle, SelectedSeedId);
            SelectedSeedId = SeedCycle[(idx + 1) % SeedCycle.Length];
            SelectedFarmTool = "plant";
            _hud.RefreshAll();
        }

        public void AdvanceToNextDay()
        {
            Session.SleepAndAdvanceDay();
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void StartSkirmish()
        {
            var res = Session.StartTacticalSkirmish(Session.Events.IsPirateRaidPending);
            if (res.Ok) ActiveCombatUnitId = Session.PlayerSquad[0].UnitId;
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void ToggleTacticalPause()
        {
            Session.Combat.IsTacticalPaused = !Session.Combat.IsTacticalPaused;
            _hud.RefreshAll();
        }

        public void SetCombatActionMode(string mode, string skillId)
        {
            CombatActionMode = mode;
            if (!string.IsNullOrEmpty(skillId))
                SelectedCombatSkillId = skillId;
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void SelectUnitSignatureSkill()
        {
            var unit = Session.Combat.Units.Find(u => u.UnitId == ActiveCombatUnitId);
            if (unit == null)
            {
                SetCombatActionMode("skill", "skill_basic_strike");
                return;
            }
            var usable = ExperienceSystem.GetUsableCombatSkills(unit);
            if (usable.Count == 0)
            {
                SetCombatActionMode("skill", "skill_basic_strike");
                return;
            }
            int idx = usable.FindIndex(s => s.Id == SelectedCombatSkillId);
            var next = usable[(idx + 1) % usable.Count];
            SetCombatActionMode("skill", next.Id);
        }

        public void CycleActiveCombatUnit()
        {
            var controllable = new List<CombatUnitState>();
            bool isHotseat = Session.CurrentMode == GameModeState.PvPArena && Session.ActivePvPMatch?.Mode == PvPModeType.LocalHotseat;
            int localTeam = Session.ActivePvPMatch?.LocalTeamIndex ?? 1;

            foreach (var u in Session.Combat.Units)
            {
                if (!u.IsAlive) continue;
                if (isHotseat || (Session.CurrentMode == GameModeState.PvPArena && ((localTeam == 1 && u.IsPlayerTeam) || (localTeam == 2 && !u.IsPlayerTeam))) ||
                    (Session.CurrentMode == GameModeState.TacticalCombat && u.IsPlayerTeam))
                {
                    controllable.Add(u);
                }
            }
            if (controllable.Count == 0) return;
            int idx = controllable.FindIndex(u => u.UnitId == ActiveCombatUnitId);
            ActiveCombatUnitId = controllable[(idx + 1) % controllable.Count].UnitId;
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void WaitActiveUnit()
        {
            var unit = Session.Combat.Units.Find(u => u.UnitId == ActiveCombatUnitId);
            if (unit != null)
            {
                unit.ChargeTime = 40f;
                Session.Log($"{unit.Name} aguardou (CT reiniciado para 40%).");
            }
            _hud.RefreshAll();
        }

        public void SelectPlanetOnMap(string planetId)
        {
            SelectedStarMapPlanetId = planetId;
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void RefuelStarship()
        {
            Session.Galaxy.RefuelFromInventory(Session.Inventory, out string msg);
            Session.Log(msg);
            _hud.RefreshAll();
        }

        public void TravelToSelectedPlanet()
        {
            var res = Session.TravelToPlanet(SelectedStarMapPlanetId);
            Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void OpenCharacterModal(string unitId = null)
        {
            if (_hud?.CharacterModal == null) return;
            if (!string.IsNullOrEmpty(unitId))
                SelectedJobsUnitId = unitId;
            _hud.CharacterModal.OpenForUnit(unitId ?? SelectedJobsUnitId);
        }

        public void ToggleCharacterModal()
        {
            _hud?.CharacterModal?.Toggle(SelectedJobsUnitId);
        }

        public void RefreshHudOnly()
        {
            _hud?.RefreshAll();
        }

        public void CraftRecipe(string recipeId)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("pegaritensnasfabricas");
            var res = Session.CraftItem(recipeId);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void EquipUnitItem(string unitId, string itemId)
        {
            var res = Session.EquipUnitItem(unitId, itemId);
            if (!res.Ok) Session.Log(res.Message);
            _surfaceRenderer.RefreshLiveHeroEquipment(Session);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void UnequipUnitSlot(string unitId, EquipmentSlot slot)
        {
            var res = Session.UnequipUnitSlot(unitId, slot);
            if (!res.Ok) Session.Log(res.Message);
            _surfaceRenderer.RefreshLiveHeroEquipment(Session);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void EquipBackpack(string backpackId)
        {
            var res = Session.EquipMedicalBackpack(backpackId);
            if (!res.Ok) Session.Log(res.Message);
            _surfaceRenderer.RefreshLiveHeroEquipment(Session);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void StoreMedicalItem(string itemId, int qty = 1)
        {
            var res = Session.StoreMedicalItemInBackpack(itemId, qty);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void UseMedicalItemOnUnit(string unitId, string itemId)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("heal");
            var res = Session.UseMedicalItem(unitId, itemId);
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void EatFoodBuffOnUnit(string unitId, string foodId)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("blessing");
            var res = Session.EatFoodBuff(unitId, foodId);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void CastFieldHealOnUnit(string casterId, string targetId)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("heal");
            var res = Session.CastExplorationHealSkill(casterId, targetId);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void SelectJobsUnit(string unitId)
        {
            SelectedJobsUnitId = unitId;
            _hud.RefreshAll();
        }

        public void SwitchUnitJob(string unitId, JobType job)
        {
            var u = Session.PlayerSquad.Find(x => x.UnitId == unitId);
            if (u == null) return;
            ExperienceSystem.SwitchJob(u, job, out string msg);
            Session.Log(msg);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void SetUnitSecondaryJob(string unitId, JobType job)
        {
            var u = Session.PlayerSquad.Find(x => x.UnitId == unitId);
            if (u == null) return;
            ExperienceSystem.SetSecondaryJob(u, job, out string msg);
            Session.Log(msg);
            _hud.RefreshAll();
        }

        public void UnlockSkillForUnit(string unitId, string skillId)
        {
            var u = Session.PlayerSquad.Find(x => x.UnitId == unitId);
            if (u == null) return;
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("treinamentotropas");
            ExperienceSystem.UnlockSkill(u, skillId, out string msg);
            Session.Log(msg);
            _hud.RefreshAll();
        }

        public void EquipPassiveForUnit(string unitId, string passiveId)
        {
            var u = Session.PlayerSquad.Find(x => x.UnitId == unitId);
            if (u == null) return;
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("treinamentotropas2");
            ExperienceSystem.EquipPassive(u, passiveId, out string msg);
            Session.Log(msg);
            _hud.RefreshAll();
        }

        public void UpgradeBase(BaseModuleType module)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("pegaritensnasfabricas");
            var res = Session.UpgradeBaseModule(module);
            Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void RecruitMiner(MinerKind kind)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("magiasummoner");
            var res = Session.RecruitMinerForCurrentPlanet(kind);
            Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void UpgradePlanetMine()
        {
            var res = Session.UpgradeCurrentPlanetMine();
            Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void MineDirectlyNow()
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("mine");
            var res = Session.PerformFarmTool("mine", -12, 10);
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void SendDiplomaticGift()
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("negociando");
            Session.Trade.OfferDiplomaticGift(Session.ActivePlanet.ControllingFaction, 50, Session.Inventory, out string msg);
            Session.Log(msg);
            _hud.RefreshAll();
        }

        public void BuyMarketItem(string itemId)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("negociando");
            Session.Trade.BuyFromPlanet(itemId, 1, Session.ActivePlanet, Session.Inventory, Session.Events.IsNomadMerchantActive, out string msg);
            Session.Log(msg);
            _hud.RefreshAll();
        }

        public void SellMarketItem(string itemId, ItemQuality quality)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("negociando");
            bool ok = Session.Trade.SellToPlanet(itemId, quality, 1, Session.ActivePlanet, Session.Inventory, out string msg);
            if (ok) Session.NotifyTradeCompleted(1);
            Session.Log(msg);
            _hud.RefreshAll();
        }

        public void CompleteTradeContract(string contractId)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("negociando");
            bool ok = Session.Trade.CompleteContract(contractId, Session.ActivePlanet, Session.Inventory, out string msg);
            if (ok) Session.NotifyTradeCompleted(1);
            Session.Log(msg);
            _hud.RefreshAll();
        }

        public void BuyAnimal(AnimalSpecies species)
        {
            Session.Livestock.BuyAnimal(species, null, Session.Inventory, Session.Upgrades.BarnLevel, out string msg);
            Session.Log(msg);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void CareAndCollectAnimal(string animalId)
        {
            bool any = false;
            if (Session.Livestock.CollectProduct(animalId, Session.Inventory, out string colMsg)) { any = true; Session.Log(colMsg); }
            if (Session.Livestock.FeedAnimal(animalId, Session.Inventory, out string feedMsg)) { any = true; Session.Log(feedMsg); }
            if (Session.Livestock.PetAnimal(animalId, out string petMsg)) { any = true; Session.Log(petMsg); }
            if (any) DailyMissionSystem.NotifyProgress(Session.DailyMissions, DailyTaskType.CareForFarmOrAnimals, 1);
            _hud.RefreshAll();
        }

        private void OnDestroy()
        {
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            if (Session != null)
            {
                Session.OnInventoryOverloaded -= HandleInventoryOverloaded;
                Session.Dispose();
            }
        }

        private void HandleSettingsChanged()
        {
            Session?.SetLanguage(GameSettingsManager.CurrentLanguage);
            ExclusiveUI?.VoiceService?.SetSfxVolume(GameSettingsManager.SfxVolume);
        }

        private void HandleInventoryOverloaded(InventoryRejectReason reason, string msg, GameLanguage lang)
        {
            ExclusiveUI?.VoiceService?.PlayLocalizedOverweightLine(lang, GameSettingsManager.SfxVolume);
            ExclusiveUI?.Feedback?.ShowToast(msg, CombatFeedbackStyle.CriticalDamage, 2.8f);
        }

        public void SaveGame()
        {
            if (Session == null) return;
            Session.TrySaveAtCheckpoint(out string msg, out bool saved);
            ExclusiveUI?.Feedback?.ShowToast(
                msg,
                saved ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.CriticalDamage,
                2.8f);
            _hud?.RefreshAll();
        }

        public void LoadGame()
        {
            if (Session == null || SaveRepo == null) return;
            string slotToLoad = SaveRepo.Exists(Session.ActiveCheckpointSlot)
                ? Session.ActiveCheckpointSlot
                : "save_slot_1";
            bool ok = false;
            try
            {
                ok = SaveRepo.Load(Session, slotToLoad);
            }
            catch (Exception ex)
            {
                Session.Log(ex.Message);
            }

            string feedback = ok
                ? (LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage)
                    ? "Jogo carregado do último checkpoint!"
                    : "Game loaded from last checkpoint!")
                : (LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage)
                    ? "Nenhum save válido encontrado ainda."
                    : "No valid save found yet.");
            Session.Log(feedback);
            ExclusiveUI?.Feedback?.ShowToast(
                feedback,
                ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.CriticalDamage,
                2.8f);
            _dirtyVisual = true;
            if (ok && _surfaceRenderer != null)
            {
                _dirtyVisual = false;
                RefreshVisualsNow();
            }
            _hud?.RefreshAll();
        }

        // --- Modo História & Modo PvP ---
        public void ClaimStoryQuest(string choiceId = null)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("comemoracao");
            var res = Session.ClaimCurrentStoryQuest(choiceId);
            Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void StartStoryBossBattle()
        {
            var res = Session.StartStoryBossEncounter();
            if (res.Ok) ActiveCombatUnitId = Session.PlayerSquad[0].UnitId;
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        // --- 4 Pilares Oficiais: Crônicas de ANU, Secundárias/Classes, Diárias (Pó de Cristal) & Buff de Poções ---
        public void DrinkBuffPotionOnUnit(string unitId, string potionItemId)
        {
            var res = Session.DrinkBuffPotion(unitId, potionItemId);
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void SelectMainStoryStance(ChapterConsequenceStance stance)
        {
            var res = Session.SelectMainStoryStance(stance);
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void ChooseChapter2BearerIdentity(bool playAsAngelicaSolis)
        {
            var res = Session.ChooseChapter2BearerIdentity(playAsAngelicaSolis);
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void SolveMainStoryPuzzle()
        {
            var res = Session.SolveCurrentMainStoryPuzzle();
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void StartMainStoryBossBattle()
        {
            var res = Session.StartCurrentMainStoryBossEncounter();
            if (res.Ok) ActiveCombatUnitId = Session.PlayerSquad[0].UnitId;
            else Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void ClaimMainStoryChapter(string cosmeticOrChoiceArg = null)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("comemoracao");
            var res = Session.ClaimCurrentMainStoryChapter(cosmeticOrChoiceArg);
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void PlayCrewDialogueScene(string sceneId)
        {
            var res = Session.PlayCrewDialogueScene(sceneId);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        // --- Arena Fechada Livre 360° (Combate Híbrido FFXI + Leis do FFT) ---
        private void HandleFreeRoamArenaInput(float dt)
        {
            var kb = Keyboard.current;
            if (kb == null || Session.ArenaCombat == null || Session.ArenaCombat.IsTacticalPaused) return;

            float inputX = 0f, inputZ = 0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) inputZ += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) inputZ -= 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) inputX -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) inputX += 1f;
            if (Mathf.Abs(inputX) < 0.01f && Mathf.Abs(inputZ) < 0.01f) return;

            Vector3 fwd = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
            Vector3 right = Camera.main != null ? Camera.main.transform.right : Vector3.right;
            fwd.y = 0f; right.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            Vector3 dir = (fwd.normalized * inputZ + right.normalized * inputX).normalized;
            Session.MoveArenaLeader(dir.x, dir.z, dt);
        }

        public void StartFreeRoamArenaBattle(bool isBoss = false)
        {
            var res = Session.StartFreeRoamArenaEncounter(isBoss ? 4 : 3, isBoss);
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        /// <summary>
        /// Entra em 1 clique no Cenário Branco de Testes com Colinas em Cubo, 3 Monstros 3D e Party (1–5 membros)!
        /// </summary>
        public void EnterWhiteboxCombatTestArena()
        {
            var res = Session.StartWhiteboxCombatSandbox();
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            RefreshVisualsNow();
            _cameraRig?.SnapToFocus(PlanetSurfaceRenderer.TileToWorldPos(0f, -1.5f, 1.2f));
            _hud?.RefreshAll();
            ExclusiveUI?.Feedback?.ShowToast("🧪 CENÁRIO BRANCO: Colinas Cubo + 3 Monstros + Party (1–5)!", CombatFeedbackStyle.AchievementToast);
        }

        public void OnPartyCompositionChanged()
        {
            if (Session != null && Session.IsWhiteboxSandboxArena)
            {
                Session.StartWhiteboxCombatSandbox();
                _dirtyVisual = true;
                RefreshVisualsNow();
            }
            _hud?.RefreshAll();
        }

        public void AdjustPartySize(int delta)
        {
            if (Session == null) return;
            var res = delta > 0 ? Session.AddNextPartyMember() : Session.RemoveLastPartyAlly();
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud?.RefreshAll();
        }

        public void OpenPartyManagementPanel()
        {
            ExclusiveUI?.PreBattle?.BindPartyGroup(Session.Party, OnPartyCompositionChanged);
            ExclusiveUI?.ThemeManager?.OpenExclusive(ExclusivePanelId.PartyAndTrusts);
        }

        public void TeleportLeaderToWhiteboxCubeHill(float x, float z, string label)
        {
            var res = Session.TeleportArenaLeaderToPosition(x, z, label);
            if (!res.Ok) Session.Log(res.Message);
            _hud?.RefreshAll();
        }

        public void ToggleArenaLeaderMonkMode()
        {
            var res = Session.ToggleArenaLeaderMonkStyle();
            if (!res.Ok) Session.Log(res.Message);
            _hud?.RefreshAll();
        }

        private Vector3 ResolveArenaCombatantWorldPos(string unitId)
        {
            if (_surfaceRenderer != null && !string.IsNullOrEmpty(unitId) &&
                _surfaceRenderer.TryGetCombatUnitWorldPos(unitId, out Vector3 worldPos))
                return worldPos;
            var u = Session?.ArenaCombat?.Get(unitId);
            if (u != null && _surfaceRenderer != null)
            {
                float wy = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, Mathf.RoundToInt(u.PositionX), Mathf.RoundToInt(u.PositionZ)) + u.ElevationY * 0.65f;
                return PlanetSurfaceRenderer.TileToWorldPos(u.PositionX, u.PositionZ, wy);
            }
            return Vector3.zero;
        }

        public void TriggerArenaWeaponSkill(string wsId = "ws_savage_blade")
        {
            var arena = Session.ArenaCombat;
            var leader = arena?.Get(Session.ArenaLeaderUnitId);
            var target = arena?.Get(Session.ArenaSelectedTargetId) ?? arena?.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            Vector3 leaderPos = ResolveArenaCombatantWorldPos(leader?.UnitId);
            Vector3 targetPos = ResolveArenaCombatantWorldPos(target?.UnitId);
            float prevTargetY = target != null ? target.ElevationY : 0f;

            var res = Session.ExecuteArenaLeaderWeaponSkill(wsId);
            if (!res.Ok)
            {
                Session.Log(res.Message);
            }
            else if (arena != null && target != null)
            {
                var roll = arena.LastImpactRoll;
                Vector3 pushDir = (targetPos - leaderPos).sqrMagnitude > 0.01f ? (targetPos - leaderPos).normalized : Vector3.forward;
                if (roll.IsHeadshot)
                    AetherMagicArtEffect3DController.PlayHeadshotEffect(targetPos + Vector3.up * 1.55f);
                if (roll.IsCritical)
                    AetherMagicArtEffect3DController.PlayCriticalKnockbackEffect(targetPos, pushDir, leader != null && leader.EffectiveIsMonk);
                else
                    AetherMagicArtEffect3DController.PlaySkillEffect("skill_basic_strike", leaderPos, targetPos, this);

                if (prevTargetY - target.ElevationY >= 1.5f)
                    AetherMagicArtEffect3DController.PlayCliffFallOrWallSlamEffect(ResolveArenaCombatantWorldPos(target.UnitId), isCliffFall: true);
                if (target.SkillchainState.IsMagicBurstOpen && res.Message.Contains("SKILLCHAIN"))
                {
                    var elems = SkillchainAndBurstEngine.GetElementsForSkillchain(target.SkillchainState.LastFormedSkillchain);
                    ElementType scEl = elems.Length > 0 ? elems[0] : ElementType.Light;
                    AetherMagicArtEffect3DController.PlaySkillchainExplosionEffect(targetPos, Math.Max(1, target.SkillchainState.StepCount), scEl);
                }
            }
            _hud.RefreshAll();
        }

        public void TriggerArenaMagic(ElementType element)
        {
            var arena = Session.ArenaCombat;
            var target = arena?.Get(Session.ArenaSelectedTargetId) ?? arena?.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            Vector3 targetPos = ResolveArenaCombatantWorldPos(target?.UnitId);

            var res = Session.CastArenaLeaderMagic(element);
            if (!res.Ok) Session.Log(res.Message);
            else if (target != null)
                AetherMagicArtEffect3DController.PlayMagicBurstEffect(targetPos, element, element == ElementType.Lightning && target.InWater);
            _hud.RefreshAll();
        }

        public void SwapArenaGearSet(EquipsetContext ctx)
        {
            var res = Session.SwapArenaLeaderGearSet(ctx);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void TriggerArenaSneakTrick()
        {
            var res = Session.ActivateArenaSneakOrTrick(true, true);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void TriggerArenaUtsusemi()
        {
            var res = Session.CastArenaUtsusemi();
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void TriggerArenaJump(bool superJump)
        {
            var res = Session.ExecuteArenaJump(superJump);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void TriggerArenaKnockback()
        {
            var arena = Session.ArenaCombat;
            var target = arena?.Get(Session.ArenaSelectedTargetId) ?? arena?.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            var res = Session.ExecuteArenaLeaderKnockback();
            if (!res.Ok) Session.Log(res.Message);
            else if (target != null)
                AetherMagicArtEffect3DController.PlayCliffFallOrWallSlamEffect(ResolveArenaCombatantWorldPos(target.UnitId), isCliffFall: true);
            _hud.RefreshAll();
        }

        public void TriggerArenaRollback()
        {
            var res = Session.CastArenaRollbackOnSelf();
            if (!res.Ok) Session.Log(res.Message);
            else AetherMagicArtEffect3DController.PlayQuantumOracleEffect(ResolveArenaCombatantWorldPos(Session.ArenaLeaderUnitId), isRollback: true);
            _hud.RefreshAll();
        }

        public void TriggerArenaSlowStop()
        {
            var arena = Session.ArenaCombat;
            var target = arena?.Get(Session.ArenaSelectedTargetId) ?? arena?.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            var res = Session.CastArenaSlowOrStopOnTarget();
            if (!res.Ok) Session.Log(res.Message);
            else if (target != null)
                AetherMagicArtEffect3DController.PlayQuantumOracleEffect(ResolveArenaCombatantWorldPos(target.UnitId), isRollback: false);
            _hud.RefreshAll();
        }

        public void ToggleFreeRoamArenaPause()
        {
            Session.ToggleArenaPause();
            _hud.RefreshAll();
        }

        public void RetreatFromFreeRoamArena()
        {
            Session.RetreatFromFreeRoamArena();
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void AcceptSideQuest(string questId)
        {
            var res = Session.AcceptSideQuest(questId);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void TrackSideQuest(string questId)
        {
            var res = Session.TrackSideQuest(questId);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void ClaimSideQuest(string questId)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("comemoracao");
            var res = Session.ClaimSideQuest(questId);
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void SwitchUnitArcanaClass(string unitId, string arcanaClassId)
        {
            var res = Session.SwitchUnitArcanaClass(unitId, arcanaClassId);
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void ClaimDailyMission(string templateId)
        {
            var res = Session.ClaimDailyMission(templateId);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void ClaimDailyCompletionChest()
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("comemoracao");
            var res = Session.ClaimDailyCompletionChest();
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void TogglePvPBalancedRules()
        {
            PvPBalancedLevel10 = !PvPBalancedLevel10;
            _hud.RefreshAll();
        }

        public void StartPvPRankedBot()
        {
            var res = Session.StartPvPMatch(PvPModeType.RankedBotArena, PvPBalancedLevel10, null, null, 1, "Comandante Rival", Session.PvPProfile.EloRating + 20);
            if (res.Ok)
            {
                var first = Session.Combat.Units.Find(u => u.IsPlayerTeam);
                if (first != null) ActiveCombatUnitId = first.UnitId;
                _hud.ToggleTab(HudTab.None);
            }
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void StartPvPHotseat()
        {
            var res = Session.StartPvPMatch(PvPModeType.LocalHotseat, PvPBalancedLevel10, null, null, 1, "Jogador 2 (Local)", 1000);
            if (res.Ok)
            {
                var first = Session.Combat.Units.Find(u => u.IsPlayerTeam);
                if (first != null) ActiveCombatUnitId = first.UnitId;
                _hud.ToggleTab(HudTab.None);
            }
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void StartPvPOnline(string roomCode = "")
        {
            OnlineClient.JoinMatchmaking(roomCode, PvPBalancedLevel10);
            _hud.RefreshAll();
        }

        public void ForfeitPvP()
        {
            Session.ForfeitPvP();
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        // --- Hangar & Combate Orbital Autônomo (Marechal) ---
        public void BuildCombatShipInHangar(CombatShipRole role)
        {
            var res = Session.QueueBuildCombatShipInHangar(role);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void UpgradeShipInHangar(string shipId)
        {
            var res = Session.UpgradeHangarShip(shipId);
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void UpgradeHangarFloor()
        {
            var res = Session.UpgradeHangarFloor();
            Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void EquipPartOnHangarShip(string shipId, string itemId)
        {
            var res = Session.EquipHangarShipPart(shipId, itemId);
            if (!res.Ok) Session.Log(res.Message);
            _hud.RefreshAll();
        }

        public void ToggleMarshalShipAssignment(string shipId)
        {
            var res = Session.ToggleMarshalShip(shipId);
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void StartOrbitalSimulation3D()
        {
            var res = Session.StartOrbitalSimulation3D();
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void SkipOrbitalToResult()
        {
            var res = Session.SkipOrbitalToResult();
            if (!res.Ok) Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void ConfirmOrbitalLandingOrRetreat()
        {
            var res = Session.ConfirmOrbitalLandingOrRetreat();
            Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }
    }
}
