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

        private sealed class OrbitingBody
        {
            public Transform Pivot;
            public Transform SpinTransform;
            public float SemiMajorAxis;
            public float Eccentricity;
            public float InclinationDeg;
            public float CurrentAngleRad;
            public float AngularSpeedRadPerSec;
            public float AxialSpinDegPerSec;
            public string NavigablePlanetId;
        }

        private PixelArtGenerator _art;
        private Material _litTemplate;
        private Material _transparentTemplate;
        private Material _lineMat;
        private Transform _root;

        // Raízes das 5 fases hierárquicas
        private Transform _phase1LocalSystemRoot;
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

        private readonly Dictionary<string, GameObject> _planetRoots = new Dictionary<string, GameObject>();
        private readonly List<OrbitingBody> _orbitingBodies = new List<OrbitingBody>();

        private string _currentPlanetId;
        private string _selectedPlanetId;
        private float _cosmicClock;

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
        /// Calcula a posição local 3D de um corpo em órbita elíptica inclinada real.
        /// </summary>
        public static Vector3 EvaluateKeplerianOrbitPosition(float semiMajorAxis, float eccentricity, float inclinationDeg, float angleRad)
        {
            float e = Mathf.Clamp(eccentricity, 0f, 0.35f);
            float b = semiMajorAxis * Mathf.Sqrt(1f - e * e);
            float x = Mathf.Cos(angleRad) * semiMajorAxis - (semiMajorAxis * e * 0.45f);
            float z = Mathf.Sin(angleRad) * b;
            float incRad = inclinationDeg * Mathf.Deg2Rad;
            float y = Mathf.Sin(angleRad) * semiMajorAxis * Mathf.Sin(incRad);
            return new Vector3(x, y, z);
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

        public void BuildOrRefresh(StarGalaxySystem galaxy, string selectedPlanetId)
        {
            if (_root == null || _art == null || galaxy == null) return;

            for (int i = _root.childCount - 1; i >= 0; i--)
                SafeDestroy(_root.GetChild(i).gameObject);

            _planetRoots.Clear();
            _orbitingBodies.Clear();
            _universalLightRays.Clear();

            _currentPlanetId = galaxy.GetCurrentPlanet()?.PlanetId;
            _selectedPlanetId = selectedPlanetId ?? _currentPlanetId;

            // =========================================================================
            // FASE 1: SISTEMA SOLAR LOCAL (Sol Local + 5 Planetas Navegáveis + 6 Exoplanetas = 11 Modelos 3D!)
            // =========================================================================
            _phase1LocalSystemRoot = new GameObject("Phase1_LocalSolarSystem").transform;
            _phase1LocalSystemRoot.SetParent(_root, false);

            BuildRadiantSun(_phase1LocalSystemRoot, "LocalSolarSystemSun", radius: 4.8f,
                coreCol: new Color(1.00f, 0.92f, 0.56f),
                coronaCol: new Color(1.00f, 0.54f, 0.12f, 0.42f),
                emissionBoost: 2.4f, addLight: true, out _localSunCorona);

            // 1.1) Os 5 planetas navegáveis do jogo (usando os modelos 3D planet_1..5 com órbitas Keplerianas reais!)
            float[] navRadii = { 10.5f, 15.8f, 21.6f, 27.8f, 34.2f };
            float[] navScales = { 1.35f, 1.48f, 1.58f, 1.65f, 1.72f };
            float[] navAngles = { 0.45f, 1.85f, 3.15f, 4.65f, 5.55f };
            float[] navTilts = { 23.4f, 14.0f, 26.7f, 11.2f, 19.5f };

            for (int i = 0; i < galaxy.Planets.Count; i++)
            {
                var p = galaxy.Planets[i];
                int modelIdx = (i % 11) + 1;
                float r = i < navRadii.Length ? navRadii[i] : (38f + (i - navRadii.Length) * 6f);
                float sc = i < navScales.Length ? navScales[i] : 1.45f;
                float ang = i < navAngles.Length ? navAngles[i] : (i * 1.15f);
                float tilt = i < navTilts.Length ? navTilts[i] : 18f;

                var body = SpawnOrbitingPlanet(
                    _phase1LocalSystemRoot,
                    $"Planet_{p.Name}",
                    modelIdx,
                    pbrFallbackStem: null,
                    orbitRadius: r,
                    eccentricity: 0.04f + (i % 3) * 0.02f,
                    inclinationDeg: (i % 2 == 0 ? 1f : -1f) * (1.8f + i * 0.6f),
                    initialAngleRad: ang,
                    baseKeplerRate: 9.5f,
                    planetScale: sc,
                    axialTiltDeg: tilt,
                    axialSpinDegPerSec: 18f + (i % 4) * 5f,
                    orbitLineColor: new Color(0.28f, 0.72f, 1.00f, 0.26f),
                    navigablePlanetId: p.PlanetId);

                _planetRoots[p.PlanetId] = body.Pivot.gameObject;
            }

            // 1.2) Mais 6 planetas/mundos extras usando os modelos 3D planet_6..11 para compor um Sistema Solar completo e rico!
            string[] extraNames = { "Mercurio-IX", "Veridia", "Glacius", "Krypton-B", "Aurelia", "Nyx-Outer" };
            float[] extraRadii = { 7.6f, 13.0f, 18.6f, 24.5f, 31.0f, 38.5f };
            float[] extraScales = { 0.85f, 1.10f, 1.22f, 1.38f, 1.52f, 1.18f };
            for (int e = 0; e < 6; e++)
            {
                int modelIdx = 6 + e; // planet_6 .. planet_11
                SpawnOrbitingPlanet(
                    _phase1LocalSystemRoot,
                    $"ExoPlanet_{extraNames[e]}",
                    modelIdx,
                    pbrFallbackStem: null,
                    orbitRadius: extraRadii[e],
                    eccentricity: 0.05f + (e % 2) * 0.03f,
                    inclinationDeg: (e % 2 == 0 ? -1f : 1f) * (2.2f + e * 0.7f),
                    initialAngleRad: 1.05f + e * 1.08f,
                    baseKeplerRate: 9.5f,
                    planetScale: extraScales[e],
                    axialTiltDeg: 10f + e * 4.5f,
                    axialSpinDegPerSec: 14f + e * 4f,
                    orbitLineColor: new Color(0.45f, 0.62f, 0.88f, 0.16f),
                    navigablePlanetId: null);
            }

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
            string[] pbrPlanetTextures = { "ground_sand", "ground_ice", "ground_rock", "ground_crystal", "ground_water", "ground_terracotta", "ground_snow" };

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
                    CurrentAngleRad = startAng,
                    AngularSpeedRadPerSec = ComputeKeplerianAngularSpeed(galOrbitR, 14f),
                    AxialSpinDegPerSec = 0f
                });

                // 3 a 4 planetas texturizados orbitando o Sol de cada sistema vizinho!
                int pCount = 3 + (s % 2);
                for (int k = 0; k < pCount; k++)
                {
                    int modelIdx = ((s * 3 + k) % 11) + 1;
                    string pbrTex = (k == pCount - 1) ? pbrPlanetTextures[(s + k) % pbrPlanetTextures.Length] : null;
                    SpawnOrbitingPlanet(
                        sysPivot,
                        $"Neighbor_{s + 1}_Planet_{k + 1}",
                        pbrTex == null ? modelIdx : 0,
                        pbrFallbackStem: pbrTex,
                        orbitRadius: 5.5f + k * 2.8f,
                        eccentricity: 0.04f,
                        inclinationDeg: (k % 2 == 0 ? 3f : -3f),
                        initialAngleRad: k * 1.9f + s,
                        baseKeplerRate: 8.5f,
                        planetScale: 0.82f + (k % 3) * 0.22f,
                        axialTiltDeg: 15f + k * 5f,
                        axialSpinDegPerSec: 22f + k * 6f,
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

        private OrbitingBody SpawnOrbitingPlanet(
            Transform parent,
            string objName,
            int planetModelIndex,
            string pbrFallbackStem,
            float orbitRadius,
            float eccentricity,
            float inclinationDeg,
            float initialAngleRad,
            float baseKeplerRate,
            float planetScale,
            float axialTiltDeg,
            float axialSpinDegPerSec,
            Color orbitLineColor,
            string navigablePlanetId)
        {
            DrawOrbitRing(parent, orbitRadius, eccentricity, inclinationDeg, orbitLineColor, 64);

            var pivot = new GameObject(objName + "_OrbitPivot").transform;
            pivot.SetParent(parent, false);

            var tiltHolder = new GameObject("AxialTilt").transform;
            tiltHolder.SetParent(pivot, false);
            tiltHolder.localRotation = Quaternion.Euler(0f, 0f, axialTiltDeg);

            GameObject visual = null;
            if (planetModelIndex >= 1 && planetModelIndex <= 11)
            {
                var prefab = Resources.Load<GameObject>($"Models/Planets/planet_{planetModelIndex}");
                if (prefab != null)
                {
                    visual = Instantiate(prefab, tiltHolder);
                    visual.name = objName;
                    ApplyPlanetAtlasMaterial(visual, planetModelIndex);
                }
            }

            if (visual == null)
            {
                visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                visual.name = objName;
                SafeDestroy(visual.GetComponent<Collider>());
                visual.transform.SetParent(tiltHolder, false);
                visual.transform.localScale = Vector3.one * 2.0f;

                var mr = visual.GetComponent<MeshRenderer>();
                if (!string.IsNullOrEmpty(pbrFallbackStem))
                {
                    mr.sharedMaterial = AAAVisualMaterialUpgrader.GetOrCreatePbrMaterial(
                        "CosmicPlanet_" + pbrFallbackStem, pbrFallbackStem, Color.white, 0.08f, 0.38f, 1.15f, new Vector2(2f, 1f));
                }
                else
                {
                    var m = new Material(_litTemplate);
                    m.SetColor("_BaseColor", new Color(0.45f, 0.68f, 0.92f));
                    mr.sharedMaterial = m;
                }
            }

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

            var body = new OrbitingBody
            {
                Pivot = pivot,
                SpinTransform = visual.transform,
                SemiMajorAxis = orbitRadius,
                Eccentricity = eccentricity,
                InclinationDeg = inclinationDeg,
                CurrentAngleRad = initialAngleRad,
                AngularSpeedRadPerSec = ComputeKeplerianAngularSpeed(orbitRadius, baseKeplerRate),
                AxialSpinDegPerSec = axialSpinDegPerSec,
                NavigablePlanetId = navigablePlanetId
            };
            _orbitingBodies.Add(body);
            return body;
        }

        private void ApplyPlanetAtlasMaterial(GameObject planetObj, int planetModelIndex)
        {
            var atlas = Resources.Load<Texture2D>($"Textures/Planets/planet_{planetModelIndex}_tex");
            if (atlas == null) return;

            var mat = new Material(_litTemplate) { name = $"PlanetAtlasMat_{planetModelIndex}" };
            mat.SetTexture("_BaseMap", atlas);
            mat.mainTexture = atlas;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.32f);
            mat.SetFloat("_Metallic", 0.05f);

            foreach (var r in planetObj.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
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
            var sunGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sunGo.name = sunName;
            SafeDestroy(sunGo.GetComponent<Collider>());
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.localScale = Vector3.one * (radius * 2f);

            var coreMat = new Material(_litTemplate);
            coreMat.SetColor("_BaseColor", coreCol);
            coreMat.EnableKeyword("_EMISSION");
            coreMat.SetColor("_EmissionColor", coreCol * emissionBoost);
            sunGo.GetComponent<MeshRenderer>().sharedMaterial = coreMat;

            // Coroa solar translúcida giratória
            var corona = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            corona.name = sunName + "_Corona";
            SafeDestroy(corona.GetComponent<Collider>());
            corona.transform.SetParent(sunGo.transform, false);
            corona.transform.localScale = Vector3.one * 1.24f;
            var cMat = CreateTransparentGlowMaterial(coronaCol, coronaCol * (emissionBoost * 0.75f));
            corona.GetComponent<MeshRenderer>().sharedMaterial = cMat;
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

            for (int arm = 0; arm < 2; arm++)
            {
                float armOffset = arm * Mathf.PI;
                for (int i = 1; i <= starsPerArm; i++)
                {
                    float u = i / (float)starsPerArm;
                    float r = 6.5f + u * armRadius;
                    float ang = armOffset + u * 3.1f;
                    var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    SafeDestroy(dot.GetComponent<Collider>());
                    dot.transform.SetParent(parent, false);
                    dot.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, (u - 0.5f) * 1.6f, Mathf.Sin(ang) * r);
                    dot.transform.localScale = Vector3.one * Mathf.Lerp(1.5f, 0.55f, u);
                    dot.GetComponent<MeshRenderer>().sharedMaterial = starMat;
                }
            }
        }

        private void BuildDistantUniversalSunLightBeacon(Transform parent)
        {
            // Na Fase 5 (Universo Completo), TUDO é oculto — apenas o farol de luz pura e distante do Grande Sol Universal!
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "UniversalCentralSun_PureLight";
            SafeDestroy(core.GetComponent<Collider>());
            core.transform.SetParent(parent, false);
            core.transform.localPosition = Vector3.zero;
            core.transform.localScale = Vector3.one * 7.5f;
            var coreMat = new Material(_litTemplate);
            coreMat.SetColor("_BaseColor", Color.white);
            coreMat.EnableKeyword("_EMISSION");
            coreMat.SetColor("_EmissionColor", new Color(4.5f, 4.2f, 3.4f));
            core.GetComponent<MeshRenderer>().sharedMaterial = coreMat;
            _universalLightCore = core.transform;

            var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            halo.name = "UniversalCentralSun_DistantGlow";
            SafeDestroy(halo.GetComponent<Collider>());
            halo.transform.SetParent(parent, false);
            halo.transform.localPosition = Vector3.zero;
            halo.transform.localScale = Vector3.one * 24f;
            halo.GetComponent<MeshRenderer>().sharedMaterial = CreateTransparentGlowMaterial(
                new Color(1.00f, 0.96f, 0.82f, 0.22f),
                new Color(1.80f, 1.65f, 1.25f, 0.22f));
            _universalLightHalo = halo.transform;

            // 6 feixes finos de luz estelar cruzando a escuridão misteriosa do universo
            for (int r = 0; r < 3; r++)
            {
                var ray = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ray.name = $"UniversalLightRay_{r}";
                SafeDestroy(ray.GetComponent<Collider>());
                ray.transform.SetParent(parent, false);
                ray.transform.localPosition = Vector3.zero;
                ray.transform.localRotation = Quaternion.Euler(0f, r * 60f, 0f);
                ray.transform.localScale = new Vector3(115f, 0.45f, 0.45f);
                ray.GetComponent<MeshRenderer>().sharedMaterial = CreateTransparentGlowMaterial(
                    new Color(1.00f, 0.96f, 0.85f, 0.26f),
                    new Color(2.20f, 2.00f, 1.50f, 0.26f));
                _universalLightRays.Add(ray.transform);
            }
        }

        private void BuildShipAndSelectionMarkers(Transform parent)
        {
            _shipMarker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _shipMarker.name = "StarshipMarker";
            SafeDestroy(_shipMarker.GetComponent<Collider>());
            _shipMarker.transform.SetParent(parent, false);
            _shipMarker.transform.localScale = new Vector3(0.85f, 0.42f, 1.45f);
            var shipMat = new Material(_litTemplate);
            shipMat.SetColor("_BaseColor", Color.white);
            shipMat.EnableKeyword("_EMISSION");
            shipMat.SetColor("_EmissionColor", new Color(0.2f, 1.5f, 1.9f));
            _shipMarker.GetComponent<MeshRenderer>().sharedMaterial = shipMat;

            _selectionRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _selectionRing.name = "SelectionRing";
            SafeDestroy(_selectionRing.GetComponent<Collider>());
            _selectionRing.transform.SetParent(parent, false);
            _selectionRing.transform.localScale = new Vector3(4.2f, 0.08f, 4.2f);
            var selMat = new Material(_litTemplate);
            selMat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.2f));
            selMat.EnableKeyword("_EMISSION");
            selMat.SetColor("_EmissionColor", new Color(1.8f, 1.4f, 0.2f));
            _selectionRing.GetComponent<MeshRenderer>().sharedMaterial = selMat;
        }

        private void BuildDeepCosmicStarfield(int seed)
        {
            _deepStarfieldRoot = new GameObject("DeepCosmicStarfield").transform;
            _deepStarfieldRoot.SetParent(_root, false);

            var starMatBg = new Material(_litTemplate);
            starMatBg.SetColor("_BaseColor", Color.white);
            starMatBg.EnableKeyword("_EMISSION");
            starMatBg.SetColor("_EmissionColor", new Color(1.5f, 1.7f, 2.2f));

            var rng = new System.Random(seed + 999);
            for (int i = 0; i < 85; i++)
            {
                var dot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                SafeDestroy(dot.GetComponent<Collider>());
                dot.transform.SetParent(_deepStarfieldRoot, false);
                Vector3 dir = new Vector3((float)(rng.NextDouble() * 2 - 1), (float)(rng.NextDouble() * 1.2 - 0.6), (float)(rng.NextDouble() * 2 - 1)).normalized;
                float dist = 90f + (float)rng.NextDouble() * 240f;
                dot.transform.position = dir * dist;
                dot.transform.localScale = Vector3.one * (0.35f + (float)rng.NextDouble() * 0.45f);
                dot.GetComponent<MeshRenderer>().sharedMaterial = starMatBg;
            }
        }

        private void DrawOrbitRing(Transform parent, float semiMajor, float ecc, float incDeg, Color color, int segments)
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
                float a = (i / (float)segments) * Mathf.PI * 2f;
                lr.SetPosition(i, EvaluateKeplerianOrbitPosition(semiMajor, ecc, incDeg, a));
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
                b.CurrentAngleRad += b.AngularSpeedRadPerSec * dt;
                b.Pivot.localPosition = EvaluateKeplerianOrbitPosition(b.SemiMajorAxis, b.Eccentricity, b.InclinationDeg, b.CurrentAngleRad);
                if (b.SpinTransform != null && Mathf.Abs(b.AxialSpinDegPerSec) > 0.01f)
                    b.SpinTransform.Rotate(Vector3.up, b.AxialSpinDegPerSec * dt, Space.Self);
            }

            if (_localSunCorona != null) _localSunCorona.Rotate(Vector3.up, 8f * dt, Space.Self);
            if (_galacticSunCorona != null) _galacticSunCorona.Rotate(Vector3.up, 5f * dt, Space.Self);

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
