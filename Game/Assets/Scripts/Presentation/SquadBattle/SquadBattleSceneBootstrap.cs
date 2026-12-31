using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Configuracao de inicializacao consumida por <see cref="SquadBattleSceneBootstrap"/>
    /// quando <c>Scene_PlanetaryConquest.unity</c> e carregada aditivamente pelo
    /// <see cref="SquadBattleLauncher"/> ou aberta diretamente no Unity Editor.
    /// </summary>
    public sealed class SquadBattleLaunchConfig
    {
        public bool IsPlanetaryConquest = true;
        public PlanetNode Planet;
        public string PlanetId;
        public string PlanetName;
        public int PlanetTier = 1;
        public List<string> PartyIds;
        public string ProtagonistName;
        public SquadAiDifficulty Difficulty = SquadAiDifficulty.Normal;
        public int InitialBonusSupply;
        public bool IsSiegeDefense;
    }

    /// <summary>
    /// Bootstrapper oficial da cena dedicada <c>Scene_PlanetaryConquest.unity</c>.
    /// Permite ao <see cref="SquadBattleLauncher"/> configurar planeta/dificuldade/supply antes
    /// (ou logo apos) o carregamento aditivo via <see cref="PendingLaunchConfig"/>, e faz fallback
    /// automatico para uma partida padrao quando a cena e aberta diretamente no Unity Editor.
    /// </summary>
    public sealed class SquadBattleSceneBootstrap : MonoBehaviour
    {
        public const string SceneName = "Scene_PlanetaryConquest";
        public const string FallbackMainSceneName = "PlanetDiscover";
        public const string FallbackMotherShipSceneName = "Scene_MotherShip_Base";

        private const string DefaultTerraNovaPlanetId = "planet_terra_verde";
        private const string DefaultTerraNovaPlanetName = "Terra Nova";
        private const string DefaultCommanderName = "Comandante ANU";

        /// <summary>
        /// Resolve a cena de retorno segura caso Scene_PlanetaryConquest seja aberta diretamente sem cena anterior.
        /// Prioriza PlanetDiscover e usa Scene_MotherShip_Base como alternativa.
        /// </summary>
        public static string ResolveFallbackExitSceneName()
        {
            if (Application.CanStreamedLevelBeLoaded(FallbackMainSceneName))
                return FallbackMainSceneName;
            if (Application.CanStreamedLevelBeLoaded(FallbackMotherShipSceneName))
                return FallbackMotherShipSceneName;
            return null;
        }

        /// <summary>
        /// Configuracao pendente consumida automaticamente no <see cref="Start"/> da cena.
        /// Configure antes de chamar <c>SceneManager.LoadScene("Scene_PlanetaryConquest", ...)</c>.
        /// </summary>
        public static SquadBattleLaunchConfig PendingLaunchConfig { get; set; }

        public static bool HasPendingConfig => PendingLaunchConfig != null;

        [Header("Fallback ao abrir Scene_PlanetaryConquest diretamente no Editor")]
        public bool AutoInitializeOnStart = true;
        public bool DefaultIsPlanetaryConquest = true;
        public string DefaultPlanetId = DefaultTerraNovaPlanetId;
        public string DefaultPlanetName = DefaultTerraNovaPlanetName;
        public int DefaultPlanetTier = 1;
        public SquadAiDifficulty DefaultDifficulty = SquadAiDifficulty.Normal;
        public string DefaultHeroName = DefaultCommanderName;
        public int DefaultInitialBonusSupply;
        public bool DefaultIsSiegeDefense;

        [Header("Camera placeholder da cena (desligada ao criar SquadRtsCamera)")]
        public Camera PlaceholderCamera;

        public SquadBattleController ActiveController { get; private set; }
        public bool Initialized { get; private set; }
        public bool UsedFallbackConfig { get; private set; }

        private bool _suspendedGlobalBgm;
        private GameObject _spawnedRoot;
        private readonly List<GameObject> _disabledPlaceholderObjects = new List<GameObject>();
        private readonly List<Camera> _disabledPlaceholderCameras = new List<Camera>();
        private readonly List<AudioListener> _disabledSceneListeners = new List<AudioListener>();

        public static void SetPendingPlanetaryConquest(
            PlanetNode planet,
            string planetId,
            string planetName,
            int planetTier,
            IList<string> partyIds,
            string protagonistName,
            SquadAiDifficulty difficulty,
            int initialBonusSupply = 0,
            bool isSiegeDefense = false)
        {
            PendingLaunchConfig = new SquadBattleLaunchConfig
            {
                IsPlanetaryConquest = true,
                Planet = planet,
                PlanetId = planetId,
                PlanetName = planetName,
                PlanetTier = Mathf.Max(1, planetTier),
                PartyIds = partyIds != null ? new List<string>(partyIds) : null,
                ProtagonistName = protagonistName,
                Difficulty = difficulty,
                InitialBonusSupply = Mathf.Max(0, initialBonusSupply),
                IsSiegeDefense = isSiegeDefense
            };
        }

        public static void SetPendingSkirmish(
            IList<string> partyIds,
            string protagonistName,
            SquadAiDifficulty difficulty = SquadAiDifficulty.Normal)
        {
            PendingLaunchConfig = new SquadBattleLaunchConfig
            {
                IsPlanetaryConquest = false,
                PartyIds = partyIds != null ? new List<string>(partyIds) : null,
                ProtagonistName = protagonistName,
                Difficulty = difficulty
            };
        }

        public static SquadBattleLaunchConfig ConsumePendingConfig()
        {
            var cfg = PendingLaunchConfig;
            PendingLaunchConfig = null;
            return cfg;
        }

        private void Start()
        {
            if (AutoInitializeOnStart)
                InitializeFromPendingOrDefault();
        }

        private void OnDestroy()
        {
            if (_spawnedRoot != null)
            {
                SquadVisualKit.SafeDestroy(_spawnedRoot);
                _spawnedRoot = null;
            }
            ActiveController = null;
            Initialized = false;
            UsedFallbackConfig = false;
            ClearRollbackLists();
            ResumeGlobalBgmIfSuspendedByBootstrap();
        }

        /// <summary>
        /// Inicializa o <see cref="SquadBattleController"/> usando <see cref="PendingLaunchConfig"/>
        /// ou, se ausente, usando os valores padrao do Inspector (ideal para Play direto no Editor).
        /// Metodo idempotente.
        /// </summary>
        public SquadBattleController InitializeFromPendingOrDefault()
        {
            if (Initialized) return ActiveController;
            Initialized = true;

            bool openedDirectly = !SquadBattleLauncher.IsActive;
            SquadBattleLaunchConfig cfg = ConsumePendingConfig();
            if (cfg == null)
            {
                UsedFallbackConfig = true;
                cfg = BuildDefaultConfig();
                if (openedDirectly)
                {
                    string fallbackExit = ResolveFallbackExitSceneName();
                    Debug.Log($"[SquadBattleSceneBootstrap] Cena '{SceneName}' iniciada diretamente com config padrao (saida segura: {fallbackExit ?? "nenhuma"}).");
                }
            }
            else
            {
                UsedFallbackConfig = false;
            }

            if (openedDirectly)
            {
                if (Time.timeScale <= 0f)
                    Time.timeScale = 1f;
                SuspendGlobalBgmForDirectLaunch();
            }

            DisablePlaceholderCamera();
            UguiEventSystemBootstrap.Ensure();

            var root = new GameObject("SquadBattleRoot");
            _spawnedRoot = root;
            try
            {
                root.transform.SetParent(transform, false);
                var ctrl = root.AddComponent<SquadBattleController>();
                if (ctrl == null)
                    throw new InvalidOperationException("Falha ao criar SquadBattleController em SquadBattleRoot.");
                ActiveController = ctrl;

                IList<string> defaultParty = SquadHeroFactory.DefaultPartyIds;
                IList<string> partyIds = cfg.PartyIds != null && cfg.PartyIds.Count > 0
                    ? (IList<string>)cfg.PartyIds
                    : (defaultParty ?? Array.Empty<string>());
                string heroName = ResolveHeroName(cfg.ProtagonistName);

                if (cfg.IsPlanetaryConquest)
                {
                    string defaultId = !string.IsNullOrWhiteSpace(DefaultPlanetId) ? DefaultPlanetId.Trim() : DefaultTerraNovaPlanetId;
                    string fallbackId = cfg.Planet != null && !string.IsNullOrWhiteSpace(cfg.Planet.PlanetId)
                        ? cfg.Planet.PlanetId.Trim()
                        : defaultId;
                    string planetId = !string.IsNullOrWhiteSpace(cfg.PlanetId) ? cfg.PlanetId.Trim() : fallbackId;
                    string fallbackName = string.Equals(planetId, defaultId, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(planetId, DefaultTerraNovaPlanetId, StringComparison.OrdinalIgnoreCase)
                        ? DefaultPlanetName
                        : string.Empty;
                    string rawName = !string.IsNullOrWhiteSpace(cfg.PlanetName)
                        ? cfg.PlanetName
                        : (cfg.Planet != null && !string.IsNullOrWhiteSpace(cfg.Planet.Name) ? cfg.Planet.Name : fallbackName);
                    string planetName = NormalizePlanetDisplayName(planetId, rawName);
                    int planetTier = Mathf.Max(1, cfg.PlanetTier);
                    ctrl.InitPlanetaryConquestForPlanet(
                        cfg.Planet,
                        planetId,
                        planetName,
                        planetTier,
                        partyIds,
                        heroName,
                        cfg.Difficulty,
                        Mathf.Max(0, cfg.InitialBonusSupply),
                        cfg.IsSiegeDefense);
                }
                else
                {
                    ctrl.Init(partyIds, heroName, cfg.Difficulty);
                }

                SquadRtsCamera rtsCam = root != null ? root.GetComponentInChildren<SquadRtsCamera>(true) : null;
                GameAudioManager.EnsureAudioListener(rtsCam != null ? rtsCam.Cam : null);
                ClearRollbackLists();
                return ctrl;
            }
            catch
            {
                ActiveController = null;
                if (_spawnedRoot != null)
                {
                    SquadVisualKit.SafeDestroy(_spawnedRoot);
                    _spawnedRoot = null;
                }
                RestoreDisabledPlaceholderOnFailure();
                ResumeGlobalBgmIfSuspendedByBootstrap();
                Initialized = false;
                throw;
            }
        }

        private SquadBattleLaunchConfig BuildDefaultConfig()
        {
            string planetId = string.IsNullOrWhiteSpace(DefaultPlanetId)
                ? DefaultTerraNovaPlanetId
                : DefaultPlanetId.Trim();
            string planetName = NormalizePlanetDisplayName(planetId, DefaultPlanetName);
            IList<string> defaultParty = SquadHeroFactory.DefaultPartyIds;

            return new SquadBattleLaunchConfig
            {
                IsPlanetaryConquest = DefaultIsPlanetaryConquest,
                PlanetId = planetId,
                PlanetName = planetName,
                PlanetTier = Mathf.Max(1, DefaultPlanetTier),
                PartyIds = defaultParty != null ? new List<string>(defaultParty) : new List<string>(),
                ProtagonistName = ResolveHeroName(DefaultHeroName),
                Difficulty = DefaultDifficulty,
                InitialBonusSupply = Mathf.Max(0, DefaultInitialBonusSupply),
                IsSiegeDefense = DefaultIsSiegeDefense
            };
        }

        private string ResolveHeroName(string candidate)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
                return candidate.Trim();
            if (!string.IsNullOrWhiteSpace(DefaultHeroName))
                return DefaultHeroName.Trim();
            return DefaultCommanderName;
        }

        private static string NormalizePlanetDisplayName(string planetId, string planetName)
        {
            if (string.IsNullOrWhiteSpace(planetName))
            {
                return string.Equals(planetId, DefaultTerraNovaPlanetId, StringComparison.OrdinalIgnoreCase)
                    ? DefaultTerraNovaPlanetName
                    : string.Empty;
            }

            string trimmed = planetName.Trim();
            // Compatibilidade com cenas antigas serializadas com o nome legado "Terra Verde".
            if (string.Equals(planetId, DefaultTerraNovaPlanetId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(trimmed, "Terra Verde", StringComparison.OrdinalIgnoreCase))
                return DefaultTerraNovaPlanetName;
            return trimmed;
        }

        private void SuspendGlobalBgmForDirectLaunch()
        {
            if (_suspendedGlobalBgm) return;
            GameAudioManager audioManager = GameAudioManager.Instance;
            if (audioManager == null) return;
            if (!audioManager.IsRtsBgmSuspended)
            {
                audioManager.SetRtsBgmSuspended(true);
                _suspendedGlobalBgm = true;
            }
        }

        private void ResumeGlobalBgmIfSuspendedByBootstrap()
        {
            if (!_suspendedGlobalBgm) return;
            _suspendedGlobalBgm = false;
            GameAudioManager audioManager = GameAudioManager.Instance;
            if (audioManager != null)
                audioManager.SetRtsBgmSuspended(false);
        }

        private void DisablePlaceholderCamera()
        {
            ClearRollbackLists();

            Camera placeholder = PlaceholderCamera;
            if (placeholder != null)
                DisableCameraIfScenePlaceholder(placeholder);

            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam != placeholder)
                DisableCameraIfScenePlaceholder(mainCam);

            // Desliga qualquer AudioListener extra ja presente na cena antes de criar a SquadRtsCamera.
            var scene = gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded) return;

            GameObject[] roots = scene.GetRootGameObjects();
            if (roots == null) return;
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null) continue;
                var listeners = root.GetComponentsInChildren<AudioListener>(false);
                if (listeners == null) continue;
                for (int j = 0; j < listeners.Length; j++)
                {
                    AudioListener listener = listeners[j];
                    if (listener == null || !listener.enabled) continue;
                    if (listener.GetComponent<SquadRtsCamera>() != null) continue;
                    listener.enabled = false;
                    _disabledSceneListeners.Add(listener);
                }
            }
        }

        private void DisableCameraIfScenePlaceholder(Camera cam)
        {
            if (cam == null) return;
            GameObject camGo = cam.gameObject;
            if (camGo == null) return;
            // SquadRtsCamera cria sua propria Camera + AudioListener com tag MainCamera;
            // desligar o placeholder evita aviso de dois AudioListeners ativos.
            if (camGo.scene != gameObject.scene || cam.GetComponent<SquadRtsCamera>() != null)
                return;

            var listener = cam.GetComponent<AudioListener>();
            if (listener != null && listener.enabled)
            {
                listener.enabled = false;
                _disabledSceneListeners.Add(listener);
            }
            if (cam.enabled)
            {
                cam.enabled = false;
                _disabledPlaceholderCameras.Add(cam);
            }
            if (camGo != gameObject && camGo.activeSelf)
            {
                camGo.SetActive(false);
                _disabledPlaceholderObjects.Add(camGo);
            }
        }

        private void RestoreDisabledPlaceholderOnFailure()
        {
            if (SquadBattleLauncher.IsActive)
            {
                ClearRollbackLists();
                return;
            }

            for (int i = 0; i < _disabledPlaceholderObjects.Count; i++)
            {
                GameObject go = _disabledPlaceholderObjects[i];
                if (go != null) go.SetActive(true);
            }
            for (int i = 0; i < _disabledPlaceholderCameras.Count; i++)
            {
                Camera cam = _disabledPlaceholderCameras[i];
                if (cam != null) cam.enabled = true;
            }
            for (int i = 0; i < _disabledSceneListeners.Count; i++)
            {
                AudioListener listener = _disabledSceneListeners[i];
                if (listener != null) listener.enabled = true;
            }
            ClearRollbackLists();
        }

        private void ClearRollbackLists()
        {
            _disabledPlaceholderObjects.Clear();
            _disabledPlaceholderCameras.Clear();
            _disabledSceneListeners.Clear();
        }
    }
}
