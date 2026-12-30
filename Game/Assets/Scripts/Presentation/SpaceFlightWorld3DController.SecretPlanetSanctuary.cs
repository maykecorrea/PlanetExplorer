using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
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
        // SANTUÁRIO DO ÉTER — INTERIOR JOGÁVEL (ENCONTRO DO GUARDIÃO + ALTAR [F] -> arconte_eter)
        // =========================================================================
        private static readonly Vector3 SecretSanctuaryOriginOffset = new Vector3(0f, 4600f, 0f);
        private const string SanctuaryModalOwnerKey = "SecretPlanetSanctuary";
        private const string SanctuaryCursorKey = "secret-planet-sanctuary";

        public bool IsInsideSecretPlanetSanctuary { get; private set; }
        public bool SecretSanctuaryGuardianDefeated { get; private set; }
        public int SecretSanctuaryGuardianHp { get; private set; }
        public int SecretSanctuaryGuardianMaxHp { get; private set; }
        public int SecretSanctuaryHeroResonance { get; private set; }
        public int SecretSanctuaryHeroMaxResonance { get; private set; }
        public int SecretSanctuaryVisualGuardFailureCount { get; private set; }
        public GameObject SecretSanctuaryRoot => _secretSanctuaryRoot;
        public GameObject SecretSanctuaryAltarObject => _secretSanctuaryAltarGo;
        public GameObject SecretSanctuaryGuardianObject => _secretSanctuaryGuardianGo;
        public Material SecretSanctuaryInteriorTerrainMaterial => _sanctuaryInteriorTerrainMaterial;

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
        private Button _sanctuaryReturnBtn;

        private float _sanctuaryClock;
        private float _sanctuaryStrikeCd;
        private float _sanctuaryBurstCd;
        private float _sanctuaryGuardCd;
        private float _sanctuaryGuardBuffTimer;
        private float _sanctuaryGuardianAttackTimer;
        private float _sanctuaryGuardianTelegraphTimer;
        private float _sanctuaryGuardianHitFlashTimer;
        private int _sanctuaryGuardianAtk;
        private int _sanctuaryEnemyLevel;
        private bool _sanctuaryRewardsGranted;
        private const string GuardianTelegraphStatusPt = "O Guardião está carregando um Pulso de Éter! Use [Q] Égide ou [E] Ressonância!";
        private const string GuardianTelegraphStatusEn = "Guardian charging an Aether Pulse! Use [Q] Aegis or [E] Resonance Burst!";
        private string _sanctuaryStatusLinePt = "";
        private string _sanctuaryStatusLineEn = "";

        public void OpenSecretPlanetSanctuary()
        {
            if (IsInsideMockPlanet)
                ExitMockPlanetInterior();

            ForceEndKillCamAndRestoreTimeScale();
            _dualLaserVfx?.ForceStopImmediate();
            StopMissileLockAudioAndReset();
            ApplyJetFlightCursorLock(false);

            IsInsideSecretPlanetSanctuary = true;
            _sanctuaryClock = 0f;
            _sanctuaryStrikeCd = 0f;
            _sanctuaryBurstCd = 0f;
            _sanctuaryGuardCd = 0f;
            _sanctuaryGuardBuffTimer = 0f;
            _sanctuaryGuardianAttackTimer = 3.8f;
            _sanctuaryGuardianTelegraphTimer = 0f;
            _sanctuaryGuardianHitFlashTimer = 0f;
            _sanctuaryRewardsGranted = false;

            int heroLevel = ResolveMainHeroLevel();
            _sanctuaryEnemyLevel = Mathf.Clamp(Mathf.Max(12, heroLevel + 2), 1, 105);
            var guardianSnap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(_sanctuaryEnemyLevel, MonsterCombatRank.UniqueBoss);
            bool guardianAlreadyDefeated = _session != null
                && _session.IsSecretPlanetGuardianDefeated(SecretPlanetBiomeRegistry.SecretPlanetId);

            SecretSanctuaryGuardianMaxHp = Mathf.Max(220, guardianSnap.MaxHp);
            SecretSanctuaryGuardianDefeated = guardianAlreadyDefeated;
            SecretSanctuaryGuardianHp = guardianAlreadyDefeated ? 0 : SecretSanctuaryGuardianMaxHp;
            _sanctuaryGuardianAtk = Mathf.Max(14, guardianSnap.Atk);
            _sanctuaryRewardsGranted = guardianAlreadyDefeated;

            SecretSanctuaryHeroMaxResonance = Mathf.Max(180, 140 + heroLevel * 12);
            SecretSanctuaryHeroResonance = SecretSanctuaryHeroMaxResonance;

            _sanctuaryStatusLinePt = guardianAlreadyDefeated
                ? "Santuário do Éter pacificado. O Altar do Arconte do Éter está pronto para sintonização [F]."
                : "O Guardião do Éter protege o Altar! Use [ESPAÇO] Golpe, [E] Ressonância e [Q] Égide para vencê-lo.";
            _sanctuaryStatusLineEn = guardianAlreadyDefeated
                ? "Aether Sanctuary pacified. The Aether Archon Altar is ready for attunement [F]."
                : "The Aether Guardian protects the Altar! Use [SPACE] Strike, [E] Resonance Burst, and [Q] Aegis Guard to prevail.";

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

            OnToastMessage?.Invoke(TLocal(
                "Bem-vindo ao Santuário do Éter (Planeta Secreto)!",
                "Welcome to Aether Sanctuary (Secret Planet)!"));
        }

        public void ExitSecretPlanetSanctuary()
        {
            if (!IsInsideSecretPlanetSanctuary) return;
            IsInsideSecretPlanetSanctuary = false;

            DestroySecretSanctuaryScene();

            if (_sanctuaryOverlayRoot != null)
                _sanctuaryOverlayRoot.style.display = DisplayStyle.None;

            UIInputBlocker.SetSoftMenuOpen(SanctuaryModalOwnerKey, false);
            GameCursorTheme.SetUiPointerRequired(SanctuaryCursorKey, false);

            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(IsActive);

            SnapCameraBehindShip();
            RefreshConquestRings();
            OnToastMessage?.Invoke(TLocal(
                "Retornou à órbita do Santuário do Éter no Espaço 3D.",
                "Returned to Aether Sanctuary orbit in 3D Space."));
        }

        private void BuildSecretPlanetSanctuaryScene()
        {
            DestroySecretSanctuaryScene();

            _secretSanctuaryRoot = new GameObject("SecretPlanetSanctuary_InteriorRoot");
            _secretSanctuaryRoot.transform.SetParent(transform, false);
            _secretSanctuaryRoot.transform.position = SecretSanctuaryOriginOffset;

            // =========================================================================
            // REGRA EXTERIOR = INTERIOR (7/7 TEXTURAS COMPARTILHADAS DE SecretPlanet/)
            // =========================================================================
            // 1..5: crust_albedo, crust_normal, crust_mask, plasma_core, flow_energy (_UseWorldSpaceTriplanar = 1)
            Material interiorTerrainMat = SecretPlanetMaterialFactory.CreateInteriorTerrainMaterial(_litTemplate);
            if (interiorTerrainMat != null && interiorTerrainMat.HasProperty("_SunWorldPos"))
            {
                Vector3 sunPos = SecretSanctuaryOriginOffset + new Vector3(40f, 65f, 35f);
                interiorTerrainMat.SetVector("_SunWorldPos", new Vector4(sunPos.x, sunPos.y, sunPos.z, 1f));
            }
            _sanctuaryInteriorTerrainMaterial = interiorTerrainMat;
            if (interiorTerrainMat != null)
                _sanctuaryRuntimeMaterials.Add(interiorTerrainMat);

            var crustAlbedo = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.CrustAlbedoPath);
            var crustNormal = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.CrustNormalPath);
            var plasmaCore = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.PlasmaCorePath);
            var flowEnergy = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.FlowEnergyPath);
            var orbitalRingTex = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.OrbitalRingPath);

            Shader litShader = (_litTemplate != null ? _litTemplate.shader : null)
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            Material aetherGoldMat = interiorTerrainMat;
            Material plasmaCoreMat = interiorTerrainMat;
            Material orbitalSealMat = interiorTerrainMat;

            if (litShader != null || _litTemplate != null)
            {
                aetherGoldMat = litShader != null
                    ? new Material(litShader) { name = "Mat_Sanctum_AetherGold_Shared" }
                    : new Material(_litTemplate) { name = "Mat_Sanctum_AetherGold_Shared" };
                if (crustAlbedo != null) { aetherGoldMat.SetTexture("_BaseMap", crustAlbedo); aetherGoldMat.mainTexture = crustAlbedo; }
                if (crustNormal != null) { aetherGoldMat.EnableKeyword("_NORMALMAP"); aetherGoldMat.SetTexture("_BumpMap", crustNormal); aetherGoldMat.SetFloat("_BumpScale", 0.9f); }
                aetherGoldMat.SetColor("_BaseColor", new Color(0.98f, 0.80f, 0.36f, 1f));
                aetherGoldMat.SetFloat("_Metallic", 0.88f);
                aetherGoldMat.SetFloat("_Smoothness", 0.72f);
                _sanctuaryRuntimeMaterials.Add(aetherGoldMat);

                plasmaCoreMat = litShader != null
                    ? new Material(litShader) { name = "Mat_Sanctum_PlasmaCore_Shared" }
                    : new Material(_litTemplate) { name = "Mat_Sanctum_PlasmaCore_Shared" };
                if (plasmaCore != null) { plasmaCoreMat.SetTexture("_BaseMap", plasmaCore); plasmaCoreMat.mainTexture = plasmaCore; }
                if (flowEnergy != null)
                {
                    plasmaCoreMat.EnableKeyword("_EMISSION");
                    plasmaCoreMat.SetTexture("_EmissionMap", flowEnergy);
                    plasmaCoreMat.SetColor("_EmissionColor", new Color(1.45f, 0.62f, 1.85f, 1f));
                }
                plasmaCoreMat.SetColor("_BaseColor", new Color(0.92f, 0.42f, 1.00f, 1f));
                plasmaCoreMat.SetFloat("_Smoothness", 0.82f);
                _sanctuaryRuntimeMaterials.Add(plasmaCoreMat);

                orbitalSealMat = litShader != null
                    ? new Material(litShader) { name = "Mat_Sanctum_OrbitalSeal_Shared" }
                    : new Material(_litTemplate) { name = "Mat_Sanctum_OrbitalSeal_Shared" };
                if (orbitalRingTex != null)
                {
                    orbitalSealMat.SetTexture("_BaseMap", orbitalRingTex);
                    orbitalSealMat.mainTexture = orbitalRingTex;
                    orbitalSealMat.EnableKeyword("_EMISSION");
                    orbitalSealMat.SetTexture("_EmissionMap", orbitalRingTex);
                    orbitalSealMat.SetColor("_EmissionColor", new Color(1.40f, 1.06f, 0.42f, 1f));
                }
                orbitalSealMat.SetColor("_BaseColor", new Color(1.00f, 0.88f, 0.56f, 1f));
                orbitalSealMat.SetFloat("_Smoothness", 0.78f);
                _sanctuaryRuntimeMaterials.Add(orbitalSealMat);
            }

            // 1. Plataforma Santuário (16.0 × 1.8 × 16.0m < 24m)
            var platform = InstantiateSpacePropOrSmoothFallback(
                "Models/SpaceProps/space_sanctum_platform",
                "SecretSanctum_PlatformDais",
                _secretSanctuaryRoot.transform,
                fitTargetRadius: 0f);
            platform.transform.localPosition = Vector3.zero;
            BindSanctumSharedMaterials(platform, interiorTerrainMat, aetherGoldMat, plasmaCoreMat, orbitalSealMat);

            // 2. Altar do Arconte do Éter [F] (2.6 × 3.2 × 2.6m < 24m) — IWorldInteractable!
            _secretSanctuaryAltarGo = InstantiateSpacePropOrSmoothFallback(
                "Models/SpaceProps/space_sanctum_altar",
                "SecretSanctum_AltarInteractable",
                _secretSanctuaryRoot.transform,
                fitTargetRadius: 0f);
            _secretSanctuaryAltarGo.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            BindSanctumSharedMaterials(_secretSanctuaryAltarGo, interiorTerrainMat, aetherGoldMat, plasmaCoreMat, orbitalSealMat);
            var altarInteractable = _secretSanctuaryAltarGo.AddComponent<SecretSanctumInteractable>();
            altarInteractable.InteractableId = "secret_sanctum_altar";
            altarInteractable.SearchRadiusMeters = 2.6f;

            // 3. Sentinela Guardião do Éter (3.2 × 4.8 × 2.6m < 24m) — IWorldInteractable!
            _secretSanctuaryGuardianGo = InstantiateSpacePropOrSmoothFallback(
                "Models/SpaceProps/space_sanctum_guardian",
                "SecretSanctum_GuardianSentinel",
                _secretSanctuaryRoot.transform,
                fitTargetRadius: 0f);
            _secretSanctuaryGuardianGo.transform.localPosition = new Vector3(0f, 1.25f, 3.8f);
            _secretSanctuaryGuardianGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            BindSanctumSharedMaterials(_secretSanctuaryGuardianGo, interiorTerrainMat, aetherGoldMat, plasmaCoreMat, orbitalSealMat);
            var guardianInteractable = _secretSanctuaryGuardianGo.AddComponent<SecretSanctumInteractable>();
            guardianInteractable.InteractableId = "secret_sanctum_guardian";
            guardianInteractable.SearchRadiusMeters = 3.0f;
            if (SecretSanctuaryGuardianDefeated)
                _secretSanctuaryGuardianGo.transform.localScale = Vector3.one * 0.72f;

            // 4. 6 Pilares Obeliscos de Éter em torno do Santuário (R = 10.5m, 2.4 × 9.6 × 2.4m < 24m)
            const int pillarCount = 6;
            for (int p = 0; p < pillarCount; p++)
            {
                float ang = (p / (float)pillarCount) * Mathf.PI * 2f + Mathf.PI / 6f;
                var pillar = InstantiateSpacePropOrSmoothFallback(
                    "Models/SpaceProps/space_sanctum_crystal_pillar",
                    $"SecretSanctum_CrystalPillar_{p + 1:00}",
                    _secretSanctuaryRoot.transform,
                    fitTargetRadius: 0f);
                pillar.transform.localPosition = new Vector3(Mathf.Cos(ang) * 10.5f, 0f, Mathf.Sin(ang) * 10.5f);
                pillar.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f);
                BindSanctumSharedMaterials(pillar, interiorTerrainMat, aetherGoldMat, plasmaCoreMat, orbitalSealMat);
            }

            // 5. Textura compartilhada #7 (secret_planet_orbital_ring): Selo Rúnico Gigante no piso sob o Altar
            Material additiveSealMat = SecretPlanetMaterialFactory.CreateOrbitalRingMaterial(1.85f);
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
                _sanctuaryRuntimeMaterials.Add(auroraMat);

                var auroraGo = CreateMeshVisualObject($"SecretSanctum_SkyAurora_{a + 1}", _secretSanctuaryRoot.transform, auroraMesh, auroraMat);
                auroraGo.transform.localPosition = new Vector3(0f, 6.5f + a * 2.4f, 0f);
                auroraGo.transform.localRotation = Quaternion.Euler(a == 0 ? 8f : -10f, a * 45f, a == 0 ? -6f : 7f);
                _secretSanctuaryAuroras.Add(auroraGo.transform);
            }

            // 7. Iluminação dramática cósmica violeta-ouro do Santuário
            var keyLightGo = new GameObject("SecretSanctum_KeyLight");
            keyLightGo.transform.SetParent(_secretSanctuaryRoot.transform, false);
            keyLightGo.transform.localRotation = Quaternion.Euler(46f, -32f, 0f);
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.96f, 0.86f, 1.00f);
            keyLight.intensity = 1.65f;
            keyLight.shadows = LightShadows.None;

            var altarGlowGo = new GameObject("SecretSanctum_AltarPointLight");
            altarGlowGo.transform.SetParent(_secretSanctuaryRoot.transform, false);
            altarGlowGo.transform.localPosition = new Vector3(0f, 4.2f, 0f);
            var altarLight = altarGlowGo.AddComponent<Light>();
            altarLight.type = LightType.Point;
            altarLight.color = new Color(0.84f, 0.42f, 1.00f);
            altarLight.intensity = 5.5f;
            altarLight.range = 24f;
            altarLight.shadows = LightShadows.None;

            // 8. TRAVA OBRIGATÓRIA DE VISUAL 3D (docs/INTERACTABLE_VISUAL_GUARD.md)
            SecretSanctuaryVisualGuardFailureCount = InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "SecretPlanetSanctuary");
            InteractableVisualGuard.VerifyRuntime(_secretSanctuaryAltarGo, "SecretSanctumAltar");
            InteractableVisualGuard.VerifyRuntime(_secretSanctuaryGuardianGo, "SecretSanctumGuardian");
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
            UIInputBlocker.SetSoftMenuOpen(SanctuaryModalOwnerKey, false);
            GameCursorTheme.SetUiPointerRequired(SanctuaryCursorKey, false);
        }

        // =========================================================================
        // FASE 1 (GUARDIÃO DO ÉTER) & FASE 2 (ALTAR [F] -> UNLOCK arconte_eter)
        // =========================================================================

        public bool PerformSanctuaryStrike()
        {
            if (!IsInsideSecretPlanetSanctuary || SecretSanctuaryGuardianDefeated || _sanctuaryStrikeCd > 0f)
                return false;

            _sanctuaryStrikeCd = 0.85f;
            int dmg = ComputeSanctuaryHeroDamage(multiplier: 1.0f);
            ApplyDamageToSanctuaryGuardian(dmg, isResonanceBurst: false);
            return true;
        }

        public bool PerformSanctuaryResonanceBurst()
        {
            if (!IsInsideSecretPlanetSanctuary || SecretSanctuaryGuardianDefeated || _sanctuaryBurstCd > 0f)
                return false;

            _sanctuaryBurstCd = 3.8f;
            int dmg = ComputeSanctuaryHeroDamage(multiplier: 2.35f);
            bool interrupted = _sanctuaryGuardianTelegraphTimer > 0f;
            if (interrupted)
            {
                _sanctuaryGuardianTelegraphTimer = 0f;
                _sanctuaryGuardianAttackTimer = 4.2f;
            }
            ApplyDamageToSanctuaryGuardian(dmg, isResonanceBurst: true, interruptedTelegraph: interrupted);
            return true;
        }

        public bool PerformSanctuaryAegisGuard()
        {
            if (!IsInsideSecretPlanetSanctuary || SecretSanctuaryGuardianDefeated || _sanctuaryGuardCd > 0f)
                return false;

            _sanctuaryGuardCd = 3.4f;
            _sanctuaryGuardBuffTimer = 2.2f;
            int heal = Mathf.Max(18, SecretSanctuaryHeroMaxResonance / 8);
            SecretSanctuaryHeroResonance = Mathf.Min(SecretSanctuaryHeroMaxResonance, SecretSanctuaryHeroResonance + heal);
            _sanctuaryStatusLinePt = $"Égide de Éter ativada! (-75% dano por 2.2s · +{heal} Ressonância)";
            _sanctuaryStatusLineEn = $"Aether Aegis raised! (-75% damage for 2.2s · +{heal} Resonance)";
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
            if (!IsInsideSecretPlanetSanctuary)
                return false;

            if (!SecretSanctuaryGuardianDefeated)
            {
                _sanctuaryStatusLinePt = "O Guardião do Éter bloqueia o Altar! Derrote-o primeiro.";
                _sanctuaryStatusLineEn = "The Aether Guardian seals the Altar! Defeat the Guardian first.";
                OnToastMessage?.Invoke(TLocal(_sanctuaryStatusLinePt, _sanctuaryStatusLineEn));
                RefreshSecretSanctuaryOverlayUi();
                return false;
            }

            string planetId = SecretPlanetBiomeRegistry.SecretPlanetId;
            bool newlyUnlockedClass = false;
            bool newlyClaimedRelic = false;
            int rewardSob = 2500;
            int rewardDust = 180;
            int rewardMetals = 120;
            int rewardMinerals = 240;
            int rewardOrganic = 80;

            if (SecretPlanetSceneCatalog.TryGetByPlanetId(planetId, out var spec) && spec != null)
            {
                rewardSob = spec.RewardSovereigns;
                rewardDust = spec.RewardCrystalDust;
                rewardMetals = spec.RewardMetals;
                rewardMinerals = spec.RewardMinerals;
                rewardOrganic = spec.RewardOrganicMatter;
            }

            if (_session != null)
            {
                if (_session.SideQuests != null)
                    newlyUnlockedClass = _session.SideQuests.UnlockClass(SpecialCosmicMageClassSystem.ClassId);

                var arcanaDef = AetherChroniclesCatalog.GetClass(SpecialCosmicMageClassSystem.ClassId)
                    ?? SpecialCosmicMageClassSystem.BuildClassDefinition();
                JobType mappedJob = arcanaDef != null ? arcanaDef.MappedCoreJob : JobType.VoidChronomancer;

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
            string relicSuffixPt = newlyClaimedRelic
                ? $" Recompensa da Relíquia: +{rewardSob:N0} SOB · +{rewardDust} Pó · +{rewardMetals} Metais · +{rewardMinerals} Minerais · +{rewardOrganic} Orgânicos."
                : "";
            string relicSuffixEn = newlyClaimedRelic
                ? $" Relic Reward: +{rewardSob:N0} SOB · +{rewardDust} Dust · +{rewardMetals} Metals · +{rewardMinerals} Minerals · +{rewardOrganic} Organic."
                : "";

            _sanctuaryStatusLinePt = newlyGranted
                ? $"CLASSE SECRETA DESBLOQUEADA: {SpecialCosmicMageClassSystem.ClassDisplayNamePt} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId})! Disponível na aba Profissões.{relicSuffixPt}"
                : $"Altar Sintonizado! A classe secreta {SpecialCosmicMageClassSystem.ClassDisplayNamePt} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId}) já está desbloqueada para o seu grupo.";
            _sanctuaryStatusLineEn = newlyGranted
                ? $"SECRET CLASS UNLOCKED: {SpecialCosmicMageClassSystem.ClassDisplayNameEn} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId})! Available in the Professions tab.{relicSuffixEn}"
                : $"Altar Attuned! The secret class {SpecialCosmicMageClassSystem.ClassDisplayNameEn} ({SecretPlanetBiomeRegistry.UnlocksSpecialClassId}) is unlocked for your party.";

            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            string toastMsg = newlyClaimedRelic
                ? PickSanctuary7(lang,
                    $"Relíquia do Santuário obtida! {SpecialCosmicMageClassSystem.ClassDisplayNamePt} · +{rewardSob:N0} SOB · +{rewardDust} Pó · +{rewardMetals} Metais · +{rewardMinerals} Minerais · +{rewardOrganic} Orgânicos",
                    $"Relíquia do Santuário obtida! {SpecialCosmicMageClassSystem.ClassDisplayNamePt} · +{rewardSob:N0} SOB · +{rewardDust} Pó · +{rewardMetals} Metais · +{rewardMinerals} Minerais · +{rewardOrganic} Orgânicos",
                    $"Sanctuary Relic claimed! {SpecialCosmicMageClassSystem.ClassDisplayNameEn} · +{rewardSob:N0} SOB · +{rewardDust} Dust · +{rewardMetals} Metals · +{rewardMinerals} Minerals · +{rewardOrganic} Organic",
                    $"Relique du Sanctuaire obtenue ! {SpecialCosmicMageClassSystem.ClassDisplayNameEn} · +{rewardSob:N0} SOB · +{rewardDust} Poussière · +{rewardMetals} Métaux · +{rewardMinerals} Minéraux · +{rewardOrganic} Organique",
                    $"Heiligtum-Relikt erhalten! {SpecialCosmicMageClassSystem.ClassDisplayNameEn} · +{rewardSob:N0} SOB · +{rewardDust} Staub · +{rewardMetals} Metalle · +{rewardMinerals} Mineralien · +{rewardOrganic} Organisch",
                    $"圣殿遗物已领取！{SpecialCosmicMageClassSystem.ClassDisplayNameEn} · +{rewardSob:N0} SOB · +{rewardDust} 粉尘 · +{rewardMetals} 金属 · +{rewardMinerals} 矿物 · +{rewardOrganic} 有机质",
                    $"تم استلام أثر الملاذ! {SpecialCosmicMageClassSystem.ClassDisplayNameEn} · +{rewardSob:N0} SOB · +{rewardDust} غبار · +{rewardMetals} معادن · +{rewardMinerals} خامات · +{rewardOrganic} مواد عضوية")
                : TLocal(_sanctuaryStatusLinePt, _sanctuaryStatusLineEn);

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
            SecretSanctuaryGuardianHp = Mathf.Max(0, SecretSanctuaryGuardianHp - Mathf.Max(1, damage));
            _sanctuaryGuardianHitFlashTimer = 0.24f;
            GameAudioManager.Instance?.PlaySfx(isResonanceBurst ? GameSfxKind.SkillchainBurst : GameSfxKind.SwordSlash, 0.9f);

            if (SecretSanctuaryGuardianHp <= 0)
            {
                SecretSanctuaryGuardianDefeated = true;
                bool firstDefeat = _session == null || _session.MarkSecretPlanetGuardianDefeated(SecretPlanetBiomeRegistry.SecretPlanetId);
                if (firstDefeat)
                {
                    GrantSanctuaryGuardianRewards();
                    _session?.SaveActiveCampaignDirect();
                }
                if (_secretSanctuaryGuardianGo != null)
                    _secretSanctuaryGuardianGo.transform.localScale = Vector3.one * 0.72f;

                _sanctuaryStatusLinePt = "Guardião do Éter derrotado! Pressione [F] para sintonizar o Altar e desbloquear Arconte do Éter!";
                _sanctuaryStatusLineEn = "Aether Guardian defeated! Press [F] to attune the Altar and unlock Aether Archon!";
                OnToastMessage?.Invoke(TLocal(_sanctuaryStatusLinePt, _sanctuaryStatusLineEn));
            }
            else if (interruptedTelegraph)
            {
                _sanctuaryStatusLinePt = $"Ressonância interrompeu o pulso do Guardião! (-{damage} HP)";
                _sanctuaryStatusLineEn = $"Resonance Burst interrupted the Guardian's surge! (-{damage} HP)";
            }
            else
            {
                _sanctuaryStatusLinePt = isResonanceBurst
                    ? $"Ressonância Cósmica atingiu o Guardião por {damage} de dano!"
                    : $"Golpe de Éter atingiu o Guardião por {damage} de dano!";
                _sanctuaryStatusLineEn = isResonanceBurst
                    ? $"Cosmic Resonance struck the Guardian for {damage} damage!"
                    : $"Aether Strike hit the Guardian for {damage} damage!";
            }

            RefreshSecretSanctuaryOverlayUi();
        }

        private void GrantSanctuaryGuardianRewards()
        {
            if (_sanctuaryRewardsGranted || _session == null) return;
            _sanctuaryRewardsGranted = true;

            var snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(_sanctuaryEnemyLevel, MonsterCombatRank.UniqueBoss);
            if (_session.Inventory != null)
                _session.Inventory.Gold += snap.SovereignsReward;
            _session.CrystalDust += snap.CrystalDustReward;

            if (_session.PlayerSquad != null)
            {
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    var u = _session.PlayerSquad[i];
                    if (u != null && u.IsAlive)
                        ExperienceSystem.AwardExperience(u, snap.XpReward, snap.JobPointsReward, null);
                }
            }

            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            string guardianName = PickSanctuary7(lang,
                "Sentinela Guardião do Éter",
                "Sentinela Guardião do Éter",
                "Aether Guardian Sentinel",
                "Sentinelle Gardienne de l'Éther",
                "Äther-Wächter-Sentinel",
                "以太守护哨兵",
                "حارس الأثير");
            GrantAndAnnounceSpaceLoot(
                SpaceLootSourceKind.SanctuaryGuardian,
                "secret_sanctum_guardian",
                SecretPlanetBiomeRegistry.SecretPlanetId,
                _sanctuaryEnemyLevel,
                isElite: true,
                isBoss: true,
                sourceDisplayName: guardianName);

            _session.NotifyStateChanged();
        }

        private void TickSecretPlanetSanctuary(float dt)
        {
            _sanctuaryClock += dt;
            if (_sanctuaryStrikeCd > 0f) _sanctuaryStrikeCd = Mathf.Max(0f, _sanctuaryStrikeCd - dt);
            if (_sanctuaryBurstCd > 0f) _sanctuaryBurstCd = Mathf.Max(0f, _sanctuaryBurstCd - dt);
            if (_sanctuaryGuardCd > 0f) _sanctuaryGuardCd = Mathf.Max(0f, _sanctuaryGuardCd - dt);
            if (_sanctuaryGuardBuffTimer > 0f) _sanctuaryGuardBuffTimer = Mathf.Max(0f, _sanctuaryGuardBuffTimer - dt);
            if (_sanctuaryGuardianHitFlashTimer > 0f) _sanctuaryGuardianHitFlashTimer = Mathf.Max(0f, _sanctuaryGuardianHitFlashTimer - dt);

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
                        1.60f + Mathf.Sin(_sanctuaryClock * 2.4f) * 0.24f,
                        Mathf.Cos(orbitAng) * 3.6f + lunge);
                    _secretSanctuaryGuardianGo.transform.LookAt(SecretSanctuaryOriginOffset + new Vector3(0f, 2.2f, -6f));

                    float hitScale = _sanctuaryGuardianHitFlashTimer > 0f ? 1.09f : 1.0f;
                    _secretSanctuaryGuardianGo.transform.localScale = Vector3.one * hitScale;

                    // Ciclo de telegráfico e ataque do Guardião
                    if (InvulnerabilityGuard.IsInvulnerable)
                    {
                        if (_sanctuaryGuardianTelegraphTimer > 0f)
                        {
                            _sanctuaryGuardianTelegraphTimer = 0f;
                            _sanctuaryGuardianAttackTimer = 4.2f;
                            if (_sanctuaryStatusLinePt == GuardianTelegraphStatusPt)
                                _sanctuaryStatusLinePt = "";
                            if (_sanctuaryStatusLineEn == GuardianTelegraphStatusEn)
                                _sanctuaryStatusLineEn = "";
                        }
                    }
                    else if (_sanctuaryGuardianTelegraphTimer > 0f)
                    {
                        _sanctuaryGuardianTelegraphTimer -= dt;
                        if (_sanctuaryGuardianTelegraphTimer <= 0f)
                        {
                            float mult = _sanctuaryGuardBuffTimer > 0f ? 0.25f : 1.0f;
                            int dmg = Mathf.Max(6, Mathf.RoundToInt(_sanctuaryGuardianAtk * 0.72f * mult));
                            SecretSanctuaryHeroResonance = Mathf.Max(0, SecretSanctuaryHeroResonance - dmg);
                            if (SecretSanctuaryHeroResonance <= 0)
                            {
                                // Recuperação automática de integridade no Santuário (recomeça duelo sem travar)
                                SecretSanctuaryHeroResonance = SecretSanctuaryHeroMaxResonance;
                                SecretSanctuaryGuardianHp = SecretSanctuaryGuardianMaxHp;
                                _sanctuaryStatusLinePt = "Ressonância quebrada! O Altar restaurou sua integridade para uma nova tentativa.";
                                _sanctuaryStatusLineEn = "Resonance shattered! The Altar restored your integrity for another attempt.";
                            }
                            else
                            {
                                _sanctuaryStatusLinePt = _sanctuaryGuardBuffTimer > 0f
                                    ? $"Égide absorveu o Pulso do Guardião! (-{dmg} Ressonância)"
                                    : $"Pulso do Guardião atingiu sua Ressonância! (-{dmg})";
                                _sanctuaryStatusLineEn = _sanctuaryGuardBuffTimer > 0f
                                    ? $"Aegis absorbed the Guardian's Pulse! (-{dmg} Resonance)"
                                    : $"Guardian Pulse struck your Resonance! (-{dmg})";
                            }
                            _sanctuaryGuardianAttackTimer = 4.2f;
                        }
                    }
                    else
                    {
                        _sanctuaryGuardianAttackTimer -= dt;
                        if (_sanctuaryGuardianAttackTimer <= 0f)
                        {
                            _sanctuaryGuardianTelegraphTimer = 1.6f;
                            _sanctuaryStatusLinePt = GuardianTelegraphStatusPt;
                            _sanctuaryStatusLineEn = GuardianTelegraphStatusEn;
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
            _sanctuaryReturnBtn = CreateSanctuaryButton(ExitSecretPlanetSanctuary, new Color(0.14f, 0.22f, 0.38f, 0.96f));

            btnRow.Add(_sanctuaryStrikeBtn);
            btnRow.Add(_sanctuaryBurstBtn);
            btnRow.Add(_sanctuaryGuardBtn);
            btnRow.Add(_sanctuaryAttuneBtn);
            btnRow.Add(_sanctuaryReturnBtn);

            _sanctuaryOverlayRoot.style.display = DisplayStyle.None;
            UIInputBlocker.AllowFreeCursorModifierClicksInHierarchy(root, disableFocusable: true);
        }

        private void RefreshSecretSanctuaryOverlayUi()
        {
            if (_sanctuaryOverlayRoot == null) return;

            bool classUnlocked = _session?.SideQuests != null
                && _session.SideQuests.IsClassUnlocked(SpecialCosmicMageClassSystem.ClassId);

            _sanctuaryPhaseBadge.text = SecretSanctuaryGuardianDefeated
                ? TLocal("FASE 2 · ALTAR DO ARCONTE DO ÉTER DESPERTO", "PHASE 2 · AETHER ARCHON ALTAR AWAKENED")
                : TLocal($"FASE 1 · PROVAÇÃO DO GUARDIÃO DO ÉTER (Nv. {_sanctuaryEnemyLevel})", $"PHASE 1 · AETHER GUARDIAN TRIAL (Lv. {_sanctuaryEnemyLevel})");

            _sanctuaryTitleLabel.text = TLocal("SANTUÁRIO DO ÉTER — PLANETA SECRETO", "AETHER SANCTUARY — SECRET PLANET");

            float gPct = SecretSanctuaryGuardianMaxHp > 0 ? Mathf.Clamp01(SecretSanctuaryGuardianHp / (float)SecretSanctuaryGuardianMaxHp) * 100f : 0f;
            float hPct = SecretSanctuaryHeroMaxResonance > 0 ? Mathf.Clamp01(SecretSanctuaryHeroResonance / (float)SecretSanctuaryHeroMaxResonance) * 100f : 0f;

            _sanctuaryGuardianHpLabel.text = TLocal(
                $"GUARDIÃO DO ÉTER: {SecretSanctuaryGuardianHp}/{SecretSanctuaryGuardianMaxHp}",
                $"AETHER GUARDIAN: {SecretSanctuaryGuardianHp}/{SecretSanctuaryGuardianMaxHp}");
            _sanctuaryGuardianHpFill.style.width = Length.Percent(gPct);

            _sanctuaryHeroResonanceLabel.text = TLocal(
                $"RESSONÂNCIA DO HERÓI: {SecretSanctuaryHeroResonance}/{SecretSanctuaryHeroMaxResonance}",
                $"HERO RESONANCE: {SecretSanctuaryHeroResonance}/{SecretSanctuaryHeroMaxResonance}");
            _sanctuaryHeroResonanceFill.style.width = Length.Percent(hPct);

            _sanctuaryLogLabel.text = TLocal(_sanctuaryStatusLinePt, _sanctuaryStatusLineEn);

            _sanctuaryStrikeBtn.text = _sanctuaryStrikeCd > 0.05f
                ? TLocal($"[ESPAÇO] GOLPE ({_sanctuaryStrikeCd:0.0}s)", $"[SPACE] STRIKE ({_sanctuaryStrikeCd:0.0}s)")
                : TLocal("[ESPAÇO] GOLPE DE ÉTER", "[SPACE] AETHER STRIKE");
            _sanctuaryStrikeBtn.SetEnabled(!SecretSanctuaryGuardianDefeated && _sanctuaryStrikeCd <= 0.01f);

            _sanctuaryBurstBtn.text = _sanctuaryBurstCd > 0.05f
                ? TLocal($"[E] RESSONÂNCIA ({_sanctuaryBurstCd:0.0}s)", $"[E] BURST ({_sanctuaryBurstCd:0.0}s)")
                : TLocal("[E] RESSONÂNCIA CÓSMICA", "[E] RESONANCE BURST");
            _sanctuaryBurstBtn.SetEnabled(!SecretSanctuaryGuardianDefeated && _sanctuaryBurstCd <= 0.01f);

            _sanctuaryGuardBtn.text = _sanctuaryGuardCd > 0.05f
                ? TLocal($"[Q] ÉGIDE ({_sanctuaryGuardCd:0.0}s)", $"[Q] AEGIS ({_sanctuaryGuardCd:0.0}s)")
                : TLocal("[Q] ÉGIDE DE ÉTER", "[Q] AETHER AEGIS");
            _sanctuaryGuardBtn.SetEnabled(!SecretSanctuaryGuardianDefeated && _sanctuaryGuardCd <= 0.01f);

            _sanctuaryAttuneBtn.text = classUnlocked
                ? TLocal("[OK] [F] ARCONTE DO ÉTER DESBLOQUEADO", "[OK] [F] AETHER ARCHON UNLOCKED")
                : TLocal("[F] SINTONIZAR ALTAR (ARCONTE DO ÉTER)", "[F] ATTUNE ALTAR (AETHER ARCHON)");
            _sanctuaryAttuneBtn.SetEnabled(SecretSanctuaryGuardianDefeated);

            _sanctuaryReturnBtn.text = TLocal("[ESC] VOLTAR AO ESPAÇO", "[ESC] RETURN TO SPACE");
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
