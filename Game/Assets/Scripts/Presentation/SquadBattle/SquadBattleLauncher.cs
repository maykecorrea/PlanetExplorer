using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.Story;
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
        private static int _inFlightDedicatedLoadCount;
        private static int _unloadingDedicatedSceneCount;
        private static readonly HashSet<int> _unloadingSceneHandles = new HashSet<int>();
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
        private static readonly Dictionary<string, long> _lastDefeatRewardAtMsByAccount = new Dictionary<string, long>(System.StringComparer.OrdinalIgnoreCase);
        private static string _callerSceneName;
        private static bool _suppressFallbackLoadOnExit;
        private static bool _suppressOnCompleteOnExit;
        private static Scene _standaloneExitingScene;
        private static float _standaloneExitStartTime;
        private static string _conquestPlanetId;
        private static System.Action<bool> _onConquestComplete;
        private static string _pendingPointerReleaseSceneName;
        private static bool _pointerReleaseHooked;

        public static bool IsActive => _active;
        public static bool IsSiegeDefense => _isSiegeDefense;
        public static bool CanAutoFoundBase => _allowAutoFoundBase;
        public static string ActiveBattleId => _activeBattleId;
        public static bool PendingStartWithoutPlayerMain { get; set; }
        public static GameSession ActiveSession => ResolveActiveSession();
        public static GameSession ActiveSessionRef => ResolveActiveSession();

        public static int ActiveSiegeStrength
        {
            get
            {
                if (!_isSiegeDefense) return 1;
                GameSession session = ResolveActiveSession();
                if (session?.PlanetConquest == null || string.IsNullOrWhiteSpace(_conquestPlanetId))
                    return 1;
                string pid = _conquestPlanetId.Trim();
                var activeSiege = session.PlanetConquest.GetActiveSiege(pid);
                if (activeSiege != null)
                    return Mathf.Clamp(activeSiege.SiegeStrength, 1, 5);
                var rec = session.PlanetConquest.GetRecord(pid);
                if (rec != null && rec.SiegeStrength > 0)
                    return Mathf.Clamp(rec.SiegeStrength, 1, 5);
                return 1;
            }
        }

        public static bool IsCurrentMatchFirstClear()
        {
            if (_isSiegeDefense || !_isPlanetaryConquest) return false;
            GameSession session = ResolveActiveSession();
            if (session == null) return false;
            string resolvedId = ResolveConquestPlanetId(session, _conquestPlanetId);
            if (session.Galaxy != null && !string.IsNullOrEmpty(resolvedId))
            {
                var node = session.Galaxy.GetPlanetOrSecret(resolvedId);
                if (node != null && !string.IsNullOrWhiteSpace(node.PlanetId))
                    resolvedId = node.PlanetId.Trim();
            }
            if (session.PlanetConquest == null || string.IsNullOrEmpty(resolvedId))
                return false;
            var preRec = session.PlanetConquest.GetRecord(resolvedId);
            bool alreadyConqueredOrWon = preRec != null
                && (preRec.IsConquered || preRec.GroundBattleWon || preRec.GroundBattlesWonCount > 0);
            return !alreadyConqueredOrWon;
        }

        public static bool IsCurrentMatchDefeatOnCooldown()
        {
            GameSession session = ResolveActiveSession();
            string accountId = ResolveFallbackAccountId(session);
            long lastDefeatRewardAtMs = GetLastDefeatRewardAtMs(accountId);
            if (lastDefeatRewardAtMs <= 0L) return false;
            long nowMs = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            return (nowMs - lastDefeatRewardAtMs) < DefeatRewardCooldownMs;
        }

        private static void CancelPendingTransitionPointerRelease()
        {
            _pendingPointerReleaseSceneName = null;
            if (_pointerReleaseHooked)
            {
                SceneManager.sceneLoaded -= HandleTransitionSceneLoaded;
                _pointerReleaseHooked = false;
            }
        }

        private static void ScheduleTransitionPointerRelease(string targetSceneName)
        {
            if (string.IsNullOrWhiteSpace(targetSceneName))
            {
                CancelPendingTransitionPointerRelease();
                return;
            }
            _pendingPointerReleaseSceneName = targetSceneName.Trim();
            if (!_pointerReleaseHooked)
            {
                SceneManager.sceneLoaded += HandleTransitionSceneLoaded;
                _pointerReleaseHooked = true;
            }
        }

        private static void HandleTransitionSceneLoaded(Scene loaded, LoadSceneMode mode)
        {
            if (_active)
            {
                CancelPendingTransitionPointerRelease();
                return;
            }
            string target = _pendingPointerReleaseSceneName;
            if (string.IsNullOrEmpty(target)
                || string.Equals(loaded.name, target, System.StringComparison.OrdinalIgnoreCase)
                || (mode == LoadSceneMode.Single && !IsDedicatedConquestScene(loaded)))
            {
                CancelPendingTransitionPointerRelease();
                GameCursorTheme.SetUiPointerRequired(InputOwner, false);
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;
                CelestialManaCursorOverlay.EnsureCursorCanvasEnabled();
            }
        }

        private static void ReleasePointerForAbortedLaunch()
        {
            UIInputBlocker.CloseModal(InputOwner);
            GameCursorTheme.SetUiPointerRequired(InputOwner, false);
            if (!UIInputBlocker.IsModalOpen && !UIInputBlocker.IsSoftMenuOpen && !GameCursorTheme.IsUiPointerRequired)
            {
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;
            }
            _prevCursorLock = CursorLockMode.None;
            _prevCursorVisible = true;
        }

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
            EmitToastLocal(message, style, duration, _onShowToast, _boot);
        }

        private static bool IsPortugueseUi()
        {
            string lang = ConquestLocalization.CurrentLangCode();
            return string.Equals(lang, "br", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(lang, "pt", System.StringComparison.OrdinalIgnoreCase);
        }

        private static void EmitToastLocal(
            string message,
            CombatFeedbackStyle style,
            float duration,
            System.Action<string, CombatFeedbackStyle, float> toastCb,
            GameBootstrapController bootRef)
        {
            if (string.IsNullOrEmpty(message)) return;
            try
            {
                if (toastCb != null) toastCb(message, style, duration);
                else bootRef?.ExclusiveUI?.Feedback?.ShowToast(message, style, duration);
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
                EmitToast(
                    ConquestLocalization.PickForLanguage(
                        "Ending active battle and saving progress before opening the Archon Fortress.",
                        "Encerrando batalha ativa e salvando progresso antes de abrir a Fortaleza Arconde.",
                        "A encerrar batalha ativa e a guardar progresso antes de abrir a Fortaleza Arconde.",
                        "正在结束当前战斗并保存进度，随后打开执政官要塞。",
                        "Fin de la bataille en cours et sauvegarde de la progression avant d'ouvrir la Forteresse Archonte.",
                        "Aktive Schlacht wird beendet und Fortschritt gespeichert, bevor die Archon-Festung geöffnet wird.",
                        "جارٍ إنهاء المعركة النشطة وحفظ التقدم قبل فتح قلعة الأركون."),
                    CombatFeedbackStyle.CriticalDamage, 3.0f);

                _suppressFallbackLoadOnExit = true;
                _suppressOnCompleteOnExit = true;
                try
                {
                    Exit(false, 0, 0, 0, false);
                }
                finally
                {
                    _suppressFallbackLoadOnExit = false;
                    _suppressOnCompleteOnExit = false;
                }
            }

            Time.timeScale = 1f;
            UIInputBlocker.CloseModal(InputOwner);
            GameCursorTheme.SetUiPointerRequired(InputOwner, true);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            CelestialManaCursorOverlay.EnsureCursorCanvasEnabled();
            ScheduleTransitionPointerRelease(sceneName);

            if (sessionToKeep != null)
            {
                sessionToKeep.CurrentSaveSceneName = sceneName;
                sessionToKeep.CurrentSaveLocationLabel = ConquestLocalization.T(
                    "conquest.archon_fortress",
                    "Fortaleza Imperial Arconde",
                    "Archon Imperial Fortress");
                KharDunSceneRuntimeController.SharedPhase1Session = sessionToKeep;
                PersistSessionSafe(sessionToKeep, bootRef, saveCb, "transicao_archon_base");
            }

            if (!MapTransitionLoadingController.TransitionToScene(sceneName, "archon_base", sessionToKeep))
                SceneManager.LoadScene(sceneName, LoadSceneMode.Single);

            return true;
        }

        /// <summary>
        /// Renova a geracao da batalha e solicita um novo <c>battleId</c> ao backend em caso de revanche,
        /// evitando reutilizacao do nonce da partida anterior.
        /// </summary>
        public static bool BeginRematchSession(string planetId = null, bool? isSiegeDefense = null)
        {
            if (!_active) return false;
            int launchGen = ++_launchGeneration;
            _activeBattleId = null;
            GameSession session = ResolveActiveSession();
            if (!_isPlanetaryConquest) return true;

            string targetPlanetId = !string.IsNullOrWhiteSpace(planetId)
                ? ResolveConquestPlanetId(session, planetId)
                : ResolveConquestPlanetId(session, _conquestPlanetId);
            if (session?.Galaxy != null && !string.IsNullOrEmpty(targetPlanetId))
            {
                if (StarGalaxySystem.IsExtraCosmosConquestPlanetId(targetPlanetId))
                    session.Galaxy.EnsureExtraConquestPlanetRegistered(targetPlanetId);
                var node = session.Galaxy.GetPlanetOrSecret(targetPlanetId);
                if (node != null && !string.IsNullOrWhiteSpace(node.PlanetId))
                    targetPlanetId = node.PlanetId.Trim();
            }

            bool siege = isSiegeDefense ?? _isSiegeDefense;
            _conquestPlanetId = targetPlanetId;
            _isSiegeDefense = siege;

            if (string.IsNullOrEmpty(targetPlanetId)) return false;
            string accountId = ResolveFallbackAccountId(session);
            PersistPendingBattleNonce(accountId, targetPlanetId, null, siege);
            if (siege)
                TryStartSiegeBattleWithBackend(session, targetPlanetId, launchGen);
            else
                TryStartBattleWithBackend(session, targetPlanetId, launchGen);
            return true;
        }

        private static string ResolveConquestPlanetId(GameSession session, string rawPlanetId)
        {
            if (!string.IsNullOrWhiteSpace(rawPlanetId))
                return rawPlanetId.Trim();
            if (session?.ActivePlanet != null && !string.IsNullOrWhiteSpace(session.ActivePlanet.PlanetId))
                return session.ActivePlanet.PlanetId.Trim();
            return session != null ? PlanetConquestManager.RecommendedFirstBasePlanetId : null;
        }

        private static bool IsDedicatedConquestScene(Scene scene)
        {
            return scene.IsValid()
                && string.Equals(scene.name, SquadBattleSceneBootstrap.SceneName, System.StringComparison.OrdinalIgnoreCase);
        }

        private static bool UnloadSceneTracked(Scene sceneToUnload, System.Action onCompleted)
        {
            if (!sceneToUnload.IsValid() || !sceneToUnload.isLoaded)
            {
                onCompleted?.Invoke();
                return false;
            }

            int handle = Unity67IdCompat.LegacyHandle(sceneToUnload.handle);
            if (!_unloadingSceneHandles.Add(handle))
            {
                onCompleted?.Invoke();
                return false;
            }

            bool isDedicated = IsDedicatedConquestScene(sceneToUnload);
            if (isDedicated)
                _unloadingDedicatedSceneCount++;

            void FinishUnload()
            {
                _unloadingSceneHandles.Remove(handle);
                if (isDedicated)
                    _unloadingDedicatedSceneCount = System.Math.Max(0, _unloadingDedicatedSceneCount - 1);
                onCompleted?.Invoke();
            }

            try
            {
                var unloadOp = SceneManager.UnloadSceneAsync(sceneToUnload);
                if (unloadOp != null)
                {
                    unloadOp.completed += _ => FinishUnload();
                    return true;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] Falha ao descarregar cena RTS: " + ex.Message);
            }

            FinishUnload();
            return false;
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
            _onConquestComplete = onComplete;
            _boot = Object.FindFirstObjectByType<GameBootstrapController>();
            GameSession session = ResolveActiveSession();
            if (_explicitSession == null && session != null)
                _explicitSession = session;
            string resolvedId = isPlanetaryConquest ? ResolveConquestPlanetId(session, planetId) : null;
            _conquestPlanetId = resolvedId;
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
                if (isPlanetaryConquest && !string.IsNullOrEmpty(resolvedId)
                    && SecretPlanetSceneCatalog.TryGetByPlanetId(resolvedId, out var secretSpec)
                    && !secretSpec.SupportsPlanetaryConquestRts)
                {
                    abortedByGate = true;
                    gateMessage = ConquestLocalization.Format(
                        "conquest.not_supported_secret",
                        "{0} não suporta Conquista Planetária RTS.",
                        "{0} does not support Planetary Conquest RTS.",
                        !string.IsNullOrWhiteSpace(planetName) ? planetName : resolvedId);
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
                    if (session.Galaxy != null && !string.IsNullOrEmpty(resolvedId))
                    {
                        if (StarGalaxySystem.IsExtraCosmosConquestPlanetId(resolvedId))
                            session.Galaxy.EnsureExtraConquestPlanetRegistered(resolvedId);
                        planetNode = session.Galaxy.GetPlanetOrSecret(resolvedId);
                        if (planetNode != null && !string.IsNullOrWhiteSpace(planetNode.PlanetId))
                        {
                            resolvedId = planetNode.PlanetId.Trim();
                            _conquestPlanetId = resolvedId;
                        }
                    }
                    if (session.PlanetConquest != null)
                    {
                        var bonuses = session.PlanetConquest.GetGalacticConquestBonuses();
                        if (bonuses != null)
                            initialBonusSupply = Mathf.Max(0, bonuses.InitialRtsSupplyBonus);
                        if (isPlanetaryConquest && !string.IsNullOrEmpty(resolvedId))
                            _isSiegeDefense = session.PlanetConquest.IsPlanetUnderSiege(resolvedId);
                    }
                    if (isPlanetaryConquest && !string.IsNullOrEmpty(resolvedId) && !_isSiegeDefense)
                    {
                        var startRes = session.StartPlanetaryConquestBattle(resolvedId, devOverride: DevModeController.IsDevModeEnabled);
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

            if (isPlanetaryConquest && !string.IsNullOrEmpty(resolvedId))
            {
                if (_isSiegeDefense)
                    TryStartSiegeBattleWithBackend(session, resolvedId, launchGen);
                else
                    TryStartBattleWithBackend(session, resolvedId, launchGen);
            }

            bool alreadySeenRtsTutorial = (session?.PlanetConquest?.TerraNovaRtsTutorialCompleted == true)
                || UserTutorialPersistence.HasSeen(UserTutorialId.TerraNovaRts, session?.ActiveAccountId);
            PendingStartWithoutPlayerMain = isPlanetaryConquest
                && !_isSiegeDefense
                && TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(resolvedId)
                && !alreadySeenRtsTutorial;
            if (PendingStartWithoutPlayerMain)
                UserTutorialPersistence.MarkSeen(UserTutorialId.TerraNovaRts, session?.ActiveAccountId);

            CancelPendingTransitionPointerRelease();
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
            GameCursorTheme.SetUiPointerRequired(InputOwner, true);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            CelestialManaCursorOverlay.EnsureCursorCanvasEnabled();

            try
            {
                bool dedicatedSceneBusy = _inFlightDedicatedLoadCount > 0 || _unloadingDedicatedSceneCount > 0;
                bool useDedicatedScene = Application.isPlaying
                    && !dedicatedSceneBusy
                    && Application.CanStreamedLevelBeLoaded(SquadBattleSceneBootstrap.SceneName);

                if (dedicatedSceneBusy)
                    Debug.Log("[SquadBattle] Cena dedicada Scene_PlanetaryConquest em carga/descarga assincrona — usando fallback CreateScene isolado.");

                if (useDedicatedScene)
                {
                    if (isPlanetaryConquest)
                        SquadBattleSceneBootstrap.SetPendingPlanetaryConquest(
                            planetNode, resolvedId, planetName, planetTier, realPartyIds, heroName, difficulty, initialBonusSupply, _isSiegeDefense);
                    else
                        SquadBattleSceneBootstrap.SetPendingSkirmish(realPartyIds, heroName, difficulty);

                    var loadOp = SceneManager.LoadSceneAsync(SquadBattleSceneBootstrap.SceneName, LoadSceneMode.Additive);
                    if (loadOp != null)
                    {
                        _pendingLoadOp = loadOp;
                        _inFlightDedicatedLoadCount++;
                        bool capturedSiege = _isSiegeDefense;
                        Scene prevAtLaunch = _previousActive;
                        loadOp.completed += _ => HandleAdditiveSceneLoadCompleted(
                            launchGen, prevAtLaunch, isPlanetaryConquest, planetNode, resolvedId, planetName,
                            planetTier, realPartyIds, heroName, difficulty, initialBonusSupply, capturedSiege);
                        return true;
                    }

                    SquadBattleSceneBootstrap.ConsumePendingConfig();
                }

                CreateRuntimeSceneAndInit(
                    launchGen, isPlanetaryConquest, planetNode, resolvedId, planetName, planetTier,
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
            _inFlightDedicatedLoadCount = System.Math.Max(0, _inFlightDedicatedLoadCount - 1);
            if (launchGen == _launchGeneration)
                _pendingLoadOp = null;

            Scene loaded = FindLoadedDedicatedConquestScene(prevAtLaunch, _scene);

            // Exit() ou um novo Launch() ocorreu enquanto a cena carregava: evita vazar cena ou estado.
            if (launchGen != _launchGeneration || !_active)
            {
                if (loaded.IsValid() && loaded.isLoaded && loaded != prevAtLaunch && loaded != _scene)
                    UnloadSceneTracked(loaded, onCompleted: null);
                return;
            }

            if (!loaded.IsValid() || !loaded.isLoaded)
            {
                SquadBattleSceneBootstrap.ConsumePendingConfig();
                Debug.LogWarning("[SquadBattle] Cena dedicada Scene_PlanetaryConquest não carregou — usando fallback CreateScene.");
                try
                {
                    CreateRuntimeSceneAndInit(
                        launchGen, isPlanetaryConquest, planetNode, planetId, planetName, planetTier,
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
                CelestialManaCursorOverlay.EnsureCursorCanvasEnabled();
            }
            catch (System.Exception ex)
            {
                SquadBattleSceneBootstrap.ConsumePendingConfig();
                Debug.LogError("[SquadBattle] Erro ao inicializar Scene_PlanetaryConquest — restaurando estado anterior: " + ex);
                Exit(false, 0, 0, 0);
            }
        }

        private static Scene FindLoadedDedicatedConquestScene(Scene excludedScene, Scene excludedSecondScene = default)
        {
            for (int s = SceneManager.sceneCount - 1; s >= 0; s--)
            {
                Scene sc = SceneManager.GetSceneAt(s);
                if (sc.IsValid() && sc.isLoaded
                    && sc != excludedScene
                    && sc != excludedSecondScene
                    && !_unloadingSceneHandles.Contains(Unity67IdCompat.LegacyHandle(sc.handle))
                    && string.Equals(sc.name, SquadBattleSceneBootstrap.SceneName, System.StringComparison.OrdinalIgnoreCase))
                    return sc;
            }
            Scene fallback = SceneManager.GetSceneByName(SquadBattleSceneBootstrap.SceneName);
            return fallback.IsValid()
                && fallback.isLoaded
                && fallback != excludedScene
                && fallback != excludedSecondScene
                && !_unloadingSceneHandles.Contains(Unity67IdCompat.LegacyHandle(fallback.handle))
                ? fallback
                : default;
        }

        private static void CreateRuntimeSceneAndInit(
            int launchGen,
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
            _scene = SceneManager.CreateScene(RuntimeSceneName + "_" + Time.frameCount + "_" + launchGen);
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
            CelestialManaCursorOverlay.EnsureCursorCanvasEnabled();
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

            private void OnDisable()
            {
                if (_quitting || !_armed || !_active || _scene != _ownedScene) return;
                if (!_ownedScene.isLoaded)
                    ReleasePointerForAbortedLaunch();
            }

            private void OnDestroy()
            {
                if (!_armed || !_active || _scene != _ownedScene) return;
                if (_quitting)
                {
                    ReleasePointerForAbortedLaunch();
                    return;
                }
                Exit(false, 0, 0, 0);
            }
        }

        /// <summary>Volta para a campanha. Na Conquista Planetária, vitória entra automaticamente no Modo Base!</summary>
        public static void Exit(bool applyRewards, int metals, int minerals, int organic, bool victory = false)
            => Exit(applyRewards, metals, minerals, organic, victory, null, true, null);

        /// <summary>Volta para a campanha sincronizando relatório completo de batalha ou defesa de cerco de forma offline-safe.</summary>
        public static void Exit(bool applyRewards, int metals, int minerals, int organic, bool victory, SquadMatchReport report, bool autoFoundBase = true, SquadMatchLootBundle lootBundle = null)
        {
            bool suppressFallbackLoad = _suppressFallbackLoadOnExit;
            bool suppressOnComplete = _suppressOnCompleteOnExit;
            if (!_active)
            {
                if (!suppressFallbackLoad)
                    TryExitDirectConquestSceneIfStandalone();
                return;
            }
            bool isDraw = report != null && report.IsDraw;
            bool effectiveVictory = victory && !isDraw;
            bool isSurrender = report != null && report.IsSurrender && !effectiveVictory;
            bool suppressNoRewardOutcome = isDraw || isSurrender;
            victory = effectiveVictory;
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
            bool effectiveAutoFoundBase = victory && !isDraw && autoFoundBase && !isolatedCaller;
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
            UIInputBlocker.CloseModal(InputOwner);

            GameSession activeSession = ResolveActiveSession();
            var refreshCb = _onRefreshAfterConquest;
            var saveCb = _onSaveGame;
            var toastCb = _onShowToast;
            var bootRef = _boot;
            _boot = null;
            ClearSessionContext();

            CursorLockMode prevLock = _prevCursorLock;
            bool prevVisible = _prevCursorVisible;
            _prevCursorLock = CursorLockMode.None;
            _prevCursorVisible = true;

            bool hasExclusiveUiOpen = bootRef != null
                && bootRef.ExclusiveUI != null
                && bootRef.ExclusiveUI.ThemeManager != null
                && UIThemeAndPanelManager.RequiresClickCursor(bootRef.ExclusiveUI.ThemeManager.ActivePanel);
            bool anyUiOpen = UIInputBlocker.IsModalOpen
                || UIInputBlocker.IsSoftMenuOpen
                || hasExclusiveUiOpen;

            GameCursorTheme.SetUiPointerRequired(InputOwner, false);

            bool returningToActiveFlight = launchedFromSpaceFlight
                && !victory
                && !effectiveAutoFoundBase
                && !suppressFallbackLoad
                && hasValidPrevious
                && !IsIsolatedCallerScene(prevSceneName)
                && activeSession != null
                && activeSession.CurrentMode == GameModeState.SpaceFlight3D
                && !activeSession.IsInsideMotherShip
                && !activeSession.IsActivePlanetConquered
                && !anyUiOpen
                && !GameCursorTheme.IsUiPointerRequired;

            if (returningToActiveFlight && prevLock == CursorLockMode.Locked)
            {
                UnityEngine.Cursor.lockState = prevLock;
                UnityEngine.Cursor.visible = prevVisible;
            }
            else
            {
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;
                CelestialManaCursorOverlay.EnsureCursorCanvasEnabled();
            }

            RestoreEventSystemAndInput();

            bool stageReverted = false;
            bool shouldPersist = false;
            string persistLabel = null;
            if (activeSession != null)
            {
                if (wasConquest)
                {
                    if (wasSiegeDefense)
                    {
                        string resolvedSiegeId = !string.IsNullOrWhiteSpace(conquestPlanet) ? conquestPlanet.Trim() : null;
                        if (applyRewards && victory && !isDraw && activeSession.PlanetConquest != null && !string.IsNullOrEmpty(resolvedSiegeId))
                        {
                            if (activeSession.PlanetConquest.ResolveColonySiegeVictory(resolvedSiegeId, activeSession.Galaxy, out var siegeReward, out string siegeMsg) && siegeReward != null)
                            {
                                if (activeSession.Inventory != null)
                                    activeSession.Inventory.Gold = (int)System.Math.Min(int.MaxValue, (long)activeSession.Inventory.Gold + Mathf.Max(0, siegeReward.Sovereigns));
                                activeSession.CrystalDust = (int)System.Math.Min(int.MaxValue, (long)activeSession.CrystalDust + Mathf.Max(0, siegeReward.CrystalDust));
                                if (activeSession.ResourceMine != null)
                                {
                                    var mine = activeSession.ResourceMine;
                                    if (siegeReward.Metals > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Metals, siegeReward.Metals, activeSession.Inventory);
                                    if (siegeReward.Minerals > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Minerals, siegeReward.Minerals, activeSession.Inventory);
                                    if (siegeReward.Organic > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter, siegeReward.Organic, activeSession.Inventory);
                                }
                                if (lootBundle != null && !suppressNoRewardOutcome)
                                {
                                    if (ConquestBattleLootApplier.ApplyLootAndProgression(
                                        activeSession,
                                        lootBundle,
                                        isRepeatSkirmish: false,
                                        defeatSuppressed: false,
                                        out var siegeLootSummary,
                                        notifyStateChanged: false))
                                    {
                                        string siegeLootToast = ConquestBattleLootApplier.FormatLootSummaryToast(siegeLootSummary, IsPortugueseUi());
                                        if (!string.IsNullOrEmpty(siegeLootToast))
                                            siegeMsg = string.IsNullOrEmpty(siegeMsg) ? siegeLootToast : (siegeMsg + " | " + siegeLootToast);
                                    }
                                }
                                EmitToastLocal(siegeMsg, CombatFeedbackStyle.AchievementToast, 4.0f, toastCb, bootRef);
                            }
                        }
                        else if (applyRewards && !victory && !isDraw && activeSession.PlanetConquest != null && !string.IsNullOrEmpty(resolvedSiegeId))
                        {
                            if (activeSession.PlanetConquest.ResolveColonySiegeDefeat(resolvedSiegeId, out string siegeDefeatMsg))
                            {
                                stageReverted = true;
                                EmitToastLocal(siegeDefeatMsg, CombatFeedbackStyle.CriticalDamage, 3.8f, toastCb, bootRef);
                            }
                        }

                        if (applyRewards && !isDraw && !string.IsNullOrEmpty(resolvedSiegeId))
                            TrySyncSiegeWithBackend(activeSession, resolvedSiegeId, victory, activeBattleId);
                    }
                    else
                    {
                        string resolvedId = ResolveConquestPlanetId(activeSession, conquestPlanet);
                        if (activeSession.Galaxy != null && !string.IsNullOrEmpty(resolvedId))
                        {
                            var resolvedNode = activeSession.Galaxy.GetPlanetOrSecret(resolvedId);
                            if (resolvedNode != null && !string.IsNullOrWhiteSpace(resolvedNode.PlanetId))
                                resolvedId = resolvedNode.PlanetId.Trim();
                        }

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
                                victory: victory && !isDraw,
                                bonusMetals: suppressNoRewardOutcome ? 0 : metals,
                                bonusMinerals: suppressNoRewardOutcome ? 0 : minerals,
                                bonusOrganic: suppressNoRewardOutcome ? 0 : organic,
                                autoFoundBase: effectiveAutoFoundBase);

                            // Paridade de recompensas: credita delta positivo de SOB/Pó/Metais/Minerais/Orgânicos do SquadMatchReport além do que CompletePlanetaryConquestBattle já concedeu (somente na primeira vitória).
                            if (victory && !isDraw && completeRes.Ok && !wasAlreadyWon && report != null)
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
                                    activeSession.Inventory.Gold = (int)System.Math.Min(int.MaxValue, (long)activeSession.Inventory.Gold + deltaSov);
                                if (deltaDust > 0)
                                    activeSession.CrystalDust = (int)System.Math.Min(int.MaxValue, (long)activeSession.CrystalDust + deltaDust);
                                if (activeSession.ResourceMine != null)
                                {
                                    var mine = activeSession.ResourceMine;
                                    if (deltaMet > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Metals, deltaMet, activeSession.Inventory);
                                    if (deltaMin > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Minerals, deltaMin, activeSession.Inventory);
                                    if (deltaOrg > 0) mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter, deltaOrg, activeSession.Inventory);
                                }
                            }

                            if (victory && !isDraw && completeRes.Ok && lootBundle != null)
                            {
                                if (ConquestBattleLootApplier.ApplyLootAndProgression(
                                    activeSession,
                                    lootBundle,
                                    isRepeatSkirmish: wasAlreadyWon,
                                    defeatSuppressed: false,
                                    out var conquestLootSummary,
                                    notifyStateChanged: false))
                                {
                                    string lootToast = ConquestBattleLootApplier.FormatLootSummaryToast(conquestLootSummary, IsPortugueseUi());
                                    if (!string.IsNullOrEmpty(lootToast))
                                    {
                                        string combinedToast = string.IsNullOrEmpty(completeRes.Message)
                                            ? lootToast
                                            : (completeRes.Message + " | " + lootToast);
                                        EmitToastLocal(combinedToast, CombatFeedbackStyle.AchievementToast, 4.2f, toastCb, bootRef);
                                    }
                                }
                            }

                            // B3: Em derrota, aplica paridade de duração mínima (15s) e cooldown (30s) do servidor antes de depositar espólios de participação.
                            // Empate (isDraw) e desistência (isSurrender) nunca concedem moedas, XP/JP, loot ou stamp de cooldown.
                            if (!victory && !suppressNoRewardOutcome)
                            {
                                bool bundleSuppressed = lootBundle != null && !lootBundle.HasRewards;
                                float durationSec = report != null ? Mathf.Max(0f, report.DurationSeconds) : 0f;
                                long nowMs = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                                string defeatAccountId = ResolveFallbackAccountId(activeSession);
                                long lastDefeatRewardAtMs = GetLastDefeatRewardAtMs(defeatAccountId);
                                bool canAwardDefeatSpoils = !bundleSuppressed
                                    && durationSec >= MinDefeatRewardSeconds
                                    && (nowMs - lastDefeatRewardAtMs) >= DefeatRewardCooldownMs;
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
                                        if (defeatSov > 0 && activeSession.Inventory != null)
                                        {
                                            activeSession.Inventory.Gold = (int)System.Math.Min(int.MaxValue, (long)activeSession.Inventory.Gold + defeatSov);
                                            awardedAny = true;
                                        }
                                        if (defeatDust > 0)
                                        {
                                            activeSession.CrystalDust = (int)System.Math.Min(int.MaxValue, (long)activeSession.CrystalDust + defeatDust);
                                            awardedAny = true;
                                        }
                                    }
                                    if (lootBundle != null)
                                    {
                                        if (ConquestBattleLootApplier.ApplyLootAndProgression(
                                            activeSession,
                                            lootBundle,
                                            isRepeatSkirmish: wasAlreadyWon,
                                            defeatSuppressed: !victory && !canAwardDefeatSpoils,
                                            out var defeatLootSummary,
                                            notifyStateChanged: false))
                                        {
                                            awardedAny = true;
                                            string defeatLootToast = ConquestBattleLootApplier.FormatLootSummaryToast(defeatLootSummary, IsPortugueseUi());
                                            if (!string.IsNullOrEmpty(defeatLootToast))
                                                EmitToastLocal(defeatLootToast, CombatFeedbackStyle.AchievementToast, 3.8f, toastCb, bootRef);
                                        }
                                    }
                                    if (awardedAny)
                                        SetLastDefeatRewardAtMs(defeatAccountId, nowMs);
                                }
                            }

                            if (victory && !isDraw && completeRes.Ok && TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(resolvedId))
                                activeSession.MarkTerraNovaRtsTutorialCompleted();

                            // Encadeia FoundColony com fila de retry offline quando a fundação local concluiu com sucesso.
                            bool shouldSyncFoundColony = victory && !isDraw && completeRes.Ok && !wasAlreadyConquered && effectiveAutoFoundBase;
                            string pendingFoundPlanetId = resolvedId;
                            int pendingLandingX = 0;
                            int pendingLandingZ = 0;
                            if (shouldSyncFoundColony)
                            {
                                var foundedRec = activeSession.PlanetConquest != null && !string.IsNullOrEmpty(pendingFoundPlanetId)
                                    ? activeSession.PlanetConquest.GetRecord(pendingFoundPlanetId)
                                    : null;
                                if (foundedRec == null && activeSession.PlanetConquest != null && activeSession.ActivePlanet != null && !string.IsNullOrWhiteSpace(activeSession.ActivePlanet.PlanetId))
                                {
                                    string activePid = activeSession.ActivePlanet.PlanetId.Trim();
                                    foundedRec = activeSession.PlanetConquest.GetRecord(activePid);
                                    if (string.IsNullOrEmpty(pendingFoundPlanetId))
                                        pendingFoundPlanetId = activePid;
                                }
                                pendingLandingX = foundedRec != null ? foundedRec.LandingTileX : 0;
                                pendingLandingZ = foundedRec != null ? foundedRec.LandingTileZ : 0;
                            }

                            bool reportDispatched = TrySyncBattleReportWithBackend(activeSession, resolvedId, effectiveVictory, report, activeBattleId, cb: reportRes =>
                            {
                                if (!shouldSyncFoundColony) return;
                                if (reportRes == null || !reportRes.Ok)
                                {
                                    if (reportRes == null || reportRes.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(reportRes.Status))
                                        QueuePendingFoundColony(activeSession, pendingFoundPlanetId, pendingLandingX, pendingLandingZ);
                                    Debug.LogWarning($"[SquadBattle] FoundColony ({pendingFoundPlanetId}) enfileirado para retry porque ReportBattle falhou.");
                                    return;
                                }
                                TrySyncFoundColonyWithBackend(activeSession, pendingFoundPlanetId, pendingLandingX, pendingLandingZ);
                            }, lootBundle: lootBundle);
                            if (!reportDispatched && shouldSyncFoundColony)
                            {
                                QueuePendingFoundColony(activeSession, pendingFoundPlanetId, pendingLandingX, pendingLandingZ);
                            }
                        }

                        // B2: Em Desistência ou Derrota, reverte GroundConquestBattle -> ReadyForMothershipLanding se a órbita já estava livre,
                        // garantindo que GroundBattleWon permaneça false (sem vitória real, [L] nunca ignora a Batalha de Conquista).
                        if (!effectiveVictory && activeSession.PlanetConquest != null && !string.IsNullOrEmpty(resolvedId))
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
                        if (!effectiveVictory && launchedFromSpaceFlight && !activeSession.IsInsideMotherShip && !activeSession.IsActivePlanetConquered)
                        {
                            activeSession.CurrentMode = GameModeState.SpaceFlight3D;
                            activeSession.CurrentSaveLocationLabel = !string.IsNullOrWhiteSpace(prevSaveLocationLabel)
                                ? prevSaveLocationLabel
                                : "Mapa Espacial 3D — Sistema Hélios-ANU";
                            stageReverted = true;
                        }
                    }

                    if (applyRewards || stageReverted)
                    {
                        shouldPersist = true;
                        persistLabel = "conquista";
                    }
                }
                else if (applyRewards && !suppressNoRewardOutcome)
                {
                    int rewardMet = Mathf.Max(0, metals);
                    int rewardMin = Mathf.Max(0, minerals);
                    int rewardOrg = Mathf.Max(0, organic);
                    int rewardSov = report != null ? Mathf.Max(0, report.RewardSovereigns) : 0;
                    int rewardDust = report != null ? Mathf.Max(0, report.RewardCrystalDust) : 0;

                    bool canAwardSkirmish = true;
                    string defeatAccountId = null;
                    long nowMs = 0L;
                    if (!victory)
                    {
                        bool bundleSuppressed = lootBundle != null && !lootBundle.HasRewards;
                        float durationSec = report != null ? Mathf.Max(0f, report.DurationSeconds) : 0f;
                        nowMs = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                        defeatAccountId = ResolveFallbackAccountId(activeSession);
                        long lastDefeatRewardAtMs = GetLastDefeatRewardAtMs(defeatAccountId);
                        canAwardSkirmish = !bundleSuppressed
                            && durationSec >= MinDefeatRewardSeconds
                            && (nowMs - lastDefeatRewardAtMs) >= DefeatRewardCooldownMs;
                    }

                    if (canAwardSkirmish)
                    {
                        bool awardedAny = false;
                        if (activeSession.ResourceMine != null)
                        {
                            var mine = activeSession.ResourceMine;
                            if (rewardMet > 0) { mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Metals, rewardMet, activeSession.Inventory); awardedAny = true; }
                            if (rewardMin > 0) { mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Minerals, rewardMin, activeSession.Inventory); awardedAny = true; }
                            if (rewardOrg > 0) { mine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter, rewardOrg, activeSession.Inventory); awardedAny = true; }
                        }
                        if (rewardSov > 0 && activeSession.Inventory != null)
                        {
                            activeSession.Inventory.Gold = (int)System.Math.Min(int.MaxValue, (long)activeSession.Inventory.Gold + rewardSov);
                            awardedAny = true;
                        }
                        if (rewardDust > 0)
                        {
                            activeSession.CrystalDust = (int)System.Math.Min(int.MaxValue, (long)activeSession.CrystalDust + rewardDust);
                            awardedAny = true;
                        }
                        if (lootBundle != null)
                        {
                            if (ConquestBattleLootApplier.ApplyLootAndProgression(
                                activeSession,
                                lootBundle,
                                isRepeatSkirmish: false,
                                defeatSuppressed: !victory && !canAwardSkirmish,
                                out var skirmishLootSummary,
                                notifyStateChanged: false))
                            {
                                awardedAny = true;
                                string skirmishLootToast = ConquestBattleLootApplier.FormatLootSummaryToast(skirmishLootSummary, IsPortugueseUi());
                                if (!string.IsNullOrEmpty(skirmishLootToast))
                                    EmitToastLocal(skirmishLootToast, CombatFeedbackStyle.AchievementToast, 3.8f, toastCb, bootRef);
                            }
                        }
                        if (awardedAny)
                        {
                            if (!victory)
                                SetLastDefeatRewardAtMs(defeatAccountId, nowMs);
                            shouldPersist = true;
                            persistLabel = "recompensa";
                        }
                    }
                }
            }

            bool exitFinalized = false;
            void CompleteExitAfterUnload()
            {
                if (exitFinalized) return;
                exitFinalized = true;

                if (wasConquest && !suppressOnComplete)
                {
                    try
                    {
                        bool enterBaseAfterConquest = effectiveAutoFoundBase && !wasSiegeDefense;
                        if (refreshCb != null) refreshCb(enterBaseAfterConquest);
                        else if (bootRef != null) bootRef.RefreshAfterPlanetaryConquest(enterBaseAfterConquest);
                    }
                    catch (System.Exception ex) { Debug.LogWarning("[SquadBattle] RefreshAfterPlanetaryConquest falhou: " + ex.Message); }
                }

                // Invoca onDone ANTES de PersistSessionSafe para persistir imediatamente flags gravadas pelo callback
                // (ex.: MarkArchonGeneralDefeated ou bandeiras de Planetas Secretos).
                if (onDone != null && !suppressOnComplete)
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
            }

            if (hasValidPrevious)
            {
                if (Application.isPlaying && !suppressFallbackLoad && sceneToUnload.IsValid() && sceneToUnload.isLoaded)
                {
                    UnloadSceneTracked(sceneToUnload, () =>
                    {
                        RestoreEventSystemAndInput();
                        CompleteExitAfterUnload();
                    });
                }
                else
                {
                    CompleteExitAfterUnload();
                }
            }
            else if (!suppressFallbackLoad)
            {
                if (Application.isPlaying)
                {
                    if (activeSession != null)
                        KharDunSceneRuntimeController.SharedPhase1Session = activeSession;
                    Debug.Log("[SquadBattle] Cena anterior nula/invalida — carregando cena de retorno segura.");
                    bool canLoadFallback = !string.IsNullOrEmpty(SquadBattleSceneBootstrap.ResolveFallbackExitSceneName());
                    if (canLoadFallback)
                    {
                        CompleteExitAfterUnload();
                        if (!LoadFallbackSceneAfterDirectExit(activeSession) && sceneToUnload.IsValid() && sceneToUnload.isLoaded && SceneManager.sceneCount > 1)
                            UnloadSceneTracked(sceneToUnload, RestoreEventSystemAndInput);
                    }
                    else if (sceneToUnload.IsValid() && sceneToUnload.isLoaded && SceneManager.sceneCount > 1)
                    {
                        UnloadSceneTracked(sceneToUnload, () =>
                        {
                            RestoreEventSystemAndInput();
                            CompleteExitAfterUnload();
                        });
                    }
                    else
                    {
                        CompleteExitAfterUnload();
                    }
                }
                else
                {
                    Debug.LogWarning("[SquadBattle] Saida sem cena anterior valida fora de PlayMode — nenhum carregamento de cena executado.");
                    CompleteExitAfterUnload();
                }
            }
            else
            {
                CompleteExitAfterUnload();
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
            GameCursorTheme.SetUiPointerRequired(InputOwner, true);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            CelestialManaCursorOverlay.EnsureCursorCanvasEnabled();
            ScheduleTransitionPointerRelease(SquadBattleSceneBootstrap.ResolveFallbackExitSceneName());
            GameSession session = ResolveActiveSession();
            if (session != null)
                KharDunSceneRuntimeController.SharedPhase1Session = session;
            Debug.Log("[SquadBattle] Saida direta de Scene_PlanetaryConquest sem cena anterior — carregando fallback seguro.");
            bool loaded = LoadFallbackSceneAfterDirectExit(session);
            if (!loaded)
            {
                CancelPendingTransitionPointerRelease();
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
                client = GetOrCreateQueueClient(session, baseUrl, accountId);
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
            if (session == null || session.PlanetConquest == null || string.IsNullOrWhiteSpace(planetId)) return false;
            var rec = session.PlanetConquest.GetRecord(planetId.Trim());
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
        private const string LastDefeatRewardPrefsPrefix = "PD_ConquestLastDefeatRewardMs_";

        private static string ComputeFnv1a64Hex(string input)
        {
            const ulong FnvOffsetBasis = 14695981039346656037UL;
            const ulong FnvPrime = 1099511628211UL;
            ulong hash = FnvOffsetBasis;
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(input ?? string.Empty);
            for (int i = 0; i < bytes.Length; i++)
            {
                hash ^= bytes[i];
                hash *= FnvPrime;
            }
            return hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string NormalizeAccountPrefsKey(string accountId)
        {
            string normalized = (accountId ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(normalized))
                return "acc_default";
            return "acc_" + ComputeFnv1a64Hex(normalized);
        }

        private static string BuildLegacyPendingBattlePrefsKey(string planetId, bool isSiege = false)
            => (isSiege ? PendingSiegeBattleNoncePrefsPrefix : PendingBattleNoncePrefsPrefix)
                + (planetId ?? string.Empty).Trim().ToLowerInvariant();

        private static string BuildPendingBattlePrefsKey(string accountId, string planetId)
            => PendingBattleNoncePrefsPrefix + NormalizeAccountPrefsKey(accountId) + "_" + (planetId ?? string.Empty).Trim().ToLowerInvariant();

        private static string BuildPendingSiegeBattlePrefsKey(string accountId, string planetId)
            => PendingSiegeBattleNoncePrefsPrefix + NormalizeAccountPrefsKey(accountId) + "_" + (planetId ?? string.Empty).Trim().ToLowerInvariant();

        private static string BuildLastDefeatRewardPrefsKey(string accountId)
            => LastDefeatRewardPrefsPrefix + NormalizeAccountPrefsKey(accountId);

        private static long GetLastDefeatRewardAtMs(string accountId)
        {
            string accKey = NormalizeAccountPrefsKey(accountId);
            long memVal = 0L;
            _lastDefeatRewardAtMsByAccount.TryGetValue(accKey, out memVal);

            long prefVal = 0L;
            if (Application.isPlaying)
            {
                try
                {
                    string raw = PlayerPrefs.GetString(BuildLastDefeatRewardPrefsKey(accountId), string.Empty);
                    if (!string.IsNullOrWhiteSpace(raw))
                        long.TryParse(raw.Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out prefVal);
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("[SquadBattle] Falha ao ler cooldown de derrota: " + ex.Message);
                }
            }

            long best = System.Math.Max(memVal, prefVal);
            if (best > 0L)
                _lastDefeatRewardAtMsByAccount[accKey] = best;
            return best;
        }

        private static void SetLastDefeatRewardAtMs(string accountId, long timestampMs)
        {
            string accKey = NormalizeAccountPrefsKey(accountId);
            if (timestampMs < 0L) timestampMs = 0L;
            _lastDefeatRewardAtMsByAccount[accKey] = timestampMs;
            if (!Application.isPlaying) return;
            try
            {
                string key = BuildLastDefeatRewardPrefsKey(accountId);
                if (timestampMs <= 0L)
                    PlayerPrefs.DeleteKey(key);
                else
                    PlayerPrefs.SetString(key, timestampMs.ToString(System.Globalization.CultureInfo.InvariantCulture));
                PlayerPrefs.Save();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SquadBattle] Falha ao persistir cooldown de derrota: " + ex.Message);
            }
        }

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

        private static PlanetConquestApiClient GetOrCreateQueueClient(GameSession session, string baseUrl, string accountId)
        {
            string cleanAccount = (accountId ?? string.Empty).Trim();
            string cleanBaseUrl = (baseUrl ?? string.Empty).Trim().TrimEnd('/');
            if (!string.IsNullOrEmpty(_lastQueueAccountId)
                && !string.IsNullOrEmpty(cleanAccount)
                && !string.Equals(_lastQueueAccountId, cleanAccount, System.StringComparison.OrdinalIgnoreCase))
            {
                // Limpa apenas a fila de fallback em memória (quando session == null); a fila da sessão fica sob controle de GameSession.
                _offlineQueueClient?.ClearPendingOps();
                _offlineQueueClient = null;
            }
            if (!string.IsNullOrEmpty(cleanAccount))
                _lastQueueAccountId = cleanAccount;
            if (session != null)
                return session.GetOrCreateConquestApiClient(baseUrl);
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
            return GetOrCreateQueueClient(session, baseUrl, accountId);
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
                tileZ = tileZ,
                heroLevel = Mathf.Max(1, ResolvePrimaryHeroLevel(session))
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
            => dto == null ? new ConquestServerStateSnapshot() : dto.ToSnapshot();

        private static void PersistPendingBattleNonce(string accountId, string planetId, string nonce, bool isSiege = false)
        {
            if (!Application.isPlaying || string.IsNullOrWhiteSpace(planetId)) return;
            try
            {
                string key = isSiege
                    ? BuildPendingSiegeBattlePrefsKey(accountId, planetId)
                    : BuildPendingBattlePrefsKey(accountId, planetId);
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

        private static string ConsumeStoredServerBattleNonce(string accountId, string planetId, bool isSiege = false)
        {
            if (!Application.isPlaying || string.IsNullOrWhiteSpace(planetId)) return null;
            try
            {
                string scopedKey = isSiege
                    ? BuildPendingSiegeBattlePrefsKey(accountId, planetId)
                    : BuildPendingBattlePrefsKey(accountId, planetId);
                string stored = string.Empty;
                if (PlayerPrefs.HasKey(scopedKey))
                {
                    stored = PlayerPrefs.GetString(scopedKey, string.Empty);
                    PlayerPrefs.DeleteKey(scopedKey);
                    PlayerPrefs.Save();
                }
                else
                {
                    // Fallback de migracao para chaves legadas (sem accountId) gravadas antes da atualizacao.
                    string legacyKey = BuildLegacyPendingBattlePrefsKey(planetId, isSiege);
                    if (PlayerPrefs.HasKey(legacyKey))
                    {
                        stored = PlayerPrefs.GetString(legacyKey, string.Empty);
                        PlayerPrefs.DeleteKey(legacyKey);
                        PlayerPrefs.Save();
                        if (!string.IsNullOrWhiteSpace(stored) && !stored.StartsWith("offline:", System.StringComparison.OrdinalIgnoreCase))
                            Debug.Log($"[SquadBattle] Nonce legado de batalha migrado e consumido para '{planetId.Trim()}'.");
                    }
                }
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
            if (string.IsNullOrWhiteSpace(planetId)) return;
            string cleanPlanetId = planetId.Trim();
            string fallbackAccount = ResolveFallbackAccountId(session);
            string offlineMarker = $"offline:{cleanPlanetId}:{System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId))
                {
                    PersistPendingBattleNonce(fallbackAccount, cleanPlanetId, offlineMarker);
                    return;
                }
                bool orbitCleared = ResolveOrbitCleared(session, cleanPlanetId);
                int heroLevel = ResolvePrimaryHeroLevel(session);
                var body = new ConquestStartBattleBody
                {
                    accountId = accountId.Trim(),
                    planetId = cleanPlanetId,
                    heroLevel = Mathf.Max(1, heroLevel),
                    orbitCleared = orbitCleared
                };
                client.StartBattle(token, body, blocking: false, cb: res =>
                {
                    if (launchGen != _launchGeneration) return;
                    if (res != null && res.Ok && !string.IsNullOrWhiteSpace(res.Body?.battleId))
                    {
                        string serverBattleId = res.Body.battleId.Trim();
                        PersistPendingBattleNonce(accountId, cleanPlanetId, serverBattleId);
                        if (_active)
                            _activeBattleId = serverBattleId;
                    }
                    else
                    {
                        PersistPendingBattleNonce(accountId, cleanPlanetId, offlineMarker);
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning($"[SquadBattle] StartBattle ({cleanPlanetId}) falhou (nonce offline salvo): {err}");
                    }
                });
            }
            catch (System.Exception ex)
            {
                PersistPendingBattleNonce(fallbackAccount, cleanPlanetId, offlineMarker);
                Debug.LogWarning("[SquadBattle] StartBattle offline-safe ignorado: " + ex.Message);
            }
        }

        private static void TryStartSiegeBattleWithBackend(GameSession session, string planetId, int launchGen)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return;
            string cleanPlanetId = planetId.Trim();
            string fallbackAccount = ResolveFallbackAccountId(session);
            string offlineMarker = $"offline:siege:{cleanPlanetId}:{System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId))
                {
                    PersistPendingBattleNonce(fallbackAccount, cleanPlanetId, offlineMarker, isSiege: true);
                    return;
                }
                bool orbitCleared = ResolveOrbitCleared(session, cleanPlanetId);
                int heroLevel = ResolvePrimaryHeroLevel(session);
                var body = new ConquestStartBattleBody
                {
                    accountId = accountId.Trim(),
                    planetId = cleanPlanetId,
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
                            PersistPendingBattleNonce(accountId, cleanPlanetId, serverBattleId, isSiege: true);
                            if (_active)
                                _activeBattleId = serverBattleId;
                        }
                    }
                    else
                    {
                        if (launchGen == _launchGeneration)
                            PersistPendingBattleNonce(accountId, cleanPlanetId, offlineMarker, isSiege: true);
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning($"[SquadBattle] StartSiegeBattle ({cleanPlanetId}) falhou (nonce offline salvo): {err}");
                    }
                });
            }
            catch (System.Exception ex)
            {
                PersistPendingBattleNonce(fallbackAccount, cleanPlanetId, offlineMarker, isSiege: true);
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
            System.Action<VpsResult<ConquestReportBattleResponseDto>> cb = null,
            SquadMatchLootBundle lootBundle = null)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string cleanPlanetId = planetId.Trim();
            string fallbackAccount = ResolveFallbackAccountId(session);
            string resolvedBattleId = !string.IsNullOrWhiteSpace(battleId)
                ? battleId.Trim()
                : ConsumeStoredServerBattleNonce(fallbackAccount, cleanPlanetId);
            if (!string.IsNullOrWhiteSpace(battleId))
                PersistPendingBattleNonce(fallbackAccount, cleanPlanetId, null);

            bool isDraw = (report != null && report.IsDraw)
                || (lootBundle != null && (lootBundle.Outcome == SquadMatchOutcomeKind.Draw
                    || string.Equals(lootBundle.SuppressedReason, SquadConquestLootCatalog.SuppressedDraw, System.StringComparison.OrdinalIgnoreCase)));
            bool effectiveVictory = victory && !isDraw;
            bool isSurrender = !effectiveVictory && !isDraw
                && ((report != null && report.IsSurrender)
                    || (lootBundle != null && (lootBundle.Outcome == SquadMatchOutcomeKind.Surrender
                        || string.Equals(lootBundle.SuppressedReason, SquadConquestLootCatalog.SuppressedSurrender, System.StringComparison.OrdinalIgnoreCase))));

            bool orbitCleared = ResolveOrbitCleared(session, cleanPlanetId);
            int heroLevel = ResolvePrimaryHeroLevel(session);
            var offlineBody = new ConquestReportBattleBody
            {
                accountId = fallbackAccount,
                planetId = cleanPlanetId,
                won = effectiveVictory,
                durationSeconds = report != null ? Mathf.Max(0f, report.DurationSeconds) : 0f,
                troopsTrained = report != null ? Mathf.Max(0, report.TroopsTrained) : 0,
                creepsKilled = report != null ? Mathf.Max(0, report.CreepsKilled) : 0,
                relaysCaptured = report != null ? Mathf.Max(0, report.RelaysCaptured) : 0,
                generalsDefeated = report != null ? Mathf.Max(0, report.GeneralsDefeated) : 0,
                losses = report != null ? Mathf.Max(0, report.Losses) : 0,
                draw = isDraw,
                surrendered = isSurrender,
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
                            Debug.LogWarning($"[SquadBattle] ReportBattle ({cleanPlanetId}, orbitCleared={orbitCleared}, heroLv={heroLevel}) falhou: {err}");
                            if (res == null || res.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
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
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string cleanPlanetId = planetId.Trim();
            int heroLevel = ResolvePrimaryHeroLevel(session);
            string fallbackAccount = ResolveFallbackAccountId(session);
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId))
                {
                    if (!string.IsNullOrWhiteSpace(fallbackAccount))
                        EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateClearOrbitPendingOp(fallbackAccount, cleanPlanetId, heroLevel));
                    return false;
                }
                client.ClearOrbit(token, accountId, cleanPlanetId, heroLevel, blocking: false, cb: res =>
                {
                    if (res == null || !res.Ok)
                    {
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning($"[SquadBattle] ClearOrbit ({cleanPlanetId}) falhou: {err}");
                        if (res == null || res.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                            EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateClearOrbitPendingOp(accountId, cleanPlanetId, heroLevel));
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
                    EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateClearOrbitPendingOp(fallbackAccount, cleanPlanetId, heroLevel));
                Debug.LogWarning("[SquadBattle] ClearOrbit offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        private static void TrySyncSiegeWithBackend(GameSession session, string planetId, bool victory, string battleId = null)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return;
            string cleanPlanetId = planetId.Trim();
            string fallbackAccount = ResolveFallbackAccountId(session);
            string cleanBattleId = !string.IsNullOrWhiteSpace(battleId)
                ? battleId.Trim()
                : ConsumeStoredServerBattleNonce(fallbackAccount, cleanPlanetId, isSiege: true);
            if (!string.IsNullOrWhiteSpace(battleId))
                PersistPendingBattleNonce(fallbackAccount, cleanPlanetId, null, isSiege: true);
            var body = new ConquestResolveSiegeBody
            {
                accountId = fallbackAccount,
                planetId = cleanPlanetId,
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
                        Debug.LogWarning($"[SquadBattle] ResolveSiege ({cleanPlanetId}, won={victory}) falhou: {err}");
                        if (res == null || res.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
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
                    tileZ = tileZ,
                    heroLevel = Mathf.Max(1, ResolvePrimaryHeroLevel(session))
                };
                client.FoundColony(token, body, blocking: false, cb: res =>
                {
                    if (res == null || !res.Ok)
                    {
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning($"[SquadBattle] FoundColony ({planetId}) falhou: {err}");
                        if (res == null || res.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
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
            string cleanPlanet = planetId.Trim();
            string fallbackAccount = ResolveFallbackAccountId(session);
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId))
                {
                    if (!string.IsNullOrWhiteSpace(fallbackAccount))
                    {
                        EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateUpgradeColonyPendingOp(
                            new ConquestUpgradeColonyBody
                            {
                                accountId = fallbackAccount,
                                planetId = cleanPlanet,
                                wallet = wallet
                            }));
                    }
                    return false;
                }
                client.UpgradeColony(token, accountId, cleanPlanet, wallet, blocking: false, cb: res =>
                {
                    if (res == null || !res.Ok)
                    {
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning($"[SquadBattle] UpgradeColony ({cleanPlanet}) falhou: {err}");
                        if (res == null || res.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                        {
                            EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateUpgradeColonyPendingOp(
                                new ConquestUpgradeColonyBody
                                {
                                    accountId = accountId,
                                    planetId = cleanPlanet,
                                    wallet = wallet
                                }));
                        }
                    }
                    else if (res.Body != null)
                    {
                        if (res.Body.state != null)
                            ApplyServerStateIfPresent(session, res.Body.state);
                        else if (res.Body.record != null && session?.PlanetConquest != null)
                            session.PlanetConquest.ApplyServerRecord(res.Body.record.ToSnapshot(), session.Galaxy);
                    }
                    cb?.Invoke(res);
                });
                return true;
            }
            catch (System.Exception ex)
            {
                if (!string.IsNullOrWhiteSpace(fallbackAccount))
                {
                    EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateUpgradeColonyPendingOp(
                        new ConquestUpgradeColonyBody
                        {
                            accountId = fallbackAccount,
                            planetId = cleanPlanet,
                            wallet = wallet
                        }));
                }
                Debug.LogWarning("[SquadBattle] UpgradeColony offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        public static bool TrySyncCollectTributesWithBackend(GameSession session, string planetId = null, System.Action<VpsResult<ConquestCollectTributesResponseDto>> cb = null)
        {
            string cleanPlanet = string.IsNullOrWhiteSpace(planetId) ? null : planetId.Trim();
            string fallbackAccount = ResolveFallbackAccountId(session);
            try
            {
                if (!TryResolveBackendContext(session, out var client, out string token, out string accountId))
                {
                    if (!string.IsNullOrWhiteSpace(fallbackAccount))
                        EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateCollectTributesPendingOp(fallbackAccount, cleanPlanet));
                    return false;
                }
                client.CollectTributes(token, accountId, cleanPlanet, blocking: false, cb: res =>
                {
                    if (res == null || !res.Ok)
                    {
                        string err = res != null ? FormatVpsErr(res.Status, res.Body?.error, res.Body?.code) : "sem resposta";
                        Debug.LogWarning("[SquadBattle] CollectTributes falhou: " + err);
                        if (res == null || res.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                            EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateCollectTributesPendingOp(accountId, cleanPlanet));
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
                    EnqueuePendingOpSafe(session, PlanetConquestApiClient.CreateCollectTributesPendingOp(fallbackAccount, cleanPlanet));
                Debug.LogWarning("[SquadBattle] CollectTributes offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        private static bool IsDontDestroyOnLoadScene(Scene scene)
            => scene.IsValid() && string.Equals(scene.name, "DontDestroyOnLoad", System.StringComparison.Ordinal);

        private static bool IsCursorOverlayCanvas(Canvas c)
        {
            if (c == null) return false;
            if (c.GetComponentInParent<CelestialManaCursorOverlay>(true) != null) return true;
            if (c.GetComponent<CelestialManaCursorOverlay>() != null) return true;
            for (Transform t = c.transform; t != null; t = t.parent)
            {
                if (string.Equals(t.name, "PD_CelestialManaCursor", System.StringComparison.Ordinal))
                    return true;
            }
            return false;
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
                    foreach (var c in root.GetComponentsInChildren<Canvas>(false))
                        if (c.isRootCanvas && !IsCursorOverlayCanvas(c)) Disable(c);
                    // EventSystem permanece ativo (reutilizado pela cena RTS para manter o UI Toolkit e InputSystem intactos).
                    foreach (var d in root.GetComponentsInChildren<UIDocument>(false)) HideDocument(d);
                    foreach (var a in root.GetComponentsInChildren<AudioSource>(false)) if (a.isPlaying) { a.Pause(); _paused.Add(a); }
                }
            }
            // B6: Suspende também Cameras, AudioListeners, Lights, Volumes, Canvases, AudioSources e UIDocuments em DontDestroyOnLoad
            // (evita aviso de 2 AudioListeners, camera/luz/volume duplicados ou vazamento de pos-processamento).
            foreach (var d in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                if (d != null && IsDontDestroyOnLoadScene(d.gameObject.scene)) HideDocument(d);
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (cam != null && IsDontDestroyOnLoadScene(cam.gameObject.scene)) Disable(cam);
            foreach (var al in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (al != null && IsDontDestroyOnLoadScene(al.gameObject.scene)) Disable(al);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l != null && IsDontDestroyOnLoadScene(l.gameObject.scene)) Disable(l);
            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v != null && IsDontDestroyOnLoadScene(v.gameObject.scene)) Disable(v);
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c != null && c.isRootCanvas && IsDontDestroyOnLoadScene(c.gameObject.scene) && !IsCursorOverlayCanvas(c)) Disable(c);
            foreach (var a in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (a != null && IsDontDestroyOnLoadScene(a.gameObject.scene) && a.isPlaying) { a.Pause(); _paused.Add(a); }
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
                    if (uiMod.middleClick != null && uiMod.middleClick.action != null && !uiMod.middleClick.action.enabled)
                        uiMod.middleClick.action.Enable();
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
