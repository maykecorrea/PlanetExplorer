using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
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
        public string DefaultPlanetId = "planet_terra_verde";
        public string DefaultPlanetName = "Terra Verde";
        public int DefaultPlanetTier = 1;
        public SquadAiDifficulty DefaultDifficulty = SquadAiDifficulty.Normal;
        public string DefaultHeroName = "Comandante ANU";
        public int DefaultInitialBonusSupply;
        public bool DefaultIsSiegeDefense;

        [Header("Camera placeholder da cena (desligada ao criar SquadRtsCamera)")]
        public Camera PlaceholderCamera;

        public SquadBattleController ActiveController { get; private set; }
        public bool Initialized { get; private set; }
        public bool UsedFallbackConfig { get; private set; }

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

        /// <summary>
        /// Inicializa o <see cref="SquadBattleController"/> usando <see cref="PendingLaunchConfig"/>
        /// ou, se ausente, usando os valores padrao do Inspector (ideal para Play direto no Editor).
        /// Metodo idempotente.
        /// </summary>
        public SquadBattleController InitializeFromPendingOrDefault()
        {
            if (Initialized) return ActiveController;
            Initialized = true;

            SquadBattleLaunchConfig cfg = ConsumePendingConfig();
            if (cfg == null)
            {
                UsedFallbackConfig = true;
                cfg = BuildDefaultConfig();
                if (!SquadBattleLauncher.IsActive)
                {
                    if (Time.timeScale <= 0f)
                        Time.timeScale = 1f;
                    string fallbackExit = ResolveFallbackExitSceneName();
                    Debug.Log($"[SquadBattleSceneBootstrap] Cena '{SceneName}' iniciada diretamente com config padrao (saida segura: {fallbackExit ?? "nenhuma"}).");
                }
            }
            else
            {
                UsedFallbackConfig = false;
            }

            DisablePlaceholderCamera();
            UguiEventSystemBootstrap.Ensure();

            var root = new GameObject("SquadBattleRoot");
            root.transform.SetParent(transform, false);
            var ctrl = root.AddComponent<SquadBattleController>();
            ActiveController = ctrl;

            IList<string> partyIds = cfg.PartyIds != null && cfg.PartyIds.Count > 0
                ? (IList<string>)cfg.PartyIds
                : SquadHeroFactory.DefaultPartyIds;
            string heroName = !string.IsNullOrWhiteSpace(cfg.ProtagonistName) ? cfg.ProtagonistName : DefaultHeroName;

            if (cfg.IsPlanetaryConquest)
            {
                string planetId = !string.IsNullOrWhiteSpace(cfg.PlanetId) ? cfg.PlanetId : DefaultPlanetId;
                string planetName = !string.IsNullOrWhiteSpace(cfg.PlanetName) ? cfg.PlanetName : DefaultPlanetName;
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

            return ctrl;
        }

        private SquadBattleLaunchConfig BuildDefaultConfig()
        {
            return new SquadBattleLaunchConfig
            {
                IsPlanetaryConquest = DefaultIsPlanetaryConquest,
                PlanetId = string.IsNullOrWhiteSpace(DefaultPlanetId) ? "planet_terra_verde" : DefaultPlanetId,
                PlanetName = string.IsNullOrWhiteSpace(DefaultPlanetName) ? "Terra Verde" : DefaultPlanetName,
                PlanetTier = Mathf.Max(1, DefaultPlanetTier),
                PartyIds = new List<string>(SquadHeroFactory.DefaultPartyIds),
                ProtagonistName = string.IsNullOrWhiteSpace(DefaultHeroName) ? "Comandante ANU" : DefaultHeroName,
                Difficulty = DefaultDifficulty,
                InitialBonusSupply = Mathf.Max(0, DefaultInitialBonusSupply),
                IsSiegeDefense = DefaultIsSiegeDefense
            };
        }

        private void DisablePlaceholderCamera()
        {
            Camera cam = PlaceholderCamera != null ? PlaceholderCamera : Camera.main;
            if (cam == null) return;
            // SquadRtsCamera cria sua propria Camera + AudioListener com tag MainCamera;
            // desligar o placeholder evita aviso de dois AudioListeners ativos.
            if (cam.gameObject.scene == gameObject.scene && cam.GetComponent<SquadRtsCamera>() == null)
            {
                var listener = cam.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = false;
                cam.enabled = false;
                cam.gameObject.SetActive(false);
            }
        }
    }
}
