using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    public class PlanetMarkerTag : MonoBehaviour
    {
        public string PlanetId;
    }

    /// <summary>
    /// As 5 fases de Zoom-Out do Mapa Cósmico hierárquico:
    /// 1) Sistema Solar Local (planetas girando em órbitas Keplerianas reais em torno do Sol Local)
    /// 2) Sistemas Solares Vizinhos (cada um com seu Sol + planetas, girando em torno do Grande Sol Galáctico)
    /// 3) Aglomerado de Galáxias (Grandes Sóis Galácticos e braços espirais girando em torno do Sol Central do Aglomerado)
    /// 4) Visão do Quadrante Universal Atual (múltiplos aglomerados de galáxias no quadrante explorável)
    /// 5) Visão do Universo Completo (tudo oculto na vastidão escura — apenas a luz distante do Grande Sol Central do Universo!)
    /// </summary>
    public enum CosmicZoomPhase
    {
        Phase1_LocalSolarSystem = 1,
        Phase2_NeighborSolarSystems = 2,
        Phase3_GalaxyCluster = 3,
        Phase4_UniversalQuadrant = 4,
        Phase5_FullUniverseMystery = 5
    }

    /// <summary>
    /// Mapa Cósmico 3D em 5 Fases de Zoom-Out com:
    /// - Todos os 11 modelos 3D reais de planetas (`Resources/Models/Planets/planet_1..11`) + planetas texturizados PBR
    /// - Mecânica orbital realista (3ª Lei de Kepler: planetas internos giram mais rápido, órbitas elípticas inclinadas,
    ///   eixo axial inclinado e rotação própria contínua)
    /// - Grande Sol Central brilhante com fotosfera + coroa de plasma giratória + luz real
    /// - Transição suave de Zoom-Out (Roda do Mouse ou Teclas 1..5):
    ///   Planeta/Sistema Local -> Sistemas Vizinhos -> Aglomerado de Galáxias -> Quadrante Universal -> Universo Completo Oculto (só a luz do Grande Sol Universal).
    /// </summary>
    public class StarMapRenderer : MonoBehaviour
    {
        public const float Phase1CameraDistance = 38f;
        public const float Phase2CameraDistance = 96f;
        public const float Phase3CameraDistance = 178f;
        public const float Phase4CameraDistance = 285f;
        public const float Phase5CameraDistance = 420f;

        public struct PlanetSurfaceLook
        {
            public int TextureIndex;         // 1..11 (qual kit PBR 2K reutilizar)
            public Color SurfaceTint;        // Tinta de cor para reutilizar a mesma textura X vezes
            public Color AtmosphereColor;    // Cor do brilho atmosférico Rayleigh Fresnel
            public float AtmospherePower;    // Nitidez do halo atmosférico
            public float AtmosphereIntensity;// Força do brilho atmosférico
            public Color CloudTint;          // Cor das nuvens
            public float CloudOpacity;       // 0..1 cobertura de nuvens
            public float CloudSpeed;         // Velocidade de rotação das nuvens
            public Color EmissionTint;       // Tinta do emissivo (cidades / lava / cristais)
            public float EmissionStrength;   // Intensidade do emissivo
            public float NightOnlyEmission;  // 1 = só brilha na noite (cidades/corais); 0 = brilha sempre (lava/fendas)
            public float SmoothnessScale;    // Controle de brilho especular (oceanos/gelo/metal)
            public float Metallic;           // Brilho metálico (ex: Ferrum-IX)
            public float BumpScale;          // Força do relevo Normal Map triplanar
            public float Saturation;         // Saturação da superfície
            public float Contrast;           // Contraste da superfície
        }

        private sealed class OrbitingBody
        {
            public Transform Pivot;
            public Transform TiltHolder;
            public Transform SpinTransform;
            public Transform SunReference;
            public Material PlanetMaterial;
            public Material AtmosphereMaterial;
            public float SemiMajorAxis;
            public float Eccentricity;
            public float InclinationDeg;
            public float LongitudeOfAscendingNodeDeg;
            public float ArgumentOfPeriapsisDeg;
            public float MeanAnomalyRad;
            public float CurrentAngleRad;
            public float AngularSpeedRadPerSec;
            public float AxialTiltDeg;
            public float AxialSpinDegPerSec;
            public string NavigablePlanetId;
        }

        private PixelArtGenerator _art;
        private Material _litTemplate;
        private Material _transparentTemplate;
        private Material _lineMat;
        private Shader _realisticPlanetShader;
        private Shader _atmosphereHaloShader;
        private Texture2D _sharedCloudsTexture;
        private Transform _root;

        // Raízes das 5 fases hierárquicas
        private Transform _phase1LocalSystemRoot;
        private Transform _localSunTransform;
        private Transform _phase2GalacticNeighborsRoot;
        private Transform _phase3GalaxyClusterRoot;
        private Transform _phase4QuadrantRoot;
        private Transform _phase5UniversalSunBeaconRoot;
        private Transform _deepStarfieldRoot;

        private GameObject _shipMarker;
        private GameObject _selectionRing;
        private Transform _galacticSunCorona;
        private Transform _localSunCorona;
        private Transform _universalLightCore;
        private Transform _universalLightHalo;
        private readonly List<Transform> _universalLightRays = new List<Transform>();

        // Planeta Secreto ("Santuário do Éter" — revelado ao juntar os 5/5 pedaços do Mapa Cósmico)
        private GameObject _secretPlanetPivotGo;
        private GameObject _secretPlanetOrbitRingGo;
        private Transform _secretPlanetOrbitalScannerRing;
        private readonly List<Transform> _secretPlanetPlasmaRibbons = new List<Transform>();
        private bool _secretPlanetUnlocked;

        private readonly Dictionary<string, GameObject> _planetRoots = new Dictionary<string, GameObject>();
        private readonly List<OrbitingBody> _orbitingBodies = new List<OrbitingBody>();

        private string _currentPlanetId;
        private string _selectedPlanetId;
        private float _cosmicClock;
        private static Mesh _sharedHaloSphereMesh;
        private static Mesh _sharedUnitQuadMesh;

        public CosmicZoomPhase CurrentPhase { get; private set; } = CosmicZoomPhase.Phase1_LocalSolarSystem;
        public float CurrentZoomDistance { get; private set; } = Phase1CameraDistance;
        public int OrbitingBodyCount => _orbitingBodies.Count;

        public static string GetPhaseTitle(CosmicZoomPhase phase)
        {
            switch (phase)
            {
                case CosmicZoomPhase.Phase1_LocalSolarSystem: return "Fase 1: Sistema Solar Local";
                case CosmicZoomPhase.Phase2_NeighborSolarSystems: return "Fase 2: Sistemas Solares Vizinhos (Galáxia)";
                case CosmicZoomPhase.Phase3_GalaxyCluster: return "Fase 3: Aglomerado de Galáxias";
                case CosmicZoomPhase.Phase4_UniversalQuadrant: return "Fase 4: Quadrante Universal Atual";
                case CosmicZoomPhase.Phase5_FullUniverseMystery: return "Fase 5: Universo Completo (Oculto — Grande Sol Universal)";
                default: return phase.ToString();
            }
        }

        public static float GetTargetCameraDistanceForPhase(CosmicZoomPhase phase)
        {
            switch (phase)
            {
                case CosmicZoomPhase.Phase1_LocalSolarSystem: return Phase1CameraDistance;
                case CosmicZoomPhase.Phase2_NeighborSolarSystems: return Phase2CameraDistance;
                case CosmicZoomPhase.Phase3_GalaxyCluster: return Phase3CameraDistance;
                case CosmicZoomPhase.Phase4_UniversalQuadrant: return Phase4CameraDistance;
                case CosmicZoomPhase.Phase5_FullUniverseMystery: return Phase5CameraDistance;
                default: return Phase1CameraDistance;
            }
        }

        /// <summary>
        /// Determina automaticamente qual das 5 fases cósmicas está ativa conforme a distância de zoom-out da câmera.
        /// </summary>
        public static CosmicZoomPhase EvaluatePhaseFromZoomDistance(float cameraDistance)
        {
            if (cameraDistance < 66f) return CosmicZoomPhase.Phase1_LocalSolarSystem;
            if (cameraDistance < 138f) return CosmicZoomPhase.Phase2_NeighborSolarSystems;
            if (cameraDistance < 230f) return CosmicZoomPhase.Phase3_GalaxyCluster;
            if (cameraDistance < 350f) return CosmicZoomPhase.Phase4_UniversalQuadrant;
            return CosmicZoomPhase.Phase5_FullUniverseMystery;
        }

        /// <summary>
        /// 3ª Lei de Kepler: velocidade angular inversamente proporcional a r^(3/2).
        /// Planetas próximos do Sol orbitam mais rápido; planetas distantes orbitam mais devagar.
        /// </summary>
        public static float ComputeKeplerianAngularSpeed(float orbitRadius, float baseRate = 2.6f)
        {
            float r = Mathf.Max(2.0f, orbitRadius);
            return baseRate / Mathf.Pow(r, 1.5f);
        }

        /// <summary>
        /// Calcula a posição local 3D de um corpo em órbita Kepleriana exata (foco real no Sol) via catálogo orbital.
        /// </summary>
        public static Vector3 EvaluateKeplerianOrbitPosition(float semiMajorAxis, float eccentricity, float inclinationDeg, float meanAnomalyRad)
        {
            return EvaluateKeplerianOrbitPosition(semiMajorAxis, eccentricity, inclinationDeg, 0f, 0f, meanAnomalyRad);
        }

        /// <summary>
        /// Calcula a posição local 3D de um corpo em órbita Kepleriana exata com rotação 3D completa (Ω, i, ω).
        /// </summary>
        public static Vector3 EvaluateKeplerianOrbitPosition(
            float semiMajorAxis,
            float eccentricity,
            float inclinationDeg,
            float longitudeOfAscendingNodeDeg,
            float argumentOfPeriapsisDeg,
            float meanAnomalyRad)
        {
            PlanetOrbitalPhysicsCatalog.EvaluateKeplerOrbit3D(
                semiMajorAxis,
                eccentricity,
                inclinationDeg,
                longitudeOfAscendingNodeDeg,
                argumentOfPeriapsisDeg,
                meanAnomalyRad,
                0f,
                out CosmicVec3 pos,
                out _,
                out _,
                out _,
                out _);
            return new Vector3(pos.X, pos.Y, pos.Z);
        }

        public void Initialize(PixelArtGenerator art)
        {
            _art = art;
            _litTemplate = Resources.Load<Material>("HD2D_PBRNormalTemplate")
                        ?? Resources.Load<Material>("HD2D_LitTemplate");
            _transparentTemplate = Resources.Load<Material>("HD2D_TransparentTemplate");
            if (_litTemplate == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _litTemplate = new Material(shader);
            }
            if (_transparentTemplate == null) _transparentTemplate = _litTemplate;

            var lineShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            _lineMat = new Material(lineShader);

            _realisticPlanetShader = Resources.Load<Shader>("Shaders/Environment/PD_RealisticPlanet")
                                  ?? Shader.Find("PlanetDiscover/Environment/RealisticPlanet");
            _atmosphereHaloShader = Resources.Load<Shader>("Shaders/Environment/PD_PlanetAtmosphere")
                                 ?? Shader.Find("PlanetDiscover/Environment/PlanetAtmosphere");
            _sharedCloudsTexture = Resources.Load<Texture2D>("Textures/Planets/planet_clouds_realistic");

            _root = new GameObject("StarMapRoot").transform;
            _root.SetParent(transform, false);
            _root.gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.gameObject.SetActive(visible);
        }

        public void SetZoomDistance(float cameraDistance)
        {
            CurrentZoomDistance = Mathf.Clamp(cameraDistance, 18f, 460f);
            CurrentPhase = EvaluatePhaseFromZoomDistance(CurrentZoomDistance);
            ApplyPhaseVisibility();
        }

        /// <summary>
        /// Aplica halos orbitais de domínio nos planetas do Mapa Estelar 3D:
        /// - Halo Ciano: Planeta Conquistado (Colônia ativa)
        /// - Halo Dourado: 1ª Base recomendada (Terra Nova) ou planeta com Pouso da Nave-Mãe liberado
        /// </summary>
        public void ApplyConquestMarkers(PlanetConquestManager conquest)
        {
            if (conquest == null || _planetRoots == null || _planetRoots.Count == 0) return;

            bool hasFirstBase = conquest.HasFirstBase;
            foreach (var kv in _planetRoots)
            {
                string pid = kv.Key;
                GameObject pRoot = kv.Value;
                if (pRoot == null) continue;

                var existing = pRoot.transform.Find("ConquestStatusHalo");
                if (existing != null) SafeDestroy(existing.gameObject);

                var rec = conquest.GetRecord(pid);
                bool isConquered = rec != null && rec.IsConquered;
                bool isRecommendedFirst = !hasFirstBase &&
                                          string.Equals(pid, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);
                bool isReadyLanding = rec != null && rec.Stage == PlanetConquestStage.ReadyForMothershipLanding;

                if (!isConquered && !isRecommendedFirst && !isReadyLanding) continue;

                Color haloCol = isConquered
                    ? new Color(0.16f, 0.94f, 0.88f, 0.92f)
                    : new Color(1.00f, 0.82f, 0.24f, 0.96f);

                var haloGo = new GameObject("ConquestStatusHalo");
                haloGo.transform.SetParent(pRoot.transform, false);
                var lr = haloGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = true;
                lr.widthMultiplier = isConquered ? 0.08f : 0.11f;
                lr.material = _lineMat != null ? _lineMat : new Material(Shader.Find("Sprites/Default"));
                lr.startColor = haloCol;
                lr.endColor = haloCol;

                const int segs = 40;
                lr.positionCount = segs;
                float radius = isConquered ? 1.85f : 2.15f;
                for (int i = 0; i < segs; i++)
                {
                    float a = (i / (float)segs) * Mathf.PI * 2f;
                    lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0.12f, Mathf.Sin(a) * radius));
                }
            }
        }

        public void BuildOrRefresh(StarGalaxySystem galaxy, string selectedPlanetId)
        {
            if (_root == null || _art == null || galaxy == null) return;

            for (int i = _root.childCount - 1; i >= 0; i--)
                SafeDestroy(_root.GetChild(i).gameObject);

            _planetRoots.Clear();
            _orbitingBodies.Clear();
            _universalLightRays.Clear();
            _secretPlanetPivotGo = null;
            _secretPlanetOrbitRingGo = null;
            _secretPlanetOrbitalScannerRing = null;
            _secretPlanetPlasmaRibbons.Clear();

            _currentPlanetId = galaxy.GetCurrentPlanet()?.PlanetId;
            _selectedPlanetId = selectedPlanetId ?? _currentPlanetId;

            // =========================================================================
            // FASE 1: SISTEMA SOLAR LOCAL (Sol Local + 11 Planetas Navegáveis com Texturas PBR 2K Reutilizáveis!)
            // =========================================================================
            _phase1LocalSystemRoot = new GameObject("Phase1_LocalSolarSystem").transform;
            _phase1LocalSystemRoot.SetParent(_root, false);

            BuildRadiantSun(_phase1LocalSystemRoot, "LocalSolarSystemSun", radius: 4.8f,
                coreCol: new Color(1.00f, 0.92f, 0.56f),
                coronaCol: new Color(1.00f, 0.54f, 0.12f, 0.42f),
                emissionBoost: 2.4f, addLight: true, out _localSunCorona);
            _localSunTransform = _phase1LocalSystemRoot.Find("LocalSolarSystemSun");

            // 1.1) Todos os 11 planetas navegáveis oficiais (mantendo as 11 formas originais planet_1..11.fbx
            //      vestidas com nossas texturas PBR 2K fotorrealistas + normal map + brilho + atmosfera!)
            float[] navRadii = { 9.2f, 13.0f, 16.8f, 20.6f, 24.4f, 28.2f, 32.0f, 35.8f, 39.8f, 44.0f, 48.5f };
            float[] navScales = { 1.38f, 1.46f, 1.54f, 1.58f, 1.52f, 1.44f, 1.50f, 1.56f, 1.62f, 1.66f, 1.78f };
            float[] navAngles = { 0.35f, 1.25f, 2.20f, 3.15f, 4.10f, 5.05f, 0.85f, 1.95f, 2.95f, 4.55f, 5.75f };

            int planetCount = galaxy.Planets != null ? galaxy.Planets.Count : 0;
            int planetSlot = 0;
            for (int i = 0; i < planetCount; i++)
            {
                var p = galaxy.Planets[i];
                if (p == null || string.Equals(p.PlanetId, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase))
                    continue;

                int modelIdx = (planetSlot % 11) + 1;
                float r = planetSlot < navRadii.Length ? navRadii[planetSlot] : (52f + (planetSlot - navRadii.Length) * 4.5f);
                float sc = planetSlot < navScales.Length ? navScales[planetSlot] : 1.50f;
                float ang = planetSlot < navAngles.Length ? navAngles[planetSlot] : (planetSlot * 1.15f);
                var profile = PlanetOrbitalPhysicsCatalog.GetProfile(p.PlanetId, p.Name, fallbackIndex: planetSlot);
                float ecc = 0.03f + (planetSlot % 3) * 0.015f;
                float inc = (planetSlot % 2 == 0 ? 1f : -1f) * (1.4f + (planetSlot % 5) * 0.65f);
                float tilt = profile.AxialTiltDeg;
                float spinDegPerSec = PlanetOrbitalPhysicsCatalog.ComputeSpinDegPerSec(profile.RotationPeriodHours);
                float nu0 = PlanetOrbitalPhysicsCatalog.WrapAngleRad(ang - (profile.LongitudeOfAscendingNodeDeg + profile.ArgumentOfPeriapsisDeg) * Mathf.Deg2Rad);
                float meanAnom0 = (float)PlanetOrbitalPhysicsCatalog.TrueToMeanAnomaly(nu0, ecc);
                var look = GetOfficialPlanetLook(modelIdx);

                var body = SpawnOrbitingPlanet(
                    _phase1LocalSystemRoot,
                    $"Planet_{p.Name}",
                    modelIdx,
                    look,
                    sunRef: _localSunTransform,
                    orbitRadius: r,
                    eccentricity: ecc,
                    inclinationDeg: inc,
                    initialAngleRad: meanAnom0,
                    baseKeplerRate: 9.5f,
                    planetScale: sc,
                    axialTiltDeg: tilt,
                    axialSpinDegPerSec: spinDegPerSec,
                    orbitLineColor: new Color(look.AtmosphereColor.r, look.AtmosphereColor.g, look.AtmosphereColor.b, 0.26f),
                    navigablePlanetId: p.PlanetId,
                    longitudeOfAscendingNodeDeg: profile.LongitudeOfAscendingNodeDeg,
                    argumentOfPeriapsisDeg: profile.ArgumentOfPeriapsisDeg);

                _planetRoots[p.PlanetId] = body.Pivot.gameObject;
                planetSlot++;
            }

            // 1.2) 4 Exoplanetas extras reutilizando as mesmas formas originais com cores, brilho e atmosferas variadas!
            string[] extraNames = { "Mercurio-IX", "Glacius-Beta", "Aurelia-Prime", "Nyx-Outer" };
            float[] extraRadii = { 7.1f, 18.7f, 34.0f, 53.5f };
            float[] extraScales = { 0.82f, 1.08f, 1.18f, 1.12f };
            int[] extraMeshIdx = { 6, 3, 5, 10 };
            int[] extraTexIdx = { 7, 2, 1, 9 };
            Color[] extraTints =
            {
                new Color(0.82f, 0.74f, 0.68f), // Rochoso metálico quente
                new Color(0.76f, 0.94f, 1.00f), // Mundo congelado cristalino
                new Color(1.00f, 0.88f, 0.64f), // Planeta dourado temperado
                new Color(0.68f, 0.58f, 0.96f), // Gigante crepuscular violeta
            };
            Color[] extraAtmos =
            {
                new Color(1.00f, 0.64f, 0.34f),
                new Color(0.45f, 0.92f, 1.00f),
                new Color(1.00f, 0.82f, 0.44f),
                new Color(0.62f, 0.38f, 1.00f),
            };
            for (int e = 0; e < extraNames.Length; e++)
            {
                var exoLook = CreateVariantPlanetLook(
                    extraTexIdx[e], extraTints[e], extraAtmos[e],
                    extraAtmos[e], glossScale: 0.72f + (e % 2) * 0.32f,
                    cloudOpacity: e == 1 || e == 2 ? 0.42f : 0.14f);

                SpawnOrbitingPlanet(
                    _phase1LocalSystemRoot,
                    $"ExoPlanet_{extraNames[e]}",
                    extraMeshIdx[e],
                    exoLook,
                    sunRef: _localSunTransform,
                    orbitRadius: extraRadii[e],
                    eccentricity: 0.045f + (e % 2) * 0.025f,
                    inclinationDeg: (e % 2 == 0 ? -1f : 1f) * (2.2f + e * 0.7f),
                    initialAngleRad: 1.05f + e * 1.48f,
                    baseKeplerRate: 9.5f,
                    planetScale: extraScales[e],
                    axialTiltDeg: 10f + e * 4.5f,
                    axialSpinDegPerSec: 11f + e * 3.5f,
                    orbitLineColor: new Color(0.45f, 0.62f, 0.88f, 0.14f),
                    navigablePlanetId: null);
            }

            // 1.3) Planeta Secreto ("Santuário do Éter") — usa a malha esculpida planet_secret_aether.fbx
            //      + o kit oficial de 7 texturas compartilhadas (REGRA: Exterior = Interior!)
            bool galaxyHasSecretPlanet = galaxy.Planets != null && galaxy.Planets.Exists(p =>
                p != null && string.Equals(p.PlanetId, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase));
            _secretPlanetUnlocked = galaxyHasSecretPlanet;
            SpawnSecretPlanetOnStarMap(_phase1LocalSystemRoot, _localSunTransform, _secretPlanetUnlocked);

            // Marcador da Nave no planeta atual + Anel de seleção dourado (acompanham os planetas em movimento!)
            BuildShipAndSelectionMarkers(_phase1LocalSystemRoot);

            // =========================================================================
            // FASE 2: SISTEMAS SOLARES VIZINHOS GIRANDO EM TORNO DO GRANDE SOL CENTRAL DA GALÁXIA
            // =========================================================================
            _phase2GalacticNeighborsRoot = new GameObject("Phase2_NeighborSolarSystems").transform;
            _phase2GalacticNeighborsRoot.SetParent(_root, false);

            // Grande Sol Central da Galáxia (muito maior que o Sol Local!)
            BuildRadiantSun(_phase2GalacticNeighborsRoot, "GalacticCentralGiantSun", radius: 13.5f,
                coreCol: new Color(1.00f, 0.95f, 0.72f),
                coronaCol: new Color(1.00f, 0.62f, 0.16f, 0.45f),
                emissionBoost: 3.1f, addLight: false, out _galacticSunCorona);
            _phase2GalacticNeighborsRoot.Find("GalacticCentralGiantSun").localPosition = new Vector3(0f, -1.5f, 0f);

            // 7 Sistemas Solares Vizinhos (cada um com seu próprio Sol + 3 a 4 planetas texturizados orbitando!)
            // Todos orbitando o Grande Sol Central da Galáxia!
            Color[] neighborStarColors =
            {
                new Color(0.55f, 0.85f, 1.00f), // Gigante Azul
                new Color(1.00f, 0.72f, 0.35f), // Estrela Âmbar
                new Color(1.00f, 0.42f, 0.28f), // Anã Carmesim
                new Color(0.95f, 0.96f, 1.00f), // Estrela Branca
                new Color(0.85f, 0.55f, 1.00f), // Estrela Violeta
                new Color(1.00f, 0.86f, 0.44f), // Sol Dourado
                new Color(0.42f, 0.96f, 0.85f)  // Estrela Turquesa
            };

            for (int s = 0; s < 7; s++)
            {
                float galOrbitR = 32f + s * 11.5f;
                float startAng = s * (Mathf.PI * 2f / 7f) + 0.4f;

                var sysPivot = new GameObject($"NeighborSolarSystem_{s + 1}").transform;
                sysPivot.SetParent(_phase2GalacticNeighborsRoot, false);
                DrawOrbitRing(_phase2GalacticNeighborsRoot, galOrbitR, 0.04f, (s % 2 == 0 ? 2.5f : -2.5f),
                    new Color(1.00f, 0.82f, 0.38f, 0.16f), 64);

                // Sol próprio do sistema vizinho
                BuildRadiantSun(sysPivot, $"NeighborSun_{s + 1}", radius: 2.9f + (s % 3) * 0.45f,
                    coreCol: neighborStarColors[s],
                    coronaCol: new Color(neighborStarColors[s].r, neighborStarColors[s].g, neighborStarColors[s].b, 0.36f),
                    emissionBoost: 2.2f, addLight: false, out _);

                // Registra o sistema solar inteiro orbitando o Grande Sol Central da Galáxia!
                _orbitingBodies.Add(new OrbitingBody
                {
                    Pivot = sysPivot,
                    SpinTransform = null,
                    SemiMajorAxis = galOrbitR,
                    Eccentricity = 0.04f,
                    InclinationDeg = (s % 2 == 0 ? 2.5f : -2.5f),
                    MeanAnomalyRad = startAng,
                    CurrentAngleRad = startAng,
                    AngularSpeedRadPerSec = ComputeKeplerianAngularSpeed(galOrbitR, 14f),
                    AxialSpinDegPerSec = 0f
                });

                // 3 a 4 planetas reutilizando as mesmas formas originais com cores, brilho e texturas PBR variadas!
                var neighborSunTransform = sysPivot.Find($"NeighborSun_{s + 1}");
                int pCount = 3 + (s % 2);
                for (int k = 0; k < pCount; k++)
                {
                    int modelIdx = ((s * 3 + k) % 11) + 1;
                    int texIdx = ((s * 2 + k * 4) % 11) + 1;
                    Color tint = Color.Lerp(Color.white, neighborStarColors[s], 0.32f + (k % 2) * 0.18f);
                    var variantLook = CreateVariantPlanetLook(
                        texIdx,
                        tint,
                        neighborStarColors[s],
                        neighborStarColors[s],
                        glossScale: 0.65f + (k % 3) * 0.22f,
                        cloudOpacity: (k % 2 == 0) ? 0.36f : 0.14f);

                    SpawnOrbitingPlanet(
                        sysPivot,
                        $"Neighbor_{s + 1}_Planet_{k + 1}",
                        modelIdx,
                        variantLook,
                        sunRef: neighborSunTransform,
                        orbitRadius: 5.5f + k * 2.8f,
                        eccentricity: 0.04f,
                        inclinationDeg: (k % 2 == 0 ? 3f : -3f),
                        initialAngleRad: k * 1.9f + s,
                        baseKeplerRate: 8.5f,
                        planetScale: 0.82f + (k % 3) * 0.22f,
                        axialTiltDeg: 15f + k * 5f,
                        axialSpinDegPerSec: 16f + k * 5f,
                        orbitLineColor: new Color(neighborStarColors[s].r, neighborStarColors[s].g, neighborStarColors[s].b, 0.14f),
                        navigablePlanetId: null);
                }
            }

            // =========================================================================
            // FASE 3: AGLOMERADO DE GALÁXIAS (Galáxias com Grandes Sóis girando em torno do Sol do Universo)
            // =========================================================================
            _phase3GalaxyClusterRoot = new GameObject("Phase3_GalaxyCluster").transform;
            _phase3GalaxyClusterRoot.SetParent(_root, false);

            // Grande Sol Central do Aglomerado / Universo
            BuildRadiantSun(_phase3GalaxyClusterRoot, "ClusterUniversalSuperSun", radius: 22f,
                coreCol: new Color(1.00f, 0.97f, 0.88f),
                coronaCol: new Color(0.62f, 0.82f, 1.00f, 0.34f),
                emissionBoost: 3.4f, addLight: false, out _);

            Color[] galColors =
            {
                new Color(0.35f, 0.78f, 1.00f),
                new Color(1.00f, 0.76f, 0.36f),
                new Color(0.84f, 0.44f, 1.00f),
                new Color(0.36f, 0.96f, 0.78f),
                new Color(1.00f, 0.50f, 0.42f),
                new Color(0.62f, 0.74f, 1.00f)
            };

            for (int g = 0; g < 6; g++)
            {
                float clusterR = 68f + g * 20f;
                float gAng = g * (Mathf.PI * 2f / 6f) + 0.25f;
                var galPivot = new GameObject($"SpiralGalaxy_{g + 1}").transform;
                galPivot.SetParent(_phase3GalaxyClusterRoot, false);

                DrawOrbitRing(_phase3GalaxyClusterRoot, clusterR, 0.05f, (g % 2 == 0 ? 4f : -4f),
                    new Color(0.65f, 0.78f, 1.00f, 0.14f), 72);

                BuildRadiantSun(galPivot, $"GalaxySun_{g + 1}", radius: 7.2f,
                    coreCol: galColors[g],
                    coronaCol: new Color(galColors[g].r, galColors[g].g, galColors[g].b, 0.30f),
                    emissionBoost: 2.5f, addLight: false, out _);

                // 2 braços espirais com estrelas brilhantes formando o disco galáctico!
                BuildSpiralGalaxyArms(galPivot, galColors[g], armRadius: 24f, starsPerArm: 18);

                _orbitingBodies.Add(new OrbitingBody
                {
                    Pivot = galPivot,
                    SpinTransform = galPivot,
                    SemiMajorAxis = clusterR,
                    Eccentricity = 0.05f,
                    InclinationDeg = (g % 2 == 0 ? 4f : -4f),
                    MeanAnomalyRad = gAng,
                    CurrentAngleRad = gAng,
                    AngularSpeedRadPerSec = ComputeKeplerianAngularSpeed(clusterR, 28f),
                    AxialSpinDegPerSec = 9f + g * 1.5f
                });
            }

            // =========================================================================
            // FASE 4: VISÃO DO QUADRANTE UNIVERSAL ATUAL (Múltiplos Aglomerados + Fronteira do Quadrante)
            // =========================================================================
            _phase4QuadrantRoot = new GameObject("Phase4_UniversalQuadrant").transform;
            _phase4QuadrantRoot.SetParent(_root, false);

            DrawOrbitRing(_phase4QuadrantRoot, 165f, 0f, 0f, new Color(0.20f, 0.85f, 1.00f, 0.28f), 96);
            DrawOrbitRing(_phase4QuadrantRoot, 235f, 0f, 0f, new Color(0.45f, 0.32f, 0.85f, 0.18f), 96);

            var qRng = new System.Random(galaxy.GalaxySeed + 404);
            for (int q = 0; q < 14; q++)
            {
                float qr = 115f + (float)qRng.NextDouble() * 115f;
                float qa = (float)(qRng.NextDouble() * Math.PI * 2.0);
                var clusterNode = new GameObject($"QuadrantCluster_{q + 1}").transform;
                clusterNode.SetParent(_phase4QuadrantRoot, false);
                Color qc = galColors[q % galColors.Length];
                BuildRadiantSun(clusterNode, $"SuperSun_{q + 1}", radius: 5.5f + (q % 3) * 1.8f,
                    coreCol: qc, coronaCol: new Color(qc.r, qc.g, qc.b, 0.25f),
                    emissionBoost: 2.3f, addLight: false, out _);

                _orbitingBodies.Add(new OrbitingBody
                {
                    Pivot = clusterNode,
                    SpinTransform = null,
                    SemiMajorAxis = qr,
                    Eccentricity = 0.06f,
                    InclinationDeg = (float)(qRng.NextDouble() * 14.0 - 7.0),
                    MeanAnomalyRad = qa,
                    CurrentAngleRad = qa,
                    AngularSpeedRadPerSec = ComputeKeplerianAngularSpeed(qr, 34f),
                    AxialSpinDegPerSec = 0f
                });
            }

            // =========================================================================
            // FASE 5: VISÃO DO UNIVERSO COMPLETO (TUDO OCULTO — APENAS A LUZ DISTANTE DO GRANDE SOL UNIVERSAL!)
            // =========================================================================
            _phase5UniversalSunBeaconRoot = new GameObject("Phase5_FullUniverseMystery").transform;
            _phase5UniversalSunBeaconRoot.SetParent(_root, false);

            BuildDistantUniversalSunLightBeacon(_phase5UniversalSunBeaconRoot);

            // Campo estelar profundo de fundo
            BuildDeepCosmicStarfield(galaxy.GalaxySeed);

            // Posiciona imediatamente todos os corpos em suas órbitas iniciais (t = 0)
            StepAllOrbits(0f);
            ApplyPhaseVisibility();
        }

        /// <summary>
        /// Perfis visuais fotorrealistas para os 11 planetas oficiais (1..11).
        /// Reutilizáveis em qualquer uma das formas originais planet_1..11.fbx!
        /// </summary>
        public static PlanetSurfaceLook GetOfficialPlanetLook(int planetIndex)
        {
            int idx = ((Mathf.Max(1, planetIndex) - 1) % 11) + 1;
            switch (idx)
            {
                case 1: // Terra Nova — Blue Marble temperado com nuvens brancas e cidades noturnas douradas
                    return new PlanetSurfaceLook
                    {
                        TextureIndex = 1,
                        SurfaceTint = Color.white,
                        AtmosphereColor = new Color(0.28f, 0.68f, 1.00f, 1f),
                        AtmospherePower = 3.1f,
                        AtmosphereIntensity = 1.25f,
                        CloudTint = new Color(0.97f, 0.99f, 1.00f, 1f),
                        CloudOpacity = 0.56f,
                        CloudSpeed = 0.015f,
                        EmissionTint = new Color(1.00f, 0.82f, 0.42f, 1f),
                        EmissionStrength = 1.45f,
                        NightOnlyEmission = 1.0f,
                        SmoothnessScale = 0.95f,
                        Metallic = 0.04f,
                        BumpScale = 1.40f,
                        Saturation = 1.12f,
                        Contrast = 1.08f
                    };
                case 2: // Oceania Prime — oceano turquesa espelhado + recifes bioluminescentes ciano na noite
                    return new PlanetSurfaceLook
                    {
                        TextureIndex = 2,
                        SurfaceTint = Color.white,
                        AtmosphereColor = new Color(0.14f, 0.88f, 1.00f, 1f),
                        AtmospherePower = 2.9f,
                        AtmosphereIntensity = 1.35f,
                        CloudTint = new Color(0.92f, 0.99f, 1.00f, 1f),
                        CloudOpacity = 0.60f,
                        CloudSpeed = 0.020f,
                        EmissionTint = new Color(0.16f, 0.96f, 1.00f, 1f),
                        EmissionStrength = 1.55f,
                        NightOnlyEmission = 0.85f,
                        SmoothnessScale = 1.10f,
                        Metallic = 0.05f,
                        BumpScale = 1.25f,
                        Saturation = 1.15f,
                        Contrast = 1.08f
                    };
                case 3: // Aetherion — safira cristalina com circuitos luminosos ciano/ouro
                    return new PlanetSurfaceLook
                    {
                        TextureIndex = 3,
                        SurfaceTint = Color.white,
                        AtmosphereColor = new Color(0.34f, 0.84f, 1.00f, 1f),
                        AtmospherePower = 3.0f,
                        AtmosphereIntensity = 1.30f,
                        CloudTint = new Color(0.78f, 0.94f, 1.00f, 1f),
                        CloudOpacity = 0.24f,
                        CloudSpeed = 0.012f,
                        EmissionTint = new Color(0.45f, 0.94f, 1.00f, 1f),
                        EmissionStrength = 1.50f,
                        NightOnlyEmission = 0.20f,
                        SmoothnessScale = 1.05f,
                        Metallic = 0.18f,
                        BumpScale = 1.55f,
                        Saturation = 1.12f,
                        Contrast = 1.12f
                    };
                case 4: // Pyros IV — basalto negro fraturado sobre oceanos de magma incandescente
                    return new PlanetSurfaceLook
                    {
                        TextureIndex = 4,
                        SurfaceTint = Color.white,
                        AtmosphereColor = new Color(1.00f, 0.36f, 0.10f, 1f),
                        AtmospherePower = 2.8f,
                        AtmosphereIntensity = 1.35f,
                        CloudTint = new Color(0.42f, 0.28f, 0.24f, 1f),
                        CloudOpacity = 0.28f,
                        CloudSpeed = 0.018f,
                        EmissionTint = new Color(1.00f, 0.56f, 0.16f, 1f),
                        EmissionStrength = 2.15f,
                        NightOnlyEmission = 0.0f,
                        SmoothnessScale = 0.72f,
                        Metallic = 0.14f,
                        BumpScale = 1.75f,
                        Saturation = 1.15f,
                        Contrast = 1.14f
                    };
                case 5: // Kharak Duna / Miragem — dunas douradas e bacias de vidro vitrificado
                    return new PlanetSurfaceLook
                    {
                        TextureIndex = 5,
                        SurfaceTint = Color.white,
                        AtmosphereColor = new Color(1.00f, 0.74f, 0.36f, 1f),
                        AtmospherePower = 3.4f,
                        AtmosphereIntensity = 1.15f,
                        CloudTint = new Color(1.00f, 0.88f, 0.68f, 1f),
                        CloudOpacity = 0.18f,
                        CloudSpeed = 0.010f,
                        EmissionTint = new Color(0.95f, 0.68f, 1.00f, 1f),
                        EmissionStrength = 1.25f,
                        NightOnlyEmission = 0.65f,
                        SmoothnessScale = 0.88f,
                        Metallic = 0.08f,
                        BumpScale = 1.48f,
                        Saturation = 1.10f,
                        Contrast = 1.10f
                    };
                case 6: // Khar-Dûn (Cap. I) — cânions ferruginosos cobre/ocre + fissuras de cristal ciano
                    return new PlanetSurfaceLook
                    {
                        TextureIndex = 6,
                        SurfaceTint = Color.white,
                        AtmosphereColor = new Color(0.94f, 0.54f, 0.28f, 1f),
                        AtmospherePower = 3.3f,
                        AtmosphereIntensity = 1.15f,
                        CloudTint = new Color(0.96f, 0.76f, 0.58f, 1f),
                        CloudOpacity = 0.20f,
                        CloudSpeed = 0.011f,
                        EmissionTint = new Color(0.24f, 0.90f, 1.00f, 1f),
                        EmissionStrength = 1.40f,
                        NightOnlyEmission = 0.35f,
                        SmoothnessScale = 0.68f,
                        Metallic = 0.10f,
                        BumpScale = 1.70f,
                        Saturation = 1.12f,
                        Contrast = 1.12f
                    };
                case 7: // Ferrum-IX (Cap. III) — mundo-forja metálico escuro com redes de fornalhas laranja
                    return new PlanetSurfaceLook
                    {
                        TextureIndex = 7,
                        SurfaceTint = Color.white,
                        AtmosphereColor = new Color(1.00f, 0.50f, 0.20f, 1f),
                        AtmospherePower = 3.2f,
                        AtmosphereIntensity = 1.18f,
                        CloudTint = new Color(0.54f, 0.44f, 0.40f, 1f),
                        CloudOpacity = 0.30f,
                        CloudSpeed = 0.016f,
                        EmissionTint = new Color(1.00f, 0.58f, 0.14f, 1f),
                        EmissionStrength = 1.85f,
                        NightOnlyEmission = 0.15f,
                        SmoothnessScale = 0.86f,
                        Metallic = 0.42f,
                        BumpScale = 1.65f,
                        Saturation = 1.06f,
                        Contrast = 1.15f
                    };
                case 8: // Selva de Vyr (Cap. VI) — dossel esmeralda denso + rios de esporos bioluminescentes
                    return new PlanetSurfaceLook
                    {
                        TextureIndex = 8,
                        SurfaceTint = Color.white,
                        AtmosphereColor = new Color(0.22f, 0.94f, 0.58f, 1f),
                        AtmospherePower = 2.9f,
                        AtmosphereIntensity = 1.30f,
                        CloudTint = new Color(0.84f, 1.00f, 0.90f, 1f),
                        CloudOpacity = 0.62f,
                        CloudSpeed = 0.017f,
                        EmissionTint = new Color(0.28f, 1.00f, 0.62f, 1f),
                        EmissionStrength = 1.50f,
                        NightOnlyEmission = 0.70f,
                        SmoothnessScale = 0.82f,
                        Metallic = 0.04f,
                        BumpScale = 1.45f,
                        Saturation = 1.16f,
                        Contrast = 1.08f
                    };
                case 9: // Fenda dos Destroços (Cap. VII) — obsidiana rasgada por fendas gravitacionais roxo-elétrico
                    return new PlanetSurfaceLook
                    {
                        TextureIndex = 9,
                        SurfaceTint = Color.white,
                        AtmosphereColor = new Color(0.58f, 0.34f, 1.00f, 1f),
                        AtmospherePower = 2.8f,
                        AtmosphereIntensity = 1.40f,
                        CloudTint = new Color(0.68f, 0.56f, 0.94f, 1f),
                        CloudOpacity = 0.16f,
                        CloudSpeed = 0.014f,
                        EmissionTint = new Color(0.66f, 0.42f, 1.00f, 1f),
                        EmissionStrength = 1.95f,
                        NightOnlyEmission = 0.0f,
                        SmoothnessScale = 0.88f,
                        Metallic = 0.20f,
                        BumpScale = 1.75f,
                        Saturation = 1.18f,
                        Contrast = 1.16f
                    };
                case 10: // Santuário do Eclipse (Cap. VIII) — obsidiana noturna + meridianos arcanos dourado/violeta
                    return new PlanetSurfaceLook
                    {
                        TextureIndex = 10,
                        SurfaceTint = Color.white,
                        AtmosphereColor = new Color(0.84f, 0.62f, 1.00f, 1f),
                        AtmospherePower = 2.7f,
                        AtmosphereIntensity = 1.42f,
                        CloudTint = new Color(0.46f, 0.38f, 0.62f, 1f),
                        CloudOpacity = 0.12f,
                        CloudSpeed = 0.009f,
                        EmissionTint = new Color(1.00f, 0.82f, 0.38f, 1f),
                        EmissionStrength = 1.80f,
                        NightOnlyEmission = 0.0f,
                        SmoothnessScale = 0.90f,
                        Metallic = 0.26f,
                        BumpScale = 1.55f,
                        Saturation = 1.12f,
                        Contrast = 1.18f
                    };
                default: // 11: Coração de ANU (Endgame) — mármore celestial e ouro solar rasgado por luz divina
                    return new PlanetSurfaceLook
                    {
                        TextureIndex = 11,
                        SurfaceTint = Color.white,
                        AtmosphereColor = new Color(1.00f, 0.88f, 0.46f, 1f),
                        AtmospherePower = 2.6f,
                        AtmosphereIntensity = 1.50f,
                        CloudTint = new Color(1.00f, 0.96f, 0.82f, 1f),
                        CloudOpacity = 0.22f,
                        CloudSpeed = 0.013f,
                        EmissionTint = new Color(1.00f, 0.90f, 0.48f, 1f),
                        EmissionStrength = 2.05f,
                        NightOnlyEmission = 0.0f,
                        SmoothnessScale = 0.98f,
                        Metallic = 0.32f,
                        BumpScale = 1.60f,
                        Saturation = 1.14f,
                        Contrast = 1.14f
                    };
            }
        }

        /// <summary>
        /// Cria uma variação instantânea reutilizando qualquer textura PBR 2K + forma original,
        /// alterando apenas cor, atmosfera, brilho e cobertura de nuvens (infinitos planetas!).
        /// </summary>
        public static PlanetSurfaceLook CreateVariantPlanetLook(
            int baseTextureIndex,
            Color surfaceTint,
            Color atmosphereColor,
            Color emissionTint,
            float glossScale = 0.85f,
            float cloudOpacity = 0.30f)
        {
            var look = GetOfficialPlanetLook(baseTextureIndex);
            look.SurfaceTint = surfaceTint;
            look.AtmosphereColor = atmosphereColor;
            look.EmissionTint = emissionTint;
            look.SmoothnessScale = Mathf.Clamp(glossScale, 0.15f, 1.4f);
            look.CloudOpacity = Mathf.Clamp01(cloudOpacity);
            look.CloudTint = Color.Lerp(Color.white, atmosphereColor, 0.30f);
            return look;
        }

        private OrbitingBody SpawnOrbitingPlanet(
            Transform parent,
            string objName,
            int planetModelIndex,
            PlanetSurfaceLook look,
            Transform sunRef,
            float orbitRadius,
            float eccentricity,
            float inclinationDeg,
            float initialAngleRad,
            float baseKeplerRate,
            float planetScale,
            float axialTiltDeg,
            float axialSpinDegPerSec,
            Color orbitLineColor,
            string navigablePlanetId,
            float longitudeOfAscendingNodeDeg = 0f,
            float argumentOfPeriapsisDeg = 0f)
        {
            DrawOrbitRing(parent, orbitRadius, eccentricity, inclinationDeg, orbitLineColor, 72,
                longitudeOfAscendingNodeDeg, argumentOfPeriapsisDeg);

            var pivot = new GameObject(objName + "_OrbitPivot").transform;
            pivot.SetParent(parent, false);

            var tiltHolder = new GameObject("AxialTilt").transform;
            tiltHolder.SetParent(pivot, false);
            tiltHolder.localRotation = Quaternion.Euler(0f, 0f, -axialTiltDeg);

            GameObject visual = null;
            if (planetModelIndex >= 1 && planetModelIndex <= 11)
            {
                var prefab = Resources.Load<GameObject>($"Models/Planets/planet_{planetModelIndex}");
                if (prefab != null)
                {
                    visual = Instantiate(prefab, tiltHolder);
                    visual.name = objName;
                }
            }

            if (visual == null)
            {
                visual = InstantiateSpaceProp("Models/SpaceProps/space_target_planet_beacon", objName, tiltHolder,
                    secondaryResourcePath: "Models/Planets/planet_1", fallbackSmoothSphere: true);
                visual.transform.localScale = Vector3.one * 2.0f;
            }
            StripCollidersRecursive(visual);

            Material planetMat = ApplyRealisticPlanetMaterial(visual, look, sunRef, axialSpinDegPerSec < 0f);
            Material atmoMat = AttachAtmosphereHalo(tiltHolder, visual, look, sunRef, planetScale);

            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = visual.transform.localScale * planetScale;

            if (!string.IsNullOrEmpty(navigablePlanetId))
            {
                var col = pivot.gameObject.AddComponent<SphereCollider>();
                col.radius = Mathf.Max(1.35f, planetScale * 1.15f);
                var tag = pivot.gameObject.AddComponent<PlanetMarkerTag>();
                tag.PlanetId = navigablePlanetId;
            }

            float wrappedM0 = PlanetOrbitalPhysicsCatalog.WrapAngleRad(initialAngleRad);
            var body = new OrbitingBody
            {
                Pivot = pivot,
                TiltHolder = tiltHolder,
                SpinTransform = visual.transform,
                SunReference = sunRef,
                PlanetMaterial = planetMat,
                AtmosphereMaterial = atmoMat,
                SemiMajorAxis = orbitRadius,
                Eccentricity = eccentricity,
                InclinationDeg = inclinationDeg,
                LongitudeOfAscendingNodeDeg = longitudeOfAscendingNodeDeg,
                ArgumentOfPeriapsisDeg = argumentOfPeriapsisDeg,
                MeanAnomalyRad = wrappedM0,
                CurrentAngleRad = wrappedM0,
                AngularSpeedRadPerSec = ComputeKeplerianAngularSpeed(orbitRadius, baseKeplerRate),
                AxialTiltDeg = axialTiltDeg,
                AxialSpinDegPerSec = axialSpinDegPerSec,
                NavigablePlanetId = navigablePlanetId
            };
            _orbitingBodies.Add(body);
            return body;
        }

        /// <summary>
        /// Aplica o material fotorrealista 2K (Albedo+Smoothness, Normal Map Triplanar, Emissivo, Nuvens e Fresnel)
        /// diretamente sobre qualquer malha 3D original (planet_1..11.fbx), ignorando UVs low-poly antigos!
        /// </summary>
        private Material ApplyRealisticPlanetMaterial(GameObject planetObj, PlanetSurfaceLook look, Transform sunRef, bool isRetrograde = false)
        {
            int texIdx = ((Mathf.Max(1, look.TextureIndex) - 1) % 11) + 1;
            var albedo = Resources.Load<Texture2D>($"Textures/Planets/planet_{texIdx}_albedo")
                      ?? Resources.Load<Texture2D>($"Textures/Planets/planet_{texIdx}_tex");
            var normal = Resources.Load<Texture2D>($"Textures/Planets/planet_{texIdx}_normal");
            var emissive = Resources.Load<Texture2D>($"Textures/Planets/planet_{texIdx}_emissive");
            if (_sharedCloudsTexture == null)
                _sharedCloudsTexture = Resources.Load<Texture2D>("Textures/Planets/planet_clouds_realistic");

            Material mat;
            if (_realisticPlanetShader != null)
            {
                mat = new Material(_realisticPlanetShader) { name = $"RealisticPlanetMat_{texIdx}" };
                if (albedo != null) mat.SetTexture("_BaseMap", albedo);
                mat.SetColor("_BaseColor", look.SurfaceTint);
                if (normal != null) mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", look.BumpScale);
                if (emissive != null) mat.SetTexture("_EmissionMap", emissive);
                mat.SetColor("_EmissionColor", look.EmissionTint);
                mat.SetFloat("_EmissionStrength", look.EmissionStrength);
                mat.SetFloat("_NightOnlyEmission", look.NightOnlyEmission);

                if (_sharedCloudsTexture != null) mat.SetTexture("_CloudMap", _sharedCloudsTexture);
                mat.SetColor("_CloudTint", look.CloudTint);
                mat.SetFloat("_CloudOpacity", look.CloudOpacity);
                mat.SetFloat("_CloudSpeed", isRetrograde ? -Mathf.Abs(look.CloudSpeed) : look.CloudSpeed);

                mat.SetFloat("_SmoothnessScale", look.SmoothnessScale);
                mat.SetFloat("_Metallic", look.Metallic);
                mat.SetFloat("_Saturation", look.Saturation);
                mat.SetFloat("_Contrast", look.Contrast);
                mat.SetColor("_AtmosphereColor", look.AtmosphereColor);
                mat.SetFloat("_AtmospherePower", look.AtmospherePower);
                mat.SetFloat("_AtmosphereIntensity", look.AtmosphereIntensity);
                Vector3 sunPos = sunRef != null ? sunRef.position : Vector3.zero;
                mat.SetVector("_SunWorldPos", new Vector4(sunPos.x, sunPos.y, sunPos.z, 1f));
            }
            else
            {
                // Fallback seguro para URP/Lit caso o shader custom não esteja carregado em ambiente headless
                mat = new Material(_litTemplate) { name = $"PlanetPbrFallbackMat_{texIdx}" };
                if (albedo != null)
                {
                    mat.SetTexture("_BaseMap", albedo);
                    mat.mainTexture = albedo;
                }
                mat.SetColor("_BaseColor", look.SurfaceTint);
                mat.SetFloat("_Smoothness", Mathf.Clamp01(look.SmoothnessScale * 0.65f));
                mat.SetFloat("_Metallic", look.Metallic);
                if (normal != null)
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetFloat("_BumpScale", look.BumpScale);
                }
                if (emissive != null)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", emissive);
                    mat.SetColor("_EmissionColor", look.EmissionTint * look.EmissionStrength);
                }
            }

            foreach (var r in planetObj.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            return mat;
        }

        private Material AttachAtmosphereHalo(Transform tiltHolder, GameObject visual, PlanetSurfaceLook look, Transform sunRef, float planetScale)
        {
            if (_atmosphereHaloShader == null || look.AtmosphereIntensity <= 0.05f) return null;

            var halo = new GameObject(visual.name + "_AtmosphereHalo");
            halo.transform.SetParent(tiltHolder, false);
            halo.transform.localPosition = Vector3.zero;
            // Envolve suavemente a esfera principal (diâmetro 1.0 -> 2.22 * planetScale)
            halo.transform.localScale = Vector3.one * (2.22f * planetScale);

            var mf = halo.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateHaloSphereMesh();
            var mr = halo.AddComponent<MeshRenderer>();

            var mat = new Material(_atmosphereHaloShader) { name = $"PlanetAtmoHalo_{look.TextureIndex}" };
            mat.SetColor("_AtmosphereColor", look.AtmosphereColor);
            mat.SetFloat("_FresnelPower", Mathf.Max(2.8f, look.AtmospherePower + 0.6f));
            mat.SetFloat("_Intensity", look.AtmosphereIntensity * 0.85f);
            Vector3 sunPos = sunRef != null ? sunRef.position : Vector3.zero;
            mat.SetVector("_SunWorldPos", new Vector4(sunPos.x, sunPos.y, sunPos.z, 1f));

            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mat;
        }

        /// <summary>
        /// Revela ou oculta o Planeta Secreto ("Santuário do Éter") no Mapa Estelar
        /// (ativado automaticamente quando o jogador completa 5/5 pedaços do Mapa Cósmico).
        /// </summary>
        public void SetSecretPlanetUnlocked(bool unlocked)
        {
            _secretPlanetUnlocked = unlocked;
            if (_secretPlanetPivotGo != null) _secretPlanetPivotGo.SetActive(unlocked);
            if (_secretPlanetOrbitRingGo != null) _secretPlanetOrbitRingGo.SetActive(unlocked);
        }

        private void SpawnSecretPlanetOnStarMap(Transform parent, Transform sunRef, bool initiallyVisible)
        {
            _secretPlanetPlasmaRibbons.Clear();
            const float orbitRadius = 56.5f;
            const float eccentricity = 0.02f;
            const float inclinationDeg = 7.5f;
            const float initialAngleRad = 3.3161f;
            const float planetScale = 1.88f;
            var secretProfile = PlanetOrbitalPhysicsCatalog.GetProfile(
                SecretPlanetBiomeRegistry.SecretPlanetId,
                SecretPlanetBiomeRegistry.SecretPlanetDisplayName);
            float ascNodeDeg = secretProfile.LongitudeOfAscendingNodeDeg;
            float argPeriDeg = secretProfile.ArgumentOfPeriapsisDeg;
            float axialTiltDeg = secretProfile.AxialTiltDeg;
            float spinDegPerSec = PlanetOrbitalPhysicsCatalog.ComputeSpinDegPerSec(secretProfile.RotationPeriodHours);
            float meanAnom0 = PlanetOrbitalPhysicsCatalog.WrapAngleRad(initialAngleRad);

            var ringGo = new GameObject("OrbitRing_SecretPlanetAether");
            ringGo.transform.SetParent(parent, false);
            var lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 72;
            lr.startWidth = 0.12f;
            lr.endWidth = 0.12f;
            lr.material = _lineMat;
            Color orbitCol = new Color(0.84f, 0.48f, 1.00f, 0.42f);
            lr.startColor = orbitCol;
            lr.endColor = orbitCol;
            for (int i = 0; i < 72; i++)
            {
                float eccAnom = (i / 72f) * Mathf.PI * 2f;
                CosmicVec3 pt = PlanetOrbitalPhysicsCatalog.SampleKeplerOrbitPoint3D(
                    orbitRadius, eccentricity, inclinationDeg, ascNodeDeg, argPeriDeg, eccAnom);
                lr.SetPosition(i, new Vector3(pt.X, pt.Y, pt.Z));
            }
            _secretPlanetOrbitRingGo = ringGo;

            var pivot = new GameObject("SecretPlanet_Aether_OrbitPivot").transform;
            pivot.SetParent(parent, false);
            _secretPlanetPivotGo = pivot.gameObject;

            var tiltHolder = new GameObject("AxialTilt").transform;
            tiltHolder.SetParent(pivot, false);
            tiltHolder.localRotation = Quaternion.Euler(0f, 0f, -axialTiltDeg);

            GameObject visual = null;
            var prefab = Resources.Load<GameObject>(SecretPlanetBiomeRegistry.ModelResourcePath);
            if (prefab != null)
            {
                visual = Instantiate(prefab, tiltHolder);
                visual.name = "SecretPlanet_Aether_Mesh";
            }
            if (visual == null)
            {
                visual = InstantiateSpaceProp("Models/SpaceProps/space_target_planet_beacon", "SecretPlanet_Aether_FallbackSphere",
                    tiltHolder, secondaryResourcePath: null, fallbackSmoothSphere: true);
                visual.transform.localScale = Vector3.one * 2.0f;
            }
            StripCollidersRecursive(visual);

            Material surfaceMat = SecretPlanetMaterialFactory.CreateExteriorMaterial(sunRef, _litTemplate);
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = surfaceMat;
                r.sharedMaterials = mats;
            }

            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = visual.transform.localScale * planetScale;

            // Halo atmosférico Fresnel violeta-dourado
            var secretLook = new PlanetSurfaceLook
            {
                TextureIndex = 12,
                AtmosphereColor = new Color(0.78f, 0.44f, 1.00f, 1f),
                AtmospherePower = 2.6f,
                AtmosphereIntensity = 1.48f
            };
            Material atmoMat = AttachAtmosphereHalo(tiltHolder, visual, secretLook, sunRef, planetScale);

            // 2 Faixas de Chamas de Plasma Cósmico giratórias (textura compartilhada secret_planet_plasma_ribbon)
            Mesh bandMesh = SecretPlanetMaterialFactory.BuildOpenCylinderRibbonMesh(radius: 1.24f * planetScale, height: 0.66f * planetScale, segments: 56);
            for (int b = 0; b < 2; b++)
            {
                var ribGo = new GameObject($"SecretPlanet_PlasmaRibbon_{b + 1}");
                ribGo.transform.SetParent(tiltHolder, false);
                ribGo.transform.localRotation = b == 0
                    ? Quaternion.Euler(24f, -30f, 14f)
                    : Quaternion.Euler(-28f, 45f, -22f);
                var mf = ribGo.AddComponent<MeshFilter>();
                mf.sharedMesh = bandMesh;
                var mr = ribGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = SecretPlanetMaterialFactory.CreatePlasmaRibbonMaterial(
                    scrollSpeedU: b == 0 ? 0.16f : -0.12f,
                    intensity: b == 0 ? 2.10f : 1.55f);
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _secretPlanetPlasmaRibbons.Add(ribGo.transform);
            }

            // Anel Orbital Holográfico Dourado-Ciano (textura compartilhada secret_planet_orbital_ring + colar 3D AAA)
            var scanRing = new GameObject("SecretPlanet_OrbitalScannerRing");
            scanRing.transform.SetParent(tiltHolder, false);
            scanRing.transform.localPosition = Vector3.zero;
            scanRing.transform.localRotation = Quaternion.Euler(72f, -14f, 0f);
            scanRing.transform.localScale = Vector3.one * (3.35f * planetScale);
            var scanMf = scanRing.AddComponent<MeshFilter>();
            scanMf.sharedMesh = GetOrCreateUnitQuadMesh();
            var scanMr = scanRing.AddComponent<MeshRenderer>();
            scanMr.sharedMaterial = SecretPlanetMaterialFactory.CreateOrbitalRingMaterial(1.75f);
            scanMr.shadowCastingMode = ShadowCastingMode.Off;
            scanMr.receiveShadows = false;

            var collar = InstantiateSpaceProp("Models/SpaceProps/space_starmap_warp_ring", "SecretPlanet_OrbitalCollar3D", scanRing.transform);
            collar.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            collar.transform.localScale = new Vector3(1.02f, 0.18f, 1.02f);
            var collarMat = CreateTransparentGlowMaterial(
                new Color(1.00f, 0.84f, 0.36f, 0.42f),
                new Color(1.40f, 1.15f, 0.48f, 0.42f));
            ApplyMaterialToAllRenderers(collar, collarMat, castShadows: false, receiveShadows: false);
            _secretPlanetOrbitalScannerRing = scanRing.transform;

            var col = pivot.gameObject.AddComponent<SphereCollider>();
            col.radius = Mathf.Max(2.2f, planetScale * 1.25f);
            var tag = pivot.gameObject.AddComponent<PlanetMarkerTag>();
            tag.PlanetId = SecretPlanetBiomeRegistry.SecretPlanetId;

            _planetRoots[SecretPlanetBiomeRegistry.SecretPlanetId] = pivot.gameObject;
            _orbitingBodies.Add(new OrbitingBody
            {
                Pivot = pivot,
                TiltHolder = tiltHolder,
                SpinTransform = visual.transform,
                SunReference = sunRef,
                PlanetMaterial = surfaceMat,
                AtmosphereMaterial = atmoMat,
                SemiMajorAxis = orbitRadius,
                Eccentricity = eccentricity,
                InclinationDeg = inclinationDeg,
                LongitudeOfAscendingNodeDeg = ascNodeDeg,
                ArgumentOfPeriapsisDeg = argPeriDeg,
                MeanAnomalyRad = meanAnom0,
                CurrentAngleRad = meanAnom0,
                AngularSpeedRadPerSec = ComputeKeplerianAngularSpeed(orbitRadius, 8.8f),
                AxialTiltDeg = axialTiltDeg,
                AxialSpinDegPerSec = spinDegPerSec,
                NavigablePlanetId = SecretPlanetBiomeRegistry.SecretPlanetId
            });

            SetSecretPlanetUnlocked(initiallyVisible);
        }

        private void BuildRadiantSun(
            Transform parent,
            string sunName,
            float radius,
            Color coreCol,
            Color coronaCol,
            float emissionBoost,
            bool addLight,
            out Transform coronaTransform)
        {
            Mesh smoothMesh = SpaceFlightWorld3DController.BuildSmoothStarSphereMesh(sunName + "_SmoothMesh", 44, 32);

            var sunGo = new GameObject(sunName);
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.localScale = Vector3.one * (radius * 2f);
            sunGo.AddComponent<MeshFilter>().sharedMesh = smoothMesh;
            var sunMr = sunGo.AddComponent<MeshRenderer>();
            sunMr.shadowCastingMode = ShadowCastingMode.Off;
            sunMr.receiveShadows = false;

            var surfaceShader = Resources.Load<Shader>(SpaceFlightWorld3DController.SunSurfaceShaderResource)
                             ?? Shader.Find("PlanetDiscover/Environment/RealisticSunSurface");
            var coronaShader = Resources.Load<Shader>(SpaceFlightWorld3DController.SunCoronaShaderResource)
                            ?? Shader.Find("PlanetDiscover/Environment/RealisticSunCorona");
            var photoTex = Resources.Load<Texture2D>(SpaceFlightWorld3DController.SunPhotosphereTexResource);
            var turbTex = Resources.Load<Texture2D>(SpaceFlightWorld3DController.SunTurbulenceTexResource) ?? photoTex;

            if (surfaceShader != null)
            {
                var coreMat = new Material(surfaceShader) { name = sunName + "_PhotosphereMat" };
                if (photoTex != null && coreMat.HasProperty("_PhotosphereMap")) coreMat.SetTexture("_PhotosphereMap", photoTex);
                if (turbTex != null && coreMat.HasProperty("_TurbulenceMap")) coreMat.SetTexture("_TurbulenceMap", turbTex);
                if (coreMat.HasProperty("_PlasmaMidColor")) coreMat.SetColor("_PlasmaMidColor", new Color(coreCol.r * 1.85f, coreCol.g * 0.72f, coreCol.b * 0.18f, 1f));
                if (coreMat.HasProperty("_FlareHotColor")) coreMat.SetColor("_FlareHotColor", new Color(coreCol.r * 2.95f, coreCol.g * 2.35f, coreCol.b * 1.15f, 1f));
                if (coreMat.HasProperty("_EmissionIntensity")) coreMat.SetFloat("_EmissionIntensity", Mathf.Clamp(emissionBoost * 0.48f, 0.9f, 1.6f));
                sunMr.sharedMaterial = coreMat;
            }
            else
            {
                var coreMat = new Material(_litTemplate);
                coreMat.SetColor("_BaseColor", coreCol);
                coreMat.EnableKeyword("_EMISSION");
                coreMat.SetColor("_EmissionColor", coreCol * emissionBoost);
                sunMr.sharedMaterial = coreMat;
            }

            // Coroa solar volumétrica aditiva suave (sem borda dura!)
            var corona = new GameObject(sunName + "_Corona");
            corona.transform.SetParent(sunGo.transform, false);
            corona.transform.localScale = Vector3.one * 1.28f;
            corona.AddComponent<MeshFilter>().sharedMesh = smoothMesh;
            var corMr = corona.AddComponent<MeshRenderer>();
            corMr.shadowCastingMode = ShadowCastingMode.Off;
            corMr.receiveShadows = false;
            if (coronaShader != null)
            {
                var cMat = new Material(coronaShader) { name = sunName + "_CoronaMat" };
                if (turbTex != null && cMat.HasProperty("_NoiseTex")) cMat.SetTexture("_NoiseTex", turbTex);
                if (cMat.HasProperty("_InnerColor")) cMat.SetColor("_InnerColor", new Color(coronaCol.r * 2.6f, coronaCol.g * 1.6f, coronaCol.b * 0.45f, 1f));
                if (cMat.HasProperty("_OuterColor")) cMat.SetColor("_OuterColor", new Color(coronaCol.r * 1.8f, coronaCol.g * 0.55f, coronaCol.b * 0.12f, 1f));
                if (cMat.HasProperty("_EdgeFalloff")) cMat.SetFloat("_EdgeFalloff", 3.8f);
                if (cMat.HasProperty("_Intensity")) cMat.SetFloat("_Intensity", 1.05f);
                if (cMat.HasProperty("_Alpha")) cMat.SetFloat("_Alpha", 0.72f);
                corMr.sharedMaterial = cMat;
            }
            else
            {
                corMr.sharedMaterial = CreateTransparentGlowMaterial(coronaCol, coronaCol * (emissionBoost * 0.75f));
            }
            coronaTransform = corona.transform;

            if (addLight)
            {
                var lightGo = new GameObject(sunName + "_PointLight");
                lightGo.transform.SetParent(sunGo.transform, false);
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = coreCol;
                l.intensity = 4.2f;
                l.range = 120f;
                l.shadows = LightShadows.None;
            }
        }

        private void BuildSpiralGalaxyArms(Transform parent, Color tint, float armRadius, int starsPerArm)
        {
            var starMat = new Material(_litTemplate);
            starMat.SetColor("_BaseColor", tint);
            starMat.EnableKeyword("_EMISSION");
            starMat.SetColor("_EmissionColor", tint * 2.0f);
            starMat.enableInstancing = true;

            for (int arm = 0; arm < 2; arm++)
            {
                float armOffset = arm * Mathf.PI;
                for (int i = 1; i <= starsPerArm; i++)
                {
                    float u = i / (float)starsPerArm;
                    float r = 6.5f + u * armRadius;
                    float ang = armOffset + u * 3.1f;
                    var dot = InstantiateSpaceProp("Models/SpaceProps/space_starmap_node", $"SpiralArmNode_{arm}_{i}", parent);
                    dot.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, (u - 0.5f) * 1.6f, Mathf.Sin(ang) * r);
                    dot.transform.localScale = Vector3.one * Mathf.Lerp(1.5f, 0.55f, u);
                    ApplyMaterialToAllRenderers(dot, starMat, castShadows: false, receiveShadows: false);
                }
            }
        }

        private void BuildDistantUniversalSunLightBeacon(Transform parent)
        {
            // Na Fase 5 (Universo Completo), TUDO é oculto — apenas o farol de luz pura e distante do Grande Sol Universal!
            var core = InstantiateSpaceProp("Models/SpaceProps/space_solar_eruption_core", "UniversalCentralSun_PureLight", parent);
            core.transform.localPosition = Vector3.zero;
            core.transform.localScale = Vector3.one * 7.5f;
            var coreMat = new Material(_litTemplate);
            coreMat.SetColor("_BaseColor", Color.white);
            coreMat.EnableKeyword("_EMISSION");
            coreMat.SetColor("_EmissionColor", new Color(4.5f, 4.2f, 3.4f));
            ApplyMaterialToAllRenderers(core, coreMat, castShadows: false, receiveShadows: false);
            _universalLightCore = core.transform;

            var halo = InstantiateSpaceProp("Models/SpaceProps/space_skill_aegis_dome", "UniversalCentralSun_DistantGlow", parent);
            halo.transform.localPosition = Vector3.zero;
            halo.transform.localScale = Vector3.one * 24f;
            var haloMat = CreateTransparentGlowMaterial(
                new Color(1.00f, 0.96f, 0.82f, 0.22f),
                new Color(1.80f, 1.65f, 1.25f, 0.22f));
            ApplyMaterialToAllRenderers(halo, haloMat, castShadows: false, receiveShadows: false);
            _universalLightHalo = halo.transform;

            // 6 feixes finos de luz estelar cruzando a escuridão misteriosa do universo
            for (int r = 0; r < 3; r++)
            {
                var ray = InstantiateSpaceProp("Models/SpaceProps/space_starmap_route_pylon", $"UniversalLightRay_{r}", parent);
                ray.transform.localPosition = Vector3.zero;
                ray.transform.localRotation = Quaternion.Euler(0f, r * 60f + 90f, 0f);
                ray.transform.localScale = new Vector3(0.45f, 0.45f, 115f);
                var rayMat = CreateTransparentGlowMaterial(
                    new Color(1.00f, 0.96f, 0.85f, 0.26f),
                    new Color(2.20f, 2.00f, 1.50f, 0.26f));
                ApplyMaterialToAllRenderers(ray, rayMat, castShadows: false, receiveShadows: false);
                _universalLightRays.Add(ray.transform);
            }
        }

        private void BuildShipAndSelectionMarkers(Transform parent)
        {
            _shipMarker = InstantiateSpaceProp("Models/Buildings/mothership_droplet_flight", "StarshipMarker", parent,
                secondaryResourcePath: "Models/SpaceProps/space_starmap_route_pylon");
            _shipMarker.transform.localScale = Vector3.one * 0.48f;
            var shipMat = new Material(_litTemplate);
            shipMat.SetColor("_BaseColor", Color.white);
            shipMat.EnableKeyword("_EMISSION");
            shipMat.SetColor("_EmissionColor", new Color(0.2f, 1.5f, 1.9f));
            ApplyMaterialToAllRenderers(_shipMarker, shipMat, castShadows: false, receiveShadows: false);

            _selectionRing = InstantiateSpaceProp("Models/SpaceProps/space_starmap_warp_ring", "SelectionRing", parent);
            _selectionRing.transform.localScale = new Vector3(4.2f, 1.0f, 4.2f);
            var selMat = new Material(_litTemplate);
            selMat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.2f));
            selMat.EnableKeyword("_EMISSION");
            selMat.SetColor("_EmissionColor", new Color(1.8f, 1.4f, 0.2f));
            ApplyMaterialToAllRenderers(_selectionRing, selMat, castShadows: false, receiveShadows: false);
        }

        private void BuildDeepCosmicStarfield(int seed)
        {
            _deepStarfieldRoot = new GameObject("DeepCosmicStarfield").transform;
            _deepStarfieldRoot.SetParent(_root, false);

            var starMatBg = new Material(_litTemplate);
            starMatBg.SetColor("_BaseColor", Color.white);
            starMatBg.EnableKeyword("_EMISSION");
            starMatBg.SetColor("_EmissionColor", new Color(1.5f, 1.7f, 2.2f));
            starMatBg.enableInstancing = true;

            var rng = new System.Random(seed + 999);
            for (int i = 0; i < 85; i++)
            {
                var dot = InstantiateSpaceProp("Models/SpaceProps/space_starmap_node", $"DeepStarNode_{i}", _deepStarfieldRoot);
                Vector3 dir = new Vector3((float)(rng.NextDouble() * 2 - 1), (float)(rng.NextDouble() * 1.2 - 0.6), (float)(rng.NextDouble() * 2 - 1)).normalized;
                float dist = 90f + (float)rng.NextDouble() * 240f;
                dot.transform.position = dir * dist;
                dot.transform.localScale = Vector3.one * (0.35f + (float)rng.NextDouble() * 0.45f);
                ApplyMaterialToAllRenderers(dot, starMatBg, castShadows: false, receiveShadows: false);
            }
        }

        private static GameObject InstantiateSpaceProp(
            string resourcePath,
            string objName,
            Transform parent,
            string secondaryResourcePath = "Models/SpaceProps/space_starmap_node",
            bool fallbackSmoothSphere = false)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null && !string.IsNullOrEmpty(secondaryResourcePath))
                prefab = Resources.Load<GameObject>(secondaryResourcePath);
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, parent);
                go.name = objName;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                StripCollidersRecursive(go);
            }
            else
            {
                go = new GameObject(objName);
                go.transform.SetParent(parent, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = fallbackSmoothSphere ? GetOrCreateHaloSphereMesh() : GetOrCreateUnitQuadMesh();
                go.AddComponent<MeshRenderer>();
            }
            return go;
        }

        private static Mesh GetOrCreateHaloSphereMesh()
        {
            if (_sharedHaloSphereMesh == null)
                _sharedHaloSphereMesh = SpaceFlightWorld3DController.BuildSmoothStarSphereMesh("StarMap_AtmosphereHaloMesh", 36, 24);
            return _sharedHaloSphereMesh;
        }

        private static Mesh GetOrCreateUnitQuadMesh()
        {
            if (_sharedUnitQuadMesh != null) return _sharedUnitQuadMesh;
            var mesh = new Mesh { name = "StarMap_UnitQuadMesh" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f)
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.colors32 = new[]
            {
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            _sharedUnitQuadMesh = mesh;
            return _sharedUnitQuadMesh;
        }

        private static void StripCollidersRecursive(GameObject root)
        {
            if (root == null) return;
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null) SafeDestroy(cols[i]);
        }

        private static void ApplyMaterialToAllRenderers(GameObject root, Material mat, bool castShadows, bool receiveShadows)
        {
            if (root == null || mat == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                int count = r.sharedMaterials != null && r.sharedMaterials.Length > 0 ? r.sharedMaterials.Length : 1;
                var mats = new Material[count];
                for (int m = 0; m < count; m++) mats[m] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = receiveShadows;
            }
        }

        private void DrawOrbitRing(
            Transform parent,
            float semiMajor,
            float ecc,
            float incDeg,
            Color color,
            int segments,
            float longitudeOfAscendingNodeDeg = 0f,
            float argumentOfPeriapsisDeg = 0f)
        {
            var go = new GameObject("OrbitRing");
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = segments;
            lr.startWidth = 0.09f;
            lr.endWidth = 0.09f;
            lr.material = _lineMat;
            lr.startColor = color;
            lr.endColor = color;
            for (int i = 0; i < segments; i++)
            {
                float eccAnom = (i / (float)segments) * Mathf.PI * 2f;
                CosmicVec3 pt = PlanetOrbitalPhysicsCatalog.SampleKeplerOrbitPoint3D(
                    semiMajor, ecc, incDeg, longitudeOfAscendingNodeDeg, argumentOfPeriapsisDeg, eccAnom);
                lr.SetPosition(i, new Vector3(pt.X, pt.Y, pt.Z));
            }
        }

        private Material CreateTransparentGlowMaterial(Color baseCol, Color emCol)
        {
            var m = new Material(_transparentTemplate);
            m.SetColor("_BaseColor", baseCol);
            m.SetFloat("_Surface", 1f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emCol);
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        private void ApplyPhaseVisibility()
        {
            if (_phase1LocalSystemRoot == null) return;

            bool isPhase5 = CurrentPhase == CosmicZoomPhase.Phase5_FullUniverseMystery;

            // Fase 5: TUDO oculto! Apenas a luz distante do Grande Sol Central do Universo!
            _phase1LocalSystemRoot.gameObject.SetActive(!isPhase5 && CurrentPhase <= CosmicZoomPhase.Phase2_NeighborSolarSystems);
            if (_phase2GalacticNeighborsRoot != null)
                _phase2GalacticNeighborsRoot.gameObject.SetActive(!isPhase5 && CurrentPhase >= CosmicZoomPhase.Phase2_NeighborSolarSystems && CurrentPhase <= CosmicZoomPhase.Phase3_GalaxyCluster);
            if (_phase3GalaxyClusterRoot != null)
                _phase3GalaxyClusterRoot.gameObject.SetActive(!isPhase5 && CurrentPhase >= CosmicZoomPhase.Phase3_GalaxyCluster && CurrentPhase <= CosmicZoomPhase.Phase4_UniversalQuadrant);
            if (_phase4QuadrantRoot != null)
                _phase4QuadrantRoot.gameObject.SetActive(!isPhase5 && CurrentPhase == CosmicZoomPhase.Phase4_UniversalQuadrant);
            if (_phase5UniversalSunBeaconRoot != null)
                _phase5UniversalSunBeaconRoot.gameObject.SetActive(isPhase5);
            if (_deepStarfieldRoot != null)
                _deepStarfieldRoot.gameObject.SetActive(!isPhase5);
        }

        public void StepAllOrbits(float dt)
        {
            _cosmicClock += Mathf.Max(0f, dt);

            for (int i = 0; i < _orbitingBodies.Count; i++)
            {
                var b = _orbitingBodies[i];
                if (b.Pivot == null) continue;
                b.MeanAnomalyRad = PlanetOrbitalPhysicsCatalog.WrapAngleRad(b.MeanAnomalyRad + b.AngularSpeedRadPerSec * dt);
                b.CurrentAngleRad = b.MeanAnomalyRad;
                PlanetOrbitalPhysicsCatalog.EvaluateKeplerOrbit3D(
                    b.SemiMajorAxis,
                    b.Eccentricity,
                    b.InclinationDeg,
                    b.LongitudeOfAscendingNodeDeg,
                    b.ArgumentOfPeriapsisDeg,
                    b.MeanAnomalyRad,
                    b.AngularSpeedRadPerSec,
                    out CosmicVec3 kPos,
                    out _,
                    out _,
                    out _,
                    out _);
                b.Pivot.localPosition = new Vector3(kPos.X, kPos.Y, kPos.Z);
                if (b.SpinTransform != null && Mathf.Abs(b.AxialSpinDegPerSec) > 0.01f)
                    b.SpinTransform.Rotate(Vector3.up, b.AxialSpinDegPerSec * dt, Space.Self);

                if (b.SunReference != null)
                {
                    Vector3 sunPos = b.SunReference.position;
                    Vector4 sunVec = new Vector4(sunPos.x, sunPos.y, sunPos.z, 1f);
                    if (b.PlanetMaterial != null && b.PlanetMaterial.HasProperty("_SunWorldPos"))
                        b.PlanetMaterial.SetVector("_SunWorldPos", sunVec);
                    if (b.AtmosphereMaterial != null && b.AtmosphereMaterial.HasProperty("_SunWorldPos"))
                        b.AtmosphereMaterial.SetVector("_SunWorldPos", sunVec);
                }
            }

            if (_localSunCorona != null) _localSunCorona.Rotate(Vector3.up, 8f * dt, Space.Self);
            if (_galacticSunCorona != null) _galacticSunCorona.Rotate(Vector3.up, 5f * dt, Space.Self);

            if (_secretPlanetOrbitalScannerRing != null && _secretPlanetOrbitalScannerRing.gameObject.activeInHierarchy)
                _secretPlanetOrbitalScannerRing.Rotate(Vector3.forward, -14f * dt, Space.Self);
            for (int sr = 0; sr < _secretPlanetPlasmaRibbons.Count; sr++)
            {
                var rib = _secretPlanetPlasmaRibbons[sr];
                if (rib != null && rib.gameObject.activeInHierarchy)
                    rib.Rotate(Vector3.up, (sr % 2 == 0 ? 18f : -13.5f) * dt, Space.Self);
            }

            // Atualiza nave orbitando o planeta atual e anel de seleção no planeta clicado
            if (_shipMarker != null && !string.IsNullOrEmpty(_currentPlanetId) && _planetRoots.TryGetValue(_currentPlanetId, out var curGo) && curGo != null)
            {
                Vector3 orbitOff = new Vector3(Mathf.Cos(_cosmicClock * 1.4f) * 2.4f, 1.9f, Mathf.Sin(_cosmicClock * 1.4f) * 2.4f);
                _shipMarker.transform.position = curGo.transform.position + orbitOff;
                _shipMarker.transform.Rotate(Vector3.up, 55f * dt, Space.World);
            }

            if (_selectionRing != null && !string.IsNullOrEmpty(_selectedPlanetId) && _planetRoots.TryGetValue(_selectedPlanetId, out var selGo) && selGo != null)
            {
                _selectionRing.transform.position = selGo.transform.position + new Vector3(0f, -1.75f, 0f);
            }

            // Pulso sutil e misterioso da Luz do Grande Sol Universal na Fase 5
            if (_universalLightCore != null && _phase5UniversalSunBeaconRoot != null && _phase5UniversalSunBeaconRoot.gameObject.activeSelf)
            {
                float pulse = 1.0f + Mathf.Sin(_cosmicClock * 1.6f) * 0.12f;
                _universalLightCore.localScale = Vector3.one * (7.5f * pulse);
                if (_universalLightHalo != null)
                    _universalLightHalo.localScale = Vector3.one * (24f * (1.0f + Mathf.Sin(_cosmicClock * 1.1f) * 0.18f));
                for (int r = 0; r < _universalLightRays.Count; r++)
                    _universalLightRays[r].Rotate(Vector3.up, (3.5f + r * 1.5f) * dt, Space.Self);
            }
        }

        private void Update()
        {
            if (_root == null || !_root.gameObject.activeSelf) return;
            StepAllOrbits(Time.deltaTime);
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
