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
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.PvP;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Mounts;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using PlanetDiscover.Presentation.Input;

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
        public GameAudioManager AudioManager { get; private set; }
        public List<(string name, int elo, int wins, int losses)> CachedLeaderboard { get; } = new List<(string, int, int, int)>();

        private PixelArtGenerator _art;
        private HD2DCameraRig _cameraRig;
        private HD2DEnvironmentController _env;
        private PlanetSurfaceRenderer _surfaceRenderer;
        private OrbitalCombatRenderer _orbitalRenderer;
        private CosmicCombatHudOverlay _cosmicCombatHud;
        private SpaceFlightWorld3DController _spaceFlightWorld;
        private SpaceFlightHudOverlay _spaceFlightHud;
        private GameHUDController _hud;
        private PlanetConquestHudOverlay _conquestHud;
        private CutsceneVideoOverlayController _openingVideoOverlay;
        private KitchenCookingModalView _baseKitchenModal;
        private ShipEquipmentModalView _shipEquipModal;
        private bool _openingVideoInProgress;
        private bool _isTransitioningOutOfFrontend;
        private GameBgmTrack _lastAutoRequestedBgmTrack = GameBgmTrack.None;
        private bool _wasInFrontend;

        public bool IsBaseKitchenModalOpen => _baseKitchenModal != null && _baseKitchenModal.IsOpen;
        public bool IsMothershipEquipmentModalOpen => _shipEquipModal != null && _shipEquipModal.IsOpen;
        public Transform LiveHeroTransform => _surfaceRenderer != null && _surfaceRenderer.LiveHeroObject != null
            ? _surfaceRenderer.LiveHeroObject.transform
            : null;

        public bool IsAnyOverlayOrBuildMenuOpen
        {
            get
            {
                if (IsBaseBuildModeOpen || IsBaseKitchenModalOpen || IsMothershipEquipmentModalOpen) return true;
                if (_hud != null && (_hud.IsSystemsModalOpen || (_hud.PartnerAiPanel != null && _hud.PartnerAiPanel.IsOpen)))
                    return true;
                if (ExclusiveUI?.ThemeManager != null && ExclusiveUI.ThemeManager.ActivePanel != ExclusivePanelId.None)
                    return true;
                if (PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpen)
                    return true;
                return false;
            }
        }

        public bool TryGetNearbyInteractableWorldPosition(out Vector3 worldPos, out string label)
        {
            worldPos = Vector3.zero;
            label = "";
            if (Session == null || Session.CurrentMode != GameModeState.FarmAndExplore) return false;

            string planetId = Session.IsInChapter01KharDun
                ? "planet_khardun"
                : (Session.ActivePlanet != null ? Session.ActivePlanet.PlanetId : "planet_terra_verde");
            float heroWx = Session.HeroWorldX * PlanetSurfaceRenderer.TileScale;
            float heroWz = Session.HeroWorldZ * PlanetSurfaceRenderer.TileScale;
            var nearChest = TreasureChestCatalog.FindNearestUnopenedChest(planetId, Session.TreasureChests, heroWx, heroWz, 3.6f);
            if (nearChest != null)
            {
                float cy = _surfaceRenderer != null && Session.ActiveGrid != null
                    ? _surfaceRenderer.GetWorldSurfaceY(
                        Session.ActiveGrid,
                        Mathf.RoundToInt(nearChest.WorldX / PlanetSurfaceRenderer.TileScale),
                        Mathf.RoundToInt(nearChest.WorldZ / PlanetSurfaceRenderer.TileScale))
                    : nearChest.WorldY;
                worldPos = new Vector3(nearChest.WorldX, cy + WorldInteractPromptView.WorldHeightOffset, nearChest.WorldZ);
                label = !string.IsNullOrWhiteSpace(nearChest.DisplayName) ? nearChest.DisplayName : "Abrir Baú do Tesouro";
                return true;
            }

            if (!string.IsNullOrEmpty(NearbyBuildingId))
            {
                float by = _surfaceRenderer != null && Session.ActiveGrid != null
                    ? _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, NearbyBuildingTile.X, NearbyBuildingTile.Z)
                    : 0.45f;
                worldPos = PlanetSurfaceRenderer.TileToWorldPos(NearbyBuildingTile.X, NearbyBuildingTile.Z, by + WorldInteractPromptView.WorldHeightOffset + 0.55f);
                label = NearbyBuildingDisplayName;
                return true;
            }

            return false;
        }

        private Func<int, bool> _surfaceHotbarCaster;
        private Action<List<(string name, int elo, int wins, int losses)>> _leaderboardReceivedHandler;
        private Action<string> _spaceFlightToastHandler;
        private Action _sessionStateChangedHandler;
        private Action<string> _sessionLogAddedHandler;
        private Action<string, string> _potionBuffAppliedHandler;
        private Action<CombatUnitState, int> _unitLeveledUpHandler;

        private sealed class ArenaVoidSpecterVisualEntry
        {
            public int SpecterId;
            public Vector3 WorldPos;
            public ClonePathWorldEffectsController.VoidSpecterVisualHandle Visual;
        }

        private sealed class ArenaVoidSpecterBoltEntry
        {
            public string TargetUnitId;
            public Vector3 CurrentPos;
            public Vector3 LastTargetAimPos;
            public float TargetGroundY;
            public float AimHeightOffset;
            public bool IsOvercharge;
            public float ElapsedSeconds;
            public GameObject Vfx;
        }

        private readonly Dictionary<int, ArenaVoidSpecterVisualEntry> _arenaVoidSpecters = new Dictionary<int, ArenaVoidSpecterVisualEntry>(4);
        private readonly List<int> _arenaSpecterPruneIds = new List<int>(4);
        private readonly List<ArenaVoidSpecterBoltEntry> _arenaVoidBolts = new List<ArenaVoidSpecterBoltEntry>(12);
        private RealTimeTacticalCombatEngine _trackedArenaSpecterEngine;
        private int _lastArenaReportedSpecterCount;

        private float _moveCooldown;
        private float _clockUiTimer;
        private float _siegeEvaluationTimer;
        private const float SiegeEvaluationIntervalSeconds = 60f;
        private bool _dirtyVisual = true;
        private float _lastRawInputX;
        private float _lastRawInputZ;
        private Vector3 _heroMoveVelocity;
        private Vector3 _lastActualWorldVelocity;
        private bool _isHeroCrouching;
        private float _heroJumpOffsetY;
        private float _heroJumpVelocityY;
        private float _heroDodgeTimer;
        private float _heroDodgeCooldown;
        private Vector3 _heroDodgeDir;
        private float _lastStrideSpeedMult = 1.0f;
        private int _lootCollectedFrame = -1;
        private HeroMountRigController _heroMountRig;
        private GameObject _heroMountRigHost;
        private string _pendingTestMountId;
        private bool _pendingTestMountFlight;

        private GameObject ResolveActiveMountHostObject()
        {
            if (_surfaceRenderer == null) return null;
            if (_surfaceRenderer.LiveHeroObject != null)
                return _surfaceRenderer.LiveHeroObject;
            if (Session != null
                && Session.IsWhiteboxSandboxArena
                && Session.CurrentMode == GameModeState.FreeRoamArenaCombat
                && !string.IsNullOrEmpty(Session.ArenaLeaderUnitId))
            {
                return _surfaceRenderer.GetArenaCombatantObject(Session.ArenaLeaderUnitId);
            }
            return null;
        }

        private bool IsSurfaceMountAllowedNow()
        {
            if (Session == null) return false;
            if (ShouldSuppressPlanetaryWorldAndHud()) return false;
            if (Session.CurrentMode != GameModeState.FarmAndExplore && !Session.IsWhiteboxSandboxArena) return false;
            if (Session.IsInsideMotherShip) return false;
            if (!Session.IsWhiteboxSandboxArena
                && Session.IsInChapter01KharDun && Session.Chapter01 != null
                && Session.Chapter01.CurrentMap == Chapter01MapId.Map2_KharDunCavern)
                return false;
            if (PlanetDiscover.Presentation.SquadBattle.SquadBattleLauncher.IsActive) return false;
            if (IsBaseBuildModeOpen || IsBaseKitchenModalOpen || IsMothershipEquipmentModalOpen || MenuOpenState.BigMapOpen)
                return false;
            if (_hud != null && (_hud.IsSystemsModalOpen || (_hud.PartnerAiPanel != null && _hud.PartnerAiPanel.IsOpen)))
                return false;
            if (ExclusiveUI?.ThemeManager != null && ExclusiveUI.ThemeManager.ActivePanel != ExclusivePanelId.None)
                return false;
            return true;
        }

        private void SyncHeroMountRig(bool allowMount)
        {
            GameObject heroGo = ResolveActiveMountHostObject();
            if (!allowMount || Session == null || heroGo == null)
            {
                if (_heroMountRig != null)
                {
                    if (_heroMountRig.IsMounted)
                        _heroMountRig.ForceDismount();
                    if (_heroMountRig.enabled)
                        _heroMountRig.enabled = false;
                }
                else if (Session != null && Session.IsMounted)
                {
                    Session.SetMounted(false);
                }
                return;
            }

            if (_heroMountRig == null || _heroMountRigHost != heroGo)
            {
                _heroMountRigHost = heroGo;
                _heroMountRig = HeroMountRigController.AttachOrGet(heroGo, Session, "PlanetDiscover");
            }
            if (_heroMountRig != null && !_heroMountRig.enabled)
                _heroMountRig.enabled = true;
        }

        // Clique-para-andar fluido na superfície de Terra Nova (mesma experiência de Khar-Dûn e Vael-Mora)
        private readonly List<Vector2> _surfaceClickPath = new List<Vector2>(32);
        private int _surfaceClickPathIdx;
        private bool _hasSurfaceClickGoal;
        private Vector2 _surfaceClickGoalTile;
        private float _surfaceClickStuckTimer;
        public bool IsSurfaceClickMoving => _hasSurfaceClickGoal;

        public void ClearSurfaceClickMove()
        {
            _hasSurfaceClickGoal = false;
            _surfaceClickPath.Clear();
            _surfaceClickPathIdx = 0;
            _surfaceClickStuckTimer = 0f;
        }

        private void EnsureHeroOnWalkableSurfaceTile()
        {
            if (Session == null || Session.IsInChapter01KharDun || Session.ActiveGrid == null) return;
            if (TerraNovaLocomotionRules.IsFootprintWalkable(Session.ActiveGrid, Session.HeroWorldX, Session.HeroWorldZ))
                return;
            if (TerraNovaLocomotionRules.TryFindNearestWalkableTile(Session.ActiveGrid, Session.HeroWorldX, Session.HeroWorldZ, out float safeX, out float safeZ))
            {
                Session.HeroWorldX = safeX;
                Session.HeroWorldZ = safeZ;
                Session.HeroMapTile = new TileCoord(TerraNovaLocomotionRules.RoundTile(safeX), TerraNovaLocomotionRules.RoundTile(safeZ));
                _heroMoveVelocity = Vector3.zero;
                _lastActualWorldVelocity = Vector3.zero;
                ClearSurfaceClickMove();
            }
        }

        private static readonly string[] SeedCycle = { "seed_turnip", "seed_moonwheat", "seed_solarpepper", "seed_crystalberry" };

        /// <summary>
        /// Sinaliza que `PlanetDiscover.unity` está sendo recarregada após saída de outra cena
        /// (ex.: viagem planetária a partir de `Scene_MotherShip_Base`), preservando `SharedPhase1Session`.
        /// </summary>
        public static bool PendingCrossScenePlanetResume;
        public static bool PendingCrossSceneSpaceFlightLaunch;
        public static bool PendingCrossSceneOrbitalCombatLaunch;
        /// <summary>Planeta opcional para abrir o Briefing de Conquista Planetária RTS logo após retomar de Scene_MotherShip_Base.</summary>
        public static string PendingCrossSceneConquestPlanetId;
        /// <summary>
        /// Sinaliza que `PlanetDiscover.unity` está sendo carregada pelo botão MENU PRINCIPAL
        /// de outra cena: pula Idioma/Login e abre direto o Menu Principal com a conta ativa.
        /// </summary>
        public static bool PendingOpenMainMenuOnBoot;
        /// <summary>
        /// Suprime ticks de jogo e RefreshVisualsNow enquanto um save manual aguarda o OK no modal
        /// SaveLoadAlertModal, impedindo consumo prematuro de PendingRestoreSpaceFlightState e StepAndSync.
        /// </summary>
        public static bool SuppressWorldRefreshDuringManualSlotLoad;

        internal static CombatFeedbackStyle ClassifySpaceFlightToastStyle(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return CombatFeedbackStyle.SkillchainBurst;

            string lower = message.ToLowerInvariant();

            // 1. Avisos operacionais: sobrecarga, falta de munição/combustível, bloqueios, dicas e impactos
            if (lower.Contains("sobrecarga") || lower.Contains("overload")
                || lower.Contains("resfriamento") || lower.Contains("cooling down") || lower.Contains("cooldown")
                || lower.Contains("esgotado") || lower.Contains("depleted")
                || lower.Contains("insuficiente") || lower.Contains("insufficient")
                || lower.Contains("nenhuma mina") || lower.Contains("no active cosmic mines")
                || lower.Contains("segure [2]") || lower.Contains("hold [2]")
                || lower.Contains("aproxime-se") || lower.Contains("approach ")
                || lower.Contains("selado") || lower.Contains("sealed")
                || lower.Contains("bloquead") || lower.Contains("blocked")
                || lower.Contains("falh") || lower.Contains("fail")
                || lower.Contains("expirou") || lower.Contains("expiraram") || lower.Contains("expired")
                || lower.Contains("mina gravitacional detonada") || lower.Contains("gravity mine")
                || lower.Contains("colisão") || lower.Contains("collision")
                || lower.Contains("impacto físico") || lower.Contains("physical impact")
                || lower.Contains("aguarde ") || lower.Contains("wait ")
                || lower.Contains("não é possível") || lower.Contains("cannot ")
                || lower.Contains("sem combustível") || lower.Contains("out of fuel")
                || lower.Contains("em recarga"))
            {
                return CombatFeedbackStyle.NormalDamage;
            }

            // 2. Conquistas genuínas: recompensas, vitórias, desbloqueios, projetos e checkpoints concluídos
            bool isWarpExitComplete = lower.Contains("buraco de minhoca") || lower.Contains("wormhole");
            bool isDockPrompt = lower.Contains("para retornar e consolidar") || lower.Contains("to dock & consolidate");
            if (!isWarpExitComplete && !isDockPrompt && (
                lower.Contains("xp consolidado") || lower.Contains("xp consolidated")
                || lower.Contains("checkpoint salvo") || lower.Contains("checkpoint saved")
                || lower.Contains("progresso salvo") || lower.Contains("progress auto-saved")
                || lower.Contains("contrato concluído") || lower.Contains("contract complete")
                || lower.Contains("concluído!") || lower.Contains("concluída!") || lower.Contains("completed!")
                || lower.Contains("conquist") || lower.Contains("conquered")
                || lower.Contains("vitória") || lower.Contains("victory")
                || lower.Contains("desbloque") || lower.Contains("unlocked")
                || lower.Contains("recompensa") || lower.Contains("reward")
                || lower.Contains("projeto") || lower.Contains("blueprint")
                || lower.Contains("pó estelar") || lower.Contains("star dust")
                || lower.Contains("pó de cristal") || lower.Contains("crystal dust")
                || (lower.Contains("+") && (lower.Contains(" sob") || lower.Contains(" xp")))
                || lower.Contains("subiu de nível") || lower.Contains("level up")
                || lower.Contains("bestiário") || lower.Contains("bestiary")))
            {
                return CombatFeedbackStyle.AchievementToast;
            }

            // 3. Ações rotineiras de combate: disparos, minas, detonações, alvo travado, ordens de frota e abates
            if (lower.Contains("míssil") || lower.Contains("missile")
                || lower.Contains("disparado") || lower.Contains("launched")
                || lower.Contains("mina cósmica") || lower.Contains("cosmic mine")
                || lower.Contains("detonação") || lower.Contains("detonation")
                || lower.Contains("canhão laser") || lower.Contains("twin laser")
                || lower.Contains("abate confirmado") || lower.Contains("kill confirmed")
                || lower.Contains("alvo da armada") || lower.Contains("target locked")
                || lower.Contains("frota anu") || lower.Contains("anu fleet")
                || lower.Contains("escudo repulsor") || lower.Contains("repulsor shield")
                || lower.Contains("proteja a nave-mãe") || lower.Contains("protect the mothership")
                || lower.Contains("destruído!") || lower.Contains("destroyed!")
                || lower.Contains("prontos)") || lower.Contains("ready)"))
            {
                return CombatFeedbackStyle.CriticalDamage;
            }

            // 4. Informações de voo, habilidades, navegação e status (cartão cósmico discreto, não "CONQUISTA")
            return CombatFeedbackStyle.SkillchainBurst;
        }

        private void Start()
        {
            static void LogBootPhase(string label, System.Diagnostics.Stopwatch sw, ref long lastMs)
            {
                if (!Application.isPlaying || sw == null) return;
                long totalMs = sw.ElapsedMilliseconds;
                long deltaMs = totalMs - lastMs;
                lastMs = totalMs;
                Debug.Log($"[Boot] {label}: {deltaMs} ms (total {totalMs} ms)");
            }

            System.Diagnostics.Stopwatch bootSw = Application.isPlaying ? System.Diagnostics.Stopwatch.StartNew() : null;
            long bootLastMs = 0;

            bool openMainMenuOnBoot = PendingOpenMainMenuOnBoot;
            bool resumingFromOtherScene = !openMainMenuOnBoot && PendingCrossScenePlanetResume && KharDunSceneRuntimeController.SharedPhase1Session != null;
            bool deferHeavyBoot = Application.isPlaying && !resumingFromOtherScene;
            bool launchSpaceFlightOnResume = PendingCrossSceneSpaceFlightLaunch;
            bool skipSpaceFlightLaunchVideo = GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo;
            bool launchOrbitalCombatOnResume = PendingCrossSceneOrbitalCombatLaunch;
            string pendingConquestPlanetId = PendingCrossSceneConquestPlanetId;
            PendingOpenMainMenuOnBoot = false;
            PendingCrossScenePlanetResume = false;
            PendingCrossSceneSpaceFlightLaunch = false;
            PendingCrossSceneOrbitalCombatLaunch = false;
            PendingCrossSceneConquestPlanetId = null;
            GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
            SuppressWorldRefreshDuringManualSlotLoad = false;
            _lastAutoRequestedBgmTrack = GameBgmTrack.None;
            _wasInFrontend = false;

            Session = (resumingFromOtherScene || (openMainMenuOnBoot && KharDunSceneRuntimeController.SharedPhase1Session != null))
                ? KharDunSceneRuntimeController.SharedPhase1Session
                : new GameSession(7742);
            KharDunSceneRuntimeController.SharedPhase1Session = Session;
            MapTransitionLoadingController.OnBeforeFadeOut -= HandleLoadingBeforeFadeOut;
            MapTransitionLoadingController.OnBeforeFadeOut += HandleLoadingBeforeFadeOut;

            SaveRepo = !string.IsNullOrEmpty(LocalAccountDatabaseService.ActiveUserSaveDirectory)
                ? new LocalJsonSaveRepository(LocalAccountDatabaseService.ActiveUserSaveDirectory)
                : new LocalJsonSaveRepository();
            _art = new PixelArtGenerator();
            LogBootPhase("Session", bootSw, ref bootLastMs);

            OnlineClient = gameObject.AddComponent<PvPOnlineClient>();
            OnlineClient.Initialize(Session, SaveRepo);
            _leaderboardReceivedHandler = list =>
            {
                if (this == null) return;
                CachedLeaderboard.Clear();
                if (list != null) CachedLeaderboard.AddRange(list);
                _hud?.RefreshAll();
            };
            OnlineClient.OnLeaderboardReceived += _leaderboardReceivedHandler;
            LogBootPhase("OnlineClient", bootSw, ref bootLastMs);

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

            AudioManager = GameAudioManager.EnsureGlobal();
            GameAudioManager.EnsureAudioListener(_cameraRig != null ? _cameraRig.TargetCamera : Camera.main);
            AudioManager.PlayBgm(GameBgmTrack.Login, immediate: true);
            LogBootPhase("Audio", bootSw, ref bootLastMs);

            _surfaceRenderer = gameObject.AddComponent<PlanetSurfaceRenderer>();
            _surfaceRenderer.Initialize(_art);
            if (Application.isPlaying && !resumingFromOtherScene)
                _surfaceRenderer.SetWorldVisible(false);
            LogBootPhase("SurfaceRenderer", bootSw, ref bootLastMs);

            _orbitalRenderer = gameObject.AddComponent<OrbitalCombatRenderer>();
            _orbitalRenderer.Initialize(_art);
            LogBootPhase("OrbitalRenderer", bootSw, ref bootLastMs);

            _cosmicCombatHud = gameObject.AddComponent<CosmicCombatHudOverlay>();
            _cosmicCombatHud.Initialize(
                Session,
                msg => ExclusiveUI?.Feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast),
                ConfirmOrbitalLandingOrRetreat,
                deferBuild: deferHeavyBoot);
            LogBootPhase("CosmicCombatHud", bootSw, ref bootLastMs);

            _spaceFlightWorld = gameObject.AddComponent<SpaceFlightWorld3DController>();
            _spaceFlightWorld.Initialize(Session, _art, deferHeavyAssets: deferHeavyBoot);
            _spaceFlightToastHandler = msg =>
            {
                if (this == null) return;
                var style = ClassifySpaceFlightToastStyle(msg);
                float duration = style == CombatFeedbackStyle.AchievementToast ? 3.2f : 2.1f;
                ExclusiveUI?.Feedback?.ShowToast(msg, style, duration);
            };
            _spaceFlightWorld.OnToastMessage += _spaceFlightToastHandler;
            _spaceFlightWorld.OnRequestLandOrConquerPlanet += LandOrConquerFromSpaceFlight;
            _spaceFlightWorld.OnRequestPlanetaryConquestBattle += OpenPlanetaryConquestBriefing;
            _spaceFlightWorld.OnRequestReturnToMotherShip += HandleSpaceFlightReturnOrCloseMenu;
            LogBootPhase("SpaceFlightWorld", bootSw, ref bootLastMs);

            _hud = gameObject.AddComponent<GameHUDController>();
            _hud.Initialize(this, deferBuild: deferHeavyBoot);
            if (Application.isPlaying && !resumingFromOtherScene)
                _hud.SetGameplayHudVisible(false);
            LogBootPhase("HUD", bootSw, ref bootLastMs);

            _surfaceHotbarCaster = slotIndex =>
            {
                if (Session == null || IsAnyOverlayOrBuildMenuOpen) return false;
                TriggerActiveClassBarSlot(slotIndex);
                return true;
            };
            SkillHotbarInput.Register(_surfaceHotbarCaster);

            _conquestHud = gameObject.AddComponent<PlanetConquestHudOverlay>();
            _conquestHud.Initialize(
                Session,
                () => _surfaceRenderer != null ? _surfaceRenderer.MothershipController : null,
                onOpenBuildMode: OpenBaseBuildMode,
                onSummonMothership: TriggerMothershipConquestLandingHover,
                onCancelMothershipHover: () => _surfaceRenderer?.MothershipController?.CancelConquestHover(),
                onCollectTributes: CollectActivePlanetColonyTributes,
                onUpgradeColony: UpgradeActivePlanetColony,
                onReturnToMotherShip: ReturnToMotherShipScene,
                onLaunchConquestBattle: () => OpenPlanetaryConquestBriefing(Session?.ActivePlanet?.PlanetId),
                onDefendSiege: DefendActivePlanetColonySiege,
                onCancelColonyUpgrade: CancelActivePlanetColonyUpgrade,
                deferBuild: deferHeavyBoot);
            LogBootPhase("ConquestHud", bootSw, ref bootLastMs);

            if (_surfaceRenderer?.MothershipController != null)
                _surfaceRenderer.MothershipController.OnLandingMetamorphosisCompleted += HandleMothershipLandingMetamorphosisCompleted;
            Session.OnPlanetConquestCompleted += HandlePlanetConquestCompleted;

            ExclusiveUI = gameObject.AddComponent<ExclusiveUISuiteController>();
            ExclusiveUI.Initialize(this, deferHeavyBoot: deferHeavyBoot);
            if (ExclusiveUI.SplitCharacterModal != null)
            {
                ExclusiveUI.SplitCharacterModal.SetSession(Session);
                ExclusiveUI.SplitCharacterModal.SetMedicalBackpack(Session.MedicalBackpack);
            }
            if (ExclusiveUI.ChestLootModal != null)
            {
                ExclusiveUI.ChestLootModal.SetActiveHeroUnitProvider(() =>
                    Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null);
            }
            SplitCharacterModalPanel.OnUnitEquipmentChanged -= HandleModalUnitEquipmentChanged;
            SplitCharacterModalPanel.OnUnitEquipmentChanged += HandleModalUnitEquipmentChanged;
            LogBootPhase("ExclusiveUI", bootSw, ref bootLastMs);

            _spaceFlightHud = gameObject.AddComponent<SpaceFlightHudOverlay>();
            _spaceFlightHud.Initialize(
                Session,
                _spaceFlightWorld,
                HandleSpaceFlightReturnOrCloseMenu,
                onOpenShipMenu: ToggleMothershipEquipmentModal,
                onOpenSettings: () => ExclusiveUI?.SettingsModal?.Open(returnToMainMenu: false),
                uiTheme: ExclusiveUI?.ThemeManager,
                deferBuild: deferHeavyBoot);
            if (_spaceFlightWorld != null)
            {
                _spaceFlightWorld.OnAct1CutsceneStateChanged += HandleAct1CutsceneStateChanged;
                _spaceFlightWorld.OnFrontierSurfaceStateChanged += HandleFrontierSurfaceStateChanged;
            }
            LogBootPhase("SpaceFlightHud", bootSw, ref bootLastMs);

            Session.ConfigureSaveRepository(SaveRepo);
            Session.SetLanguage(GameSettingsManager.CurrentLanguage);
            ExclusiveUI.VoiceService?.SetSfxVolume(GameSettingsManager.SfxVolume);
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
            Session.OnInventoryOverloaded += HandleInventoryOverloaded;

            _sessionStateChangedHandler = () =>
            {
                if (this != null) _dirtyVisual = true;
            };
            _sessionLogAddedHandler = _ =>
            {
                if (this != null) _hud?.RefreshAll();
            };
            _potionBuffAppliedHandler = (unitId, vfxSkillId) =>
            {
                if (this == null) return;
                AudioManager?.PlaySfx(GameSfxKind.PotionDrink);
                if (_surfaceRenderer == null || Session == null) return;
                float hy = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveCombatOrSurfaceGrid, Session.HeroMapTile.X, Session.HeroMapTile.Z);
                Vector3 pos = PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, hy);
                _surfaceRenderer.PlayUnitSkillChoreography(unitId, vfxSkillId, pos);
            };
            _unitLeveledUpHandler = (_, __) =>
            {
                if (this != null) AudioManager?.PlaySfx(GameSfxKind.LevelUp);
            };
            Session.OnStateChanged += _sessionStateChangedHandler;
            Session.OnLogAdded += _sessionLogAddedHandler;
            Session.OnPotionBuffApplied += _potionBuffAppliedHandler;
            Session.OnUnitLeveledUp += _unitLeveledUpHandler;
            Session.OnSuperChestDropped += HandleSuperChestDropped;
            Session.OnArenaVictoryReady += HandleArenaVictoryReady;
            Session.DropCombatLootToWorldGround = true;
            Session.OnWorldMonsterLootDropped += HandleWorldMonsterLootDropped;
            Session.OnPlayerRespawnedFromDeath += HandlePlayerRespawnedFromDeath;
            Session.OnSurvivalWarning += HandleSurvivalWarning;
            Session.OnSurvivalGameOver += HandleSurvivalGameOver;

            EnsureHeroOnWalkableSurfaceTile();
            float startHy = _surfaceRenderer != null && Session.ActiveGrid != null
                ? _surfaceRenderer.SampleLiveSurfaceY(Session.ActiveGrid, Session.HeroWorldX, Session.HeroWorldZ)
                : TerraNovaLocomotionRules.HeightStepMeters;
            _cameraRig.SnapToFocus(PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, startHy));

            // Fluxo limpo de apresentação & produto final:
            // Em PlayMode, NUNCA cai direto na Base Terra Nova nem exibe a HUD de gameplay!
            // 0º: Seleção de Idioma na abertura → Vídeo de Abertura 1080p vinculado ao idioma selecionado
            // 1º: Apresentação do Jogo + Tela de Login/Cadastro (Login + Senha vinculados ao BD da conta)
            // 2º: Menu Principal → Criação do Herói → Prólogo → Fase 1 (Scene_KharDun_CenarioA) → Nave-Mãe!
            if (Application.isPlaying && ExclusiveUI?.ThemeManager != null && !resumingFromOtherScene)
            {
                _hud?.SetGameplayHudVisible(false);
                // CRÍTICO: NUNCA chamar _surfaceRenderer.gameObject.SetActive(false) — _surfaceRenderer está no GameRoot!
                _surfaceRenderer?.SetWorldVisible(false);
                BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(true);
                var mainCam = Camera.main;
                if (mainCam != null)
                {
                    mainCam.clearFlags = CameraClearFlags.SolidColor;
                    mainCam.backgroundColor = new Color(0.031f, 0.031f, 0.027f, 1f);
                }

                if (openMainMenuOnBoot)
                {
                    Time.timeScale = 1f;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    AudioManager?.PlayBgm(GameBgmTrack.MainMenu);
                    ExclusiveUI.LoginAndMenu?.SyncActiveAccountForMainMenu();
                    ExclusiveUI.LoginAndMenu?.RefreshContinueButtonAvailability(Session.HasAnySavedGame());
                    ExclusiveUI.ThemeManager.OpenExclusive(ExclusivePanelId.MainMenu);
                }
                else
                {
                    AudioManager?.PlayBgm(GameBgmTrack.Login);
                    ExclusiveUI.LoginAndMenu?.RefreshContinueButtonAvailability(false);

                    bool bypassStartupLanguageGate = Application.isBatchMode
                                                     || LoginAndMainMenuPanel.ForceOpenLoginScreenOnNextBoot
                                                     || TestAutoLogin.TryGetCredentials(out _, out _, out _);
                    if (!bypassStartupLanguageGate && ExclusiveUI.StartupLanguage != null)
                        ExclusiveUI.StartupLanguage.Open();
                    else
                        ExclusiveUI.ThemeManager.OpenExclusive(ExclusivePanelId.Login);
                }
                LogBootPhase("OpenFrontend", bootSw, ref bootLastMs);
            }
            else
            {
                if (resumingFromOtherScene && Application.isPlaying)
                {
                    if (launchOrbitalCombatOnResume || Session.CurrentMode == GameModeState.OrbitalCombat)
                    {
                        Session.CurrentMode = GameModeState.OrbitalCombat;
                        _hud?.SetGameplayHudVisible(false);
                        _surfaceRenderer?.SetWorldVisible(false);
                        _conquestHud?.SetVisible(false);
                    }
                    else if (launchSpaceFlightOnResume || Session.CurrentMode == GameModeState.SpaceFlight3D)
                    {
                        Session.CurrentMode = GameModeState.SpaceFlight3D;
                        _hud?.SetGameplayHudVisible(false);
                        _surfaceRenderer?.SetWorldVisible(false);
                        _conquestHud?.SetVisible(false);
                        PlanetDiscover.Presentation.SquadBattle.SquadBattleLauncher.TryRefreshConquestStateFromBackend(Session);
                        Session.EvaluatePeriodicColonySieges();
                        if (skipSpaceFlightLaunchVideo)
                        {
                            _pendingSpaceFlightLaunchVideo = false;
                            _spaceFlightLaunchVideoInProgress = false;
                            _openStarMapAfterSpaceFlightVideo = false;
                            UIInputBlocker.SetModalOpen("SpaceFlightLaunchVideo", false);
                        }
                        else if (launchSpaceFlightOnResume)
                        {
                            ArmSpaceFlightLaunchVideo();
                        }
                    }
                    else
                    {
                        bool launchTerraNovaConquestDirectly = false;
                        if (!string.IsNullOrWhiteSpace(pendingConquestPlanetId)
                            && TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(pendingConquestPlanetId))
                        {
                            Session.PlanetConquest?.EnsureInitializedForGalaxy(Session.Galaxy);
                            var pendingTnNode = Session.Galaxy?.GetPlanet(TerraNovaOrbitalEntryRules.TerraNovaPlanetId);
                            var pendingTnRec = Session.PlanetConquest != null && pendingTnNode != null
                                ? Session.PlanetConquest.GetOrCreateRecord(pendingTnNode)
                                : Session.PlanetConquest?.GetRecord(TerraNovaOrbitalEntryRules.TerraNovaPlanetId);
                            launchTerraNovaConquestDirectly = pendingTnRec != null
                                ? (!pendingTnRec.GroundBattleWon && !pendingTnRec.IsConquered)
                                : Session.ShouldLaunchTerraNovaConquestFirst();
                        }

                        if (launchTerraNovaConquestDirectly)
                        {
                            _hud?.SetGameplayHudVisible(false);
                            _surfaceRenderer?.SetWorldVisible(false);
                            _conquestHud?.SetVisible(false);
                            LandOrConquerFromSpaceFlight(pendingConquestPlanetId);
                            if (PlanetDiscover.Presentation.SquadBattle.SquadBattleLauncher.IsActive)
                                return;
                            if (Session.CurrentMode != GameModeState.SpaceFlight3D && Session.CurrentMode != GameModeState.OrbitalCombat)
                            {
                                _hud?.SetGameplayHudVisible(true);
                                _surfaceRenderer?.SetWorldVisible(true);
                                _surfaceRenderer?.MothershipController?.ConfigureConquestMode(Session.IsActivePlanetConquered);
                                _conquestHud?.SetVisible(Session.CurrentMode == GameModeState.FarmAndExplore && !Session.IsInChapter01KharDun);
                            }
                        }
                        else
                        {
                            _hud?.SetGameplayHudVisible(true);
                            _surfaceRenderer?.SetWorldVisible(true);
                            _surfaceRenderer?.MothershipController?.ConfigureConquestMode(Session.IsActivePlanetConquered);
                            _conquestHud?.SetVisible(Session.CurrentMode == GameModeState.FarmAndExplore && !Session.IsInChapter01KharDun);
                            Session.EvaluatePeriodicColonySieges();
                            if (Session.ConsumePendingRestoreExactSavedPose())
                            {
                                string activePid = Session.ActivePlanet?.PlanetId ?? "planet_terra_verde";
                                var nearDisc = Session.CheckpointVault?.FindNearestActiveDisc(activePid, new CosmicVec3(Session.HeroWorldX, 0f, Session.HeroWorldZ));
                                if (nearDisc != null)
                                    _activeTerraNovaAutoCheckpointDiscId = nearDisc.DiscId;
                            }
                            if (!string.IsNullOrWhiteSpace(pendingConquestPlanetId))
                                OpenPlanetaryConquestBriefing(pendingConquestPlanetId);
                        }
                    }
                }
                RefreshVisualsNow();
                _hud?.RefreshAll();
                ExclusiveUI?.LoginAndMenu?.RefreshContinueButtonAvailability(Session.HasAnySavedGame());
            }
        }

        public const string FirstLaunchOpeningVideoSeenPrefKey = "PD_FirstLaunchOpeningVideoSeen_v1";
        private bool _watchedOpeningVideoThisSession;

        public static bool HasWatchedFirstLaunchOpeningVideo()
        {
            return PlayerPrefs.GetInt(FirstLaunchOpeningVideoSeenPrefKey, 0) == 1;
        }

        public static void MarkFirstLaunchOpeningVideoWatched()
        {
            PlayerPrefs.SetInt(FirstLaunchOpeningVideoSeenPrefKey, 1);
            PlayerPrefs.Save();
        }

        public static void ResetFirstLaunchOpeningVideoFlagForTests()
        {
            PlayerPrefs.DeleteKey(FirstLaunchOpeningVideoSeenPrefKey);
        }

        /// <summary>
        /// Regra da 1ª vez que o jogador acessa o jogo:
        /// na primeira execução, toca automaticamente o vídeo de abertura (PT-BR apenas para BR; EN para todos os demais idiomas).
        /// Em acessos seguintes, segue direto ao Login.
        /// </summary>
        public static bool ShouldPlayFirstLaunchOpeningVideo(bool alreadyWatched, bool isPlaying, bool isBatchMode)
        {
            return !alreadyWatched && isPlaying && !isBatchMode;
        }

        public void OnStartupLanguageConfirmed(GameLanguage selectedLanguage)
        {
            GameSettingsManager.SetLanguage(selectedLanguage);
            Session?.SetLanguage(selectedLanguage);
            RuntimeEnglishTextTranslator.EnsureGlobal();
            RuntimeEnglishTextTranslator.ApplyNow(selectedLanguage);

            if (ShouldPlayFirstLaunchOpeningVideo(HasWatchedFirstLaunchOpeningVideo(), Application.isPlaying, Application.isBatchMode))
            {
                MarkFirstLaunchOpeningVideoWatched();
                _watchedOpeningVideoThisSession = true;
                _openingVideoInProgress = true;
                ExclusiveUI?.ThemeManager?.CloseAll();
                BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(true);
                AudioManager?.PlayBgm(GameBgmTrack.None, immediate: true);
                AudioManager?.SetBgmSuspended(true);

                if (_openingVideoOverlay == null)
                    _openingVideoOverlay = GetComponent<CutsceneVideoOverlayController>() ?? gameObject.AddComponent<CutsceneVideoOverlayController>();

                _openingVideoOverlay.TryPlayOpeningVideo(
                    selectedLanguage,
                    _ => FinishOpeningSequenceAndOpenLogin(),
                    hideHud: true);
                return;
            }

            FinishOpeningSequenceAndOpenLogin();
        }

        private void FinishOpeningSequenceAndOpenLogin()
        {
            _openingVideoInProgress = false;
            BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(false);
            AudioManager?.SetBgmSuspended(false);
            AudioManager?.PlayBgm(GameBgmTrack.Login);
            ExclusiveUI?.ThemeManager?.OpenExclusive(ExclusivePanelId.Login);
        }

        /// <summary>
        /// Prólogo 100% vídeo (sem tela de conversa, sem botões de texto e sem BGM):
        /// Começo (Criação do Herói) → Vídeo do Prólogo → Cena da Nave Caída em Khar-Dûn (`Scene_KharDun_CenarioA`) → Tutorial.
        /// Se o jogador acabou de assistir ao vídeo de abertura na 1ª entrada desta sessão, segue direto para Khar-Dûn sem repetir!
        /// </summary>
        public void PlayPrologueVideoAndStartChapter01()
        {
            _openingVideoInProgress = true;
            _isTransitioningOutOfFrontend = true;
            _hud?.SetGameplayHudVisible(false);
            _surfaceRenderer?.SetWorldVisible(false);
            BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(true);
            VoiceLineService.Instance?.Stop();
            ExclusiveUI?.ThemeManager?.CloseAll();

            // Prólogo não tem música BGM — apenas o áudio nativo do vídeo.
            AudioManager?.PlayBgm(GameBgmTrack.None, immediate: true);
            AudioManager?.SetBgmSuspended(true);

            if (!Application.isPlaying || _watchedOpeningVideoThisSession)
            {
                FinishPrologueVideoAndStartChapter01();
                return;
            }

            MarkFirstLaunchOpeningVideoWatched();
            _watchedOpeningVideoThisSession = true;

            if (_openingVideoOverlay == null)
                _openingVideoOverlay = GetComponent<CutsceneVideoOverlayController>() ?? gameObject.AddComponent<CutsceneVideoOverlayController>();

            _openingVideoOverlay.TryPlayOpeningVideo(
                GameSettingsManager.CurrentLanguage,
                _ => FinishPrologueVideoAndStartChapter01(),
                hideHud: true);
        }

        private void FinishPrologueVideoAndStartChapter01()
        {
            _openingVideoInProgress = false;
            // Mantém _isTransitioningOutOfFrontend = true e a Base Terra Nova + HUD ocultos até Scene_KharDun_CenarioA carregar!
            _isTransitioningOutOfFrontend = true;
            _hud?.SetGameplayHudVisible(false);
            _surfaceRenderer?.SetWorldVisible(false);
            BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(true);
            // Mantém a BGM do menu desligada durante a carga da cena; Scene_KharDun_CenarioA inicia a trilha do deserto.
            AudioManager?.PlayBgm(GameBgmTrack.None, immediate: true);
            AudioManager?.SetBgmSuspended(false);
            CompletePrologueAndStartChapter01();
        }

        private void HandleSuperChestDropped(TreasureChestWorldNode droppedChest)
        {
            if (droppedChest == null) return;
            ExclusiveUI?.Feedback?.ShowToast(
                $"SUPER BAÚ DO TESOURO DROPADO ({droppedChest.SourceEnemyName})! Clique no baú brilhante para abrir (3× raridade)!",
                CombatFeedbackStyle.AchievementToast,
                4.2f);
            _dirtyVisual = true;
        }

        void HandlePlayerRespawnedFromDeath(string status)
        {
            // Khar-Dûn já dispara o overlay em OnHeroDefeated (antes do restore). Aqui cobre morte tática / exploração.
            if (TimeLoopRewindOverlay.IsPlaying) return;
            string lore = Session != null
                ? LocalizationCatalog.Get("checkpoint.rewind.line", Session.ActiveLanguage)
                : LocalizationCatalog.Get("checkpoint.rewind.line");
            TimeLoopRewindOverlay.Play(lore);
        }

        private void HandleSurvivalWarning(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            ExclusiveUI?.Feedback?.ShowToast(message, CombatFeedbackStyle.NormalDamage, 3.2f);
        }

        private void HandleSurvivalGameOver(string reason)
        {
            if (Session == null || TimeLoopRewindOverlay.IsPlaying) return;
            string lore = string.IsNullOrWhiteSpace(reason)
                ? "GAME OVER — Fome e Sede esgotadas! Retornando ao último Checkpoint..."
                : reason;

            void Restore()
            {
                Session.TryRewindToLastCheckpoint(out _);
                RefreshVisualsNow();
                _hud?.RefreshAll();
            }

            if (Application.isPlaying)
                TimeLoopRewindOverlay.Play(lore, midRestore: Restore);
            else
                Restore();

            ExclusiveUI?.Feedback?.ShowToast(lore, CombatFeedbackStyle.NormalDamage, 4.0f);
        }

        private void ShowPlanetLootToast(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            ExclusiveUI?.Feedback?.ShowToast(message, CombatFeedbackStyle.NormalDamage, 3.0f);
        }

        private void HandleWorldMonsterLootDropped(int sobAmount, List<PlanetDiscover.Core.Monsters.RolledDropResult> drops)
        {
            if (Session == null) return;
            if (sobAmount <= 0 && (drops == null || drops.Count == 0)) return;
            float hy = _surfaceRenderer != null
                ? _surfaceRenderer.GetWorldSurfaceY(Session.ActiveCombatOrSurfaceGrid, Session.HeroMapTile.X, Session.HeroMapTile.Z)
                : 0f;
            Vector3 origin = PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, hy);
            var lootMgr = WorldLootDropManager.EnsureForScene(gameObject.scene);
            lootMgr.SpawnMonsterLootDrops(
                origin,
                sobAmount,
                drops,
                groundYSampler: (pt, defY) =>
                {
                    if (_surfaceRenderer != null && Session.ActiveCombatOrSurfaceGrid != null)
                    {
                        int tx = Mathf.RoundToInt(pt.x / PlanetSurfaceRenderer.TileScale);
                        int tz = Mathf.RoundToInt(pt.z / PlanetSurfaceRenderer.TileScale);
                        return _surfaceRenderer.GetWorldSurfaceY(Session.ActiveCombatOrSurfaceGrid, tx, tz);
                    }
                    return defY;
                });
        }

        private void HandleArenaVictoryReady(BattleEndRewards rewards, bool superChestDropped)
        {
            if (rewards == null)
            {
                ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
                Session?.ConfirmArenaVictoryAndReturn();
                _dirtyVisual = true;
                RefreshVisualsNow();
                _hud?.RefreshAll();
                return;
            }

            if (ExclusiveUI?.CombatPanels != null)
            {
                ExclusiveUI.CombatPanels.ShowVictoryRewards(rewards, onContinue: () =>
                {
                    ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
                    Session?.ConfirmArenaVictoryAndReturn();
                    _dirtyVisual = true;
                    RefreshVisualsNow();
                    _hud?.RefreshAll();
                });
                if (superChestDropped)
                {
                    ExclusiveUI.Feedback?.ShowToast(
                        "VITÓRIA + SUPER BAÚ DO TESOURO (3× CHANCE DE DROPS RAROS)!",
                        CombatFeedbackStyle.AchievementToast,
                        4.0f);
                }
            }
            else
            {
                ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
                Session?.ConfirmArenaVictoryAndReturn();
                _dirtyVisual = true;
                RefreshVisualsNow();
                _hud?.RefreshAll();
            }
        }

        public void OpenCombatLogicSettings()
        {
            ExclusiveUI?.SettingsModal?.OpenCombatLogic(returnToMainMenu: false);
        }

        public bool ClickArenaMonsterById(string enemyUnitId)
        {
            if (Session == null || Session.CurrentMode != GameModeState.FreeRoamArenaCombat || Session.ArenaCombat == null)
                return false;
            var res = Session.EngageArenaTarget(enemyUnitId);
            if (!res.Ok) return false;
            _hud?.RefreshAll();
            return true;
        }

        public void PrepareReturnToMainMenuInPlace()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _isTransitioningOutOfFrontend = false;
            _pendingSpaceFlightLaunchVideo = false;
            _spaceFlightLaunchVideoInProgress = false;
            _openStarMapAfterSpaceFlightVideo = false;
            _pendingTestMountId = null;
            _pendingTestMountFlight = false;
            PendingCrossScenePlanetResume = false;
            PendingCrossSceneSpaceFlightLaunch = false;
            PendingCrossSceneOrbitalCombatLaunch = false;
            PendingCrossSceneConquestPlanetId = null;
            GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
            SuppressWorldRefreshDuringManualSlotLoad = false;
            UIInputBlocker.SetModalOpen("SpaceFlightLaunchVideo", false);
            InvulnerabilityGuard.ClearSceneScopedOwners();
            ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
            ClearSurfaceClickMove();
            _hud?.SetGameplayHudVisible(false);
            _conquestHud?.SetVisible(false);
            _spaceFlightHud?.SetVisible(false);
            _cosmicCombatHud?.SetVisible(false);
            _surfaceRenderer?.SetWorldVisible(false);
            BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(true);
            GlobalOnlineChatOverlay.Instance?.SetExternallySuppressed(true);
            _lastAutoRequestedBgmTrack = GameBgmTrack.None;
            AudioManager?.PlayBgm(GameBgmTrack.MainMenu);
        }

        public bool ShouldSuppressPlanetaryWorldAndHud()
        {
            if (_openingVideoInProgress || _isTransitioningOutOfFrontend || CutsceneVideoOverlayController.AnyPlaying
                || _pendingSpaceFlightLaunchVideo || _spaceFlightLaunchVideoInProgress)
                return true;
            if (ExclusiveUI?.MapLoading != null && ExclusiveUI.MapLoading.IsTransitioning)
                return true;
            if (ExclusiveUI?.ThemeManager != null)
            {
                var activePanel = ExclusiveUI.ThemeManager.ActivePanel;
                if (activePanel == ExclusivePanelId.LanguageSelection ||
                    activePanel == ExclusivePanelId.Login ||
                    activePanel == ExclusivePanelId.MainMenu ||
                    activePanel == ExclusivePanelId.MountShowcase ||
                    activePanel == ExclusivePanelId.HeroCreation ||
                    activePanel == ExclusivePanelId.PrologueIntro ||
                    (activePanel == ExclusivePanelId.Settings &&
                     _surfaceRenderer != null && !_surfaceRenderer.IsWorldVisible))
                    return true;
            }
            return false;
        }

        private void Update()
        {
            if (Session == null) return;
            if (SuppressWorldRefreshDuringManualSlotLoad) return;

            if (_pendingSpaceFlightLaunchVideo && Session.CurrentMode == GameModeState.SpaceFlight3D)
            {
                bool loadingStillActive = MapTransitionLoadingController.IsAnyTransitioning
                    || (ExclusiveUI?.MapLoading != null && ExclusiveUI.MapLoading.IsTransitioning);
                if (!loadingStillActive)
                    TryStartPendingSpaceFlightLaunchVideo();
            }

            // Durante Seleção de Idioma, Vídeo de Abertura, Apresentação/Login, Menu Principal, Criação do Herói,
            // Prólogo, Vídeo de Saída da Nave-Mãe e transições de cena (MapLoading / LoadScene):
            // mantém Base Terra Nova, HUD de gameplay e Rádio 100% ocultos e bloqueia cliques no mundo 3D!
            bool inFrontend = ShouldSuppressPlanetaryWorldAndHud();
            if (inFrontend != _wasInFrontend)
            {
                _wasInFrontend = inFrontend;
                _lastAutoRequestedBgmTrack = GameBgmTrack.None;
            }
            BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(inFrontend);
            GlobalOnlineChatOverlay.Instance?.SetExternallySuppressed(inFrontend);
            if (inFrontend)
            {
                SyncHeroMountRig(false);
                ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
                _hud?.SetGameplayHudVisible(false);
                _conquestHud?.SetVisible(false);
                _spaceFlightHud?.SetVisible(false);
                _cosmicCombatHud?.SetVisible(false);
                ClearSurfaceClickMove();
                if (_surfaceRenderer != null && _surfaceRenderer.IsWorldVisible)
                    _surfaceRenderer.SetWorldVisible(false);
                bool loadingOrLeavingFrontend = _isTransitioningOutOfFrontend
                    || _pendingSpaceFlightLaunchVideo
                    || _spaceFlightLaunchVideoInProgress
                    || MapTransitionLoadingController.IsAnyTransitioning
                    || (ExclusiveUI?.MapLoading != null && ExclusiveUI.MapLoading.IsTransitioning);
                if (AudioManager != null && !_openingVideoInProgress && !CutsceneVideoOverlayController.AnyPlaying && !loadingOrLeavingFrontend)
                {
                    var activePanel = ExclusiveUI?.ThemeManager != null
                        ? ExclusiveUI.ThemeManager.ActivePanel
                        : ExclusivePanelId.None;
                    GameBgmTrack frontendTrack = activePanel == ExclusivePanelId.PrologueIntro
                        ? GameBgmTrack.None
                        : (activePanel == ExclusivePanelId.LanguageSelection || activePanel == ExclusivePanelId.Login)
                            ? GameBgmTrack.Login
                            : GameBgmTrack.MainMenu;
                    if (frontendTrack != _lastAutoRequestedBgmTrack
                        || ((!AudioManager.IsManualTrackOverrideActive || frontendTrack == GameBgmTrack.None)
                            && AudioManager.CurrentBgm != frontendTrack))
                    {
                        _lastAutoRequestedBgmTrack = frontendTrack;
                        AudioManager.PlayBgm(frontendTrack);
                    }
                }
                return;
            }
            if (Application.isPlaying && GlobalOnlineChatOverlay.Instance == null)
                GlobalOnlineChatOverlay.EnsureActive(Session);
            bool wantsPlanetarySurface = Session.CurrentMode != GameModeState.OrbitalCombat &&
                                         Session.CurrentMode != GameModeState.SpaceFlight3D;
            if (Application.isPlaying && wantsPlanetarySurface && _surfaceRenderer != null && !_surfaceRenderer.IsWorldVisible)
            {
                _surfaceRenderer.SetWorldVisible(true);
                _dirtyVisual = true;
            }
            if (Application.isPlaying && wantsPlanetarySurface && _hud != null && !_hud.IsGameplayHudVisible)
                _hud.SetGameplayHudVisible(true);

            bool showConquestHudNow = wantsPlanetarySurface
                                      && Session.CurrentMode == GameModeState.FarmAndExplore
                                      && !Session.IsInChapter01KharDun
                                      && !IsAnyOverlayOrBuildMenuOpen
                                      && !MenuOpenState.BigMapOpen;
            _conquestHud?.SetVisible(showConquestHudNow);

            SyncHeroMountRig(IsSurfaceMountAllowedNow());
            TryApplyPendingTestMount();
            HandleKeyboardShortcuts();
            HandleHeroMovement(Time.deltaTime);
            TickTerraNovaCheckpointProximityAutoSave();
            HandleMouseHoverAndClick();

            Session.Tick(Time.deltaTime);

            _clockUiTimer += Time.deltaTime;
            if (_clockUiTimer >= 1.0f)
            {
                _clockUiTimer = 0f;
                _hud.RefreshAll();
            }

            _siegeEvaluationTimer += Time.deltaTime;
            if (_siegeEvaluationTimer >= SiegeEvaluationIntervalSeconds)
            {
                _siegeEvaluationTimer = 0f;
                if (Session.EvaluatePeriodicColonySieges() > 0)
                {
                    _conquestHud?.RefreshNow(force: true);
                    _hud?.RefreshAll();
                }
            }

            bool eclipse = Session.Events.CurrentEvent?.EventType == SpecialEventType.SolarEclipse;
            bool inDarkCavern = Session.IsInChapter01KharDun && Session.Chapter01 != null &&
                                Session.Chapter01.CurrentMap == PlanetDiscover.Core.Story.Chapter01MapId.Map2_KharDunCavern;
            Vector3 heroLightFocus;
            if (Session.CurrentMode == GameModeState.FreeRoamArenaCombat && Session.ArenaCombat != null)
            {
                var arenaLeader = Session.ArenaCombat.Get(Session.ArenaLeaderUnitId);
                if (arenaLeader != null)
                {
                    float baseY = Session.IsWhiteboxSandboxArena
                        ? 0f
                        : _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, Mathf.RoundToInt(arenaLeader.PositionX), Mathf.RoundToInt(arenaLeader.PositionZ));
                    heroLightFocus = PlanetSurfaceRenderer.TileToWorldPos(arenaLeader.PositionX, arenaLeader.PositionZ, baseY + arenaLeader.ElevationY * 0.65f);
                }
                else
                {
                    heroLightFocus = PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, 0f);
                }
            }
            else if (Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena)
            {
                var activeUnit = Session.Combat.Units.Find(u => u.UnitId == ActiveCombatUnitId && u.IsAlive)
                                 ?? Session.Combat.Units.Find(u => u.IsAlive);
                if (activeUnit != null)
                {
                    float fy = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveCombatOrSurfaceGrid, activeUnit.Position.X, activeUnit.Position.Z);
                    heroLightFocus = PlanetSurfaceRenderer.TileToWorldPos(activeUnit.Position.X, activeUnit.Position.Z, fy);
                }
                else
                {
                    heroLightFocus = PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, 0f);
                }
            }
            else
            {
                float hy = (Session.IsInChapter01KharDun && Session.Chapter01 != null)
                    ? Session.Chapter01.SampleFloorY(Session.HeroWorldX * PlanetSurfaceRenderer.TileScale, Session.HeroWorldZ * PlanetSurfaceRenderer.TileScale)
                    : _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, Session.HeroMapTile.X, Session.HeroMapTile.Z);
                heroLightFocus = PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, hy);
            }

            bool isOutdoorPlanetSurfaceMode =
                Session.CurrentMode == GameModeState.FarmAndExplore
                || Session.CurrentMode == GameModeState.TacticalCombat
                || Session.CurrentMode == GameModeState.PvPArena
                || Session.CurrentMode == GameModeState.FreeRoamArenaCombat;
            var activeWaterCtrl = _surfaceRenderer != null ? _surfaceRenderer.GetComponent<RealisticWaterInteractionController>() : null;
            bool heroInPlanetWater = activeWaterCtrl != null && activeWaterCtrl.IsHeroInWater;

            _env.UpdateAtmosphere(
                Session.Clock.NormalizedTimeOfDay,
                Session.ActivePlanet.Biome,
                Session.CurrentMode == GameModeState.StarMap,
                eclipse,
                Session.IsWhiteboxSandboxArena,
                isDarkCavern: inDarkCavern,
                planetId: Session.ActivePlanet?.PlanetId,
                heroFocusWorldPos: heroLightFocus,
                allowDynamicWeather: isOutdoorPlanetSurfaceMode,
                standingInWater: heroInPlanetWater);

            if (Session.CurrentMode == GameModeState.FarmAndExplore)
            {
                var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
                if (lootMgr != null)
                {
                    Transform heroCollectTr = _surfaceRenderer != null && _surfaceRenderer.LiveHeroObject != null
                        ? _surfaceRenderer.LiveHeroObject.transform
                        : null;
                    lootMgr.TickSobAutoMagnet(heroLightFocus, heroCollectTr, Session, ShowPlanetLootToast);
                    if (!PlanetDiscover.Presentation.Input.UIInputBlocker.AreConfirmKeysBlocked
                        && DesktopInputRouter.WasInteractOrConfirmPressed())
                    {
                        if (lootMgr.TryCollectNearest(heroLightFocus, heroCollectTr, Session, ShowPlanetLootToast))
                            _lootCollectedFrame = Time.frameCount;
                    }
                }
            }

            if (Session.ArenaCombat != null && isOutdoorPlanetSurfaceMode)
            {
                Session.ArenaCombat.CurrentWeather = PlanetDiscover.Core.World.WorldWeatherCombatContext.IsRaining
                    ? PlanetDiscover.Core.Combat.FFXI.ArenaWeatherKind.Rain
                    : PlanetDiscover.Core.Combat.FFXI.ArenaWeatherKind.Clear;
            }

            // Crossfade automático de BGM conforme a zona/estado (Login, Menu, Planetas, Caverna, Combate, Chefe, Exploração & Combate Espacial)
            if (AudioManager != null)
            {
                GameBgmTrack targetTrack;
                if (ExclusiveUI?.ThemeManager != null &&
                    ExclusiveUI.ThemeManager.ActivePanel == ExclusivePanelId.PrologueIntro)
                {
                    targetTrack = GameBgmTrack.None;
                }
                else if (ExclusiveUI?.ThemeManager != null &&
                    (ExclusiveUI.ThemeManager.ActivePanel == ExclusivePanelId.LanguageSelection ||
                     ExclusiveUI.ThemeManager.ActivePanel == ExclusivePanelId.Login))
                {
                    targetTrack = GameBgmTrack.Login;
                }
                else if (ExclusiveUI?.ThemeManager != null &&
                    (ExclusiveUI.ThemeManager.ActivePanel == ExclusivePanelId.MainMenu ||
                     ExclusiveUI.ThemeManager.ActivePanel == ExclusivePanelId.MountShowcase ||
                     ExclusiveUI.ThemeManager.ActivePanel == ExclusivePanelId.HeroCreation))
                {
                    targetTrack = GameBgmTrack.MainMenu;
                }
                else if (Session.CurrentMode == GameModeState.OrbitalCombat)
                {
                    targetTrack = GameBgmTrack.SpaceCombat;
                }
                else if (Session.CurrentMode == GameModeState.SpaceFlight3D)
                {
                    if (_spaceFlightWorld != null && _spaceFlightWorld.IsInSpaceBossCombat)
                    {
                        targetTrack = GameBgmTrack.BossBattle;
                    }
                    else if (_spaceFlightWorld != null && _spaceFlightWorld.IsInSpaceCombat)
                    {
                        targetTrack = GameBgmTrack.SpaceCombat;
                    }
                    else
                    {
                        targetTrack = GameBgmTrack.CosmicStarMap;
                    }
                }
                else if (Session.CurrentMode == GameModeState.StarMap)
                {
                    targetTrack = GameBgmTrack.CosmicStarMap;
                }
                else if (Session.CurrentMode == GameModeState.FreeRoamArenaCombat && Session.ArenaCombat != null)
                {
                    bool hasBoss = Session.ArenaCombat.Combatants.Exists(c => !c.IsPlayerTeam && c.IsAlive && (c.MaxHp >= 10000 || c.HasTailSpikeFlail));
                    targetTrack = hasBoss ? GameBgmTrack.BossBattle : GameBgmTrack.TacticalCombat;
                }
                else if (Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena)
                {
                    targetTrack = GameBgmTrack.TacticalCombat;
                }
                else if (_env.IsDarkAtmosphereActive)
                {
                    targetTrack = GameBgmTrack.DarkCavernAbyss;
                }
                else
                {
                    targetTrack = ResolvePlanetSurfaceBgmTrack(Session.ActivePlanet?.PlanetId);
                }
                if (targetTrack == GameBgmTrack.None)
                {
                    if (_lastAutoRequestedBgmTrack != GameBgmTrack.None || AudioManager.CurrentBgm != GameBgmTrack.None)
                    {
                        AudioManager.PlayBgm(GameBgmTrack.None);
                        _lastAutoRequestedBgmTrack = GameBgmTrack.None;
                    }
                }
                else if (targetTrack != _lastAutoRequestedBgmTrack
                    || (!AudioManager.IsManualTrackOverrideActive && AudioManager.CurrentBgm == GameBgmTrack.None))
                {
                    _lastAutoRequestedBgmTrack = targetTrack;
                    AudioManager.PlayBgm(targetTrack);
                }
            }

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
                SyncFreeRoamArenaVoidSpecters(Time.deltaTime);
                _hud.RefreshAll();
            }
            else
            {
                ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
            }

            if (Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena)
            {
                var active = Session.Combat.Units.Find(u => u.UnitId == ActiveCombatUnitId && u.IsAlive)
                             ?? Session.Combat.Units.Find(u => u.IsAlive);
                if (active != null)
                {
                    float fy = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveCombatOrSurfaceGrid, active.Position.X, active.Position.Z);
                    _cameraRig.SetFocus(PlanetSurfaceRenderer.TileToWorldPos(active.Position.X, active.Position.Z, fy));
                }
                _surfaceRenderer.DrainTacticalCombatDamagePopups(Session);
                _hud.RefreshAll();
            }
            else if (Session.CurrentMode == GameModeState.FarmAndExplore)
            {
                bool keysBlocked = IsAnyOverlayOrBuildMenuOpen || UIInputBlocker.AreGameplayKeysBlocked || GameInputBindings.IsTextInputFocused();
                bool isHeroWalking = !keysBlocked && (GameInputBindings.IsHeld(GameInputAction.Walk)
                    || (Keyboard.current != null && (Keyboard.current.leftAltKey.isPressed || Keyboard.current.rightAltKey.isPressed)));
                bool isHeroSprinting = !keysBlocked && !_isHeroCrouching && !isHeroWalking && DesktopInputRouter.IsSprintHeld();
                float hy = (Session.IsInChapter01KharDun && Session.Chapter01 != null)
                    ? Session.Chapter01.SampleFloorY(Session.HeroWorldX * PlanetSurfaceRenderer.TileScale, Session.HeroWorldZ * PlanetSurfaceRenderer.TileScale)
                    : _surfaceRenderer.SampleLiveSurfaceY(Session.ActiveGrid, Session.HeroWorldX, Session.HeroWorldZ);
                _cameraRig.SetFocus(PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, hy));
                _surfaceRenderer.UpdateFreeHeroTransform(
                    Session,
                    _lastRawInputX,
                    _lastRawInputZ,
                    Time.deltaTime,
                    isHeroWalking,
                    isHeroSprinting,
                    _isHeroCrouching,
                    _heroJumpOffsetY,
                    _lastStrideSpeedMult,
                    actualWorldVelocityOverride: _lastActualWorldVelocity);
                SyncHeroMountRig(IsSurfaceMountAllowedNow());
                _surfaceRenderer.UpdateLiveWorldAnimations(Session, Time.deltaTime);
                UpdateNearbyBuildingDetection();
            }
            else if (Session.CurrentMode == GameModeState.OrbitalCombat && Session.ActiveOrbitalBattle != null)
            {
                HandleCosmicCombatTacticalInput();
                var targetPlanet = ResolvePlanetAndRegisterIfExtra(Session.ActiveOrbitalBattle.TargetPlanetId);
                _orbitalRenderer.BuildOrSync(Session.ActiveOrbitalBattle, targetPlanet);
                _orbitalRenderer.UpdateTacticalCamera(Time.unscaledDeltaTime);
                _cosmicCombatHud?.RefreshNow();
            }
            else if (Session.CurrentMode == GameModeState.SpaceFlight3D && _spaceFlightWorld != null)
            {
                bool blockingUi = IsMothershipEquipmentModalOpen
                               || (_spaceFlightHud != null && _spaceFlightHud.IsTutorialOpen)
                               || (ExclusiveUI?.ThemeManager != null && ExclusiveUI.ThemeManager.ActivePanel != ExclusivePanelId.None)
                               || UIInputBlocker.AreGameplayKeysBlocked;
                _spaceFlightWorld.StepAndSync(Time.deltaTime, readLiveInput: !blockingUi);
            }
            else if (Session.CurrentMode == GameModeState.StarMap)
            {
                // Mapa Cósmico 2D legado aposentado: qualquer estado preso nele vira o Mapa do Universo 3D.
                OpenUniverseMapFromAnywhere();
            }

            if (_dirtyVisual)
            {
                _dirtyVisual = false;
                RefreshVisualsNow();
            }
        }

        public static GameBgmTrack ResolvePlanetSurfaceBgmTrack(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId))
                return GameBgmTrack.TerraNovaBase;

            string pid = planetId.Trim().ToLowerInvariant();
            if (pid.Contains("khardun"))
                return GameBgmTrack.KharDunDesert;
            if (pid.Contains("vaelmora") || pid.Contains("oceania"))
                return GameBgmTrack.VaelMora;
            if (pid.Contains("vyr"))
                return GameBgmTrack.SelvaVyr;
            if (pid.Contains("ferrum") || pid.Contains("vulcan"))
                return GameBgmTrack.FerrumIX;
            if (pid.Contains("miragem") || pid.Contains("duna") || pid.Contains("kharak"))
                return GameBgmTrack.MiragemDeVidro;
            if (pid.Contains("fenda"))
                return GameBgmTrack.FendaDestrocos;
            if (pid.Contains("eclipse"))
                return GameBgmTrack.EclipsePerpetuo;
            if (pid.Contains("nevoa") || pid.Contains("mar_nevoa"))
                return GameBgmTrack.MarDeNevoa;
            if (pid.Contains("porto_livre"))
                return GameBgmTrack.PortoLivreAnu;
            if (pid.Contains("anu_core") || pid.Contains("coracao_anu"))
                return GameBgmTrack.CoracaoAnu;
            if (pid.Contains("no_zero") || pid.Contains("no-zero") || pid.Contains("nozero") || pid.Contains("aetherion")
                || pid.Contains("cristal"))
                return GameBgmTrack.NoZero;
            return GameBgmTrack.TerraNovaBase;
        }

        private void HandleKeyboardShortcuts()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (Session.CurrentMode == GameModeState.FarmAndExplore)
            {
                bool gameplayBlocked = IsAnyOverlayOrBuildMenuOpen
                    || UIInputBlocker.AreGameplayKeysBlocked
                    || GameInputBindings.IsTextInputFocused();
                bool confirmBlocked = IsAnyOverlayOrBuildMenuOpen
                    || UIInputBlocker.AreConfirmKeysBlocked
                    || GameInputBindings.IsTextInputFocused();

                if (Session.IsInChapter01KharDun && Session.Chapter01 != null)
                {
                    if (Session.Chapter01.HasActiveDialogue && (GameInputBindings.WasPressed(GameInputAction.Attack) || GameInputBindings.WasPressed(GameInputAction.Confirm)))
                    {
                        AdvanceChapter01DialogueUI();
                        return;
                    }

                    if (!Session.Chapter01.HasActiveDialogue && !confirmBlocked && Session.Chapter01.CurrentMap == Chapter01MapId.Map2_KharDunCavern)
                    {
                        float wx = Session.HeroWorldX * PlanetSurfaceRenderer.TileScale;
                        float wz = Session.HeroWorldZ * PlanetSurfaceRenderer.TileScale;
                        if (GameInputBindings.WasPressed(GameInputAction.Interact))
                        {
                            int nearPillar = Session.Chapter01.FindNearestPillarIndex(wx, wz, 3.6f);
                            if (nearPillar >= 0)
                            {
                                var res = Session.RotateChapter01CavernPillar(nearPillar);
                                ExclusiveUI?.Feedback?.ShowToast(res.Message, CombatFeedbackStyle.AchievementToast);
                                _dirtyVisual = true;
                                return;
                            }
                        }
                        else if (Session.Chapter01.IsNearPuzzleConfirmPedestal(wx, wz, 3.6f))
                        {
                            var res = Session.ActivateChapter01CavernPillarSeal();
                            ExclusiveUI?.Feedback?.ShowToast(res.Message, CombatFeedbackStyle.AchievementToast);
                            _dirtyVisual = true;
                            return;
                        }
                    }
                }

                // Exploração MMORPG limpa (sem ferramentas de blocos/quadrados estilo Minecraft nas teclas 1-6!)
                if (!confirmBlocked && _lootCollectedFrame != Time.frameCount && GameInputBindings.WasPressed(GameInputAction.Interact))
                {
                    if (!TryOpenNearbyTreasureChest())
                        InteractWithNearbyBuilding();
                }

                // Controles AAA de Movimento Avançado do Personagem (Exploração 360° — paridade Khar-Dûn & Vael-Mora):
                // ['/~] ou Botão A (Gamepad) Pulo físico | [V] ou [Shift] Esquiva/Dash | [X] Agachar | [G] Combo 3-Hits!
                bool isMounted = Session != null && Session.IsMounted;
                if (!gameplayBlocked && !isMounted && DesktopInputRouter.WasJumpPressed() && _heroJumpOffsetY <= 0.02f && _heroJumpVelocityY <= 0f)
                {
                    _isHeroCrouching = false;
                    _heroJumpVelocityY = TerraNovaLocomotionRules.JumpVelocity;
                    bool running = _lastActualWorldVelocity.sqrMagnitude > 2.25f;
                    _surfaceRenderer?.LiveHeroAnimator?.TriggerJump(running);
                }
                bool dodgePressed = GameInputBindings.WasPressed(GameInputAction.SurfaceDodge)
                    || (GameInputBindings.GetKey(GameInputAction.SprintDodge) != GameInputBindings.GetKey(GameInputAction.Walk)
                        && GameInputBindings.WasPressed(GameInputAction.SprintDodge));
                if (!gameplayBlocked && !isMounted && dodgePressed && _heroDodgeTimer <= 0f && _heroDodgeCooldown <= 0f)
                {
                    _isHeroCrouching = false;
                    ClearSurfaceClickMove();
                    _heroDodgeTimer = TerraNovaLocomotionRules.DodgeDurationSeconds;
                    _heroDodgeCooldown = TerraNovaLocomotionRules.DodgeCooldownSeconds;
                    _heroDodgeDir = _heroMoveVelocity.sqrMagnitude > 0.05f
                        ? _heroMoveVelocity.normalized
                        : (Quaternion.Euler(0f, Session.HeroYawDegrees, 0f) * Vector3.forward);
                    _surfaceRenderer?.LiveHeroAnimator?.TriggerDodge();
                }
                if (!gameplayBlocked && !isMounted && GameInputBindings.WasPressed(GameInputAction.Crouch))
                {
                    _isHeroCrouching = !_isHeroCrouching;
                    _surfaceRenderer?.LiveHeroAnimator?.SetCrouching(_isHeroCrouching);
                }
                if (!gameplayBlocked && DesktopInputRouter.WasUseManaPotionPressed() && !HudConsumableQuickBar.DidConsumeInputThisFrame)
                {
                    var hero = Session.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null;
                    if (hero != null)
                    {
                        bool ok = ConsumableAndFoodRules.UseMedicalItem("pot_mana", hero, Session.MedicalBackpack, Session.Inventory, false, out string msg)
                                  || ConsumableAndFoodRules.UseMedicalItem("pot_mana_rare", hero, Session.MedicalBackpack, Session.Inventory, false, out msg);
                        ExclusiveUI?.Feedback?.ShowToast(ok ? msg : "Sem Poção de Mana no inventário!", ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage);
                        if (ok) _hud?.RefreshAll();
                    }
                }
                if (!gameplayBlocked && !isMounted && GameInputBindings.WasPressed(GameInputAction.WeaponCombo) && _surfaceRenderer?.LiveHeroAnimator != null)
                {
                    _isHeroCrouching = false;
                    int hitStep = _surfaceRenderer.LiveHeroAnimator.TriggerWeaponComboAttack();
                    if (hitStep > 0)
                        ExclusiveUI?.Feedback?.ShowToast($"COMBO {hitStep}/3 ({_surfaceRenderer.LiveHeroAnimator.ActiveWeaponStyle})", CombatFeedbackStyle.AchievementToast);
                }
                if (!gameplayBlocked && GameInputBindings.WasPressed(GameInputAction.ShipLanding) && _surfaceRenderer != null && _surfaceRenderer.MothershipController != null)
                {
                    var ms = _surfaceRenderer.MothershipController;
                    float hoverY = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, HoverTile.X, HoverTile.Z);
                    Vector3 targetPos = PlanetSurfaceRenderer.TileToWorldPos(HoverTile.X, HoverTile.Z, hoverY);
                    if (!ms.IsSelectingLandingZone)
                    {
                        TriggerMothershipConquestLandingHover();
                    }
                    else
                    {
                        ms.ConfirmLandingAtSelectedLocation(targetPos);
                        Session.Log("[Conquista] Pouso confirmado! Transformando Nave-Mãe em Quartel General Central...");
                        _conquestHud?.RefreshNow(force: true);
                    }
                }
                if (Keyboard.current != null
                    && Keyboard.current[BaseBuildModeController.ToggleKey].wasPressedThisFrame
                    && !PlanetDiscover.Presentation.Input.UIInputBlocker.AreGameplayKeysBlocked
                    && !GameInputBindings.IsTextInputFocused()
                    && !Session.IsInChapter01KharDun
                    && Session.IsActivePlanetConquered)
                {
                    ToggleBaseBuildMode();
                }
                if (Keyboard.current != null
                    && Keyboard.current[Key.C].wasPressedThisFrame
                    && !PlanetDiscover.Presentation.Input.UIInputBlocker.AreGameplayKeysBlocked
                    && !GameInputBindings.IsTextInputFocused()
                    && !Session.IsInChapter01KharDun
                    && Session.ActivePlanet != null
                    && !Session.IsActivePlanetConquered)
                {
                    if (CanOpenPlanetaryConquestBriefing(Session.ActivePlanet, out string cBlockReason))
                    {
                        OpenPlanetaryConquestBriefing(Session.ActivePlanet.PlanetId);
                    }
                    else if (!string.IsNullOrWhiteSpace(cBlockReason))
                    {
                        ExclusiveUI?.Feedback?.ShowToast(cBlockReason, CombatFeedbackStyle.NormalDamage);
                        Session.Log("[Conquista] " + cBlockReason);
                    }
                }
            }
            else if (Session.CurrentMode == GameModeState.FreeRoamArenaCombat)
            {
                if (!UIInputBlocker.AreGameplayKeysBlocked)
                {
                    if (GameInputBindings.WasPressed(GameInputAction.Attack)) ToggleFreeRoamArenaPause();
                    if (GameInputBindings.WasPressed(GameInputAction.Skill1)) TriggerActiveClassBarSlot(0);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill2)) TriggerActiveClassBarSlot(1);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill3)) TriggerActiveClassBarSlot(2);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill4)) TriggerActiveClassBarSlot(3);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill5)) TriggerActiveClassBarSlot(4);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill6)) TriggerActiveClassBarSlot(5);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill7)) TriggerActiveClassBarSlot(6);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill8)) TriggerActiveClassBarSlot(7);
                }
            }
            else if (Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena)
            {
                // Pausa Tática removida do jogo.
                if (!UIInputBlocker.AreGameplayKeysBlocked)
                {
                    if (GameInputBindings.WasPressed(GameInputAction.CycleUnit)) CycleActiveCombatUnit();
                    if (GameInputBindings.WasPressed(GameInputAction.Skill1)) TriggerActiveClassBarSlot(0);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill2)) TriggerActiveClassBarSlot(1);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill3)) TriggerActiveClassBarSlot(2);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill4)) TriggerActiveClassBarSlot(3);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill5)) TriggerActiveClassBarSlot(4);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill6)) TriggerActiveClassBarSlot(5);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill7)) TriggerActiveClassBarSlot(6);
                    if (GameInputBindings.WasPressed(GameInputAction.Skill8)) TriggerActiveClassBarSlot(7);
                }
            }

            GameplayShortcutRouter.Poll(BuildShortcutHost());
        }

        private SaveSlotsModalPanel _shortcutSaveSlots;

        /// <summary>Única fonte dos atalhos de interface nesta cena (ficha, missões, mapa, salvar, Esc).</summary>
        public GameplayShortcutHost BuildShortcutHost()
        {
            return new GameplayShortcutHost
            {
                Theme = ExclusiveUI != null ? ExclusiveUI.ThemeManager : null,
                Settings = ExclusiveUI != null ? ExclusiveUI.SettingsModal : null,
                TryCloseSubModal = () =>
                {
                    if (ExclusiveUI?.ChestLootModal != null && ExclusiveUI.ChestLootModal.IsVisibleOrClosing)
                    {
                        ExclusiveUI.ChestLootModal.TryHandleEscape();
                        return true;
                    }
                    return ExclusiveUI != null && ExclusiveUI.SplitCharacterModal != null
                        && ExclusiveUI.SplitCharacterModal.IsOpen
                        && ExclusiveUI.SplitCharacterModal.TryConsumeCancelForSubModal();
                },
                BlocksShortcuts = ExclusiveUI != null && ExclusiveUI.ThemeManager != null
                    && ExclusiveUI.ThemeManager.IsBlockingFrontendScreenOpen,
                ToggleCharacterTab = tab =>
                {
                    if (Session != null && Session.CurrentMode == GameModeState.SpaceFlight3D)
                    {
                        // No Espaço 3D, a tecla [O] (Equipment) é usada para [O] SINC ÓRBITA durante o voo.
                        if (tab == PlanetDiscover.Presentation.UI.CharacterModalTab.Equipment && !IsMothershipEquipmentModalOpen)
                            return;
                        ToggleMothershipEquipmentModal();
                        return;
                    }
                    var modal = ExclusiveUI != null ? ExclusiveUI.SplitCharacterModal : null;
                    if (modal != null)
                    {
                        if (Session != null)
                        {
                            modal.SetSession(Session);
                            if (Session.PlayerSquad != null && Session.PlayerSquad.Count > 0)
                                modal.SetUnit(Session.PlayerSquad[0]);
                            modal.SetInventory(Session.Inventory);
                            modal.SetMedicalBackpack(Session.MedicalBackpack);
                        }
                        modal.Toggle(tab);
                    }
                    else if (tab == PlanetDiscover.Presentation.UI.CharacterModalTab.Attributes || tab == PlanetDiscover.Presentation.UI.CharacterModalTab.Inventory)
                        ToggleCharacterModal();
                },
                ToggleBestiary = () => ExclusiveUI?.ToggleBestiaryCodex(),
                ToggleJournal = () =>
                {
                    if (Session != null && Session.CurrentMode == GameModeState.SpaceFlight3D) return;
                    var modal = ExclusiveUI != null ? ExclusiveUI.SplitCharacterModal : null;
                    if (modal != null)
                    {
                        if (Session != null)
                        {
                            modal.SetSession(Session);
                            if (Session.PlayerSquad != null && Session.PlayerSquad.Count > 0)
                                modal.SetUnit(Session.PlayerSquad[0]);
                            modal.SetInventory(Session.Inventory);
                            modal.SetMedicalBackpack(Session.MedicalBackpack);
                        }
                        modal.Toggle(PlanetDiscover.Presentation.UI.CharacterModalTab.Missions);
                        return;
                    }
                    _hud?.ToggleTab(HudTab.StoryCampaign);
                },
                ToggleMap = () =>
                {
                    if (Session == null) return;
                    if (Session.CurrentMode == GameModeState.SpaceFlight3D)
                    {
                        _spaceFlightHud?.ToggleRadarCollapsed();
                        return;
                    }
                    // Na superfície o [M] abre/fecha o mapa grande do planeta (mesmo componente padrão de Khar-Dûn e Vael-Mora);
                    // o Mapa do Universo fica no espaço (botão Espaço / Plataforma Estelar).
                    var mm = _hud?.UnifiedMinimap;
                    if (mm != null)
                        mm.SetMode(mm.Mode == KharDunMinimapMode.Expanded
                            ? KharDunMinimapMode.Corner
                            : KharDunMinimapMode.Expanded);
                },
                CycleMinimap = () =>
                {
                    if (Session != null && Session.CurrentMode == GameModeState.SpaceFlight3D) return;
                    _hud?.UnifiedMinimap?.CycleMode();
                },
                TogglePartyAi = () =>
                {
                    if (Session != null && Session.CurrentMode == GameModeState.SpaceFlight3D) return;
                    _hud?.TogglePartnerAiPanel();
                },
                QuickSave = OpenQuickSaveSlots,
                TryCloseLegacyMenus = TryCloseLegacyShortcutMenus,
                OpenSettings = () =>
                {
                    if (_hud != null && _hud.TryClosePartnerAiPanel())
                        return;
                    // [ESC] fecha primeiro o modal de sistemas (Crônicas & Missões / Inventário / ...).
                    if (_hud != null && _hud.IsSystemsModalOpen)
                    {
                        _hud.ToggleTab(HudTab.None);
                        return;
                    }
                    if (Session != null && Session.CurrentMode == GameModeState.SpaceFlight3D)
                    {
                        if (_spaceFlightWorld != null && _spaceFlightWorld.IsDockedAtPlanetaryMothership)
                        {
                            _spaceFlightWorld.TryRequestDockOrConquer();
                            return;
                        }
                        ExclusiveUI?.SettingsModal?.Open(returnToMainMenu: false);
                        return;
                    }
                    ExclusiveUI?.SettingsModal?.Open(returnToMainMenu: false);
                }
            };
        }

        private void OpenQuickSaveSlots()
        {
            if (Session == null) return;
            if (_shortcutSaveSlots == null)
                _shortcutSaveSlots = gameObject.GetComponent<SaveSlotsModalPanel>()
                    ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            _shortcutSaveSlots.Open(Session, "Jogo · Save Rápido");
        }

        private bool TryCloseLegacyShortcutMenus()
        {
            if (_spaceFlightHud != null && _spaceFlightHud.IsTutorialOpen)
            {
                _spaceFlightHud.CloseSpaceFlightTutorial(markSeen: true);
                return true;
            }
            if (_spaceFlightHud != null && _spaceFlightHud.IsStarMapExpanded)
            {
                _spaceFlightHud.SetStarMapExpanded(false);
                return true;
            }
            if (_spaceFlightHud != null && _spaceFlightHud.IsPropulsionModalOpen)
            {
                _spaceFlightHud.SetPropulsionModalOpen(false);
                return true;
            }
            if (_shipEquipModal != null && _shipEquipModal.IsOpen)
            {
                if (_shipEquipModal.TryDismissEquipAlert()) return true;
                CloseMothershipEquipmentModal();
                return true;
            }
            if (_baseKitchenModal != null && _baseKitchenModal.IsOpen)
            {
                if (!Item3DFullInspectorModal.IsOpenOrClosedThisFrame || Item3DFullInspectorModal.IsAnyOpen)
                    _baseKitchenModal.RequestClose();
                return true;
            }
            if (_shortcutSaveSlots != null && _shortcutSaveSlots.IsVisibleOrClosing)
            {
                _shortcutSaveSlots.Close();
                return true;
            }
            if (_hud != null && _hud.TryClosePartnerAiPanel())
                return true;
            return false;
        }

        private void HandleSpaceFlightReturnOrCloseMenu()
        {
            if (_spaceFlightHud != null && _spaceFlightHud.IsTutorialOpen)
            {
                _spaceFlightHud.CloseSpaceFlightTutorial(markSeen: true);
                return;
            }
            if (_spaceFlightHud != null && _spaceFlightHud.IsStarMapExpanded)
            {
                _spaceFlightHud.SetStarMapExpanded(false);
                return;
            }
            if (IsMothershipEquipmentModalOpen)
            {
                CloseMothershipEquipmentModal();
                return;
            }
            ReturnToMotherShipScene();
        }

        public void ToggleMothershipEquipmentModal()
        {
            if (IsMothershipEquipmentModalOpen) CloseMothershipEquipmentModal();
            else OpenMothershipEquipmentModal();
        }

        public void OpenMothershipEquipmentModal()
        {
            OpenMothershipEquipmentModalInternal(allowArsenalCatalog: false, startOnArsenalTab: false);
        }

        public void OpenGroundBaseShipArsenalModal()
        {
            OpenMothershipEquipmentModalInternal(allowArsenalCatalog: false, startOnArsenalTab: false);
        }

        private void OpenMothershipEquipmentModalInternal(bool allowArsenalCatalog, bool startOnArsenalTab)
        {
            if (Session == null) return;
            if (_shipEquipModal == null || !_shipEquipModal.IsReady)
            {
                _shipEquipModal = GetComponent<ShipEquipmentModalView>() ?? gameObject.AddComponent<ShipEquipmentModalView>();
                _shipEquipModal.Initialize(
                    ExclusiveUI != null ? ExclusiveUI.ThemeManager : null,
                    CloseMothershipEquipmentModal,
                    () =>
                    {
                        _spaceFlightWorld?.SyncMothershipStatsToPhysics(refillVitals: false);
                        _spaceFlightHud?.RefreshNow();
                        _hud?.RefreshAll();
                    });
            }

            _shipEquipModal.Open(Session, allowArsenalCatalog, startOnArsenalTab);
            if (_shipEquipModal.IsOpen)
            {
                UIInputBlocker.SetModalOpen("ShipEquipmentModal", true);
                GameCursorTheme.SetUiPointerRequired("ShipEquipmentModal", true);
            }
        }

        public void CloseMothershipEquipmentModal()
        {
            if (_shipEquipModal != null) _shipEquipModal.Hide();
            UIInputBlocker.SetModalOpen("ShipEquipmentModal", false);
            GameCursorTheme.SetUiPointerRequired("ShipEquipmentModal", false);
            _spaceFlightWorld?.SyncMothershipStatsToPhysics(refillVitals: false);
            _spaceFlightHud?.RefreshNow();
        }

        public void OpenBaseKitchenModal()
        {
            if (Session == null) return;
            if (_baseKitchenModal == null || !_baseKitchenModal.IsReady)
            {
                _baseKitchenModal = GetComponent<KitchenCookingModalView>() ?? gameObject.AddComponent<KitchenCookingModalView>();
                _baseKitchenModal.Initialize(
                    ExclusiveUI != null ? ExclusiveUI.ThemeManager : null,
                    CloseBaseKitchenModal,
                    msg =>
                    {
                        ExclusiveUI?.Feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast);
                        _hud?.RefreshAll();
                    });
            }

            _baseKitchenModal.Open(Session, KitchenLocation.PlanetaryBase);
            if (_baseKitchenModal.IsOpen)
            {
                UIInputBlocker.SetModalOpen("BaseKitchenModal", true);
                GameCursorTheme.SetUiPointerRequired("BaseKitchenModal", true);
            }
        }

        public void CloseBaseKitchenModal()
        {
            if (_baseKitchenModal != null) _baseKitchenModal.Hide();
            UIInputBlocker.SetModalOpen("BaseKitchenModal", false);
            GameCursorTheme.SetUiPointerRequired("BaseKitchenModal", false);
            _hud?.RefreshAll();
        }

        /// <summary>
        /// Movimentação livre em 360º contínua na superfície de Terra Nova / Colônias (paridade 1:1 com Khar-Dûn e Vael-Mora):
        /// - Velocidade em metros/segundo alinhada ao padrão global (5,4 m/s corrida · 7,45 m/s sprint · 2,4 m/s andar);
        /// - Direção relativa ao yaw estável da câmera (zero deriva lateral por Lerp);
        /// - Colisão com raio corporal + deslizamento suave por eixo + recuperação automática de travamento;
        /// - Clique-para-andar (A* no grid andável / fallback direto) cancelado instantaneamente por WASD/Gamepad;
        /// - Reconstrução da janela de terreno com histerese (sem reconstruir o mundo nem resetar a câmera a cada tile!).
        /// </summary>
        private void HandleHeroMovement(float dt)
        {
            if (Session.CurrentMode != GameModeState.FarmAndExplore || (Session.IsInChapter01KharDun && Session.Chapter01.HasActiveDialogue))
            {
                if (!Session.IsWhiteboxSandboxArena)
                    SyncHeroMountRig(false);
                _heroMoveVelocity = Vector3.zero;
                _lastActualWorldVelocity = Vector3.zero;
                ClearSurfaceClickMove();
                return;
            }

            if (_heroDodgeCooldown > 0f)
                _heroDodgeCooldown = Mathf.Max(0f, _heroDodgeCooldown - dt);

            // Física vertical de pulo parabólico suave (paridade Khar-Dûn)
            if (_heroJumpOffsetY > 0f || _heroJumpVelocityY > 0f)
            {
                _heroJumpOffsetY += _heroJumpVelocityY * dt;
                _heroJumpVelocityY -= TerraNovaLocomotionRules.JumpGravity * dt;
                if (_heroJumpOffsetY <= 0f)
                {
                    _heroJumpOffsetY = 0f;
                    _heroJumpVelocityY = 0f;
                }
            }

            // Garante recuperação imediata caso o herói tenha caído num tile bloqueado (ex.: pouso da Nave-Mãe ou prédio novo)
            if (!Session.IsInChapter01KharDun)
                EnsureHeroOnWalkableSurfaceTile();

            bool movementBlocked = IsAnyOverlayOrBuildMenuOpen
                || UIInputBlocker.AreGameplayKeysBlocked
                || GameInputBindings.IsTextInputFocused();

            var kb = Keyboard.current;
            Vector2 unifiedMove = movementBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            float inputX = unifiedMove.x;
            float inputZ = unifiedMove.y;

            if (movementBlocked)
                ClearSurfaceClickMove();

            bool hasManualInput = (inputX * inputX + inputZ * inputZ) >= 0.001f;
            if (hasManualInput)
                ClearSurfaceClickMove();

            _lastRawInputX = inputX;
            _lastRawInputZ = inputZ;

            bool isWalking = !movementBlocked && (GameInputBindings.IsHeld(GameInputAction.Walk)
                || (kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed)));
            bool isSprinting = !movementBlocked && !_isHeroCrouching && !isWalking && DesktopInputRouter.IsSprintHeld();
            float waterMult = _surfaceRenderer != null && _surfaceRenderer.WaterController != null
                ? _surfaceRenderer.WaterController.WaterMovementSpeedMultiplier
                : 1.0f;
            // Speed · Fluxo de Movimento do herói (+1%/pt, teto +30%): escala a velocidade E a passada do clip
            // na mesma proporção, então os pés não patinam.
            float speedStatMult = Session != null ? Session.HeroMovementSpeedMultiplier : 1f;
            float mountSpeedMetersPerSec = (Session != null && Session.IsMounted && Session.ActiveMountSpeedMetersPerSec > 0.01f)
                ? Session.ActiveMountSpeedMetersPerSec
                : 0f;
            if (mountSpeedMetersPerSec > 0.01f)
                _isHeroCrouching = false;
            float moveSpeed = TerraNovaLocomotionRules.ComputeEffectiveSpeedTilesPerSec(
                PlanetSurfaceRenderer.TileScale,
                _isHeroCrouching,
                isWalking,
                isSprinting,
                waterMult,
                speedStatMult,
                mountSpeedMetersPerSec);
            _lastStrideSpeedMult = mountSpeedMetersPerSec > 0.01f
                ? 1.0f
                : waterMult * speedStatMult * (_isHeroCrouching ? 0.85f : 1.0f);

            bool usingClickMove = false;
            Vector3 desiredMoveDir = Vector3.zero;

            if (_heroDodgeTimer > 0f)
            {
                _heroDodgeTimer = Mathf.Max(0f, _heroDodgeTimer - dt);
                float dodgeTilesPerSec = (TerraNovaLocomotionRules.DodgeSpeedMetersPerSec / PlanetSurfaceRenderer.TileScale) * waterMult;
                _heroMoveVelocity = _heroDodgeDir * dodgeTilesPerSec;
            }
            else if (hasManualInput)
            {
                float camYaw = _cameraRig != null
                    ? _cameraRig.YawDegrees
                    : (Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f);
                if (TerraNovaLocomotionRules.ComputeCameraRelativeMoveDir(inputX, inputZ, camYaw, out float mdx, out float mdz))
                {
                    desiredMoveDir = new Vector3(mdx, 0f, mdz);
                    float targetYaw = TerraNovaLocomotionRules.ComputeYawDegrees(mdx, mdz, Session.HeroYawDegrees);
                    Session.HeroYawDegrees = Mathf.MoveTowardsAngle(Session.HeroYawDegrees, targetYaw, TerraNovaLocomotionRules.TurnRateDegreesPerSec * dt);
                    _heroMoveVelocity = Vector3.MoveTowards(_heroMoveVelocity, desiredMoveDir * moveSpeed, TerraNovaLocomotionRules.AccelRateTilesPerSec2 * dt);
                }
            }
            else if (_hasSurfaceClickGoal && TryComputeSurfaceClickMoveDir(out Vector3 clickDir))
            {
                usingClickMove = true;
                desiredMoveDir = clickDir;
                float targetYaw = TerraNovaLocomotionRules.ComputeYawDegrees(clickDir.x, clickDir.z, Session.HeroYawDegrees);
                Session.HeroYawDegrees = Mathf.MoveTowardsAngle(Session.HeroYawDegrees, targetYaw, TerraNovaLocomotionRules.TurnRateDegreesPerSec * dt);
                _heroMoveVelocity = Vector3.MoveTowards(_heroMoveVelocity, clickDir * moveSpeed, TerraNovaLocomotionRules.AccelRateTilesPerSec2 * dt);
            }
            else
            {
                _heroMoveVelocity = Vector3.MoveTowards(_heroMoveVelocity, Vector3.zero, TerraNovaLocomotionRules.BrakeDecelRateTilesPerSec2 * dt);
                if (_heroMoveVelocity.sqrMagnitude < 0.0004f)
                {
                    _heroMoveVelocity = Vector3.zero;
                    _lastActualWorldVelocity = Vector3.zero;
                    return;
                }
            }

            float prevX = Session.HeroWorldX;
            float prevZ = Session.HeroWorldZ;
            float deltaX = _heroMoveVelocity.x * dt;
            float deltaZ = _heroMoveVelocity.z * dt;

            if (Session.IsInChapter01KharDun && Session.Chapter01 != null)
            {
                float wx = (prevX + deltaX) * PlanetSurfaceRenderer.TileScale;
                float wz = (prevZ + deltaZ) * PlanetSurfaceRenderer.TileScale;
                Session.Chapter01.ClampPositionForActiveMap(ref wx, ref wz);
                Session.HeroWorldX = wx / PlanetSurfaceRenderer.TileScale;
                Session.HeroWorldZ = wz / PlanetSurfaceRenderer.TileScale;
                Session.HeroMapTile = new TileCoord(Mathf.RoundToInt(Session.HeroWorldX), Mathf.RoundToInt(Session.HeroWorldZ));
                _lastActualWorldVelocity = dt > 1e-5f
                    ? new Vector3((Session.HeroWorldX - prevX) * PlanetSurfaceRenderer.TileScale / dt, 0f, (Session.HeroWorldZ - prevZ) * PlanetSurfaceRenderer.TileScale / dt)
                    : Vector3.zero;

                var fired = Session.CheckChapter01WorldTriggers();
                if (fired != Chapter01TriggerKind.None)
                {
                    if (fired == Chapter01TriggerKind.TriggerValeriusKorrEncounter)
                        ShowCurrentChapter01DialogueUI();
                    else if (fired == Chapter01TriggerKind.EnterCavernMap2)
                    {
                        Action enterCavernVisual = () =>
                        {
                            ClearSurfaceClickMove();
                            _dirtyVisual = true;
                            RefreshVisualsNow();
                            _cameraRig?.SnapToFocus(PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, 2.8f));
                            ExclusiveUI?.Feedback?.ShowToast("MAPA 2: CAVERNA SUBTERRÂNEA DE KHAR-DÛN!", CombatFeedbackStyle.AchievementToast);
                        };
                        if (ExclusiveUI?.MapLoading != null)
                            ExclusiveUI.MapLoading.TransitionToMap(Session, "chapter01_khardun_cavern", enterCavernVisual);
                        else
                            enterCavernVisual();
                    }
                    else if (fired == Chapter01TriggerKind.CollectFragment1Crystal)
                    {
                        ExclusiveUI?.Feedback?.ShowToast("FRAGMENTO 1 (CRISTAL DA MATÉRIA) COLETADO!", CombatFeedbackStyle.AchievementToast);
                    }
                    _dirtyVisual = true;
                }
                return;
            }

            // Deslizamento suave por eixo com raio corporal e recuperação automática contra obstáculos/água
            TerraNovaLocomotionRules.StepMoveWithSlide(
                Session.ActiveGrid,
                prevX,
                prevZ,
                deltaX,
                deltaZ,
                out float nextX,
                out float nextZ,
                out bool blockedX,
                out bool blockedZ);

            Session.HeroWorldX = nextX;
            Session.HeroWorldZ = nextZ;
            if (blockedX) _heroMoveVelocity.x = 0f;
            if (blockedZ) _heroMoveVelocity.z = 0f;

            float movedDx = nextX - prevX;
            float movedDz = nextZ - prevZ;
            _lastActualWorldVelocity = dt > 1e-5f
                ? new Vector3(movedDx * PlanetSurfaceRenderer.TileScale / dt, 0f, movedDz * PlanetSurfaceRenderer.TileScale / dt)
                : Vector3.zero;

            if (usingClickMove)
            {
                bool madeProgress = (movedDx * movedDx + movedDz * movedDz) > 0.000004f;
                _surfaceClickStuckTimer = madeProgress ? 0f : (_surfaceClickStuckTimer + dt);
                if (_surfaceClickStuckTimer >= TerraNovaLocomotionRules.ClickMoveStuckTimeoutSeconds)
                    ClearSurfaceClickMove();
            }

            var snappedTile = new TileCoord(TerraNovaLocomotionRules.RoundTile(Session.HeroWorldX), TerraNovaLocomotionRules.RoundTile(Session.HeroWorldZ));
            if (snappedTile != Session.HeroMapTile)
            {
                int stepX = snappedTile.X - Session.HeroMapTile.X;
                int stepZ = snappedTile.Z - Session.HeroMapTile.Z;
                Session.HeroMapTile = snappedTile;
                Session.HeroFacing = WorldMath.DirectionFromDelta(stepX, stepZ, Session.HeroFacing);
                // Histerese da janela de terreno: reconstrói apenas a cada N tiles (zero micro-stutter a cada 1,6 m!)
                if (_surfaceRenderer == null || _surfaceRenderer.NeedsChunkWindowRebuild(snappedTile))
                    _dirtyVisual = true;
            }
        }

        private bool TryStartSurfaceClickMove(Vector3 hitWorldPoint, TileCoord clickedTile)
        {
            if (Session == null || Session.CurrentMode != GameModeState.FarmAndExplore || Session.ActiveGrid == null)
                return false;

            float targetTileX = hitWorldPoint.x / PlanetSurfaceRenderer.TileScale;
            float targetTileZ = hitWorldPoint.z / PlanetSurfaceRenderer.TileScale;
            if (!TerraNovaLocomotionRules.IsFootprintWalkable(Session.ActiveGrid, targetTileX, targetTileZ))
            {
                if (!TerraNovaLocomotionRules.TryFindNearestWalkableTile(Session.ActiveGrid, clickedTile.X, clickedTile.Z, out targetTileX, out targetTileZ, maxSearchRadiusTiles: 6))
                    return false;
            }

            _surfaceClickPath.Clear();
            _surfaceClickPathIdx = 0;
            _surfaceClickStuckTimer = 0f;
            _surfaceClickGoalTile = new Vector2(targetTileX, targetTileZ);

            var nav = _hud?.ActiveMinimapNav;
            if (nav != null)
            {
                var path = new List<PlanetDiscover.Core.Navigation.NavPoint>();
                float startWx = Session.HeroWorldX * PlanetSurfaceRenderer.TileScale;
                float startWz = Session.HeroWorldZ * PlanetSurfaceRenderer.TileScale;
                float goalWx = targetTileX * PlanetSurfaceRenderer.TileScale;
                float goalWz = targetTileZ * PlanetSurfaceRenderer.TileScale;
                if (nav.FindPathWorld(startWx, startWz, goalWx, goalWz, path) && path.Count > 0)
                {
                    for (int i = 0; i < path.Count; i++)
                    {
                        _surfaceClickPath.Add(new Vector2(
                            path[i].X / PlanetSurfaceRenderer.TileScale,
                            path[i].Z / PlanetSurfaceRenderer.TileScale));
                    }
                    _surfaceClickPathIdx = _surfaceClickPath.Count > 1 ? 1 : 0;
                }
            }

            _hasSurfaceClickGoal = true;
            return true;
        }

        public bool TryNavigateSurfaceToWorldPoint(float worldX, float worldZ)
        {
            if (Session == null || Session.CurrentMode != GameModeState.FarmAndExplore || Session.ActiveGrid == null)
                return false;
            if (ShouldSuppressPlanetaryWorldAndHud())
                return false;
            if (Session.IsInChapter01KharDun && Session.Chapter01 != null && Session.Chapter01.HasActiveDialogue)
                return false;
            // Nao bloqueia em MenuOpenState.BigMapOpen: o minimapa chama este metodo antes de fechar [M].
            if (IsAnyOverlayOrBuildMenuOpen || UIInputBlocker.AreGameplayKeysBlocked || GameInputBindings.IsTextInputFocused())
                return false;

            var nav = _hud?.ActiveMinimapNav;
            if (!MapDoubleClickWalkRules.TryResolveGridDestination(
                nav,
                worldX,
                worldZ,
                MapDoubleClickWalkRules.DefaultSnapRadiusCells,
                out float resolvedWorldX,
                out float resolvedWorldZ))
            {
                return false;
            }

            float tileScale = PlanetSurfaceRenderer.TileScale;
            var hitWorldPoint = new Vector3(resolvedWorldX, 0f, resolvedWorldZ);
            var clickedTile = new TileCoord(
                TerraNovaLocomotionRules.RoundTile(resolvedWorldX / tileScale),
                TerraNovaLocomotionRules.RoundTile(resolvedWorldZ / tileScale));
            return TryStartSurfaceClickMove(hitWorldPoint, clickedTile);
        }

        public bool TryGetActiveSurfaceWalkDestination(out float worldX, out float worldZ)
        {
            worldX = 0f;
            worldZ = 0f;
            if (!_hasSurfaceClickGoal || Session == null || Session.CurrentMode != GameModeState.FarmAndExplore)
                return false;
            worldX = _surfaceClickGoalTile.x * PlanetSurfaceRenderer.TileScale;
            worldZ = _surfaceClickGoalTile.y * PlanetSurfaceRenderer.TileScale;
            return true;
        }

        private bool TryComputeSurfaceClickMoveDir(out Vector3 moveDir)
        {
            moveDir = Vector3.zero;
            if (!_hasSurfaceClickGoal || Session == null) return false;

            Vector2 current = new Vector2(Session.HeroWorldX, Session.HeroWorldZ);
            if (Vector2.Distance(current, _surfaceClickGoalTile) <= TerraNovaLocomotionRules.ClickMoveStopDistanceTiles)
            {
                ClearSurfaceClickMove();
                return false;
            }

            Vector2 waypoint = _surfaceClickGoalTile;
            while (_surfaceClickPath.Count > 0 && _surfaceClickPathIdx < _surfaceClickPath.Count)
            {
                bool isLast = _surfaceClickPathIdx >= _surfaceClickPath.Count - 1;
                waypoint = isLast ? _surfaceClickGoalTile : _surfaceClickPath[_surfaceClickPathIdx];
                if (!isLast && Vector2.Distance(current, waypoint) < 0.35f)
                {
                    _surfaceClickPathIdx++;
                    continue;
                }
                break;
            }

            Vector2 toWp = waypoint - current;
            if (toWp.sqrMagnitude < 0.0004f)
            {
                ClearSurfaceClickMove();
                return false;
            }

            toWp.Normalize();
            moveDir = new Vector3(toWp.x, 0f, toWp.y);
            return true;
        }

        private void HandleMouseHoverAndClick()
        {
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null) return;

            if (UIInputBlocker.IsWorldPointerBlocked || IsAnyOverlayOrBuildMenuOpen)
                return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;
            // Modo Construção da base aberto: o BaseBuildModeController é dono do mouse (fantasma/confirmar/cancelar)
            if (IsBaseBuildModeOpen)
                return;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());

            // ARENA LIVRE 360°: clicar no monstro (esquerdo OU direito) trava alvo e inicia ataque automático!
            if (Session.CurrentMode == GameModeState.FreeRoamArenaCombat && Session.ArenaCombat != null && !Session.IsArenaVictoryBeatActive)
            {
                bool leftPressed = mouse.leftButton.wasPressedThisFrame;
                bool rightPressed = mouse.rightButton.wasPressedThisFrame;
                if (leftPressed || rightPressed)
                {
                    ArenaCombatantClickTag arenaTag = null;
                    int pickMask = SolidWorldPropColliders.GroundPickLayerMask;
                    if (Physics.Raycast(ray, out RaycastHit directHit, 140f, pickMask, QueryTriggerInteraction.Ignore))
                        arenaTag = directHit.collider.GetComponentInParent<ArenaCombatantClickTag>();
                    if (arenaTag == null && Physics.SphereCast(ray, 0.45f, out RaycastHit wideHit, 140f, pickMask, QueryTriggerInteraction.Ignore))
                        arenaTag = wideHit.collider.GetComponentInParent<ArenaCombatantClickTag>();

                    if (arenaTag != null && !string.IsNullOrEmpty(arenaTag.UnitId))
                    {
                        if (!arenaTag.IsPlayerTeam)
                        {
                            if (rightPressed) CameraOrbitInput.CancelGesture();
                            ClickArenaMonsterById(arenaTag.UnitId);
                        }
                        else if (leftPressed)
                        {
                            _hud?.TargetHeaderHud?.SetFocusedAlly(arenaTag.UnitId);
                            _hud?.RefreshAll();
                        }
                    }
                }
                return;
            }

            // Clique direto em item 3D ou pilha de SOB no chão na exploração planetária
            if (Session.CurrentMode == GameModeState.FarmAndExplore && mouse.leftButton.wasPressedThisFrame)
            {
                var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
                if (lootMgr != null)
                {
                    float hyClick = _surfaceRenderer != null
                        ? _surfaceRenderer.SampleLiveSurfaceY(Session.ActiveCombatOrSurfaceGrid, Session.HeroWorldX, Session.HeroWorldZ)
                        : 0f;
                    Vector3 heroPosClick = PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, hyClick);
                    if (lootMgr.TryHandleMouseClick(cam, mouse.position.ReadValue(), heroPosClick, null, Session, ShowPlanetLootToast))
                        return;
                }
            }

            if (!Physics.Raycast(ray, out RaycastHit hit, 120f, SolidWorldPropColliders.GroundPickLayerMask, QueryTriggerInteraction.Ignore))
                return;

            if (Session.CurrentMode == GameModeState.StarMap)
                return;

            // Clique esquerdo em qualquer Baú do Tesouro 3D (Comum ou Super Baú): balança pros lados + brilha -> abre Tela de Loot!
            if (Session.CurrentMode == GameModeState.FarmAndExplore && mouse.leftButton.wasPressedThisFrame)
            {
                var chestClick = hit.collider.GetComponentInParent<TreasureChestInteractable3D>();
                if (chestClick != null && !chestClick.IsOpened && !chestClick.IsOpeningAnimationPlaying)
                {
                    float hyChest = _surfaceRenderer != null
                        ? _surfaceRenderer.SampleLiveSurfaceY(Session.ActiveCombatOrSurfaceGrid, Session.HeroWorldX, Session.HeroWorldZ)
                        : 0f;
                    Vector3 heroPosChest = PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, hyChest);
                    if (Vector3.Distance(heroPosChest, chestClick.transform.position) <= 6.5f)
                    {
                        BeginInteractiveChestOpen(chestClick.ChestId);
                        return;
                    }
                }
            }

            var charTag = hit.collider.GetComponent<CharacterClickTag>();
            if (charTag != null)
            {
                // Na exploração livre de Terra Nova não sequestra o clique esquerdo no chão perto do herói para abrir a Ficha
                // (o clique esquerdo anda no terreno, igual a Khar-Dûn e Vael-Mora; no combate tático, botão direito inspeciona).
                bool openInBattle = (Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena)
                                    && mouse.rightButton.wasPressedThisFrame;
                if (openInBattle)
                {
                    OpenCharacterModal(charTag.UnitId);
                    return;
                }
            }

            var tag = hit.collider.GetComponent<TileColliderTag>();
            Vector3 tileHitPoint = hit.point;
            if (tag == null)
            {
                // Prioriza o tile clicável se outro collider de Default (como o BoxCollider do herói) estiver na frente.
                var tileHits = Physics.RaycastAll(ray, 120f, SolidWorldPropColliders.GroundPickLayerMask, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                for (int i = 0; i < tileHits.Length; i++)
                {
                    var t = tileHits[i].collider.GetComponent<TileColliderTag>();
                    if (t == null || tileHits[i].distance >= best) continue;
                    tag = t;
                    tileHitPoint = tileHits[i].point;
                    best = tileHits[i].distance;
                }
            }
            if (tag == null) return;

            bool isLandingSelection = _surfaceRenderer != null && _surfaceRenderer.MothershipController != null && _surfaceRenderer.MothershipController.IsSelectingLandingZone;
            bool isTacticalGrid = Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena;

            var tile = new TileCoord(tag.Tx, tag.Tz);
            if (tile != HoverTile)
            {
                HoverTile = tile;
                if (isLandingSelection)
                {
                    float ty = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, tile.X, tile.Z);
                    _surfaceRenderer.MothershipController.UpdateHoverTargetTile(PlanetSurfaceRenderer.TileToWorldPos(tile.X, tile.Z, ty));
                }
                if (isTacticalGrid)
                {
                    _dirtyVisual = true;
                }
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (isTacticalGrid || isLandingSelection)
                {
                    OnTileClicked(tile);
                }
                else if (Session.CurrentMode == GameModeState.FarmAndExplore && !Session.IsInChapter01KharDun)
                {
                    TryStartSurfaceClickMove(tileHitPoint, tile);
                }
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
                }
                // Exploração MMORPG limpa: clicar no chão NÃO cria mais quadrados/blocos de terra estilo Minecraft!
                return;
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
            if (SuppressWorldRefreshDuringManualSlotLoad)
            {
                _dirtyVisual = true;
                return;
            }
            bool isStarMap = Session.CurrentMode == GameModeState.StarMap;
            bool isOrbital = Session.CurrentMode == GameModeState.OrbitalCombat;
            bool isSpaceFlight = Session.CurrentMode == GameModeState.SpaceFlight3D;
            if (_cameraRig != null)
            {
                _cameraRig.enabled = !isSpaceFlight && !isOrbital;
                _cameraRig.IsStarMapView = isStarMap;
            }
            if (!isStarMap && !isOrbital && !isSpaceFlight && _cameraRig != null)
            {
                // Preserva o zoom e inclinação escolhidos pelo jogador durante o caminhar (nunca reseta a câmera ao cruzar tiles!).
                _cameraRig.EnsureSurfaceModeUnlocked(48f, 19.5f);
            }
            _surfaceRenderer.SetVisible(!isStarMap && !isOrbital && !isSpaceFlight);
            _orbitalRenderer.SetVisible(isOrbital);
            _cosmicCombatHud?.SetVisible(isOrbital);
            if (_spaceFlightWorld != null && _spaceFlightWorld.IsActive != isSpaceFlight)
                _spaceFlightWorld.SetActive(
                    isSpaceFlight,
                    Session.ActivePlanet?.PlanetId,
                    deferStoryActUntilLaunchVideoFinished: isSpaceFlight && IsSpaceFlightLaunchVideoPendingOrPlaying);
            bool act1CutscenePlaying = _spaceFlightWorld != null && _spaceFlightWorld.IsAct1CutscenePlaying;
            bool inFrontierSurface = _spaceFlightWorld != null && _spaceFlightWorld.IsInsideFrontierPlanetSurface;
            _spaceFlightHud?.SetVisible(isSpaceFlight && !IsSpaceFlightLaunchVideoPendingOrPlaying && !act1CutscenePlaying && !inFrontierSurface);
            if (!isSpaceFlight && IsMothershipEquipmentModalOpen)
                CloseMothershipEquipmentModal();
            if (isSpaceFlight || isOrbital)
                _hud?.SetGameplayHudVisible(false);

            bool showConquestHud = !isStarMap && !isOrbital && !isSpaceFlight
                                && Session.CurrentMode == GameModeState.FarmAndExplore
                                && !Session.IsInChapter01KharDun
                                && !IsAnyOverlayOrBuildMenuOpen
                                && !MenuOpenState.BigMapOpen;
            _conquestHud?.SetVisible(showConquestHud);
            if (showConquestHud) _conquestHud?.RefreshNow(force: true);

            if (isSpaceFlight)
            {
                return;
            }
            if (isOrbital && Session.ActiveOrbitalBattle != null)
            {
                var targetPlanet = ResolvePlanetAndRegisterIfExtra(Session.ActiveOrbitalBattle.TargetPlanetId);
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
                case "hangar_building":  return "Hangar da Base (Frota, Criação & Reparo)";
                case "base_hub":         return "Quartel General (Upgrades da Base)";
                case "kitchen_building": return "Cozinha da Base (Cozinhar Alimentos & Refeições)";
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
                    if (Application.isPlaying && HangarInteriorRuntimeController.EnterHangar360(Session, "PlanetDiscover"))
                    {
                        Session.Log("[F] Entrando no interior 3D 360° do Hangar da Base.");
                    }
                    else
                    {
                        _hud.ToggleTab(HudTab.Hangar);
                        Session.Log("[F] Interagindo com o Hangar da Base (Controle, Criação & Reparo de Frota).");
                    }
                    break;

                case "base_hub":
                    _surfaceRenderer.LiveHeroAnimator?.TriggerActionAnimation(HeroMotionState.PickupFactoryItems, 0.9f);
                    _hud.ToggleTab(HudTab.BaseUpgrades);
                    Session.Log("[F] Interagindo com o Quartel General (Base & Upgrades).");
                    break;

                case "kitchen_building":
                    _surfaceRenderer.LiveHeroAnimator?.TriggerActionAnimation(HeroMotionState.PickupFactoryItems, 0.9f);
                    OpenBaseKitchenModal();
                    Session.Log("[F] Interagindo com a Cozinha da Base (Sistema Unificado de Culinária).");
                    break;

                case "barn_building":
                    _surfaceRenderer.LiveHeroAnimator?.TriggerActionAnimation(HeroMotionState.PickupFactoryItems, 0.9f);
                    _hud.ToggleTab(HudTab.Animals);
                    Session.Log("[F] Interagindo com o Celeiro Cósmico (Animais & Produção).");
                    break;

                case "starship_pad":
                    _surfaceRenderer.LiveHeroAnimator?.TriggerActionAnimation(HeroMotionState.PickupFactoryItems, 0.8f);
                    Session.Log("[F] Plataforma Estelar: embarcando na Nave-Mãe e abrindo o Mapa do Universo!");
                    OpenUniverseMapFromAnywhere();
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

            // Mapa Cósmico 2D legado removido: pedir o mapa leva ao Voo 3D com o Mapa do Universo holográfico.
            if (TerraNovaFlowRules.ShouldOpenUniverseMapOnArrival(mode))
            {
                OpenUniverseMapFromAnywhere();
                return;
            }

            // A Tela da Base Planetária (Terra Nova / Produção) fica reservada até conquistar o 1º planeta!
            if (mode == GameModeState.FarmAndExplore &&
                !Session.IsInChapter01KharDun &&
                !Session.IsInsideMotherShip &&
                !Session.CanAccessPlanetaryBase(DevModeController.IsDevModeEnabled))
            {
                ExclusiveUI?.Feedback?.ShowToast(
                    "Base Planetária bloqueada! Conquiste seu 1º planeta na galáxia para fundar sua Base.",
                    CombatFeedbackStyle.AchievementToast,
                    3.0f);
                if (Session.Journey != null && Session.Journey.MotherShipUnlocked)
                {
                    EnterMotherShipHub();
                }
                return;
            }

            bool isMapTransition = Session.CurrentMode != mode && mode == GameModeState.FarmAndExplore;

            Action applySwitch = () =>
            {
                if (isMapTransition || mode != GameModeState.FarmAndExplore)
                    ClearSurfaceClickMove();
                Session.CurrentMode = mode;
                if (mode != GameModeState.FarmAndExplore)
                    SyncHeroMountRig(false);
                _dirtyVisual = true;
                RefreshVisualsNow();
                _hud.RefreshAll();
            };

            if (isMapTransition && ExclusiveUI?.MapLoading != null && Application.isPlaying)
            {
                string loadingMapId = TerraNovaFlowRules.ResolveLoadingMapId(Session.ActivePlanet?.PlanetId);
                ExclusiveUI.MapLoading.TransitionToMap(Session, loadingMapId, applySwitch);
            }
            else
            {
                applySwitch();
            }
        }

        public bool TryOpenNearbyTreasureChest()
        {
            if (Session == null) return false;
            string planetId = Session.IsInChapter01KharDun
                ? "planet_khardun"
                : (Session.ActivePlanet != null ? Session.ActivePlanet.PlanetId : "planet_terra_verde");

            float wx = Session.HeroWorldX * PlanetSurfaceRenderer.TileScale;
            float wz = Session.HeroWorldZ * PlanetSurfaceRenderer.TileScale;
            var nearChest = TreasureChestCatalog.FindNearestUnopenedChest(planetId, Session.TreasureChests, wx, wz, 3.6f);
            if (nearChest == null) return false;

            BeginInteractiveChestOpen(nearChest.ChestId);
            return true;
        }

        /// <summary>
        /// Sequência oficial de abertura interativa de Baú (Clique do Mouse ou Tecla E):
        /// 1) Balança o baú 3D para um lado e para o outro + intensifica o brilho e partículas.
        /// 2) No clímax do brilho, rola o loot (1x Comum / 3x Super Baú) e abre a Tela do Loot do Baú!
        /// </summary>
        public void BeginInteractiveChestOpen(string chestId)
        {
            if (Session == null || string.IsNullOrWhiteSpace(chestId)) return;
            if (Session.TreasureChests != null && Session.TreasureChests.IsOpened(chestId))
                return;

            Action onFlashClimax = () =>
            {
                var res = Session.TryOpenTreasureChest(chestId, out var chestResult);
                if (res.Ok && chestResult != null)
                {
                    if (ExclusiveUI?.ChestLootModal != null)
                        ExclusiveUI.ChestLootModal.ShowLoot(chestResult);
                    LootFeedOverlay.PresentChest(chestResult);

                    _dirtyVisual = true;
                    RefreshVisualsNow();
                    _hud?.RefreshAll();
                }
                else
                {
                    _surfaceRenderer?.TreasureChestController?.GetInteractable(chestId)?.RevertFailedOpen();
                    if (!string.IsNullOrEmpty(res.Message))
                        ExclusiveUI?.Feedback?.ShowToast(res.Message, CombatFeedbackStyle.NormalDamage);
                }
            };

            if (_surfaceRenderer != null && _surfaceRenderer.TreasureChestController != null)
            {
                _surfaceRenderer.TreasureChestController.TryStartChestOpenAnimation(chestId, onFlashClimax);
            }
            else
            {
                onFlashClimax();
            }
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
            if (Session?.Combat != null)
                Session.Combat.IsTacticalPaused = false;
            _hud?.RefreshAll();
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

        /// <summary>
        /// Único caminho para "mapa"/"espaço" fora do voo: embarca na Nave-Mãe (Voo Espacial 3D) e abre o
        /// Mapa do Universo holográfico com piloto automático. Substitui o Mapa Cósmico 2D legado.
        /// </summary>
        public void OpenUniverseMapFromAnywhere()
        {
            if (Session == null) return;
            if (Session.CurrentMode == GameModeState.SpaceFlight3D)
            {
                _spaceFlightHud?.SetStarMapExpanded(true);
                return;
            }
            if (Session.Journey != null && !Session.Journey.MotherShipUnlocked && !DevModeController.IsDevModeEnabled)
            {
                if (Session.CurrentMode == GameModeState.StarMap)
                    Session.CurrentMode = TerraNovaFlowRules.SanitizeRestoredMode(Session.CurrentMode);
                ExclusiveUI?.Feedback?.ShowToast("A Nave-Mãe ainda não foi liberada na sua jornada.", CombatFeedbackStyle.NormalDamage, 2.6f);
                _dirtyVisual = true;
                return;
            }
            _hud?.ToggleTab(HudTab.None);
            var res = Session.ReturnToShipFromPlanet();
            if (!res.Ok)
            {
                if (Session.CurrentMode == GameModeState.StarMap)
                    Session.CurrentMode = TerraNovaFlowRules.SanitizeRestoredMode(Session.CurrentMode);
                ExclusiveUI?.Feedback?.ShowToast(res.Message, CombatFeedbackStyle.NormalDamage);
                _dirtyVisual = true;
                return;
            }
            BeginSpaceFlightEntryWithLoadingAndVideo(openStarMapAfterVideo: true);
        }

        public void TravelToSelectedPlanet()
        {
            // A única maneira de alcançar e pousar nos planetas é pilotando a Nave-Mãe no Voo Espacial 3D.
            LaunchSpaceFlight3D();
        }

        public void OpenCharacterModal(string unitId = null)
        {
            if (!string.IsNullOrEmpty(unitId))
                SelectedJobsUnitId = unitId;

            if (ExclusiveUI?.SplitCharacterModal != null)
            {
                if (Session != null)
                {
                    ExclusiveUI.SplitCharacterModal.SetSession(Session);
                    ExclusiveUI.SplitCharacterModal.SetMedicalBackpack(Session.MedicalBackpack);
                }
                ExclusiveUI.SplitCharacterModal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Inventory);
            }
        }

        public void ToggleCharacterModal()
        {
            if (ExclusiveUI?.SplitCharacterModal != null)
            {
                if (Session != null)
                {
                    ExclusiveUI.SplitCharacterModal.SetSession(Session);
                    ExclusiveUI.SplitCharacterModal.SetMedicalBackpack(Session.MedicalBackpack);
                }
                ExclusiveUI.SplitCharacterModal.Toggle(PlanetDiscover.Presentation.UI.CharacterModalTab.Inventory);
            }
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
            if (Session == null) return;
            bool ok = Session.StartBaseModuleUpgrade(module, out string msg);
            if (ok)
                _surfaceRenderer?.LiveHeroAnimator?.TriggerActionById("pegaritensnasfabricas");
            Session.Log(msg);
            ExclusiveUI?.Feedback?.ShowToast(
                msg,
                ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage);
            _surfaceRenderer?.ForceRefreshBuildingUpgradeVfx();
            _hud?.RefreshAll();
            _conquestHud?.RefreshNow(force: true);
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
            int mineTx = Session.HeroMapTile.X;
            int mineTz = Session.HeroMapTile.Z;
            bool foundMine = false;
            var fp = Session.GetActiveBaseFootprint();
            if (fp != null && fp.Buildings != null)
            {
                for (int i = 0; i < fp.Buildings.Count; i++)
                {
                    if (string.Equals(fp.Buildings[i].BuildingId, "planetary_mine", StringComparison.OrdinalIgnoreCase))
                    {
                        mineTx = fp.Buildings[i].OriginX;
                        mineTz = fp.Buildings[i].OriginZ;
                        foundMine = true;
                        break;
                    }
                }
            }

            if (!foundMine)
            {
                // Se o jogador ainda não ergueu a Mina Planetária no Modo Construção, extrai diretamente via facility do planeta
                if (Session.ActivePlanet != null)
                {
                    string directMsg = Session.ResourceMine.MineDirectlyAtFacility(Session.ActivePlanet, Session.Inventory, new System.Random());
                    Session.Log(directMsg);
                }
                else
                {
                    Session.Log("Construa a Mina Planetária no Modo Construção [B] para extrair recursos aqui!");
                }
            }
            else
            {
                var res = Session.PerformFarmTool("mine", mineTx, mineTz);
                if (!res.Ok) Session.Log(res.Message);
            }
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        private PlanetNode ResolvePlanetAndRegisterIfExtra(string planetId)
        {
            if (Session?.Galaxy == null || string.IsNullOrWhiteSpace(planetId)) return null;
            string cleanId = planetId.Trim();
            if (StarGalaxySystem.IsSecretCampaignPlanetId(cleanId))
                Session.Galaxy.EnsureSecretCampaignPlanetRegistered(cleanId);
            if (StarGalaxySystem.IsExtraCosmosConquestPlanetId(cleanId))
                Session.Galaxy.EnsureExtraConquestPlanetRegistered(cleanId);
            var node = Session.Galaxy.GetPlanetOrSecret(cleanId);
            if (node != null && !string.IsNullOrWhiteSpace(node.PlanetId))
            {
                if (StarGalaxySystem.IsSecretCampaignPlanetId(node.PlanetId))
                    node = Session.Galaxy.EnsureSecretCampaignPlanetRegistered(node.PlanetId) ?? node;
                if (StarGalaxySystem.IsExtraCosmosConquestPlanetId(node.PlanetId))
                    node = Session.Galaxy.EnsureExtraConquestPlanetRegistered(node.PlanetId) ?? node;
            }
            return node;
        }

        private int GetPrimaryHeroLevelForConquest()
        {
            if (Session?.PlayerSquad == null || Session.PlayerSquad.Count == 0) return 1;
            int lv = 1;
            for (int i = 0; i < Session.PlayerSquad.Count; i++)
            {
                var u = Session.PlayerSquad[i];
                if (u != null && u.Level > lv) lv = u.Level;
            }
            return lv;
        }

        private bool CanOpenPlanetaryConquestBriefing(PlanetNode planet, out string blockReason)
        {
            blockReason = null;
            if (planet == null || string.IsNullOrWhiteSpace(planet.PlanetId))
            {
                blockReason = ConquestLocalization.T(
                    "conquest.invalid_planet",
                    "Planeta inválido para operação de conquista.",
                    "Invalid planet for conquest operation.");
                return false;
            }

            string pid = planet.PlanetId.Trim();
            if (string.Equals(pid, PlanetConquestManager.Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase)
                || TerraNovaOrbitalEntryRules.IsKharDunPlanetId(pid))
            {
                blockReason = ConquestLocalization.T(
                    "conquest.khardun_blocked",
                    "Khar-Dûn é o planeta de origem e não suporta conquista planetária.",
                    "Khar-Dûn is the origin planet and does not support planetary conquest.");
                return false;
            }

            bool isNonRtsSecret = TerraNovaOrbitalEntryRules.IsSecretPlanetAetherId(pid)
                || (SecretPlanetSceneCatalog.TryGetByPlanetId(pid, out var secretSpec) && secretSpec != null && !secretSpec.SupportsPlanetaryConquestRts);
            if (isNonRtsSecret)
            {
                blockReason = ConquestLocalization.Format(
                    "conquest.secret_non_rts",
                    "{0} é um santuário secreto e não suporta conquista planetária RTS.",
                    "{0} is a secret sanctuary and does not support RTS planetary conquest.",
                    planet.Name);
                return false;
            }

            var rec = Session?.PlanetConquest?.GetRecord(pid);
            if (rec != null && rec.IsConquered)
            {
                blockReason = ConquestLocalization.Format(
                    "conquest.already_conquered",
                    "{0} já foi conquistado.",
                    "{0} is already conquered.",
                    planet.Name);
                return false;
            }

            bool devOverride = DevModeController.IsDevModeEnabled;
            int heroLevel = GetPrimaryHeroLevelForConquest();
            if (!devOverride && heroLevel < planet.RequiredMinLevel)
            {
                blockReason = ConquestLocalization.Format(
                    "conquest.level_required",
                    "BLOQUEADO POR NÍVEL: {0} exige Herói Nível {1} (atual: Nv. {2}).",
                    "LEVEL LOCKED: {0} requires Hero Level {1} (current: Lv. {2}).",
                    planet.Name,
                    planet.RequiredMinLevel,
                    heroLevel);
                return false;
            }

            bool isTerraNova = TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(pid);
            bool orbitCleared = isTerraNova
                ? (rec != null && rec.OrbitCleared && rec.Stage != PlanetConquestStage.OrbitalContested)
                : (rec != null
                    ? (rec.OrbitCleared && rec.Stage != PlanetConquestStage.OrbitalContested)
                    : (planet.OrbitalDefenseCleared || !planet.IsColonized));
            if (!devOverride && !orbitCleared)
            {
                blockReason = ConquestLocalization.Format(
                    "conquest.orbital_blocked",
                    "Órbita de {0} sob patrulha hostil! Destrua a frota orbital antes de iniciar a conquista.",
                    "{0}'s orbit is under hostile patrol! Clear the orbital fleet before starting conquest.",
                    planet.Name);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Abre o Modal AAA da Sala de Guerra de Conquista Planetária (Modo StarCraft + LoL + Warcraft)
        /// para o planeta selecionado e dispara a batalha RTS (Base ANU vs Base Arconde).
        /// </summary>
        public void OpenPlanetaryConquestBriefing(string planetId = null)
        {
            if (Session == null || Session.Galaxy == null) return;
            string targetId = string.IsNullOrWhiteSpace(planetId)
                ? (Session.ActivePlanet != null ? Session.ActivePlanet.PlanetId : PlanetConquestManager.RecommendedFirstBasePlanetId)
                : planetId;
            var planet = ResolvePlanetAndRegisterIfExtra(targetId) ?? Session.ActivePlanet;
            if (!CanOpenPlanetaryConquestBriefing(planet, out string blockReason))
            {
                if (!string.IsNullOrWhiteSpace(blockReason))
                {
                    ExclusiveUI?.Feedback?.ShowToast(blockReason, CombatFeedbackStyle.NormalDamage);
                    Session.Log("[Conquista] " + blockReason);
                }
                return;
            }

            var modal = PlanetDiscover.Presentation.UI.PlanetaryConquest.PlanetaryConquestBriefingModalView.GetOrCreate(transform);
            modal.Show(Session, planet, (pid, diff) =>
            {
                var p = ResolvePlanetAndRegisterIfExtra(pid) ?? planet;
                if (!CanOpenPlanetaryConquestBriefing(p, out string launchBlockReason))
                {
                    if (!string.IsNullOrWhiteSpace(launchBlockReason))
                    {
                        ExclusiveUI?.Feedback?.ShowToast(launchBlockReason, CombatFeedbackStyle.NormalDamage);
                        Session?.Log("[Conquista] " + launchBlockReason);
                    }
                    return;
                }
                string resolvedPid = p != null && !string.IsNullOrWhiteSpace(p.PlanetId) ? p.PlanetId : pid;
                int tier = p != null ? Mathf.Max(1, p.DangerLevel) : 1;
                string pName = p != null ? p.Name : ConquestLocalization.T("conquest.hostile_planet", "Planeta Hostil", "Hostile Planet");
                SyncHeroMountRig(false);
                PlanetDiscover.Presentation.SquadBattle.SquadBattleLauncher.LaunchPlanetaryConquest(
                    Session,
                    resolvedPid,
                    pName,
                    tier,
                    diff,
                    onComplete: won =>
                    {
                        if (this == null) return;
                        _dirtyVisual = true;
                        if (Session != null && _surfaceRenderer?.MothershipController != null)
                        {
                            bool activeConquered = Session.IsActivePlanetConquered
                                || (won && Session.ActivePlanet != null && string.Equals(Session.ActivePlanet.PlanetId, resolvedPid, StringComparison.OrdinalIgnoreCase));
                            _surfaceRenderer.MothershipController.ConfigureConquestMode(activeConquered);
                        }
                        _conquestHud?.RefreshNow(force: true);
                        _hud?.RefreshAll();
                    });
            });
        }

        /// <summary>
        /// Atualiza a cena de superfície e entra direto no Modo Base após a vitória na Conquista Planetária!
        /// </summary>
        public void RefreshAfterPlanetaryConquest(bool victory)
        {
            if (Session == null) return;
            if (victory)
            {
                if (_surfaceRenderer?.MothershipController != null)
                    _surfaceRenderer.MothershipController.ConfigureConquestMode(planetAlreadyConquered: true);
                string colonyName = Session.ActivePlanet?.Name
                    ?? ConquestLocalization.T("conquest.your_colony", "sua Colônia", "your Colony");
                ExclusiveUI?.Feedback?.ShowToast(
                    ConquestLocalization.Format(
                        "conquest.victory_base_unlocked",
                        "CONQUISTA PLANETÁRIA CONCLUÍDA! Modo Base & Coletores Warcraft liberados em {0}!",
                        "PLANETARY CONQUEST COMPLETE! Base Mode & Warcraft Harvesters unlocked on {0}!",
                        colonyName),
                    CombatFeedbackStyle.AchievementToast);
            }
            _dirtyVisual = true;
            _conquestHud?.RefreshNow(force: true);
            _hud?.RefreshAll();
        }

        public void SendDiplomaticGift()
        {
            if (Session?.Trade == null || Session.ActivePlanet == null || Session.Inventory == null) return;
            bool ok = Session.Trade.OfferDiplomaticGift(Session.ActivePlanet.ControllingFaction, 50, Session.Inventory, out string msg);
            if (ok)
            {
                _surfaceRenderer?.LiveHeroAnimator?.TriggerActionById("negociando");
                AudioManager?.PlaySfx(GameSfxKind.UiSovereignsCoin, 0.75f);
                Session.NotifyStateChanged();
            }
            else
            {
                Debug.LogWarning($"[GameBootstrapController] SendDiplomaticGift failed: {msg}");
                ExclusiveUI?.Feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.6f);
            }
            Session.Log(msg);
            _hud?.RefreshAll();
        }

        public void BuyMarketItem(string itemId)
        {
            if (Session?.Trade == null || Session.ActivePlanet == null || Session.Inventory == null) return;
            bool ok = Session.Trade.BuyFromPlanet(itemId, 1, Session.ActivePlanet, Session.Inventory, Session.Events.IsNomadMerchantActive, out string msg);
            if (ok)
            {
                _surfaceRenderer?.LiveHeroAnimator?.TriggerActionById("negociando");
                AudioManager?.PlaySfx(GameSfxKind.UiSovereignsCoin, 0.75f);
                Session.NotifyTradeCompleted(1);
            }
            else
            {
                Debug.LogWarning($"[GameBootstrapController] BuyMarketItem failed: {msg}");
                ExclusiveUI?.Feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.6f);
            }
            Session.Log(msg);
            _hud?.RefreshAll();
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
            Session.TryCompleteInterplanetaryContract(contractId);
            _hud.RefreshAll();
        }

        public void SignFactionTradePact(FactionId faction)
        {
            _surfaceRenderer.LiveHeroAnimator?.TriggerActionById("negociando");
            Session.TrySignFactionTradePact(faction);
            _hud.RefreshAll();
        }

        public void BuyAnimal(AnimalSpecies species)
        {
            if (Session?.Livestock == null || Session.Inventory == null || Session.Upgrades == null) return;
            bool ok = Session.Livestock.BuyAnimal(species, null, Session.Inventory, Session.Upgrades.BarnLevel, out string msg);
            if (ok)
            {
                AudioManager?.PlaySfx(GameSfxKind.UiSovereignsCoin, 0.75f);
                _dirtyVisual = true;
                Session.NotifyStateChanged();
            }
            else
            {
                Debug.LogWarning($"[GameBootstrapController] BuyAnimal failed: {msg}");
                ExclusiveUI?.Feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.6f);
            }
            Session.Log(msg);
            _hud?.RefreshAll();
        }

        public void CareAndCollectAnimal(string animalId)
        {
            if (Session?.Livestock == null) return;
            bool any = false;
            bool collected = false;
            if (Session.Livestock.CollectProduct(animalId, Session.Inventory, out string colMsg)) { any = true; collected = true; Session.Log(colMsg); }
            if (Session.Livestock.FeedAnimal(animalId, Session.Inventory, out string feedMsg)) { any = true; Session.Log(feedMsg); }
            if (Session.Livestock.PetAnimal(animalId, out string petMsg)) { any = true; Session.Log(petMsg); }
            if (any)
            {
                DailyMissionSystem.NotifyProgress(Session.DailyMissions, DailyTaskType.CareForFarmOrAnimals, 1);
                Session?.NotifyStateChanged();
                if (collected) Session?.TryAutoPersistActiveCampaignSlot();
            }
            _hud?.RefreshAll();
        }

        private void OnDisable()
        {
            ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
        }

        private void OnDestroy()
        {
            ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
            SuppressWorldRefreshDuringManualSlotLoad = false;
            _lastAutoRequestedBgmTrack = GameBgmTrack.None;
            _wasInFrontend = false;
            SplitCharacterModalPanel.OnUnitEquipmentChanged -= HandleModalUnitEquipmentChanged;
            MapTransitionLoadingController.OnBeforeFadeOut -= HandleLoadingBeforeFadeOut;
            if (OnlineClient != null && _leaderboardReceivedHandler != null)
                OnlineClient.OnLeaderboardReceived -= _leaderboardReceivedHandler;
            if (_spaceFlightWorld != null)
            {
                if (_spaceFlightToastHandler != null)
                    _spaceFlightWorld.OnToastMessage -= _spaceFlightToastHandler;
                _spaceFlightWorld.OnRequestLandOrConquerPlanet -= LandOrConquerFromSpaceFlight;
                _spaceFlightWorld.OnRequestPlanetaryConquestBattle -= OpenPlanetaryConquestBriefing;
                _spaceFlightWorld.OnRequestReturnToMotherShip -= HandleSpaceFlightReturnOrCloseMenu;
                _spaceFlightWorld.OnAct1CutsceneStateChanged -= HandleAct1CutsceneStateChanged;
                _spaceFlightWorld.OnFrontierSurfaceStateChanged -= HandleFrontierSurfaceStateChanged;
            }
            if (_surfaceRenderer?.MothershipController != null)
                _surfaceRenderer.MothershipController.OnLandingMetamorphosisCompleted -= HandleMothershipLandingMetamorphosisCompleted;
            if (_baseBuildMode != null)
                _baseBuildMode.OnOpenStateChanged -= HandleBaseBuildModeOpenStateChanged;
            UIInputBlocker.SetModalOpen("SpaceFlightLaunchVideo", false);
            InvulnerabilityGuard.ClearSceneScopedOwners();
            if (_surfaceHotbarCaster != null)
                SkillHotbarInput.Unregister(_surfaceHotbarCaster);
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            if (Session != null)
            {
                if (Session.IsMounted)
                    Session.SetMounted(false);
                Session.OnPlanetConquestCompleted -= HandlePlanetConquestCompleted;
                Session.OnInventoryOverloaded -= HandleInventoryOverloaded;
                if (_sessionStateChangedHandler != null)
                    Session.OnStateChanged -= _sessionStateChangedHandler;
                if (_sessionLogAddedHandler != null)
                    Session.OnLogAdded -= _sessionLogAddedHandler;
                if (_potionBuffAppliedHandler != null)
                    Session.OnPotionBuffApplied -= _potionBuffAppliedHandler;
                if (_unitLeveledUpHandler != null)
                    Session.OnUnitLeveledUp -= _unitLeveledUpHandler;
                Session.OnSuperChestDropped -= HandleSuperChestDropped;
                Session.OnArenaVictoryReady -= HandleArenaVictoryReady;
                Session.OnWorldMonsterLootDropped -= HandleWorldMonsterLootDropped;
                Session.OnPlayerRespawnedFromDeath -= HandlePlayerRespawnedFromDeath;
                Session.OnSurvivalWarning -= HandleSurvivalWarning;
                Session.OnSurvivalGameOver -= HandleSurvivalGameOver;
                // Preserva a sessão ativa quando ela está sendo transferida para outra cena (Khar-Dûn / Nave-Mãe)!
                if (!ReferenceEquals(KharDunSceneRuntimeController.SharedPhase1Session, Session))
                    Session.Dispose();
            }
        }

        private void HandleModalUnitEquipmentChanged(CombatUnitState unit)
        {
            if (this == null || !isActiveAndEnabled || Session == null || Session.PlayerSquad == null || Session.PlayerSquad.Count == 0)
                return;
            if (unit != null)
            {
                bool belongsToSquad = false;
                for (int i = 0; i < Session.PlayerSquad.Count; i++)
                {
                    var member = Session.PlayerSquad[i];
                    if (ReferenceEquals(member, unit)
                        || (member != null && string.Equals(member.UnitId, unit.UnitId, StringComparison.OrdinalIgnoreCase)))
                    {
                        belongsToSquad = true;
                        break;
                    }
                }
                if (!belongsToSquad)
                    return;
            }
            Session.SyncSquadWeaponMasteryBonuses();
            _surfaceRenderer?.RefreshLiveHeroEquipment(Session);
            _dirtyVisual = true;
            _hud?.RefreshAll();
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

        private string _activeTerraNovaAutoCheckpointDiscId;

        private void TickTerraNovaCheckpointProximityAutoSave()
        {
            if (!Application.isPlaying || Session == null) return;
            if (Session.CurrentMode != GameModeState.FarmAndExplore
                || Session.IsInChapter01KharDun
                || IsAnyOverlayOrBuildMenuOpen
                || PlanetDiscover.Core.Dream.DreamWorldState.IsDreaming)
            {
                return;
            }

            var vault = Session.CheckpointVault;
            if (vault == null) return;

            string planetId = Session.ActivePlanet?.PlanetId ?? "planet_terra_verde";
            var heroPos = new CosmicVec3(Session.HeroWorldX, 0f, Session.HeroWorldZ);
            var activeDisc = vault.FindNearestActiveDisc(planetId, heroPos);
            if (activeDisc == null)
            {
                if (!string.IsNullOrEmpty(_activeTerraNovaAutoCheckpointDiscId))
                {
                    bool stillNearRearm = false;
                    for (int i = 0; i < vault.Discs.Count; i++)
                    {
                        var d = vault.Discs[i];
                        if (!string.Equals(d.DiscId, _activeTerraNovaAutoCheckpointDiscId, StringComparison.Ordinal))
                            continue;
                        if (CosmicVec3.Distance(heroPos, d.Position3D) < d.ActivationRadius + 2.2f)
                            stillNearRearm = true;
                        break;
                    }
                    if (!stillNearRearm)
                        _activeTerraNovaAutoCheckpointDiscId = null;
                }
                return;
            }

            if (string.Equals(_activeTerraNovaAutoCheckpointDiscId, activeDisc.DiscId, StringComparison.Ordinal))
                return;

            _activeTerraNovaAutoCheckpointDiscId = activeDisc.DiscId;
            Session.CurrentSaveSceneName = "PlanetDiscover";
            if (Session.TrySaveAtCheckpoint(out string cpMsg, out bool saved) && saved)
            {
                string bannerLabel = Session.ActiveSaveSlot >= 1
                    ? LocalizationCatalog.T($"JOGO SALVO · Slot {Session.ActiveSaveSlot}", $"GAME SAVED · Slot {Session.ActiveSaveSlot}", Session.ActiveLanguage)
                    : LocalizationCatalog.T("JOGO SALVO · Checkpoint", "GAME SAVED · Checkpoint", Session.ActiveLanguage);
                ExclusiveUI?.CheckpointBanner?.ShowBanner(bannerLabel);
                ExclusiveUI?.Feedback?.ShowToast(cpMsg, CombatFeedbackStyle.AchievementToast, 3.4f);
                _hud?.RefreshAll();
            }
        }

        public void SaveGame()
        {
            if (Session == null) return;
            if (!Session.IsInChapter01KharDun)
                Session.CurrentSaveSceneName = "PlanetDiscover";
            Session.TrySaveAtCheckpoint(out string msg, out bool saved);
            ExclusiveUI?.Feedback?.ShowToast(
                msg,
                saved ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.CriticalDamage,
                2.8f);
            _hud?.RefreshAll();
            int slotNum = Session.ActiveSaveSlot >= 1
                ? Session.ActiveSaveSlot
                : TryParseSlotNumber(Session.ActiveCheckpointSlot);
            SaveLoadAlertModal.ShowSaveResult(
                saved,
                slotNum,
                msg,
                FindManualSlotSummary(slotNum),
                Session.CurrentSaveLocationLabel);
        }

        public void LoadGame()
        {
            if (Session == null || SaveRepo == null) return;
            string slotToLoad = SaveRepo.Exists(Session.ActiveCheckpointSlot)
                ? Session.ActiveCheckpointSlot
                : "save_slot_1";
            bool ok = false;
            string errMsg = null;
            try
            {
                ok = SaveRepo.Load(Session, slotToLoad);
            }
            catch (Exception ex)
            {
                errMsg = ex.Message;
                Session.Log(ex.Message);
            }

            string feedback = ok
                ? (LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage)
                    ? "Jogo carregado do último checkpoint!"
                    : "Game loaded from last checkpoint!")
                : (!string.IsNullOrWhiteSpace(errMsg)
                    ? errMsg
                    : (LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage)
                        ? "Nenhum save válido encontrado ainda."
                        : "No valid save found yet."));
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
            int slotNum = TryParseSlotNumber(slotToLoad);
            SaveLoadAlertModal.ShowLoadResult(
                ok,
                slotNum,
                feedback,
                ok ? FindManualSlotSummary(slotNum) : null,
                Session.CurrentSaveLocationLabel);
        }

        private static int TryParseSlotNumber(string slotId)
        {
            if (string.IsNullOrWhiteSpace(slotId)) return 1;
            for (int i = slotId.Length - 1; i >= 0; i--)
            {
                if (char.IsDigit(slotId[i]))
                    return Mathf.Clamp(slotId[i] - '0', 1, 4);
            }
            return 1;
        }

        private SaveSlotSummary FindManualSlotSummary(int slotIdx)
        {
            if (Session == null) return null;
            var list = Session.ListManualSaveSlots();
            if (list == null) return null;
            for (int i = 0; i < list.Length; i++)
                if (list[i] != null && list[i].SlotIndex == slotIdx) return list[i];
            return null;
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

        // --- 4 Pilares Oficiais: Crônicas de ANU, Secundárias/Classes, Diárias (Pó de Estrela) & Buff de Poções ---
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
            var res = Session.ClaimCurrentMainStoryChapter(cosmeticOrChoiceArg);
            if (res.Ok) _surfaceRenderer?.LiveHeroAnimator?.TriggerActionById("comemoracao");
            else Session.Log(res.Message);
            _dirtyVisual = true;
            _hud?.RefreshAll();
        }

        // --- Arena Fechada Livre 360° (Combate Híbrido FFXI + Leis do FFT — Teclado + Gamepad!) ---
        private void HandleFreeRoamArenaInput(float dt)
        {
            if (Session.ArenaCombat == null || Session.ArenaCombat.IsTacticalPaused) return;

            Vector2 move = DesktopInputRouter.GetMoveVector();
            float inputX = move.x;
            float inputZ = move.y;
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
            ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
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
            Action enterArena = () =>
            {
                ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
                var res = Session.StartWhiteboxCombatSandbox();
                if (!res.Ok) Session.Log(res.Message);
                _dirtyVisual = true;
                RefreshVisualsNow();
                _cameraRig?.SnapToFocus(PlanetSurfaceRenderer.TileToWorldPos(0f, -1.5f, 1.2f));
                _hud?.RefreshAll();
                ExclusiveUI?.Feedback?.ShowToast("CENÁRIO BRANCO: Colinas Cubo + 3 Monstros + Party (1–5)!", CombatFeedbackStyle.AchievementToast);
            };

            if (ExclusiveUI?.MapLoading != null)
                ExclusiveUI.MapLoading.TransitionToMap(Session, "arena_whitebox_combat", enterArena);
            else
                enterArena();
        }

        public void EnterMountTestArena(string mountId, bool startInFlight)
        {
            if (Session == null) return;
            Session.EnsureStarterMountsOwned();
            string targetId = string.IsNullOrWhiteSpace(mountId)
                ? (Session.Inventory != null ? Session.Inventory.EquippedMountId : null)
                : mountId.Trim();
            if (!string.IsNullOrWhiteSpace(targetId))
                Session.EquipMount(targetId);

            _pendingTestMountId = Session.EquippedMountId;
            _pendingTestMountFlight = startInFlight;
            EnterWhiteboxCombatTestArena();
            if (ExclusiveUI?.MapLoading == null)
                TryApplyPendingTestMount();
        }

        private void TryApplyPendingTestMount()
        {
            if (string.IsNullOrEmpty(_pendingTestMountId) || Session == null) return;
            if (!Session.IsWhiteboxSandboxArena) return;
            if (!IsSurfaceMountAllowedNow()) return;

            GameObject hostGo = ResolveActiveMountHostObject();
            if (hostGo == null) return;
            if (_heroMountRig == null || _heroMountRigHost != hostGo)
                SyncHeroMountRig(true);
            if (_heroMountRig == null) return;

            string mountId = _pendingTestMountId;
            bool startInFlight = _pendingTestMountFlight;
            _pendingTestMountId = null;
            _pendingTestMountFlight = false;

            Session.EnsureStarterMountsOwned();
            if (!string.IsNullOrWhiteSpace(mountId))
                Session.EquipMount(mountId);

            string activeSceneName = SceneManager.GetActiveScene().name;
            string mountScene = !string.IsNullOrWhiteSpace(activeSceneName) && MountCatalog.IsMountAllowedInScene(activeSceneName)
                ? activeSceneName
                : "PlanetDiscover";

            if (Session.SetMounted(true, mountScene))
            {
                bool isFlight = Session.ActiveMountMode == MountTravelMode.Flight;
                if (startInFlight != isFlight)
                    Session.ToggleMountTravelMode();
            }
        }

        /// <summary>
        /// Vincula a sessão e o repositório de saves ao Banco de Dados exclusivo do Login autenticado.
        /// Tudo que o usuário fizer ficará salvo dentro da pasta do BD desse login!
        /// </summary>
        public void OnUserAccountAuthenticated(LocalAccountRecord account, LocalJsonSaveRepository userRepo)
        {
            if (account == null || Session == null) return;

            string prevId = Session.ActiveAccountId;
            PlanetDiscover.Core.Monsters.StrategicMiniBossRespawnTracker.Shared.ResetAll();
            InvulnerabilityGuard.ResetAll();
            Session.ResetCampaignIdentityForNewGame();
            KharDunSceneRuntimeController.SharedPhase1Session = null;
            SaveRepo = userRepo ?? new LocalJsonSaveRepository();
            Session.ConfigureSaveRepository(SaveRepo);
            Session.ActiveAccountId = account.AccountId;
            Session.ResetConquestPendingQueueForAccountSwitch(prevId, account.AccountId);
            PlanetDiscover.Presentation.Input.GameInputBindings.LoadForAccount(account.AccountId);
            if (Session.PvPProfile != null)
            {
                Session.PvPProfile.PlayerId = account.AccountId;
                Session.PvPProfile.DisplayName = account.Username;
            }
            try
            {
                Session.FlushPendingConquestOpsAndRefresh(synced =>
                {
                    if (!synced || this == null) return;
                    _dirtyVisual = true;
                    _hud?.RefreshAll();
                    _conquestHud?.RefreshNow(force: true);
                });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GameBootstrapController] Falha ao sincronizar fila de conquista no login: " + ex.Message);
            }

            bool hasSave = Session.HasAnySavedGame();
            ExclusiveUI?.LoginAndMenu?.RefreshContinueButtonAvailability(hasSave);
            ExclusiveUI?.Feedback?.ShowToast(
                $"Conta '{account.Username}' conectada ao BD exclusivo!",
                CombatFeedbackStyle.AchievementToast,
                2.5f);
        }

        /// <summary>
        /// Etapa 2 da Jornada Limpa: confirma a Criação do Herói (Príncipe / Princesa + Nome)
        /// e limpa qualquer override DEV antes de iniciar o Prólogo.
        /// </summary>
        public void ConfirmNewGameHeroCreation(string heroName, bool isFemale, string portraitId = null)
        {
            PendingCrossSceneSpaceFlightLaunch = false;
            GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
            PlanetDiscover.Core.Monsters.StrategicMiniBossRespawnTracker.Shared.ResetAll();
            InvulnerabilityGuard.ResetAll();
            GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
            GameSettingsManager.SetHeroGender(isFemale ? HeroProtagonistGender.Female : HeroProtagonistGender.Male);
            Session.ConfigureNewGameHero(heroName, isFemale, portraitId);
            Session?.ResetCampaignOnlineAsync();
            RequestHudRefresh();
        }

        /// <summary>
        /// Etapa 2 da Jornada Limpa (Sistema de Avatar Customizável 14 Corpos + PT Dupla):
        /// aplica o Avatar escolhido no Slot PT 1 e posiciona Kael/Aelira como aliado canônico fixo no Slot PT 2.
        /// </summary>
        public void ConfirmNewGameAvatarCreation(PlanetDiscover.Core.Characters.AvatarCustomizationData avatarData)
        {
            if (avatarData == null)
            {
                ConfirmNewGameHeroCreation("Kael", false, null);
                return;
            }
            PendingCrossSceneSpaceFlightLaunch = false;
            GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
            avatarData.Sanitize();
            PlanetDiscover.Core.Monsters.StrategicMiniBossRespawnTracker.Shared.ResetAll();
            InvulnerabilityGuard.ResetAll();
            GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
            GameSettingsManager.SetHeroGender(avatarData.IsFemale ? HeroProtagonistGender.Female : HeroProtagonistGender.Male);
            var avatarResult = Session.ConfigureNewGameAvatar(avatarData);
            if (avatarResult.Ok)
                Session?.ResetCampaignOnlineAsync();
            RequestHudRefresh();
        }

        public void RequestHudRefresh()
        {
            _dirtyVisual = true;
            _hud?.RefreshAll();
        }

        private int ResolveInitialManualSlotForNewCampaign()
        {
            string cid = Session != null ? Session.EnsureCampaignId() : string.Empty;
            int preferred = Session?.Avatar != null && Session.Avatar.PreferredSaveSlot >= 1 && Session.Avatar.PreferredSaveSlot <= LocalJsonSaveRepository.TotalManualSaveSlots
                ? Session.Avatar.PreferredSaveSlot
                : 0;

            if (SaveRepo == null)
                return preferred >= 1 ? preferred : 1;

            if (preferred >= 1 && SaveRepo.IsManualSlotOwnedByOrEmpty(preferred, cid))
                return preferred;

            int emptySlot = SaveRepo.FindFirstEmptyManualSlot();
            return emptySlot >= 1 ? emptySlot : 0; // 0 = todos os 4 slots ocupados por outras campanhas → não sobrescreve!
        }

        /// <summary>
        /// Etapa 3 → 4 da Jornada Limpa: conclui o Prólogo, grava o progresso inicial no BD do usuário
        /// (em slot vazio ou próprio da campanha, nunca destruindo outro save!) e carrega DIRETAMENTE a cena oficial da Fase 1.
        /// </summary>
        public void CompletePrologueAndStartChapter01()
        {
            ExclusiveUI?.ThemeManager?.CloseAll();
            _isTransitioningOutOfFrontend = true;
            _hud?.SetGameplayHudVisible(false);
            _surfaceRenderer?.SetWorldVisible(false);
            BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(true);

            int initialSlot = ResolveInitialManualSlotForNewCampaign();

            Action persistInitialChapter01 = () =>
            {
                var res = Session.CompletePrologueAndLaunchChapter01();
                if (!res.Ok) Session.Log(res.Message);
                Session.CurrentSaveSceneName = KharDunSceneRuntimeController.SceneNameA;
                const string initialLabel = "Fase 1 — Khar-Dûn (Cratera da Nave)";
                if (SaveRepo != null)
                {
                    if (initialSlot >= 1)
                    {
                        Session.BindActiveSaveSlot(initialSlot);
                        SaveRepo.SaveToSlot(Session, initialSlot, initialLabel);
                    }
                    else
                    {
                        SaveRepo.SaveCampaignAutoCheckpoint(Session, initialLabel);
                    }
                }
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
            };

            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded(KharDunSceneRuntimeController.SceneNameA))
            {
                MapTransitionLoadingController.TransitionToScene(
                    KharDunSceneRuntimeController.SceneNameA,
                    "chapter01_khardun_surface",
                    Session,
                    beforeLoad: persistInitialChapter01);
                return;
            }

            Action launchCh01 = () =>
            {
                persistInitialChapter01();

                // Fallback EditMode / cena única
                _isTransitioningOutOfFrontend = false;
                BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(false);
                _hud?.SetGameplayHudVisible(true);
                _dirtyVisual = true;
                RefreshVisualsNow();
                _cameraRig?.SnapToFocus(PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, Chapter01KharDunState.BaseFloorY));
                ShowCurrentChapter01DialogueUI();
                _hud?.RefreshAll();
                ExclusiveUI?.Feedback?.ShowToast("FASE 1 — KHAR-DÛN: Sobreviva à queda e recupere o Cristal da Matéria!", CombatFeedbackStyle.AchievementToast, 3.2f);
            };

            if (ExclusiveUI?.MapLoading != null && Application.isPlaying)
                ExclusiveUI.MapLoading.TransitionToMap(Session, "chapter01_khardun_surface", launchCh01);
            else
                launchCh01();
        }

        /// <summary>
        /// Resolve a cena exata de destino para uma sessão recém-carregada (usado tanto por Continuar quanto pelo Modal de 4 Slots).
        /// Prioriza <see cref="GameSession.CurrentSaveSceneName"/> (v6+) e recua para a heurística de jornada para saves legados.
        /// </summary>
        public static bool ResolveTargetSceneForSession(GameSession session, out string targetScene, out string loadingMapId)
        {
            targetScene = null;
            loadingMapId = "mothership_hub";
            if (session == null) return false;

            if (session.CurrentMode == GameModeState.SpaceFlight3D)
            {
                targetScene = "PlanetDiscover";
                loadingMapId = "cosmic_universe_map";
                return true;
            }

            string explicitScene = (session.CurrentSaveSceneName ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(explicitScene))
            {
                if (string.Equals(explicitScene, KharDunSceneRuntimeController.SceneNameA, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = KharDunSceneRuntimeController.SceneNameA;
                    loadingMapId = "chapter01_khardun_surface";
                    return true;
                }
                if (string.Equals(explicitScene, KharDunSceneRuntimeController.SceneNameB, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = KharDunSceneRuntimeController.SceneNameB;
                    loadingMapId = "chapter01_khardun_cavern";
                    return true;
                }
                if (string.Equals(explicitScene, KharDunSceneRuntimeController.SceneNameC, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = KharDunSceneRuntimeController.SceneNameC;
                    loadingMapId = "chapter01_khardun_cenarioC";
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.VaelMora.VaelMoraIds.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    PlanetDiscover.Core.VaelMora.VaelMoraFeatureRules.OpenStoryGate(session.Journey != null && session.Journey.Chapter01Completed);
                    targetScene = PlanetDiscover.Core.VaelMora.VaelMoraIds.SceneName;
                    loadingMapId = PlanetDiscover.Core.VaelMora.VaelMoraIds.LoadingMapId;
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.FerrumIX.FerrumIXIds.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Core.FerrumIX.FerrumIXIds.SceneName;
                    loadingMapId = PlanetDiscover.Core.FerrumIX.FerrumIXIds.LoadingMapId;
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.NoZero.NoZeroIds.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Core.NoZero.NoZeroIds.SceneName;
                    loadingMapId = PlanetDiscover.Core.NoZero.NoZeroIds.LoadingMapId;
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SceneName;
                    loadingMapId = PlanetDiscover.Core.MiragemDeVidro.MiragemIds.LoadingMapId;
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SceneName;
                    loadingMapId = PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.LoadingMapId;
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SceneName;
                    loadingMapId = "planet_fenda_destrocos";
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SceneName;
                    loadingMapId = "planet_santuario_eclipse";
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.SceneName;
                    loadingMapId = "planet_mar_nevoa_omega";
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SceneName;
                    loadingMapId = "planet_coracao_anu";
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.EpilogueSceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.EpilogueSceneName;
                    loadingMapId = "planet_porto_livre";
                    return true;
                }
                if (string.Equals(explicitScene, "Scene_MotherShip_Base", StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = "Scene_MotherShip_Base";
                    loadingMapId = "mothership_hub";
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.World.AureaNexoWorldData.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Core.World.AureaNexoWorldData.SceneName;
                    loadingMapId = PlanetDiscover.Core.World.AureaNexoWorldData.MapLoadingId;
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.World.HangarInteriorGridData.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Core.World.HangarInteriorGridData.SceneName;
                    loadingMapId = PlanetDiscover.Core.World.HangarInteriorGridData.LoadingMapId;
                    return true;
                }
                if (SecretPlanetSceneCatalog.TryGetBySceneName(explicitScene, out var secretSceneSpec))
                {
                    targetScene = secretSceneSpec.SceneName;
                    loadingMapId = secretSceneSpec.LoadingMapId;
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.ArchonBase.ArchonBaseWorldData.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Core.ArchonBase.ArchonBaseWorldData.SceneName;
                    loadingMapId = "archon_base";
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Core.Dream.DreamWorldRules.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    int dreamCrystals = PlanetDiscover.Core.Dream.DreamWorldRules.CountCollectedCrystals(session.MainStory?.CollectedSwordFragmentNames);
                    targetScene = PlanetDiscover.Core.Dream.DreamWorldRules.SceneName;
                    loadingMapId = PlanetDiscover.Core.Dream.DreamWorldRules.MapIdForTier(PlanetDiscover.Core.Dream.DreamWorldRules.TierForCrystals(dreamCrystals));
                    return true;
                }
                if (string.Equals(explicitScene, PlanetDiscover.Presentation.SquadBattle.SquadBattleSceneBootstrap.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = PlanetDiscover.Presentation.SquadBattle.SquadBattleSceneBootstrap.SceneName;
                    loadingMapId = "planetary_conquest_rts";
                    return true;
                }
                if (string.Equals(explicitScene, "PlanetDiscover", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
                if (Application.CanStreamedLevelBeLoaded(explicitScene))
                {
                    targetScene = explicitScene;
                    loadingMapId = "mothership_hub";
                    return true;
                }
            }

            bool savedInPhase1 = (session.Journey != null && session.Journey.CurrentStage == PlayerJourneyStage.Chapter01_KharDun)
                                 || session.IsInChapter01KharDun;
            if (savedInPhase1)
            {
                targetScene = KharDunSceneRuntimeController.SceneNameA;
                loadingMapId = "chapter01_khardun_surface";
                if (session.Chapter01Trilogy != null)
                {
                    if (session.Chapter01Trilogy.CenarioBHiddenPortalActive)
                    {
                        targetScene = KharDunSceneRuntimeController.SceneNameC;
                        loadingMapId = "chapter01_khardun_cenarioC";
                    }
                    else if (session.Chapter01Trilogy.CenarioBCaveUnlocked)
                    {
                        targetScene = KharDunSceneRuntimeController.SceneNameB;
                        loadingMapId = "chapter01_khardun_cavern";
                    }
                }
                return true;
            }

            bool savedInVaelMora = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                                   && session.CurrentSaveLocationLabel.IndexOf("Vael-Mora", StringComparison.OrdinalIgnoreCase) >= 0;
            if (savedInVaelMora)
            {
                PlanetDiscover.Core.VaelMora.VaelMoraFeatureRules.OpenStoryGate(session.Journey != null && session.Journey.Chapter01Completed);
                targetScene = PlanetDiscover.Core.VaelMora.VaelMoraIds.SceneName;
                loadingMapId = PlanetDiscover.Core.VaelMora.VaelMoraIds.LoadingMapId;
                return true;
            }

            bool savedInFerrum = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                                 && session.CurrentSaveLocationLabel.IndexOf("Ferrum-IX", StringComparison.OrdinalIgnoreCase) >= 0;
            if (savedInFerrum)
            {
                targetScene = PlanetDiscover.Core.FerrumIX.FerrumIXIds.SceneName;
                loadingMapId = PlanetDiscover.Core.FerrumIX.FerrumIXIds.LoadingMapId;
                return true;
            }

            bool savedInNoZero = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                                 && (session.CurrentSaveLocationLabel.IndexOf("Nó-Zero", StringComparison.OrdinalIgnoreCase) >= 0
                                     || session.CurrentSaveLocationLabel.IndexOf("No-Zero", StringComparison.OrdinalIgnoreCase) >= 0);
            if (savedInNoZero)
            {
                targetScene = PlanetDiscover.Core.NoZero.NoZeroIds.SceneName;
                loadingMapId = PlanetDiscover.Core.NoZero.NoZeroIds.LoadingMapId;
                return true;
            }

            bool savedInMiragem = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                                  && session.CurrentSaveLocationLabel.IndexOf("Miragem de Vidro", StringComparison.OrdinalIgnoreCase) >= 0;
            if (savedInMiragem)
            {
                targetScene = PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SceneName;
                loadingMapId = PlanetDiscover.Core.MiragemDeVidro.MiragemIds.LoadingMapId;
                return true;
            }

            bool savedInSelvaVyr = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                                   && (session.CurrentSaveLocationLabel.IndexOf("Selva de Vyr", StringComparison.OrdinalIgnoreCase) >= 0
                                       || session.CurrentSaveLocationLabel.IndexOf("Selva Venenosa de Vyr", StringComparison.OrdinalIgnoreCase) >= 0);
            if (savedInSelvaVyr)
            {
                targetScene = PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SceneName;
                loadingMapId = PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.LoadingMapId;
                return true;
            }

            bool savedInFenda = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                                && (session.CurrentSaveLocationLabel.IndexOf("Fenda dos Destroços", StringComparison.OrdinalIgnoreCase) >= 0
                                    || session.CurrentSaveLocationLabel.IndexOf("Fenda dos Destrocos", StringComparison.OrdinalIgnoreCase) >= 0);
            if (savedInFenda)
            {
                targetScene = PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SceneName;
                loadingMapId = "planet_fenda_destrocos";
                return true;
            }

            bool savedInEclipse = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                                  && (session.CurrentSaveLocationLabel.IndexOf("Eclipse Perpétuo", StringComparison.OrdinalIgnoreCase) >= 0
                                      || session.CurrentSaveLocationLabel.IndexOf("Eclipse Perpetuo", StringComparison.OrdinalIgnoreCase) >= 0
                                      || session.CurrentSaveLocationLabel.IndexOf("Santuário do Eclipse", StringComparison.OrdinalIgnoreCase) >= 0);
            if (savedInEclipse)
            {
                targetScene = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SceneName;
                loadingMapId = "planet_santuario_eclipse";
                return true;
            }

            bool savedInMarDeNevoa = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                                     && (session.CurrentSaveLocationLabel.IndexOf("Mar de Névoa", StringComparison.OrdinalIgnoreCase) >= 0
                                         || session.CurrentSaveLocationLabel.IndexOf("Mar de Nevoa", StringComparison.OrdinalIgnoreCase) >= 0);
            if (savedInMarDeNevoa)
            {
                targetScene = PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.SceneName;
                loadingMapId = "planet_mar_nevoa_omega";
                return true;
            }

            bool savedInPortoLivre = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                                     && session.CurrentSaveLocationLabel.IndexOf("Porto Livre", StringComparison.OrdinalIgnoreCase) >= 0;
            if (savedInPortoLivre)
            {
                targetScene = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.EpilogueSceneName;
                loadingMapId = "planet_porto_livre";
                return true;
            }

            bool savedInCoracaoAnu = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                                     && (session.CurrentSaveLocationLabel.IndexOf("Coração Estilhaçado de ANU", StringComparison.OrdinalIgnoreCase) >= 0
                                         || session.CurrentSaveLocationLabel.IndexOf("Coração de ANU", StringComparison.OrdinalIgnoreCase) >= 0
                                         || session.CurrentSaveLocationLabel.IndexOf("Coracao de ANU", StringComparison.OrdinalIgnoreCase) >= 0);
            if (savedInCoracaoAnu)
            {
                targetScene = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SceneName;
                loadingMapId = "planet_coracao_anu";
                return true;
            }

            bool savedInAureaNexo = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                                    && (session.CurrentSaveLocationLabel.IndexOf("Áurea-Nexo", StringComparison.OrdinalIgnoreCase) >= 0
                                        || session.CurrentSaveLocationLabel.IndexOf("Áurea Nexo", StringComparison.OrdinalIgnoreCase) >= 0
                                        || session.CurrentSaveLocationLabel.IndexOf("Aurea-Nexo", StringComparison.OrdinalIgnoreCase) >= 0
                                        || session.CurrentSaveLocationLabel.IndexOf("Aurea Nexo", StringComparison.OrdinalIgnoreCase) >= 0
                                        || session.CurrentSaveLocationLabel.IndexOf(PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetNamePt, StringComparison.OrdinalIgnoreCase) >= 0
                                        || session.CurrentSaveLocationLabel.IndexOf(PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetNameEn, StringComparison.OrdinalIgnoreCase) >= 0);
            if (savedInAureaNexo)
            {
                targetScene = PlanetDiscover.Core.World.AureaNexoWorldData.SceneName;
                loadingMapId = PlanetDiscover.Core.World.AureaNexoWorldData.MapLoadingId;
                return true;
            }

            bool savedInHangar360 = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                                    && (session.CurrentSaveLocationLabel.IndexOf("Hangar 360", StringComparison.OrdinalIgnoreCase) >= 0
                                        || session.CurrentSaveLocationLabel.IndexOf("Hangar Espacial", StringComparison.OrdinalIgnoreCase) >= 0
                                        || session.CurrentSaveLocationLabel.IndexOf("Space Hangar", StringComparison.OrdinalIgnoreCase) >= 0
                                        || session.CurrentSaveLocationLabel.IndexOf("Hangar das Naves", StringComparison.OrdinalIgnoreCase) >= 0
                                        || session.CurrentSaveLocationLabel.IndexOf("Ship Hangar", StringComparison.OrdinalIgnoreCase) >= 0);
            if (savedInHangar360)
            {
                targetScene = PlanetDiscover.Core.World.HangarInteriorGridData.SceneName;
                loadingMapId = PlanetDiscover.Core.World.HangarInteriorGridData.LoadingMapId;
                return true;
            }

            bool savedInMotherShip = (session.Journey != null && session.Journey.CurrentStage == PlayerJourneyStage.MotherShipHub)
                                     || session.IsInsideMotherShip
                                     || !session.CanAccessPlanetaryBase(DevModeController.IsDevModeEnabled);
            if (savedInMotherShip)
            {
                targetScene = "Scene_MotherShip_Base";
                loadingMapId = "mothership_hub";
                return true;
            }

            return false;
        }

        /// <summary>
        /// Continua a última jornada salva no BD exclusivo do login atual (entre os 4 Slots e saves de Checkpoint cp_*),
        /// restaurando exatamente a cena e a posição 3D salva: Fase 1 (Khar-Dûn A/B/C), Vael-Mora, Nave-Mãe, Áurea-Nexo ou Terra Nova.
        /// </summary>
        public void ContinueSavedJourney()
        {
            ExclusiveUI?.ThemeManager?.CloseAll();
            _isTransitioningOutOfFrontend = true;
            _hud?.SetGameplayHudVisible(false);
            _surfaceRenderer?.SetWorldVisible(false);
            BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(true);

            var loadRes = Session.LoadMostRecentSave(out int loadedSlotIndex, out SaveSlotSummary loadedSummary);
            bool loaded = loadRes != null && loadRes.Ok;
            string loadMessage = loadRes?.Message;

            if (!loaded)
            {
                _isTransitioningOutOfFrontend = false;
                string failMsg = !string.IsNullOrWhiteSpace(loadMessage)
                    ? loadMessage
                    : "Nenhum save encontrado neste login — crie seu Herói para iniciar a Fase 1!";
                ExclusiveUI?.Feedback?.ShowToast(failMsg, CombatFeedbackStyle.CriticalDamage, 2.8f);
                ExclusiveUI?.ThemeManager?.OpenExclusive(ExclusivePanelId.HeroCreation);
                SaveLoadAlertModal.ShowLoadResult(false, loadedSlotIndex > 0 ? loadedSlotIndex : 1, failMsg, null, null);
                return;
            }

            PlanetDiscover.Presentation.Input.GameInputBindings.LoadForAccount(Session.ActiveAccountId);
            GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
            if (Session.Journey != null)
                GameSettingsManager.SetHeroGender(Session.Journey.HeroIsFemale ? HeroProtagonistGender.Female : HeroProtagonistGender.Male);

            if (Application.isPlaying)
            {
                string okMsg = !string.IsNullOrWhiteSpace(loadMessage)
                    ? loadMessage
                    : (loadedSlotIndex >= 1 ? $"Slot {loadedSlotIndex} carregado com sucesso." : "Jogo salvo carregado com sucesso.");
                SaveLoadAlertModal.ShowLoadResult(
                    true,
                    loadedSlotIndex > 0 ? loadedSlotIndex : 1,
                    okMsg,
                    loadedSummary ?? (loadedSlotIndex >= 1 ? FindManualSlotSummary(loadedSlotIndex) : null),
                    Session.CurrentSaveLocationLabel,
                    onDismissed: RouteAfterContinueLoaded);
                return;
            }

            RouteAfterContinueLoaded();
        }

        /// <summary>
        /// Abre o catálogo cronológico de jogos salvos a partir do botão CARREGAR JOGO do Menu Principal,
        /// permitindo conectar-se a qualquer jornada criada e salva em outras datas (slots manuais e checkpoints).
        /// </summary>
        public void OpenLoadGameMenuFromMainMenu()
        {
            if (Session == null) return;
            if (_shortcutSaveSlots == null)
            {
                _shortcutSaveSlots = gameObject.GetComponent<SaveSlotsModalPanel>()
                    ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            }
            _shortcutSaveSlots.OpenLoadGameCatalog(
                Session,
                (slotName, manualSlotIndex, summary) => LoadSavedGameFromMenu(slotName, manualSlotIndex, summary),
                onClosed: () => ExclusiveUI?.LoginAndMenu?.RefreshContinueButtonAvailability(Session != null && Session.HasAnySavedGame()));
        }

        /// <summary>
        /// Carrega um jogo salvo escolhido no catálogo de datas e roteia direto para a cena/posição salva.
        /// </summary>
        public void LoadSavedGameFromMenu(string slotName, int manualSlotIndex, SaveSlotSummary selectedSummary)
        {
            if (Session == null) return;
            _shortcutSaveSlots?.Close();
            ExclusiveUI?.ThemeManager?.CloseAll();

            _isTransitioningOutOfFrontend = true;
            _hud?.SetGameplayHudVisible(false);
            _surfaceRenderer?.SetWorldVisible(false);
            BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(true);

            var loadRes = Session.LoadFromNamedSlot(slotName, manualSlotIndex);
            bool loaded = loadRes != null && loadRes.Ok;
            string loadMessage = loadRes?.Message;

            if (!loaded)
            {
                _isTransitioningOutOfFrontend = false;
                string failMsg = !string.IsNullOrWhiteSpace(loadMessage)
                    ? loadMessage
                    : "Não foi possível carregar este jogo salvo.";
                ExclusiveUI?.Feedback?.ShowToast(failMsg, CombatFeedbackStyle.CriticalDamage, 2.8f);
                ExclusiveUI?.ThemeManager?.OpenExclusive(ExclusivePanelId.MainMenu);
                SaveLoadAlertModal.ShowLoadResult(false, manualSlotIndex > 0 ? manualSlotIndex : 1, failMsg, selectedSummary, null);
                return;
            }

            PlanetDiscover.Presentation.Input.GameInputBindings.LoadForAccount(Session.ActiveAccountId);
            GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
            if (Session.Journey != null)
                GameSettingsManager.SetHeroGender(Session.Journey.HeroIsFemale ? HeroProtagonistGender.Female : HeroProtagonistGender.Male);

            if (Application.isPlaying)
            {
                string okMsg = !string.IsNullOrWhiteSpace(loadMessage)
                    ? loadMessage
                    : (manualSlotIndex >= 1 ? $"Slot {manualSlotIndex} carregado com sucesso." : "Jogo salvo carregado com sucesso.");
                SaveLoadAlertModal.ShowLoadResult(
                    true,
                    manualSlotIndex > 0 ? manualSlotIndex : 1,
                    okMsg,
                    selectedSummary ?? (manualSlotIndex >= 1 ? FindManualSlotSummary(manualSlotIndex) : null),
                    Session.CurrentSaveLocationLabel,
                    onDismissed: RouteAfterContinueLoaded);
                return;
            }

            RouteAfterContinueLoaded();
        }

        private void RouteAfterContinueLoaded()
        {
            ExclusiveUI?.ThemeManager?.CloseAll();
            if (Session != null && Session.CurrentMode == GameModeState.SpaceFlight3D)
            {
                PendingCrossScenePlanetResume = true;
                PendingCrossSceneSpaceFlightLaunch = true;
                GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = true;

                bool alreadyInPlanetDiscover = string.Equals(
                    SceneManager.GetActiveScene().name,
                    "PlanetDiscover",
                    StringComparison.OrdinalIgnoreCase);

                if (Application.isPlaying && !alreadyInPlanetDiscover && Application.CanStreamedLevelBeLoaded("PlanetDiscover"))
                {
                    KharDunSceneRuntimeController.SharedPhase1Session = Session;
                    AudioManager?.PlayBgm(GameBgmTrack.None, immediate: true);
                    if (!MapTransitionLoadingController.TransitionToScene("PlanetDiscover", "cosmic_universe_map", Session))
                    {
                        PendingCrossScenePlanetResume = false;
                        PendingCrossSceneSpaceFlightLaunch = false;
                        GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
                        ActivateLoadedSpaceFlightSessionInPlace();
                    }
                    return;
                }

                ActivateLoadedSpaceFlightSessionInPlace();
                return;
            }

            PendingCrossSceneSpaceFlightLaunch = false;
            GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
            if (ResolveTargetSceneForSession(Session, out string targetScene, out string loadingMapId)
                && Application.isPlaying
                && Application.CanStreamedLevelBeLoaded(targetScene))
            {
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
                AudioManager?.PlayBgm(GameBgmTrack.None, immediate: true);
                MapTransitionLoadingController.TransitionToScene(targetScene, loadingMapId, Session);
                return;
            }

            bool restoredPose = Session.ConsumePendingRestoreExactSavedPose();
            _isTransitioningOutOfFrontend = false;
            BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(false);
            _surfaceRenderer?.SetWorldVisible(true);
            _hud?.SetGameplayHudVisible(true);
            _dirtyVisual = true;
            RefreshVisualsNow();
            if (restoredPose && Session.ActiveGrid != null && _surfaceRenderer != null)
            {
                float hy = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, Session.HeroMapTile.X, Session.HeroMapTile.Z);
                _cameraRig?.SnapToFocus(PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, hy));
                string activePid = Session.ActivePlanet?.PlanetId ?? "planet_terra_verde";
                var nearDisc = Session.CheckpointVault?.FindNearestActiveDisc(activePid, new CosmicVec3(Session.HeroWorldX, 0f, Session.HeroWorldZ));
                if (nearDisc != null)
                    _activeTerraNovaAutoCheckpointDiscId = nearDisc.DiscId;
            }
            _hud?.RefreshAll();
            ExclusiveUI?.Feedback?.ShowToast($"Jornada retomada: {Session.CurrentSaveLocationLabel}", CombatFeedbackStyle.AchievementToast, 2.6f);
        }

        /// <summary>
        /// Ativa diretamente o modo Voo Espacial 3D em `PlanetDiscover` ao retomar um save espacial
        /// sem recarregar a cena nem reproduzir novamente o vídeo de decolagem.
        /// </summary>
        public void ActivateLoadedSpaceFlightSessionInPlace()
        {
            SuppressWorldRefreshDuringManualSlotLoad = false;
            if (Session == null) return;
            PendingCrossScenePlanetResume = false;
            PendingCrossSceneSpaceFlightLaunch = false;
            GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
            _pendingSpaceFlightLaunchVideo = false;
            _spaceFlightLaunchVideoInProgress = false;
            _openStarMapAfterSpaceFlightVideo = false;
            UIInputBlocker.SetModalOpen("SpaceFlightLaunchVideo", false);

            Session.CurrentMode = GameModeState.SpaceFlight3D;
            _isTransitioningOutOfFrontend = false;
            BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(false);
            GlobalOnlineChatOverlay.Instance?.SetExternallySuppressed(false);
            if (ExclusiveUI?.ThemeManager != null && ExclusiveUI.ThemeManager.ActivePanel != ExclusivePanelId.None)
                ExclusiveUI.ThemeManager.CloseAll();
            _surfaceRenderer?.SetWorldVisible(false);
            _hud?.SetGameplayHudVisible(false);
            _conquestHud?.SetVisible(false);
            if (_spaceFlightWorld != null)
            {
                _spaceFlightWorld.SetActive(
                    true,
                    Session.ActivePlanet?.PlanetId,
                    deferStoryActUntilLaunchVideoFinished: false);
            }
            _dirtyVisual = false;
            if (_surfaceRenderer != null && _orbitalRenderer != null)
                RefreshVisualsNow();
            _hud?.RefreshAll();
            ExclusiveUI?.Feedback?.ShowToast(
                $"Jornada retomada: {Session.CurrentSaveLocationLabel}",
                CombatFeedbackStyle.AchievementToast,
                2.6f);
        }

        /// <summary>
        /// Etapa 4 → 5 da Jornada Limpa: embarca o jogador na Nave-Mãe (Hub principal de 3 Níveis).
        /// A Base Planetária continua reservada até a conquista do 1º planeta.
        /// </summary>
        public void EnterMotherShipHub(MotherShipDeckLevel deck = MotherShipDeckLevel.Level1_Cockpit)
        {
            _isTransitioningOutOfFrontend = true;
            _hud?.SetGameplayHudVisible(false);
            _surfaceRenderer?.SetWorldVisible(false);
            BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(true);

            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("Scene_MotherShip_Base"))
            {
                MapTransitionLoadingController.TransitionToScene(
                    "Scene_MotherShip_Base",
                    "mothership_hub",
                    Session,
                    beforeLoad: () =>
                    {
                        var res = Session.CompleteChapter01AndBoardMotherShip(deck);
                        if (!res.Ok) Session.Log(res.Message);
                        KharDunSceneRuntimeController.SharedPhase1Session = Session;
                    });
                return;
            }

            Action enterShip = () =>
            {
                var res = Session.CompleteChapter01AndBoardMotherShip(deck);
                if (!res.Ok) Session.Log(res.Message);

                KharDunSceneRuntimeController.SharedPhase1Session = Session;

                _isTransitioningOutOfFrontend = false;
                BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(false);
                _dirtyVisual = true;
                RefreshVisualsNow();
                _hud?.RefreshAll();
                ExclusiveUI?.Feedback?.ShowToast(
                    Session.IsPlanetaryBaseUnlocked
                        ? $"{Session.CurrentSaveLocationLabel} — Base Planetária também disponível!"
                        : $"{Session.CurrentSaveLocationLabel} — Conquiste seu 1º planeta para liberar a Base Planetária!",
                    CombatFeedbackStyle.AchievementToast,
                    3.2f);
            };

            if (ExclusiveUI?.MapLoading != null && Application.isPlaying)
                ExclusiveUI.MapLoading.TransitionToMap(Session, "mothership_hub", enterShip);
            else
                enterShip();
        }

        public void OpenSettingsFromMenu()
        {
            if (ExclusiveUI?.SettingsModal != null)
            {
                bool inMenu = ExclusiveUI.ThemeManager != null && ExclusiveUI.ThemeManager.IsBlockingFrontendScreenOpen;
                ExclusiveUI.SettingsModal.Open(returnToMainMenu: inMenu);
            }
        }

        /// <summary>
        /// Inicia a Campanha Jogável do Capítulo I — Khar-Dûn (Mapa 1 Superfície + Mapa 2 Caverna Subterrânea).
        /// </summary>
        public void EnterChapter01KharDunCampaign()
        {
            Action enterCh01 = () =>
            {
                var res = Session.StartChapter01KharDunCampaign();
                if (!res.Ok) Session.Log(res.Message);
                _dirtyVisual = true;
                RefreshVisualsNow();
                _cameraRig?.SnapToFocus(PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, Chapter01KharDunState.BaseFloorY));
                ShowCurrentChapter01DialogueUI();
                _hud?.RefreshAll();
                ExclusiveUI?.Feedback?.ShowToast("CAPÍTULO I — KHAR-DÛN (MAPA 1): Saia da nave acidentada!", CombatFeedbackStyle.AchievementToast);
            };

            if (ExclusiveUI?.MapLoading != null)
                ExclusiveUI.MapLoading.TransitionToMap(Session, "chapter01_khardun_surface", enterCh01);
            else
                enterCh01();
        }

        public void ShowCurrentChapter01DialogueUI()
        {
            if (Session == null || !Session.IsInChapter01KharDun || !Session.Chapter01.HasActiveDialogue)
                return;
            var line = Session.Chapter01.CurrentDialogueLine;
            ExclusiveUI?.GalacticPanels?.ShowDialogueWithVoice(line.PortraitKey, line.Speaker, line.Text, line.VideoCueId);
        }

        public void AdvanceChapter01DialogueUI()
        {
            if (Session == null || !Session.IsInChapter01KharDun) return;
            Session.AdvanceChapter01Dialogue();
            if (Session.Chapter01.HasActiveDialogue)
            {
                ShowCurrentChapter01DialogueUI();
            }
            else
            {
                ExclusiveUI?.ThemeManager?.CloseAll();
                ExclusiveUI?.Feedback?.ShowToast(Session.Chapter01.GetCurrentObjectiveBanner(), CombatFeedbackStyle.AchievementToast);
            }
            _dirtyVisual = true;
            _hud?.RefreshAll();
        }

        public void OnPartyCompositionChanged()
        {
            if (ExclusiveUI?.PartyPreloader != null && Session != null)
            {
                string curMap = Session.IsInChapter01KharDun
                    ? (Session.Chapter01.CurrentMap == Chapter01MapId.Map2_KharDunCavern ? "chapter01_khardun_cavern" : "chapter01_khardun_surface")
                    : (Session.IsWhiteboxSandboxArena ? "arena_whitebox_combat" : (Session.ActivePlanet?.PlanetId ?? "planet_terra_verde"));
                ExclusiveUI.PartyPreloader.PreloadPartySyncImmediate(Session, curMap);
            }

            if (Session != null && Session.IsWhiteboxSandboxArena)
            {
                ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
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
                float baseY = Session.IsWhiteboxSandboxArena
                    ? 0f
                    : _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, Mathf.RoundToInt(u.PositionX), Mathf.RoundToInt(u.PositionZ));
                float wy = baseY + u.ElevationY * 0.65f;
                return PlanetSurfaceRenderer.TileToWorldPos(u.PositionX, u.PositionZ, wy);
            }
            return Vector3.zero;
        }

        /// <summary>
        /// Executa exatamente o slot `0..7` conectado à classe ativa do personagem principal (teclas 1..8 ou clique no Dock),
        /// respeitando nível, custo MP/TP e Cooldown escalonado pela força!
        /// </summary>
        public void TriggerActiveClassBarSlot(int slotIndex)
        {
            if (Session == null) return;

            if (Session.CurrentMode == GameModeState.FreeRoamArenaCombat && Session.ArenaCombat != null)
            {
                var arena = Session.ArenaCombat;
                var leader = arena.Get(Session.ArenaLeaderUnitId);
                var target = arena.Get(Session.ArenaSelectedTargetId) ?? arena.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
                Vector3 leaderPos = ResolveArenaCombatantWorldPos(leader?.UnitId);
                Vector3 targetPos = ResolveArenaCombatantWorldPos(target?.UnitId);

                var res = Session.TryExecuteClassBarSlotInArena(slotIndex, out var slot);
                if (!res.Ok)
                {
                    Session.Log(res.Message);
                    ExclusiveUI?.Feedback?.ShowToast(res.Message, CombatFeedbackStyle.NormalDamage, 1.8f);
                }
                else if (slot != null)
                {
                    if (VoidSpecterSummonRules.IsVoidSpecterSkill(slot.SkillId))
                    {
                        Vector3 spawnPos = ResolveLatestArenaSpecterWorldPos(arena, leaderPos, leader);
                        VoidPathSkillsChoreographyController.Trigger(
                            slot.SkillId, leaderPos, spawnPos, spawnPos.y, null);
                        SfxEventRouter.TryPlayBestRef(SfxSkillResolver.SummonSpawnRefs(slot.SkillId), spawnPos);
                        SkillWorldVfx.Impact(
                            spawnPos + Vector3.up * 0.9f,
                            spawnPos.y,
                            new Color(0.68f, 0.24f, 1.0f, 1.0f),
                            new Color(0.35f, 0.98f, 0.55f, 1.0f),
                            1.15f,
                            1.8f,
                            0.88f);
                        var heroUnit = Session.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null;
                        float dur = VoidSpecterSummonRules.ResolveDurationForUnit(heroUnit, slot.SkillId);
                        string toastMsg = LocalizationCatalog.T(
                            dur >= 14.5f ? "Espectro do Vazio invocado por 15s!" : "Espectro do Vazio invocado por 12s!",
                            dur >= 14.5f ? "Void Specter summoned for 15s!" : "Void Specter summoned for 12s!",
                            GameSettingsManager.CurrentLanguage);
                        ExclusiveUI?.Feedback?.ShowToast(toastMsg, CombatFeedbackStyle.AchievementToast, 2.2f);
                        SyncFreeRoamArenaVoidSpecters(0f);
                    }
                    else
                    {
                        Vector3 vfxDest = (slot.IsHeal || slot.IsSelfOrPartyBuff) ? leaderPos : targetPos;
                        AetherMagicArtEffect3DController.PlaySkillEffect(slot.SkillId, leaderPos, vfxDest, this);
                    }
                }
                _hud?.RefreshAll();
                return;
            }

            if (Session.CurrentMode == GameModeState.TacticalCombat || Session.CurrentMode == GameModeState.PvPArena)
            {
                var active = Session.Combat.Units.Find(u => u.UnitId == ActiveCombatUnitId && u.IsAlive)
                    ?? (Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null);
                var slots = Session.GetActiveHeroSkillBarSlots(active);
                if (slotIndex >= 0 && slotIndex < slots.Count)
                {
                    var sl = slots[slotIndex];
                    if (sl.HasSkill && sl.IsUnlocked)
                    {
                        if (sl.IsOnCooldown)
                            ExclusiveUI?.Feedback?.ShowToast($"{sl.DisplayName} em recarga ({sl.CooldownRemainingSeconds:0.0}s)", CombatFeedbackStyle.NormalDamage, 1.6f);
                        else
                            SetCombatActionMode("skill", sl.SkillId);
                    }
                    else if (sl.HasSkill)
                    {
                        ExclusiveUI?.Feedback?.ShowToast(sl.LockReasonPt, CombatFeedbackStyle.NormalDamage, 1.8f);
                    }
                }
                _hud?.RefreshAll();
                return;
            }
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

        /// <summary>
        /// Dispara uma das 4 habilidades sinérgicas do Kit Piloto Tempestade Cósmica na Arena Livre 360°.
        /// </summary>
        public void TriggerArenaStormSkill(string stormSkillId)
        {
            var arena = Session.ArenaCombat;
            if (arena == null) return;
            var target = arena.Get(Session.ArenaSelectedTargetId) ?? arena.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            int dmg = arena.CastStormPilotSkill(Session.ArenaLeaderUnitId, target?.UnitId, stormSkillId);
            if (dmg <= 0)
                Session.Log("MP insuficiente ou nenhum alvo válido para a habilidade de Tempestade.");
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
            ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
            Session.RetreatFromFreeRoamArena();
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        private Vector3 ResolveArenaPointWorldPos(float arenaX, float arenaZ, float elevationY)
        {
            float baseY = (Session != null && !Session.IsWhiteboxSandboxArena && _surfaceRenderer != null && Session.ActiveGrid != null)
                ? _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, Mathf.RoundToInt(arenaX), Mathf.RoundToInt(arenaZ))
                : 0f;
            return PlanetSurfaceRenderer.TileToWorldPos(arenaX, arenaZ, baseY + elevationY * 0.65f);
        }

        private Vector3 ResolveArenaUnitWorldPosOrPoint(
            RealTimeTacticalCombatEngine arena,
            string unitId,
            float fallbackX,
            float fallbackZ,
            float fallbackY)
        {
            if (_surfaceRenderer != null && !string.IsNullOrEmpty(unitId) &&
                _surfaceRenderer.TryGetCombatUnitWorldPos(unitId, out Vector3 trackedPos))
                return trackedPos;

            var combatant = (arena != null && !string.IsNullOrEmpty(unitId)) ? arena.Get(unitId) : null;
            if (combatant != null)
                return ResolveArenaPointWorldPos(combatant.PositionX, combatant.PositionZ, combatant.ElevationY);

            return ResolveArenaPointWorldPos(fallbackX, fallbackZ, fallbackY);
        }

        private Vector3 ResolveLatestArenaSpecterWorldPos(
            RealTimeTacticalCombatEngine arena,
            Vector3 leaderPos,
            FFXICombatant leader)
        {
            if (arena != null && arena.ActiveVoidSpecters != null && arena.ActiveVoidSpecters.Count > 0)
            {
                var latest = arena.ActiveVoidSpecters[arena.ActiveVoidSpecters.Count - 1];
                if (latest != null)
                    return ResolveArenaPointWorldPos(latest.PositionX, latest.PositionZ, latest.ElevationY);
            }

            float yaw = leader != null ? leader.FacingYawDeg : (Session != null ? Session.HeroYawDegrees : 0f);
            float yawRad = yaw * Mathf.Deg2Rad;
            return leaderPos + new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad)) * 1.8f;
        }

        private void SyncFreeRoamArenaVoidSpecters(float dt)
        {
            var arena = (Session != null && Session.CurrentMode == GameModeState.FreeRoamArenaCombat) ? Session.ArenaCombat : null;
            if (arena == null)
            {
                ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
                return;
            }

            if (!ReferenceEquals(_trackedArenaSpecterEngine, arena))
            {
                ClearFreeRoamArenaVoidSpecters(playDismissVfx: false);
                _trackedArenaSpecterEngine = arena;
            }

            var pending = arena.PendingVoidSpecterEvents;
            for (int i = 0; i < pending.Count; i++)
            {
                var ev = pending[i];
                if (ev == null) continue;

                switch (ev.Kind)
                {
                    case RealTimeSpecterEventKind.Spawned:
                    {
                        if (!_arenaVoidSpecters.ContainsKey(ev.SpecterId))
                        {
                            Vector3 spawnWorld = ResolveArenaPointWorldPos(ev.OriginX, ev.OriginZ, ev.OriginY);
                            var vis = ClonePathWorldEffectsController.SpawnVoidSpecterVisual(spawnWorld);
                            _arenaVoidSpecters[ev.SpecterId] = new ArenaVoidSpecterVisualEntry
                            {
                                SpecterId = ev.SpecterId,
                                WorldPos = spawnWorld,
                                Visual = vis
                            };
                        }
                        break;
                    }

                    case RealTimeSpecterEventKind.BoltFired:
                    {
                        _arenaVoidSpecters.TryGetValue(ev.SpecterId, out var spEntry);
                        Vector3 specterPos = spEntry != null
                            ? spEntry.WorldPos
                            : ResolveArenaPointWorldPos(ev.OriginX, ev.OriginZ, ev.OriginY);
                        Vector3 targetWorld = ResolveArenaUnitWorldPosOrPoint(arena, ev.TargetUnitId, ev.TargetX, ev.TargetZ, ev.TargetY);

                        var targetMob = !string.IsNullOrEmpty(ev.TargetUnitId) ? arena.Get(ev.TargetUnitId) : null;
                        bool isBoss = targetMob != null && (targetMob.HasTailSpikeFlail || targetMob.MaxHp >= 5000);
                        float aimHeightOffset = isBoss ? 1.35f : 0.95f;
                        Vector3 targetAim = targetWorld + Vector3.up * aimHeightOffset;

                        if (spEntry != null && spEntry.Visual != null)
                            spEntry.Visual.TriggerPowerCast(targetAim);

                        SfxEventRouter.TryPlayBestRef(SfxSkillResolver.SummonBoltCastRefs(), specterPos, 0.88f);

                        Vector3 origin = (spEntry != null && spEntry.Visual != null && spEntry.Visual.Root != null)
                            ? spEntry.Visual.GetCastOriginWorldPos()
                            : (specterPos + Vector3.up * 1.41f);
                        Vector3 dir = targetAim - origin;
                        if (dir.sqrMagnitude < 0.0001f)
                            dir = Vector3.forward;
                        else
                            dir.Normalize();

                        Color primaryCol = ev.IsOvercharge
                            ? new Color(0.86f, 0.34f, 1.0f, 1.0f)
                            : new Color(0.68f, 0.24f, 1.0f, 1.0f);
                        Color secondaryCol = ev.IsOvercharge
                            ? new Color(0.32f, 1.0f, 0.64f, 1.0f)
                            : new Color(0.28f, 0.94f, 0.96f, 1.0f);
                        float boltScale = ev.IsOvercharge ? 1.25f : 0.96f;

                        GameObject vfx = SkillWorldVfx.SpawnProjectile(origin, dir, primaryCol, secondaryCol, boltScale);
                        _arenaVoidBolts.Add(new ArenaVoidSpecterBoltEntry
                        {
                            TargetUnitId = ev.TargetUnitId,
                            CurrentPos = origin,
                            LastTargetAimPos = targetAim,
                            TargetGroundY = targetWorld.y,
                            AimHeightOffset = aimHeightOffset,
                            IsOvercharge = ev.IsOvercharge,
                            ElapsedSeconds = 0f,
                            Vfx = vfx
                        });
                        break;
                    }

                    case RealTimeSpecterEventKind.Expired:
                    {
                        if (_arenaVoidSpecters.TryGetValue(ev.SpecterId, out var expEntry))
                        {
                            VoidPathSkillsChoreographyController.PlaySpecterDismiss(expEntry.WorldPos);
                            SfxEventRouter.TryPlayBestRef(SfxSkillResolver.SummonDismissRefs(), expEntry.WorldPos, 0.8f);
                            expEntry.Visual?.Destroy();
                            _arenaVoidSpecters.Remove(ev.SpecterId);
                        }
                        break;
                    }
                }
            }
            pending.Clear();

            var snapshot = arena.GetActiveVoidSpectersSnapshot();
            float animDt = arena.IsTacticalPaused ? 0f : Mathf.Max(0f, dt);

            for (int i = 0; i < snapshot.Count; i++)
            {
                var s = snapshot[i];
                if (s == null) continue;

                Vector3 worldPos = ResolveArenaPointWorldPos(s.PositionX, s.PositionZ, s.ElevationY);
                Vector3 lookTarget;
                if (!string.IsNullOrEmpty(s.CurrentTargetUnitId))
                {
                    lookTarget = ResolveArenaUnitWorldPosOrPoint(arena, s.CurrentTargetUnitId, s.TargetX, s.TargetZ, s.ElevationY);
                }
                else if (s.HasTarget)
                {
                    lookTarget = ResolveArenaPointWorldPos(s.TargetX, s.TargetZ, s.ElevationY);
                }
                else
                {
                    float yawRad = s.FacingYawDeg * Mathf.Deg2Rad;
                    lookTarget = worldPos + new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad)) * 3.0f;
                }

                if (!_arenaVoidSpecters.TryGetValue(s.SpecterId, out var entry))
                {
                    var vis = ClonePathWorldEffectsController.SpawnVoidSpecterVisual(worldPos);
                    if (vis != null && vis.Root != null)
                        vis.Root.transform.rotation = Quaternion.Euler(0f, s.FacingYawDeg, 0f);
                    entry = new ArenaVoidSpecterVisualEntry
                    {
                        SpecterId = s.SpecterId,
                        WorldPos = worldPos,
                        Visual = vis
                    };
                    _arenaVoidSpecters[s.SpecterId] = entry;
                }

                entry.WorldPos = worldPos;
                entry.Visual?.Update(worldPos, lookTarget, animDt);
            }

            if (_arenaVoidSpecters.Count > snapshot.Count)
            {
                _arenaSpecterPruneIds.Clear();
                foreach (var kv in _arenaVoidSpecters)
                {
                    bool found = false;
                    for (int i = 0; i < snapshot.Count; i++)
                    {
                        if (snapshot[i] != null && snapshot[i].SpecterId == kv.Key)
                        {
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                        _arenaSpecterPruneIds.Add(kv.Key);
                }

                for (int i = 0; i < _arenaSpecterPruneIds.Count; i++)
                {
                    int pruneId = _arenaSpecterPruneIds[i];
                    if (_arenaVoidSpecters.TryGetValue(pruneId, out var oldEntry))
                    {
                        VoidPathSkillsChoreographyController.PlaySpecterDismiss(oldEntry.WorldPos);
                        oldEntry.Visual?.Destroy();
                        _arenaVoidSpecters.Remove(pruneId);
                    }
                }
                _arenaSpecterPruneIds.Clear();
            }

            if (!arena.IsTacticalPaused)
                TickArenaVoidBolts(arena, dt);

            int liveCount = snapshot.Count;
            if (liveCount > 0 || _lastArenaReportedSpecterCount > 0)
            {
                _lastArenaReportedSpecterCount = liveCount;
                CompactSceneVitalsAndClassBarHud.NotifyVoidSpecterActive(liveCount, arena.MaxVoidSpecterRemainingSeconds);
            }
        }

        private void TickArenaVoidBolts(RealTimeTacticalCombatEngine arena, float dt)
        {
            if (dt <= 0f || _arenaVoidBolts.Count == 0) return;

            for (int i = _arenaVoidBolts.Count - 1; i >= 0; i--)
            {
                var bolt = _arenaVoidBolts[i];
                bolt.ElapsedSeconds += dt;

                if (arena != null && !string.IsNullOrEmpty(bolt.TargetUnitId))
                {
                    var mob = arena.Get(bolt.TargetUnitId);
                    if (mob != null && mob.IsAlive)
                    {
                        Vector3 liveWorld = ResolveArenaUnitWorldPosOrPoint(arena, bolt.TargetUnitId, mob.PositionX, mob.PositionZ, mob.ElevationY);
                        bolt.TargetGroundY = liveWorld.y;
                        bolt.LastTargetAimPos = liveWorld + Vector3.up * bolt.AimHeightOffset;
                    }
                }

                Vector3 targetAim = bolt.LastTargetAimPos;
                Vector3 toTarget = targetAim - bolt.CurrentPos;
                float dist = toTarget.magnitude;
                float step = VoidSpecterSummonRules.BoltProjectileSpeedMetersPerSecond * dt;
                Vector3 moveDir = dist > 0.0001f ? (toTarget / dist) : Vector3.forward;

                if (dist > 0.0001f)
                    bolt.CurrentPos += moveDir * Mathf.Min(dist, step);

                if (bolt.Vfx != null)
                    SkillWorldVfx.MoveProjectile(bolt.Vfx, bolt.CurrentPos, moveDir);

                float remainingDist = (targetAim - bolt.CurrentPos).magnitude;
                if (remainingDist > 0.65f && bolt.ElapsedSeconds < 1.2f)
                    continue;

                if (bolt.Vfx != null)
                    SkillWorldVfx.EndProjectile(bolt.Vfx);

                Vector3 arrivalAim = remainingDist <= 0.65f ? targetAim : bolt.CurrentPos;
                Vector3 impactFeet = new Vector3(arrivalAim.x, bolt.TargetGroundY, arrivalAim.z);

                VoidPathSkillsChoreographyController.PlaySpecterStrike(impactFeet);
                if (bolt.IsOvercharge)
                {
                    SkillWorldVfx.Impact(
                        impactFeet + Vector3.up * 0.95f,
                        impactFeet.y,
                        new Color(0.86f, 0.34f, 1.0f, 1.0f),
                        new Color(0.32f, 1.0f, 0.64f, 1.0f),
                        1.32f,
                        VoidSpecterSummonRules.BoltSplashRadiusMeters,
                        1.18f);
                }
                else
                {
                    SkillWorldVfx.Impact(
                        impactFeet + Vector3.up * 0.9f,
                        impactFeet.y,
                        new Color(0.68f, 0.24f, 1.0f, 1.0f),
                        new Color(0.35f, 0.98f, 0.55f, 1.0f),
                        0.98f,
                        1.35f,
                        0.85f);
                }

                SfxEventRouter.TryPlayBestRef(
                    SfxSkillResolver.SummonBoltImpactRefs(bolt.IsOvercharge),
                    impactFeet,
                    0.92f);

                _arenaVoidBolts.RemoveAt(i);
            }
        }

        private void ClearFreeRoamArenaVoidSpecters(bool playDismissVfx)
        {
            if (_arenaVoidSpecters.Count > 0)
            {
                foreach (var kv in _arenaVoidSpecters)
                {
                    if (playDismissVfx)
                        VoidPathSkillsChoreographyController.PlaySpecterDismiss(kv.Value.WorldPos);
                    kv.Value.Visual?.Destroy();
                }
                _arenaVoidSpecters.Clear();
            }
            _arenaSpecterPruneIds.Clear();

            if (_arenaVoidBolts.Count > 0)
            {
                for (int i = 0; i < _arenaVoidBolts.Count; i++)
                {
                    if (_arenaVoidBolts[i].Vfx != null)
                        SkillWorldVfx.EndProjectile(_arenaVoidBolts[i].Vfx);
                }
                _arenaVoidBolts.Clear();
            }

            _trackedArenaSpecterEngine = null;

            if (_lastArenaReportedSpecterCount > 0)
            {
                _lastArenaReportedSpecterCount = 0;
                CompactSceneVitalsAndClassBarHud.NotifyVoidSpecterActive(0, 0f);
            }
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
            var res = Session.ClaimSideQuest(questId);
            if (res.Ok) _surfaceRenderer?.LiveHeroAnimator?.TriggerActionById("comemoracao");
            else Session.Log(res.Message);
            _dirtyVisual = true;
            _hud?.RefreshAll();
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
            _hud?.RefreshAll();
        }

        public void ClaimDailyCompletionChest()
        {
            var res = Session.ClaimDailyCompletionChest();
            if (res.Ok) _surfaceRenderer?.LiveHeroAnimator?.TriggerActionById("comemoracao");
            else Session.Log(res.Message);
            _hud?.RefreshAll();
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

        public void RepairFlagshipInHangar()
        {
            var res = Session.RepairFlagshipStructuralDamage();
            Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void RepairCombatShipInHangar(string shipId)
        {
            var res = Session.RepairHangarCombatShip(shipId);
            Session.Log(res.Message);
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        public void RepairEntireFleetInHangar()
        {
            var res = Session.RepairEntireFleetInHangar();
            Session.Log(res.Message);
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
            if (Session.CurrentMode == GameModeState.FarmAndExplore)
            {
                _hud?.SetGameplayHudVisible(true);
                _surfaceRenderer?.SetWorldVisible(true);
                _surfaceRenderer?.MothershipController?.ConfigureConquestMode(Session.IsActivePlanetConquered);
            }
            _dirtyVisual = true;
            _hud.RefreshAll();
        }

        // =========================================================================
        // CONQUISTA DE PLANETAS — FLUXO SUPERFÍCIE -> POUSO NAVE-MÃE -> 1ª BASE
        // =========================================================================
        /// <summary>Abre o Modo Construção da base (palete + fantasma) na colônia do planeta atual.</summary>
        public void OpenBaseBuildMode()
        {
            if (_baseBuildMode == null)
            {
                _baseBuildMode = gameObject.AddComponent<BaseBuildModeController>();
                _baseBuildMode.Initialize(Session, _surfaceRenderer,
                    toast: (msg, ok) => ExclusiveUI?.Feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage),
                    onPlaced: () =>
                    {
                        EnsureHeroOnWalkableSurfaceTile();
                        _dirtyVisual = true;
                        _hud?.RefreshAll();
                        _conquestHud?.RefreshNow(force: true);
                    },
                    onModuleUpgradeChanged: () =>
                    {
                        _surfaceRenderer?.ForceRefreshBuildingUpgradeVfx();
                        _hud?.RefreshAll();
                        _conquestHud?.RefreshNow(force: true);
                    });
                _baseBuildMode.OnOpenStateChanged -= HandleBaseBuildModeOpenStateChanged;
                _baseBuildMode.OnOpenStateChanged += HandleBaseBuildModeOpenStateChanged;
            }
            if (Session == null || !Session.IsActivePlanetConquered)
            {
                ExclusiveUI?.Feedback?.ShowToast("Pouse a Nave-Mãe e funde a colônia antes de construir.", CombatFeedbackStyle.NormalDamage);
                return;
            }
            ClearSurfaceClickMove();
            _baseBuildMode.Open();
            if (IsBaseBuildModeOpen)
                _conquestHud?.SetVisible(false);
        }

        public void ToggleBaseBuildMode()
        {
            if (IsBaseBuildModeOpen)
            {
                _baseBuildCloseNotified = false;
                _baseBuildMode.Close();
                if (!_baseBuildCloseNotified && !IsBaseBuildModeOpen)
                    HandleBaseBuildModeOpenStateChanged(false);
            }
            else
            {
                OpenBaseBuildMode();
            }
        }

        private void HandleBaseBuildModeOpenStateChanged(bool isOpen)
        {
            if (isOpen)
            {
                _conquestHud?.SetVisible(false);
                return;
            }
            _baseBuildCloseNotified = true;
            if (this == null || !isActiveAndEnabled || Session == null)
                return;
            if (SuppressWorldRefreshDuringManualSlotLoad || _surfaceRenderer == null || _orbitalRenderer == null || _hud == null)
            {
                bool showConquestHud = Session.CurrentMode == GameModeState.FarmAndExplore
                                    && !Session.IsInChapter01KharDun
                                    && !IsAnyOverlayOrBuildMenuOpen
                                    && !MenuOpenState.BigMapOpen;
                _conquestHud?.SetVisible(showConquestHud);
                return;
            }
            RefreshVisualsNow();
        }

        private BaseBuildModeController _baseBuildMode;
        private bool _baseBuildCloseNotified;
        public bool IsBaseBuildModeOpen => _baseBuildMode != null && _baseBuildMode.IsOpen;

        private static bool IsNonColonizableSecretOrOriginPlanet(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string pid = planetId.Trim();
            if (TerraNovaOrbitalEntryRules.IsKharDunPlanetId(pid)
                || TerraNovaOrbitalEntryRules.IsSecretPlanetAetherId(pid))
                return true;
            return SecretPlanetSceneCatalog.TryGetByPlanetId(pid, out var spec)
                && spec != null
                && !spec.SupportsPlanetaryConquestRts;
        }

        public void TriggerMothershipConquestLandingHover()
        {
            var ms = _surfaceRenderer != null ? _surfaceRenderer.MothershipController : null;
            if (ms == null) return;

            string activePid = Session?.ActivePlanet != null ? Session.ActivePlanet.PlanetId : null;
            if (IsNonColonizableSecretOrOriginPlanet(activePid))
            {
                string blockMsg = ConquestLocalization.Format(
                    "conquest.secret_non_rts",
                    "{0} é um santuário secreto e não suporta conquista planetária RTS.",
                    "{0} is a secret sanctuary and does not support RTS planetary conquest.",
                    Session?.ActivePlanet?.Name ?? activePid);
                if (TerraNovaOrbitalEntryRules.IsKharDunPlanetId(activePid))
                {
                    blockMsg = ConquestLocalization.T(
                        "conquest.khardun_blocked",
                        "Khar-Dûn é o planeta de origem e não suporta conquista planetária.",
                        "Khar-Dûn is the origin planet and does not support planetary conquest.");
                }
                ExclusiveUI?.Feedback?.ShowToast(blockMsg, CombatFeedbackStyle.NormalDamage);
                Session?.Log("[Conquista] " + blockMsg);
                return;
            }

            var rec = Session.ActivePlanetConquestRecord;
            if (rec != null && !rec.IsConquered && !DevModeController.IsDevModeEnabled)
            {
                var lang = Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage;
                if (rec.Stage != PlanetConquestStage.ReadyForMothershipLanding)
                {
                    string blockMsg = LocalizationCatalog.T(
                        "Rompa primeiro o bloqueio orbital no Voo Espacial 3D antes de convocar a Nave-Mãe!",
                        "Break the orbital blockade in 3D Space Flight first before summoning the Mothership!",
                        lang);
                    ExclusiveUI?.Feedback?.ShowToast(blockMsg, CombatFeedbackStyle.NormalDamage);
                    Session.Log("[Conquista] " + blockMsg);
                    return;
                }
                if (!rec.GroundBattleWon)
                {
                    string battleMsg = LocalizationCatalog.T(
                        "Vença a Batalha de Conquista [C] primeiro!",
                        "Win the Conquest Battle [C] first!",
                        lang);
                    ExclusiveUI?.Feedback?.ShowToast(battleMsg, CombatFeedbackStyle.NormalDamage);
                    Session.Log("[Conquista] " + battleMsg);
                    return;
                }
            }

            float hoverY = _surfaceRenderer.GetWorldSurfaceY(Session.ActiveGrid, HoverTile.X, HoverTile.Z);
            Vector3 targetPos = PlanetSurfaceRenderer.TileToWorldPos(HoverTile.X, HoverTile.Z, hoverY);
            ms.BeginPlanetaryConquestHover(targetPos);
            Session.Log("[Conquista] Nave-Mãe (Gota d'Água) em voo! Mova o cursor e clique (ou aperte L) para pousar e fundar a Base!");
            ExclusiveUI?.Feedback?.ShowToast("Nave-Mãe em voo! Clique no terreno (ou [L]) para pousar e fundar sua Base!", CombatFeedbackStyle.AchievementToast);
            _conquestHud?.RefreshNow(force: true);
        }

        private void HandleMothershipLandingMetamorphosisCompleted(Vector3 landedWorldPos)
        {
            int tx = Mathf.RoundToInt(landedWorldPos.x / PlanetSurfaceRenderer.TileScale);
            int tz = Mathf.RoundToInt(landedWorldPos.z / PlanetSurfaceRenderer.TileScale);
            var rec = Session.ActivePlanetConquestRecord;
            if (rec != null && !rec.IsConquered)
            {
                bool nonColonizable = IsNonColonizableSecretOrOriginPlanet(rec.PlanetId)
                    || IsNonColonizableSecretOrOriginPlanet(Session.ActivePlanet?.PlanetId);
                // Pouso em modo DEV: libera a órbita e marca a batalha terrestre como vencida para CompleteMothershipLandingConquest aceitar
                if (!nonColonizable && DevModeController.IsDevModeEnabled && rec.Stage == PlanetConquestStage.OrbitalContested)
                    Session.ClearOrbitalConquestHook(rec.PlanetId);
                if (!nonColonizable && DevModeController.IsDevModeEnabled && !rec.GroundBattleWon && Session.ActivePlanet != null)
                    Session.PlanetConquest?.MarkGroundConquestBattleWon(Session.ActivePlanet, out _);

                var res = Session.CompleteMothershipLandingConquest(tx, tz);
                if (!res.Ok)
                {
                    ExclusiveUI?.Feedback?.ShowToast(res.Message, CombatFeedbackStyle.NormalDamage);
                    Session.Log("[Conquista] " + res.Message);
                }
            }
            EnsureHeroOnWalkableSurfaceTile();
            _dirtyVisual = true;
            _hud?.RefreshAll();
            _conquestHud?.RefreshNow(force: true);
        }

        private void HandlePlanetConquestCompleted(ColonyFoundingReward reward)
        {
            AudioManager?.PlaySfx(GameSfxKind.LevelUp);
            _surfaceRenderer?.MothershipController?.ConfigureConquestMode(planetAlreadyConquered: true);
            _conquestHud?.ShowConquestVictoryBanner(reward);
        }

        public void CollectActivePlanetColonyTributes()
        {
            if (Session == null) return;
            var pid = Session.ActivePlanet != null ? Session.ActivePlanet.PlanetId : null;
            var res = Session.CollectColonyTributes(pid);
            ExclusiveUI?.Feedback?.ShowToast(res.Message, res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage);
            _hud?.RefreshAll();
            _conquestHud?.RefreshNow(force: true);
        }

        public void UpgradeActivePlanetColony()
        {
            if (Session == null) return;
            var pid = Session.ActivePlanet != null ? Session.ActivePlanet.PlanetId : null;
            var res = Session.UpgradePlanetColony(pid);
            ExclusiveUI?.Feedback?.ShowToast(res.Message, res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage);
            _surfaceRenderer?.ForceRefreshBuildingUpgradeVfx();
            _hud?.RefreshAll();
            _conquestHud?.RefreshNow(force: true);
        }

        public void CancelActivePlanetColonyUpgrade()
        {
            if (Session == null) return;
            var pid = Session.ActivePlanet != null ? Session.ActivePlanet.PlanetId : null;
            bool ok = Session.CancelPlanetColonyUpgrade(pid, out string msg);
            if (!string.IsNullOrEmpty(msg))
                Session.Log(msg);
            if (ok)
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiCloseModal, 0.72f);
            ExclusiveUI?.Feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage);
            _surfaceRenderer?.ForceRefreshBuildingUpgradeVfx();
            _hud?.RefreshAll();
            _conquestHud?.RefreshNow(force: true);
        }

        public void CancelBaseModuleUpgrade(BaseModuleType module)
        {
            if (Session == null) return;
            bool ok = Session.CancelBaseModuleUpgrade(module, out string msg);
            if (!string.IsNullOrEmpty(msg))
                Session.Log(msg);
            if (ok)
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiCloseModal, 0.72f);
            ExclusiveUI?.Feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage);
            _surfaceRenderer?.ForceRefreshBuildingUpgradeVfx();
            _hud?.RefreshAll();
            _conquestHud?.RefreshNow(force: true);
        }

        public void DefendActivePlanetColonySiege()
        {
            if (Session == null || Session.PlanetConquest == null) return;
            string targetId = Session.ActivePlanet != null ? Session.ActivePlanet.PlanetId : null;
            if (string.IsNullOrWhiteSpace(targetId) || !Session.PlanetConquest.IsPlanetUnderSiege(targetId))
            {
                targetId = null;
                if (Session.PlanetConquest.ActiveSieges != null)
                {
                    for (int i = 0; i < Session.PlanetConquest.ActiveSieges.Count; i++)
                    {
                        var siege = Session.PlanetConquest.ActiveSieges[i];
                        if (siege != null && siege.Active && !string.IsNullOrWhiteSpace(siege.PlanetId))
                        {
                            targetId = siege.PlanetId;
                            break;
                        }
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(targetId))
            {
                ExclusiveUI?.Feedback?.ShowToast(
                    ConquestLocalization.T(
                        "conquest.no_active_siege",
                        "Nenhum cerco ativo no momento.",
                        "No active siege at the moment."),
                    CombatFeedbackStyle.NormalDamage);
                return;
            }

            if (Session.Galaxy != null && StarGalaxySystem.IsExtraCosmosConquestPlanetId(targetId))
                Session.Galaxy.EnsureExtraConquestPlanetRegistered(targetId);
            var planet = Session.Galaxy != null ? Session.Galaxy.GetPlanetOrSecret(targetId) : Session.ActivePlanet;
            int tier = planet != null ? Mathf.Max(1, planet.DangerLevel) : 1;
            string pName = planet != null && !string.IsNullOrWhiteSpace(planet.Name) ? planet.Name : targetId;
            SyncHeroMountRig(false);
            bool launched = PlanetDiscover.Presentation.SquadBattle.SquadBattleLauncher.LaunchPlanetaryConquest(
                targetId,
                pName,
                tier,
                PlanetDiscover.Core.SquadBattle.SquadAiDifficulty.Normal,
                onComplete: _ =>
                {
                    _dirtyVisual = true;
                    _conquestHud?.RefreshNow(force: true);
                    _hud?.RefreshAll();
                });
            if (!launched)
            {
                ExclusiveUI?.Feedback?.ShowToast(
                    ConquestLocalization.T(
                        "conquest.siege_launch_failed",
                        "Não foi possível iniciar a defesa do cerco agora.",
                        "Could not launch siege defense right now."),
                    CombatFeedbackStyle.NormalDamage);
            }
        }

        public void ReturnToMotherShipScene()
        {
            bool comingFromSurface = Session != null && Session.CurrentMode != GameModeState.SpaceFlight3D;
            var res = Session.BoardMotherShipFromPlanet(MotherShipDeckLevel.Level1_Cockpit);
            if (!res.Ok)
            {
                ExclusiveUI?.Feedback?.ShowToast(res.Message, CombatFeedbackStyle.NormalDamage);
                return;
            }
            if (comingFromSurface)
            {
                ClearSurfaceClickMove();
                Session.ConsolidateSessionXpAndSaveCheckpoint(
                    "Nave-Mãe Planetária · Base Central",
                    out long bankedXp,
                    out _);
                if (bankedXp > 0)
                    ExclusiveUI?.Feedback?.ShowToast(
                        $"Nave-Mãe: +{bankedXp:N0} XP consolidado e salvo (Checkpoint)!",
                        CombatFeedbackStyle.AchievementToast);
            }
            KharDunSceneRuntimeController.SharedPhase1Session = Session;
            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("Scene_MotherShip_Base"))
            {
                MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", Session);
            }
        }

        public void EnterHangar360Scene()
        {
            if (Session == null) return;
            if (!HangarInteriorRuntimeController.EnterHangar360(Session, "PlanetDiscover"))
            {
                ExclusiveUI?.Feedback?.ShowToast("Hangar 360° disponível em Play Mode (Scene_Hangar_360).", CombatFeedbackStyle.AchievementToast);
            }
        }

        private bool _pendingSpaceFlightLaunchVideo;
        private bool _spaceFlightLaunchVideoInProgress;
        private bool _openStarMapAfterSpaceFlightVideo;
        public bool IsSpaceFlightLaunchVideoPendingOrPlaying => _pendingSpaceFlightLaunchVideo || _spaceFlightLaunchVideoInProgress;

        private void ArmSpaceFlightLaunchVideo()
        {
            if (GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo)
            {
                GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
                _pendingSpaceFlightLaunchVideo = false;
                _spaceFlightLaunchVideoInProgress = false;
                _openStarMapAfterSpaceFlightVideo = false;
                UIInputBlocker.SetModalOpen("SpaceFlightLaunchVideo", false);
                return;
            }
            if (!Application.isPlaying) return;
            _pendingSpaceFlightLaunchVideo = true;
            _spaceFlightLaunchVideoInProgress = false;
            UIInputBlocker.SetModalOpen("SpaceFlightLaunchVideo", true);
            _spaceFlightHud?.SetVisible(false);
        }

        private void HandleLoadingBeforeFadeOut(string targetMapId)
        {
            if (!_pendingSpaceFlightLaunchVideo || Session == null || Session.CurrentMode != GameModeState.SpaceFlight3D)
                return;
            TryStartPendingSpaceFlightLaunchVideo();
        }

        private void TryStartPendingSpaceFlightLaunchVideo()
        {
            if (!_pendingSpaceFlightLaunchVideo || _spaceFlightLaunchVideoInProgress) return;
            _pendingSpaceFlightLaunchVideo = false;
            if (!Application.isPlaying || Session == null || Session.CurrentMode != GameModeState.SpaceFlight3D)
            {
                FinishSpaceFlightLaunchVideo();
                return;
            }

            _spaceFlightLaunchVideoInProgress = true;
            _spaceFlightHud?.SetVisible(false);
            _hud?.SetGameplayHudVisible(false);
            _conquestHud?.SetVisible(false);
            BgmMusicPlayerOverlay.Instance?.SetExternalSuppressed(true);
            GlobalOnlineChatOverlay.Instance?.SetExternallySuppressed(true);
            VoiceLineService.Instance?.Stop();
            AudioManager?.SetBgmSuspended(true);

            if (_openingVideoOverlay == null)
                _openingVideoOverlay = GetComponent<CutsceneVideoOverlayController>() ?? gameObject.AddComponent<CutsceneVideoOverlayController>();

            bool started = _openingVideoOverlay.TryPlayStoryCutscene(
                CutsceneVideoOverlayController.SpaceFlightLaunchVideoRelativePath,
                _ => FinishSpaceFlightLaunchVideo(),
                hideHud: true,
                playVideoAudio: true);

            if (!started)
                FinishSpaceFlightLaunchVideo();
        }

        private void HandleAct1CutsceneStateChanged(bool playing)
        {
            if (Session == null || _spaceFlightHud == null) return;
            bool isSpaceFlight = Session.CurrentMode == GameModeState.SpaceFlight3D;
            bool inFrontierSurface = _spaceFlightWorld != null && _spaceFlightWorld.IsInsideFrontierPlanetSurface;
            _spaceFlightHud.SetVisible(isSpaceFlight && !IsSpaceFlightLaunchVideoPendingOrPlaying && !playing && !inFrontierSurface);
        }

        private void HandleFrontierSurfaceStateChanged(bool active)
        {
            if (Session == null || _spaceFlightHud == null) return;
            bool isSpaceFlight = Session.CurrentMode == GameModeState.SpaceFlight3D;
            bool act1CutscenePlaying = _spaceFlightWorld != null && _spaceFlightWorld.IsAct1CutscenePlaying;
            _spaceFlightHud.SetVisible(isSpaceFlight && !IsSpaceFlightLaunchVideoPendingOrPlaying && !act1CutscenePlaying && !active);
        }

        private void FinishSpaceFlightLaunchVideo()
        {
            bool openStarMap = _openStarMapAfterSpaceFlightVideo;
            _openStarMapAfterSpaceFlightVideo = false;
            _pendingSpaceFlightLaunchVideo = false;
            _spaceFlightLaunchVideoInProgress = false;
            UIInputBlocker.SetModalOpen("SpaceFlightLaunchVideo", false);
            AudioManager?.SetBgmSuspended(false);
            if (Session != null && Session.CurrentMode == GameModeState.SpaceFlight3D)
            {
                _dirtyVisual = true;
                RefreshVisualsNow();
                bool tutorialOpened = _spaceFlightHud != null && _spaceFlightHud.IsTutorialOpen;
                if (openStarMap && !tutorialOpened)
                    _spaceFlightHud?.SetStarMapExpanded(true);
                _spaceFlightWorld?.NotifySpaceFlightLaunchVideoFinished(tutorialOpened);
            }
        }

        private void BeginSpaceFlightEntryWithLoadingAndVideo(bool openStarMapAfterVideo)
        {
            if (GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo)
            {
                GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
                _pendingSpaceFlightLaunchVideo = false;
                _spaceFlightLaunchVideoInProgress = false;
                _openStarMapAfterSpaceFlightVideo = false;
                UIInputBlocker.SetModalOpen("SpaceFlightLaunchVideo", false);
                _dirtyVisual = true;
                RefreshVisualsNow();
                if (openStarMapAfterVideo)
                    _spaceFlightHud?.SetStarMapExpanded(true);
                return;
            }
            _openStarMapAfterSpaceFlightVideo = openStarMapAfterVideo;

            if (Application.isPlaying && ExclusiveUI?.MapLoading != null && !ExclusiveUI.MapLoading.IsTransitioning)
            {
                ExclusiveUI.MapLoading.TransitionToMap(Session, "cosmic_universe_map", () =>
                {
                    ArmSpaceFlightLaunchVideo();
                    _dirtyVisual = true;
                    RefreshVisualsNow();
                });
                return;
            }

            if (Application.isPlaying)
            {
                ArmSpaceFlightLaunchVideo();
                _dirtyVisual = true;
                RefreshVisualsNow();
                TryStartPendingSpaceFlightLaunchVideo();
                return;
            }

            _dirtyVisual = true;
            RefreshVisualsNow();
            if (openStarMapAfterVideo)
                _spaceFlightHud?.SetStarMapExpanded(true);
        }

        public void LaunchSpaceFlight3D()
        {
            bool alreadyInSpace = Session != null && Session.CurrentMode == GameModeState.SpaceFlight3D;
            var res = Session.LaunchIntoSpaceFlight3D();
            if (!res.Ok)
            {
                ExclusiveUI?.Feedback?.ShowToast(res.Message, CombatFeedbackStyle.NormalDamage);
                return;
            }

            PlanetDiscover.Presentation.SquadBattle.SquadBattleLauncher.TryRefreshConquestStateFromBackend(Session);
            Session.EvaluatePeriodicColonySieges();

            if (alreadyInSpace)
            {
                _dirtyVisual = true;
                RefreshVisualsNow();
                return;
            }

            BeginSpaceFlightEntryWithLoadingAndVideo(openStarMapAfterVideo: false);
        }

        public void LandOrConquerFromSpaceFlight(string planetId)
        {
            // Capítulo II — Vael-Mora (planet_oceania): ao pousar pela Nave-Mãe no Espaço 3D, entra na cena oficial Scene_VaelMora
            if (string.Equals(planetId, "planet_oceania", StringComparison.OrdinalIgnoreCase))
            {
                bool vaelUnlocked = PlanetDiscover.Core.VaelMora.VaelMoraFeatureRules.IsUnlockedByStory(Session?.Journey != null && Session.Journey.Chapter01Completed)
                    || DevModeController.IsDevModeEnabled;
                if (!vaelUnlocked)
                {
                    ExclusiveUI?.Feedback?.ShowToast(
                        LocalizationCatalog.T(
                            "Vael-Mora bloqueado: conclua o Capítulo I (Khar-Dûn) primeiro!",
                            "Vael-Mora locked: complete Chapter I (Khar-Dûn) first!",
                            Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage),
                        CombatFeedbackStyle.AchievementToast,
                        3.5f);
                    return;
                }
                if (Application.CanStreamedLevelBeLoaded(MotherShipInteriorRuntimeController.VaelMoraSceneName))
                {
                    PlanetDiscover.Core.VaelMora.VaelMoraFeatureRules.OpenStoryGate(true);
                    Session?.NotifyWorldPlanetVisited(planetId);
                    Session.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                    KharDunSceneRuntimeController.SharedPhase1Session = Session;
                    if (!MapTransitionLoadingController.TransitionToScene(
                        MotherShipInteriorRuntimeController.VaelMoraSceneName,
                        PlanetDiscover.Core.VaelMora.VaelMoraIds.LoadingMapId,
                        Session))
                    {
                        UnityEngine.SceneManagement.SceneManager.LoadScene(MotherShipInteriorRuntimeController.VaelMoraSceneName, UnityEngine.SceneManagement.LoadSceneMode.Single);
                    }
                    return;
                }
            }

            // Capítulo III — Ferrum-IX (planet_ferrum): Fornalha Industrial · Dante Ferros · General Kargos · Cristal Cinético 3/7
            if (TerraNovaOrbitalEntryRules.IsFerrumPlanetId(planetId)
                && Application.CanStreamedLevelBeLoaded(PlanetDiscover.Core.FerrumIX.FerrumIXIds.SceneName))
            {
                Session?.NotifyWorldPlanetVisited(PlanetDiscover.Core.FerrumIX.FerrumIXIds.SpacePlanetId);
                Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
                if (!MapTransitionLoadingController.TransitionToScene(
                    PlanetDiscover.Core.FerrumIX.FerrumIXIds.SceneName,
                    PlanetDiscover.Core.FerrumIX.FerrumIXIds.LoadingMapId,
                    Session))
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(
                        PlanetDiscover.Core.FerrumIX.FerrumIXIds.SceneName,
                        UnityEngine.SceneManagement.LoadSceneMode.Single);
                }
                return;
            }

            // Capítulo IV — Nó-Zero (planet_cristal): Megaestrutura dos Loops · Rhea Voss · Sentinela do Ontem · Cristal do Passado 4/7
            if (TerraNovaOrbitalEntryRules.IsNoZeroPlanetId(planetId)
                && Application.CanStreamedLevelBeLoaded(PlanetDiscover.Core.NoZero.NoZeroIds.SceneName))
            {
                Session?.NotifyWorldPlanetVisited(PlanetDiscover.Core.NoZero.NoZeroIds.SpacePlanetId);
                Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
                if (!MapTransitionLoadingController.TransitionToScene(
                    PlanetDiscover.Core.NoZero.NoZeroIds.SceneName,
                    PlanetDiscover.Core.NoZero.NoZeroIds.LoadingMapId,
                    Session))
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(
                        PlanetDiscover.Core.NoZero.NoZeroIds.SceneName,
                        UnityEngine.SceneManagement.LoadSceneMode.Single);
                }
                return;
            }

            // Capítulo V — Miragem de Vidro (planet_duna): Oráculo Silencioso · Lucien Vey · Parasita Psíquico · Cristal do Futuro 5/7
            if (TerraNovaOrbitalEntryRules.IsMiragemPlanetId(planetId)
                && Application.CanStreamedLevelBeLoaded(PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SceneName))
            {
                Session?.NotifyWorldPlanetVisited(PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SpacePlanetId);
                Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
                if (!MapTransitionLoadingController.TransitionToScene(
                    PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SceneName,
                    PlanetDiscover.Core.MiragemDeVidro.MiragemIds.LoadingMapId,
                    Session))
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(
                        PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SceneName,
                        UnityEngine.SceneManagement.LoadSceneMode.Single);
                }
                return;
            }

            // Capítulo VI — Selva Venenosa de Vyr (planet_vyr): Copa-Mãe · Nyra Astria · Alquimista Corrompido · Cristal da Vida 6/7
            if (TerraNovaOrbitalEntryRules.IsSelvaVyrPlanetId(planetId)
                && Application.CanStreamedLevelBeLoaded(PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SceneName))
            {
                Session?.NotifyWorldPlanetVisited(PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SpacePlanetId);
                Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
                if (!MapTransitionLoadingController.TransitionToScene(
                    PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SceneName,
                    PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.LoadingMapId,
                    Session))
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(
                        PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SceneName,
                        UnityEngine.SceneManagement.LoadSceneMode.Single);
                }
                return;
            }

            // Capítulo VII — Fenda dos Destroços (planet_fenda): Kieran Ashvale · Piloto Vex · Relíquia Mapa do Eclipse
            if (TerraNovaOrbitalEntryRules.IsFendaPlanetId(planetId)
                && Application.CanStreamedLevelBeLoaded(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SceneName))
            {
                Session?.NotifyWorldPlanetVisited(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SpacePlanetId);
                Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
                if (!MapTransitionLoadingController.TransitionToScene(
                    PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SceneName,
                    "planet_fenda_destrocos",
                    Session))
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(
                        PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SceneName,
                        UnityEngine.SceneManagement.LoadSceneMode.Single);
                }
                return;
            }

            // Capítulo VIII — Santuário do Eclipse Perpétuo (planet_eclipse): Selene & Noxian · Cristal da Polaridade 7/7
            if (TerraNovaOrbitalEntryRules.IsEclipsePlanetId(planetId)
                && Application.CanStreamedLevelBeLoaded(PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SceneName))
            {
                Session?.NotifyWorldPlanetVisited(PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SpacePlanetId);
                Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
                if (!MapTransitionLoadingController.TransitionToScene(
                    PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SceneName,
                    "planet_santuario_eclipse",
                    Session))
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(
                        PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SceneName,
                        UnityEngine.SceneManagement.LoadSceneMode.Single);
                }
                return;
            }

            // Capítulo IX — Mar de Névoa Ômega (planet_mar_nevoa): Darian Locke · 180 Refugiados · Sextante Vivo
            if (TerraNovaOrbitalEntryRules.IsMarDeNevoaPlanetId(planetId)
                && Application.CanStreamedLevelBeLoaded(PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.SceneName))
            {
                Session?.NotifyWorldPlanetVisited(PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.SpaceAnchorPlanetId);
                Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
                if (!MapTransitionLoadingController.TransitionToScene(
                    PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.SceneName,
                    "planet_mar_nevoa_omega",
                    Session))
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(
                        PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.SceneName,
                        UnityEngine.SceneManagement.LoadSceneMode.Single);
                }
                return;
            }

            // Capítulo X — Coração Estilhaçado de ANU (planet_anu_core): Arquiteto Malakor · 3 Visões · 3 Monumentos
            if (TerraNovaOrbitalEntryRules.IsCoracaoAnuPlanetId(planetId)
                && Application.CanStreamedLevelBeLoaded(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SceneName))
            {
                Session?.NotifyWorldPlanetVisited(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SpacePlanetId);
                Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
                if (!MapTransitionLoadingController.TransitionToScene(
                    PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SceneName,
                    "planet_coracao_anu",
                    Session))
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(
                        PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SceneName,
                        UnityEngine.SceneManagement.LoadSceneMode.Single);
                }
                return;
            }

            // Epílogo — Porto Livre de ANU (planet_porto_livre): Praça do Monumento · Portal das 22 Supremas Divindades
            if (TerraNovaOrbitalEntryRules.IsPortoLivrePlanetId(planetId)
                && Application.CanStreamedLevelBeLoaded(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.EpilogueSceneName))
            {
                Session?.NotifyWorldPlanetVisited(PlayerJourneyProgressState.PortoLivreRadarId);
                Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
                if (!MapTransitionLoadingController.TransitionToScene(
                    PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.EpilogueSceneName,
                    "planet_porto_livre",
                    Session))
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(
                        PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.EpilogueSceneName,
                        UnityEngine.SceneManagement.LoadSceneMode.Single);
                }
                return;
            }

            // Capítulo I — Khar-Dûn (planet_khardun): planeta de origem, não é colonizável; pousar pela Nave-Mãe
            // volta para a cena oficial da Cratera (Scene_KharDun_CenarioA), o mesmo destino do retorno da caverna.
            if (TerraNovaOrbitalEntryRules.IsKharDunPlanetId(planetId)
                && Application.CanStreamedLevelBeLoaded(KharDunSceneRuntimeController.SceneNameA))
            {
                Session?.NotifyWorldPlanetVisited(planetId);
                Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                if (Session?.Chapter01Trilogy != null)
                    Session.Chapter01Trilogy.ActiveMap = Chapter01MapId.Map1_KharDunSurface;
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
                if (!MapTransitionLoadingController.TransitionToScene(
                    KharDunSceneRuntimeController.SceneNameA,
                    "chapter01_khardun_crater",
                    Session))
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(KharDunSceneRuntimeController.SceneNameA, UnityEngine.SceneManagement.LoadSceneMode.Single);
                }
                return;
            }

            string trimmedPlanetId = planetId != null ? planetId.Trim() : "";

            // Fortaleza Imperial Arconde (Scene_ArchonBase): redireciona diretamente para a cena dedicada
            string archonScene = PlanetDiscover.Core.ArchonBase.ArchonBaseWorldData.SceneName;
            if (!string.IsNullOrEmpty(trimmedPlanetId)
                && (string.Equals(trimmedPlanetId, archonScene, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(trimmedPlanetId, "archon_base", StringComparison.OrdinalIgnoreCase)))
            {
                _spaceFlightHud?.SetStarMapExpanded(false);
                if (!Application.CanStreamedLevelBeLoaded(archonScene))
                {
                    ExclusiveUI?.Feedback?.ShowToast(
                        ConquestLocalization.Format(
                            "conquest.archon_fortress_missing",
                            "{0}: cena indisponível no build.",
                            "{0}: scene unavailable in build.",
                            ConquestLocalization.T("conquest.archon_fortress", "Fortaleza Arconde", "Archon Fortress")),
                        CombatFeedbackStyle.NormalDamage);
                    return;
                }
                try
                {
                    if (Session != null && !Session.SaveActiveCampaignDirect())
                        Debug.LogWarning("[GameBootstrapController] SaveActiveCampaignDirect retornou falso antes de abrir Fortaleza Arconde.");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[GameBootstrapController] Falha ao salvar sessao antes de abrir Fortaleza Arconde: " + ex.Message);
                }
                Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                if (Session != null)
                    KharDunSceneRuntimeController.SharedPhase1Session = Session;
                if (!PlanetDiscover.Presentation.SquadBattle.SquadBattleLauncher.LaunchArchonBase())
                {
                    ExclusiveUI?.Feedback?.ShowToast(
                        ConquestLocalization.Format(
                            "conquest.archon_fortress_failed",
                            "Não foi possível abrir {0}.",
                            "Could not open {0}.",
                            ConquestLocalization.T("conquest.archon_fortress", "Fortaleza Arconde", "Archon Fortress")),
                        CombatFeedbackStyle.NormalDamage);
                }
                return;
            }

            // Planetas Secretos (todos os registros de SecretPlanetSceneCatalog, incluindo TalassaGelada/cosmos_planet_18 quando cadastrado)
            SecretPlanetSceneSpec secretSpec = null;
            bool isSecretAetherAlias = TerraNovaOrbitalEntryRules.IsSecretPlanetAetherId(trimmedPlanetId);
            bool isSecretMatch = isSecretAetherAlias
                ? SecretPlanetSceneCatalog.TryGetByPlanetId(SecretPlanetBiomeRegistry.SecretPlanetId, out secretSpec)
                : (SecretPlanetSceneCatalog.TryGetByPlanetId(trimmedPlanetId, out secretSpec)
                    || SecretPlanetSceneCatalog.TryGetBySceneName(trimmedPlanetId, out secretSpec));
            if (isSecretAetherAlias || (isSecretMatch && secretSpec != null))
            {
                _spaceFlightHud?.SetStarMapExpanded(false);
                bool isNonColonizableSecret = isSecretAetherAlias
                    || (secretSpec != null && !secretSpec.SupportsPlanetaryConquestRts);
                if (isNonColonizableSecret)
                {
                    bool secretUnlocked = (Session != null && Session.SecretPlanetAetherUnlocked) || DevModeController.IsDevModeEnabled;
                    if (!secretUnlocked)
                    {
                        int pieces = Session != null ? Session.CosmicMapMinigamePiecesCollected : 0;
                        ExclusiveUI?.Feedback?.ShowToast(
                            LocalizationCatalog.T(
                                $"Santuário do Éter selado! Reúna 5/5 pedaços do Mapa Cósmico em Baús do Tesouro (atual: {pieces}/5).",
                                $"Aether Sanctuary sealed! Gather 5/5 Cosmic Map pieces from Treasure Chests (current: {pieces}/5).",
                                Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage),
                            CombatFeedbackStyle.NormalDamage,
                            3.5f);
                        return;
                    }
                    if (secretSpec != null && Application.CanStreamedLevelBeLoaded(secretSpec.SceneName))
                    {
                        Session?.NotifyWorldPlanetVisited(secretSpec.PlanetId);
                        Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                        if (Session != null)
                        {
                            Session.CurrentSaveSceneName = secretSpec.SceneName;
                            Session.CurrentSaveLocationLabel = secretSpec.LocationLabelPt;
                            KharDunSceneRuntimeController.SharedPhase1Session = Session;
                        }
                        if (!MapTransitionLoadingController.TransitionToScene(
                            secretSpec.SceneName,
                            secretSpec.LoadingMapId,
                            Session))
                        {
                            SceneManager.LoadScene(secretSpec.SceneName, LoadSceneMode.Single);
                        }
                        return;
                    }
                    if (_spaceFlightWorld != null && (secretSpec == null || TerraNovaOrbitalEntryRules.IsSecretPlanetAetherId(secretSpec.PlanetId)))
                    {
                        _spaceFlightWorld.OpenSecretPlanetSanctuary();
                        return;
                    }
                    ExclusiveUI?.Feedback?.ShowToast(
                        ConquestLocalization.Format(
                            "conquest.secret_non_rts",
                            "{0} é um santuário secreto e não suporta conquista planetária RTS.",
                            "{0} is a secret sanctuary and does not support RTS planetary conquest.",
                            secretSpec != null ? secretSpec.DisplayNamePt : trimmedPlanetId),
                        CombatFeedbackStyle.NormalDamage);
                    return;
                }

                if (secretSpec != null && Application.CanStreamedLevelBeLoaded(secretSpec.SceneName))
                {
                    Session?.NotifyWorldPlanetVisited(secretSpec.PlanetId);
                    Session?.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                    if (Session != null)
                    {
                        Session.CurrentSaveSceneName = secretSpec.SceneName;
                        Session.CurrentSaveLocationLabel = secretSpec.LocationLabelPt;
                        KharDunSceneRuntimeController.SharedPhase1Session = Session;
                    }
                    if (!MapTransitionLoadingController.TransitionToScene(
                        secretSpec.SceneName,
                        secretSpec.LoadingMapId,
                        Session))
                    {
                        SceneManager.LoadScene(secretSpec.SceneName, LoadSceneMode.Single);
                    }
                    return;
                }
            }

            if (Session == null) return;

            _spaceFlightHud?.SetStarMapExpanded(false);
            bool isTerraNova = TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(trimmedPlanetId);
            if (isTerraNova)
            {
                string terraNovaId = TerraNovaOrbitalEntryRules.TerraNovaPlanetId;
                Session.PlanetConquest?.EnsureInitializedForGalaxy(Session.Galaxy);
                var terraNovaNode = Session.Galaxy?.GetPlanet(terraNovaId);
                var terraNovaRec = Session.PlanetConquest != null && terraNovaNode != null
                    ? Session.PlanetConquest.GetOrCreateRecord(terraNovaNode)
                    : Session.PlanetConquest?.GetRecord(terraNovaId);

                bool mustLaunchConquestFirst = terraNovaRec != null
                    ? (!terraNovaRec.GroundBattleWon && !terraNovaRec.IsConquered)
                    : Session.ShouldLaunchTerraNovaConquestFirst();

                if (mustLaunchConquestFirst)
                {
                    string prevSaveLocationLabel = Session.CurrentSaveLocationLabel;
                    var orbitRes = Session.LandOnTerraNovaFromOrbit(DevModeController.IsDevModeEnabled);
                    if (!orbitRes.Ok)
                    {
                        ExclusiveUI?.Feedback?.ShowToast(orbitRes.Message, CombatFeedbackStyle.NormalDamage);
                        return;
                    }

                    string tnName = !string.IsNullOrWhiteSpace(terraNovaNode?.Name) ? terraNovaNode.Name : "Terra Nova";
                    int tnTier = terraNovaNode != null ? Mathf.Max(1, terraNovaNode.DangerLevel) : 1;

                    void ApplyTerraNovaSurfaceVisuals(bool allowFirstEntryAutoSave)
                    {
                        if (Session == null) return;
                        if (Session.CurrentMode == GameModeState.SpaceFlight3D)
                        {
                            _surfaceRenderer?.SetWorldVisible(false);
                            _hud?.SetGameplayHudVisible(false);
                            _conquestHud?.SetVisible(false);
                            _dirtyVisual = true;
                            RefreshVisualsNow();
                            _hud?.RefreshAll();
                            return;
                        }
                        EnsureHeroOnWalkableSurfaceTile();
                        ClearSurfaceClickMove();
                        _hud?.ToggleTab(HudTab.None);
                        _hud?.SetGameplayHudVisible(true);
                        _surfaceRenderer?.SetWorldVisible(true);
                        _surfaceRenderer?.MothershipController?.ConfigureConquestMode(Session.IsActivePlanetConquered);
                        _dirtyVisual = true;
                        RefreshVisualsNow();
                        float hy = _surfaceRenderer != null && Session.ActiveGrid != null
                            ? _surfaceRenderer.SampleLiveSurfaceY(Session.ActiveGrid, Session.HeroWorldX, Session.HeroWorldZ)
                            : TerraNovaLocomotionRules.HeightStepMeters;
                        _cameraRig?.SnapToFocus(PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, hy));
                        _hud?.RefreshAll();
                        _conquestHud?.RefreshNow(force: true);
                        if (allowFirstEntryAutoSave && Application.isPlaying && Session.IsActivePlanetConquered)
                        {
                            var landedPlanet = Session.ActivePlanet ?? Session.Galaxy?.GetPlanet(terraNovaId);
                            string keyId = !string.IsNullOrWhiteSpace(landedPlanet?.PlanetId) ? landedPlanet.PlanetId : terraNovaId;
                            string planetName = !string.IsNullOrWhiteSpace(landedPlanet?.Name) ? landedPlanet.Name : "Terra Nova";
                            var autoSaveRes = Session.TryAutoSaveOnFirstPlanetEntry(
                                $"planet_{keyId}",
                                $"{planetName} · Superfície",
                                "PlanetDiscover",
                                out _);
                            if (autoSaveRes.Ok)
                                ExclusiveUI?.Feedback?.ShowToast(autoSaveRes.Message, CombatFeedbackStyle.AchievementToast);
                        }
                    }

                    void RestoreSpaceFlightAfterFailedLaunch()
                    {
                        if (Session != null)
                        {
                            Session.CurrentMode = GameModeState.SpaceFlight3D;
                            Session.CurrentSaveLocationLabel = !string.IsNullOrWhiteSpace(prevSaveLocationLabel)
                                ? prevSaveLocationLabel
                                : "Mapa Espacial 3D — Sistema Hélios-ANU";
                            var failedRec = Session.PlanetConquest?.GetRecord(terraNovaId);
                            if (failedRec != null && !failedRec.IsConquered)
                            {
                                if (failedRec.Stage == PlanetConquestStage.GroundConquestBattle && failedRec.OrbitCleared)
                                {
                                    failedRec.GroundBattleWon = false;
                                    failedRec.Stage = PlanetConquestStage.ReadyForMothershipLanding;
                                }
                                if (string.Equals(Session.PlanetConquest?.ActiveConquestPlanetId, terraNovaId, StringComparison.OrdinalIgnoreCase))
                                    Session.PlanetConquest.ActiveConquestPlanetId = null;
                            }
                        }
                        _surfaceRenderer?.SetWorldVisible(false);
                        _hud?.SetGameplayHudVisible(false);
                        _conquestHud?.SetVisible(false);
                        _dirtyVisual = true;
                        if (_surfaceRenderer != null && _orbitalRenderer != null)
                        {
                            RefreshVisualsNow();
                            _dirtyVisual = false;
                        }
                        _hud?.RefreshAll();
                        var lang = Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage;
                        string errMsg = LocalizationCatalog.T(
                            "Falha ao iniciar a Batalha de Conquista de Terra Nova. Retornando ao Voo Espacial 3D.",
                            "Failed to start the Terra Nova Conquest Battle. Returning to 3D Space Flight.",
                            lang);
                        ExclusiveUI?.Feedback?.ShowToast(errMsg, CombatFeedbackStyle.NormalDamage);
                        Session?.Log("[Conquista] " + errMsg);
                    }

                    // Timeline oficial (144.txt): 1º pouso em Terra Nova -> Conquista RTS + Tutorial -> Vitória -> Colonização (FarmAndExplore).
                    bool launchCallReturned = false;
                    bool completedSynchronouslyWithVictory = false;
                    bool completedSynchronouslyWithDefeat = false;
                    SyncHeroMountRig(false);
                    PlanetDiscover.Presentation.SquadBattle.SquadBattleLauncher.LaunchPlanetaryConquest(
                        Session,
                        terraNovaId,
                        tnName,
                        tnTier,
                        PlanetDiscover.Core.SquadBattle.SquadAiDifficulty.Normal,
                        onComplete: won =>
                        {
                            if (!launchCallReturned)
                            {
                                if (won)
                                    completedSynchronouslyWithVictory = true;
                                else
                                {
                                    // Falha síncrona dentro de LaunchInternal (não é derrota de batalha):
                                    // evita toast enganoso de derrota e deixa RestoreSpaceFlightAfterFailedLaunch avisar corretamente.
                                    completedSynchronouslyWithDefeat = true;
                                    return;
                                }
                            }
                            if (Session != null && !Session.IsActivePlanetConquered)
                            {
                                Session.CurrentMode = GameModeState.SpaceFlight3D;
                                Session.CurrentSaveLocationLabel = !string.IsNullOrWhiteSpace(prevSaveLocationLabel)
                                    ? prevSaveLocationLabel
                                    : "Mapa Espacial 3D — Sistema Hélios-ANU";
                                if (won)
                                {
                                    string returnMsg = ConquestLocalization.Format(
                                        "conquest.victory_return_star_map",
                                        "Vitória em {0}! Retornando ao Mapa Estelar.",
                                        "Victory on {0}! Returning to the Star Map.",
                                        tnName);
                                    ExclusiveUI?.Feedback?.ShowToast(returnMsg, CombatFeedbackStyle.AchievementToast);
                                    Session.Log("[Conquista] " + returnMsg);
                                }
                                else
                                {
                                    string defeatMsg = ConquestLocalization.Format(
                                        "conquest.defeat_return_space",
                                        "Conquista de {0} não concluída. Retornando ao Voo Espacial 3D.",
                                        "Conquest of {0} not completed. Returning to 3D Space Flight.",
                                        tnName);
                                    ExclusiveUI?.Feedback?.ShowToast(defeatMsg, CombatFeedbackStyle.NormalDamage);
                                    Session.Log("[Conquista] " + defeatMsg);
                                }
                            }
                            ApplyTerraNovaSurfaceVisuals(allowFirstEntryAutoSave: won && Session != null && Session.IsActivePlanetConquered);
                        });
                    launchCallReturned = true;

                    if (!PlanetDiscover.Presentation.SquadBattle.SquadBattleLauncher.IsActive
                        && (completedSynchronouslyWithDefeat || !completedSynchronouslyWithVictory))
                        RestoreSpaceFlightAfterFailedLaunch();
                    return;
                }
            }

            PlanetNode targetPlanet = isTerraNova ? null : ResolvePlanetAndRegisterIfExtra(trimmedPlanetId);
            if (!isTerraNova)
            {
                if (targetPlanet == null)
                {
                    ExclusiveUI?.Feedback?.ShowToast(
                        ConquestLocalization.T(
                            "conquest.invalid_planet",
                            "Planeta inválido para operação de conquista.",
                            "Invalid planet for conquest operation."),
                        CombatFeedbackStyle.NormalDamage);
                    return;
                }
                if (IsNonColonizableSecretOrOriginPlanet(targetPlanet.PlanetId)
                    && !TerraNovaOrbitalEntryRules.IsKharDunPlanetId(targetPlanet.PlanetId))
                {
                    ExclusiveUI?.Feedback?.ShowToast(
                        ConquestLocalization.Format(
                            "conquest.secret_non_rts",
                            "{0} é um santuário secreto e não suporta conquista planetária RTS.",
                            "{0} is a secret sanctuary and does not support RTS planetary conquest.",
                            targetPlanet.Name),
                        CombatFeedbackStyle.NormalDamage);
                    return;
                }
                Session.PlanetConquest?.EnsureInitializedForGalaxy(Session.Galaxy);
            }

            string resolvedTargetId = isTerraNova ? TerraNovaOrbitalEntryRules.TerraNovaPlanetId : targetPlanet.PlanetId;
            bool targetIsKharDun = !isTerraNova && TerraNovaOrbitalEntryRules.IsKharDunPlanetId(resolvedTargetId);
            var rec = (isTerraNova || targetIsKharDun) ? null : Session.PlanetConquest?.GetOrCreateRecord(targetPlanet);
            bool orbitBlocked = rec != null
                && !rec.IsConquered
                && (rec.Stage == PlanetConquestStage.OrbitalContested || !rec.OrbitCleared);
            if (orbitBlocked && !DevModeController.IsDevModeEnabled)
            {
                var combatRes = Session.StartOrbitalCombatFromSpace(resolvedTargetId);
                if (!combatRes.Ok)
                {
                    ExclusiveUI?.Feedback?.ShowToast(combatRes.Message, CombatFeedbackStyle.NormalDamage);
                    return;
                }
                _dirtyVisual = true;
                RefreshVisualsNow();
                ExclusiveUI?.Feedback?.ShowToast(combatRes.Message, CombatFeedbackStyle.AchievementToast);
                return;
            }

            // Fecha bypass de entrada: planetas não conquistados (sem vitória terrestre RTS) passam obrigatoriamente pelo Briefing/Conquista RTS.
            if (rec != null && !rec.IsConquered && !rec.GroundBattleWon && !DevModeController.IsDevModeEnabled)
            {
                OpenPlanetaryConquestBriefing(resolvedTargetId);
                return;
            }

            // Terra Nova: o bloqueio orbital já foi vencido no Voo 3D; pousa direto na superfície (sem Marechal 2D legado).
            var res = isTerraNova
                ? Session.LandOnTerraNovaFromOrbit(DevModeController.IsDevModeEnabled)
                : Session.StartPlanetConquestFromMotherShip(resolvedTargetId, DevModeController.IsDevModeEnabled);
            if (!res.Ok)
            {
                ExclusiveUI?.Feedback?.ShowToast(res.Message, CombatFeedbackStyle.NormalDamage);
                return;
            }

            EnsureHeroOnWalkableSurfaceTile();
            ClearSurfaceClickMove();
            _hud?.ToggleTab(HudTab.None);
            _hud?.SetGameplayHudVisible(true);
            _surfaceRenderer?.SetWorldVisible(true);
            _surfaceRenderer?.MothershipController?.ConfigureConquestMode(Session.IsActivePlanetConquered);
            _dirtyVisual = true;
            RefreshVisualsNow();
            float landHy = _surfaceRenderer != null && Session.ActiveGrid != null
                ? _surfaceRenderer.SampleLiveSurfaceY(Session.ActiveGrid, Session.HeroWorldX, Session.HeroWorldZ)
                : TerraNovaLocomotionRules.HeightStepMeters;
            _cameraRig?.SnapToFocus(PlanetSurfaceRenderer.TileToWorldPos(Session.HeroWorldX, Session.HeroWorldZ, landHy));
            _hud?.RefreshAll();
            ExclusiveUI?.Feedback?.ShowToast(res.Message, CombatFeedbackStyle.AchievementToast);
            if (Application.isPlaying && Session != null)
            {
                var landedPlanet = Session.ActivePlanet ?? targetPlanet ?? ResolvePlanetAndRegisterIfExtra(resolvedTargetId);
                string keyId = !string.IsNullOrWhiteSpace(landedPlanet?.PlanetId)
                    ? landedPlanet.PlanetId
                    : (!string.IsNullOrWhiteSpace(resolvedTargetId) ? resolvedTargetId : "terra_nova");
                string planetName = !string.IsNullOrWhiteSpace(landedPlanet?.Name)
                    ? landedPlanet.Name
                    : (isTerraNova ? "Terra Nova" : keyId);
                var autoSaveRes = Session.TryAutoSaveOnFirstPlanetEntry(
                    $"planet_{keyId}",
                    $"{planetName} · Superfície",
                    "PlanetDiscover",
                    out _);
                if (autoSaveRes.Ok)
                    ExclusiveUI?.Feedback?.ShowToast(autoSaveRes.Message, CombatFeedbackStyle.AchievementToast);
            }
        }

        private void HandleCosmicCombatTacticalInput()
        {
            var battle = Session?.ActiveOrbitalBattle;
            if (battle == null || battle.Phase != OrbitalBattlePhase.Simulating3D) return;

            var kb = Keyboard.current;
            if (kb != null
                && !UIInputBlocker.AreGameplayKeysBlocked
                && !GameInputBindings.IsListening
                && !GameInputBindings.IsTextInputFocused())
            {
                // Melhoria 1: Espaço = Câmera Lenta Tática (0.25x — Visão do Marechal)
                if (kb.spaceKey.wasPressedThisFrame)
                {
                    battle.ToggleTacticalSlowMo();
                    ExclusiveUI?.Feedback?.ShowToast(
                        battle.TacticalSlowMoActive ? "VISÃO DO MARECHAL ATIVA (0.25x)" : "Velocidade Tática Normal (1.0x)",
                        CombatFeedbackStyle.AchievementToast);
                }

                // Melhoria 2: 3 Posturas com trade-offs reais (Q / W / E)
                if (kb.qKey.wasPressedThisFrame && battle.TrySetPosture(OrbitalFleetPosture.Advance, out string qMsg))
                    ExclusiveUI?.Feedback?.ShowToast(qMsg, CombatFeedbackStyle.AchievementToast);
                if (kb.wKey.wasPressedThisFrame && battle.TrySetPosture(OrbitalFleetPosture.ProtectFlagship, out string wMsg))
                    ExclusiveUI?.Feedback?.ShowToast(wMsg, CombatFeedbackStyle.AchievementToast);
                if (kb.eKey.wasPressedThisFrame && battle.TrySetPosture(OrbitalFleetPosture.Intercept, out string eMsg))
                    ExclusiveUI?.Feedback?.ShowToast(eMsg, CombatFeedbackStyle.AchievementToast);

                // 4 Habilidades Ativas da Nave-Mãe (1 / 2 / 3 / 4)
                if (kb.digit1Key.wasPressedThisFrame)
                {
                    battle.TryActivateSkill(OrbitalFlagshipSkillId.SolarCannonAnu, out string msg);
                    ExclusiveUI?.Feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast);
                }
                if (kb.digit2Key.wasPressedThisFrame)
                {
                    battle.TryActivateSkill(OrbitalFlagshipSkillId.QuantumShieldDome, out string msg);
                    ExclusiveUI?.Feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast);
                }
                if (kb.digit3Key.wasPressedThisFrame)
                {
                    battle.TryActivateSkill(OrbitalFlagshipSkillId.EmpGravityPulse, out string msg);
                    ExclusiveUI?.Feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast);
                }
                if (kb.digit4Key.wasPressedThisFrame)
                {
                    battle.TryActivateSkill(OrbitalFlagshipSkillId.EngineOverdrive, out string msg);
                    ExclusiveUI?.Feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast);
                }
            }

            // Clique 3D (esquerdo OU direito) em nave inimiga (ou Sifão Quântico) marca Foco de Alvo!
            var mouse = Mouse.current;
            bool leftShipClick = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool rightShipClick = mouse != null && mouse.rightButton.wasPressedThisFrame;
            if ((leftShipClick || rightShipClick) && Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
                if (Physics.Raycast(ray, out var hit, 220f))
                {
                    var tag = hit.collider != null ? hit.collider.GetComponentInParent<OrbitalShipClickTag>() : null;
                    if (tag != null && !tag.IsPlayerFleet)
                    {
                        if (rightShipClick) CameraOrbitInput.CancelGesture();
                        if (tag.IsBossPart && battle.SetBossPartTarget(tag.BossPartKind))
                        {
                            ExclusiveUI?.Feedback?.ShowToast($"Foco no módulo do Boss: {tag.BossPartKind}!", CombatFeedbackStyle.AchievementToast);
                        }
                        else if (battle.SetFocusTarget(tag.ActorId))
                        {
                            ExclusiveUI?.Feedback?.ShowToast("Foco de Alvo travado!", CombatFeedbackStyle.AchievementToast);
                        }
                    }
                }
            }
        }
    }
}
