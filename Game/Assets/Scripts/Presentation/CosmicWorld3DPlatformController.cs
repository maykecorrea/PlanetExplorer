using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Plataforma Visual 3D do Mapa Cósmico em 4 Camadas:
    /// 1º Sistema Solar (11 Planetas 3D reais planet_1..11 + Sol Local)
    /// 2º Sistema de Galáxias (Modelos 3D cosmic_galaxy_3d)
    /// 3º Sistema de Nebulosas (Modelos 3D cosmic_nebula_3d)
    /// 4º Universo Inteiro (Teia Cósmica 3D cosmic_universe_web_3d)
    /// Inclui voo 3D da nossa nave, patrulha das Naves Inimigas 3D e gatilho automático de combate por aproximação.
    /// </summary>
    public sealed class CosmicWorld3DPlatformController : MonoBehaviour
    {
        public CosmicWorldFourLayerBackend Backend { get; private set; }
        private CombatFloatingFeedbackController _feedback;

        private Transform _cosmicRoot;
        private Transform _layer1SolarRoot;
        private Transform _layer2GalaxiesRoot;
        private Transform _layer3NebulaeRoot;
        private Transform _layer4UniverseRoot;

        private GameObject _playerShipInstance;
        private readonly Dictionary<string, GameObject> _planetInstances = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> _galaxyInstances = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> _nebulaInstances = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> _enemyShipInstances = new Dictionary<string, GameObject>();
        private GameObject _universeWebInstance;

        public GameObject PlayerShipObject => _playerShipInstance;
        public int LoadedPlanetModelCount => _planetInstances.Count;
        public int LoadedGalaxyModelCount => _galaxyInstances.Count;
        public int LoadedNebulaModelCount => _nebulaInstances.Count;
        public int LoadedEnemyShipModelCount => _enemyShipInstances.Count;
        public bool IsUniverseWebLoaded => _universeWebInstance != null;

        public void Initialize(CosmicWorldFourLayerBackend backend = null, CombatFloatingFeedbackController feedback = null, bool deferBuild3D = false)
        {
            _feedback = feedback;
            Backend = backend ?? new CosmicWorldFourLayerBackend();
            Backend.OnCosmicLayerChanged += HandleCosmicLayerChanged;
            Backend.OnEnemyShipCombatTriggered += HandleEnemyShipCombatTriggered;
            Backend.OnPlanetVisited += HandlePlanetVisited;
            Backend.OnLegendaryHeroUnlocked += HandleLegendaryHeroUnlocked;

            if (!deferBuild3D)
            {
                BuildAllFourLayers3D();
                RefreshLayerVisibility();
            }
        }

        private void EnsureBuilt3D()
        {
            if (_cosmicRoot == null)
            {
                BuildAllFourLayers3D();
                RefreshLayerVisibility();
            }
        }

        public void BuildAllFourLayers3D()
        {
            if (Backend == null) Backend = new CosmicWorldFourLayerBackend();
            if (_cosmicRoot != null) SafeDestroy(_cosmicRoot.gameObject);

            _planetInstances.Clear();
            _galaxyInstances.Clear();
            _nebulaInstances.Clear();
            _enemyShipInstances.Clear();

            _cosmicRoot = new GameObject("CosmicWorld3DPlatformRoot").transform;
            _cosmicRoot.SetParent(transform, false);
            _cosmicRoot.localPosition = new Vector3(0f, 350f, 0f);

            // =========================================================================
            // 1ª CAMADA: SISTEMA SOLAR (11 Planetas 3D + Sol Central)
            // =========================================================================
            _layer1SolarRoot = new GameObject("Layer1_SolarSystem3D").transform;
            _layer1SolarRoot.SetParent(_cosmicRoot, false);

            var localSun = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            localSun.name = "LocalSolarStar";
            SafeDestroy(localSun.GetComponent<Collider>());
            localSun.transform.SetParent(_layer1SolarRoot, false);
            localSun.transform.localScale = Vector3.one * 7.5f;

            for (int i = 0; i < Backend.Planets.Count; i++)
            {
                var p = Backend.Planets[i];
                var planetObj = InstantiateOrFallback(p.ResourceModelPath, p.PlanetName, _layer1SolarRoot, PrimitiveType.Sphere, 2.2f);
                planetObj.transform.localPosition = ToV3(p.OrbitalPosition3D);
                _planetInstances[p.PlanetId] = planetObj;
            }

            // =========================================================================
            // 2ª CAMADA: SISTEMA DE GALÁXIAS (Modelos 3D cosmic_galaxy_3d)
            // =========================================================================
            _layer2GalaxiesRoot = new GameObject("Layer2_GalacticSystem3D").transform;
            _layer2GalaxiesRoot.SetParent(_cosmicRoot, false);

            for (int i = 0; i < Backend.Galaxies.Count; i++)
            {
                var g = Backend.Galaxies[i];
                var galObj = InstantiateOrFallback(g.ResourceModelPath, g.GalaxyName, _layer2GalaxiesRoot, PrimitiveType.Sphere, 4.0f);
                galObj.transform.localPosition = ToV3(g.Position3D);
                _galaxyInstances[g.GalaxyId] = galObj;
            }

            // =========================================================================
            // 3ª CAMADA: SISTEMA DE NEBULOSAS (Modelos 3D cosmic_nebula_3d)
            // =========================================================================
            _layer3NebulaeRoot = new GameObject("Layer3_NebulaSystem3D").transform;
            _layer3NebulaeRoot.SetParent(_cosmicRoot, false);

            for (int i = 0; i < Backend.Nebulae.Count; i++)
            {
                var n = Backend.Nebulae[i];
                var nebObj = InstantiateOrFallback(n.ResourceModelPath, n.NebulaName, _layer3NebulaeRoot, PrimitiveType.Sphere, 6.5f);
                nebObj.transform.localPosition = ToV3(n.Position3D);
                _nebulaInstances[n.NebulaId] = nebObj;
            }

            // =========================================================================
            // 4ª CAMADA: UNIVERSO INTEIRO (Modelo 3D cosmic_universe_web_3d)
            // =========================================================================
            _layer4UniverseRoot = new GameObject("Layer4_EntireUniverse3D").transform;
            _layer4UniverseRoot.SetParent(_cosmicRoot, false);

            _universeWebInstance = InstantiateOrFallback(Backend.UniverseWebModelPath, "CosmicUniverseWeb3D", _layer4UniverseRoot, PrimitiveType.Sphere, 12.0f);
            _universeWebInstance.transform.localPosition = Vector3.zero;

            // =========================================================================
            // NOSSA NAVE 3D (Voo Livre entre Planetas, Galáxias, Nebulosas e Universo)
            // =========================================================================
            _playerShipInstance = InstantiateOrFallback(Backend.PlayerShip.ShipModelPath, "PlayerFlagship3D", _cosmicRoot, PrimitiveType.Capsule, 1.5f);
            _playerShipInstance.transform.localPosition = ToV3(Backend.PlayerShip.Position3D);

            // =========================================================================
            // FROTA DE NAVES INIMIGAS 3D (Gatilho de Combate por Aproximação)
            // =========================================================================
            for (int i = 0; i < Backend.EnemyShips.Count; i++)
            {
                var enemy = Backend.EnemyShips[i];
                Transform parentLayer = GetLayerTransform(enemy.Layer);
                var enemyObj = InstantiateOrFallback(enemy.ResourceModelPath, enemy.FleetName, parentLayer, PrimitiveType.Cube, 1.8f);
                enemyObj.transform.localPosition = ToV3(enemy.Position3D);
                _enemyShipInstances[enemy.ShipId] = enemyObj;
            }
        }

        public void SwitchLayer(CosmicMapLayer layer)
        {
            if (Backend == null) return;
            EnsureBuilt3D();
            Backend.SetCosmicLayer(layer);
        }

        private void HandleCosmicLayerChanged(CosmicMapLayer newLayer)
        {
            RefreshLayerVisibility();
            _feedback?.ShowToast($"MAPA CÓSMICO 3D: {CosmicWorldFourLayerBackend.GetLayerDisplayName(newLayer)}", CombatFeedbackStyle.SkillchainBurst);
        }

        private void HandleEnemyShipCombatTriggered(CosmicEnemyShipState enemy)
        {
            _feedback?.ShowToast($"✦ INTERCEPTAÇÃO HOSTIL — COMBATE INICIADO: {enemy.FleetName} (Nv.{enemy.ThreatLevel})", CombatFeedbackStyle.CriticalDamage);
        }

        private void HandlePlanetVisited(CosmicPlanetWorld planet)
        {
            _feedback?.ShowToast($"✦ PLANETA EXPLORADO: {planet.PlanetName} — Missão: {planet.HiddenMissionTitle}", CombatFeedbackStyle.SkillchainBurst);
        }

        private void HandleLegendaryHeroUnlocked(CosmicPlanetWorld planet, string heroId)
        {
            _feedback?.ShowToast($"★ HERÓI LENDÁRIO DESBLOQUEADO: {planet.UnlockableLegendaryHeroName} ({planet.PlanetName})!", CombatFeedbackStyle.AchievementToast);
        }

        public void RefreshLayerVisibility()
        {
            if (Backend == null || _cosmicRoot == null) return;
            if (_layer1SolarRoot != null) _layer1SolarRoot.gameObject.SetActive(Backend.ActiveLayer == CosmicMapLayer.Layer1_SolarSystem);
            if (_layer2GalaxiesRoot != null) _layer2GalaxiesRoot.gameObject.SetActive(Backend.ActiveLayer == CosmicMapLayer.Layer2_GalacticSystem);
            if (_layer3NebulaeRoot != null) _layer3NebulaeRoot.gameObject.SetActive(Backend.ActiveLayer == CosmicMapLayer.Layer3_NebulaSystem);
            if (_layer4UniverseRoot != null) _layer4UniverseRoot.gameObject.SetActive(Backend.ActiveLayer == CosmicMapLayer.Layer4_EntireUniverse);
        }

        private static Vector3 ToV3(CosmicVec3 v) => new Vector3(v.X, v.Y, v.Z);
        private static CosmicVec3 ToCosmic(Vector3 v) => new CosmicVec3(v.x, v.y, v.z);

        public void StepSimulation(Vector3 flightInput, bool boost, float deltaTime)
        {
            if (Backend == null) return;
            EnsureBuilt3D();
            Backend.StepCosmicFlightAndProximity(ToCosmic(flightInput), boost, deltaTime);
            Sync3DTransforms(deltaTime);
        }

        public void Sync3DTransforms(float deltaTime = 0.016f)
        {
            if (Backend == null) return;
            EnsureBuilt3D();

            if (_playerShipInstance != null)
            {
                _playerShipInstance.transform.localPosition = ToV3(Backend.PlayerShip.Position3D);
                Vector3 fwd = ToV3(Backend.PlayerShip.ForwardHeading);
                if (fwd.sqrMagnitude > 0.001f)
                    _playerShipInstance.transform.localRotation = Quaternion.LookRotation(fwd, Vector3.up);
            }

            foreach (var enemy in Backend.EnemyShips)
            {
                if (_enemyShipInstances.TryGetValue(enemy.ShipId, out var enemyGo) && enemyGo != null)
                {
                    enemyGo.SetActive(!enemy.IsDefeated && enemy.Layer == Backend.ActiveLayer);
                    enemyGo.transform.localPosition = ToV3(enemy.Position3D);
                }
            }

            // Giro lento de Galáxias, Nebulosas e Teia do Universo
            foreach (var kv in _galaxyInstances)
                if (kv.Value != null) kv.Value.transform.Rotate(Vector3.up, 8f * deltaTime, Space.Self);

            foreach (var kv in _nebulaInstances)
                if (kv.Value != null) kv.Value.transform.Rotate(new Vector3(0.2f, 1f, 0.1f), 4f * deltaTime, Space.Self);

            if (_universeWebInstance != null)
                _universeWebInstance.transform.Rotate(Vector3.up, 2.5f * deltaTime, Space.Self);
        }

        private Transform GetLayerTransform(CosmicMapLayer layer)
        {
            switch (layer)
            {
                case CosmicMapLayer.Layer1_SolarSystem: return _layer1SolarRoot;
                case CosmicMapLayer.Layer2_GalacticSystem: return _layer2GalaxiesRoot;
                case CosmicMapLayer.Layer3_NebulaSystem: return _layer3NebulaeRoot;
                case CosmicMapLayer.Layer4_EntireUniverse: return _layer4UniverseRoot;
                default: return _layer1SolarRoot;
            }
        }

        private static GameObject InstantiateOrFallback(string resourcePath, string objName, Transform parent, PrimitiveType fallbackType, float fallbackScale)
        {
            GameObject prefab = !string.IsNullOrEmpty(resourcePath) ? Resources.Load<GameObject>(resourcePath) : null;
            GameObject instance;
            if (prefab != null)
            {
                instance = Instantiate(prefab, parent);
            }
            else
            {
                instance = GameObject.CreatePrimitive(fallbackType);
                instance.transform.SetParent(parent, false);
                instance.transform.localScale = Vector3.one * fallbackScale;
            }
            instance.name = objName;
            return instance;
        }

        private void OnDestroy()
        {
            if (_cosmicRoot != null) SafeDestroy(_cosmicRoot.gameObject);
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
