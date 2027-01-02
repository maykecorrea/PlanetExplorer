using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.SquadBattle;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.UI.PlanetaryConquest;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Componente <see cref="IWorldInteractable"/> oficial dos interagíveis 3D do Santuário do Éter
    /// (<c>planet_secret_aether</c> — Altar do Arconte [F] e Sentinela Guardião do Éter), garantindo
    /// 100% de conformidade com <see cref="InteractableVisualGuard"/> (&lt; 24m, malha e shader válidos).
    /// </summary>
    public sealed class SecretSanctumInteractable : MonoBehaviour, IWorldInteractable
    {
        public string InteractableId = "secret_sanctum_altar";
        public float SearchRadiusMeters = 2.6f;
        public float VisualSearchRadiusMeters => Mathf.Max(0.5f, SearchRadiusMeters);
    }

    public sealed partial class SpaceFlightWorld3DController
    {
        // =========================================================================
        // MALHAS COMPARTILHADAS ZERO-PRIMITIVE (substituem todas as primitivas nativas!)
        // =========================================================================
        private static Mesh _cachedUnitQuadMesh;
        private static Mesh _cachedLaserBoltMesh;
        private static readonly Dictionary<int, Mesh> _cachedSmoothSpheres = new Dictionary<int, Mesh>();

        internal static Mesh GetOrCreateUnitQuadMesh()
        {
            if (_cachedUnitQuadMesh != null) return _cachedUnitQuadMesh;
            var mesh = new Mesh { name = "SpaceFlight_UnitQuadMesh" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f)
            };
            mesh.normals = new[]
            {
                Vector3.back,
                Vector3.back,
                Vector3.back,
                Vector3.back
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            _cachedUnitQuadMesh = mesh;
            return mesh;
        }

        internal static Mesh GetOrCreateCachedSmoothSphereMesh(int lonSegs = 48, int latSegs = 32)
        {
            int key = (lonSegs << 12) ^ latSegs;
            if (_cachedSmoothSpheres.TryGetValue(key, out Mesh cached) && cached != null)
                return cached;
            Mesh created = BuildSmoothStarSphereMesh($"SpaceSmoothSphere_{lonSegs}x{latSegs}", lonSegs, latSegs);
            _cachedSmoothSpheres[key] = created;
            return created;
        }

        internal static Mesh GetOrCreateCachedLaserBoltMesh()
        {
            if (_cachedLaserBoltMesh != null) return _cachedLaserBoltMesh;
            _cachedLaserBoltMesh = BuildLatheAlongZ("SpacePlasmaBoltMesh", 12, new[]
            {
                new Vector2(-1.00f, 0.00f),
                new Vector2(-0.82f, 0.34f),
                new Vector2(-0.35f, 0.50f),
                new Vector2( 0.35f, 0.50f),
                new Vector2( 0.82f, 0.34f),
                new Vector2( 1.00f, 0.00f)
            });
            return _cachedLaserBoltMesh;
        }

        private static GameObject CreateMeshVisualObject(
            string name,
            Transform parent,
            Mesh mesh,
            Material mat = null,
            bool castShadows = false,
            bool receiveShadows = false)
        {
            var go = new GameObject(name);
            if (parent != null)
                go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = receiveShadows;
            if (mat != null)
                mr.sharedMaterial = mat;
            return go;
        }

        private GameObject InstantiateSpacePropOrSmoothFallback(
            string resourcePath,
            string objName,
            Transform parent,
            float fitTargetRadius = 0f,
            string secondaryResourcePath = null,
            int fallbackLonSegs = 20,
            int fallbackLatSegs = 14)
        {
            GameObject prefab = !string.IsNullOrEmpty(resourcePath) ? Resources.Load<GameObject>(resourcePath) : null;
            if (prefab == null && !string.IsNullOrEmpty(secondaryResourcePath))
                prefab = Resources.Load<GameObject>(secondaryResourcePath);

            if (prefab != null)
            {
                var inst = Instantiate(prefab, parent);
                inst.name = objName;
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                    SafeDestroy(c);
                if (fitTargetRadius > 0.001f)
                    FitAndCenterVisualModel(inst, fitTargetRadius);
                return inst;
            }

            var fallback = CreateMeshVisualObject(
                objName,
                parent,
                GetOrCreateCachedSmoothSphereMesh(fallbackLonSegs, fallbackLatSegs),
                _litTemplate);
            if (fitTargetRadius > 0.001f)
                fallback.transform.localScale = Vector3.one * (fitTargetRadius * 2f);
            return fallback;
        }

        // =========================================================================
        // EXTERIOR ORBITAL DO PLANETA SECRETO (planet_secret_aether)
        // =========================================================================
        private GameObject _secretPlanetOrbitLineGo;
        private Transform _secretPlanetExteriorRoot;
        private readonly List<Transform> _secretPlanetExteriorRibbons = new List<Transform>();
        private Transform _secretPlanetExteriorScannerRing;
        private readonly List<Material> _secretPlanetExteriorMaterials = new List<Material>();
        private readonly List<Mesh> _secretPlanetExteriorMeshes = new List<Mesh>();
        private bool _lastSyncedSecretPlanetUnlocked;

        public bool IsSecretPlanetExteriorSpawned => _secretPlanetExteriorRoot != null;

        /// <summary>
        /// Sincroniza dinamicamente o aparecimento do Planeta Secreto (<c>planet_secret_aether</c> — Santuário do Éter)
        /// na física orbital e no Espaço 3D sem alterar <c>Bodies.Count == 27</c> ou <c>SpawnedPlanetCount</c>
        /// enquanto o planeta ainda estiver bloqueado (&lt; 5/5 pedaços do Mapa Cósmico).
        /// </summary>
        public void SyncSecretPlanetAetherSpawnState(bool forceUnlocked = false)
        {
            bool unlocked = forceUnlocked || (_session != null && _session.SecretPlanetAetherUnlocked);
            _lastSyncedSecretPlanetUnlocked = unlocked;

            if (PhysicsWorld == null) return;

            if (!unlocked)
            {
                PhysicsWorld.EnsureSecretPlanetAetherRegistered(false);
                DestroySecretPlanetExteriorVisual();
                return;
            }

            _session?.Galaxy?.EnsureSecretPlanetAetherUnlocked();
            var secretBody = PhysicsWorld.EnsureSecretPlanetAetherRegistered(true);
            StarMapSecretDiscovery.MarkDiscovered(SecretPlanetBiomeRegistry.SecretPlanetId);

            if (_worldRoot != null && secretBody != null && _secretPlanetExteriorRoot == null)
                BuildSecretPlanetExteriorVisual(secretBody);
        }

        private void BuildSecretPlanetExteriorVisual(CelestialBodyPhysicsState body)
        {
            if (_worldRoot == null || body == null) return;

            // Linha orbital dedicada violeta-dourada
            var orbitLineGo = new GameObject($"OrbitPath_{body.BodyId}");
            orbitLineGo.transform.SetParent(_worldRoot, false);
            var lr = orbitLineGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            const int segs = 128;
            lr.positionCount = segs;
            lr.textureMode = LineTextureMode.Stretch;
            lr.startWidth = 2.8f;
            lr.endWidth = 2.8f;
            lr.sharedMaterial = _orbitLineMat ?? _lineMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            Color orbitCol = new Color(0.84f, 0.48f, 1.00f, 0.30f);
            lr.startColor = orbitCol;
            lr.endColor = orbitCol;
            for (int i = 0; i < segs; i++)
            {
                float eccAnom = (i / (float)segs) * Mathf.PI * 2f;
                var pt = PlanetOrbitalPhysicsCatalog.SampleKeplerOrbitPoint3D(
                    body.SemiMajorAxis,
                    body.Eccentricity,
                    body.InclinationDeg,
                    body.LongitudeOfAscendingNodeDeg,
                    body.ArgumentOfPeriapsisDeg,
                    eccAnom);
                lr.SetPosition(i, ToV3(pt));
            }
            _secretPlanetOrbitLineGo = orbitLineGo;

            var pivot = new GameObject($"SpacePlanet_{body.BodyId}");
            pivot.transform.SetParent(_worldRoot, false);
            pivot.transform.localPosition = ToV3(body.Position);
            _secretPlanetExteriorRoot = pivot.transform;
            _planetRoots[body.BodyId] = pivot.transform;

            var tiltHolder = GetOrCreatePlanetAxialTiltRoot(pivot.transform, body);

            // Modelo 3D esculpido planet_secret_aether.fbx (NUNCA achatado por ReplaceWithSmoothPlanetSphere!)
            GameObject visual = InstantiateSpacePropOrSmoothFallback(
                SecretPlanetBiomeRegistry.ModelResourcePath,
                "SecretPlanet_Aether_ExteriorMesh",
                tiltHolder,
                fitTargetRadius: body.SurfaceRadius,
                secondaryResourcePath: "Models/SpaceProps/space_target_planet_beacon",
                fallbackLonSegs: 48,
                fallbackLatSegs: 32);

            // Material Exterior canônico (_UseWorldSpaceTriplanar = 0) com as 7 texturas compartilhadas + cavidade
            var sunAnchor = new GameObject("SecretPlanet_SunRefAnchor").transform;
            sunAnchor.SetParent(_worldRoot, false);
            sunAnchor.position = SpaceOriginOffset;
            Material exteriorMat = SecretPlanetMaterialFactory.CreateExteriorMaterial(sunAnchor, _litTemplate);
            SafeDestroy(sunAnchor.gameObject);
            _secretPlanetExteriorMaterials.Add(exteriorMat);

            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                int len = Mathf.Max(1, mats != null ? mats.Length : 1);
                var bound = new Material[len];
                for (int m = 0; m < len; m++) bound[m] = exteriorMat;
                r.sharedMaterials = bound;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.allowOcclusionWhenDynamic = false;
            }
            _planetSpinTargets[body.BodyId] = visual.transform;

            // 2 Faixas de Chamas de Plasma Cósmico (secret_planet_plasma_ribbon)
            float rSurf = body.SurfaceRadius;
            Mesh bandMesh = SecretPlanetMaterialFactory.BuildOpenCylinderRibbonMesh(radius: 1.24f * rSurf, height: 0.66f * rSurf, segments: 56);
            _secretPlanetExteriorMeshes.Add(bandMesh);
            _secretPlanetExteriorRibbons.Clear();
            for (int b = 0; b < 2; b++)
            {
                var ribMat = SecretPlanetMaterialFactory.CreatePlasmaRibbonMaterial(
                    scrollSpeedU: b == 0 ? 0.16f : -0.12f,
                    intensity: b == 0 ? 2.10f : 1.55f);
                _secretPlanetExteriorMaterials.Add(ribMat);

                var ribGo = CreateMeshVisualObject($"SecretPlanet_PlasmaRibbon_{b + 1}", tiltHolder, bandMesh, ribMat);
                ribGo.transform.localRotation = b == 0
                    ? Quaternion.Euler(24f, -30f, 14f)
                    : Quaternion.Euler(-28f, 45f, -22f);
                _secretPlanetExteriorRibbons.Add(ribGo.transform);
            }

            // Anel Orbital Holográfico Dourado-Ciano (secret_planet_orbital_ring) + colar 3D AAA
            var ringMat = SecretPlanetMaterialFactory.CreateOrbitalRingMaterial(1.75f);
            _secretPlanetExteriorMaterials.Add(ringMat);
            var scanRing = CreateMeshVisualObject("SecretPlanet_OrbitalScannerRing", tiltHolder, GetOrCreateUnitQuadMesh(), ringMat);
            scanRing.transform.localPosition = Vector3.zero;
            scanRing.transform.localRotation = Quaternion.Euler(72f, -14f, 0f);
            scanRing.transform.localScale = Vector3.one * (3.35f * rSurf);
            _secretPlanetExteriorScannerRing = scanRing.transform;

            var collar = InstantiateSpacePropOrSmoothFallback(
                "Models/SpaceProps/space_starmap_warp_ring",
                "SecretPlanet_OrbitalCollar3D",
                scanRing.transform,
                fitTargetRadius: 0f);
            collar.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            collar.transform.localScale = new Vector3(1.02f, 0.18f, 1.02f);
            var collarShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (collarShader != null)
            {
                var collarMat = new Material(collarShader) { name = "Mat_SecretPlanet_OrbitalCollar" };
                Color collarCol = new Color(1.00f, 0.84f, 0.36f, 0.45f);
                collarMat.SetColor("_BaseColor", collarCol);
                collarMat.color = collarCol;
                if (collarMat.HasProperty("_Surface")) collarMat.SetFloat("_Surface", 1f);
                if (collarMat.HasProperty("_Blend")) collarMat.SetFloat("_Blend", 0f);
                if (collarMat.HasProperty("_SrcBlend")) collarMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (collarMat.HasProperty("_DstBlend")) collarMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (collarMat.HasProperty("_ZWrite")) collarMat.SetFloat("_ZWrite", 0f);
                collarMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                collarMat.SetOverrideTag("RenderType", "Transparent");
                collarMat.renderQueue = (int)RenderQueue.Transparent + 10;
                _secretPlanetExteriorMaterials.Add(collarMat);
                foreach (var cr in collar.GetComponentsInChildren<Renderer>(true))
                {
                    var cm = new Material[Mathf.Max(1, cr.sharedMaterials.Length)];
                    for (int k = 0; k < cm.Length; k++) cm[k] = collarMat;
                    cr.sharedMaterials = cm;
                    cr.shadowCastingMode = ShadowCastingMode.Off;
                    cr.receiveShadows = false;
                }
            }

            // Halo Atmosférico Violeta-Dourado (PD_PlanetAtmosphere)
            if (_atmosphereShader != null)
            {
                var atmoMat = new Material(_atmosphereShader) { name = "Mat_SecretPlanet_ExteriorAtmosphere" };
                atmoMat.SetColor("_AtmosphereColor", new Color(0.78f, 0.44f, 1.00f, 1f));
                atmoMat.SetFloat("_FresnelPower", 2.8f);
                atmoMat.SetFloat("_Intensity", 1.38f);
                atmoMat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
                atmoMat.renderQueue = (int)RenderQueue.Transparent + 8;
                _secretPlanetExteriorMaterials.Add(atmoMat);

                var atmoGo = CreateMeshVisualObject(
                    $"PlanetAtmosphereHalo_{body.BodyId}",
                    tiltHolder,
                    GetOrCreateCachedSmoothSphereMesh(48, 32),
                    atmoMat);
                atmoGo.transform.localPosition = Vector3.zero;
                atmoGo.transform.localRotation = Quaternion.identity;
                atmoGo.transform.localScale = Vector3.one * (rSurf * 2f * PlanetAtmosphereLayerScale);
                atmoGo.layer = pivot.gameObject.layer;
            }

            // Anel de acoplagem orbital violeta-ouro
            var dockRing = BuildRingLine(pivot.transform, "DockingOrbitRing", body.DockingOrbitRadius,
                new Color(0.84f, 0.46f, 1.00f, 0.78f), 0.18f * 25f);
            _planetDockRings[body.BodyId] = dockRing;
        }

        private void TickSecretPlanetExteriorVisuals(float dt)
        {
            if (_session != null && _session.SecretPlanetAetherUnlocked != _lastSyncedSecretPlanetUnlocked)
                SyncSecretPlanetAetherSpawnState();

            for (int i = 0; i < _secretPlanetExteriorRibbons.Count; i++)
            {
                var t = _secretPlanetExteriorRibbons[i];
                if (t != null)
                    t.Rotate(Vector3.up, (i == 0 ? 14f : -10.5f) * dt, Space.Self);
            }
            if (_secretPlanetExteriorScannerRing != null)
                _secretPlanetExteriorScannerRing.Rotate(Vector3.forward, 8.5f * dt, Space.Self);
        }

        private void DestroySecretPlanetExteriorVisual()
        {
            _planetRoots.Remove(SecretPlanetBiomeRegistry.SecretPlanetId);
            _planetSpinTargets.Remove(SecretPlanetBiomeRegistry.SecretPlanetId);
            _planetDockRings.Remove(SecretPlanetBiomeRegistry.SecretPlanetId);

            if (_secretPlanetExteriorRoot != null)
            {
                SafeDestroy(_secretPlanetExteriorRoot.gameObject);
                _secretPlanetExteriorRoot = null;
            }
            if (_secretPlanetOrbitLineGo != null)
            {
                SafeDestroy(_secretPlanetOrbitLineGo);
                _secretPlanetOrbitLineGo = null;
            }
            _secretPlanetExteriorRibbons.Clear();
            _secretPlanetExteriorScannerRing = null;

            for (int i = 0; i < _secretPlanetExteriorMaterials.Count; i++)
                SafeDestroy(_secretPlanetExteriorMaterials[i]);
            _secretPlanetExteriorMaterials.Clear();

            for (int i = 0; i < _secretPlanetExteriorMeshes.Count; i++)
                SafeDestroy(_secretPlanetExteriorMeshes[i]);
            _secretPlanetExteriorMeshes.Clear();
        }

        // =========================================================================
        // ROTEAMENTO CANÔNICO & INTERIOR JOGÁVEL DE PLANETAS SECRETOS (Santuário do Éter + Tálassa Gelada)
        // =========================================================================
        public const string TalassaGeladaPlanetId = "cosmos_planet_18";
        public const string TalassaGeladaSceneName = "Scene_Secret_TalassaGelada";
        public const string TalassaGeladaLoadingMapId = "secret_talassa_gelada";

        private static readonly Vector3 SecretSanctuaryOriginOffset = new Vector3(0f, 4600f, 0f);
        private const string SanctuaryModalOwnerKey = "SecretPlanetSanctuary";
        private const string SanctuaryCursorKey = "secret-planet-sanctuary";
        private const float SanctuaryDefeatRecoveryInvulnSec = 3.0f;
        private const float SanctuaryGuardianAttackIntervalSec = 4.2f;
        private const float SanctuaryGuardianTelegraphDurationSec = 1.6f;

        private const string GlacialIceAlbedoPath = "Textures/PBR/ground_ice";
        private const string GlacialIceNormalPath = "Textures/PBR/ground_ice_normal";
        private const string GlacialSnowAlbedoPath = "Textures/PBR/ground_snow";
        private const string GlacialSnowNormalPath = "Textures/PBR/ground_snow_normal";
        private const string GlacialEmissivePath = "Textures/Planets/Cosmos/planet_cosmos_18_emissive";

        private const string GlacialPlatformModelPath = "Models/EnvironmentKit/Phase8/ice_frozen_temple_ruin";
        private const string GlacialAltarModelPath = "Models/EnvironmentKit/Phase8/ice_aurora_obelisk_beacon";
        private const string GlacialGuardianModelPath = "Models/Monsters/monster_crystal_wyvern";
        private const string GlacialSpirePillarModelPath = "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster";
        private const string GlacialArchPillarModelPath = "Models/EnvironmentKit/Phase8/ice_glacier_arch_cavern";

        public static bool IsTalassaGeladaPlanetId(string planetId)
        {
            return !string.IsNullOrWhiteSpace(planetId)
                && string.Equals(planetId.Trim(), TalassaGeladaPlanetId, StringComparison.OrdinalIgnoreCase);
        }

        public static string ResolveSecretPlanetSceneName(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId))
                return string.Empty;
            string clean = planetId.Trim();
            if (SecretPlanetSceneCatalog.TryGetByPlanetId(clean, out var spec)
                && spec != null
                && !string.IsNullOrWhiteSpace(spec.SceneName))
                return spec.SceneName;
            if (IsTalassaGeladaPlanetId(clean))
                return TalassaGeladaSceneName;
            return string.Empty;
        }

        public static string ResolveSecretPlanetLoadingMapId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId))
                return string.Empty;
            string clean = planetId.Trim();
            if (SecretPlanetSceneCatalog.TryGetByPlanetId(clean, out var spec)
                && spec != null
                && !string.IsNullOrWhiteSpace(spec.LoadingMapId))
                return spec.LoadingMapId;
            if (IsTalassaGeladaPlanetId(clean))
                return TalassaGeladaLoadingMapId;
            return string.Empty;
        }

        public static PlanetBiome ResolveSecretPlanetBiome(
            string planetId,
            PlanetNode galaxyNode = null,
            SecretPlanetSceneSpec spec = null)
        {
            if (IsTalassaGeladaPlanetId(planetId))
                return PlanetBiome.Glacial;
            if (spec != null)
            {
                if (spec.Atmosphere == SecretPlanetAtmosphereKind.GlacialSanctum)
                    return PlanetBiome.Glacial;
                return spec.Biome;
            }
            if (galaxyNode != null)
                return galaxyNode.Biome;
            return PlanetBiome.Temperate;
        }

        private static bool SupportsSecretPlanetConquest(string planetId, SecretPlanetSceneSpec spec)
        {
            if (TerraNovaOrbitalEntryRules.IsSecretPlanetAetherId(planetId))
                return false;
            if (spec != null)
                return spec.SupportsPlanetaryConquestRts;
            return IsTalassaGeladaPlanetId(planetId);
        }

        public bool TryRouteToSecretPlanet(string planetId, bool bypassConquestBriefing = false)
        {
            if (string.IsNullOrWhiteSpace(planetId))
                return false;

            string clean = planetId.Trim();
            bool isAether = TerraNovaOrbitalEntryRules.IsSecretPlanetAetherId(clean);
            if (isAether)
            {
                bool secretUnlocked = (_session != null && _session.SecretPlanetAetherUnlocked) || DevModeController.IsDevModeEnabled;
                if (!secretUnlocked)
                {
                    int pieces = _session != null ? _session.CosmicMapMinigamePiecesCollected : 0;
                    GameLanguage lang = GameSettingsManager.CurrentLanguage;
                    OnToastMessage?.Invoke(PickSanctuary7(lang,
                        $"Santuário do Éter selado! Reúna 5/5 pedaços do Mapa Cósmico em Baús do Tesouro (atual: {pieces}/5).",
                        $"Santuário do Éter selado! Reúna 5/5 pedaços do Mapa Cósmico em Baús do Tesouro (atual: {pieces}/5).",
                        $"Aether Sanctuary sealed! Gather 5/5 Cosmic Map pieces from Treasure Chests (current: {pieces}/5).",
                        $"Sanctuaire de l'Éther scellé ! Réunissez 5/5 morceaux de la Carte Cosmique dans les Coffres au Trésor (actuel : {pieces}/5).",
                        $"Ätherheiligtum versiegelt! Sammeln Sie 5/5 Teile der Kosmischen Karte aus Schatztruhen (aktuell: {pieces}/5).",
                        $"以太圣殿已封印！请从宝箱中收集 5/5 宇宙星图碎片（当前：{pieces}/5）。",
                        $"ملاذ الأثير مختوم! اجمع 5/5 من قطع الخريطة الكونية من صناديق الكنز (الحالي: {pieces}/5)."));
                    return false;
                }
            }

            SecretPlanetSceneCatalog.TryGetByPlanetId(clean, out var spec);
            string sceneName = ResolveSecretPlanetSceneName(clean);
            string loadingMapId = ResolveSecretPlanetLoadingMapId(clean);
            if (string.IsNullOrEmpty(sceneName))
                return false;

            bool supportsConquest = SupportsSecretPlanetConquest(clean, spec);
            bool isAlreadyConquered = _session?.PlanetConquest?.IsPlanetConquered(clean) ?? false;
            if (supportsConquest && !bypassConquestBriefing && !isAlreadyConquered && !DevModeController.IsDevModeEnabled)
                return OpenSecretPlanetConquestBriefing(clean);

            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded(sceneName))
            {
                if (_session != null)
                {
                    _session.CurrentSaveSceneName = sceneName;
                    _session.CurrentSaveLocationLabel = spec != null && !string.IsNullOrWhiteSpace(spec.LocationLabelPt)
                        ? spec.LocationLabelPt
                        : (IsTalassaGeladaPlanetId(clean) ? "Tálassa Gelada - Mundo Glacial Secreto" : sceneName);
                    KharDunSceneRuntimeController.SharedPhase1Session = _session;
                }

                if (!MapTransitionLoadingController.TransitionToScene(sceneName, loadingMapId, _session))
                    SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
                return true;
            }

            OpenSecretPlanetSanctuary(clean);
            return true;
        }

        public bool IsInsideSecretPlanetSanctuary { get; private set; }
        public bool SecretSanctuaryGuardianDefeated { get; private set; }
        public int SecretSanctuaryGuardianHp { get; private set; }
        public int SecretSanctuaryGuardianMaxHp { get; private set; }
        public int SecretSanctuaryHeroResonance { get; private set; }
        public int SecretSanctuaryHeroMaxResonance { get; private set; }
        public int SecretSanctuaryVisualGuardFailureCount { get; private set; }
        public float SecretSanctuaryRecoveryInvulnTimer => _sanctuaryRecoveryInvulnTimer;
        public string ActiveSecretSanctuaryPlanetId => _activeSanctuaryPlanetId;
        public PlanetBiome ActiveSecretSanctuaryBiome => _activeSanctuaryBiome;
        public GameObject SecretSanctuaryRoot => _secretSanctuaryRoot;
        public GameObject SecretSanctuaryAltarObject => _secretSanctuaryAltarGo;
        public GameObject SecretSanctuaryGuardianObject => _secretSanctuaryGuardianGo;
        public Material SecretSanctuaryInteriorTerrainMaterial => _sanctuaryInteriorTerrainMaterial;

        private string _activeSanctuaryPlanetId = SecretPlanetBiomeRegistry.SecretPlanetId;
        private PlanetBiome _activeSanctuaryBiome = PlanetBiome.Temperate;
        private GameObject _secretSanctuaryRoot;
        private GameObject _secretSanctuaryAltarGo;
        private GameObject _secretSanctuaryGuardianGo;
        private Material _sanctuaryInteriorTerrainMaterial;
        private Transform _secretSanctuarySealTransform;
        private readonly List<Transform> _secretSanctuaryAuroras = new List<Transform>();
        private readonly List<Material> _sanctuaryRuntimeMaterials = new List<Material>();
        private readonly List<Mesh> _sanctuaryRuntimeMeshes = new List<Mesh>();

        private UIDocument _sanctuaryOverlayDoc;
        private PanelSettings _sanctuaryPanelSettings;
        private VisualElement _sanctuaryDocRoot;
        private VisualElement _sanctuaryOverlayRoot;
        private VisualElement _sanctuaryCard;
        private Label _sanctuaryPhaseBadge;
        private Label _sanctuaryTitleLabel;
        private Label _sanctuaryGuardianHpLabel;
        private VisualElement _sanctuaryGuardianHpFill;
        private Label _sanctuaryHeroResonanceLabel;
        private VisualElement _sanctuaryHeroResonanceFill;
        private Label _sanctuaryLogLabel;
        private Button _sanctuaryStrikeBtn;
        private Button _sanctuaryBurstBtn;
        private Button _sanctuaryGuardBtn;
        private Button _sanctuaryAttuneBtn;
        private Button _sanctuaryConquestBtn;
        private Button _sanctuaryReturnBtn;
        private PlanetaryConquestBriefingModalView _sanctuaryBriefingModal;

        private float _sanctuaryClock;
        private float _sanctuaryStrikeCd;
        private float _sanctuaryBurstCd;
        private float _sanctuaryGuardCd;
        private float _sanctuaryGuardBuffTimer;
        private float _sanctuaryGuardianAttackTimer;
        private float _sanctuaryGuardianTelegraphTimer;
        private float _sanctuaryGuardianHitFlashTimer;
        private float _sanctuaryRecoveryInvulnTimer;
        private Vector3 _sanctuaryGuardianBaseScale = Vector3.one;
        private float _sanctuaryGuardianBaseY = 1.60f;
        private int _sanctuaryGuardianAtk;
        private int _sanctuaryEnemyLevel;
        private bool _sanctuaryRewardsGranted;
        private bool _sanctuaryBriefingOpen;
        private bool _sanctuaryConquestLaunched;
        private bool _sanctuaryStatusIsTelegraph;
        private Func<GameLanguage, string> _sanctuaryStatusResolver;

        private string ResolveActiveSanctuaryPlanetId()
        {
            return string.IsNullOrWhiteSpace(_activeSanctuaryPlanetId)
                ? SecretPlanetBiomeRegistry.SecretPlanetId
                : _activeSanctuaryPlanetId.Trim();
        }

        private bool IsActiveSanctuaryGlacial()
        {
            return _activeSanctuaryBiome == PlanetBiome.Glacial || IsTalassaGeladaPlanetId(_activeSanctuaryPlanetId);
        }

        private bool IsActiveSanctuaryAether()
        {
            return TerraNovaOrbitalEntryRules.IsSecretPlanetAetherId(ResolveActiveSanctuaryPlanetId()) && !IsActiveSanctuaryGlacial();
        }

        private void SetSanctuaryStatus(Func<GameLanguage, string> resolver, bool isTelegraph = false)
        {
            _sanctuaryStatusResolver = resolver;
            _sanctuaryStatusIsTelegraph = isTelegraph;
        }

        private void ClearSanctuaryStatus()
        {
            _sanctuaryStatusResolver = null;
            _sanctuaryStatusIsTelegraph = false;
        }

        private string ResolveSanctuaryStatusText(GameLanguage lang)
        {
            return _sanctuaryStatusResolver != null ? (_sanctuaryStatusResolver(lang) ?? string.Empty) : string.Empty;
        }

        private static string ResolveSanctuaryPlanetSlug(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId))
                return string.Empty;
            switch (planetId.Trim().ToLowerInvariant())
            {
                case "planet_secret_aether": return "aether";
                case "cosmos_planet_14": return "obsidian";
                case "cosmos_planet_17": return "draconic";
                case "cosmos_planet_18": return "glacial";
                case "cosmos_planet_19": return "forge";
                case "cosmos_planet_25": return "throne";
                default: return string.Empty;
            }
        }

        private static string ResolveSecretPlanetDisplayName(GameLanguage lang, string planetId, SecretPlanetSceneSpec spec)
        {
            if (IsTalassaGeladaPlanetId(planetId))
            {
                return PickSanctuary7(lang,
                    "Tálassa Gelada",
                    "Tálassa Gelada",
                    "Frozen Thalassa",
                    "Thalassa Gelée",
                    "Gefrorenes Thalassa",
                    "冰封塔拉萨",
                    "ثالاسا المتجمدة");
            }
            string slug = ResolveSanctuaryPlanetSlug(planetId);
            string fallbackPt = spec != null && !string.IsNullOrWhiteSpace(spec.DisplayNamePt)
                ? spec.DisplayNamePt
                : (spec != null && !string.IsNullOrWhiteSpace(spec.DisplayNameEn) ? spec.DisplayNameEn : planetId);
            string fallbackEn = spec != null && !string.IsNullOrWhiteSpace(spec.DisplayNameEn)
                ? spec.DisplayNameEn
                : fallbackPt;
            if (!string.IsNullOrEmpty(slug))
                return ConquestLocalization.Get(lang, $"secret.planet.{slug}.name", fallbackPt, fallbackEn);
            if (spec != null)
                return LocalizationCatalog.T(fallbackPt, fallbackEn, lang);
            return string.IsNullOrWhiteSpace(planetId)
                ? ConquestLocalization.Get(lang, "secret.planet_generic", "Planeta Secreto", "Secret Planet")
                : planetId;
        }

        private static string ResolveSecretPlanetAltarTitle(GameLanguage lang, string planetId, SecretPlanetSceneSpec spec, bool isGlacial)
        {
            if (isGlacial)
            {
                return PickSanctuary7(lang,
                    "Obelisco da Aurora",
                    "Obelisco da Aurora",
                    "Aurora Obelisk",
                    "Obélisque de l'Aurore",
                    "Aurora-Obelisk",
                    "极光方尖碑",
                    "مسلة الشفق");
            }
            string slug = ResolveSanctuaryPlanetSlug(planetId);
            string fallbackPt = spec != null && !string.IsNullOrWhiteSpace(spec.AltarTitlePt)
                ? spec.AltarTitlePt
                : "Altar Secreto";
            string fallbackEn = spec != null && !string.IsNullOrWhiteSpace(spec.AltarTitleEn)
                ? spec.AltarTitleEn
                : "Secret Altar";
            if (!string.IsNullOrEmpty(slug))
                return ConquestLocalization.Get(lang, $"secret.planet.{slug}.altar_title", fallbackPt, fallbackEn);
            return PickSanctuary7(lang,
                fallbackPt,
                fallbackPt,
                fallbackEn,
                "Autel secret",
                "Geheimaltar",
                "秘密祭坛",
                "المذبح السري");
        }

        private static string ResolveAetherArchonClassName(GameLanguage lang)
        {
            return PickSanctuary7(lang,
                SpecialCosmicMageClassSystem.ClassDisplayNamePt,
                SpecialCosmicMageClassSystem.ClassDisplayNamePt,
                SpecialCosmicMageClassSystem.ClassDisplayNameEn,
                "Archonte de l'Éther",
                "Äther-Archon",
                "以太执政官",
                "أركون الأثير");
        }

        private static string ResolveSanctuarySkillName(GameLanguage lang, string planetId, bool isGlacial)
        {
            if (isGlacial)
            {
                return PickSanctuary7(lang,
                    "Tempestade Criogênica",
                    "Tempestade Criogénica",
                    "Cryo Storm",
                    "Tempête cryogénique",
                    "Kryosturm",
                    "低温风暴",
                    "عاصفة تجميد");
            }
            string slug = ResolveSanctuaryPlanetSlug(planetId);
            if (!string.IsNullOrEmpty(slug))
                return ConquestLocalization.Get(lang, $"secret.skill.{slug}", "Pulso de Éter", "Aether Pulse");
            return ConquestLocalization.Get(lang, "secret.skill.default", "Pulso de Ressonância", "Resonance Pulse");
        }

        private static string FormatSanctuaryRelicRewardSuffix(
            GameLanguage lang,
            int rewardSob,
            int rewardDust,
            int rewardMetals,
            int rewardMinerals,
            int rewardOrganic)
        {
            return PickSanctuary7(lang,
                $" Recompensa da Relíquia: +{rewardSob:N0} SOB · +{rewardDust} Pó · +{rewardMetals} Metais · +{rewardMinerals} Minerais · +{rewardOrganic} Orgânicos.",
                $" Recompensa da Relíquia: +{rewardSob:N0} SOB · +{rewardDust} Pó · +{rewardMetals} Metais · +{rewardMinerals} Minerais · +{rewardOrganic} Orgânicos.",
                $" Relic Reward: +{rewardSob:N0} SOB · +{rewardDust} Dust · +{rewardMetals} Metals · +{rewardMinerals} Minerals · +{rewardOrganic} Organic.",
                $" Récompense de la Relique : +{rewardSob:N0} SOB · +{rewardDust} Poussière · +{rewardMetals} Métaux · +{rewardMinerals} Minéraux · +{rewardOrganic} Organique.",
                $" Reliktbelohnung: +{rewardSob:N0} SOB · +{rewardDust} Staub · +{rewardMetals} Metalle · +{rewardMinerals} Mineralien · +{rewardOrganic} Organisch.",
                $" 遗物奖励：+{rewardSob:N0} SOB · +{rewardDust} 粉尘 · +{rewardMetals} 金属 · +{rewardMinerals} 矿物 · +{rewardOrganic} 有机质。",
                $" مكافأة الأثر: +{rewardSob:N0} SOB · +{rewardDust} غبار · +{rewardMetals} معادن · +{rewardMinerals} خامات · +{rewardOrganic} مواد عضوية.");
        }

        private string ResolveActiveGuardianName(GameLanguage lang, SecretPlanetSceneSpec spec)
        {
            string planetId = ResolveActiveSanctuaryPlanetId();
            if (IsActiveSanctuaryGlacial())
            {
                string ptName = spec != null && !string.IsNullOrWhiteSpace(spec.GuardianNamePt)
                    ? spec.GuardianNamePt
                    : "Sentinela Glacial de Tálassa";
                string enName = spec != null && !string.IsNullOrWhiteSpace(spec.GuardianNameEn)
                    ? spec.GuardianNameEn
                    : "Talassa Glacial Sentinel";
                return PickSanctuary7(lang, ptName, ptName, enName,
                    "Sentinelle Glaciaire de Talassa",
                    "Eiswächter von Talassa",
                    "塔拉萨冰川哨兵",
                    "حارس تالاسا الجليدي");
            }
            string slug = ResolveSanctuaryPlanetSlug(planetId);
            if (!IsActiveSanctuaryAether() && spec != null
                && (!string.IsNullOrWhiteSpace(spec.GuardianNamePt) || !string.IsNullOrWhiteSpace(spec.GuardianNameEn)))
            {
                string ptName = !string.IsNullOrWhiteSpace(spec.GuardianNamePt) ? spec.GuardianNamePt : spec.GuardianNameEn;
                string enName = !string.IsNullOrWhiteSpace(spec.GuardianNameEn) ? spec.GuardianNameEn : spec.GuardianNamePt;
                if (!string.IsNullOrEmpty(slug))
                    return ConquestLocalization.Get(lang, $"secret.planet.{slug}.guardian", ptName, enName);
                return LocalizationCatalog.T(ptName, enName, lang);
            }
            return ConquestLocalization.Get(lang,
                "secret.planet.aether.guardian",
                "Sentinela Guardião do Éter",
                "Aether Guardian Sentinel");
        }

        private string ResolveActiveSanctuaryTelegraphMessage(GameLanguage lang)
        {
            string planetId = ResolveActiveSanctuaryPlanetId();
            bool isGlacial = IsActiveSanctuaryGlacial();
            string skillName = ResolveSanctuarySkillName(lang, planetId, isGlacial);
            return ConquestLocalization.FormatLang(
                lang,
                "secret.status_alert_fmt",
                "Guardião carregando {0}! Use [Q] Égide ou [E] Pulso para interromper.",
                "Guardian charging {0}! Press [Q] Aegis or [E] Burst to interrupt.",
                skillName);
        }

        public void OpenSecretPlanetSanctuary()
        {
            OpenSecretPlanetSanctuary(SecretPlanetBiomeRegistry.SecretPlanetId);
        }

        public void OpenSecretPlanetSanctuary(string planetId)
        {
            if (IsInsideMockPlanet)
                ExitMockPlanetInterior();

            ForceEndKillCamAndRestoreTimeScale();
            _dualLaserVfx?.ForceStopImmediate();
            StopMissileLockAudioAndReset();
            ApplyJetFlightCursorLock(false);

            string resolvedId = string.IsNullOrWhiteSpace(planetId)
                ? SecretPlanetBiomeRegistry.SecretPlanetId
                : planetId.Trim();
            SecretPlanetSceneCatalog.TryGetByPlanetId(resolvedId, out var spec);
            PlanetNode galaxyNode = _session?.Galaxy?.GetPlanetOrSecret(resolvedId);

            _activeSanctuaryPlanetId = resolvedId;
            _activeSanctuaryBiome = ResolveSecretPlanetBiome(resolvedId, galaxyNode, spec);
            bool isGlacial = IsActiveSanctuaryGlacial();
            bool isAether = IsActiveSanctuaryAether();

            IsInsideSecretPlanetSanctuary = true;
            _sanctuaryClock = 0f;
            _sanctuaryStrikeCd = 0f;
            _sanctuaryBurstCd = 0f;
            _sanctuaryGuardCd = 0f;
            _sanctuaryGuardBuffTimer = 0f;
            _sanctuaryGuardianAttackTimer = SanctuaryGuardianAttackIntervalSec;
            _sanctuaryGuardianTelegraphTimer = 0f;
            _sanctuaryGuardianHitFlashTimer = 0f;
            _sanctuaryRecoveryInvulnTimer = 0f;
            _sanctuaryRewardsGranted = false;
            _sanctuaryBriefingOpen = false;
            _sanctuaryConquestLaunched = false;

            int heroLevel = ResolveMainHeroLevel();
            int recLevel = (!isAether && spec != null)
                ? Mathf.Max(12, spec.GuardianRecommendedLevel)
                : (isGlacial ? 48 : 12);
            _sanctuaryEnemyLevel = Mathf.Clamp(Mathf.Max(recLevel, heroLevel + 2), 1, 105);
            var guardianSnap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(_sanctuaryEnemyLevel, MonsterCombatRank.UniqueBoss);

            bool relicAlreadyClaimed = _session != null && _session.HasClaimedSecretPlanetRelic(resolvedId);
            bool guardianAlreadyDefeated = _session != null && _session.IsSecretPlanetGuardianDefeated(resolvedId);
            bool effectiveDefeated = guardianAlreadyDefeated || relicAlreadyClaimed;

            int minBaseHp = (!isAether && spec != null)
                ? Mathf.RoundToInt(spec.GuardianMaxHpBase * ProgressionBalanceCurve.MonsterHpScaleMultiplier)
                : (isGlacial ? Mathf.RoundToInt(880 * ProgressionBalanceCurve.MonsterHpScaleMultiplier) : 220);
            int minBaseAtk = (!isAether && spec != null)
                ? Mathf.Max(14, spec.GuardianAtkBase)
                : (isGlacial ? 37 : 14);

            SecretSanctuaryGuardianMaxHp = Mathf.Max(minBaseHp, guardianSnap.MaxHp);
            SecretSanctuaryGuardianDefeated = effectiveDefeated;
            SecretSanctuaryGuardianHp = effectiveDefeated ? 0 : SecretSanctuaryGuardianMaxHp;
            _sanctuaryGuardianAtk = Mathf.Max(minBaseAtk, guardianSnap.Atk);
            _sanctuaryRewardsGranted = effectiveDefeated;

            SecretSanctuaryHeroMaxResonance = Mathf.Max(180, 140 + heroLevel * 12);
            SecretSanctuaryHeroResonance = SecretSanctuaryHeroMaxResonance;

            if (isGlacial)
            {
                SetSanctuaryStatus(l => effectiveDefeated
                    ? PickSanctuary7(l,
                        "Tálassa Gelada pacificada. O Obelisco da Aurora está pronto para sintonização [F] ou Conquista RTS.",
                        "Tálassa Gelada pacificada. O Obelisco da Aurora está pronto para sintonização [F] ou Conquista RTS.",
                        "Talassa Gelada pacified. The Aurora Obelisk is ready for attunement [F] or RTS Conquest.",
                        "Thalassa Gelée pacifiée. L'Obélisque de l'Aurore est prêt pour l'accord [F] ou la Conquête RTS.",
                        "Gefrorenes Thalassa befriedet. Der Aurora-Obelisk ist bereit zur Einstimmung [F] oder RTS-Eroberung.",
                        "冰封塔拉萨已平定。极光方尖碑已准备好共鸣 [F] 或进行 RTS 征服。",
                        "تمت تهدئة ثالاسا المتجمدة. مسلة الشفق جاهزة للمواءمة [F] أو فتح RTS.")
                    : PickSanctuary7(l,
                        "O Sentinela Glacial protege o Obelisco da Aurora! Use [ESPAÇO] Golpe, [E] Ressonância e [Q] Égide.",
                        "O Sentinela Glacial protege o Obelisco da Aurora! Use [ESPAÇO] Golpe, [E] Ressonância e [Q] Égide.",
                        "The Glacial Sentinel guards the Aurora Obelisk! Use [SPACE] Strike, [E] Resonance Burst, and [Q] Aegis Guard.",
                        "La Sentinelle Glaciaire garde l'Obélisque de l'Aurore ! Utilisez [ESPACE] Frappe, [E] Onde de résonance et [Q] Égide.",
                        "Der Eiswächter bewacht den Aurora-Obelisken! Nutzen Sie [LEER] Schlag, [E] Resonanzimpuls und [Q] Ägis.",
                        "冰川哨兵镇守着极光方尖碑！使用 [空格] 斩击、[E] 共鸣脉冲与 [Q] 圣盾。",
                        "يحرس الحارس الجليدي مسلة الشفق! استخدم [مسافة] ضربة و[E] نبضة الرنين و[Q] درع."));
            }
            else if (!isAether && spec != null)
            {
                string capturedId = resolvedId;
                SecretPlanetSceneSpec capturedSpec = spec;
                SetSanctuaryStatus(l => effectiveDefeated
                    ? ConquestLocalization.FormatLang(
                        l,
                        "secret.status_pacified_fmt",
                        "{0} pacificado. Sintonize o altar [F] para coletar a recompensa.",
                        "{0} pacified. Attune the altar [F] to claim your reward.",
                        ResolveSecretPlanetDisplayName(l, capturedId, capturedSpec))
                    : ConquestLocalization.FormatLang(
                        l,
                        "secret.status_guarding_fmt",
                        "{0} protege o santuário. Use [ESP] Golpe, [E] Pulso e [Q] Égide.",
                        "{0} guards the sanctuary. Use [SPC] Strike, [E] Burst and [Q] Aegis.",
                        ResolveActiveGuardianName(l, capturedSpec)));
            }
            else
            {
                SetSanctuaryStatus(l => effectiveDefeated
                    ? PickSanctuary7(l,
                        "Santuário do Éter pacificado. O Altar do Arconte do Éter está pronto para sintonização [F].",
                        "Santuário do Éter pacificado. O Altar do Arconte do Éter está pronto para sintonização [F].",
                        "Aether Sanctuary pacified. The Aether Archon Altar is ready for attunement [F].",
                        "Sanctuaire de l'Éther pacifié. L'Autel de l'Archonte de l'Éther est prêt pour l'accord [F].",
                        "Ätherheiligtum befriedet. Der Altar des Äther-Archons ist bereit zur Einstimmung [F].",
                        "以太圣殿已平定。以太执政官祭坛已准备好共鸣 [F]。",
                        "تمت تهدئة ملاذ الأثير. مذبح أركون الأثير جاهز للمواءمة [F].")
                    : PickSanctuary7(l,
                        "O Guardião do Éter protege o Altar! Use [ESPAÇO] Golpe, [E] Ressonância e [Q] Égide para vencê-lo.",
                        "O Guardião do Éter protege o Altar! Use [ESPAÇO] Golpe, [E] Ressonância e [Q] Égide para o vencer.",
                        "The Aether Guardian protects the Altar! Use [SPACE] Strike, [E] Resonance Burst, and [Q] Aegis Guard to prevail.",
                        "Le Gardien de l'Éther protège l'Autel ! Utilisez [ESPACE] Frappe, [E] Onde de résonance et [Q] Égide pour vaincre.",
                        "Der Ätherwächter schützt den Altar! Nutzen Sie [LEER] Schlag, [E] Resonanzimpuls und [Q] Ägis, um zu siegen.",
                        "以太守卫镇守着祭坛！使用 [空格] 斩击、[E] 共鸣脉冲与 [Q] 圣盾来击败它。",
                        "يحرس حارس الأثير المذبح! استخدم [مسافة] ضربة و[E] نبضة الرنين و[Q] درع للانتصار."));
            }

            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(false);

            BuildSecretPlanetSanctuaryScene();
            EnsureSecretSanctuaryOverlayUi();
            RefreshSecretSanctuaryOverlayUi();

            if (_sanctuaryOverlayRoot != null)
                _sanctuaryOverlayRoot.style.display = DisplayStyle.Flex;

            UIInputBlocker.SetSoftMenuOpen(SanctuaryModalOwnerKey, true);
            GameCursorTheme.SetUiPointerRequired(SanctuaryCursorKey, true);

            if (_flightCamera != null)
            {
                _flightCamera.transform.position = SecretSanctuaryOriginOffset + new Vector3(0f, 8.6f, -15.5f);
                _flightCamera.transform.LookAt(SecretSanctuaryOriginOffset + new Vector3(0f, 2.8f, 0.8f), Vector3.up);
                _flightCamera.fieldOfView = 58f;
            }

            GameLanguage welcomeLang = GameSettingsManager.CurrentLanguage;
            if (isGlacial)
            {
                OnToastMessage?.Invoke(PickSanctuary7(welcomeLang,
                    "Bem-vindo a Tálassa Gelada (Mundo Glacial Secreto)!",
                    "Bem-vindo a Tálassa Gelada (Mundo Glacial Secreto)!",
                    "Welcome to Talassa Gelada (Secret Glacial World)!",
                    "Bienvenue sur Thalassa Gelée (Monde Glaciaire Secret) !",
                    "Willkommen auf Gefrorenes Thalassa (Geheime Eiswelt)!",
                    "欢迎来到冰封塔拉萨（秘密冰川世界）！",
                    "مرحبًا بك في ثالاسا المتجمدة (العالم الجليدي السري)!"));
            }
            else if (!isAether && spec != null)
            {
                string planetName = ResolveSecretPlanetDisplayName(welcomeLang, resolvedId, spec);
                OnToastMessage?.Invoke(PickSanctuary7(welcomeLang,
                    $"Bem-vindo a {planetName} (Planeta Secreto)!",
                    $"Bem-vindo a {planetName} (Planeta Secreto)!",
                    $"Welcome to {planetName} (Secret Planet)!",
                    $"Bienvenue sur {planetName} (Planète Secrète) !",
                    $"Willkommen auf {planetName} (Geheimplanet)!",
                    $"欢迎来到{planetName}（秘密星球）！",
                    $"مرحبًا بك في {planetName} (كوكب سري)!"));
            }
            else
            {
                OnToastMessage?.Invoke(PickSanctuary7(welcomeLang,
                    "Bem-vindo ao Santuário do Éter (Planeta Secreto)!",
                    "Bem-vindo ao Santuário do Éter (Planeta Secreto)!",
                    "Welcome to Aether Sanctuary (Secret Planet)!",
                    "Bienvenue au Sanctuaire de l'Éther (Planète Secrète) !",
                    "Willkommen im Ätherheiligtum (Geheimplanet)!",
                    "欢迎来到以太圣殿（秘密星球）！",
                    "مرحبًا بك في ملاذ الأثير (كوكب سري)!"));
            }
        }

        public void ExitSecretPlanetSanctuary()
        {
            if (!IsInsideSecretPlanetSanctuary) return;
            IsInsideSecretPlanetSanctuary = false;
            _sanctuaryBriefingOpen = false;
            _sanctuaryConquestLaunched = false;
            _sanctuaryRecoveryInvulnTimer = 0f;

            if (_sanctuaryBriefingModal != null && _sanctuaryBriefingModal.IsOpen)
                _sanctuaryBriefingModal.Close();

            DestroySecretSanctuaryScene();

            if (_sanctuaryOverlayRoot != null)
                _sanctuaryOverlayRoot.style.display = DisplayStyle.None;

            UIInputBlocker.SetSoftMenuOpen(SanctuaryModalOwnerKey, false);
            GameCursorTheme.SetUiPointerRequired(SanctuaryCursorKey, false);

            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(IsActive);

            SnapCameraBehindShip();
            RefreshConquestRings();
            GameLanguage exitLang = GameSettingsManager.CurrentLanguage;
            if (IsActiveSanctuaryGlacial())
            {
                OnToastMessage?.Invoke(PickSanctuary7(exitLang,
                    "Retornou à órbita de Tálassa Gelada no Espaço 3D.",
                    "Regressou à órbita de Tálassa Gelada no Espaço 3D.",
                    "Returned to Talassa Gelada orbit in 3D Space.",
                    "Retour en orbite de Thalassa Gelée dans l'Espace 3D.",
                    "Zurück in der Umlaufbahn von Gefrorenes Thalassa im 3D-Raum.",
                    "已返回 3D 太空中的冰封塔拉萨轨道。",
                    "تمت العودة إلى مدار ثالاسا المتجمدة في الفضاء ثلاثي الأبعاد."));
            }
            else if (!IsActiveSanctuaryAether())
            {
                string exitedId = ResolveActiveSanctuaryPlanetId();
                SecretPlanetSceneCatalog.TryGetByPlanetId(exitedId, out var exitedSpec);
                string exitedName = ResolveSecretPlanetDisplayName(exitLang, exitedId, exitedSpec);
                OnToastMessage?.Invoke(PickSanctuary7(exitLang,
                    $"Retornou à órbita de {exitedName} no Espaço 3D.",
                    $"Regressou à órbita de {exitedName} no Espaço 3D.",
                    $"Returned to {exitedName} orbit in 3D Space.",
                    $"Retour en orbite de {exitedName} dans l'Espace 3D.",
                    $"Zurück in der Umlaufbahn von {exitedName} im 3D-Raum.",
                    $"已返回 3D 太空中的{exitedName}轨道。",
                    $"تمت العودة إلى مدار {exitedName} في الفضاء ثلاثي الأبعاد."));
            }
            else
            {
                OnToastMessage?.Invoke(PickSanctuary7(exitLang,
                    "Retornou à órbita do Santuário do Éter no Espaço 3D.",
                    "Regressou à órbita do Santuário do Éter no Espaço 3D.",
                    "Returned to Aether Sanctuary orbit in 3D Space.",
                    "Retour en orbite du Sanctuaire de l'Éther dans l'Espace 3D.",
                    "Zurück in der Umlaufbahn des Ätherheiligtums im 3D-Raum.",
                    "已返回 3D 太空中的以太圣殿轨道。",
                    "تمت العودة إلى مدار ملاذ الأثير في الفضاء ثلاثي الأبعاد."));
            }
        }

        public bool OpenSecretPlanetConquestBriefing(string planetId = null)
        {
            string targetId = string.IsNullOrWhiteSpace(planetId)
                ? ResolveActiveSanctuaryPlanetId()
                : planetId.Trim();
            SecretPlanetSceneCatalog.TryGetByPlanetId(targetId, out var spec);
            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            if (!SupportsSecretPlanetConquest(targetId, spec))
            {
                OnToastMessage?.Invoke(ConquestLocalization.Get(
                    lang,
                    "secret.no_rts_theater",
                    "Este santuário secreto não possui teatro de Conquista RTS.",
                    "This secret sanctuary is not a planetary RTS conquest theater."));
                return false;
            }
            if (_sanctuaryConquestLaunched || SquadBattleLauncher.IsActive)
                return false;

            PlanetNode planetNode = _session?.Galaxy?.GetPlanetOrSecret(targetId);
            if (planetNode == null)
            {
                string fallbackName = ResolveSecretPlanetDisplayName(lang, targetId, spec);
                planetNode = new PlanetNode
                {
                    PlanetId = targetId,
                    Name = fallbackName,
                    Biome = ResolveSecretPlanetBiome(targetId, null, spec),
                    DangerLevel = spec != null ? Mathf.Max(1, spec.PlanetTier) : (IsTalassaGeladaPlanetId(targetId) ? 3 : 2),
                    RequiredMinLevel = IsTalassaGeladaPlanetId(targetId) ? 48 : (spec != null ? Mathf.Max(1, spec.RequiredMinLevel > 0 ? spec.RequiredMinLevel : spec.GuardianRecommendedLevel) : 12),
                    Rarity = PlanetRarity.Rare,
                    IsColonized = false,
                    OrbitalDefenseCleared = true
                };
            }

            _sanctuaryBriefingModal = PlanetaryConquestBriefingModalView.GetOrCreate(transform);
            _sanctuaryBriefingOpen = true;
            _sanctuaryBriefingModal.Show(
                _session,
                planetNode,
                onLaunch: (pid, chosenDifficulty) =>
                {
                    _sanctuaryBriefingOpen = false;
                    LaunchSecretPlanetConquestFromBriefing(pid, spec, planetNode, chosenDifficulty);
                },
                onClose: () =>
                {
                    _sanctuaryBriefingOpen = false;
                });
            return true;
        }

        private void LaunchSecretPlanetConquestFromBriefing(
            string planetId,
            SecretPlanetSceneSpec spec,
            PlanetNode planetNode,
            SquadAiDifficulty chosenDifficulty)
        {
            if (_sanctuaryConquestLaunched || SquadBattleLauncher.IsActive)
                return;

            GameLanguage launchLang = GameSettingsManager.CurrentLanguage;
            string resolvedPid = string.IsNullOrWhiteSpace(planetId) ? ResolveActiveSanctuaryPlanetId() : planetId.Trim();
            int tier = planetNode != null ? Mathf.Max(1, planetNode.DangerLevel) : (spec != null ? Mathf.Max(1, spec.PlanetTier) : 3);
            string displayName = planetNode != null && !string.IsNullOrWhiteSpace(planetNode.Name)
                ? planetNode.Name
                : ResolveSecretPlanetDisplayName(launchLang, resolvedPid, spec);

            if (Application.isPlaying)
                _session?.SaveActiveCampaignDirect();

            _sanctuaryConquestLaunched = true;
            bool launched = SquadBattleLauncher.LaunchPlanetaryConquest(
                _session,
                resolvedPid,
                displayName,
                tier,
                chosenDifficulty,
                onComplete: victory =>
                {
                    _sanctuaryConquestLaunched = false;
                    _session?.NotifyStateChanged();
                    RefreshConquestRings();
                    RefreshSecretSanctuaryOverlayUi();
                    GameLanguage doneLang = GameSettingsManager.CurrentLanguage;
                    if (victory)
                    {
                        string banner = ConquestLocalization.Get(
                            doneLang,
                            "secret.conquered_banner",
                            "Planeta Secreto Conquistado",
                            "Secret Planet Conquered");
                        OnToastMessage?.Invoke(PickSanctuary7(doneLang,
                            $"VITÓRIA! {banner}: {displayName}",
                            $"VITÓRIA! {banner}: {displayName}",
                            $"VICTORY! {banner}: {displayName}",
                            $"VICTOIRE ! {banner} : {displayName}",
                            $"SIEG! {banner}: {displayName}",
                            $"胜利！{banner}：{displayName}",
                            $"انتصار! {banner}: {displayName}"));
                    }
                    else
                    {
                        OnToastMessage?.Invoke(PickSanctuary7(doneLang,
                            $"Retornou da Conquista Planetária de {displayName}.",
                            $"Regressou da Conquista Planetária de {displayName}.",
                            $"Returned from planetary conquest of {displayName}.",
                            $"Retour de la conquête planétaire de {displayName}.",
                            $"Aus der Planeteneroberung von {displayName} zurückgekehrt.",
                            $"已从{displayName}的行星征服战返回。",
                            $"تمت العودة من فتح كوكب {displayName}."));
                    }
                },
                onRefreshAfterConquest: _ =>
                {
                    RefreshConquestRings();
                    RefreshSecretSanctuaryOverlayUi();
                },
                onSaveGame: () =>
                {
                    if (Application.isPlaying)
                        _session?.SaveActiveCampaignDirect();
                },
                onShowToast: (msg, _, __) => OnToastMessage?.Invoke(msg));

            if (!launched || !SquadBattleLauncher.IsActive)
                _sanctuaryConquestLaunched = false;
        }

        private void BuildSecretPlanetSanctuaryScene()
        {
            DestroySecretSanctuaryScene();

            string activePlanetId = ResolveActiveSanctuaryPlanetId();
            SecretPlanetSceneCatalog.TryGetByPlanetId(activePlanetId, out var spec);
            bool isGlacial = IsActiveSanctuaryGlacial();
            bool isAether = IsActiveSanctuaryAether();

            _secretSanctuaryRoot = new GameObject("SecretPlanetSanctuary_InteriorRoot");
            _secretSanctuaryRoot.transform.SetParent(transform, false);
            _secretSanctuaryRoot.transform.position = SecretSanctuaryOriginOffset;

            Shader litShader = (_litTemplate != null ? _litTemplate.shader : null)
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            Material interiorTerrainMat;
            Material aetherGoldMat;
            Material plasmaCoreMat;
            Material orbitalSealMat;

            if (isGlacial)
            {
                // =========================================================================
                // APRESENTAÇÃO GLACIAL CANÔNICA (Tálassa Gelada / cosmos_planet_18 / PlanetBiome.Glacial)
                // =========================================================================
                var iceAlbedo = Resources.Load<Texture2D>(GlacialIceAlbedoPath);
                var iceNormal = Resources.Load<Texture2D>(GlacialIceNormalPath);
                var snowAlbedo = Resources.Load<Texture2D>(GlacialSnowAlbedoPath);
                var snowNormal = Resources.Load<Texture2D>(GlacialSnowNormalPath);
                var glacialEmissive = Resources.Load<Texture2D>(GlacialEmissivePath);
                var orbitalRingTex = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.OrbitalRingPath);

                interiorTerrainMat = CreateSanctumPbrMaterial(
                    litShader,
                    "Mat_Sanctum_GlacialIce",
                    iceAlbedo,
                    iceNormal,
                    null,
                    new Color(0.74f, 0.94f, 1.00f, 1f),
                    metallic: 0.14f,
                    smoothness: 0.78f,
                    bumpScale: 1.15f);
                if (interiorTerrainMat != null)
                    _sanctuaryRuntimeMaterials.Add(interiorTerrainMat);

                aetherGoldMat = CreateSanctumPbrMaterial(
                    litShader,
                    "Mat_Sanctum_GlacialSnow",
                    snowAlbedo ?? iceAlbedo,
                    snowNormal ?? iceNormal,
                    null,
                    new Color(0.88f, 0.97f, 1.00f, 1f),
                    metallic: 0.06f,
                    smoothness: 0.62f,
                    bumpScale: 0.90f);
                if (aetherGoldMat != null)
                    _sanctuaryRuntimeMaterials.Add(aetherGoldMat);

                plasmaCoreMat = CreateSanctumPbrMaterial(
                    litShader,
                    "Mat_Sanctum_GlacialAuroraCore",
                    glacialEmissive ?? iceAlbedo,
                    iceNormal,
                    glacialEmissive,
                    new Color(0.32f, 0.96f, 1.00f, 1f),
                    metallic: 0.18f,
                    smoothness: 0.88f,
                    bumpScale: 0.85f,
                    emissionColor: new Color(0.24f, 0.92f, 1.15f, 1f));
                if (plasmaCoreMat != null)
                    _sanctuaryRuntimeMaterials.Add(plasmaCoreMat);

                orbitalSealMat = CreateSanctumPbrMaterial(
                    litShader,
                    "Mat_Sanctum_GlacialSeal",
                    orbitalRingTex ?? iceAlbedo,
                    null,
                    orbitalRingTex,
                    new Color(0.68f, 0.98f, 1.00f, 1f),
                    metallic: 0.22f,
                    smoothness: 0.82f,
                    bumpScale: 0f,
                    emissionColor: new Color(0.36f, 0.96f, 1.20f, 1f));
                if (orbitalSealMat != null)
                    _sanctuaryRuntimeMaterials.Add(orbitalSealMat);
            }
            else
            {
                // =========================================================================
                // REGRA EXTERIOR = INTERIOR (7/7 TEXTURAS COMPARTILHADAS DE SecretPlanet/)
                // =========================================================================
                // 1..5: crust_albedo, crust_normal, crust_mask, plasma_core, flow_energy (_UseWorldSpaceTriplanar = 1)
                interiorTerrainMat = SecretPlanetMaterialFactory.CreateInteriorTerrainMaterial(_litTemplate);
                if (interiorTerrainMat != null && interiorTerrainMat.HasProperty("_SunWorldPos"))
                {
                    Vector3 sunPos = SecretSanctuaryOriginOffset + new Vector3(40f, 65f, 35f);
                    interiorTerrainMat.SetVector("_SunWorldPos", new Vector4(sunPos.x, sunPos.y, sunPos.z, 1f));
                }
                if (interiorTerrainMat != null)
                    _sanctuaryRuntimeMaterials.Add(interiorTerrainMat);

                var crustAlbedo = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.CrustAlbedoPath);
                var crustNormal = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.CrustNormalPath);
                var plasmaCore = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.PlasmaCorePath);
                var flowEnergy = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.FlowEnergyPath);
                var orbitalRingTex = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.OrbitalRingPath);

                aetherGoldMat = interiorTerrainMat;
                plasmaCoreMat = interiorTerrainMat;
                orbitalSealMat = interiorTerrainMat;

                if (litShader != null || _litTemplate != null)
                {
                    Color accent = (!isAether && spec != null)
                        ? new Color(spec.AccentColor.R, spec.AccentColor.G, spec.AccentColor.B, 1f)
                        : new Color(0.92f, 0.42f, 1.00f, 1f);
                    Color secondaryAccent = (!isAether && spec != null)
                        ? new Color(spec.SecondaryAccentColor.R, spec.SecondaryAccentColor.G, spec.SecondaryAccentColor.B, 1f)
                        : new Color(0.98f, 0.80f, 0.36f, 1f);

                    aetherGoldMat = CreateSanctumPbrMaterial(
                        litShader,
                        "Mat_Sanctum_AetherGold_Shared",
                        crustAlbedo,
                        crustNormal,
                        null,
                        secondaryAccent,
                        metallic: 0.88f,
                        smoothness: 0.72f,
                        bumpScale: 0.9f);
                    if (aetherGoldMat != null)
                        _sanctuaryRuntimeMaterials.Add(aetherGoldMat);

                    plasmaCoreMat = CreateSanctumPbrMaterial(
                        litShader,
                        "Mat_Sanctum_PlasmaCore_Shared",
                        plasmaCore,
                        null,
                        flowEnergy,
                        accent,
                        metallic: 0.12f,
                        smoothness: 0.82f,
                        bumpScale: 0f,
                        emissionColor: new Color(accent.r * 1.45f, accent.g * 1.45f, accent.b * 1.45f, 1f));
                    if (plasmaCoreMat != null)
                        _sanctuaryRuntimeMaterials.Add(plasmaCoreMat);

                    orbitalSealMat = CreateSanctumPbrMaterial(
                        litShader,
                        "Mat_Sanctum_OrbitalSeal_Shared",
                        orbitalRingTex,
                        null,
                        orbitalRingTex,
                        new Color(1.00f, 0.88f, 0.56f, 1f),
                        metallic: 0.25f,
                        smoothness: 0.78f,
                        bumpScale: 0f,
                        emissionColor: new Color(1.40f, 1.06f, 0.42f, 1f));
                    if (orbitalSealMat != null)
                        _sanctuaryRuntimeMaterials.Add(orbitalSealMat);
                }
            }

            _sanctuaryInteriorTerrainMaterial = interiorTerrainMat;

            // 1. Plataforma Santuário (< 24m)
            string platformPath = isGlacial ? GlacialPlatformModelPath : "Models/SpaceProps/space_sanctum_platform";
            var platform = InstantiateSpacePropOrSmoothFallback(
                platformPath,
                "SecretSanctum_PlatformDais",
                _secretSanctuaryRoot.transform,
                fitTargetRadius: 0f,
                secondaryResourcePath: "Models/SpaceProps/space_sanctum_platform");
            platform.transform.localPosition = Vector3.zero;
            if (isGlacial)
                FitAndGroundSanctumProp(platform, targetRadius: 7.5f, targetGroundY: 0f);
            BindSanctumSharedMaterials(platform, interiorTerrainMat, aetherGoldMat, plasmaCoreMat, orbitalSealMat);

            // 2. Altar [F] (< 24m) — IWorldInteractable!
            string altarPath = isGlacial
                ? (spec != null && !string.IsNullOrWhiteSpace(spec.AltarModelPath) ? spec.AltarModelPath : GlacialAltarModelPath)
                : (!isAether && spec != null && !string.IsNullOrWhiteSpace(spec.AltarModelPath) ? spec.AltarModelPath : "Models/SpaceProps/space_sanctum_altar");
            _secretSanctuaryAltarGo = InstantiateSpacePropOrSmoothFallback(
                altarPath,
                "SecretSanctum_AltarInteractable",
                _secretSanctuaryRoot.transform,
                fitTargetRadius: 0f,
                secondaryResourcePath: "Models/SpaceProps/space_sanctum_altar");
            _secretSanctuaryAltarGo.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            if (!isAether)
                FitAndGroundSanctumProp(_secretSanctuaryAltarGo, targetRadius: 1.6f, targetGroundY: 1.25f);
            BindSanctumSharedMaterials(_secretSanctuaryAltarGo, interiorTerrainMat, aetherGoldMat, plasmaCoreMat, orbitalSealMat);
            var altarInteractable = _secretSanctuaryAltarGo.AddComponent<SecretSanctumInteractable>();
            altarInteractable.InteractableId = isGlacial ? "secret_talassa_altar" : "secret_sanctum_altar";
            altarInteractable.SearchRadiusMeters = 2.6f;

            // 3. Sentinela Guardião (< 24m) — IWorldInteractable!
            string guardianPath = isGlacial
                ? (spec != null && !string.IsNullOrWhiteSpace(spec.GuardianModelPath) ? spec.GuardianModelPath : GlacialGuardianModelPath)
                : (!isAether && spec != null && !string.IsNullOrWhiteSpace(spec.GuardianModelPath) ? spec.GuardianModelPath : "Models/SpaceProps/space_sanctum_guardian");
            _secretSanctuaryGuardianGo = InstantiateSpacePropOrSmoothFallback(
                guardianPath,
                "SecretSanctum_GuardianSentinel",
                _secretSanctuaryRoot.transform,
                fitTargetRadius: 0f,
                secondaryResourcePath: "Models/SpaceProps/space_sanctum_guardian");
            _secretSanctuaryGuardianGo.transform.localPosition = new Vector3(0f, 1.25f, 3.8f);
            _secretSanctuaryGuardianGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            if (!isAether)
                FitAndGroundSanctumProp(_secretSanctuaryGuardianGo, targetRadius: 2.2f, targetGroundY: 1.25f);
            _sanctuaryGuardianBaseScale = _secretSanctuaryGuardianGo.transform.localScale;
            _sanctuaryGuardianBaseY = isAether ? 1.60f : (_secretSanctuaryGuardianGo.transform.localPosition.y + 0.35f);
            BindSanctumSharedMaterials(_secretSanctuaryGuardianGo, interiorTerrainMat, aetherGoldMat, plasmaCoreMat, orbitalSealMat);
            var guardianInteractable = _secretSanctuaryGuardianGo.AddComponent<SecretSanctumInteractable>();
            guardianInteractable.InteractableId = isGlacial ? "secret_talassa_guardian" : "secret_sanctum_guardian";
            guardianInteractable.SearchRadiusMeters = 3.0f;
            if (SecretSanctuaryGuardianDefeated)
                _secretSanctuaryGuardianGo.transform.localScale = _sanctuaryGuardianBaseScale * 0.72f;

            // 4. 6 Pilares em torno do Santuário (R = 10.5m, < 24m)
            const int pillarCount = 6;
            for (int p = 0; p < pillarCount; p++)
            {
                float ang = (p / (float)pillarCount) * Mathf.PI * 2f + Mathf.PI / 6f;
                string pillarPath = isGlacial
                    ? ((p % 2 == 0) ? GlacialSpirePillarModelPath : GlacialArchPillarModelPath)
                    : "Models/SpaceProps/space_sanctum_crystal_pillar";
                var pillar = InstantiateSpacePropOrSmoothFallback(
                    pillarPath,
                    $"SecretSanctum_CrystalPillar_{p + 1:00}",
                    _secretSanctuaryRoot.transform,
                    fitTargetRadius: 0f,
                    secondaryResourcePath: "Models/SpaceProps/space_sanctum_crystal_pillar");
                pillar.transform.localPosition = new Vector3(Mathf.Cos(ang) * 10.5f, 0f, Mathf.Sin(ang) * 10.5f);
                pillar.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f);
                if (isGlacial)
                    FitAndGroundSanctumProp(pillar, targetRadius: 2.8f, targetGroundY: 0f);
                BindSanctumSharedMaterials(pillar, interiorTerrainMat, aetherGoldMat, plasmaCoreMat, orbitalSealMat);
            }

            // 5. Textura compartilhada #7 (secret_planet_orbital_ring): Selo Rúnico Gigante no piso sob o Altar
            Material additiveSealMat = SecretPlanetMaterialFactory.CreateOrbitalRingMaterial(1.85f);
            if (isGlacial)
                ApplySanctumRibbonTint(additiveSealMat, new Color(0.36f, 0.96f, 1.00f, 0.92f));
            else if (!isAether && spec != null)
                ApplySanctumRibbonTint(additiveSealMat, new Color(spec.AccentColor.R, spec.AccentColor.G, spec.AccentColor.B, 0.90f));
            _sanctuaryRuntimeMaterials.Add(additiveSealMat);
            var sealGo = CreateMeshVisualObject(
                "SecretSanctum_ArchonRunicSeal",
                _secretSanctuaryRoot.transform,
                GetOrCreateUnitQuadMesh(),
                additiveSealMat);
            sealGo.transform.localPosition = new Vector3(0f, 1.29f, 0f);
            sealGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sealGo.transform.localScale = new Vector3(6.4f, 6.4f, 1f);
            _secretSanctuarySealTransform = sealGo.transform;

            // 6. Textura compartilhada #6 (secret_planet_plasma_ribbon): 2 Auroras Cósmicas envolvendo o céu do Santuário
            _secretSanctuaryAuroras.Clear();
            float[] auroraRadii = { 14.0f, 16.5f };
            float[] auroraHeights = { 7.6f, 9.4f };
            for (int a = 0; a < 2; a++)
            {
                Mesh auroraMesh = SecretPlanetMaterialFactory.BuildOpenCylinderRibbonMesh(auroraRadii[a], auroraHeights[a], 48);
                _sanctuaryRuntimeMeshes.Add(auroraMesh);
                Material auroraMat = SecretPlanetMaterialFactory.CreatePlasmaRibbonMaterial(
                    scrollSpeedU: a == 0 ? 0.14f : -0.11f,
                    intensity: a == 0 ? 1.95f : 1.45f);
                if (isGlacial)
                    ApplySanctumRibbonTint(auroraMat, a == 0
                        ? new Color(0.30f, 0.96f, 1.00f, 0.92f)
                        : new Color(0.62f, 0.92f, 1.00f, 0.86f));
                else if (!isAether && spec != null)
                    ApplySanctumRibbonTint(auroraMat, a == 0
                        ? new Color(spec.AccentColor.R, spec.AccentColor.G, spec.AccentColor.B, 0.92f)
                        : new Color(spec.SecondaryAccentColor.R, spec.SecondaryAccentColor.G, spec.SecondaryAccentColor.B, 0.86f));
                _sanctuaryRuntimeMaterials.Add(auroraMat);

                var auroraGo = CreateMeshVisualObject($"SecretSanctum_SkyAurora_{a + 1}", _secretSanctuaryRoot.transform, auroraMesh, auroraMat);
                auroraGo.transform.localPosition = new Vector3(0f, 6.5f + a * 2.4f, 0f);
                auroraGo.transform.localRotation = Quaternion.Euler(a == 0 ? 8f : -10f, a * 45f, a == 0 ? -6f : 7f);
                _secretSanctuaryAuroras.Add(auroraGo.transform);
            }

            // 7. Iluminação dramática do Santuário (glacial ciano-gelo para Tálassa Gelada; violeta-ouro para Éter)
            var keyLightGo = new GameObject("SecretSanctum_KeyLight");
            keyLightGo.transform.SetParent(_secretSanctuaryRoot.transform, false);
            keyLightGo.transform.localRotation = Quaternion.Euler(46f, -32f, 0f);
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = isGlacial
                ? new Color(0.76f, 0.94f, 1.00f)
                : (!isAether && spec != null ? new Color(spec.SunColor.R, spec.SunColor.G, spec.SunColor.B) : new Color(0.96f, 0.86f, 1.00f));
            keyLight.intensity = isGlacial ? 1.75f : 1.65f;
            keyLight.shadows = LightShadows.None;

            var altarGlowGo = new GameObject("SecretSanctum_AltarPointLight");
            altarGlowGo.transform.SetParent(_secretSanctuaryRoot.transform, false);
            altarGlowGo.transform.localPosition = new Vector3(0f, 4.2f, 0f);
            var altarLight = altarGlowGo.AddComponent<Light>();
            altarLight.type = LightType.Point;
            altarLight.color = isGlacial
                ? new Color(0.24f, 0.96f, 1.00f)
                : (!isAether && spec != null ? new Color(spec.AccentColor.R, spec.AccentColor.G, spec.AccentColor.B) : new Color(0.84f, 0.42f, 1.00f));
            altarLight.intensity = isGlacial ? 5.8f : 5.5f;
            altarLight.range = 24f;
            altarLight.shadows = LightShadows.None;

            // 8. TRAVA OBRIGATÓRIA DE VISUAL 3D (docs/INTERACTABLE_VISUAL_GUARD.md)
            SecretSanctuaryVisualGuardFailureCount = InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "SecretPlanetSanctuary");
            InteractableVisualGuard.VerifyRuntime(_secretSanctuaryAltarGo, "SecretSanctumAltar");
            InteractableVisualGuard.VerifyRuntime(_secretSanctuaryGuardianGo, "SecretSanctumGuardian");
        }

        private Material CreateSanctumPbrMaterial(
            Shader litShader,
            string matName,
            Texture2D albedo,
            Texture2D normalMap,
            Texture2D emissiveMap,
            Color baseColor,
            float metallic,
            float smoothness,
            float bumpScale,
            Color? emissionColor = null)
        {
            Material mat = litShader != null
                ? new Material(litShader) { name = matName }
                : (_litTemplate != null ? new Material(_litTemplate) { name = matName } : null);
            if (mat == null) return null;

            if (albedo != null)
            {
                mat.SetTexture("_BaseMap", albedo);
                mat.mainTexture = albedo;
            }
            if (normalMap != null && bumpScale > 0.001f)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normalMap);
                mat.SetFloat("_BumpScale", bumpScale);
            }
            if (emissiveMap != null || emissionColor.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (emissiveMap != null)
                    mat.SetTexture("_EmissionMap", emissiveMap);
                mat.SetColor("_EmissionColor", emissionColor ?? baseColor);
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        private static void ApplySanctumRibbonTint(Material mat, Color tint)
        {
            if (mat == null) return;
            if (mat.HasProperty("_TintColor"))
                mat.SetColor("_TintColor", tint);
            mat.color = tint;
        }

        private static void FitAndGroundSanctumProp(GameObject root, float targetRadius, float targetGroundY)
        {
            if (root == null) return;
            bool hasBounds = false;
            Bounds localBounds = default;
            Matrix4x4 worldToLocal = root.transform.worldToLocalMatrix;

            var meshFilters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                EncapsulateMeshBounds(ref hasBounds, ref localBounds, mf.sharedMesh.bounds, worldToLocal * mf.transform.localToWorldMatrix);
            }

            var skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null || smr.sharedMesh == null) continue;
                EncapsulateMeshBounds(ref hasBounds, ref localBounds, smr.sharedMesh.bounds, worldToLocal * smr.transform.localToWorldMatrix);
            }

            if (!hasBounds) return;
            float maxExtent = Mathf.Max(localBounds.extents.x, Mathf.Max(localBounds.extents.y, localBounds.extents.z));
            if (maxExtent <= 0.0001f) return;

            float scale = Mathf.Max(0.05f, targetRadius / maxExtent);
            root.transform.localScale = Vector3.one * scale;
            Vector3 p = root.transform.localPosition;
            p.y = targetGroundY - (localBounds.min.y * scale);
            root.transform.localPosition = p;
        }

        private static void BindSanctumSharedMaterials(
            GameObject root,
            Material interiorTerrainMat,
            Material aetherGoldMat,
            Material plasmaCoreMat,
            Material orbitalSealMat)
        {
            if (root == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                var orig = ren.sharedMaterials;
                int count = Mathf.Max(1, orig != null ? orig.Length : 1);
                var bound = new Material[count];
                for (int m = 0; m < count; m++)
                {
                    string slotName = (orig != null && m < orig.Length && orig[m] != null) ? orig[m].name : string.Empty;
                    if (slotName.IndexOf("AetherGold", StringComparison.OrdinalIgnoreCase) >= 0)
                        bound[m] = aetherGoldMat;
                    else if (slotName.IndexOf("PlasmaCore", StringComparison.OrdinalIgnoreCase) >= 0)
                        bound[m] = plasmaCoreMat;
                    else if (slotName.IndexOf("OrbitalSeal", StringComparison.OrdinalIgnoreCase) >= 0)
                        bound[m] = orbitalSealMat;
                    else
                        bound[m] = interiorTerrainMat;
                }
                ren.sharedMaterials = bound;
                ren.enabled = true;
                ren.shadowCastingMode = ShadowCastingMode.Off;
                ren.receiveShadows = false;
            }
        }

        private void DestroySecretSanctuaryScene()
        {
            if (_secretSanctuaryRoot != null)
            {
                SafeDestroy(_secretSanctuaryRoot);
                _secretSanctuaryRoot = null;
            }
            _secretSanctuaryAltarGo = null;
            _secretSanctuaryGuardianGo = null;
            _sanctuaryInteriorTerrainMaterial = null;
            _secretSanctuarySealTransform = null;
            _secretSanctuaryAuroras.Clear();

            for (int i = 0; i < _sanctuaryRuntimeMaterials.Count; i++)
                SafeDestroy(_sanctuaryRuntimeMaterials[i]);
            _sanctuaryRuntimeMaterials.Clear();

            for (int i = 0; i < _sanctuaryRuntimeMeshes.Count; i++)
                SafeDestroy(_sanctuaryRuntimeMeshes[i]);
            _sanctuaryRuntimeMeshes.Clear();
        }

        private void ClearSecretPlanetResources()
        {
            IsInsideSecretPlanetSanctuary = false;
            _sanctuaryBriefingOpen = false;
            _sanctuaryConquestLaunched = false;
            _sanctuaryRecoveryInvulnTimer = 0f;
            if (_sanctuaryBriefingModal != null && _sanctuaryBriefingModal.IsOpen)
                _sanctuaryBriefingModal.Close();
            _sanctuaryBriefingModal = null;
            DestroySecretPlanetExteriorVisual();
            DestroySecretSanctuaryScene();

            if (_sanctuaryDocRoot != null)
            {
                UIInputBlocker.UnregisterPanelRoot(_sanctuaryDocRoot);
                _sanctuaryDocRoot = null;
            }
            if (_sanctuaryOverlayDoc != null)
            {
                SafeDestroy(_sanctuaryOverlayDoc.gameObject);
                _sanctuaryOverlayDoc = null;
            }
            if (_sanctuaryPanelSettings != null)
            {
                SafeDestroy(_sanctuaryPanelSettings);
                _sanctuaryPanelSettings = null;
            }
            _sanctuaryOverlayRoot = null;
            _sanctuaryCard = null;
            _sanctuaryConquestBtn = null;
            UIInputBlocker.SetSoftMenuOpen(SanctuaryModalOwnerKey, false);
            GameCursorTheme.SetUiPointerRequired(SanctuaryCursorKey, false);
        }

        // =========================================================================
        // FASE 1 (GUARDIÃO DO ÉTER) & FASE 2 (ALTAR [F] -> UNLOCK arconte_eter)
        // =========================================================================

        private bool IsSanctuaryPausedByModal()
        {
            return _sanctuaryBriefingOpen
                || _sanctuaryConquestLaunched
                || SquadBattleLauncher.IsActive
                || UIInputBlocker.IsModalOpenFor(PlanetaryConquestBriefingModalView.InputOwner);
        }

        public bool PerformSanctuaryStrike()
        {
            if (!IsInsideSecretPlanetSanctuary || IsSanctuaryPausedByModal() || SecretSanctuaryGuardianDefeated || _sanctuaryStrikeCd > 0f)
                return false;

            _sanctuaryStrikeCd = 0.85f;
            int dmg = ComputeSanctuaryHeroDamage(multiplier: 1.0f);
            ApplyDamageToSanctuaryGuardian(dmg, isResonanceBurst: false);
            return true;
        }

        public bool PerformSanctuaryResonanceBurst()
        {
            if (!IsInsideSecretPlanetSanctuary || IsSanctuaryPausedByModal() || SecretSanctuaryGuardianDefeated || _sanctuaryBurstCd > 0f)
                return false;

            _sanctuaryBurstCd = 3.8f;
            int dmg = ComputeSanctuaryHeroDamage(multiplier: 2.35f);
            bool interrupted = _sanctuaryGuardianTelegraphTimer > 0f;
            if (interrupted)
            {
                _sanctuaryGuardianTelegraphTimer = 0f;
                _sanctuaryGuardianAttackTimer = SanctuaryGuardianAttackIntervalSec;
            }
            ApplyDamageToSanctuaryGuardian(dmg, isResonanceBurst: true, interruptedTelegraph: interrupted);
            return true;
        }

        public bool PerformSanctuaryAegisGuard()
        {
            if (!IsInsideSecretPlanetSanctuary || IsSanctuaryPausedByModal() || SecretSanctuaryGuardianDefeated || _sanctuaryGuardCd > 0f)
                return false;

            _sanctuaryGuardCd = 3.4f;
            _sanctuaryGuardBuffTimer = 2.2f;
            int heal = Mathf.Max(18, SecretSanctuaryHeroMaxResonance / 8);
            SecretSanctuaryHeroResonance = Mathf.Min(SecretSanctuaryHeroMaxResonance, SecretSanctuaryHeroResonance + heal);
            SetSanctuaryStatus(l => ConquestLocalization.FormatLang(
                l,
                "secret.status_aegis_heal_fmt",
                "Égide ativa (-75% dano) e +{0} de Ressonância restaurada.",
                "Aegis active (-75% dmg) and +{0} Resonance restored.",
                heal));
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.MagicCast, 0.8f);
            RefreshSecretSanctuaryOverlayUi();
            return true;
        }

        private static string PickSanctuary7(
            GameLanguage lang,
            string br,
            string pt,
            string en,
            string fr,
            string al,
            string ch,
            string ar)
        {
            switch (lang)
            {
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default: return br;
            }
        }

        public bool TryAttuneSanctumAltar()
        {
            if (!IsInsideSecretPlanetSanctuary || IsSanctuaryPausedByModal())
                return false;

            string planetId = ResolveActiveSanctuaryPlanetId();
            SecretPlanetSceneCatalog.TryGetByPlanetId(planetId, out var spec);
            bool isGlacial = IsActiveSanctuaryGlacial();
            bool isAether = IsActiveSanctuaryAether();
            GameLanguage lang = GameSettingsManager.CurrentLanguage;

            if (!SecretSanctuaryGuardianDefeated)
            {
                if (isGlacial)
                {
                    SetSanctuaryStatus(l =>
                    {
                        string gName = ResolveActiveGuardianName(l, spec);
                        return PickSanctuary7(l,
                            $"{gName} bloqueia o Obelisco da Aurora! Derrote-o primeiro.",
                            $"{gName} bloqueia o Obelisco da Aurora! Derrote-o primeiro.",
                            $"{gName} seals the Aurora Obelisk! Defeat the Sentinel first.",
                            $"{gName} bloque l'Obélisque de l'Aurore ! Vainquez d'abord la Sentinelle.",
                            $"{gName} blockiert den Aurora-Obelisken! Besiegen Sie zuerst den Wächter.",
                            $"{gName} 封印了极光方尖碑！请先击败哨兵。",
                            $"{gName} يسد مسلة الشفق! اهزم الحارس أولًا.");
                    });
                }
                else
                {
                    SetSanctuaryStatus(l => ConquestLocalization.FormatLang(
                        l,
                        "secret.guardian_blocks_altar_fmt",
                        "{0} bloqueia o altar. Derrote o Guardião primeiro.",
                        "{0} blocks the altar. Defeat the Guardian first.",
                        ResolveActiveGuardianName(l, spec)));
                }
                OnToastMessage?.Invoke(ResolveSanctuaryStatusText(lang));
                RefreshSecretSanctuaryOverlayUi();
                return false;
            }

            string unlocksClassId = spec != null
                ? (spec.UnlocksArcanaClassId ?? string.Empty)
                : (isAether ? SpecialCosmicMageClassSystem.ClassId : string.Empty);

            bool newlyUnlockedClass = false;
            bool newlyClaimedRelic = false;
            int rewardSob = isGlacial ? 3600 : 2500;
            int rewardDust = isGlacial ? 190 : 180;
            int rewardMetals = isGlacial ? 200 : 120;
            int rewardMinerals = isGlacial ? 340 : 240;
            int rewardOrganic = isGlacial ? 200 : 80;

            if (spec != null)
            {
                rewardSob = spec.RewardSovereigns;
                rewardDust = spec.RewardCrystalDust;
                rewardMetals = spec.RewardMetals;
                rewardMinerals = spec.RewardMinerals;
                rewardOrganic = spec.RewardOrganicMatter;
            }

            if (_session != null)
            {
                if (!string.IsNullOrEmpty(unlocksClassId))
                {
                    if (_session.SideQuests != null)
                        newlyUnlockedClass = _session.SideQuests.UnlockClass(unlocksClassId);

                    var arcanaDef = AetherChroniclesCatalog.GetClass(unlocksClassId)
                        ?? (string.Equals(unlocksClassId, SpecialCosmicMageClassSystem.ClassId, StringComparison.OrdinalIgnoreCase)
                            ? SpecialCosmicMageClassSystem.BuildClassDefinition()
                            : null);
                    if (arcanaDef != null)
                    {
                        JobType mappedJob = arcanaDef.MappedCoreJob;
                        var allRoster = _session.GetAllRosterUnits();
                        if (allRoster != null)
                        {
                            for (int i = 0; i < allRoster.Count; i++)
                            {
                                var hero = allRoster[i];
                                if (hero != null && hero.StudiedUnlockedJobs != null && !hero.StudiedUnlockedJobs.Contains(mappedJob))
                                    hero.StudiedUnlockedJobs.Add(mappedJob);
                            }
                        }
                    }
                }

                // Checagem de relíquia independente de IsClassUnlocked (evita exploit de skip/loot e bloqueio indevido)
                if (!_session.HasClaimedSecretPlanetRelic(planetId))
                {
                    newlyClaimedRelic = _session.MarkSecretPlanetRelicClaimed(planetId);
                    if (newlyClaimedRelic)
                    {
                        if (_session.Inventory != null)
                            _session.Inventory.Gold += rewardSob;
                        _session.CrystalDust += rewardDust;
                        if (_session.ResourceMine != null)
                        {
                            _session.ResourceMine.AddResource(PlanetResourceType.Metals, rewardMetals, _session.Inventory);
                            _session.ResourceMine.AddResource(PlanetResourceType.Minerals, rewardMinerals, _session.Inventory);
                            _session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, rewardOrganic, _session.Inventory);
                        }
                    }
                }

                _session.NotifyStateChanged();
                if (newlyClaimedRelic || newlyUnlockedClass)
                    _session.SaveActiveCampaignDirect();
            }

            bool newlyGranted = newlyUnlockedClass || newlyClaimedRelic;
            string capturedPlanetId = planetId;
            SecretPlanetSceneSpec capturedSpec = spec;
            int capSob = rewardSob;
            int capDust = rewardDust;
            int capMetals = rewardMetals;
            int capMinerals = rewardMinerals;
            int capOrganic = rewardOrganic;

            if (!string.IsNullOrEmpty(unlocksClassId))
            {
                SetSanctuaryStatus(l =>
                {
                    string clsName = ResolveAetherArchonClassName(l);
                    string relicSuffix = newlyClaimedRelic
                        ? FormatSanctuaryRelicRewardSuffix(l, capSob, capDust, capMetals, capMinerals, capOrganic)
                        : string.Empty;
                    return newlyGranted
                        ? PickSanctuary7(l,
                            $"CLASSE SECRETA DESBLOQUEADA: {clsName} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId})! Disponível na aba Profissões.{relicSuffix}",
                            $"CLASSE SECRETA DESBLOQUEADA: {clsName} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId})! Disponível no separador Profissões.{relicSuffix}",
                            $"SECRET CLASS UNLOCKED: {clsName} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId})! Available in the Professions tab.{relicSuffix}",
                            $"CLASSE SECRÈTE DÉBLOQUÉE : {clsName} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId}) ! Disponible dans l'onglet Métiers.{relicSuffix}",
                            $"GEHEIMKLASSE FREIGESCHALTET: {clsName} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId})! Im Reiter Berufe verfügbar.{relicSuffix}",
                            $"已解锁秘密职业：{clsName}（{SecretPlanetBiomeRegistry.UnlocksSpecialClassId}）！可在职业面板中选择。{relicSuffix}",
                            $"تم فتح الفئة السرية: {clsName} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId})! متاحة في تبويب المهن.{relicSuffix}")
                        : PickSanctuary7(l,
                            $"Altar Sintonizado! A classe secreta {clsName} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId}) já está desbloqueada para o seu grupo.",
                            $"Altar Sintonizado! A classe secreta {clsName} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId}) já está desbloqueada para o seu grupo.",
                            $"Altar Attuned! The secret class {clsName} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId}) is unlocked for your party.",
                            $"Autel accordé ! La classe secrète {clsName} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId}) est déjà débloquée pour votre groupe.",
                            $"Altar eingestimmt! Die Geheimklasse {clsName} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId}) ist bereits für Ihre Gruppe freigeschaltet.",
                            $"祭坛已共鸣！秘密职业 {clsName}（{SecretPlanetBiomeRegistry.UnlocksSpecialClassId}）已为你的队伍解锁。",
                            $"تمت مواءمة المذبح! الفئة السرية {clsName} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId}) مفتوحة بالفعل لفريقك.");
                });
            }
            else if (isGlacial)
            {
                SetSanctuaryStatus(l =>
                {
                    string relicSuffix = newlyClaimedRelic
                        ? FormatSanctuaryRelicRewardSuffix(l, capSob, capDust, capMetals, capMinerals, capOrganic)
                        : string.Empty;
                    return newlyClaimedRelic
                        ? PickSanctuary7(l,
                            $"Obelisco da Aurora de Tálassa Gelada sintonizado!{relicSuffix}",
                            $"Obelisco da Aurora de Tálassa Gelada sintonizado!{relicSuffix}",
                            $"Talassa Gelada Aurora Obelisk attuned!{relicSuffix}",
                            $"Obélisque de l'Aurore de Thalassa Gelée accordé !{relicSuffix}",
                            $"Aurora-Obelisk von Gefrorenes Thalassa eingestimmt!{relicSuffix}",
                            $"冰封塔拉萨的极光方尖碑已共鸣！{relicSuffix}",
                            $"تمت مواءمة مسلة الشفق في ثالاسا المتجمدة!{relicSuffix}")
                        : PickSanctuary7(l,
                            "Obelisco da Aurora sintonizado! Relíquia glacial já reivindicada.",
                            "Obelisco da Aurora sintonizado! Relíquia glacial já reclamada.",
                            "Aurora Obelisk attuned! Glacial relic already claimed.",
                            "Obélisque de l'Aurore accordé ! Relique glaciaire déjà récupérée.",
                            "Aurora-Obelisk eingestimmt! Eisrelikt bereits beansprucht.",
                            "极光方尖碑已共鸣！冰川遗物已领取。",
                            "تمت مواءمة مسلة الشفق! تم استلام الأثر الجليدي مسبقًا.");
                });
            }
            else
            {
                SetSanctuaryStatus(l =>
                {
                    string altarTitle = ResolveSecretPlanetAltarTitle(l, capturedPlanetId, capturedSpec, isGlacial: false);
                    string relicSuffix = newlyClaimedRelic
                        ? FormatSanctuaryRelicRewardSuffix(l, capSob, capDust, capMetals, capMinerals, capOrganic)
                        : string.Empty;
                    return newlyClaimedRelic
                        ? PickSanctuary7(l,
                            $"{altarTitle} sintonizado!{relicSuffix}",
                            $"{altarTitle} sintonizado!{relicSuffix}",
                            $"{altarTitle} attuned!{relicSuffix}",
                            $"{altarTitle} accordé !{relicSuffix}",
                            $"{altarTitle} eingestimmt!{relicSuffix}",
                            $"{altarTitle}已共鸣！{relicSuffix}",
                            $"تمت مواءمة {altarTitle}!{relicSuffix}")
                        : PickSanctuary7(l,
                            $"{altarTitle} sintonizado! Relíquia já reivindicada.",
                            $"{altarTitle} sintonizado! Relíquia já reclamada.",
                            $"{altarTitle} attuned! Relic already claimed.",
                            $"{altarTitle} accordé ! Relique déjà récupérée.",
                            $"{altarTitle} eingestimmt! Relikt bereits beansprucht.",
                            $"{altarTitle}已共鸣！遗物已领取。",
                            $"تمت مواءمة {altarTitle}! تم استلام الأثر مسبقًا.");
                });
            }

            string toastMsg;
            if (newlyClaimedRelic && !string.IsNullOrEmpty(unlocksClassId))
            {
                string clsName = ResolveAetherArchonClassName(lang);
                toastMsg = PickSanctuary7(lang,
                    $"Relíquia do Santuário obtida! {clsName} · +{rewardSob:N0} SOB · +{rewardDust} Pó · +{rewardMetals} Metais · +{rewardMinerals} Minerais · +{rewardOrganic} Orgânicos",
                    $"Relíquia do Santuário obtida! {clsName} · +{rewardSob:N0} SOB · +{rewardDust} Pó · +{rewardMetals} Metais · +{rewardMinerals} Minerais · +{rewardOrganic} Orgânicos",
                    $"Sanctuary Relic claimed! {clsName} · +{rewardSob:N0} SOB · +{rewardDust} Dust · +{rewardMetals} Metals · +{rewardMinerals} Minerals · +{rewardOrganic} Organic",
                    $"Relique du Sanctuaire obtenue ! {clsName} · +{rewardSob:N0} SOB · +{rewardDust} Poussière · +{rewardMetals} Métaux · +{rewardMinerals} Minéraux · +{rewardOrganic} Organique",
                    $"Heiligtum-Relikt erhalten! {clsName} · +{rewardSob:N0} SOB · +{rewardDust} Staub · +{rewardMetals} Metalle · +{rewardMinerals} Mineralien · +{rewardOrganic} Organisch",
                    $"圣殿遗物已领取！{clsName} · +{rewardSob:N0} SOB · +{rewardDust} 粉尘 · +{rewardMetals} 金属 · +{rewardMinerals} 矿物 · +{rewardOrganic} 有机质",
                    $"تم استلام أثر الملاذ! {clsName} · +{rewardSob:N0} SOB · +{rewardDust} غبار · +{rewardMetals} معادن · +{rewardMinerals} خامات · +{rewardOrganic} مواد عضوية");
            }
            else if (newlyClaimedRelic && isGlacial)
            {
                toastMsg = PickSanctuary7(lang,
                    $"Relíquia Glacial de Tálassa obtida! +{rewardSob:N0} SOB · +{rewardDust} Pó · +{rewardMetals} Metais · +{rewardMinerals} Minerais · +{rewardOrganic} Orgânicos",
                    $"Relíquia Glacial de Tálassa obtida! +{rewardSob:N0} SOB · +{rewardDust} Pó · +{rewardMetals} Metais · +{rewardMinerals} Minerais · +{rewardOrganic} Orgânicos",
                    $"Talassa Glacial Relic claimed! +{rewardSob:N0} SOB · +{rewardDust} Dust · +{rewardMetals} Metals · +{rewardMinerals} Minerals · +{rewardOrganic} Organic",
                    $"Relique Glaciaire de Talassa obtenue ! +{rewardSob:N0} SOB · +{rewardDust} Poussière · +{rewardMetals} Métaux · +{rewardMinerals} Minéraux · +{rewardOrganic} Organique",
                    $"Eisrelikt von Talassa erhalten! +{rewardSob:N0} SOB · +{rewardDust} Staub · +{rewardMetals} Metalle · +{rewardMinerals} Mineralien · +{rewardOrganic} Organisch",
                    $"塔拉萨冰川遗物已领取！+{rewardSob:N0} SOB · +{rewardDust} 粉尘 · +{rewardMetals} 金属 · +{rewardMinerals} 矿物 · +{rewardOrganic} 有机质",
                    $"تم استلام أثر تالاسا الجليدي! +{rewardSob:N0} SOB · +{rewardDust} غبار · +{rewardMetals} معادن · +{rewardMinerals} خامات · +{rewardOrganic} مواد عضوية");
            }
            else
            {
                toastMsg = ResolveSanctuaryStatusText(lang);
            }

            GameAudioManager.Instance?.PlaySfx(GameSfxKind.LevelUp, 1.0f);
            OnToastMessage?.Invoke(toastMsg);
            RefreshSecretSanctuaryOverlayUi();
            return true;
        }

        private int ComputeSanctuaryHeroDamage(float multiplier)
        {
            var leader = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            int atk = leader != null ? Mathf.Max(leader.EffectiveAtk, leader.EffectiveMag) : 40;
            int lv = leader != null ? Mathf.Max(1, leader.Level) : 10;
            float baseDmg = Mathf.Max(32f, atk * 1.45f + lv * 4.5f);
            return Mathf.Max(20, Mathf.RoundToInt(baseDmg * multiplier));
        }

        private void ApplyDamageToSanctuaryGuardian(int damage, bool isResonanceBurst, bool interruptedTelegraph = false)
        {
            string planetId = ResolveActiveSanctuaryPlanetId();
            SecretPlanetSceneCatalog.TryGetByPlanetId(planetId, out var spec);
            bool isGlacial = IsActiveSanctuaryGlacial();
            bool isAether = IsActiveSanctuaryAether();

            SecretSanctuaryGuardianHp = Mathf.Max(0, SecretSanctuaryGuardianHp - Mathf.Max(1, damage));
            _sanctuaryGuardianHitFlashTimer = 0.24f;
            GameAudioManager.Instance?.PlaySfx(isResonanceBurst ? GameSfxKind.SkillchainBurst : GameSfxKind.SwordSlash, 0.9f);

            if (SecretSanctuaryGuardianHp <= 0)
            {
                SecretSanctuaryGuardianDefeated = true;
                bool firstDefeat = _session == null || _session.MarkSecretPlanetGuardianDefeated(planetId);
                if (firstDefeat)
                {
                    GrantSanctuaryGuardianRewards();
                    _session?.SaveActiveCampaignDirect();
                }
                if (_secretSanctuaryGuardianGo != null)
                    _secretSanctuaryGuardianGo.transform.localScale = _sanctuaryGuardianBaseScale * 0.72f;

                string capturedPlanetId = planetId;
                SecretPlanetSceneSpec capturedSpec = spec;
                if (isGlacial)
                {
                    SetSanctuaryStatus(l =>
                    {
                        string gName = ResolveActiveGuardianName(l, capturedSpec);
                        string altarTitle = ResolveSecretPlanetAltarTitle(l, capturedPlanetId, capturedSpec, isGlacial: true);
                        return ConquestLocalization.FormatLang(
                            l,
                            "secret.status_guardian_defeated_fmt",
                            "{0} derrotado! Aproxime-se de {1} e pressione [F].",
                            "{0} defeated! Approach {1} and press [F].",
                            gName,
                            altarTitle);
                    });
                }
                else if (!isAether && spec != null)
                {
                    SetSanctuaryStatus(l =>
                    {
                        string gName = ResolveActiveGuardianName(l, capturedSpec);
                        string altarTitle = ResolveSecretPlanetAltarTitle(l, capturedPlanetId, capturedSpec, isGlacial: false);
                        return ConquestLocalization.FormatLang(
                            l,
                            "secret.status_guardian_defeated_fmt",
                            "{0} derrotado! Aproxime-se de {1} e pressione [F].",
                            "{0} defeated! Approach {1} and press [F].",
                            gName,
                            altarTitle);
                    });
                }
                else
                {
                    SetSanctuaryStatus(l =>
                    {
                        string clsName = ResolveAetherArchonClassName(l);
                        return PickSanctuary7(l,
                            $"Guardião do Éter derrotado! Pressione [F] para sintonizar o Altar e desbloquear {clsName}!",
                            $"Guardião do Éter derrotado! Prima [F] para sintonizar o Altar e desbloquear {clsName}!",
                            $"Aether Guardian defeated! Press [F] to attune the Altar and unlock {clsName}!",
                            $"Gardien de l'Éther vaincu ! Appuyez sur [F] pour accorder l'Autel et débloquer {clsName} !",
                            $"Ätherwächter besiegt! Drücken Sie [F], um den Altar einzustimmen und {clsName} freizuschalten!",
                            $"以太守卫已被击败！按 [F] 共鸣祭坛以解锁{clsName}！",
                            $"تمت هزيمة حارس الأثير! اضغط [F] لمواءمة المذبح وفتح {clsName}!");
                    });
                }
                OnToastMessage?.Invoke(ResolveSanctuaryStatusText(GameSettingsManager.CurrentLanguage));
            }
            else if (interruptedTelegraph)
            {
                string capturedPlanetId = planetId;
                int capturedDmg = damage;
                SetSanctuaryStatus(l => ConquestLocalization.FormatLang(
                    l,
                    "secret.status_interrupted_fmt",
                    "Interrompeu {0}! Contra-ataque de {1} de dano!",
                    "Interrupted {0}! Counter-hit for {1} damage!",
                    ResolveSanctuarySkillName(l, capturedPlanetId, isGlacial),
                    capturedDmg));
            }
            else
            {
                SecretPlanetSceneSpec capturedSpec = spec;
                int capturedDmg = damage;
                SetSanctuaryStatus(l =>
                {
                    string gName = ResolveActiveGuardianName(l, capturedSpec);
                    return isResonanceBurst
                        ? ConquestLocalization.FormatLang(
                            l,
                            "secret.status_burst_hit_fmt",
                            "Pulso de Ressonância atingiu {0} por {1} de dano.",
                            "Resonance Burst hit {0} for {1} damage.",
                            gName,
                            capturedDmg)
                        : ConquestLocalization.FormatLang(
                            l,
                            "secret.status_strike_hit_fmt",
                            "Golpe atingiu {0} por {1} de dano.",
                            "Strike hit {0} for {1} damage.",
                            gName,
                            capturedDmg);
                });
            }

            RefreshSecretSanctuaryOverlayUi();
        }

        private void GrantSanctuaryGuardianRewards()
        {
            if (_sanctuaryRewardsGranted || _session == null) return;
            _sanctuaryRewardsGranted = true;

            string planetId = ResolveActiveSanctuaryPlanetId();
            SecretPlanetSceneCatalog.TryGetByPlanetId(planetId, out var spec);
            var snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(_sanctuaryEnemyLevel, MonsterCombatRank.UniqueBoss);

            // Fórmula unificada com SecretPlanetSceneRuntimeController (#1781/#1787)
            int goldReward = spec != null ? Mathf.Max(spec.RewardSovereigns / 2, snap.SovereignsReward) : snap.SovereignsReward;
            int dustReward = spec != null ? Mathf.Max(spec.RewardCrystalDust / 2, snap.CrystalDustReward) : snap.CrystalDustReward;
            int xpReward = spec != null ? Mathf.Max(spec.RewardXp, snap.XpReward) : snap.XpReward;
            int jpReward = spec != null ? Mathf.Max(spec.RewardJobPoints, snap.JobPointsReward) : snap.JobPointsReward;

            if (_session.Inventory != null)
                _session.Inventory.Gold += goldReward;
            _session.CrystalDust += dustReward;

            if (_session.PlayerSquad != null)
            {
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    var u = _session.PlayerSquad[i];
                    if (u != null && u.IsAlive)
                        ExperienceSystem.AwardExperience(u, xpReward, jpReward, null);
                }
            }

            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            string guardianName = ResolveActiveGuardianName(lang, spec);
            string guardianSpeciesId = IsActiveSanctuaryAether()
                ? "secret_sanctum_guardian"
                : (IsActiveSanctuaryGlacial() ? "secret_talassa_guardian" : $"secret_guardian_{planetId}");
            GrantAndAnnounceSpaceLoot(
                SpaceLootSourceKind.SanctuaryGuardian,
                guardianSpeciesId,
                planetId,
                _sanctuaryEnemyLevel,
                isElite: true,
                isBoss: true,
                sourceDisplayName: guardianName);

            _session.NotifyStateChanged();
        }

        private void HandleSanctuaryHeroDefeatReset()
        {
            SecretSanctuaryGuardianHp = SecretSanctuaryGuardianMaxHp;
            SecretSanctuaryHeroResonance = SecretSanctuaryHeroMaxResonance;
            _sanctuaryStrikeCd = 0f;
            _sanctuaryBurstCd = 0f;
            _sanctuaryGuardCd = 0f;
            _sanctuaryGuardBuffTimer = 0f;
            _sanctuaryGuardianTelegraphTimer = 0f;
            _sanctuaryGuardianHitFlashTimer = 0f;
            _sanctuaryGuardianAttackTimer = SanctuaryGuardianAttackIntervalSec;
            _sanctuaryRecoveryInvulnTimer = SanctuaryDefeatRecoveryInvulnSec;

            if (_secretSanctuaryGuardianGo != null)
            {
                _secretSanctuaryGuardianGo.transform.localPosition = new Vector3(0f, _sanctuaryGuardianBaseY, 3.8f);
                _secretSanctuaryGuardianGo.transform.localScale = _sanctuaryGuardianBaseScale;
            }

            SetSanctuaryStatus(l => PickSanctuary7(l,
                $"Ressonância esgotada! O Guardião recuperou-se; invulnerabilidade de recuperação ativa por {SanctuaryDefeatRecoveryInvulnSec:0}s.",
                $"Ressonância esgotada! O Guardião recuperou-se; invulnerabilidade de recuperação ativa por {SanctuaryDefeatRecoveryInvulnSec:0}s.",
                $"Resonance depleted! Guardian recovered; recovery invulnerability active for {SanctuaryDefeatRecoveryInvulnSec:0}s.",
                $"Résonance épuisée ! Le Gardien s'est régénéré ; invulnérabilité de récupération active pendant {SanctuaryDefeatRecoveryInvulnSec:0}s.",
                $"Resonanz erschöpft! Der Wächter hat sich erholt; Erholungs-Unverwundbarkeit aktiv für {SanctuaryDefeatRecoveryInvulnSec:0}s.",
                $"共鸣耗尽！守卫已恢复；恢复无敌保护激活 {SanctuaryDefeatRecoveryInvulnSec:0} 秒。",
                $"نفد الرنين! استعاد الحارس طاقته؛ حصانة الاستعادة نشطة لمدة {SanctuaryDefeatRecoveryInvulnSec:0} ثوانٍ."));
            OnToastMessage?.Invoke(ResolveSanctuaryStatusText(GameSettingsManager.CurrentLanguage));
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.TimeLoopRewind, 0.85f);
        }

        private void TickSecretPlanetSanctuary(float dt)
        {
            if (IsSanctuaryPausedByModal())
                return;

            _sanctuaryClock += dt;
            if (_sanctuaryStrikeCd > 0f) _sanctuaryStrikeCd = Mathf.Max(0f, _sanctuaryStrikeCd - dt);
            if (_sanctuaryBurstCd > 0f) _sanctuaryBurstCd = Mathf.Max(0f, _sanctuaryBurstCd - dt);
            if (_sanctuaryGuardCd > 0f) _sanctuaryGuardCd = Mathf.Max(0f, _sanctuaryGuardCd - dt);
            if (_sanctuaryGuardBuffTimer > 0f) _sanctuaryGuardBuffTimer = Mathf.Max(0f, _sanctuaryGuardBuffTimer - dt);
            if (_sanctuaryGuardianHitFlashTimer > 0f) _sanctuaryGuardianHitFlashTimer = Mathf.Max(0f, _sanctuaryGuardianHitFlashTimer - dt);
            if (_sanctuaryRecoveryInvulnTimer > 0f) _sanctuaryRecoveryInvulnTimer = Mathf.Max(0f, _sanctuaryRecoveryInvulnTimer - dt);

            // Animação dos elementos 3D do Santuário (selo rúnico, auroras e Guardião)
            if (_secretSanctuarySealTransform != null)
                _secretSanctuarySealTransform.Rotate(Vector3.forward, 12f * dt, Space.Self);

            for (int i = 0; i < _secretSanctuaryAuroras.Count; i++)
            {
                if (_secretSanctuaryAuroras[i] != null)
                    _secretSanctuaryAuroras[i].Rotate(Vector3.up, (i == 0 ? 9f : -6.5f) * dt, Space.Self);
            }

            if (_secretSanctuaryGuardianGo != null)
            {
                if (!SecretSanctuaryGuardianDefeated)
                {
                    float orbitAng = _sanctuaryClock * 0.65f;
                    float lunge = _sanctuaryGuardianTelegraphTimer > 0f ? Mathf.Sin(_sanctuaryClock * 18f) * 0.35f : 0f;
                    _secretSanctuaryGuardianGo.transform.localPosition = new Vector3(
                        Mathf.Sin(orbitAng) * 3.6f,
                        _sanctuaryGuardianBaseY + Mathf.Sin(_sanctuaryClock * 2.4f) * 0.24f,
                        Mathf.Cos(orbitAng) * 3.6f + lunge);
                    _secretSanctuaryGuardianGo.transform.LookAt(SecretSanctuaryOriginOffset + new Vector3(0f, 2.2f, -6f));

                    float hitScale = _sanctuaryGuardianHitFlashTimer > 0f ? 1.09f : 1.0f;
                    _secretSanctuaryGuardianGo.transform.localScale = _sanctuaryGuardianBaseScale * hitScale;

                    // Ciclo de telegráfico e ataque do Guardião (respeita invulnerabilidade global + janela de 3s pós-derrota)
                    if (InvulnerabilityGuard.IsInvulnerable || _sanctuaryRecoveryInvulnTimer > 0f)
                    {
                        if (_sanctuaryGuardianTelegraphTimer > 0f)
                        {
                            _sanctuaryGuardianTelegraphTimer = 0f;
                            _sanctuaryGuardianAttackTimer = SanctuaryGuardianAttackIntervalSec;
                            if (_sanctuaryStatusIsTelegraph)
                                ClearSanctuaryStatus();
                        }
                    }
                    else if (_sanctuaryGuardianTelegraphTimer > 0f)
                    {
                        _sanctuaryGuardianTelegraphTimer -= dt;
                        if (_sanctuaryGuardianTelegraphTimer <= 0f)
                        {
                            bool guardActive = _sanctuaryGuardBuffTimer > 0f;
                            float mult = guardActive ? 0.25f : 1.0f;
                            int dmg = Mathf.Max(6, Mathf.RoundToInt(_sanctuaryGuardianAtk * 0.72f * mult));
                            SecretSanctuaryHeroResonance = Mathf.Max(0, SecretSanctuaryHeroResonance - dmg);
                            if (SecretSanctuaryHeroResonance <= 0)
                            {
                                HandleSanctuaryHeroDefeatReset();
                                RefreshSecretSanctuaryOverlayUi();
                                return;
                            }
                            int capturedDmg = dmg;
                            bool capturedGuard = guardActive;
                            string capturedPlanetId = ResolveActiveSanctuaryPlanetId();
                            bool capturedGlacial = IsActiveSanctuaryGlacial();
                            SetSanctuaryStatus(l => capturedGuard
                                ? PickSanctuary7(l,
                                    $"Égide absorveu o Pulso do Guardião! (-{capturedDmg} Ressonância)",
                                    $"Égide absorveu o Pulso do Guardião! (-{capturedDmg} Ressonância)",
                                    $"Aegis absorbed the Guardian's Pulse! (-{capturedDmg} Resonance)",
                                    $"L'Égide a absorbé l'Impulsion du Gardien ! (-{capturedDmg} Résonance)",
                                    $"Ägis hat den Wächterimpuls absorbiert! (-{capturedDmg} Resonanz)",
                                    $"圣盾吸收了守卫脉冲！（-{capturedDmg} 共鸣）",
                                    $"امتص الدرع نبضة الحارس! (-{capturedDmg} رنين)")
                                : ConquestLocalization.FormatLang(
                                    l,
                                    "secret.status_hit_fmt",
                                    "Atingido por {0}! -{1} de Ressonância.",
                                    "Hit by {0}! -{1} Resonance.",
                                    ResolveSanctuarySkillName(l, capturedPlanetId, capturedGlacial),
                                    capturedDmg));
                            _sanctuaryGuardianAttackTimer = SanctuaryGuardianAttackIntervalSec;
                        }
                    }
                    else
                    {
                        _sanctuaryGuardianAttackTimer -= dt;
                        if (_sanctuaryGuardianAttackTimer <= 0f)
                        {
                            _sanctuaryGuardianTelegraphTimer = SanctuaryGuardianTelegraphDurationSec;
                            SetSanctuaryStatus(ResolveActiveSanctuaryTelegraphMessage, isTelegraph: true);
                        }
                    }
                }
                else
                {
                    _secretSanctuaryGuardianGo.transform.Rotate(Vector3.up, 18f * dt, Space.Self);
                }
            }

            // Câmera orbital cinematográfica no Santuário
            if (_flightCamera != null)
            {
                float camAng = _sanctuaryClock * 0.14f;
                Vector3 camPos = SecretSanctuaryOriginOffset + new Vector3(
                    Mathf.Sin(camAng) * 15.8f,
                    8.2f + Mathf.Sin(_sanctuaryClock * 0.45f) * 0.45f,
                    -Mathf.Cos(camAng) * 15.8f);
                _flightCamera.transform.position = camPos;
                _flightCamera.transform.LookAt(SecretSanctuaryOriginOffset + new Vector3(0f, 2.8f, 0.4f), Vector3.up);
            }

            // Atalhos de teclado no Santuário
            var kb = Keyboard.current;
            if (kb != null && !UIInputBlocker.AreGameplayKeysBlocked && !GameInputBindings.IsTextInputFocused())
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    ExitSecretPlanetSanctuary();
                    return;
                }
                if (kb.spaceKey.wasPressedThisFrame) PerformSanctuaryStrike();
                if (kb.eKey.wasPressedThisFrame) PerformSanctuaryResonanceBurst();
                if (kb.qKey.wasPressedThisFrame) PerformSanctuaryAegisGuard();
                if (kb.fKey.wasPressedThisFrame) TryAttuneSanctumAltar();
            }

            RefreshSecretSanctuaryOverlayUi();
        }

        private void EnsureSecretSanctuaryOverlayUi()
        {
            if (_sanctuaryOverlayRoot != null) return;

            UguiEventSystemBootstrap.Ensure();

            var docGo = new GameObject("SecretPlanetSanctuaryOverlay");
            docGo.transform.SetParent(transform, false);
            docGo.SetActive(false);
            _sanctuaryOverlayDoc = docGo.AddComponent<UIDocument>();

            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _sanctuaryPanelSettings = sharedPs != null
                ? Instantiate(sharedPs)
                : ScriptableObject.CreateInstance<PanelSettings>();
            if (_sanctuaryPanelSettings.themeStyleSheet == null)
            {
                var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defaultTheme != null)
                    _sanctuaryPanelSettings.themeStyleSheet = defaultTheme;
            }
            _sanctuaryPanelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _sanctuaryPanelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _sanctuaryPanelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _sanctuaryPanelSettings.match = 0.5f;
            _sanctuaryPanelSettings.sortingOrder = 148;
            _sanctuaryOverlayDoc.panelSettings = _sanctuaryPanelSettings;
            docGo.SetActive(true);

            var root = _sanctuaryOverlayDoc.rootVisualElement;
            if (root == null)
            {
                SafeDestroy(docGo);
                _sanctuaryOverlayDoc = null;
                SafeDestroy(_sanctuaryPanelSettings);
                _sanctuaryPanelSettings = null;
                return;
            }
            root.pickingMode = PickingMode.Ignore;
            _sanctuaryDocRoot = root;
            UIInputBlocker.RegisterPanelRoot(_sanctuaryDocRoot);

            _sanctuaryOverlayRoot = new VisualElement { name = "SecretSanctuaryHudRoot", pickingMode = PickingMode.Ignore };
            _sanctuaryOverlayRoot.style.position = Position.Absolute;
            _sanctuaryOverlayRoot.style.left = 0;
            _sanctuaryOverlayRoot.style.right = 0;
            _sanctuaryOverlayRoot.style.top = 0;
            _sanctuaryOverlayRoot.style.bottom = 0;
            _sanctuaryOverlayRoot.style.justifyContent = Justify.FlexEnd;
            _sanctuaryOverlayRoot.style.alignItems = Align.Center;
            _sanctuaryOverlayRoot.style.paddingBottom = 34;
            root.Add(_sanctuaryOverlayRoot);

            var card = new VisualElement { name = "SecretSanctuaryEncounterCard" };
            card.style.width = 760;
            card.style.paddingLeft = 24;
            card.style.paddingRight = 24;
            card.style.paddingTop = 18;
            card.style.paddingBottom = 18;
            card.style.backgroundColor = new Color(0.04f, 0.03f, 0.11f, 0.94f);
            card.style.borderTopWidth = 2;
            card.style.borderBottomWidth = 2;
            card.style.borderLeftWidth = 2;
            card.style.borderRightWidth = 2;
            card.style.borderTopColor = CosmicTheme.Magenta;
            card.style.borderBottomColor = CosmicTheme.Magenta;
            card.style.borderLeftColor = CosmicTheme.Gold;
            card.style.borderRightColor = CosmicTheme.Gold;
            card.style.borderTopLeftRadius = 12;
            card.style.borderTopRightRadius = 12;
            card.style.borderBottomLeftRadius = 12;
            card.style.borderBottomRightRadius = 12;
            CosmicSkin.Attach(card, CosmicSurface.Panel, CosmicTheme.Magenta);
            _sanctuaryCard = card;
            _sanctuaryOverlayRoot.Add(card);

            _sanctuaryPhaseBadge = new Label();
            _sanctuaryPhaseBadge.style.fontSize = 12;
            _sanctuaryPhaseBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _sanctuaryPhaseBadge.style.color = CosmicTheme.Gold;
            _sanctuaryPhaseBadge.style.unityTextAlign = TextAnchor.MiddleCenter;
            _sanctuaryPhaseBadge.style.marginBottom = 4;
            card.Add(_sanctuaryPhaseBadge);

            _sanctuaryTitleLabel = new Label();
            _sanctuaryTitleLabel.style.fontSize = 22;
            _sanctuaryTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _sanctuaryTitleLabel.style.color = Color.white;
            _sanctuaryTitleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _sanctuaryTitleLabel.style.marginBottom = 10;
            card.Add(_sanctuaryTitleLabel);

            // Barras de HP do Guardião & Ressonância do Herói
            var barsRow = new VisualElement();
            barsRow.style.flexDirection = FlexDirection.Row;
            barsRow.style.justifyContent = Justify.SpaceBetween;
            barsRow.style.marginBottom = 10;
            card.Add(barsRow);

            var gCol = new VisualElement();
            gCol.style.width = Length.Percent(48);
            barsRow.Add(gCol);
            _sanctuaryGuardianHpLabel = new Label();
            _sanctuaryGuardianHpLabel.style.fontSize = 12;
            _sanctuaryGuardianHpLabel.style.color = CosmicTheme.Magenta;
            _sanctuaryGuardianHpLabel.style.marginBottom = 3;
            gCol.Add(_sanctuaryGuardianHpLabel);
            _sanctuaryGuardianHpFill = CreateSanctuaryBar(gCol, CosmicTheme.Magenta);

            var hCol = new VisualElement();
            hCol.style.width = Length.Percent(48);
            barsRow.Add(hCol);
            _sanctuaryHeroResonanceLabel = new Label();
            _sanctuaryHeroResonanceLabel.style.fontSize = 12;
            _sanctuaryHeroResonanceLabel.style.color = CosmicTheme.Cyan;
            _sanctuaryHeroResonanceLabel.style.marginBottom = 3;
            hCol.Add(_sanctuaryHeroResonanceLabel);
            _sanctuaryHeroResonanceFill = CreateSanctuaryBar(hCol, CosmicTheme.Cyan);

            _sanctuaryLogLabel = new Label();
            _sanctuaryLogLabel.style.fontSize = 14;
            _sanctuaryLogLabel.style.whiteSpace = WhiteSpace.Normal;
            _sanctuaryLogLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _sanctuaryLogLabel.style.color = new Color(0.88f, 0.92f, 0.99f);
            _sanctuaryLogLabel.style.marginBottom = 12;
            card.Add(_sanctuaryLogLabel);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.Center;
            btnRow.style.flexWrap = Wrap.Wrap;
            card.Add(btnRow);

            _sanctuaryStrikeBtn = CreateSanctuaryButton(() => PerformSanctuaryStrike(), new Color(0.24f, 0.14f, 0.44f, 0.96f));
            _sanctuaryBurstBtn = CreateSanctuaryButton(() => PerformSanctuaryResonanceBurst(), new Color(0.46f, 0.14f, 0.56f, 0.96f));
            _sanctuaryGuardBtn = CreateSanctuaryButton(() => PerformSanctuaryAegisGuard(), new Color(0.10f, 0.34f, 0.48f, 0.96f));
            _sanctuaryAttuneBtn = CreateSanctuaryButton(() => TryAttuneSanctumAltar(), new Color(0.68f, 0.48f, 0.10f, 0.96f));
            _sanctuaryConquestBtn = CreateSanctuaryButton(() => OpenSecretPlanetConquestBriefing(ResolveActiveSanctuaryPlanetId()), new Color(0.14f, 0.38f, 0.56f, 0.96f));
            _sanctuaryReturnBtn = CreateSanctuaryButton(ExitSecretPlanetSanctuary, new Color(0.14f, 0.22f, 0.38f, 0.96f));

            btnRow.Add(_sanctuaryStrikeBtn);
            btnRow.Add(_sanctuaryBurstBtn);
            btnRow.Add(_sanctuaryGuardBtn);
            btnRow.Add(_sanctuaryAttuneBtn);
            btnRow.Add(_sanctuaryConquestBtn);
            btnRow.Add(_sanctuaryReturnBtn);

            _sanctuaryOverlayRoot.style.display = DisplayStyle.None;
            UIInputBlocker.AllowFreeCursorModifierClicksInHierarchy(root, disableFocusable: true);
        }

        private void RefreshSecretSanctuaryOverlayUi()
        {
            if (_sanctuaryOverlayRoot == null) return;

            string planetId = ResolveActiveSanctuaryPlanetId();
            SecretPlanetSceneCatalog.TryGetByPlanetId(planetId, out var spec);
            bool isGlacial = IsActiveSanctuaryGlacial();
            bool isAether = IsActiveSanctuaryAether();
            bool supportsConquest = SupportsSecretPlanetConquest(planetId, spec);
            bool relicClaimed = _session != null && _session.HasClaimedSecretPlanetRelic(planetId);
            bool isConquered = _session?.PlanetConquest?.IsPlanetConquered(planetId) ?? false;

            string unlocksClassId = spec != null
                ? (spec.UnlocksArcanaClassId ?? string.Empty)
                : (isAether ? SpecialCosmicMageClassSystem.ClassId : string.Empty);
            bool classUnlocked = !string.IsNullOrEmpty(unlocksClassId)
                && _session?.SideQuests != null
                && _session.SideQuests.IsClassUnlocked(unlocksClassId);

            if (_sanctuaryCard != null)
            {
                Color primaryBorder = isGlacial ? new Color(0.28f, 0.88f, 1.00f, 1f) : CosmicTheme.Magenta;
                Color sideBorder = isGlacial ? new Color(0.76f, 0.96f, 1.00f, 1f) : CosmicTheme.Gold;
                _sanctuaryCard.style.borderTopColor = primaryBorder;
                _sanctuaryCard.style.borderBottomColor = primaryBorder;
                _sanctuaryCard.style.borderLeftColor = sideBorder;
                _sanctuaryCard.style.borderRightColor = sideBorder;
                _sanctuaryCard.style.backgroundColor = isGlacial
                    ? new Color(0.03f, 0.08f, 0.14f, 0.94f)
                    : new Color(0.04f, 0.03f, 0.11f, 0.94f);
            }
            if (_sanctuaryGuardianHpLabel != null)
                _sanctuaryGuardianHpLabel.style.color = isGlacial ? new Color(0.56f, 0.94f, 1.00f, 1f) : CosmicTheme.Magenta;
            if (_sanctuaryGuardianHpFill != null)
                _sanctuaryGuardianHpFill.style.backgroundColor = isGlacial ? new Color(0.24f, 0.92f, 1.00f, 1f) : CosmicTheme.Magenta;

            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            if (isGlacial)
            {
                _sanctuaryPhaseBadge.text = SecretSanctuaryGuardianDefeated
                    ? PickSanctuary7(lang,
                        "FASE 2 · OBELISCO DA AURORA DESPERTO (GLACIAL)",
                        "FASE 2 · OBELISCO DA AURORA DESPERTO (GLACIAL)",
                        "PHASE 2 · AURORA OBELISK AWAKENED (GLACIAL)",
                        "PHASE 2 · OBÉLISQUE DE L'AURORE ÉVEILLÉ (GLACIAL)",
                        "PHASE 2 · AURORA-OBELISK ERWECKT (EIS)",
                        "阶段 2 · 极光方尖碑已觉醒（冰川）",
                        "المرحلة 2 · استيقاظ مسلة الشفق (جليدي)")
                    : PickSanctuary7(lang,
                        $"FASE 1 · SENTINELA GLACIAL (Nv. {_sanctuaryEnemyLevel})",
                        $"FASE 1 · SENTINELA GLACIAL (Nv. {_sanctuaryEnemyLevel})",
                        $"PHASE 1 · GLACIAL SENTINEL (Lv. {_sanctuaryEnemyLevel})",
                        $"PHASE 1 · SENTINELLE GLACIAIRE (Niv. {_sanctuaryEnemyLevel})",
                        $"PHASE 1 · EISWÄCHTER (St. {_sanctuaryEnemyLevel})",
                        $"阶段 1 · 冰川哨兵（等级 {_sanctuaryEnemyLevel}）",
                        $"المرحلة 1 · الحارس الجليدي (مستوى {_sanctuaryEnemyLevel})");
                _sanctuaryTitleLabel.text = PickSanctuary7(lang,
                    "TÁLASSA GELADA — MUNDO GLACIAL SECRETO",
                    "TÁLASSA GELADA — MUNDO GLACIAL SECRETO",
                    "TALASSA GELADA — SECRET GLACIAL WORLD",
                    "THALASSA GELÉE — MONDE GLACIAIRE SECRET",
                    "GEFRORENES THALASSA — GEHEIME EISWELT",
                    "冰封塔拉萨 — 秘密冰川世界",
                    "ثالاسا المتجمدة — العالم الجليدي السري");
            }
            else if (!isAether && spec != null)
            {
                string genericUpper = ConquestLocalization.Get(lang, "secret.planet_generic_upper", "PLANETA SECRETO", "SECRET PLANET");
                string planetName = ResolveSecretPlanetDisplayName(lang, planetId, spec).ToUpperInvariant();
                _sanctuaryPhaseBadge.text = SecretSanctuaryGuardianDefeated
                    ? PickSanctuary7(lang,
                        "FASE 2 · ALTAR SECRETO DESPERTO",
                        "FASE 2 · ALTAR SECRETO DESPERTO",
                        "PHASE 2 · SECRET ALTAR AWAKENED",
                        "PHASE 2 · AUTEL SECRET ÉVEILLÉ",
                        "PHASE 2 · GEHEIMALTAR ERWECKT",
                        "阶段 2 · 秘密祭坛已觉醒",
                        "المرحلة 2 · استيقاظ المذبح السري")
                    : PickSanctuary7(lang,
                        $"FASE 1 · PROVAÇÃO DO GUARDIÃO (Nv. {_sanctuaryEnemyLevel})",
                        $"FASE 1 · PROVAÇÃO DO GUARDIÃO (Nv. {_sanctuaryEnemyLevel})",
                        $"PHASE 1 · GUARDIAN TRIAL (Lv. {_sanctuaryEnemyLevel})",
                        $"PHASE 1 · ÉPREUVE DU GARDIEN (Niv. {_sanctuaryEnemyLevel})",
                        $"PHASE 1 · WÄCHTERPRÜFUNG (St. {_sanctuaryEnemyLevel})",
                        $"阶段 1 · 守卫试炼（等级 {_sanctuaryEnemyLevel}）",
                        $"المرحلة 1 · اختبار الحارس (مستوى {_sanctuaryEnemyLevel})");
                _sanctuaryTitleLabel.text = $"{planetName} — {genericUpper}";
            }
            else
            {
                string genericUpper = ConquestLocalization.Get(lang, "secret.planet_generic_upper", "PLANETA SECRETO", "SECRET PLANET");
                string aetherName = ResolveSecretPlanetDisplayName(lang, planetId, spec).ToUpperInvariant();
                _sanctuaryPhaseBadge.text = SecretSanctuaryGuardianDefeated
                    ? PickSanctuary7(lang,
                        "FASE 2 · ALTAR DO ARCONTE DO ÉTER DESPERTO",
                        "FASE 2 · ALTAR DO ARCONTE DO ÉTER DESPERTO",
                        "PHASE 2 · AETHER ARCHON ALTAR AWAKENED",
                        "PHASE 2 · AUTEL DE L'ARCHONTE DE L'ÉTHER ÉVEILLÉ",
                        "PHASE 2 · ALTAR DES ÄTHER-ARCHONS ERWECKT",
                        "阶段 2 · 以太执政官祭坛已觉醒",
                        "المرحلة 2 · استيقاظ مذبح أركون الأثير")
                    : PickSanctuary7(lang,
                        $"FASE 1 · PROVAÇÃO DO GUARDIÃO DO ÉTER (Nv. {_sanctuaryEnemyLevel})",
                        $"FASE 1 · PROVAÇÃO DO GUARDIÃO DO ÉTER (Nv. {_sanctuaryEnemyLevel})",
                        $"PHASE 1 · AETHER GUARDIAN TRIAL (Lv. {_sanctuaryEnemyLevel})",
                        $"PHASE 1 · ÉPREUVE DU GARDIEN DE L'ÉTHER (Niv. {_sanctuaryEnemyLevel})",
                        $"PHASE 1 · ÄTHERWÄCHTER-PRÜFUNG (St. {_sanctuaryEnemyLevel})",
                        $"阶段 1 · 以太守卫试炼（等级 {_sanctuaryEnemyLevel}）",
                        $"المرحلة 1 · اختبار حارس الأثير (مستوى {_sanctuaryEnemyLevel})");
                _sanctuaryTitleLabel.text = $"{aetherName} — {genericUpper}";
            }

            float gPct = SecretSanctuaryGuardianMaxHp > 0 ? Mathf.Clamp01(SecretSanctuaryGuardianHp / (float)SecretSanctuaryGuardianMaxHp) * 100f : 0f;
            float hPct = SecretSanctuaryHeroMaxResonance > 0 ? Mathf.Clamp01(SecretSanctuaryHeroResonance / (float)SecretSanctuaryHeroMaxResonance) * 100f : 0f;

            string gLabel = ResolveActiveGuardianName(lang, spec).ToUpperInvariant();
            _sanctuaryGuardianHpLabel.text = $"{gLabel}: {SecretSanctuaryGuardianHp}/{SecretSanctuaryGuardianMaxHp}";
            _sanctuaryGuardianHpFill.style.width = Length.Percent(gPct);

            _sanctuaryHeroResonanceLabel.text = ConquestLocalization.FormatLang(
                lang,
                "secret.resonance_fmt",
                "Ressonância {0}/{1}",
                "Resonance {0}/{1}",
                SecretSanctuaryHeroResonance,
                SecretSanctuaryHeroMaxResonance).ToUpperInvariant();
            _sanctuaryHeroResonanceFill.style.width = Length.Percent(hPct);

            _sanctuaryLogLabel.text = ResolveSanctuaryStatusText(lang);

            _sanctuaryStrikeBtn.text = _sanctuaryStrikeCd > 0.05f
                ? $"{ConquestLocalization.Get(lang, "secret.btn_strike_name", "Golpe", "Strike").ToUpperInvariant()} ({_sanctuaryStrikeCd:0.0}s)"
                : ConquestLocalization.Get(lang, "secret.btn_strike", "[ESP] Golpe", "[SPC] Strike").ToUpperInvariant();
            _sanctuaryStrikeBtn.SetEnabled(!SecretSanctuaryGuardianDefeated && _sanctuaryStrikeCd <= 0.01f);

            _sanctuaryBurstBtn.text = _sanctuaryBurstCd > 0.05f
                ? $"{ConquestLocalization.Get(lang, "secret.btn_burst_name", "Pulso", "Burst").ToUpperInvariant()} ({_sanctuaryBurstCd:0.0}s)"
                : ConquestLocalization.Get(lang, "secret.btn_burst", "[E] Pulso", "[E] Burst").ToUpperInvariant();
            _sanctuaryBurstBtn.SetEnabled(!SecretSanctuaryGuardianDefeated && _sanctuaryBurstCd <= 0.01f);

            _sanctuaryGuardBtn.text = _sanctuaryGuardCd > 0.05f
                ? $"{ConquestLocalization.Get(lang, "secret.btn_aegis_name", "Égide", "Aegis").ToUpperInvariant()} ({_sanctuaryGuardCd:0.0}s)"
                : ConquestLocalization.Get(lang, "secret.btn_aegis", "[Q] Égide", "[Q] Aegis").ToUpperInvariant();
            _sanctuaryGuardBtn.SetEnabled(!SecretSanctuaryGuardianDefeated && _sanctuaryGuardCd <= 0.01f);

            if (!string.IsNullOrEmpty(unlocksClassId))
            {
                string clsUpper = ResolveAetherArchonClassName(lang).ToUpperInvariant();
                _sanctuaryAttuneBtn.text = classUnlocked
                    ? PickSanctuary7(lang,
                        $"[OK] [F] {clsUpper} DESBLOQUEADO",
                        $"[OK] [F] {clsUpper} DESBLOQUEADO",
                        $"[OK] [F] {clsUpper} UNLOCKED",
                        $"[OK] [F] {clsUpper} DÉBLOQUÉ",
                        $"[OK] [F] {clsUpper} FREIGESCHALTET",
                        $"[OK] [F] 已解锁 {clsUpper}",
                        $"[OK] [F] تم فتح {clsUpper}")
                    : PickSanctuary7(lang,
                        $"[F] SINTONIZAR ALTAR ({clsUpper})",
                        $"[F] SINTONIZAR ALTAR ({clsUpper})",
                        $"[F] ATTUNE ALTAR ({clsUpper})",
                        $"[F] ACCORDER L'AUTEL ({clsUpper})",
                        $"[F] ALTAR EINSTIMMEN ({clsUpper})",
                        $"[F] 共鸣祭坛（{clsUpper}）",
                        $"[F] مواءمة المذبح ({clsUpper})");
            }
            else if (isGlacial)
            {
                _sanctuaryAttuneBtn.text = relicClaimed
                    ? PickSanctuary7(lang,
                        "[OK] [F] RELÍQUIA GLACIAL OBTIDA",
                        "[OK] [F] RELÍQUIA GLACIAL OBTIDA",
                        "[OK] [F] GLACIAL RELIC CLAIMED",
                        "[OK] [F] RELIQUE GLACIAIRE OBTENUE",
                        "[OK] [F] EISRELIKT ERHALTEN",
                        "[OK] [F] 已领取冰川遗物",
                        "[OK] [F] تم استلام الأثر الجليدي")
                    : PickSanctuary7(lang,
                        "[F] SINTONIZAR OBELISCO GLACIAL",
                        "[F] SINTONIZAR OBELISCO GLACIAL",
                        "[F] ATTUNE GLACIAL OBELISK",
                        "[F] ACCORDER L'OBÉLISQUE GLACIAIRE",
                        "[F] EISOBELISK EINSTIMMEN",
                        "[F] 共鸣冰川方尖碑",
                        "[F] مواءمة المسلة الجليدية");
            }
            else
            {
                _sanctuaryAttuneBtn.text = relicClaimed
                    ? PickSanctuary7(lang,
                        "[OK] [F] RELÍQUIA OBTIDA",
                        "[OK] [F] RELÍQUIA OBTIDA",
                        "[OK] [F] RELIC CLAIMED",
                        "[OK] [F] RELIQUE OBTENUE",
                        "[OK] [F] RELIKT ERHALTEN",
                        "[OK] [F] 已领取遗物",
                        "[OK] [F] تم استلام الأثر")
                    : PickSanctuary7(lang,
                        "[F] SINTONIZAR ALTAR SECRETO",
                        "[F] SINTONIZAR ALTAR SECRETO",
                        "[F] ATTUNE SECRET ALTAR",
                        "[F] ACCORDER L'AUTEL SECRET",
                        "[F] GEHEIMALTAR EINSTIMMEN",
                        "[F] 共鸣秘密祭坛",
                        "[F] مواءمة المذبح السري");
            }
            _sanctuaryAttuneBtn.SetEnabled(SecretSanctuaryGuardianDefeated);

            if (_sanctuaryConquestBtn != null)
            {
                _sanctuaryConquestBtn.style.display = supportsConquest ? DisplayStyle.Flex : DisplayStyle.None;
                _sanctuaryConquestBtn.text = isConquered
                    ? PickSanctuary7(lang,
                        "CONQUISTADO / REVANCHE RTS",
                        "CONQUISTADO / DESFORRA RTS",
                        "CONQUERED / RTS REMATCH",
                        "CONQUIS / REVANCHE RTS",
                        "EROBERT / RTS-RÜCKKAMPF",
                        "已征服 / RTS 重战",
                        "تم الفتح / إعادة RTS")
                    : PickSanctuary7(lang,
                        "CONQUISTA RTS (BRIEFING)",
                        "CONQUISTA RTS (BRIEFING)",
                        "RTS CONQUEST (BRIEFING)",
                        "CONQUÊTE RTS (BRIEFING)",
                        "RTS-EROBERUNG (BRIEFING)",
                        "RTS 征服（简报）",
                        "فتح RTS (الإيجاز)");
                _sanctuaryConquestBtn.SetEnabled(supportsConquest && !_sanctuaryConquestLaunched && !SquadBattleLauncher.IsActive);
            }

            _sanctuaryReturnBtn.text = PickSanctuary7(lang,
                "[ESC] VOLTAR AO ESPAÇO",
                "[ESC] REGRESSAR AO ESPAÇO",
                "[ESC] RETURN TO SPACE",
                "[ESC] RETOUR À L'ESPACE",
                "[ESC] ZURÜCK INS ALL",
                "[ESC] 返回太空",
                "[ESC] العودة إلى الفضاء");
        }

        private static VisualElement CreateSanctuaryBar(VisualElement parent, Color fillCol)
        {
            var track = new VisualElement();
            track.style.height = 10;
            track.style.width = Length.Percent(100);
            track.style.backgroundColor = new Color(0.08f, 0.09f, 0.16f, 0.95f);
            track.style.borderTopLeftRadius = 4;
            track.style.borderTopRightRadius = 4;
            track.style.borderBottomLeftRadius = 4;
            track.style.borderBottomRightRadius = 4;
            track.style.overflow = Overflow.Hidden;
            parent.Add(track);

            var fill = new VisualElement();
            fill.style.height = Length.Percent(100);
            fill.style.width = Length.Percent(100);
            fill.style.backgroundColor = fillCol;
            track.Add(fill);
            return fill;
        }

        private static Button CreateSanctuaryButton(Action onClick, Color bg)
        {
            var btn = new Button(onClick);
            btn.style.height = 36;
            btn.style.paddingLeft = 12;
            btn.style.paddingRight = 12;
            btn.style.marginLeft = 4;
            btn.style.marginRight = 4;
            btn.style.marginBottom = 6;
            btn.style.fontSize = 12;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.color = Color.white;
            btn.style.backgroundColor = bg;
            btn.style.borderTopLeftRadius = 6;
            btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6;
            btn.style.borderBottomRightRadius = 6;
            return btn;
        }
    }
}
