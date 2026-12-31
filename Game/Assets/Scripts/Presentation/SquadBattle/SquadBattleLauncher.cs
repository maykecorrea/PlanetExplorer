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
        private static GameSession _explicitSession;
        private static System.Action<bool> _onRefreshAfterConquest;
        private static System.Action _onSaveGame;
        private static System.Action<string, CombatFeedbackStyle, float> _onShowToast;
        public const float MinDefeatRewardSeconds = 15f;
        public const long DefeatRewardCooldownMs = 30000L;

        private static bool _isPlanetaryConquest;
        private static bool _isSiegeDefense;
        private static bool _allowAutoFoundBase = true;
        private static bool _pendingAllowAutoFoundBase = true;
        private static bool _launchedFromSpaceFlight;
        private static string _prevSaveLocationLabel;
        private static string _activeBattleId;
        private static long _lastDefeatRewardAtMs;
        private static string _callerSceneName;
        private static bool _suppressFallbackLoadOnExit;
        private static Scene _standaloneExitingScene;
        private static float _standaloneExitStartTime;
        private static string _conquestPlanetId;
        private static System.Action<bool> _onConquestComplete;

        public static bool IsActive => _active;
        public static bool IsSiegeDefense => _isSiegeDefense;
        public static bool CanAutoFoundBase => _allowAutoFoundBase;
        public static string ActiveBattleId => _activeBattleId;
        public static bool PendingStartWithoutPlayerMain { get; set; }
        public static GameSession ActiveSession => ResolveActiveSession();

        /// <summary>
        /// Registra o contexto de sessão/callbacks para cenas sem <see cref="GameBootstrapController"/>
        /// (como <c>Scene_ArchonBase</c> e <c>Scene_Secret_*</c>), evitando perda de espólios, conquista, save ou sync VPS.
        /// </summary>
        public static void SetSessionContext(
            GameSession session,
            System.Action<bool> onRefreshAfterConquest = null,
            System.Action onSaveGame = null,
            System.Action<string, CombatFeedbackStyle, float> onShowToast = null)
        {
            _explicitSession = session;
            _onRefreshAfterConquest = onRefreshAfterConquest;
            _onSaveGame = onSaveGame;
            _onShowToast = onShowToast;
        }

        public static void ClearSessionContext()
        {
            _explicitSession = null;
            _onRefreshAfterConquest = null;
            _onSaveGame = null;
            _onShowToast = null;
        }

        private static GameSession ResolveActiveSession()
        {
            if (_boot != null && _boot.Session != null) return _boot.Session;
            if (_explicitSession != null) return _explicitSession;
            return KharDunSceneRuntimeController.SharedPhase1Session;
        }

        private static bool IsIsolatedCallerScene(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName)) return false;
            return string.Equals(sceneName, PlanetDiscover.Core.ArchonBase.ArchonBaseWorldData.SceneName, System.StringComparison.OrdinalIgnoreCase)
                || sceneName.StartsWith("Scene_Secret_", System.StringComparison.OrdinalIgnoreCase);
        }

        private static void EmitToast(string message, CombatFeedbackStyle style, float duration)
        {
            if (string.IsNullOrEmpty(message)) return;
            try
            {
                if (_onShowToast != null) _onShowToast(message, style, duration);
                else _boot?.ExclusiveUI?.Feedback?.ShowToast(message, style, duration);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] Falha ao exibir toast: " + ex.Message);
            }
        }

        public static void Launch(SquadAiDifficulty difficulty = SquadAiDifficulty.Normal)
        {
            LaunchInternal(false, null, null, 1, difficulty, null);
        }

        /// <summary>
        /// Inicia o Modo Conquista Planetária (StarCraft + LoL + Warcraft) para conquistar um planeta.
        /// Ao vencer, aplica espólios, marca conquista e entra direto no Modo Base daquele planeta!
        /// </summary>
        public static bool LaunchPlanetaryConquest(
            string planetId,
            string planetName,
            int planetTier,
            SquadAiDifficulty difficulty = SquadAiDifficulty.Normal,
            System.Action<bool> onComplete = null)
        {
            return LaunchInternal(true, planetId, planetName, planetTier, difficulty, onComplete);
        }

        /// <summary>
        /// Sobrecarga desacoplada para cenas sem <see cref="GameBootstrapController"/> (ex.: ArchonBase, Planetas Secretos).
        /// Garante persistência de vitória, espólios, conquista, save e sync VPS.
        /// </summary>
        public static bool LaunchPlanetaryConquest(
            GameSession session,
            string planetId,
            string planetName,
            int planetTier,
            SquadAiDifficulty difficulty,
            System.Action<bool> onComplete,
            System.Action<bool> onRefreshAfterConquest = null,
            System.Action onSaveGame = null,
            System.Action<string, CombatFeedbackStyle, float> onShowToast = null,
            bool allowAutoFoundBase = true)
        {
            if (_active) return false;
            _pendingAllowAutoFoundBase = allowAutoFoundBase;
            SetSessionContext(session, onRefreshAfterConquest, onSaveGame, onShowToast);
            return LaunchInternal(true, planetId, planetName, planetTier, difficulty, onComplete);
        }

        /// <summary>
        /// Sai com segurança do RTS (restaurando UIInputBlocker, Time.timeScale, cursor, DontDestroyOnLoad e áudio),
        /// salva a sessão ativa antes da transição e carrega a cena dedicada da Fortaleza Imperial Arconde (<c>Scene_ArchonBase</c>).
        /// Retorna false (sem interromper o RTS) se <c>Scene_ArchonBase</c> falhar ao carregar (verifique o BuildSettings apenas se ela estiver ausente).
        /// </summary>
        public static bool LaunchArchonBase()
        {
            string sceneName = PlanetDiscover.Core.ArchonBase.ArchonBaseWorldData.SceneName;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogWarning($"[SquadBattle] Falha ao carregar a cena '{sceneName}'. Verifique o BuildSettings apenas se ela estiver ausente.");
                return false;
            }

            GameSession sessionToKeep = ResolveActiveSession();
            bool wasActive = _active;
            bool wasConquest = _isPlanetaryConquest;
            bool wasSiegeDefense = _isSiegeDefense;
            var saveCb = _onSaveGame;
            var bootRef = _boot;

            if (wasActive)
            {
                string modeLabel = wasSiegeDefense ? "defesa de cerco" : (wasConquest ? "conquista" : "escaramuca");
                Debug.LogWarning($"[SquadBattle] LaunchArchonBase acionado durante batalha ativa ({modeLabel}) — encerrando sem recompensas e salvando sessao antes de abrir {sceneName}.");
                EmitToast("Encerrando batalha ativa e salvando progresso antes de abrir a Fortaleza Arconde.", CombatFeedbackStyle.CriticalDamage, 3.0f);

                _suppressFallbackLoadOnExit = true;
                try
                {
                    Exit(false, 0, 0, 0, false);
                }
                finally
                {
                    _suppressFallbackLoadOnExit = false;
                }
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
                PersistSessionSafe(sessionToKeep, bootRef, saveCb, "transicao_archon_base");
            }

            if (!MapTransitionLoadingController.TransitionToScene(sceneName, "archon_base", sessionToKeep))
                SceneManager.LoadScene(sceneName, LoadSceneMode.Single);

            return true;
        }

        private static bool LaunchInternal(
            bool isPlanetaryConquest,
            string planetId,
            string planetName,
            int planetTier,
            SquadAiDifficulty difficulty,
            System.Action<bool> onComplete)
        {
            if (_active) return false;
            _active = true;
            int launchGen = ++_launchGeneration;
            _pendingLoadOp = null;
            _isPlanetaryConquest = isPlanetaryConquest;
            _isSiegeDefense = false;
            _callerSceneName = null;
            bool requestedAutoFoundBase = _pendingAllowAutoFoundBase;
            _pendingAllowAutoFoundBase = true;
            _allowAutoFoundBase = requestedAutoFoundBase;
            _activeBattleId = null;
            PendingStartWithoutPlayerMain = false;
            _conquestPlanetId = planetId;
            _onConquestComplete = onComplete;
            _boot = Object.FindFirstObjectByType<GameBootstrapController>();
            GameSession session = ResolveActiveSession();
            if (_explicitSession == null && session != null)
                _explicitSession = session;
            _launchedFromSpaceFlight = session != null && session.CurrentMode == GameModeState.SpaceFlight3D;
            _prevSaveLocationLabel = session != null ? session.CurrentSaveLocationLabel : null;

            string heroName = null;
            List<string> realPartyIds = null;
            PlanetNode planetNode = null;
            int initialBonusSupply = 0;
            bool abortedByGate = false;
            string gateMessage = null;
            try
            {
                if (isPlanetaryConquest && !string.IsNullOrEmpty(planetId)
                    && SecretPlanetSceneCatalog.TryGetByPlanetId(planetId, out var secretSpec)
                    && !secretSpec.SupportsPlanetaryConquestRts)
                {
                    abortedByGate = true;
                    gateMessage = ConquestLocalization.Format(
                        "conquest.not_supported_secret",
                        "{0} não suporta Conquista Planetária RTS.",
                        "{0} does not support Planetary Conquest RTS.",
                        !string.IsNullOrWhiteSpace(planetName) ? planetName : planetId);
                }

                if (!abortedByGate && session != null)
                {
                    heroName = session.Journey != null ? session.Journey.HeroName : null;
                    if (session.PlayerSquad != null && session.PlayerSquad.Count > 0)
                    {
                        realPartyIds = new List<string>();
                        foreach (var u in session.PlayerSquad)
                        {
                            if (u != null && !string.IsNullOrEmpty(u.UnitId))
                                realPartyIds.Add(u.UnitId);
                        }
                    }
                    if (session.Galaxy != null && !string.IsNullOrEmpty(planetId))
                    {
                        if (StarGalaxySystem.IsExtraCosmosConquestPlanetId(planetId))
                            session.Galaxy.EnsureExtraConquestPlanetRegistered(planetId);
                        planetNode = session.Galaxy.GetPlanetOrSecret(planetId);
                    }
                    if (session.PlanetConquest != null)
                    {
                        var bonuses = session.PlanetConquest.GetGalacticConquestBonuses();
                        if (bonuses != null)
                            initialBonusSupply = Mathf.Max(0, bonuses.InitialRtsSupplyBonus);
                        if (isPlanetaryConquest && !string.IsNullOrEmpty(planetId))
                            _isSiegeDefense = session.PlanetConquest.IsPlanetUnderSiege(planetId);
                    }
                    if (isPlanetaryConquest && !string.IsNullOrEmpty(planetId) && !_isSiegeDefense)
                    {
                        var startRes = session.StartPlanetaryConquestBattle(planetId, devOverride: DevModeController.IsDevModeEnabled);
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
                var failedToast = _onShowToast;
                var failedBoot = _boot;
                _active = false;
                _isPlanetaryConquest = false;
                _isSiegeDefense = false;
                _callerSceneName = null;
                _allowAutoFoundBase = true;
                _launchedFromSpaceFlight = false;
                _prevSaveLocationLabel = null;
                _activeBattleId = null;
                _previousActive = default;
                PendingStartWithoutPlayerMain = false;
                _conquestPlanetId = null;
                _onConquestComplete = null;
                _boot = null;
                ClearSessionContext();
                if (!string.IsNullOrEmpty(gateMessage))
                {
                    try
                    {
                        if (failedToast != null) failedToast(gateMessage, CombatFeedbackStyle.CriticalDamage, 3.2f);
                        else failedBoot?.ExclusiveUI?.Feedback?.ShowToast(gateMessage, CombatFeedbackStyle.CriticalDamage, 3.2f);
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogWarning("[SquadBattle] Falha ao exibir toast de bloqueio: " + ex.Message);
                    }
                    Debug.LogWarning("[SquadBattle] Conquista bloqueada: " + gateMessage);
                }
                return false;
            }

            if (isPlanetaryConquest && !string.IsNullOrEmpty(planetId))
            {
                if (_isSiegeDefense)
                    TryStartSiegeBattleWithBackend(session, planetId, launchGen);
                else
                    TryStartBattleWithBackend(session, planetId, launchGen);
            }

            PendingStartWithoutPlayerMain = isPlanetaryConquest
                && !_isSiegeDefense
                && TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(planetId)
                && (session?.PlanetConquest?.TerraNovaRtsTutorialCompleted != true);

            _previousActive = SceneManager.GetActiveScene();
            _callerSceneName = _previousActive.IsValid() ? _previousActive.name : null;
            _allowAutoFoundBase = requestedAutoFoundBase && !IsIsolatedCallerScene(_callerSceneName);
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
                        return true;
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
            return _active;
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
            if (!_active)
            {
                if (!_suppressFallbackLoadOnExit)
                    TryExitDirectConquestSceneIfStandalone();
                return;
            }
            _active = false;
            _launchGeneration++;
            if (_pendingLoadOp != null)
            {
                SquadBattleSceneBootstrap.ConsumePendingConfig();
                _pendingLoadOp = null;
            }
            bool wasConquest = _isPlanetaryConquest;
            bool wasSiegeDefense = _isSiegeDefense;
            bool allowAutoFoundBase = _allowAutoFoundBase;
            bool launchedFromSpaceFlight = _launchedFromSpaceFlight;
            string prevSaveLocationLabel = _prevSaveLocationLabel;
            string activeBattleId = _activeBattleId;
            string callerSceneName = _callerSceneName;
            string conquestPlanet = _conquestPlanetId;
            var onDone = _onConquestComplete;
            Scene previousActive = _previousActive;
            _isPlanetaryConquest = false;
            _isSiegeDefense = false;
            _allowAutoFoundBase = true;
            _launchedFromSpaceFlight = false;
            _prevSaveLocationLabel = null;
            _activeBattleId = null;
            _callerSceneName = null;
            _previousActive = default;
            PendingStartWithoutPlayerMain = false;
            _conquestPlanetId = null;
            _onConquestComplete = null;

            var sceneToUnload = _scene;
            _scene = default;

            bool hasValidPrevious = previousActive.IsValid()
                && previousActive.isLoaded
                && !string.IsNullOrWhiteSpace(previousActive.name)
                && previousActive != sceneToUnload;

            string prevSceneName = !string.IsNullOrWhiteSpace(callerSceneName)
                ? callerSceneName
                : (previousActive.IsValid() ? previousActive.name : null);
            bool isolatedCaller = !allowAutoFoundBase || IsIsolatedCallerScene(prevSceneName);
            bool effectiveAutoFoundBase = victory && autoFoundBase && !isolatedCaller;
            if (victory && autoFoundBase && isolatedCaller && wasConquest && !wasSiegeDefense)
            {
                Debug.Log($"[SquadBattle] Cena de origem isolada ({prevSceneName ?? "desconhecida"}): autoFoundBase forcado para false.");
            }

            if (sceneToUnload.IsValid() && sceneToUnload.isLoaded)
            {
                foreach (var rootGo in sceneToUnload.GetRootGameObjects())
                {
                    if (rootGo != null) rootGo.SetActive(false);
                }
            }

            if (hasValidPrevious)
                SceneManager.SetActiveScene(previousActive);

            RestoreRenderSettings();
            ResumeLoadedScenes();
            Time.timeScale = _prevTimeScale <= 0f ? 1f : _prevTimeScale;
            UnityEngine.Cursor.lockState = _prevCursorLock;
            UnityEngine.Cursor.visible = _prevCursorVisible;
            UIInputBlocker.CloseModal(InputOwner);
            RestoreEventSystemAndInput();

            if (hasValidPrevious && sceneToUnload.IsValid() && sceneToUnload.isLoaded)
            {
                var unloadOp = SceneManager.UnloadSceneAsync(sceneToUnload);
                if (unloadOp != null)
                    unloadOp.completed += _ => RestoreEventSystemAndInput();
            }

            GameSession activeSession = ResolveActiveSession();
            var refreshCb = _onRefreshAfterConquest;
            var saveCb = _onSaveGame;
            var toastCb = _onShowToast;
            var bootRef = _boot;
            _boot = null;
            ClearSessionContext();

            bool stageReverted = false;
            bool shouldPersist = false;
            string persistLabel = null;
            if (activeSession != null)
            {
                if (wasConquest)
                {
                    if (wasSiegeDefense)
                    {
                        if (applyRewards && victory && activeSession.PlanetConquest != null && !string.IsNullOrEmpty(conquestPlanet))
                        {
                            if (activeSession.PlanetConquest.ResolveColonySiegeVictory(conquestPlanet, activeSession.Galaxy, out var siegeReward, out string siegeMsg) && siegeReward != null)
                            {
                                if (activeSession.Inventory != null)
                                    activeSession.Inventory.Gold += Mathf.Max(0, siegeReward.Sovereigns);
                                activeSession.CrystalDust += Mathf.Max(0, siegeReward.CrystalDust);
                                if (activeSession.ResourceMine != null)
                                {
                                    var mine = activeSession.ResourceMine;
                                    if (siegeReward.Metals > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Metals, siegeReward.Metals, activeSession.Inventory);
                                    if (siegeReward.Minerals > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Minerals, siegeReward.Minerals, activeSession.Inventory);
                                    if (siegeReward.Organic > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter, siegeReward.Organic, activeSession.Inventory);
                                }
                                try
                                {
                                    if (toastCb != null) toastCb(siegeMsg, CombatFeedbackStyle.AchievementToast, 4.0f);
                                    else bootRef?.ExclusiveUI?.Feedback?.ShowToast(siegeMsg, CombatFeedbackStyle.AchievementToast, 4.0f);
                                }
                                catch (System.Exception ex)
                                {
                                    Debug.LogWarning("[SquadBattle] Falha ao exibir toast de vitoria de cerco: " + ex.Message);
                                }
                            }
                        }
                        else if (applyRewards && !victory && activeSession.PlanetConquest != null && !string.IsNullOrEmpty(conquestPlanet))
                        {
                            if (activeSession.PlanetConquest.ResolveColonySiegeDefeat(conquestPlanet, out string siegeDefeatMsg))
                            {
                                stageReverted = true;
                                try
                                {
                                    if (!string.IsNullOrEmpty(siegeDefeatMsg))
                                    {
                                        if (toastCb != null) toastCb(siegeDefeatMsg, CombatFeedbackStyle.CriticalDamage, 3.8f);
                                        else bootRef?.ExclusiveUI?.Feedback?.ShowToast(siegeDefeatMsg, CombatFeedbackStyle.CriticalDamage, 3.8f);
                                    }
                                }
                                catch (System.Exception ex)
                                {
                                    Debug.LogWarning("[SquadBattle] Falha ao exibir toast de derrota de cerco: " + ex.Message);
                                }
                            }
                        }

                        if (applyRewards)
                            TrySyncSiegeWithBackend(activeSession, conquestPlanet, victory, activeBattleId);
                    }
                    else
                    {
                        string resolvedId = !string.IsNullOrWhiteSpace(conquestPlanet)
                            ? conquestPlanet.Trim()
                            : (activeSession.ActivePlanet != null ? activeSession.ActivePlanet.PlanetId : PlanetConquestManager.RecommendedFirstBasePlanetId);

                        if (applyRewards)
                        {
                            bool wasAlreadyConquered = false;
                            bool wasAlreadyWon = false;
                            if (activeSession.PlanetConquest != null && !string.IsNullOrEmpty(resolvedId))
                            {
                                var preRec = activeSession.PlanetConquest.GetRecord(resolvedId);
                                wasAlreadyConquered = preRec != null && preRec.IsConquered;
                                wasAlreadyWon = wasAlreadyConquered || (preRec != null && (preRec.GroundBattleWon || preRec.GroundBattlesWonCount > 0));
                            }

                            var completeRes = activeSession.CompletePlanetaryConquestBattle(
                                resolvedId,
                                victory: victory,
                                bonusMetals: metals,
                                bonusMinerals: minerals,
                                bonusOrganic: organic,
                                autoFoundBase: effectiveAutoFoundBase);

                            // Paridade de recompensas: credita delta positivo de SOB/Pó/Metais/Minerais/Orgânicos do SquadMatchReport além do que CompletePlanetaryConquestBattle já concedeu (somente na primeira vitória).
                            if (victory && completeRes.Ok && !wasAlreadyWon && report != null)
                            {
                                var targetPlanet = activeSession.Galaxy != null ? activeSession.Galaxy.GetPlanetOrSecret(resolvedId) : null;
                                int danger = targetPlanet != null ? targetPlanet.DangerLevel : 1;
                                var rarity = targetPlanet != null ? targetPlanet.Rarity : PlanetDiscover.Core.Base.PlanetRarity.Common;
                                var canonical = PlanetConquestManager.ComputeBattleRewards(rarity, danger, won: true);
                                int deltaSov = report.RewardSovereigns - canonical.Sovereigns;
                                int deltaDust = report.RewardCrystalDust - canonical.CrystalDust;
                                int deltaMet = report.RewardMetals - Mathf.Max(canonical.Metals, metals);
                                int deltaMin = report.RewardMinerals - Mathf.Max(canonical.Minerals, minerals);
                                int deltaOrg = report.RewardOrganic - Mathf.Max(canonical.Organic, organic);
                                if (deltaSov > 0 && activeSession.Inventory != null)
                                    activeSession.Inventory.Gold += deltaSov;
                                if (deltaDust > 0)
                                    activeSession.CrystalDust += deltaDust;
                                if (activeSession.ResourceMine != null)
                                {
                                    var mine = activeSession.ResourceMine;
                                    if (deltaMet > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Metals, deltaMet, activeSession.Inventory);
                                    if (deltaMin > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Minerals, deltaMin, activeSession.Inventory);
                                    if (deltaOrg > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter, deltaOrg, activeSession.Inventory);
                                }
                            }

                            // B3: Em derrota, aplica paridade de duração mínima (15s) e cooldown (30s) do servidor antes de depositar espólios de participação.
                            if (!victory)
                            {
                                float durationSec = report != null ? Mathf.Max(0f, report.DurationSeconds) : 0f;
                                long nowMs = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                                bool canAwardDefeatSpoils = durationSec >= MinDefeatRewardSeconds
                                    && (nowMs - _lastDefeatRewardAtMs) >= DefeatRewardCooldownMs;
                                if (canAwardDefeatSpoils)
                                {
                                    bool awardedAny = false;
                                    if (activeSession.ResourceMine != null)
                                    {
                                        var mine = activeSession.ResourceMine;
                                        int mAmt = Mathf.Max(0, metals);
                                        int minAmt = Mathf.Max(0, minerals);
                                        int orgAmt = Mathf.Max(0, organic);
                                        if (mAmt > 0) { mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Metals, mAmt, activeSession.Inventory); awardedAny = true; }
                                        if (minAmt > 0) { mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Minerals, minAmt, activeSession.Inventory); awardedAny = true; }
                                        if (orgAmt > 0) { mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter, orgAmt, activeSession.Inventory); awardedAny = true; }
                                    }
                                    if (report != null)
                                    {
                                        int defeatSov = Mathf.Max(0, report.RewardSovereigns);
                                        int defeatDust = Mathf.Max(0, report.RewardCrystalDust);
                                        if (defeatSov > 0 && activeSession.Inventory != null) { activeSession.Inventory.Gold += defeatSov; awardedAny = true; }
                                        if (defeatDust > 0) { activeSession.CrystalDust += defeatDust; awardedAny = true; }
                                    }
                                    if (awardedAny)
                                        _lastDefeatRewardAtMs = nowMs;
                                }
                            }

                            if (victory && completeRes.Ok && TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(resolvedId))
                                activeSession.MarkTerraNovaRtsTutorialCompleted();

                            // Encadeia FoundColony com fila de retry offline quando a fundação local concluiu com sucesso.
                            bool shouldSyncFoundColony = victory && completeRes.Ok && !wasAlreadyConquered && effectiveAutoFoundBase;
                            string pendingFoundPlanetId = resolvedId;
                            int pendingLandingX = 0;
                            int pendingLandingZ = 0;
                            if (shouldSyncFoundColony)
                            {
                                var foundedRec = activeSession.PlanetConquest != null && !string.IsNullOrEmpty(pendingFoundPlanetId)
                                    ? activeSession.PlanetConquest.GetRecord(pendingFoundPlanetId)
                                    : null;
                                if (foundedRec == null && activeSession.PlanetConquest != null && activeSession.ActivePlanet != null)
                                {
                                    foundedRec = activeSession.PlanetConquest.GetRecord(activeSession.ActivePlanet.PlanetId);
                                    if (string.IsNullOrEmpty(pendingFoundPlanetId))
                                        pendingFoundPlanetId = activeSession.ActivePlanet.PlanetId;
                                }
                                pendingLandingX = foundedRec != null ? foundedRec.LandingTileX : 0;
                                pendingLandingZ = foundedRec != null ? foundedRec.LandingTileZ : 0;
                            }

                            bool reportDispatched = TrySyncBattleReportWithBackend(activeSession, resolvedId, victory, report, activeBattleId, cb: reportRes =>
                            {
                                if (!shouldSyncFoundColony) return;
                                if (reportRes == null || !reportRes.Ok)
                                {
                                    if (reportRes == null || PlanetConquestApiClient.IsTransientHttpStatus(reportRes.Status))
                                        QueuePendingFoundColony(activeSession, pendingFoundPlanetId, pendingLandingX, pendingLandingZ);
                                    Debug.LogWarning($"[SquadBattle] FoundColony ({pendingFoundPlanetId}) enfileirado para retry porque ReportBattle falhou.");
                                    return;
                                }
                                TrySyncFoundColonyWithBackend(activeSession, pendingFoundPlanetId, pendingLandingX, pendingLandingZ);
                            });
                            if (!reportDispatched && shouldSyncFoundColony)
                            {
                                QueuePendingFoundColony(activeSession, pendingFoundPlanetId, pendingLandingX, pendingLandingZ);
                            }
                        }

                        // B2: Em Desistência ou Derrota, reverte GroundConquestBattle -> ReadyForMothershipLanding se a órbita já estava livre,
                        // garantindo que GroundBattleWon permaneça false (sem vitória real, [L] nunca ignora a Batalha de Conquista).
                        if (!victory && activeSession.PlanetConquest != null && !string.IsNullOrEmpty(resolvedId))
                        {
                            var rec = activeSession.PlanetConquest.GetRecord(resolvedId);
                            if (rec != null
                                && !rec.IsConquered
                                && rec.Stage == PlanetDiscover.Core.Cosmos.PlanetConquestStage.GroundConquestBattle
                                && rec.OrbitCleared)
                            {
                                rec.GroundBattleWon = false;
                                rec.Stage = PlanetDiscover.Core.Cosmos.PlanetConquestStage.ReadyForMothershipLanding;
                                stageReverted = true;
                            }
                        }

                        // Se partiu do Voo Espacial 3D e perdeu (ex.: Terra Nova), restaura modo espacial e label de save.
                        if (!victory && launchedFromSpaceFlight && !activeSession.IsInsideMotherShip && !activeSession.IsActivePlanetConquered)
                        {
                            activeSession.CurrentMode = GameModeState.SpaceFlight3D;
                            activeSession.CurrentSaveLocationLabel = !string.IsNullOrWhiteSpace(prevSaveLocationLabel)
                                ? prevSaveLocationLabel
                                : "Mapa Espacial 3D — Sistema Hélios-ANU";
                            stageReverted = true;
                        }
                    }

                    try
                    {
                        bool enterBaseAfterConquest = effectiveAutoFoundBase && !wasSiegeDefense;
                        if (refreshCb != null) refreshCb(enterBaseAfterConquest);
                        else bootRef?.RefreshAfterPlanetaryConquest(enterBaseAfterConquest);
                    }
                    catch (System.Exception ex) { Debug.LogWarning("[SquadBattle] RefreshAfterPlanetaryConquest falhou: " + ex.Message); }

                    if (applyRewards || stageReverted)
                    {
                        shouldPersist = true;
                        persistLabel = "conquista";
                    }
                }
                else if (applyRewards && activeSession.ResourceMine != null)
                {
                    var mine = activeSession.ResourceMine;
                    mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Metals, Mathf.Max(0, metals), activeSession.Inventory);
                    mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Minerals, Mathf.Max(0, minerals), activeSession.Inventory);
                    mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter, Mathf.Max(0, organic), activeSession.Inventory);
                    shouldPersist = true;
                    persistLabel = "recompensa";
                }
            }

            // Invoca onDone ANTES de PersistSessionSafe para persistir imediatamente flags gravadas pelo callback
            // (ex.: MarkArchonGeneralDefeated ou bandeiras de Planetas Secretos).
            if (onDone != null)
            {
                try
                {
                    onDone.Invoke(victory);
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("[SquadBattle] Callback onComplete falhou: " + ex.Message);
                }
            }

            if (shouldPersist && activeSession != null)
            {
                PersistSessionSafe(activeSession, bootRef, saveCb, persistLabel);
            }

            if (!hasValidPrevious && !_suppressFallbackLoadOnExit)
            {
                if (Application.isPlaying)
                {
                    if (activeSession != null)
                        KharDunSceneRuntimeController.SharedPhase1Session = activeSession;
                    Debug.Log("[SquadBattle] Cena anterior nula/invalida — carregando cena de retorno segura.");
                    if (!LoadFallbackSceneAfterDirectExit(activeSession) && sceneToUnload.IsValid() && sceneToUnload.isLoaded && SceneManager.sceneCount > 1)
                    {
                        var unloadOp = SceneManager.UnloadSceneAsync(sceneToUnload);
                        if (unloadOp != null)
                            unloadOp.completed += _ => RestoreEventSystemAndInput();
                    }
                }
                else
                {
                    Debug.LogWarning("[SquadBattle] Saida sem cena anterior valida fora de PlayMode — nenhum carregamento de cena executado.");
                }
            }
        }

        private static bool TryExitDirectConquestSceneIfStandalone()
        {
            if (!Application.isPlaying) return false;
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid()
                || !active.isLoaded
                || !string.Equals(active.name, SquadBattleSceneBootstrap.SceneName, System.StringComparison.OrdinalIgnoreCase))
                return false;
            if (SceneManager.sceneCount != 1)
                return false;
            if (_standaloneExitingScene == active && Time.realtimeSinceStartup - _standaloneExitStartTime < 5f)
                return true;

            _standaloneExitingScene = active;
            _standaloneExitStartTime = Time.realtimeSinceStartup;
            Time.timeScale = 1f;
            UIInputBlocker.CloseModal(InputOwner);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            GameSession session = ResolveActiveSession();
            if (session != null)
                KharDunSceneRuntimeController.SharedPhase1Session = session;
            Debug.Log("[SquadBattle] Saida direta de Scene_PlanetaryConquest sem cena anterior — carregando fallback seguro.");
            bool loaded = LoadFallbackSceneAfterDirectExit(session);
            if (!loaded)
            {
                _standaloneExitingScene = default;
                _standaloneExitStartTime = 0f;
            }
            return loaded;
        }

        private static bool LoadFallbackSceneAfterDirectExit(GameSession session)
        {
            string fallbackScene = SquadBattleSceneBootstrap.ResolveFallbackExitSceneName();
            if (string.IsNullOrEmpty(fallbackScene))
            {
                Debug.LogWarning("[SquadBattle] Nenhuma cena de retorno ('PlanetDiscover' ou 'Scene_MotherShip_Base') disponivel no BuildSettings.");
                return false;
            }

            string mapId = string.Equals(fallbackScene, SquadBattleSceneBootstrap.FallbackMotherShipSceneName, System.StringComparison.OrdinalIgnoreCase)
                ? "mothership_hub"
                : null;
            if (!MapTransitionLoadingController.TransitionToScene(fallbackScene, mapId, session))
                SceneManager.LoadScene(fallbackScene, LoadSceneMode.Single);
            return true;
        }

        private static void PersistSessionSafe(GameSession session, GameBootstrapController bootRef, System.Action saveCb, string label)
        {
            try
            {
                if (saveCb != null) saveCb();
                else if (bootRef != null) bootRef.SaveGame();
                else if (session != null) session.SaveActiveCampaignDirect();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[SquadBattle] Falha ao salvar {label}: " + ex.Message);
            }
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
                client = GetOrCreateQueueClient(baseUrl, accountId);
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] Falha ao resolver contexto VPS: " + ex.Message);
                return false;
            }
        }

        private static int ResolvePrimaryHeroLevel(GameSession session)
        {
            if (session == null || session.PlayerSquad == null || session.PlayerSquad.Count == 0) return 1;
            int lv = 1;
            foreach (var u in session.PlayerSquad)
            {
                if (u != null && u.Level > lv) lv = u.Level;
            }
            return lv;
        }

        private static bool ResolveOrbitCleared(GameSession session, string planetId)
        {
            if (session == null || session.PlanetConquest == null || string.IsNullOrEmpty(planetId)) return false;
            var rec = session.PlanetConquest.GetRecord(planetId);
            return rec != null && rec.OrbitCleared;
        }

        private static string FormatVpsErr(int status, string bodyError, string bodyCode = null)
        {
            if (!string.IsNullOrEmpty(bodyError)) return $"HTTP {status}: {bodyError}";
            if (!string.IsNullOrEmpty(bodyCode)) return $"HTTP {status}: {bodyCode}";
            return status == 0 ? "sem resposta de rede" : $"HTTP {status}";
        }

        private const string PendingBattleNoncePrefsPrefix = "PD_ConquestPendingBattle_";
        private const string PendingSiegeBattleNoncePrefsPrefix = "PD_ConquestPendingSiegeBattle_";

        private static string BuildPendingBattlePrefsKey(string planetId)
            => PendingBattleNoncePrefsPrefix + (planetId ?? string.Empty).Trim().ToLowerInvariant();

        private static string BuildPendingSiegeBattlePrefsKey(string planetId)
            => PendingSiegeBattleNoncePrefsPrefix + (planetId ?? string.Empty).Trim().ToLowerInvariant();

        private static string ResolveFallbackAccountId(GameSession session)
        {
            if (VpsAccountBackend.ActiveBackend != null && !string.IsNullOrWhiteSpace(VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId))
                return VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId.Trim();
            if (session != null && !string.IsNullOrWhiteSpace(session.ActiveAccountId))
                return session.ActiveAccountId.Trim();
            return string.Empty;
        }

        private static string _lastQueueAccountId;
        private static PlanetConquestApiClient _offlineQueueClient;

        private static PlanetConquestApiClient GetOrCreateQueueClient(string baseUrl, string accountId)
        {
            string cleanAccount = (accountId ?? string.Empty).Trim();
            string cleanBaseUrl = (baseUrl ?? string.Empty).Trim().TrimEnd('/');
            if (!string.IsNullOrEmpty(_lastQueueAccountId)
                && !string.IsNullOrEmpty(cleanAccount)
                && !string.Equals(_lastQueueAccountId, cleanAccount, System.StringComparison.OrdinalIgnoreCase))
            {
                // Limpa apenas a fila em memória para não vazar entre contas; a fila persistida fica particionada por accountId
                // (alinhado com GameSession.ResetConquestPendingQueueForAccountSwitch).
                _offlineQueueClient?.ClearPendingOps();
                _offlineQueueClient = null;
            }
            if (!string.IsNullOrEmpty(cleanAccount))
                _lastQueueAccountId = cleanAccount;
            if (_offlineQueueClient == null
                || !string.Equals(_offlineQueueClient.BaseUrl, cleanBaseUrl, System.StringComparison.OrdinalIgnoreCase))
            {
                _offlineQueueClient = new PlanetConquestApiClient(baseUrl);
            }
            return _offlineQueueClient;
        }

        private static PlanetConquestApiClient CreateOfflineQueueClient(GameSession session, out string accountId)
        {
            accountId = ResolveFallbackAccountId(session);
            if (string.IsNullOrWhiteSpace(accountId)) return null;
            string baseUrl = VpsAccountBackend.ActiveBackend != null && !string.IsNullOrWhiteSpace(VpsAccountBackend.ActiveBackend.ActiveApiBaseUrl)
                ? VpsAccountBackend.ActiveBackend.ActiveApiBaseUrl
                : BackendEndpointConfig.ResolveApiBaseUrl();
            var client = GetOrCreateQueueClient(baseUrl, accountId);
            return client;
        }

        private static void EnqueuePendingOpSafe(GameSession session, ConquestPendingOpDto op)
        {
            if (!Application.isPlaying || op == null) return;
            try
            {
                var client = CreateOfflineQueueClient(session, out string accountId);
                if (client == null || string.IsNullOrWhiteSpace(accountId)) return;
                client.LoadAndMergePendingOpsFromPlayerPrefs(accountId);
                if (client.EnqueuePendingOp(op))
                    client.SavePendingOpsToPlayerPrefs(accountId);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] Falha ao enfileirar operacao offline de conquista: " + ex.Message);
            }
        }

        private static void QueuePendingFoundColony(GameSession session, string planetId, int tileX, int tileZ)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return;
            string accountId = ResolveFallbackAccountId(session);
            if (string.IsNullOrWhiteSpace(accountId)) return;
            var body = new ConquestFoundColonyBody
            {
                accountId = accountId,
                planetId = planetId.Trim(),
                tileX = tileX,
                tileZ = tileZ
            };
            EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateFoundColonyPendingOp(body));
        }

        private static void ApplyServerStateIfPresent(GameSession session, ConquestStateDto stateDto)
        {
            if (session?.PlanetConquest == null || stateDto == null) return;
            try
            {
                var snapshot = ConvertServerStateToSnapshot(stateDto);
                session.PlanetConquest.ApplyServerState(snapshot, session.Galaxy);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] Falha ao aplicar estado remoto de conquista: " + ex.Message);
            }
        }

        private static ConquestServerStateSnapshot ConvertServerStateToSnapshot(ConquestStateDto dto)
        {
            var snap = new ConquestServerStateSnapshot
            {
                FirstBasePlanetId = dto.firstBasePlanetId ?? string.Empty,
                TotalConquered = dto.totalConquered
            };
            if (dto.records != null)
            {
                for (int i = 0; i < dto.records.Count; i++)
                {
                    var r = dto.records[i];
                    if (r == null || string.IsNullOrWhiteSpace(r.planetId)) continue;
                    snap.Records.Add(new ConquestServerRecordSnapshot
                    {
                        PlanetId = r.planetId,
                        Stage = r.stage,
                        OrbitCleared = r.orbitCleared,
                        GroundBattleWon = r.groundBattleWon,
                        GroundBattlesWonCount = r.groundBattlesWonCount,
                        MothershipLanded = r.mothershipLanded,
                        LandingTileX = r.landingTileX,
                        LandingTileZ = r.landingTileZ,
                        ConqueredOrder = r.conqueredOrder,
                        ConqueredTimestampIso = r.conqueredTimestampIso ?? string.Empty,
                        ColonyLevel = r.colonyLevel,
                        PendingSovereigns = r.pendingSovereigns,
                        PendingMetals = r.pendingMetals,
                        PendingMinerals = r.pendingMinerals,
                        PendingOrganic = r.pendingOrganic,
                        AccumulatedSovereigns = r.accumulatedSovereigns,
                        AccumulatedMetals = r.accumulatedMetals,
                        AccumulatedMinerals = r.accumulatedMinerals,
                        AccumulatedOrganic = r.accumulatedOrganic,
                        SiegeActive = r.siegeActive,
                        SiegeStrength = r.siegeStrength,
                        SiegeStartedAtIso = r.siegeStartedAtIso ?? string.Empty,
                        SiegeExpiresAtIso = r.siegeExpiresAtIso ?? string.Empty,
                        SiegeLastResolvedAtIso = r.siege_last_resolved_at_iso ?? string.Empty,
                        TotalBattlesFought = r.totalBattlesFought,
                        TotalCreepsKilled = r.totalCreepsKilled,
                        TotalGeneralsDefeated = r.totalGeneralsDefeated
                    });
                }
            }
            if (dto.activeSieges != null)
            {
                for (int i = 0; i < dto.activeSieges.Count; i++)
                {
                    var s = dto.activeSieges[i];
                    if (s == null || string.IsNullOrWhiteSpace(s.planetId)) continue;
                    snap.ActiveSieges.Add(new ConquestServerSiegeSnapshot
                    {
                        PlanetId = s.planetId,
                        PlanetName = s.planetName ?? string.Empty,
                        SiegeId = s.siegeId ?? string.Empty,
                        Active = s.active,
                        ColonyLevel = s.colonyLevel,
                        SiegeStrength = s.siegeStrength,
                        StartedAtIso = !string.IsNullOrWhiteSpace(s.startedAtIso) ? s.startedAtIso : (s.startedAt ?? string.Empty),
                        ExpiresAtIso = !string.IsNullOrWhiteSpace(s.expiresAtIso) ? s.expiresAtIso : (s.expiresAt ?? string.Empty),
                        SiegeLastResolvedAtIso = string.Empty
                    });
                }
            }
            return snap;
        }

        private static void PersistPendingBattleNonce(string planetId, string nonce, bool isSiege = false)
        {
            if (!Application.isPlaying || string.IsNullOrWhiteSpace(planetId)) return;
            try
            {
                string key = isSiege ? BuildPendingSiegeBattlePrefsKey(planetId) : BuildPendingBattlePrefsKey(planetId);
                if (string.IsNullOrWhiteSpace(nonce))
                    PlayerPrefs.DeleteKey(key);
                else
                    PlayerPrefs.SetString(key, nonce.Trim());
                PlayerPrefs.Save();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] Falha ao persistir nonce de batalha: " + ex.Message);
            }
        }

        private static string ConsumeStoredServerBattleNonce(string planetId, bool isSiege = false)
        {
            if (!Application.isPlaying || string.IsNullOrWhiteSpace(planetId)) return null;
            try
            {
                string key = isSiege ? BuildPendingSiegeBattlePrefsKey(planetId) : BuildPendingBattlePrefsKey(planetId);
                string stored = PlayerPrefs.GetString(key, string.Empty);
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                if (string.IsNullOrWhiteSpace(stored) || stored.StartsWith("offline:", System.StringComparison.OrdinalIgnoreCase))
                    return null;
                return stored.Trim();
            }
            catch
            {
                return null;
            }
        }

        private static void TryStartBattleWithBackend(GameSession session, string planetId, int launchGen)
        {
            if (string.IsNullOrEmpty(planetId)) return;
            string offlineMarker = $"offline:{planetId.Trim()}:{System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId))
                {
                    PersistPendingBattleNonce(planetId, offlineMarker);
                    return;
                }
                bool orbitCleared = ResolveOrbitCleared(session, planetId);
                int heroLevel = ResolvePrimaryHeroLevel(session);
                var body = new ConquestStartBattleBody
                {
                    accountId = accountId.Trim(),
                    planetId = planetId.Trim(),
                    heroLevel = Mathf.Max(1, heroLevel),
                    orbitCleared = orbitCleared
                };
                client.StartBattle(token, body, blocking: false, cb: res =>
                {
                    if (launchGen != _launchGeneration) return;
                    if (res != null && res.Ok && !string.IsNullOrWhiteSpace(res.Body?.battleId))
                    {
                        string serverBattleId = res.Body.battleId.Trim();
                        PersistPendingBattleNonce(planetId, serverBattleId);
                        if (_active)
                            _activeBattleId = serverBattleId;
                    }
                    else
                    {
                        PersistPendingBattleNonce(planetId, offlineMarker);
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning($"[SquadBattle] StartBattle ({planetId}) falhou (nonce offline salvo): {err}");
                    }
                });
            }
            catch (System.Exception ex)
            {
                PersistPendingBattleNonce(planetId, offlineMarker);
                Debug.LogWarning("[SquadBattle] StartBattle offline-safe ignorado: " + ex.Message);
            }
        }

        private static void TryStartSiegeBattleWithBackend(GameSession session, string planetId, int launchGen)
        {
            if (string.IsNullOrEmpty(planetId)) return;
            string offlineMarker = $"offline:siege:{planetId.Trim()}:{System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId))
                {
                    PersistPendingBattleNonce(planetId, offlineMarker, isSiege: true);
                    return;
                }
                bool orbitCleared = ResolveOrbitCleared(session, planetId);
                int heroLevel = ResolvePrimaryHeroLevel(session);
                var body = new ConquestStartBattleBody
                {
                    accountId = accountId.Trim(),
                    planetId = planetId.Trim(),
                    heroLevel = Mathf.Max(1, heroLevel),
                    orbitCleared = orbitCleared
                };
                client.StartSiegeBattle(token, body, blocking: false, cb: res =>
                {
                    if (res != null && res.Ok && !string.IsNullOrWhiteSpace(res.Body?.battleId))
                    {
                        string serverBattleId = res.Body.battleId.Trim();
                        if (launchGen == _launchGeneration)
                        {
                            PersistPendingBattleNonce(planetId, serverBattleId, isSiege: true);
                            if (_active)
                                _activeBattleId = serverBattleId;
                        }
                    }
                    else
                    {
                        if (launchGen == _launchGeneration)
                            PersistPendingBattleNonce(planetId, offlineMarker, isSiege: true);
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning($"[SquadBattle] StartSiegeBattle ({planetId}) falhou (nonce offline salvo): {err}");
                    }
                });
            }
            catch (System.Exception ex)
            {
                PersistPendingBattleNonce(planetId, offlineMarker, isSiege: true);
                Debug.LogWarning("[SquadBattle] StartSiegeBattle offline-safe ignorado: " + ex.Message);
            }
        }

        public static bool TryFlushPendingConquestOps(GameSession session, System.Action<ConquestPendingFlushResult> cb = null)
        {
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId)) return false;
                client.LoadAndMergePendingOpsFromPlayerPrefs(accountId);
                if (client.PendingOpCount <= 0)
                {
                    cb?.Invoke(new ConquestPendingFlushResult());
                    return true;
                }
                client.FlushPendingOps(
                    token,
                    accountId,
                    maxItems: 16,
                    nowUtcMs: null,
                    blocking: false,
                    onDone: result => cb?.Invoke(result),
                    onStateSynced: stateRes =>
                    {
                        if (string.Equals(_lastQueueAccountId, accountId, System.StringComparison.OrdinalIgnoreCase))
                            ApplyServerStateIfPresent(session, stateRes?.state);
                    });
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] FlushPendingOps offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        private static bool TrySyncBattleReportWithBackend(
            GameSession session,
            string planetId,
            bool victory,
            SquadMatchReport report,
            string battleId = null,
            System.Action<VpsResult<ConquestReportBattleResponseDto>> cb = null)
        {
            if (string.IsNullOrEmpty(planetId)) return false;
            string resolvedBattleId = !string.IsNullOrWhiteSpace(battleId)
                ? battleId.Trim()
                : ConsumeStoredServerBattleNonce(planetId);
            if (!string.IsNullOrWhiteSpace(battleId))
                PersistPendingBattleNonce(planetId, null);

            bool orbitCleared = ResolveOrbitCleared(session, planetId);
            int heroLevel = ResolvePrimaryHeroLevel(session);
            string fallbackAccount = ResolveFallbackAccountId(session);
            var offlineBody = new ConquestReportBattleBody
            {
                accountId = fallbackAccount,
                planetId = planetId.Trim(),
                won = victory,
                durationSeconds = report != null ? Mathf.Max(0f, report.DurationSeconds) : 0f,
                troopsTrained = report != null ? Mathf.Max(0, report.TroopsTrained) : 0,
                creepsKilled = report != null ? Mathf.Max(0, report.CreepsKilled) : 0,
                relaysCaptured = report != null ? Mathf.Max(0, report.RelaysCaptured) : 0,
                generalsDefeated = report != null ? Mathf.Max(0, report.GeneralsDefeated) : 0,
                orbitCleared = orbitCleared,
                heroLevel = Mathf.Max(1, heroLevel),
                battleId = string.IsNullOrWhiteSpace(resolvedBattleId) ? null : resolvedBattleId
            };
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId))
                {
                    if (!string.IsNullOrWhiteSpace(offlineBody.accountId))
                        EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateReportBattlePendingOp(offlineBody));
                    return false;
                }
                offlineBody.accountId = accountId.Trim();
                client.ReportBattle(
                    token,
                    offlineBody,
                    blocking: false,
                    cb: res =>
                    {
                        if (res == null || !res.Ok)
                        {
                            string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                            Debug.LogWarning($"[SquadBattle] ReportBattle ({planetId}, orbitCleared={orbitCleared}, heroLv={heroLevel}) falhou: {err}");
                            if (res == null || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                                EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateReportBattlePendingOp(offlineBody));
                        }
                        else
                        {
                            ApplyServerStateIfPresent(session, res.Body?.state);
                        }
                        cb?.Invoke(res);
                    });
                return true;
            }
            catch (System.Exception ex)
            {
                if (!string.IsNullOrWhiteSpace(offlineBody.accountId))
                    EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateReportBattlePendingOp(offlineBody));
                Debug.LogWarning("[SquadBattle] ReportBattle offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        public static bool TrySyncClearOrbitWithBackend(GameSession session, string planetId, System.Action<VpsResult<ConquestClearOrbitResponseDto>> cb = null)
        {
            if (string.IsNullOrEmpty(planetId)) return false;
            int heroLevel = ResolvePrimaryHeroLevel(session);
            string fallbackAccount = ResolveFallbackAccountId(session);
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId))
                {
                    if (!string.IsNullOrWhiteSpace(fallbackAccount))
                        EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateClearOrbitPendingOp(fallbackAccount, planetId.Trim(), heroLevel));
                    return false;
                }
                client.ClearOrbit(token, accountId, planetId, heroLevel, blocking: false, cb: res =>
                {
                    if (res == null || !res.Ok)
                    {
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning($"[SquadBattle] ClearOrbit ({planetId}) falhou: {err}");
                        if (res == null || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                            EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateClearOrbitPendingOp(accountId, planetId.Trim(), heroLevel));
                    }
                    else
                    {
                        ApplyServerStateIfPresent(session, res.Body?.state);
                    }
                    cb?.Invoke(res);
                });
                return true;
            }
            catch (System.Exception ex)
            {
                if (!string.IsNullOrWhiteSpace(fallbackAccount))
                    EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateClearOrbitPendingOp(fallbackAccount, planetId.Trim(), heroLevel));
                Debug.LogWarning("[SquadBattle] ClearOrbit offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        private static void TrySyncSiegeWithBackend(GameSession session, string planetId, bool victory, string battleId = null)
        {
            if (string.IsNullOrEmpty(planetId)) return;
            string cleanBattleId = !string.IsNullOrWhiteSpace(battleId)
                ? battleId.Trim()
                : ConsumeStoredServerBattleNonce(planetId, isSiege: true);
            if (!string.IsNullOrWhiteSpace(battleId))
                PersistPendingBattleNonce(planetId, null, isSiege: true);
            string fallbackAccount = ResolveFallbackAccountId(session);
            var body = new ConquestResolveSiegeBody
            {
                accountId = fallbackAccount,
                planetId = planetId.Trim(),
                won = victory,
                battleId = cleanBattleId
            };
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId))
                {
                    if (!string.IsNullOrWhiteSpace(body.accountId))
                        EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateResolveSiegePendingOp(body));
                    return;
                }
                body.accountId = accountId.Trim();
                client.ResolveSiege(token, body.accountId, body.planetId, victory, cleanBattleId, blocking: false, cb: res =>
                {
                    if (res == null || !res.Ok)
                    {
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning($"[SquadBattle] ResolveSiege ({planetId}, won={victory}) falhou: {err}");
                        if (res == null || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                            EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateResolveSiegePendingOp(body));
                    }
                    else
                    {
                        ApplyServerStateIfPresent(session, res.Body?.state);
                    }
                });
            }
            catch (System.Exception ex)
            {
                if (!string.IsNullOrWhiteSpace(body.accountId))
                    EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateResolveSiegePendingOp(body));
                Debug.LogWarning("[SquadBattle] ResolveSiege offline-safe ignorado: " + ex.Message);
            }
        }

        public static bool TryRefreshConquestStateFromBackend(GameSession session, System.Action<VpsResult<ConquestStateResponseDto>> cb = null)
        {
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId)) return false;

                void FetchState()
                {
                    client.GetState(accountId, token, blocking: false, cb: res =>
                    {
                        if (res == null || !res.Ok)
                        {
                            string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                            Debug.LogWarning("[SquadBattle] GetState falhou: " + err);
                        }
                        else
                        {
                            ApplyServerStateIfPresent(session, res.Body?.state);
                        }
                        cb?.Invoke(res);
                    });
                }

                client.LoadAndMergePendingOpsFromPlayerPrefs(accountId);
                if (client.PendingOpCount > 0)
                {
                    client.FlushPendingOps(
                        token,
                        accountId,
                        maxItems: 16,
                        nowUtcMs: null,
                        blocking: false,
                        onDone: _ =>
                        {
                            if (string.Equals(_lastQueueAccountId, accountId, System.StringComparison.OrdinalIgnoreCase))
                                FetchState();
                        },
                        onStateSynced: stateRes =>
                        {
                            if (string.Equals(_lastQueueAccountId, accountId, System.StringComparison.OrdinalIgnoreCase))
                                ApplyServerStateIfPresent(session, stateRes?.state);
                        });
                }
                else
                {
                    FetchState();
                }
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] GetState offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        public static bool TrySyncFoundColonyWithBackend(GameSession session, string planetId, int tileX, int tileZ, System.Action<VpsResult<ConquestFoundColonyResponseDto>> cb = null)
        {
            if (string.IsNullOrEmpty(planetId)) return false;
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId))
                {
                    QueuePendingFoundColony(session, planetId, tileX, tileZ);
                    return false;
                }
                var body = new ConquestFoundColonyBody
                {
                    accountId = accountId.Trim(),
                    planetId = planetId.Trim(),
                    tileX = tileX,
                    tileZ = tileZ
                };
                client.FoundColony(token, body, blocking: false, cb: res =>
                {
                    if (res == null || !res.Ok)
                    {
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning($"[SquadBattle] FoundColony ({planetId}) falhou: {err}");
                        if (res == null || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                            EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateFoundColonyPendingOp(body));
                    }
                    else
                    {
                        ApplyServerStateIfPresent(session, res.Body?.state);
                    }
                    cb?.Invoke(res);
                });
                return true;
            }
            catch (System.Exception ex)
            {
                QueuePendingFoundColony(session, planetId, tileX, tileZ);
                Debug.LogWarning("[SquadBattle] FoundColony offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        public static bool TrySyncUpgradeColonyWithBackend(GameSession session, string planetId, ConquestWalletDto wallet, System.Action<VpsResult<ConquestUpgradeColonyResponseDto>> cb = null)
        {
            if (string.IsNullOrEmpty(planetId)) return false;
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId)) return false;
                client.UpgradeColony(token, accountId, planetId, wallet, blocking: false, cb: res =>
                {
                    if (res == null || !res.Ok)
                    {
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning($"[SquadBattle] UpgradeColony ({planetId}) falhou: {err}");
                    }
                    else
                    {
                        ApplyServerStateIfPresent(session, res.Body?.state);
                    }
                    cb?.Invoke(res);
                });
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] UpgradeColony offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        public static bool TrySyncCollectTributesWithBackend(GameSession session, string planetId = null, System.Action<VpsResult<ConquestCollectTributesResponseDto>> cb = null)
        {
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId)) return false;
                client.CollectTributes(token, accountId, planetId, blocking: false, cb: res =>
                {
                    if (res == null || !res.Ok)
                    {
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning("[SquadBattle] CollectTributes falhou: " + err);
                    }
                    else
                    {
                        ApplyServerStateIfPresent(session, res.Body?.state);
                    }
                    cb?.Invoke(res);
                });
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] CollectTributes offline-safe ignorado: " + ex.Message);
                return false;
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
            PlanetDiscover.Presentation.Audio.GameAudioManager.Instance?.SetRtsBgmSuspended(true);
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
            PlanetDiscover.Presentation.Audio.GameAudioManager.Instance?.SetRtsBgmSuspended(false);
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
