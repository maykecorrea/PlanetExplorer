using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Estados da sequência de conquista planetária da Nave-Mãe (Gota d'Água -> Quartel General):
    /// 1) HoveringSelectingTile: A Nave-Mãe na Forma de Voo (`mothership_droplet_flight` — Grande Gota d'Água
    ///    Robótica Orgânica) paira flutuando sobre o quadrado apontado pelo cursor até o jogador confirmar onde pousar!
    /// 2) DescendingTouchdown: Desce suavemente até tocar o solo escolhido.
    /// 3) SmokeLightningMetamorphosis: Dispara uma grande nuvem de fumaça multi-colorida (ciano/violeta/ouro),
    ///    raios de plasma e flashes de luz intensa enquanto faz Cross-Fade suave: a Gota de Voo faz fade-out
    ///    e o Quartel General Tecno-Crystal Cyberpunk (`base_hub` / `mothership_hq_landed`) surge com fade-in
    ///    suave saindo de dentro da fumaça!
    /// 4) LandedHeadquartersActive: Quartel General Central (Casa do Personagem Principal) 100% ativo,
    ///    recebendo os Coletores Antigravidade com suas Esferas Magnéticas!
    /// </summary>
    public enum MothershipConquestStage
    {
        HoveringSelectingTile = 0,
        DescendingTouchdown = 1,
        SmokeLightningMetamorphosis = 2,
        LandedHeadquartersActive = 3
    }

    /// <summary>
    /// Fases da rota do Coletor Antigravidade (1 coletor dedicado para cada fonte de recurso):
    /// 1) TravelToSourceEmpty: Vai do Quartel General Central até a Fonte do Recurso sem esfera magnética.
    /// 2) ExtractingWithGravityBeam: Chega na fonte, ativa o feixe antigravidade e forma a Esfera Magnética
    ///    (`Collector_DynamicMagneticSphere`) com o recurso levitando dentro dela!
    /// 3) ReturnToHeadquartersWithSphere: Controla a gravidade e leva a Esfera Magnética flutuando até a
    ///    Casa Central (Quartel General / Nave-Mãe Pousada).
    /// 4) DeliverSphereToHQ: Entrega a esfera magnética no portal receptor do Quartel General (+Recurso no estoque!).
    /// </summary>
    public enum GravityCollectorPhase
    {
        TravelToSourceEmpty = 0,
        ExtractingWithGravityBeam = 1,
        ReturnToHeadquartersWithSphere = 2,
        DeliverSphereToHQ = 3
    }

    /// <summary>
    /// Controla em tempo real na superfície do planeta:
    /// 1) A Conquista Planetária pela Nave-Mãe (Voo em Gota d'Água -> Seleção de Pouso -> Grande Fumaça Colorida
    ///    com Raios e Luzes -> Fade-In Suave do Quartel General Central / Casa do Personagem).
    /// 2) As 2 Novas Fontes de Recursos (`resource_source_metals` e `resource_source_organics`) + Mina Planetária.
    /// 3) Os Coletores Aracnídeos Antigravidade Mk2 (`collector_concept_01_spider_rover`), 1 dedicado para cada
    ///    fonte de recurso, criando a Esfera Magnética flutuante com o recurso dentro e levando até a Casa Central!
    /// </summary>
    public class MothershipLandingAndGravityCollectorController : MonoBehaviour
    {
        public const float DescentDuration = 1.6f;
        public const float MetamorphosisFadeDuration = 2.8f;
        public const float CollectorFullTripDuration = 9.0f;

        public MothershipConquestStage CurrentStage { get; private set; } = MothershipConquestStage.LandedHeadquartersActive;
        public Vector3 TargetLandingWorldPos { get; private set; }
        public float FlightModelAlpha { get; private set; }
        public float LandedHQAlpha { get; private set; } = 1.0f;
        public float SmokeAndLightningIntensity { get; private set; }
        public bool IsSelectingLandingZone => CurrentStage == MothershipConquestStage.HoveringSelectingTile;
        public bool IsAwaitingConquestLanding { get; private set; }

        /// <summary>
        /// Disparado no instante exato em que a Nave-Mãe (Gota d'Água) conclui a metamorfose
        /// em Quartel General Central (`LandedHeadquartersActive`), passando a posição mundial do pouso.
        /// </summary>
        public event Action<Vector3> OnLandingMetamorphosisCompleted;

        private sealed class CollectorLegRig
        {
            public Transform Hip;
            public Transform Knee;
            public Quaternion HipRestRot;
            public Quaternion KneeRestRot;
            public float SideSign;   // -1 = Left, +1 = Right
            public float PhaseOffset; // 0 for FL/RR, PI for FR/RL
        }

        private sealed class ActiveGravityCollector
        {
            public string WorkerId;
            public string ResourceTag;
            public PlanetDiscover.Core.Base.PlanetResourceType ResourceType;
            public bool IsHoverDrone;
            public GameObject RootObj;
            public Transform ChassisRoot;
            public Vector3 ChassisRestLocalPos;
            public Quaternion ChassisRestLocalRot;
            public readonly List<CollectorLegRig> Legs = new List<CollectorLegRig>(4);
            public Transform MagneticSphere;
            public Vector3 SphereBaseScale = Vector3.one * 0.42f;
            public LineRenderer GravityBeam;
            public Vector3 SourceWorldPos;
            public Vector3 SourceCenterWorldPos;
            public float PhaseTimeOffset;
            public Color SphereGlowColor;
            public Vector3 LastWorldPos;
            public float WalkCycleRadians;
            public int LastCompletedDeliveries;
            public bool HasExtractedCurrentTrip;
            public float RouteClock;
        }

        private const string TnCollectorRigPath = "Models/TerraNova/tn_collector_rig";
        private const string TnMagneticOrePodPath = "Models/TerraNova/tn_magnetic_ore_pod";
        private const string TnOreCrystalNodePath = "Models/TerraNova/tn_ore_crystal_node";
        private const string TnColonyBeaconPath = "Models/TerraNova/tn_colony_beacon";

        private Transform _controllerRoot;
        private float _stageTimer;
        private float _collectorClock;
        private bool _hasInitializedWorldProps;
        private string _boundPlanetId = "";
        private int _syncedWorkerSignature = -1;
        private float _lastBagFullLogTime = -999f;

        private GameObject _dropletFlightInstance;
        private Transform _dropletGravityRing;
        private GameObject _landingTargetBeacon;
        private Vector3 _landingBeaconBaseScale = Vector3.one;
        private GameObject _landedHQInstance;
        private GameObject _boundGridBaseHub;
        private GameObject _naturalCrystalNodeInstance;
        private BaseBuildingMotionAndPileController _boundMineMotion;
        private Vector3 _centralHqWorldPos;
        private Vector3 _mineWorldPos;
        private Vector3 _naturalCrystalWorldPos;
        private Vector3 _metalsSourcePos;
        private Vector3 _organicsSourcePos;
        private bool _hasMineWorldPos;

        public int TotalResourcesDeliveredThisSession { get; private set; }
        public int ActiveCollectorVisualCount => _collectors.Count;
        public string BoundPlanetId => _boundPlanetId;
        public Vector3 CentralHqWorldPos => _centralHqWorldPos;
        public Vector3 MineWorldPos => _mineWorldPos;
        public Vector3 NaturalCrystalWorldPos => _naturalCrystalWorldPos;
        public bool HasMineWorldPos => _hasMineWorldPos;
        public GameObject BoundGridBaseHub => _boundGridBaseHub;
        public bool IsNaturalCrystalNodeActive => _naturalCrystalNodeInstance != null && _naturalCrystalNodeInstance.activeSelf;

        private ParticleSystem _coloredSmokeVfx;
        private Light _lightningFlashLight;
        private readonly List<LineRenderer> _lightningBolts = new List<LineRenderer>();
        private readonly List<GameObject> _spawnedResourceSources = new List<GameObject>();
        private readonly List<ActiveGravityCollector> _collectors = new List<ActiveGravityCollector>();
        private readonly List<Renderer> _hqRenderers = new List<Renderer>();
        private readonly List<Renderer> _dropletRenderers = new List<Renderer>();
        private readonly List<Material> _ownedCollectorMaterials = new List<Material>();
        private readonly List<Material> _ownedConquestMaterials = new List<Material>();
        private readonly Dictionary<string, Material> _sharedSphereMaterials = new Dictionary<string, Material>();
        private readonly Dictionary<string, Material> _sharedBeamMaterials = new Dictionary<string, Material>();
        private Mesh _proceduralFallbackMesh;
        private MaterialPropertyBlock _mpb;

        private static Texture2D _softSmokeTexture;

        public void EnsureRoot(Transform parent)
        {
            if (_controllerRoot != null) return;
            var go = new GameObject("MothershipAndCollectorsRoot");
            _controllerRoot = go.transform;
            _controllerRoot.SetParent(parent, false);
            _mpb = new MaterialPropertyBlock();
        }

        public void SetVisible(bool visible)
        {
            if (_controllerRoot != null)
                _controllerRoot.gameObject.SetActive(visible);
        }

        public void ClearDynamicBuildingBindings()
        {
            _boundGridBaseHub = null;
            _boundMineMotion = null;
            _hasMineWorldPos = false;
            if (_hasInitializedWorldProps)
            {
                _mineWorldPos = _naturalCrystalWorldPos;
                RebindMineralCollectorTargets(_naturalCrystalWorldPos);
            }
            if (_naturalCrystalNodeInstance != null)
                _naturalCrystalNodeInstance.SetActive(true);
        }

        public void BindBaseHubInstance(GameObject hqGo, Vector3 hqWorldPos)
        {
            _boundGridBaseHub = hqGo;
            _centralHqWorldPos = hqWorldPos;
            if (CurrentStage == MothershipConquestStage.LandedHeadquartersActive && !IsAwaitingConquestLanding)
            {
                TargetLandingWorldPos = hqWorldPos;
            }
            else if (_boundGridBaseHub != null)
            {
                // Em planeta ainda não conquistado ou durante o pouso, oculta o HQ até a Nave-Mãe pousar!
                _boundGridBaseHub.SetActive(false);
            }
        }

        /// <summary>
        /// Configura a superfície conforme o estado de conquista do planeta atual:
        /// - Se NÃO conquistado: oculta QG central e Coletores Aracnídeos até a Nave-Mãe (Gota d'Água) pousar.
        /// - Se JÁ conquistado: exibe QG central e Coletores Gravitacionais operando normalmente.
        /// </summary>
        public void ConfigureConquestMode(bool planetAlreadyConquered)
        {
            IsAwaitingConquestLanding = !planetAlreadyConquered;
            if (planetAlreadyConquered)
            {
                if (_boundGridBaseHub != null && CurrentStage == MothershipConquestStage.LandedHeadquartersActive)
                    _boundGridBaseHub.SetActive(true);
                SetCollectorsActive(true);
            }
            else
            {
                if (_boundGridBaseHub != null) _boundGridBaseHub.SetActive(false);
                if (_landedHQInstance != null && CurrentStage == MothershipConquestStage.LandedHeadquartersActive)
                    _landedHQInstance.SetActive(false);
                SetCollectorsActive(false);
            }
        }

        public void CancelConquestHover()
        {
            if (CurrentStage != MothershipConquestStage.HoveringSelectingTile) return;
            CurrentStage = MothershipConquestStage.LandedHeadquartersActive;
            FlightModelAlpha = 0f;
            if (_dropletFlightInstance != null) _dropletFlightInstance.SetActive(false);
            if (_landingTargetBeacon != null) _landingTargetBeacon.SetActive(false);
            if (!IsAwaitingConquestLanding && _boundGridBaseHub != null)
                _boundGridBaseHub.SetActive(true);
        }

        private void SetCollectorsActive(bool active)
        {
            for (int i = 0; i < _collectors.Count; i++)
            {
                var c = _collectors[i];
                if (c?.RootObj != null) c.RootObj.SetActive(active);
                if (!active && c?.GravityBeam != null) c.GravityBeam.enabled = false;
            }
        }

        public void BindMinePosition(Vector3 mineWorldPos, BaseBuildingMotionAndPileController mineMotion = null)
        {
            _mineWorldPos = mineWorldPos;
            _hasMineWorldPos = true;
            if (_naturalCrystalNodeInstance != null)
                _naturalCrystalNodeInstance.SetActive(false);
            if (mineMotion != null) _boundMineMotion = mineMotion;
            RebindMineralCollectorTargets(mineWorldPos);
        }

        private void RebindMineralCollectorTargets(Vector3 targetWorldPos)
        {
            for (int i = 0; i < _collectors.Count; i++)
            {
                if (_collectors[i].ResourceType == PlanetDiscover.Core.Base.PlanetResourceType.Minerals)
                {
                    _collectors[i].SourceWorldPos = targetWorldPos + new Vector3(1.25f + (i % 2) * 0.4f, 0f, -1.35f);
                    _collectors[i].SourceCenterWorldPos = targetWorldPos;
                }
            }
        }

        /// <summary>
        /// Inicia o modo "Conquistar Planeta": a Nave-Mãe aparece em sua Forma de Voo (Gota d'Água Robótica Orgânica)
        /// pairando no ar e seguindo a seleção de pouso do jogador!
        /// </summary>
        public void BeginPlanetaryConquestHover(Vector3 initialHoverPos)
        {
            EnsureConquestObjectsSpawned();
            CurrentStage = MothershipConquestStage.HoveringSelectingTile;
            TargetLandingWorldPos = initialHoverPos;
            _stageTimer = 0f;
            FlightModelAlpha = 1.0f;
            LandedHQAlpha = 0.0f;
            SmokeAndLightningIntensity = 0.0f;

            if (_boundGridBaseHub != null) _boundGridBaseHub.SetActive(false);
            if (_landedHQInstance != null) _landedHQInstance.SetActive(false);
            if (_dropletFlightInstance != null)
            {
                _dropletFlightInstance.SetActive(true);
                _dropletFlightInstance.transform.position = initialHoverPos + new Vector3(0f, 3.8f, 0f);
            }
            if (_landingTargetBeacon != null)
            {
                _landingTargetBeacon.SetActive(true);
                _landingTargetBeacon.transform.position = initialHoverPos + new Vector3(0f, 0.08f, 0f);
            }
        }

        public void UpdateHoverTargetTile(Vector3 hoveredWorldPos)
        {
            if (CurrentStage == MothershipConquestStage.HoveringSelectingTile)
            {
                TargetLandingWorldPos = hoveredWorldPos;
                if (_landingTargetBeacon != null)
                    _landingTargetBeacon.transform.position = hoveredWorldPos + new Vector3(0f, 0.08f, 0f);
            }
        }

        /// <summary>
        /// Chamado quando o jogador seleciona/clica onde a Nave-Mãe vai pousar!
        /// </summary>
        public void ConfirmLandingAtSelectedLocation(Vector3 landingWorldPos)
        {
            EnsureConquestObjectsSpawned();
            TargetLandingWorldPos = landingWorldPos;
            CurrentStage = MothershipConquestStage.DescendingTouchdown;
            _stageTimer = 0f;
            if (_landingTargetBeacon != null) _landingTargetBeacon.SetActive(false);
        }

        public void PrepareForPlanet(string planetId)
        {
            if (string.IsNullOrEmpty(planetId))
                return;
            if (!string.Equals(_boundPlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                ResetWorldPropsForPlanet(planetId);
        }

        public void UpdateLive(GameSession session, PlanetSurfaceRenderer surfaceRenderer, float dt)
        {
            if (session == null || surfaceRenderer == null || _controllerRoot == null) return;
            string currentPlanetId = session.IsInChapter01KharDun
                ? PlanetDiscover.Core.Cosmos.PlanetConquestManager.Chapter01OriginPlanetId
                : (session.ActivePlanet != null ? session.ActivePlanet.PlanetId : "");
            bool isOriginKharDun = session.IsInChapter01KharDun
                || string.Equals(currentPlanetId, PlanetDiscover.Core.Cosmos.PlanetConquestManager.Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase);
            bool isExplore = session.CurrentMode == GameModeState.FarmAndExplore && !isOriginKharDun && !string.IsNullOrEmpty(currentPlanetId);
            if (!isExplore || isOriginKharDun || string.IsNullOrEmpty(currentPlanetId))
            {
                if (isOriginKharDun)
                {
                    PrepareForPlanet(PlanetDiscover.Core.Cosmos.PlanetConquestManager.Chapter01OriginPlanetId);
                    if (CurrentStage != MothershipConquestStage.LandedHeadquartersActive)
                        AbortActiveConquestSequence();
                }
                SetVisible(false);
                return;
            }
            SetVisible(true);

            // Isolamento estrito por planeta: fallback de segurança caso UpdateLive seja chamado sem Rebuild/PrepareForPlanet.
            if (!string.Equals(_boundPlanetId, currentPlanetId, StringComparison.OrdinalIgnoreCase))
            {
                ResetWorldPropsForPlanet(currentPlanetId);
            }

            EnsureResourceSourcesAndCollectorsSpawned(session, surfaceRenderer);
            SyncCollectorsWithMineWorkers(session);
            StepConquest(dt);
            StepGravityCollectors(session, surfaceRenderer, dt);
        }

        private void ResetWorldPropsForPlanet(string planetId)
        {
            AbortActiveConquestSequence();
            _boundPlanetId = planetId ?? "";
            _hasInitializedWorldProps = false;
            _syncedWorkerSignature = -1;
            _centralHqWorldPos = Vector3.zero;
            _mineWorldPos = Vector3.zero;
            _naturalCrystalWorldPos = Vector3.zero;
            _hasMineWorldPos = false;
            _boundMineMotion = null;
            _boundGridBaseHub = null;
            for (int i = 0; i < _spawnedResourceSources.Count; i++)
                if (_spawnedResourceSources[i] != null) SafeDestroy(_spawnedResourceSources[i]);
            _spawnedResourceSources.Clear();
            _naturalCrystalNodeInstance = null;
            ClearVisualCollectors();
        }

        private void AbortActiveConquestSequence()
        {
            CurrentStage = MothershipConquestStage.LandedHeadquartersActive;
            _stageTimer = 0f;
            FlightModelAlpha = 0f;
            LandedHQAlpha = 1.0f;
            SmokeAndLightningIntensity = 0f;

            if (_dropletFlightInstance != null) _dropletFlightInstance.SetActive(false);
            if (_landingTargetBeacon != null) _landingTargetBeacon.SetActive(false);
            if (_landedHQInstance != null) _landedHQInstance.SetActive(false);

            if (_coloredSmokeVfx != null)
            {
                var em = _coloredSmokeVfx.emission;
                em.rateOverTime = 0f;
                _coloredSmokeVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (_lightningFlashLight != null)
            {
                _lightningFlashLight.intensity = 0f;
                _lightningFlashLight.enabled = false;
            }

            for (int i = 0; i < _lightningBolts.Count; i++)
            {
                if (_lightningBolts[i] != null)
                    _lightningBolts[i].enabled = false;
            }
        }

        private void ClearVisualCollectors()
        {
            for (int i = 0; i < _collectors.Count; i++)
                if (_collectors[i]?.RootObj != null) SafeDestroy(_collectors[i].RootObj);
            _collectors.Clear();
            for (int i = 0; i < _ownedCollectorMaterials.Count; i++)
                SafeDestroy(_ownedCollectorMaterials[i]);
            _ownedCollectorMaterials.Clear();
            _sharedSphereMaterials.Clear();
            _sharedBeamMaterials.Clear();
        }

        private void EnsureResourceSourcesAndCollectorsSpawned(GameSession session, PlanetSurfaceRenderer renderer)
        {
            if (_hasInitializedWorldProps) return;
            var grid = session != null ? session.ActiveGrid : null;
            if (grid == null || renderer == null) return;
            _hasInitializedWorldProps = true;

            if (_centralHqWorldPos == Vector3.zero)
            {
                float hqY = renderer.GetWorldSurfaceY(grid, 9, -2);
                _centralHqWorldPos = PlanetSurfaceRenderer.TileToWorldPos(9.5f, -1.5f, hqY);
                TargetLandingWorldPos = _centralHqWorldPos;
            }
            // Ponto natural fixo de cristal fora da FarmZone em (-11, 9) para quando a planetary_mine ainda não foi erguida ou for demolida
            float naturalMineY = renderer.GetWorldSurfaceY(grid, -11, 9);
            _naturalCrystalWorldPos = PlanetSurfaceRenderer.TileToWorldPos(-11f, 9f, naturalMineY);
            if (!_hasMineWorldPos)
                _mineWorldPos = _naturalCrystalWorldPos;

            // Jazida natural de cristal 3D sempre em (-11, 9) — nunca dentro da FarmZone — para o coletor nunca mirar em solo vazio
            _naturalCrystalNodeInstance = SpawnResourceSourceProp(
                "ResourceSource_Crystals",
                TnOreCrystalNodePath,
                _naturalCrystalWorldPos,
                "resource_source_crystals",
                scaleMultiplier: 1.0f);
            if (_naturalCrystalNodeInstance != null && _hasMineWorldPos)
                _naturalCrystalNodeInstance.SetActive(false);

            // 1. Fontes naturais de Recursos 3D posicionadas FORA da FarmZone ([-6..4, -5..5]):
            //    Metais em (-9, 7) e Bio-Orgânico em (6, -8) para nunca colidir com a fazenda!
            float metalsY = renderer.GetWorldSurfaceY(grid, -9, 7);
            _metalsSourcePos = PlanetSurfaceRenderer.TileToWorldPos(-9f, 7f, metalsY);
            SpawnResourceSourceProp("ResourceSource_Metals", "Models/Props/resource_source_metals", _metalsSourcePos, "resource_source_metals", 1.38f);

            float organicsY = renderer.GetWorldSurfaceY(grid, 6, -8);
            _organicsSourcePos = PlanetSurfaceRenderer.TileToWorldPos(6f, -8f, organicsY);
            SpawnResourceSourceProp("ResourceSource_Organics", "Models/Props/resource_source_organics", _organicsSourcePos, "resource_source_organics", 1.38f);
            _syncedWorkerSignature = -1;
        }

        private void SyncCollectorsWithMineWorkers(GameSession session)
        {
            if (!_hasInitializedWorldProps) return;
            if (session == null || session.ResourceMine == null || session.ActivePlanet == null) return;
            string planetId = session.ActivePlanet.PlanetId;
            var workers = session.ResourceMine.GetWorkersOnPlanet(planetId);
            int targetCount = workers.Count > 0 ? Mathf.Min(8, workers.Count) : (session.IsActivePlanetConquered ? 3 : 0);
            int sig = ComputeWorkersSignature(workers, targetCount);
            if (sig == _syncedWorkerSignature && _collectors.Count == targetCount) return;
            _syncedWorkerSignature = sig;

            ClearVisualCollectors();
            if (targetCount <= 0) return;

            // Usa TODOS os 3 modelos 3D reais de coletores estilo Warcraft:
            // - Spider Rover (Cristais/Minerais), Hover Drone (Metais), Golem Indígena (Matéria Orgânica)
            for (int i = 0; i < targetCount; i++)
            {
                var worker = i < workers.Count ? workers[i] : null;
                int slotType = worker != null
                    ? (worker.Kind == PlanetDiscover.Core.Base.MinerKind.Being ? 2 : (i % 2))
                    : (i % 3);

                string modelPath;
                string tag;
                PlanetDiscover.Core.Base.PlanetResourceType resType;
                Vector3 srcPos;
                Vector3 srcCenter;
                Color glow;
                bool isHover = false;

                if (slotType == 0)
                {
                    modelPath = "Models/Props/collector_concept_01_spider_rover";
                    tag = $"GravityCollector_Crystals_{i}";
                    resType = PlanetDiscover.Core.Base.PlanetResourceType.Minerals;
                    srcCenter = _mineWorldPos;
                    srcPos = _mineWorldPos + new Vector3(1.25f + (i % 2) * 0.4f, 0f, -1.35f);
                    glow = new Color(0.10f, 0.92f, 1.00f);
                }
                else if (slotType == 1)
                {
                    modelPath = "Models/Props/collector_concept_02_hover_drone";
                    tag = $"GravityCollector_Metals_{i}";
                    resType = PlanetDiscover.Core.Base.PlanetResourceType.Metals;
                    srcCenter = _metalsSourcePos;
                    srcPos = _metalsSourcePos + new Vector3(0.95f, 0f, -0.85f);
                    glow = new Color(1.00f, 0.80f, 0.22f);
                    isHover = true;
                }
                else
                {
                    modelPath = "Models/Props/collector_concept_03_indigenous_golem";
                    tag = $"GravityCollector_Organics_{i}";
                    resType = PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter;
                    srcCenter = _organicsSourcePos;
                    srcPos = _organicsSourcePos + new Vector3(0.85f, 0f, 0.85f);
                    glow = new Color(0.18f, 0.92f, 0.56f);
                }

                SpawnGravityCollector(
                    worker != null ? worker.WorkerId : tag,
                    tag,
                    modelPath,
                    resType,
                    isHover,
                    srcPos,
                    srcCenter,
                    i * (CollectorFullTripDuration / Mathf.Max(1, targetCount)),
                    glow);
            }

            SetCollectorsActive(!IsAwaitingConquestLanding);
        }

        private static int ComputeWorkersSignature(IList<PlanetDiscover.Core.Base.MinerWorker> workers, int targetCount)
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + targetCount;
                if (workers != null)
                {
                    int n = Mathf.Min(workers.Count, targetCount);
                    for (int i = 0; i < n; i++)
                    {
                        var w = workers[i];
                        hash = hash * 31 + (w != null && !string.IsNullOrEmpty(w.WorkerId) ? w.WorkerId.GetHashCode() : i);
                        hash = hash * 31 + (w != null ? (int)w.Kind : 0);
                    }
                }
                return hash;
            }
        }

        private GameObject SpawnResourceSourceProp(string objName, string resourcePath, Vector3 worldPos, string buildingId, float scaleMultiplier = 1.38f)
        {
            var prefab = Resources.Load<GameObject>(resourcePath)
                      ?? Resources.Load<GameObject>(TnOreCrystalNodePath);
            if (prefab == null) return null;

            var inst = Instantiate(prefab, worldPos, Quaternion.identity, _controllerRoot);
            inst.name = "Blender_" + objName;
            inst.transform.localScale = Vector3.one * scaleMultiplier;
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, buildingId);

            var motion = inst.GetComponent<BaseBuildingMotionAndPileController>() ?? inst.AddComponent<BaseBuildingMotionAndPileController>();
            motion.BuildingId = buildingId;
            motion.BindSubMeshes();
            _spawnedResourceSources.Add(inst);
            if (Application.isPlaying)
                InteractableVisualGuard.VerifyRuntime(inst, "MothershipLanding.ResourceSource");
            return inst;
        }

        private void SpawnGravityCollector(
            string workerId,
            string collectorName,
            string modelResourcePath,
            PlanetDiscover.Core.Base.PlanetResourceType resourceType,
            bool isHoverDrone,
            Vector3 sourcePos,
            Vector3 sourceCenterPos,
            float phaseOffsetSeconds,
            Color sphereColor)
        {
            var prefab = Resources.Load<GameObject>(modelResourcePath)
                      ?? Resources.Load<GameObject>(TnCollectorRigPath)
                      ?? Resources.Load<GameObject>("Models/Props/collector_concept_01_spider_rover");
            GameObject inst;
            if (prefab != null)
            {
                inst = Instantiate(prefab, _centralHqWorldPos, Quaternion.identity, _controllerRoot);
                inst.name = "Blender_" + collectorName;
                inst.transform.localScale = Vector3.one * (isHoverDrone ? 1.05f : 1.12f);
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, collectorName);
                foreach (var col in inst.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);
            }
            else
            {
                inst = CreateProceduralFallbackObject(collectorName, _controllerRoot, GetSharedSphereMaterial(sphereColor), Vector3.one * 0.6f);
            }

            Transform chassisRoot = FindChildContains(inst.transform, "Collector_ChassisRoot");
            Transform sphere = FindChildContains(inst.transform, "Collector_DynamicMagneticSphere");
            if (sphere == null)
            {
                var podPrefab = Resources.Load<GameObject>(TnMagneticOrePodPath);
                GameObject sGo;
                if (podPrefab != null)
                {
                    sGo = Instantiate(podPrefab, chassisRoot != null ? chassisRoot : inst.transform, false);
                    sGo.name = "Collector_DynamicMagneticSphere";
                    foreach (var col in sGo.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);
                    AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(sGo, TnMagneticOrePodPath);
                }
                else
                {
                    sGo = CreateProceduralFallbackObject("Collector_DynamicMagneticSphere", chassisRoot != null ? chassisRoot : inst.transform, GetSharedSphereMaterial(sphereColor), Vector3.one);
                }
                sGo.transform.localPosition = new Vector3(0f, 0.52f, 0.65f);
                sGo.transform.localScale = Vector3.one * 0.42f;
                TintPodEmissive(sGo, sphereColor);
                sphere = sGo.transform;
            }

            // Adiciona Feixe Gravitacional (LineRenderer) em WorldSpace segurando a Esfera Magnética!
            var beamGo = new GameObject("GravityEmitterBeam");
            beamGo.transform.SetParent(inst.transform, false);
            var lr = beamGo.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.startWidth = 0.045f;
            lr.endWidth = 0.14f;
            lr.useWorldSpace = true;
            lr.sharedMaterial = GetSharedBeamMaterial(sphereColor);
            lr.startColor = sphereColor;
            lr.endColor = new Color(sphereColor.r, sphereColor.g, sphereColor.b, 0.28f);
            lr.enabled = false;

            var collector = new ActiveGravityCollector
            {
                WorkerId = workerId,
                ResourceTag = collectorName,
                ResourceType = resourceType,
                IsHoverDrone = isHoverDrone,
                RootObj = inst,
                ChassisRoot = chassisRoot,
                ChassisRestLocalPos = chassisRoot != null ? chassisRoot.localPosition : Vector3.zero,
                ChassisRestLocalRot = chassisRoot != null ? chassisRoot.localRotation : Quaternion.identity,
                MagneticSphere = sphere,
                SphereBaseScale = sphere.localScale.sqrMagnitude > 0.001f ? sphere.localScale : Vector3.one * 0.42f,
                GravityBeam = lr,
                SourceWorldPos = sourcePos,
                SourceCenterWorldPos = sourceCenterPos,
                PhaseTimeOffset = phaseOffsetSeconds,
                SphereGlowColor = sphereColor,
                LastWorldPos = _centralHqWorldPos,
                WalkCycleRadians = phaseOffsetSeconds * 2.1f,
                LastCompletedDeliveries = Mathf.FloorToInt(phaseOffsetSeconds / CollectorFullTripDuration),
                RouteClock = phaseOffsetSeconds,
            };

            // Vincula as 4 patas articuladas (Ombro + Joelho) em padrão diagonal aracnídeo (FL+RR vs FR+RL)
            TryBindLegRig(inst.transform, collector.Legs, "FL", -1f, 0f);
            TryBindLegRig(inst.transform, collector.Legs, "FR",  1f, Mathf.PI);
            TryBindLegRig(inst.transform, collector.Legs, "RL", -1f, Mathf.PI);
            TryBindLegRig(inst.transform, collector.Legs, "RR",  1f, 0f);

            _collectors.Add(collector);
        }

        private static void TryBindLegRig(Transform root, List<CollectorLegRig> targetList, string legId, float sideSign, float phaseOffset)
        {
            Transform hip = FindChildContains(root, $"Collector_Leg_{legId}_Hip");
            Transform knee = FindChildContains(root, $"Collector_Leg_{legId}_Knee");
            if (hip == null) return;

            targetList.Add(new CollectorLegRig
            {
                Hip = hip,
                Knee = knee,
                HipRestRot = hip.localRotation,
                KneeRestRot = knee != null ? knee.localRotation : Quaternion.identity,
                SideSign = sideSign,
                PhaseOffset = phaseOffset
            });
        }

        private void EnsureConquestObjectsSpawned()
        {
            if (_controllerRoot == null) EnsureRoot(transform);

            if (_dropletFlightInstance == null)
            {
                var dropletPrefab = Resources.Load<GameObject>("Models/Buildings/mothership_droplet_flight");
                if (dropletPrefab != null)
                {
                    _dropletFlightInstance = Instantiate(dropletPrefab, TargetLandingWorldPos, Quaternion.identity, _controllerRoot);
                    _dropletFlightInstance.name = "Blender_MothershipDropletFlight";
                    _dropletFlightInstance.transform.localScale = Vector3.one * 1.85f;
                    AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(_dropletFlightInstance, "mothership_droplet_flight");
                    _dropletGravityRing = FindChildContains(_dropletFlightInstance.transform, "Mothership_DynamicGravityRing");
                    _dropletRenderers.Clear();
                    _dropletRenderers.AddRange(_dropletFlightInstance.GetComponentsInChildren<Renderer>(true));
                    _dropletFlightInstance.SetActive(false);
                }
            }

            if (_landedHQInstance == null)
            {
                var hqPrefab = Resources.Load<GameObject>("Models/Stage01Props/base_sovereign_citadel");
                if (hqPrefab != null)
                {
                    _landedHQInstance = Instantiate(hqPrefab, TargetLandingWorldPos, Quaternion.identity, _controllerRoot);
                    _landedHQInstance.name = "Blender_MothershipLandedHQ";
                    _landedHQInstance.transform.localScale = Vector3.one * 1.08f;
                    AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(_landedHQInstance, "base_sovereign_citadel");
                    _hqRenderers.Clear();
                    _hqRenderers.AddRange(_landedHQInstance.GetComponentsInChildren<Renderer>(true));
                    if (Application.isPlaying)
                        InteractableVisualGuard.VerifyRuntime(_landedHQInstance, "MothershipLanding.LandedHQ");
                    _landedHQInstance.SetActive(false);
                }
            }

            if (_landingTargetBeacon == null)
            {
                var beaconPrefab = Resources.Load<GameObject>(TnColonyBeaconPath);
                if (beaconPrefab != null)
                {
                    _landingTargetBeacon = Instantiate(beaconPrefab, _controllerRoot, false);
                    _landingTargetBeacon.name = "Blender_MothershipLandingRingBeacon";
                    foreach (var col in _landingTargetBeacon.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);
                    _landingBeaconBaseScale = Vector3.one;
                    _landingTargetBeacon.transform.localScale = _landingBeaconBaseScale;
                    AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(_landingTargetBeacon, TnColonyBeaconPath);
                }
                else
                {
                    var beaconMat = CreateOwnedTransparentMaterial(new Color(0.10f, 0.92f, 1.0f, 0.42f), _ownedConquestMaterials);
                    _landingBeaconBaseScale = new Vector3(3.4f, 0.18f, 3.4f);
                    _landingTargetBeacon = CreateProceduralFallbackObject("MothershipLandingRingBeacon", _controllerRoot, beaconMat, _landingBeaconBaseScale);
                }
                _landingTargetBeacon.SetActive(false);
            }

            if (_coloredSmokeVfx == null)
            {
                CreateColoredSmokeAndLightningRig();
            }
        }

        private void CreateColoredSmokeAndLightningRig()
        {
            var vfxGo = new GameObject("MothershipConquestSmokeVFX");
            vfxGo.transform.SetParent(_controllerRoot, false);
            _coloredSmokeVfx = vfxGo.AddComponent<ParticleSystem>();

            var main = _coloredSmokeVfx.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            main.maxParticles = 180;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.12f, 0.92f, 1.00f, 0.65f),
                new Color(0.85f, 0.35f, 1.00f, 0.60f));

            var emission = _coloredSmokeVfx.emission;
            emission.rateOverTime = 0f;

            var shape = _coloredSmokeVfx.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 2.1f;

            var colOverLife = _coloredSmokeVfx.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.10f, 0.95f, 1.00f), 0.0f),
                    new GradientColorKey(new Color(0.78f, 0.28f, 1.00f), 0.45f),
                    new GradientColorKey(new Color(1.00f, 0.80f, 0.25f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.75f, 0.20f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = vfxGo.GetComponent<ParticleSystemRenderer>();
            var pMat = CreateOwnedTransparentMaterial(Color.white, _ownedConquestMaterials);
            pMat.mainTexture = GetOrCreateSoftSmokeTexture();
            if (pMat.HasProperty("_BaseMap")) pMat.SetTexture("_BaseMap", pMat.mainTexture);
            psr.sharedMaterial = pMat;

            var lightGo = new GameObject("MothershipLightningFlash");
            lightGo.transform.SetParent(vfxGo.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            _lightningFlashLight = lightGo.AddComponent<Light>();
            _lightningFlashLight.type = LightType.Point;
            _lightningFlashLight.range = 14f;
            _lightningFlashLight.intensity = 0f;
            _lightningFlashLight.enabled = false;

            // 6 Raios Elétricos Coloridos (LineRenderers) que rasgam a fumaça durante a transformação!
            _lightningBolts.Clear();
            Color[] boltColors =
            {
                new Color(0.15f, 0.96f, 1.00f, 0.95f),
                new Color(1.00f, 0.84f, 0.28f, 0.95f),
                new Color(0.86f, 0.35f, 1.00f, 0.95f),
                new Color(0.15f, 0.96f, 1.00f, 0.95f),
                new Color(1.00f, 0.84f, 0.28f, 0.95f),
                new Color(0.95f, 0.98f, 1.00f, 0.95f)
            };
            for (int i = 0; i < 6; i++)
            {
                var bGo = new GameObject($"ConquestLightningBolt_{i}");
                bGo.transform.SetParent(vfxGo.transform, false);
                var lr = bGo.AddComponent<LineRenderer>();
                lr.positionCount = 7;
                lr.startWidth = 0.14f;
                lr.endWidth = 0.03f;
                lr.useWorldSpace = true;
                var bMat = CreateOwnedTransparentMaterial(boltColors[i], _ownedConquestMaterials);
                lr.sharedMaterial = bMat;
                lr.startColor = Color.white;
                lr.endColor = boltColors[i];
                lr.enabled = false;
                _lightningBolts.Add(lr);
            }
        }

        private static Texture2D GetOrCreateSoftSmokeTexture()
        {
            if (_softSmokeTexture != null) return _softSmokeTexture;
            const int sz = 64;
            _softSmokeTexture = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x / (float)(sz - 1)) * 2f - 1f;
                    float ny = (y / (float)(sz - 1)) * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    _softSmokeTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            _softSmokeTexture.Apply();
            return _softSmokeTexture;
        }

        /// <summary>
        /// Avalia matematicamente a transição de pouso, fumaça colorida com raios e fade-in suave
        /// do Quartel General saindo da fumaça (100% testável em EditMode!).
        /// </summary>
        public static void EvaluateConquestTransition(
            MothershipConquestStage stage,
            float stageElapsed,
            out MothershipConquestStage nextStage,
            out float currentAltitudeOffset,
            out float flightAlpha,
            out float hqFadeInAlpha,
            out float smokeAndLightningPower)
        {
            nextStage = stage;
            if (stage == MothershipConquestStage.HoveringSelectingTile)
            {
                currentAltitudeOffset = 3.8f + Mathf.Sin(stageElapsed * 2.2f) * 0.35f;
                flightAlpha = 1.0f;
                hqFadeInAlpha = 0.0f;
                smokeAndLightningPower = 0.0f;
                return;
            }

            if (stage == MothershipConquestStage.DescendingTouchdown)
            {
                float u = Mathf.Clamp01(stageElapsed / DescentDuration);
                currentAltitudeOffset = Mathf.Lerp(3.8f, 0.0f, Mathf.SmoothStep(0f, 1f, u));
                flightAlpha = 1.0f;
                hqFadeInAlpha = 0.0f;
                smokeAndLightningPower = u * 0.45f;
                if (stageElapsed >= DescentDuration)
                    nextStage = MothershipConquestStage.SmokeLightningMetamorphosis;
                return;
            }

            if (stage == MothershipConquestStage.SmokeLightningMetamorphosis)
            {
                currentAltitudeOffset = 0.0f;
                float u = Mathf.Clamp01(stageElapsed / MetamorphosisFadeDuration);
                flightAlpha = Mathf.Clamp01(1.0f - (u / 0.55f));
                hqFadeInAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.15f) / 0.85f));
                smokeAndLightningPower = Mathf.Sin(u * Mathf.PI);
                if (stageElapsed >= MetamorphosisFadeDuration)
                    nextStage = MothershipConquestStage.LandedHeadquartersActive;
                return;
            }

            currentAltitudeOffset = 0.0f;
            flightAlpha = 0.0f;
            hqFadeInAlpha = 1.0f;
            smokeAndLightningPower = 0.0f;
        }

        /// <summary>
        /// Calcula a posição mundial, rotação, estado da Esfera Magnética Antigravidade e entregas
        /// de um Coletor que viaja entre o Quartel General Central (`hqPos`) e a Fonte de Recurso (`sourcePos`).
        /// </summary>
        public static void EvaluateGravityCollectorRoute(
            Vector3 hqPos,
            Vector3 sourcePos,
            float elapsedSeconds,
            out GravityCollectorPhase phase,
            out Vector3 collectorWorldPos,
            out bool isMagneticSphereActive,
            out float magneticSphereScale,
            out int completedResourceDeliveries)
        {
            if (elapsedSeconds < 0f) elapsedSeconds = 0f;
            completedResourceDeliveries = Mathf.FloorToInt(elapsedSeconds / CollectorFullTripDuration);
            float t = (elapsedSeconds % CollectorFullTripDuration) / CollectorFullTripDuration;

            if (t < 0.30f)
            {
                phase = GravityCollectorPhase.TravelToSourceEmpty;
                float u = Mathf.SmoothStep(0f, 1f, t / 0.30f);
                collectorWorldPos = Vector3.Lerp(hqPos, sourcePos, u);
                isMagneticSphereActive = false;
                magneticSphereScale = 0.0f;
            }
            else if (t < 0.50f)
            {
                phase = GravityCollectorPhase.ExtractingWithGravityBeam;
                collectorWorldPos = sourcePos;
                isMagneticSphereActive = true;
                float u = Mathf.Clamp01((t - 0.30f) / 0.20f);
                magneticSphereScale = Mathf.SmoothStep(0.15f, 1.0f, u);
            }
            else if (t < 0.85f)
            {
                phase = GravityCollectorPhase.ReturnToHeadquartersWithSphere;
                float u = Mathf.SmoothStep(0f, 1f, (t - 0.50f) / 0.35f);
                collectorWorldPos = Vector3.Lerp(sourcePos, hqPos, u);
                isMagneticSphereActive = true;
                magneticSphereScale = 1.0f + Mathf.Sin(elapsedSeconds * 6.0f) * 0.06f;
            }
            else
            {
                phase = GravityCollectorPhase.DeliverSphereToHQ;
                collectorWorldPos = hqPos;
                float u = Mathf.Clamp01((t - 0.85f) / 0.15f);
                isMagneticSphereActive = (u < 0.85f);
                magneticSphereScale = Mathf.Lerp(1.0f, 0.0f, u);
            }
        }

        public void StepConquest(float dt)
        {
            if (dt <= 0f) return;
            _stageTimer += dt;

            EvaluateConquestTransition(
                CurrentStage,
                _stageTimer,
                out var nextStage,
                out float altOff,
                out float fAlpha,
                out float hqAlpha,
                out float fxPower);

            FlightModelAlpha = fAlpha;
            LandedHQAlpha = hqAlpha;
            SmokeAndLightningIntensity = fxPower;

            if (nextStage != CurrentStage)
            {
                CurrentStage = nextStage;
                _stageTimer = 0f;
                if (CurrentStage == MothershipConquestStage.LandedHeadquartersActive)
                {
                    // Atualiza o centro do Quartel General para onde a Nave-Mãe acabou de pousar!
                    _centralHqWorldPos = TargetLandingWorldPos;
                    IsAwaitingConquestLanding = false;
                    SetCollectorsActive(true);
                    OnLandingMetamorphosisCompleted?.Invoke(_centralHqWorldPos);
                }
            }

            if (_dropletFlightInstance != null)
            {
                bool showDroplet = FlightModelAlpha > 0.01f;
                _dropletFlightInstance.SetActive(showDroplet);
                if (showDroplet)
                {
                    _dropletFlightInstance.transform.position = TargetLandingWorldPos + new Vector3(0f, altOff, 0f);
                    _dropletFlightInstance.transform.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.85f, FlightModelAlpha);
                    _dropletFlightInstance.transform.Rotate(0f, 22f * dt, 0f, Space.Self);
                    if (_dropletGravityRing != null)
                        _dropletGravityRing.Rotate(0f, 95f * dt, 0f, Space.Self);
                }
            }

            if (_landingTargetBeacon != null && _landingTargetBeacon.activeSelf)
            {
                float pulse = 1.0f + Mathf.Sin(_stageTimer * 5.0f) * 0.08f;
                _landingTargetBeacon.transform.localScale = _landingBeaconBaseScale * pulse;
                _landingTargetBeacon.transform.Rotate(0f, 24f * dt, 0f, Space.Self);
            }

            if (_landedHQInstance != null)
            {
                bool showConquestHq = CurrentStage == MothershipConquestStage.SmokeLightningMetamorphosis
                                   || (CurrentStage == MothershipConquestStage.LandedHeadquartersActive && !IsAwaitingConquestLanding && _boundGridBaseHub != null && !_boundGridBaseHub.activeSelf);
                _landedHQInstance.SetActive(showConquestHq && LandedHQAlpha > 0.01f);
                if (_landedHQInstance.activeSelf)
                {
                    _landedHQInstance.transform.position = TargetLandingWorldPos + new Vector3(0f, Mathf.Lerp(-0.35f, 0f, LandedHQAlpha), 0f);
                    // Escala final 1.08f exatamente igual ao base_sovereign_citadel do grid (evita salto de escala!)
                    _landedHQInstance.transform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1.08f, LandedHQAlpha);
                    ApplyFadeEmissionBoost(_hqRenderers, LandedHQAlpha);
                }
            }

            if (_coloredSmokeVfx != null)
            {
                _coloredSmokeVfx.transform.position = TargetLandingWorldPos + new Vector3(0f, 0.35f, 0f);
                var em = _coloredSmokeVfx.emission;
                em.rateOverTime = SmokeAndLightningIntensity > 0.05f ? (SmokeAndLightningIntensity * 95f) : 0f;
                if (SmokeAndLightningIntensity > 0.05f && !_coloredSmokeVfx.isPlaying)
                    _coloredSmokeVfx.Play();
            }

            if (_lightningFlashLight != null)
            {
                bool activeFx = SmokeAndLightningIntensity > 0.05f;
                _lightningFlashLight.enabled = activeFx;
                if (activeFx)
                {
                    float flicker = 0.75f + Mathf.PerlinNoise(_stageTimer * 18f, 0f) * 0.65f;
                    _lightningFlashLight.intensity = SmokeAndLightningIntensity * 7.5f * flicker;
                    _lightningFlashLight.color = Color.Lerp(new Color(0.1f, 0.92f, 1.0f), new Color(0.95f, 0.72f, 0.25f), Mathf.PingPong(_stageTimer * 4f, 1f));
                }
            }

            // Atualiza os 6 raios de plasma saindo da fumaça
            for (int i = 0; i < _lightningBolts.Count; i++)
            {
                var lr = _lightningBolts[i];
                bool showBolt = SmokeAndLightningIntensity > 0.12f && (Mathf.PerlinNoise(_stageTimer * 24f, i * 3.7f) > 0.32f);
                lr.enabled = showBolt;
                if (!showBolt) continue;

                float ang = (i / (float)_lightningBolts.Count) * Mathf.PI * 2f + _stageTimer * 1.4f;
                Vector3 start = TargetLandingWorldPos + new Vector3(0f, 0.6f, 0f);
                Vector3 end = TargetLandingWorldPos + new Vector3(Mathf.Cos(ang) * 2.8f, 3.6f, Mathf.Sin(ang) * 2.8f);
                for (int p = 0; p < lr.positionCount; p++)
                {
                    float u = p / (float)(lr.positionCount - 1);
                    Vector3 pt = Vector3.Lerp(start, end, u);
                    if (p > 0 && p < lr.positionCount - 1)
                    {
                        pt.x += (Mathf.PerlinNoise(_stageTimer * 35f + p, i) - 0.5f) * 0.85f;
                        pt.z += (Mathf.PerlinNoise(i, _stageTimer * 35f + p) - 0.5f) * 0.85f;
                    }
                    lr.SetPosition(p, pt);
                }
            }
        }

        private void ApplyFadeEmissionBoost(List<Renderer> renderers, float alpha)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            float glow = (1f - alpha) * 1.8f;
            Color emCol = new Color(0.12f * glow, 0.90f * glow, 1.00f * glow);
            for (int i = 0; i < renderers.Count; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_EmissionColor", emCol);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void StepGravityCollectors(GameSession session, PlanetSurfaceRenderer surfaceRenderer, float dt)
        {
            if (IsAwaitingConquestLanding)
            {
                SetCollectorsActive(false);
                return;
            }
            if (dt <= 0f || _collectors.Count == 0) return;
            _collectorClock += dt;

            var grid = session != null ? session.ActiveGrid : null;
            float speedBonus = session != null ? Mathf.Clamp(session.HeroHarvestSpeedMultiplier, 1f, 2.2f) : 1f;

            for (int i = 0; i < _collectors.Count; i++)
            {
                var c = _collectors[i];
                if (c.RootObj == null) continue;

                Vector3 hqDeliveryPos = _centralHqWorldPos + new Vector3(Mathf.Cos(i * 2.1f) * 1.75f, 0f, Mathf.Sin(i * 2.1f) * 1.75f);
                // Ajusta a cadência da viagem proporcional à distância real (velocidade linear consistente ~3.4 m/s!)
                float routeDist = Mathf.Max(4f, Vector3.Distance(
                    new Vector3(hqDeliveryPos.x, 0f, hqDeliveryPos.z),
                    new Vector3(c.SourceWorldPos.x, 0f, c.SourceWorldPos.z)));
                float normalizedRate = Mathf.Clamp((14f / routeDist) * speedBonus, 0.45f, 1.85f);
                c.RouteClock += dt * normalizedRate;

                EvaluateGravityCollectorRoute(
                    hqDeliveryPos,
                    c.SourceWorldPos,
                    c.RouteClock,
                    out var phase,
                    out var pos,
                    out bool sphereActive,
                    out float sphereScale,
                    out int completedDeliveries);

                // Desvio suave de obstáculos (prédios ou água no meio do trajeto) com arco lateral determinístico
                if (grid != null && (phase == GravityCollectorPhase.TravelToSourceEmpty || phase == GravityCollectorPhase.ReturnToHeadquartersWithSphere))
                {
                    int checkTx = Mathf.RoundToInt(pos.x / PlanetSurfaceRenderer.TileScale);
                    int checkTz = Mathf.RoundToInt(pos.z / PlanetSurfaceRenderer.TileScale);
                    var tile = grid.PeekTile(checkTx, checkTz);
                    bool blocked = tile.Ground == GroundType.Water || tile.Ground == GroundType.LavaCrust
                                || (tile.Structure != null && tile.Structure.BuildingId != "base_hub" && tile.Structure.BuildingId != "planetary_mine");
                    if (blocked)
                    {
                        Vector3 routeDir = (c.SourceWorldPos - hqDeliveryPos);
                        routeDir.y = 0f;
                        if (routeDir.sqrMagnitude > 0.01f)
                        {
                            Vector3 perp = Vector3.Cross(Vector3.up, routeDir.normalized) * ((i % 2 == 0) ? 1f : -1f);
                            pos += perp * (PlanetSurfaceRenderer.TileScale * 1.65f);
                        }
                    }
                }

                // Quando inicia a extração na mina, drena 1 unidade visual da pirâmide de minério!
                if (phase == GravityCollectorPhase.ExtractingWithGravityBeam && !c.HasExtractedCurrentTrip)
                {
                    c.HasExtractedCurrentTrip = true;
                    if (c.ResourceType == PlanetDiscover.Core.Base.PlanetResourceType.Minerals && _boundMineMotion != null)
                        _boundMineMotion.ConsumeOneOreUnit();
                }

                // ENTREGA REAL ESTILO WARCRAFT: cada viagem concluída deposita recursos reais no GameSession!
                // Verifica capacidade da mochila antes para evitar spam de aviso de sobrecarga a cada 3s quando cheia!
                if (completedDeliveries > c.LastCompletedDeliveries)
                {
                    int deltaDeliveries = completedDeliveries - c.LastCompletedDeliveries;
                    c.LastCompletedDeliveries = completedDeliveries;
                    c.HasExtractedCurrentTrip = false;
                    if (session != null && session.IsActivePlanetConquered)
                    {
                        int baseAmount = 2 * deltaDeliveries;
                        if (CanInventoryAcceptHarvesterDelivery(session, c.ResourceType, baseAmount))
                        {
                            int deposited = session.RecordHarvesterDeliveryForActivePlanet(c.ResourceType, baseAmount);
                            TotalResourcesDeliveredThisSession += deposited;
                        }
                        else if (Time.unscaledTime - _lastBagFullLogTime > 60f)
                        {
                            _lastBagFullLogTime = Time.unscaledTime;
                            Debug.Log("[TerraNova] Mochila cheia/sobrecarregada: entregas dos coletores pausadas até liberar espaço.");
                        }
                    }
                }

                // Ancora suavemente no solo real do planeta (Hover Drone paira 0.72m acima em deriva suave)
                if (surfaceRenderer != null && grid != null)
                {
                    float fx = pos.x / PlanetSurfaceRenderer.TileScale;
                    float fz = pos.z / PlanetSurfaceRenderer.TileScale;
                    pos.y = surfaceRenderer.SampleLiveSurfaceY(grid, fx, fz);
                }
                if (c.IsHoverDrone)
                {
                    pos.y += 0.72f + Mathf.Sin(_collectorClock * 0.85f + i) * 0.030f;
                }
                c.RootObj.transform.position = pos;

                // Calcula velocidade real no plano XZ para cadência natural das patas
                Vector3 delta = pos - c.LastWorldPos;
                delta.y = 0f;
                float planarDist = delta.magnitude;
                float planarSpeed = planarDist / Mathf.Max(0.0001f, dt);
                bool isMoving = (phase == GravityCollectorPhase.TravelToSourceEmpty || phase == GravityCollectorPhase.ReturnToHeadquartersWithSphere)
                             && planarSpeed > 0.08f;

                Vector3 aimDir = Vector3.zero;
                if (isMoving) aimDir = delta;
                else if (phase == GravityCollectorPhase.ExtractingWithGravityBeam) aimDir = c.SourceCenterWorldPos - pos;
                else if (phase == GravityCollectorPhase.DeliverSphereToHQ) aimDir = _centralHqWorldPos - pos;
                aimDir.y = 0f;

                if (aimDir.sqrMagnitude > 0.0001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(aimDir.normalized, Vector3.up);
                    c.RootObj.transform.rotation = Quaternion.Slerp(c.RootObj.transform.rotation, targetRot, Mathf.Clamp01(dt * 9.5f));
                }
                c.LastWorldPos = pos;

                if (isMoving)
                    c.WalkCycleRadians += Mathf.Clamp(planarSpeed, 0.8f, 6.0f) * dt * 4.4f;

                if (c.ChassisRoot != null)
                {
                    float targetSuspensionY;
                    float targetPitchDeg;
                    float targetRollDeg;
                    float chassisBlend;

                    if (c.IsHoverDrone)
                    {
                        targetSuspensionY = phase == GravityCollectorPhase.ExtractingWithGravityBeam ? -0.012f : 0f;
                        targetPitchDeg = isMoving
                            ? 1.2f
                            : (phase == GravityCollectorPhase.ExtractingWithGravityBeam ? 1.8f : 0f);
                        targetRollDeg = isMoving ? Mathf.Sin(_collectorClock * 0.65f + i) * 0.6f : 0f;
                        chassisBlend = 1f - Mathf.Exp(-3.5f * dt);
                    }
                    else
                    {
                        targetSuspensionY = isMoving
                            ? -Mathf.Abs(Mathf.Sin(c.WalkCycleRadians)) * 0.025f
                            : (phase == GravityCollectorPhase.ExtractingWithGravityBeam ? -0.045f : 0f);
                        targetPitchDeg = isMoving
                            ? 3.5f
                            : (phase == GravityCollectorPhase.ExtractingWithGravityBeam ? 5.0f : 0f);
                        targetRollDeg = isMoving ? Mathf.Sin(c.WalkCycleRadians) * 2.2f : 0f;
                        chassisBlend = Mathf.Clamp01(dt * 12f);
                    }

                    Vector3 targetLocalPos = c.ChassisRestLocalPos + new Vector3(0f, targetSuspensionY, 0f);
                    Quaternion targetLocalRot = c.ChassisRestLocalRot * Quaternion.Euler(targetPitchDeg, 0f, targetRollDeg);
                    c.ChassisRoot.localPosition = Vector3.Lerp(c.ChassisRoot.localPosition, targetLocalPos, chassisBlend);
                    c.ChassisRoot.localRotation = Quaternion.Slerp(c.ChassisRoot.localRotation, targetLocalRot, chassisBlend);
                }

                for (int l = 0; l < c.Legs.Count; l++)
                {
                    var leg = c.Legs[l];
                    if (leg.Hip == null) continue;

                    if (isMoving)
                    {
                        float legPhase = c.WalkCycleRadians + leg.PhaseOffset;
                        float swing = Mathf.Max(0f, Mathf.Sin(legPhase));
                        float stride = Mathf.Cos(legPhase);
                        float hipYawDeg = stride * 18f * leg.SideSign;
                        float hipLiftDeg = swing * 16f * leg.SideSign;
                        Quaternion hipTarget = leg.HipRestRot * Quaternion.Euler(0f, hipYawDeg, hipLiftDeg);
                        leg.Hip.localRotation = Quaternion.Slerp(leg.Hip.localRotation, hipTarget, Mathf.Clamp01(dt * 18f));

                        if (leg.Knee != null)
                        {
                            float kneeBendDeg = -swing * 22f * leg.SideSign;
                            Quaternion kneeTarget = leg.KneeRestRot * Quaternion.Euler(0f, 0f, kneeBendDeg);
                            leg.Knee.localRotation = Quaternion.Slerp(leg.Knee.localRotation, kneeTarget, Mathf.Clamp01(dt * 18f));
                        }
                    }
                    else
                    {
                        leg.Hip.localRotation = Quaternion.Slerp(leg.Hip.localRotation, leg.HipRestRot, Mathf.Clamp01(dt * 10f));
                        if (leg.Knee != null)
                            leg.Knee.localRotation = Quaternion.Slerp(leg.Knee.localRotation, leg.KneeRestRot, Mathf.Clamp01(dt * 10f));
                    }
                }

                // Preserva a escala nativa da esfera magnética (nunca infla para 1.0 bruto!)
                if (c.MagneticSphere != null)
                {
                    c.MagneticSphere.gameObject.SetActive(sphereActive && sphereScale > 0.02f);
                    if (c.MagneticSphere.gameObject.activeSelf)
                    {
                        c.MagneticSphere.localScale = c.SphereBaseScale * sphereScale;
                        c.MagneticSphere.Rotate(42f * dt, 110f * dt, 28f * dt, Space.Self);
                    }
                }

                // Feixe Gravitacional: aponta PARA A JAZIDA durante extração e para a Esfera/QG no transporte/entrega!
                if (c.GravityBeam != null)
                {
                    c.GravityBeam.enabled = sphereActive && sphereScale > 0.05f;
                    if (c.GravityBeam.enabled && c.MagneticSphere != null)
                    {
                        Transform emitterOrigin = c.ChassisRoot != null ? c.ChassisRoot : c.RootObj.transform;
                        Vector3 beamStart = emitterOrigin.TransformPoint(new Vector3(0f, 0.25f, 0.72f));
                        Vector3 beamEnd = phase == GravityCollectorPhase.ExtractingWithGravityBeam
                            ? (c.SourceCenterWorldPos + new Vector3(0f, 0.65f, 0f))
                            : (phase == GravityCollectorPhase.DeliverSphereToHQ
                                ? (_centralHqWorldPos + new Vector3(0f, 1.15f, 0f))
                                : c.MagneticSphere.position);
                        c.GravityBeam.SetPosition(0, beamStart);
                        c.GravityBeam.SetPosition(1, beamEnd);
                    }
                }
            }
        }

        private static bool CanInventoryAcceptHarvesterDelivery(
            GameSession session,
            PlanetDiscover.Core.Base.PlanetResourceType resourceType,
            int baseAmount)
        {
            if (session == null || session.Inventory == null) return true;
            var inv = session.Inventory;
            inv.EnsureGridSynchronized();

            int mineLevel = 1;
            if (session.ResourceMine != null && session.ActivePlanet != null)
            {
                var mine = session.ResourceMine.GetOrCreateMine(session.ActivePlanet.PlanetId);
                if (mine != null) mineLevel = Mathf.Max(1, mine.MineLevel);
            }
            int scaled = Mathf.Max(1, baseAmount + Mathf.Max(0, mineLevel - 1));
            string itemId = PlanetDiscover.Core.Base.ResourceMineSystem.GetResourceItemId(resourceType);
            var def = PlanetDiscover.Core.Items.ItemCatalog.Get(itemId);
            if (def == null) return false;

            float addWeight = Mathf.Max(0f, def.Weight) * scaled;
            if (inv.CurrentWeight + addWeight > inv.MaxWeight + 0.0001f)
                return false;

            int maxStack = Mathf.Max(1, def.MaxStack);
            int mergeRoom = 0;
            if (inv.Stacks != null)
            {
                for (int i = 0; i < inv.Stacks.Count; i++)
                {
                    var st = inv.Stacks[i];
                    if (st != null
                        && st.ItemId == itemId
                        && st.Quality == PlanetDiscover.Core.Items.ItemQuality.Normal
                        && st.Quantity < maxStack)
                    {
                        mergeRoom += (maxStack - st.Quantity);
                        if (mergeRoom >= scaled)
                            return true;
                    }
                }
            }

            int remaining = scaled - mergeRoom;
            if (remaining <= 0)
                return true;

            int stacksNeeded = (remaining + maxStack - 1) / maxStack;
            int stackCount = inv.Stacks != null ? inv.Stacks.Count : 0;
            if (stackCount + stacksNeeded > inv.MaxSlots)
                return false;

            int gw = Mathf.Max(1, def.GridWidth);
            int gh = Mathf.Max(1, def.GridHeight);
            if (stacksNeeded == 1)
                return inv.TryFindOpenCell(gw, gh, out _, out _);

            int cols = Mathf.Max(1, PlanetDiscover.Core.Items.InventorySystem.GridColumns);
            int rows = Mathf.Max(1, PlanetDiscover.Core.Items.InventorySystem.GridRows);
            var occupied = new bool[cols, rows];
            if (inv.GridPlacements != null)
            {
                for (int i = 0; i < inv.GridPlacements.Count; i++)
                {
                    var p = inv.GridPlacements[i];
                    if (p == null || p.Quantity <= 0) continue;
                    int pw = Mathf.Max(1, p.Width);
                    int ph = Mathf.Max(1, p.Height);
                    for (int dy = 0; dy < ph; dy++)
                    {
                        int py = p.GridY + dy;
                        if (py < 0 || py >= rows) continue;
                        for (int dx = 0; dx < pw; dx++)
                        {
                            int px = p.GridX + dx;
                            if (px < 0 || px >= cols) continue;
                            occupied[px, py] = true;
                        }
                    }
                }
            }

            for (int s = 0; s < stacksNeeded; s++)
            {
                bool placed = false;
                for (int gy = 0; gy <= rows - gh && !placed; gy++)
                {
                    for (int gx = 0; gx <= cols - gw && !placed; gx++)
                    {
                        bool fits = true;
                        for (int dy = 0; dy < gh && fits; dy++)
                        {
                            for (int dx = 0; dx < gw; dx++)
                            {
                                if (occupied[gx + dx, gy + dy])
                                {
                                    fits = false;
                                    break;
                                }
                            }
                        }
                        if (!fits) continue;
                        for (int dy = 0; dy < gh; dy++)
                            for (int dx = 0; dx < gw; dx++)
                                occupied[gx + dx, gy + dy] = true;
                        placed = true;
                    }
                }
                if (!placed)
                    return false;
            }

            return true;
        }

        private Material GetSharedSphereMaterial(Color sphereColor)
        {
            string key = $"sp_{sphereColor.r:F2}_{sphereColor.g:F2}_{sphereColor.b:F2}";
            if (_sharedSphereMaterials.TryGetValue(key, out var cached) && cached != null)
                return cached;
            var tmpl = Resources.Load<Material>("HD2D_PBRNormalTemplate") ?? Resources.Load<Material>("HD2D_LitTemplate");
            Material mat;
            if (tmpl != null && !InteractableVisualGuard.IsErrorShader(tmpl.shader))
            {
                mat = new Material(tmpl);
            }
            else
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
                mat = new Material(sh);
            }
            mat.color = sphereColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", sphereColor);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", sphereColor * 1.4f);
            }
            mat.enableInstancing = true;
            _sharedSphereMaterials[key] = mat;
            _ownedCollectorMaterials.Add(mat);
            return mat;
        }

        private Material GetSharedBeamMaterial(Color beamColor)
        {
            string key = $"bm_{beamColor.r:F2}_{beamColor.g:F2}_{beamColor.b:F2}";
            if (_sharedBeamMaterials.TryGetValue(key, out var cached) && cached != null)
                return cached;
            var mat = CreateOwnedTransparentMaterial(beamColor, _ownedCollectorMaterials);
            _sharedBeamMaterials[key] = mat;
            return mat;
        }

        private static Material CreateOwnedTransparentMaterial(Color color, List<Material> ownerList)
        {
            var tmpl = Resources.Load<Material>("HD2D_TransparentTemplate");
            Material mat;
            if (tmpl != null && !InteractableVisualGuard.IsErrorShader(tmpl.shader))
            {
                mat = new Material(tmpl);
            }
            else
            {
                var sh = Shader.Find("Sprites/Default")
                      ?? Shader.Find("Universal Render Pipeline/Unlit")
                      ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
                mat = new Material(sh);
            }
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            ownerList?.Add(mat);
            return mat;
        }

        private void TintPodEmissive(GameObject podRoot, Color glow)
        {
            if (podRoot == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (var r in podRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_EmissionColor", glow * 1.35f);
                r.SetPropertyBlock(_mpb);
            }
        }

        private GameObject CreateProceduralFallbackObject(string name, Transform parent, Material mat, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetProceduralOctahedronMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        private Mesh GetProceduralOctahedronMesh()
        {
            if (_proceduralFallbackMesh != null) return _proceduralFallbackMesh;
            var m = new Mesh { name = "CollectorProceduralPodMesh" };
            m.vertices = new[]
            {
                new Vector3(0f,  0.5f, 0f),
                new Vector3(0.5f, 0f, 0f),
                new Vector3(0f, 0f,  0.5f),
                new Vector3(-0.5f, 0f, 0f),
                new Vector3(0f, 0f, -0.5f),
                new Vector3(0f, -0.5f, 0f)
            };
            m.triangles = new[]
            {
                0, 2, 1,  0, 3, 2,  0, 4, 3,  0, 1, 4,
                5, 1, 2,  5, 2, 3,  5, 3, 4,  5, 4, 1
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _proceduralFallbackMesh = m;
            return m;
        }

        private void OnDestroy()
        {
            ClearVisualCollectors();
            for (int i = 0; i < _ownedConquestMaterials.Count; i++)
                SafeDestroy(_ownedConquestMaterials[i]);
            _ownedConquestMaterials.Clear();
            SafeDestroy(_proceduralFallbackMesh);
            _proceduralFallbackMesh = null;
        }

        private static Transform FindChildContains(Transform root, string token)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return t;
            }
            return null;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
