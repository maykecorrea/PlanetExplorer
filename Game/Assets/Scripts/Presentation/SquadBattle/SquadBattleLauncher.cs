using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Entrada e saída do modo Batalha de Esquadrão sem perder a campanha: cria uma cena aditiva em runtime,
    /// congela e oculta a cena atual (câmeras, luzes, volumes, canvases, UI Toolkit, áudio) preservando o
    /// <see cref="EventSystem"/> único (evitando que o <see cref="InputSystemUIInputModule"/> e o UI Toolkit percam
    /// cliques ao descarregar a cena aditiva) e restaura tudo ao sair, aplicando a recompensa na economia real.
    /// </summary>
    public static class SquadBattleLauncher
    {
        public const string RuntimeSceneName = "SquadBattle_Runtime";
        public const string InputOwner = "squad-battle";

        private struct RenderSettingsSnapshot
        {
            public bool Valid;
            public AmbientMode AmbientMode;
            public Color AmbientLight;
            public Color AmbientSkyColor;
            public Color AmbientEquatorColor;
            public Color AmbientGroundColor;
            public bool Fog;
            public FogMode FogMode;
            public Color FogColor;
            public float FogStartDistance;
            public float FogEndDistance;
            public float FogDensity;
            public Material Skybox;
        }

        private static bool _active;
        private static int _launchGeneration;
        private static AsyncOperation _pendingLoadOp;
        private static Scene _scene;
        private static Scene _previousActive;
        private static float _prevTimeScale = 1f;
        private static CursorLockMode _prevCursorLock = CursorLockMode.None;
        private static bool _prevCursorVisible = true;
        private static RenderSettingsSnapshot _renderSnapshot;
        private static readonly List<Behaviour> _disabled = new List<Behaviour>();
        private static readonly List<Renderer> _disabledRenderers = new List<Renderer>();
        private static readonly List<(VisualElement ve, StyleEnum<DisplayStyle> prev)> _hiddenUi = new List<(VisualElement, StyleEnum<DisplayStyle>)>();
        private static readonly HashSet<VisualElement> _hiddenUiSet = new HashSet<VisualElement>();
        private static readonly List<AudioSource> _paused = new List<AudioSource>();
        private static GameBootstrapController _boot;
        private static bool _isPlanetaryConquest;
        private static bool _isSiegeDefense;
        private static string _conquestPlanetId;
        private static System.Action<bool> _onConquestComplete;

        public static bool IsActive => _active;
        public static bool IsSiegeDefense => _isSiegeDefense;

        public static void Launch(SquadAiDifficulty difficulty = SquadAiDifficulty.Normal)
        {
            LaunchInternal(false, null, null, 1, difficulty, null);
        }

        /// <summary>
        /// Inicia o Modo Conquista Planetária (StarCraft + LoL + Warcraft) para conquistar um planeta.
        /// Ao vencer, aplica espólios, marca conquista e entra direto no Modo Base daquele planeta!
        /// </summary>
        public static void LaunchPlanetaryConquest(
            string planetId,
            string planetName,
            int planetTier,
            SquadAiDifficulty difficulty = SquadAiDifficulty.Normal,
            System.Action<bool> onComplete = null)
        {
            LaunchInternal(true, planetId, planetName, planetTier, difficulty, onComplete);
        }

        /// <summary>
        /// Sai com segurança do RTS (restaurando UIInputBlocker, Time.timeScale, cursor, DontDestroyOnLoad e áudio)
        /// e carrega a cena dedicada da Fortaleza Imperial Arconde (<c>Scene_ArchonBase</c>).
        /// Retorna false (sem interromper o RTS) se <c>Scene_ArchonBase</c> não estiver carregável no BuildSettings.
        /// </summary>
        public static bool LaunchArchonBase()
        {
            string sceneName = PlanetDiscover.Core.ArchonBase.ArchonBaseWorldData.SceneName;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogWarning($"[SquadBattle] Cena '{sceneName}' ausente do BuildSettings.");
                return false;
            }

            GameSession sessionToKeep = (_boot != null && _boot.Session != null)
                ? _boot.Session
                : KharDunSceneRuntimeController.SharedPhase1Session;

            if (_active)
            {
                Exit(false, 0, 0, 0, false);
            }

            Time.timeScale = 1f;
            UIInputBlocker.CloseModal(InputOwner);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            if (sessionToKeep != null)
            {
                sessionToKeep.CurrentSaveSceneName = sceneName;
                sessionToKeep.CurrentSaveLocationLabel = "Fortaleza Imperial Arconde";
                KharDunSceneRuntimeController.SharedPhase1Session = sessionToKeep;
            }

            if (!MapTransitionLoadingController.TransitionToScene(sceneName, "archon_base", sessionToKeep))
                SceneManager.LoadScene(sceneName, LoadSceneMode.Single);

            return true;
        }

        private static void LaunchInternal(
            bool isPlanetaryConquest,
            string planetId,
            string planetName,
            int planetTier,
            SquadAiDifficulty difficulty,
            System.Action<bool> onComplete)
        {
            if (_active) return;
            _active = true;
            int launchGen = ++_launchGeneration;
            _pendingLoadOp = null;
            _isPlanetaryConquest = isPlanetaryConquest;
            _isSiegeDefense = false;
            _conquestPlanetId = planetId;
            _onConquestComplete = onComplete;
            _boot = Object.FindFirstObjectByType<GameBootstrapController>();

            string heroName = null;
            List<string> realPartyIds = null;
            PlanetNode planetNode = null;
            int initialBonusSupply = 0;
            bool abortedByGate = false;
            string gateMessage = null;
            try
            {
                if (_boot != null && _boot.Session != null)
                {
                    heroName = _boot.Session.Journey != null ? _boot.Session.Journey.HeroName : null;
                    if (_boot.Session.PlayerSquad != null && _boot.Session.PlayerSquad.Count > 0)
                    {
                        realPartyIds = new List<string>();
                        foreach (var u in _boot.Session.PlayerSquad)
                        {
                            if (u != null && !string.IsNullOrEmpty(u.UnitId))
                                realPartyIds.Add(u.UnitId);
                        }
                    }
                    if (_boot.Session.Galaxy != null && !string.IsNullOrEmpty(planetId))
                        planetNode = _boot.Session.Galaxy.GetPlanet(planetId);
                    if (_boot.Session.PlanetConquest != null)
                    {
                        var bonuses = _boot.Session.PlanetConquest.GetGalacticConquestBonuses();
                        if (bonuses != null)
                            initialBonusSupply = Mathf.Max(0, bonuses.InitialRtsSupplyBonus);
                        if (isPlanetaryConquest && !string.IsNullOrEmpty(planetId))
                            _isSiegeDefense = _boot.Session.PlanetConquest.IsPlanetUnderSiege(planetId);
                    }
                    if (isPlanetaryConquest && !string.IsNullOrEmpty(planetId) && !_isSiegeDefense)
                    {
                        var startRes = _boot.Session.StartPlanetaryConquestBattle(planetId, devOverride: DevModeController.IsDevModeEnabled);
                        if (!startRes.Ok)
                        {
                            abortedByGate = true;
                            gateMessage = startRes.Message;
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] Erro ao preparar Conquista Planetária: " + ex.Message);
                heroName = null;
            }

            if (abortedByGate)
            {
                var failedBoot = _boot;
                _active = false;
                _isPlanetaryConquest = false;
                _isSiegeDefense = false;
                _conquestPlanetId = null;
                _onConquestComplete = null;
                _boot = null;
                if (!string.IsNullOrEmpty(gateMessage))
                {
                    try { failedBoot?.ExclusiveUI?.Feedback?.ShowToast(gateMessage, CombatFeedbackStyle.CriticalDamage, 3.2f); } catch { }
                    Debug.LogWarning("[SquadBattle] Conquista bloqueada: " + gateMessage);
                }
                return;
            }

            _previousActive = SceneManager.GetActiveScene();
            _prevCursorLock = UnityEngine.Cursor.lockState;
            _prevCursorVisible = UnityEngine.Cursor.visible;
            CaptureRenderSettings();

            UguiEventSystemBootstrap.Ensure();
            SuspendLoadedScenes();

            _prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            UIInputBlocker.OpenModal(InputOwner);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            try
            {
                bool useDedicatedScene = Application.isPlaying
                    && Application.CanStreamedLevelBeLoaded(SquadBattleSceneBootstrap.SceneName);

                if (useDedicatedScene)
                {
                    if (isPlanetaryConquest)
                        SquadBattleSceneBootstrap.SetPendingPlanetaryConquest(
                            planetNode, planetId, planetName, planetTier, realPartyIds, heroName, difficulty, initialBonusSupply, _isSiegeDefense);
                    else
                        SquadBattleSceneBootstrap.SetPendingSkirmish(realPartyIds, heroName, difficulty);

                    var loadOp = SceneManager.LoadSceneAsync(SquadBattleSceneBootstrap.SceneName, LoadSceneMode.Additive);
                    if (loadOp != null)
                    {
                        _pendingLoadOp = loadOp;
                        bool capturedSiege = _isSiegeDefense;
                        Scene prevAtLaunch = _previousActive;
                        loadOp.completed += _ => HandleAdditiveSceneLoadCompleted(
                            launchGen, prevAtLaunch, isPlanetaryConquest, planetNode, planetId, planetName,
                            planetTier, realPartyIds, heroName, difficulty, initialBonusSupply, capturedSiege);
                        return;
                    }

                    SquadBattleSceneBootstrap.ConsumePendingConfig();
                }

                CreateRuntimeSceneAndInit(
                    isPlanetaryConquest, planetNode, planetId, planetName, planetTier,
                    realPartyIds, heroName, difficulty, initialBonusSupply, _isSiegeDefense);
            }
            catch (System.Exception ex)
            {
                SquadBattleSceneBootstrap.ConsumePendingConfig();
                Debug.LogError("[SquadBattle] Erro ao criar/inicializar cena RTS — restaurando estado anterior: " + ex);
                Exit(false, 0, 0, 0);
            }
        }

        private static void HandleAdditiveSceneLoadCompleted(
            int launchGen,
            Scene prevAtLaunch,
            bool isPlanetaryConquest,
            PlanetNode planetNode,
            string planetId,
            string planetName,
            int planetTier,
            List<string> realPartyIds,
            string heroName,
            SquadAiDifficulty difficulty,
            int initialBonusSupply,
            bool isSiegeDefense)
        {
            if (launchGen == _launchGeneration)
                _pendingLoadOp = null;

            Scene loaded = FindLoadedDedicatedConquestScene(prevAtLaunch);

            // Exit() ou um novo Launch() ocorreu enquanto a cena carregava: evita vazar cena ou estado.
            if (launchGen != _launchGeneration || !_active)
            {
                if (loaded.IsValid() && loaded.isLoaded && loaded != prevAtLaunch && loaded != _scene)
                    SceneManager.UnloadSceneAsync(loaded);
                return;
            }

            if (!loaded.IsValid() || !loaded.isLoaded)
            {
                SquadBattleSceneBootstrap.ConsumePendingConfig();
                Debug.LogWarning("[SquadBattle] Cena dedicada Scene_PlanetaryConquest não carregou — usando fallback CreateScene.");
                try
                {
                    CreateRuntimeSceneAndInit(
                        isPlanetaryConquest, planetNode, planetId, planetName, planetTier,
                        realPartyIds, heroName, difficulty, initialBonusSupply, isSiegeDefense);
                }
                catch (System.Exception ex)
                {
                    Debug.LogError("[SquadBattle] Falha no fallback CreateScene: " + ex);
                    Exit(false, 0, 0, 0);
                }
                return;
            }

            try
            {
                _scene = loaded;
                SceneManager.SetActiveScene(_scene);

                SquadBattleSceneBootstrap bootstrap = null;
                var roots = _scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    if (roots[i] == null) continue;
                    bootstrap = roots[i].GetComponentInChildren<SquadBattleSceneBootstrap>(true);
                    if (bootstrap != null) break;
                }

                if (bootstrap != null)
                {
                    var guard = bootstrap.GetComponent<SquadBattleLifecycleGuard>() ?? bootstrap.gameObject.AddComponent<SquadBattleLifecycleGuard>();
                    guard.Arm(_scene);
                    bootstrap.InitializeFromPendingOrDefault();
                }
                else
                {
                    SquadBattleSceneBootstrap.ConsumePendingConfig();
                    var root = new GameObject("SquadBattleRoot");
                    SceneManager.MoveGameObjectToScene(root, _scene);
                    var guard = root.AddComponent<SquadBattleLifecycleGuard>();
                    guard.Arm(_scene);
                    var ctrl = root.AddComponent<SquadBattleController>();
                    if (isPlanetaryConquest)
                        ctrl.InitPlanetaryConquestForPlanet(planetNode, planetId, planetName, planetTier, realPartyIds, heroName, difficulty, initialBonusSupply, isSiegeDefense);
                    else
                        ctrl.Init(realPartyIds, heroName, difficulty);
                }
            }
            catch (System.Exception ex)
            {
                SquadBattleSceneBootstrap.ConsumePendingConfig();
                Debug.LogError("[SquadBattle] Erro ao inicializar Scene_PlanetaryConquest — restaurando estado anterior: " + ex);
                Exit(false, 0, 0, 0);
            }
        }

        private static Scene FindLoadedDedicatedConquestScene(Scene excludedScene)
        {
            for (int s = SceneManager.sceneCount - 1; s >= 0; s--)
            {
                Scene sc = SceneManager.GetSceneAt(s);
                if (sc.IsValid() && sc.isLoaded
                    && sc != excludedScene
                    && string.Equals(sc.name, SquadBattleSceneBootstrap.SceneName, System.StringComparison.OrdinalIgnoreCase))
                    return sc;
            }
            Scene fallback = SceneManager.GetSceneByName(SquadBattleSceneBootstrap.SceneName);
            return fallback.IsValid() && fallback.isLoaded && fallback != excludedScene ? fallback : default;
        }

        private static void CreateRuntimeSceneAndInit(
            bool isPlanetaryConquest,
            PlanetNode planetNode,
            string planetId,
            string planetName,
            int planetTier,
            List<string> realPartyIds,
            string heroName,
            SquadAiDifficulty difficulty,
            int initialBonusSupply,
            bool isSiegeDefense)
        {
            _scene = SceneManager.CreateScene(RuntimeSceneName + "_" + Time.frameCount);
            SceneManager.SetActiveScene(_scene);
            var root = new GameObject("SquadBattleRoot");
            SceneManager.MoveGameObjectToScene(root, _scene);
            var guard = root.AddComponent<SquadBattleLifecycleGuard>();
            guard.Arm(_scene);
            var ctrl = root.AddComponent<SquadBattleController>();
            if (isPlanetaryConquest)
                ctrl.InitPlanetaryConquestForPlanet(planetNode, planetId, planetName, planetTier, realPartyIds, heroName, difficulty, initialBonusSupply, isSiegeDefense);
            else
                ctrl.Init(realPartyIds, heroName, difficulty);
        }

        private sealed class SquadBattleLifecycleGuard : MonoBehaviour
        {
            private Scene _ownedScene;
            private bool _armed;
            private bool _quitting;

            public void Arm(Scene ownedScene)
            {
                _ownedScene = ownedScene;
                _armed = true;
            }

            private void OnApplicationQuit() => _quitting = true;

            private void OnDestroy()
            {
                if (_quitting || !_armed || !_active || _scene != _ownedScene) return;
                Exit(false, 0, 0, 0);
            }
        }

        /// <summary>Volta para a campanha. Na Conquista Planetária, vitória entra automaticamente no Modo Base!</summary>
        public static void Exit(bool applyRewards, int metals, int minerals, int organic, bool victory = false)
            => Exit(applyRewards, metals, minerals, organic, victory, null, true);

        /// <summary>Volta para a campanha sincronizando relatório completo de batalha ou defesa de cerco de forma offline-safe.</summary>
        public static void Exit(bool applyRewards, int metals, int minerals, int organic, bool victory, SquadMatchReport report, bool autoFoundBase = true)
        {
            if (!_active) return;
            _active = false;
            _launchGeneration++;
            if (_pendingLoadOp != null)
            {
                SquadBattleSceneBootstrap.ConsumePendingConfig();
                _pendingLoadOp = null;
            }
            bool wasConquest = _isPlanetaryConquest;
            bool wasSiegeDefense = _isSiegeDefense;
            string conquestPlanet = _conquestPlanetId;
            var onDone = _onConquestComplete;
            _isPlanetaryConquest = false;
            _isSiegeDefense = false;
            _conquestPlanetId = null;
            _onConquestComplete = null;

            var sceneToUnload = _scene;
            _scene = default;

            if (sceneToUnload.IsValid() && sceneToUnload.isLoaded)
            {
                foreach (var rootGo in sceneToUnload.GetRootGameObjects())
                {
                    if (rootGo != null) rootGo.SetActive(false);
                }
            }

            if (_previousActive.IsValid() && _previousActive.isLoaded)
                SceneManager.SetActiveScene(_previousActive);

            RestoreRenderSettings();
            ResumeLoadedScenes();
            Time.timeScale = _prevTimeScale <= 0f ? 1f : _prevTimeScale;
            UnityEngine.Cursor.lockState = _prevCursorLock;
            UnityEngine.Cursor.visible = _prevCursorVisible;
            UIInputBlocker.CloseModal(InputOwner);
            RestoreEventSystemAndInput();

            if (sceneToUnload.IsValid() && sceneToUnload.isLoaded)
            {
                var unloadOp = SceneManager.UnloadSceneAsync(sceneToUnload);
                if (unloadOp != null)
                    unloadOp.completed += _ => RestoreEventSystemAndInput();
            }

            if (_boot != null && _boot.Session != null)
            {
                if (wasConquest)
                {
                    if (wasSiegeDefense)
                    {
                        if (applyRewards && victory && _boot.Session.PlanetConquest != null && !string.IsNullOrEmpty(conquestPlanet))
                        {
                            if (_boot.Session.PlanetConquest.ResolveColonySiegeVictory(conquestPlanet, out var siegeReward, out string siegeMsg) && siegeReward != null)
                            {
                                if (_boot.Session.Inventory != null)
                                    _boot.Session.Inventory.Gold += Mathf.Max(0, siegeReward.Sovereigns);
                                _boot.Session.CrystalDust += Mathf.Max(0, siegeReward.CrystalDust);
                                if (_boot.Session.ResourceMine != null)
                                {
                                    var mine = _boot.Session.ResourceMine;
                                    if (siegeReward.Metals > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Metals, siegeReward.Metals, _boot.Session.Inventory);
                                    if (siegeReward.Minerals > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Minerals, siegeReward.Minerals, _boot.Session.Inventory);
                                    if (siegeReward.Organic > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter, siegeReward.Organic, _boot.Session.Inventory);
                                }
                                try { _boot.ExclusiveUI?.Feedback?.ShowToast(siegeMsg, CombatFeedbackStyle.AchievementToast, 4.0f); } catch { }
                            }
                        }

                        if (applyRewards)
                            TrySyncSiegeWithBackend(_boot.Session, conquestPlanet, victory);
                    }
                    else
                    {
                        if (applyRewards)
                        {
                            var completeRes = _boot.Session.CompletePlanetaryConquestBattle(
                                conquestPlanet,
                                victory: victory,
                                bonusMetals: metals,
                                bonusMinerals: minerals,
                                bonusOrganic: organic,
                                autoFoundBase: victory && autoFoundBase);

                            // Paridade de recompensas: credita delta positivo de SOB/Pó do SquadMatchReport além da base fixa de CompletePlanetaryConquestBattle.
                            if (victory && completeRes.Ok && report != null)
                            {
                                string resolvedId = !string.IsNullOrWhiteSpace(conquestPlanet)
                                    ? conquestPlanet.Trim()
                                    : (_boot.Session.ActivePlanet != null ? _boot.Session.ActivePlanet.PlanetId : PlanetConquestManager.RecommendedFirstBasePlanetId);
                                var targetPlanet = _boot.Session.Galaxy != null ? _boot.Session.Galaxy.GetPlanet(resolvedId) : null;
                                int danger = targetPlanet != null ? targetPlanet.DangerLevel : 1;
                                int baseSov = 320 + danger * 180;
                                int baseDust = 40 + danger * 20;
                                int deltaSov = report.RewardSovereigns - baseSov;
                                int deltaDust = report.RewardCrystalDust - baseDust;
                                if (deltaSov > 0 && _boot.Session.Inventory != null)
                                    _boot.Session.Inventory.Gold += deltaSov;
                                if (deltaDust > 0)
                                    _boot.Session.CrystalDust += deltaDust;
                            }

                            // B3: Em derrota com espólios de participação mostrados na tela final, deposita todos os espólios prometidos!
                            if (!victory)
                            {
                                if (_boot.Session.ResourceMine != null)
                                {
                                    var mine = _boot.Session.ResourceMine;
                                    int mAmt = Mathf.Max(0, metals);
                                    int minAmt = Mathf.Max(0, minerals);
                                    int orgAmt = Mathf.Max(0, organic);
                                    if (mAmt > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Metals, mAmt, _boot.Session.Inventory);
                                    if (minAmt > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Minerals, minAmt, _boot.Session.Inventory);
                                    if (orgAmt > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter, orgAmt, _boot.Session.Inventory);
                                }
                                if (report != null)
                                {
                                    int defeatSov = Mathf.Max(0, report.RewardSovereigns);
                                    int defeatDust = Mathf.Max(0, report.RewardCrystalDust);
                                    if (defeatSov > 0 && _boot.Session.Inventory != null)
                                        _boot.Session.Inventory.Gold += defeatSov;
                                    if (defeatDust > 0)
                                        _boot.Session.CrystalDust += defeatDust;
                                }
                            }

                            TrySyncBattleReportWithBackend(_boot.Session, conquestPlanet, victory, report);
                        }

                        // B2: Em Desistência ou Derrota, reverte GroundConquestBattle -> ReadyForMothershipLanding se a órbita já estava livre!
                        if (!victory && _boot.Session.PlanetConquest != null && !string.IsNullOrEmpty(conquestPlanet))
                        {
                            var rec = _boot.Session.PlanetConquest.GetRecord(conquestPlanet);
                            if (rec != null
                                && !rec.IsConquered
                                && rec.Stage == PlanetDiscover.Core.Cosmos.PlanetConquestStage.GroundConquestBattle
                                && rec.OrbitCleared)
                            {
                                rec.Stage = PlanetDiscover.Core.Cosmos.PlanetConquestStage.ReadyForMothershipLanding;
                            }
                        }
                    }

                    try { _boot.RefreshAfterPlanetaryConquest(victory && !wasSiegeDefense && autoFoundBase); }
                    catch (System.Exception ex) { Debug.LogWarning("[SquadBattle] RefreshAfterPlanetaryConquest falhou: " + ex.Message); }

                    if (applyRewards || !victory)
                    {
                        try { _boot.SaveGame(); }
                        catch (System.Exception ex) { Debug.LogWarning("[SquadBattle] Falha ao salvar conquista: " + ex.Message); }
                    }
                }
                else if (applyRewards && _boot.Session.ResourceMine != null)
                {
                    var mine = _boot.Session.ResourceMine;
                    mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Metals, Mathf.Max(0, metals), _boot.Session.Inventory);
                    mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Minerals, Mathf.Max(0, minerals), _boot.Session.Inventory);
                    mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter, Mathf.Max(0, organic), _boot.Session.Inventory);
                    try { _boot.SaveGame(); } catch (System.Exception ex) { Debug.LogWarning("[SquadBattle] Falha ao salvar recompensa: " + ex.Message); }
                }
            }
            _boot = null;
            onDone?.Invoke(victory);
        }

        private static bool TryResolveBackendContext(GameSession session, out PlanetConquestApiClient client, out string token, out string accountId)
        {
            client = null;
            token = null;
            accountId = session != null ? session.ActiveAccountId : null;
            if (!Application.isPlaying) return false;

            try
            {
                var vps = VpsAccountBackend.ActiveBackend;
                if (vps == null || !vps.IsOnline) return false;
                token = vps.ActivePlayToken;
                if (!string.IsNullOrWhiteSpace(vps.ActiveRemoteAccountId))
                    accountId = vps.ActiveRemoteAccountId.Trim();
                if (string.IsNullOrWhiteSpace(accountId)) return false;
                string baseUrl = !string.IsNullOrWhiteSpace(vps.ActiveApiBaseUrl)
                    ? vps.ActiveApiBaseUrl
                    : BackendEndpointConfig.ResolveApiBaseUrl();
                client = new PlanetConquestApiClient(baseUrl);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void TrySyncBattleReportWithBackend(GameSession session, string planetId, bool victory, SquadMatchReport report)
        {
            if (string.IsNullOrEmpty(planetId)) return;
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId)) return;
                client.ReportBattle(
                    token,
                    accountId,
                    planetId,
                    victory,
                    report != null ? report.DurationSeconds : 0f,
                    report != null ? report.TroopsTrained : 0,
                    report != null ? report.CreepsKilled : 0,
                    report != null ? report.RelaysCaptured : 0,
                    report != null ? report.GeneralsDefeated : 0,
                    blocking: false,
                    cb: null);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] ReportBattle offline-safe ignorado: " + ex.Message);
            }
        }

        private static void TrySyncSiegeWithBackend(GameSession session, string planetId, bool victory)
        {
            if (string.IsNullOrEmpty(planetId)) return;
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId)) return;
                client.ResolveSiege(token, accountId, planetId, victory, blocking: false, cb: null);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] ResolveSiege offline-safe ignorado: " + ex.Message);
            }
        }

        private static void SuspendLoadedScenes()
        {
            _disabled.Clear(); _disabledRenderers.Clear(); _hiddenUi.Clear(); _hiddenUiSet.Clear(); _paused.Clear();
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var c in root.GetComponentsInChildren<Camera>(false)) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<AudioListener>(false)) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<Light>(false)) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<Volume>(false)) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<Canvas>(false)) if (c.isRootCanvas) Disable(c);
                    // EventSystem permanece ativo (reutilizado pela cena RTS para manter o UI Toolkit e InputSystem intactos).
                    foreach (var d in root.GetComponentsInChildren<UIDocument>(false)) HideDocument(d);
                    foreach (var a in root.GetComponentsInChildren<AudioSource>(false)) if (a.isPlaying) { a.Pause(); _paused.Add(a); }
                }
            }
            // B6: Suspende também AudioListeners, Canvases, AudioSources e UIDocuments em DontDestroyOnLoad (evita aviso de 2 AudioListeners!)
            foreach (var d in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                if (d != null && d.gameObject.scene.name == "DontDestroyOnLoad") HideDocument(d);
            foreach (var al in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (al != null && al.gameObject.scene.name == "DontDestroyOnLoad") Disable(al);
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c != null && c.isRootCanvas && c.gameObject.scene.name == "DontDestroyOnLoad") Disable(c);
            foreach (var a in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (a != null && a.gameObject.scene.name == "DontDestroyOnLoad" && a.isPlaying) { a.Pause(); _paused.Add(a); }
        }

        private static void Disable(Behaviour b)
        {
            if (b == null || !b.enabled) return;
            b.enabled = false;
            _disabled.Add(b);
        }

        private static void HideDocument(UIDocument d)
        {
            if (d == null || !d.enabled) return;
            var ve = d.rootVisualElement;
            if (ve == null || !_hiddenUiSet.Add(ve)) return;
            var prev = ve.style.display;
            if (prev.keyword == StyleKeyword.Undefined && prev.value == DisplayStyle.None) return;
            _hiddenUi.Add((ve, prev));
            ve.style.display = DisplayStyle.None;
        }

        private static void ResumeLoadedScenes()
        {
            foreach (var b in _disabled) if (b != null) b.enabled = true;
            foreach (var r in _disabledRenderers) if (r != null) r.enabled = true;
            foreach (var (ve, prev) in _hiddenUi) if (ve != null) ve.style.display = prev;
            foreach (var a in _paused) if (a != null) a.UnPause();
            _disabled.Clear(); _disabledRenderers.Clear(); _hiddenUi.Clear(); _hiddenUiSet.Clear(); _paused.Clear();
        }

        private static void RestoreEventSystemAndInput()
        {
            if (_active) return;

            var esGo = UguiEventSystemBootstrap.Ensure();
            var es = esGo != null ? esGo.GetComponent<EventSystem>() : EventSystem.current;
            if (es != null)
            {
                if (!es.gameObject.activeSelf) es.gameObject.SetActive(true);
                if (!es.enabled) es.enabled = true;
                es.SetSelectedGameObject(null);

                var uiMod = es.GetComponent<InputSystemUIInputModule>();
                if (uiMod != null)
                {
                    if (!uiMod.enabled) uiMod.enabled = true;
                    if (uiMod.actionsAsset != null && !uiMod.actionsAsset.enabled)
                        uiMod.actionsAsset.Enable();
                    if (uiMod.point != null && uiMod.point.action != null && !uiMod.point.action.enabled)
                        uiMod.point.action.Enable();
                    if (uiMod.leftClick != null && uiMod.leftClick.action != null && !uiMod.leftClick.action.enabled)
                        uiMod.leftClick.action.Enable();
                    if (uiMod.rightClick != null && uiMod.rightClick.action != null && !uiMod.rightClick.action.enabled)
                        uiMod.rightClick.action.Enable();
                    if (uiMod.scrollWheel != null && uiMod.scrollWheel.action != null && !uiMod.scrollWheel.action.enabled)
                        uiMod.scrollWheel.action.Enable();
                    if (uiMod.submit != null && uiMod.submit.action != null && !uiMod.submit.action.enabled)
                        uiMod.submit.action.Enable();
                    if (uiMod.cancel != null && uiMod.cancel.action != null && !uiMod.cancel.action.enabled)
                        uiMod.cancel.action.Enable();
                }
            }
        }

        private static void CaptureRenderSettings()
        {
            _renderSnapshot = new RenderSettingsSnapshot
            {
                Valid = true,
                AmbientMode = RenderSettings.ambientMode,
                AmbientLight = RenderSettings.ambientLight,
                AmbientSkyColor = RenderSettings.ambientSkyColor,
                AmbientEquatorColor = RenderSettings.ambientEquatorColor,
                AmbientGroundColor = RenderSettings.ambientGroundColor,
                Fog = RenderSettings.fog,
                FogMode = RenderSettings.fogMode,
                FogColor = RenderSettings.fogColor,
                FogStartDistance = RenderSettings.fogStartDistance,
                FogEndDistance = RenderSettings.fogEndDistance,
                FogDensity = RenderSettings.fogDensity,
                Skybox = RenderSettings.skybox
            };
        }

        private static void RestoreRenderSettings()
        {
            if (!_renderSnapshot.Valid) return;
            RenderSettings.ambientMode = _renderSnapshot.AmbientMode;
            RenderSettings.ambientLight = _renderSnapshot.AmbientLight;
            RenderSettings.ambientSkyColor = _renderSnapshot.AmbientSkyColor;
            RenderSettings.ambientEquatorColor = _renderSnapshot.AmbientEquatorColor;
            RenderSettings.ambientGroundColor = _renderSnapshot.AmbientGroundColor;
            RenderSettings.fog = _renderSnapshot.Fog;
            RenderSettings.fogMode = _renderSnapshot.FogMode;
            RenderSettings.fogColor = _renderSnapshot.FogColor;
            RenderSettings.fogStartDistance = _renderSnapshot.FogStartDistance;
            RenderSettings.fogEndDistance = _renderSnapshot.FogEndDistance;
            RenderSettings.fogDensity = _renderSnapshot.FogDensity;
            RenderSettings.skybox = _renderSnapshot.Skybox;
            _renderSnapshot.Valid = false;
        }
    }
}
