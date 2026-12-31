using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    public enum JetPropulsionStyle
    {
        AfterburnerJet = 0,   // Caça militar realista (fogo branco -> amarelo -> laranja -> carmesim + diamantes Mach azul/âmbar)
        SolarPlasmaJet = 1,   // Fogo solar dourado ANU (branco-ouro -> âmbar solar -> plasma cobre-ciano)
        IonCryoJet = 2,       // Plasma iônico de precisão (branco -> ciano elétrico -> safira profundo)
        VoltaicStormJet = 3,  // Descarga voltaica arconte (branco -> lavanda/ciano -> arcos elétricos)
        AbyssalVoidFlame = 4  // Fogo abissal/carmesim arconte (adaptado ao AccentColor real de cada nave!)
    }

    /// <summary>
    /// Controlador VFX AAA de turbinas a jato com fogo realista e partículas adaptáveis por arquitetura de nave:
    /// - Funciona na nave ativa de <c>Scene_Hangar_360</c> (incluindo <c>Hangar_Starfighter_14</c> com bocais gêmeos
    ///   calibrados exatamente via FBX e todas as 12+ naves do catálogo), no palco 3D Ace Combat
    ///   (<see cref="UI.HangarShipSelect3DStage"/>) e nas naves da frota nos pads externos (<see cref="HangarLaunchAndThrusterController"/>).
    /// - Cada nave adapta automaticamente o estilo físico (<see cref="JetPropulsionStyle"/>), rampa térmica HDR,
    ///   partículas de chama 4×4, faíscas incandescentes e fumaça/vapor de exaustão.
    /// </summary>
    public sealed class HangarIdleJetTurbineController : MonoBehaviour
    {
        public const string ShaderResourcePath = "Shaders/VFX/VFX_HangarJetTurbineIdle";
        public const string ShaderName = "PlanetDiscover/VFX/HangarJetTurbineIdle";
        public const string ParticleShaderResourcePath = "Shaders/VFX/VFX_HangarJetFlameParticle";
        public const string ParticleShaderName = "PlanetDiscover/VFX/HangarJetFlameParticle";
        public const string FlameFlipbookResourcePath = "Textures/Hangar/ForgeVfx/vfx_forge_flame_lick_4x4";
        public const string SmokeFlipbookResourcePath = "Textures/Hangar/ForgeVfx/vfx_forge_smoke_4x4";
        public const string NoisePackAResourcePath = "Textures/VFX/NextGen/tex_vfx_noise_pack_a";
        public const string FlowPackBResourcePath = "Textures/VFX/NextGen/tex_vfx_noise_pack_b";

        private struct NozzleSpec
        {
            public readonly Vector3 NormalizedLocalPos;
            public readonly float RadiusFrac;
            public readonly float PlumeLengthScale;
            public readonly Vector3 LocalExhaustDir;
            public readonly float InnerRecessFrac;

            public NozzleSpec(
                float nx,
                float ny,
                float nz,
                float radiusFrac,
                float plumeLengthScale = 1.0f,
                Vector3? exhaustDir = null,
                float innerRecessFrac = 0f)
            {
                NormalizedLocalPos = new Vector3(nx, ny, nz);
                RadiusFrac = radiusFrac;
                PlumeLengthScale = plumeLengthScale;
                Vector3 d = exhaustDir.HasValue && exhaustDir.Value.sqrMagnitude > 0.001f
                    ? exhaustDir.Value.normalized
                    : Vector3.back;
                LocalExhaustDir = d;
                InnerRecessFrac = Mathf.Max(0f, innerRecessFrac);
            }
        }

        private struct NozzlePalette
        {
            public readonly JetPropulsionStyle Style;
            public readonly Color CoreHdr;
            public readonly Color OuterHdr;
            public readonly Color WakeHdr;
            public readonly Color MachHdr;
            public readonly Color SmokeMid;
            public readonly Color SmokeTip;
            public readonly Color LightColor;
            public readonly float FireRate;
            public readonly float SparkRate;
            public readonly float SmokeRate;
            public readonly float SmokeAlpha;

            public NozzlePalette(
                JetPropulsionStyle style,
                Color coreHdr,
                Color outerHdr,
                Color wakeHdr,
                Color machHdr,
                Color smokeMid,
                Color smokeTip,
                Color lightColor,
                float fireRate,
                float sparkRate,
                float smokeRate,
                float smokeAlpha)
            {
                Style = style;
                CoreHdr = coreHdr;
                OuterHdr = outerHdr;
                WakeHdr = wakeHdr;
                MachHdr = machHdr;
                SmokeMid = smokeMid;
                SmokeTip = smokeTip;
                LightColor = lightColor;
                FireRate = fireRate;
                SparkRate = sparkRate;
                SmokeRate = smokeRate;
                SmokeAlpha = smokeAlpha;
            }
        }

        private sealed class NozzleRuntime
        {
            public Transform Root;
            public Transform PlumeTr;
            public Transform CoreTr;
            public Transform HazeTr;
            public Transform IrisTr;
            public Material IrisMat;
            public Material PlumeMat;
            public Material CoreMat;
            public Material HazeMat;
            public float BaseRadius;
            public float BasePlumeLength;
            public float BaseRecessZ;
            public float PhaseSeed;
            public float BaseAlphaIris;
            public float BaseAlphaPlume;
            public float BaseAlphaCore;
            public float BaseAlphaHaze;
            public ParticleSystem FirePs;
            public ParticleSystem SparksPs;
            public ParticleSystem SmokePs;
            public float BaseFireRate;
            public float BaseSparkRate;
            public float BaseSmokeRate;
        }

        private static Shader _cachedShader;
        private static Shader _cachedParticleShader;
        private static Texture2D _sharedNoisePackA;
        private static Texture2D _sharedFlowPackB;
        private static Texture2D _sharedNoiseTex;
        private static Texture2D _sharedSoftDotTex;
        private static Texture2D _sharedFlameFlipbook;
        private static Texture2D _sharedSmokeFlipbook;
        private static Mesh _sharedIrisMesh;
        private static Mesh _sharedPlumeMesh;

        private readonly List<NozzleRuntime> _nozzles = new List<NozzleRuntime>(9);
        private readonly List<Material> _instanceMaterials = new List<Material>(64);
        private Light _rearGlowLight;
        private float _baseLightIntensity;
        private float _intensityMultiplier = 1.0f;
        private float _globalBaseIntensity = 1.0f;
        private float _throttle = 1.0f;
        private float _boostBlend;
        private bool _ldrSafeStage;
        private float _timeSeed;
        private JetPropulsionStyle _activeStyle;
        private bool _built;

        public int NozzleCount => _nozzles.Count;
        public bool IsBuilt => _built;
        public float IntensityMultiplier => _intensityMultiplier;
        public float CurrentThrottle => _throttle;
        public float CurrentBoostBlend => _boostBlend;
        public JetPropulsionStyle ActiveStyle => _activeStyle;

        public static JetPropulsionStyle ResolvePropulsionStyle(PlayableShipDefinition def)
        {
            if (def == null) return JetPropulsionStyle.IonCryoJet;
            string id = (def.ShipId ?? "").Trim().ToLowerInvariant();
            switch (id)
            {
                case PlayableShipCatalog.FalconShipId:
                case PlayableShipCatalog.SovereignShipId:
                    return JetPropulsionStyle.IonCryoJet;
                case "ship_anu_solar_interceptor":
                case "ship_anu_missile_cruiser":
                case "ship_anu_ziggurat_battlecruiser":
                    return JetPropulsionStyle.SolarPlasmaJet;
                case "ship_anu_astrolabe_frigate":
                case "ship_anu_railgun_destroyer":
                case "ship_anu_ark_planetary":
                    return JetPropulsionStyle.IonCryoJet;
                case "ship_archon_lightning_lance":
                    return JetPropulsionStyle.VoltaicStormJet;
                case "ship_archon_void_scythe":
                case "ship_archon_siege_dreadnought":
                case "ship_archon_singularity_leviathan":
                case "ship_archon_world_eater":
                    return JetPropulsionStyle.AbyssalVoidFlame;
                default:
                    return def.Faction == ShipFaction.ArchonArmada
                        ? JetPropulsionStyle.AbyssalVoidFlame
                        : JetPropulsionStyle.IonCryoJet;
            }
        }

        /// <summary>
        /// Anexa o rig de turbinas em qualquer nave instanciada via
        /// <see cref="PlayableShipVisualHelper.InstantiateFittedShip"/> (+Z = nariz, -Z = bocais, maxExt = targetRadius).
        /// </summary>
        public static HangarIdleJetTurbineController AttachToFittedShip(
            GameObject shipWrapper,
            PlayableShipDefinition def,
            float targetRadius,
            bool hologramDim = false,
            bool includePointLight = true,
            bool includeParticles = true,
            float globalIntensity = 1.0f,
            bool localSimSpace = false,
            bool ldrSafeStage = false)
        {
            if (shipWrapper == null) return null;
            def = def ?? PlayableShipCatalog.Get(PlayableShipCatalog.DefaultShipId);

            var existing = shipWrapper.transform.Find("HangarIdleJetTurbines");
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            var rootGo = new GameObject("HangarIdleJetTurbines");
            rootGo.transform.SetParent(shipWrapper.transform, false);
            rootGo.transform.localPosition = Vector3.zero;
            rootGo.transform.localRotation = Quaternion.identity;
            rootGo.transform.localScale = Vector3.one;

            var ctrl = rootGo.AddComponent<HangarIdleJetTurbineController>();
            NozzleSpec[] specs = ResolveNozzleSpecs(def.ShipId);
            NozzlePalette palette = ResolvePalette(def, hologramDim);
            float scale = Mathf.Max(0.35f, targetRadius);

            ctrl.Build(specs, palette, scale, Vector3.zero, hologramDim, includePointLight, includeParticles, globalIntensity, localSimSpace, ldrSafeStage);
            return ctrl;
        }

        /// <summary>
        /// Anexa o rig de turbinas no caça embutido <c>Hangar_Starfighter_14</c> de <c>hangar_360_interior.fbx</c>,
        /// usando as coordenadas e direção de exaustão exatas medidas diretamente na geometria dos 2 bocais gêmeos.
        /// </summary>
        public static HangarIdleJetTurbineController AttachToBuiltInStarfighter(
            Transform roomRoot,
            Transform starfighterTransform,
            PlayableShipDefinition def,
            bool includePointLight = true,
            bool includeParticles = true)
        {
            if (roomRoot == null || starfighterTransform == null) return null;
            def = def ?? PlayableShipCatalog.Get(PlayableShipCatalog.FalconShipId);

            var existing = roomRoot.Find("HangarIdleJetTurbines_BuiltInFalcon");
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            var renderers = starfighterTransform.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds localBounds = default;
            Matrix4x4 worldToRoom = roomRoot.worldToLocalMatrix;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 mToRoom = worldToRoom * r.transform.localToWorldMatrix;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = mToRoom.MultiplyPoint3x4(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz));
                    if (!hasBounds) { localBounds = new Bounds(p, Vector3.zero); hasBounds = true; }
                    else localBounds.Encapsulate(p);
                }
            }
            if (!hasBounds) return null;

            var rootGo = new GameObject("HangarIdleJetTurbines_BuiltInFalcon");
            rootGo.transform.SetParent(roomRoot, false);
            rootGo.transform.localPosition = localBounds.center;
            rootGo.transform.localRotation = Quaternion.identity;
            rootGo.transform.localScale = Vector3.one;

            float maxExt = Mathf.Max(localBounds.extents.x, Mathf.Max(localBounds.extents.y, localBounds.extents.z));
            if (maxExt < 0.25f) maxExt = 4.704f;

            var ctrl = rootGo.AddComponent<HangarIdleJetTurbineController>();
            NozzleSpec[] specs = ResolveNozzleSpecs(PlayableShipCatalog.FalconShipId);
            NozzlePalette palette = ResolvePalette(def, hologramDim: false);
            ctrl.Build(specs, palette, maxExt, Vector3.zero, hologramDim: false, includePointLight, includeParticles, 1.05f, localSimSpace: false, ldrSafeStage: false);
            return ctrl;
        }

        public void SetIdleIntensityMultiplier(float multiplier)
        {
            _intensityMultiplier = Mathf.Clamp(multiplier, 0f, 1.85f);
            if (_built) ApplyFrameVisuals(Application.isPlaying ? Time.unscaledTime : 0f);
        }

        public void SetThrottleAndBoost(float throttle, float boostBlend)
        {
            _throttle = Mathf.Clamp(throttle, 0f, 2.0f);
            _boostBlend = Mathf.Clamp01(boostBlend);
            if (_built) ApplyFrameVisuals(Application.isPlaying ? Time.unscaledTime : 0f);
        }

        private void Build(
            NozzleSpec[] specs,
            NozzlePalette palette,
            float fitRadius,
            Vector3 centerOffset,
            bool hologramDim,
            bool includePointLight,
            bool includeParticles,
            float globalIntensity,
            bool localSimSpace,
            bool ldrSafeStage)
        {
            EnsureSharedResources();
            _activeStyle = palette.Style;
            _globalBaseIntensity = Mathf.Clamp(globalIntensity, 0.1f, 2.0f);
            _ldrSafeStage = ldrSafeStage;
            _timeSeed = UnityEngine.Random.Range(0f, 50f);

            float dimFactor = hologramDim ? 0.34f : 1.0f;
            bool isJetLike = palette.Style == JetPropulsionStyle.AfterburnerJet
                             || palette.Style == JetPropulsionStyle.SolarPlasmaJet
                             || palette.Style == JetPropulsionStyle.AbyssalVoidFlame;

            Vector3 centroid = Vector3.zero;
            Vector3 avgExhaust = Vector3.zero;

            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                Vector3 localPos = centerOffset + s.NormalizedLocalPos * fitRadius;
                centroid += localPos;
                avgExhaust += s.LocalExhaustDir;

                float nozzleRadius = Mathf.Max(0.018f, s.RadiusFrac * fitRadius);
                float recessZ = s.InnerRecessFrac * fitRadius;
                float plumeLength = nozzleRadius * (isJetLike ? 5.9f : 5.2f) * s.PlumeLengthScale;
                float seed = _timeSeed + i * 1.91f;

                var nozzleGo = new GameObject($"IdleNozzle_{i}");
                nozzleGo.transform.SetParent(transform, false);
                nozzleGo.transform.localPosition = localPos;
                // Alinha -Z local do bocal exatamente ao vetor de exaustão real da nave (+Z local entra fundo no bocal metálico).
                nozzleGo.transform.localRotation = Quaternion.FromToRotation(Vector3.back, s.LocalExhaustDir);

                // 1) Cavidade interna giratória recuada no fundo do bocal metálico (local +Z)
                var irisGo = new GameObject("TurbineIrisDisc");
                irisGo.transform.SetParent(nozzleGo.transform, false);
                irisGo.transform.localPosition = new Vector3(0f, 0f, recessZ);
                irisGo.transform.localScale = new Vector3(0.98f * nozzleRadius, 0.98f * nozzleRadius, 1f);
                var irisMat = CreateLayerMaterial(0f, palette, seed, 0.78f * dimFactor, 0.92f * dimFactor,
                    spinSpeed: (isJetLike ? 5.2f : 4.2f) + (i % 2) * 0.9f, bladeCount: 14f, machCount: 2.0f, fresnel: 1.45f);
                AttachMeshRenderer(irisGo, _sharedIrisMesh, irisMat);

                // 2) Pluma principal De Laval iniciando dentro da garganta com diamantes de choque Mach
                var plumeGo = new GameObject("IdleJetPlume");
                plumeGo.transform.SetParent(nozzleGo.transform, false);
                plumeGo.transform.localPosition = new Vector3(0f, 0f, recessZ * 0.92f);
                plumeGo.transform.localScale = new Vector3(0.92f * nozzleRadius, 0.92f * nozzleRadius, plumeLength + recessZ * 0.92f);
                var plumeMat = CreateLayerMaterial(1f, palette, seed + 0.4f, 0.74f * dimFactor, 0.56f * dimFactor,
                    spinSpeed: (isJetLike ? 3.85f : 3.2f) + (i % 3) * 0.35f, bladeCount: 10f, machCount: isJetLike ? 3.2f : 2.6f, fresnel: 2.05f);
                AttachMeshRenderer(plumeGo, _sharedPlumeMesh, plumeMat);

                // 3) Núcleo interno focado profundamente na garganta da turbina
                var coreGo = new GameObject("InnerPilotCore");
                coreGo.transform.SetParent(nozzleGo.transform, false);
                coreGo.transform.localPosition = new Vector3(0f, 0f, recessZ * 0.96f);
                coreGo.transform.localScale = new Vector3(0.42f * nozzleRadius, 0.42f * nozzleRadius, 0.56f * (plumeLength + recessZ * 0.96f));
                var coreMat = CreateLayerMaterial(1f, palette, seed + 1.1f, 0.86f * dimFactor, 0.68f * dimFactor,
                    spinSpeed: 5.1f, bladeCount: 10f, machCount: 3.6f, fresnel: 1.60f);
                AttachMeshRenderer(coreGo, _sharedPlumeMesh, coreMat);

                // 4) Envelope translúcido e justo de cintilação térmica / refração (heat haze)
                var hazeGo = new GameObject("HeatHazeEnvelope");
                hazeGo.transform.SetParent(nozzleGo.transform, false);
                hazeGo.transform.localPosition = new Vector3(0f, 0f, recessZ * 0.45f);
                hazeGo.transform.localScale = new Vector3(1.04f * nozzleRadius, 1.04f * nozzleRadius, 1.18f * plumeLength);
                var hazeMat = CreateLayerMaterial(2f, palette, seed + 2.3f, 0.52f * dimFactor, 0.24f * dimFactor,
                    spinSpeed: 2.15f, bladeCount: 6f, machCount: 2.0f, fresnel: 1.95f);
                AttachMeshRenderer(hazeGo, _sharedPlumeMesh, hazeMat);

                // 5) 3 Sistemas de Partículas AAA (Chama orgânica 4×4 + Faíscas incandescentes + Fumaça/Vapor térmico)
                ParticleSystem firePs = null;
                ParticleSystem sparksPs = null;
                ParticleSystem smokePs = null;
                if (includeParticles && !hologramDim)
                {
                    float simScale = localSimSpace ? 0.78f : 1.0f;
                    firePs = CreateJetFirePs(nozzleGo.transform, nozzleRadius, recessZ, palette, palette.FireRate * simScale, localSimSpace);
                    sparksPs = CreateJetEmbersPs(nozzleGo.transform, nozzleRadius, recessZ, palette, palette.SparkRate * simScale, localSimSpace);
                    smokePs = CreateJetSmokePs(nozzleGo.transform, nozzleRadius, recessZ, palette, palette.SmokeRate * simScale, localSimSpace);
                }

                _nozzles.Add(new NozzleRuntime
                {
                    Root = nozzleGo.transform,
                    IrisTr = irisGo.transform,
                    PlumeTr = plumeGo.transform,
                    CoreTr = coreGo.transform,
                    HazeTr = hazeGo.transform,
                    IrisMat = irisMat,
                    PlumeMat = plumeMat,
                    CoreMat = coreMat,
                    HazeMat = hazeMat,
                    BaseRadius = nozzleRadius,
                    BasePlumeLength = plumeLength,
                    BaseRecessZ = recessZ,
                    PhaseSeed = seed,
                    BaseAlphaIris = 0.92f * dimFactor,
                    BaseAlphaPlume = 0.56f * dimFactor,
                    BaseAlphaCore = 0.68f * dimFactor,
                    BaseAlphaHaze = 0.24f * dimFactor,
                    FirePs = firePs,
                    SparksPs = sparksPs,
                    SmokePs = smokePs,
                    BaseFireRate = hologramDim ? 0f : palette.FireRate * (localSimSpace ? 0.78f : 1.0f),
                    BaseSparkRate = hologramDim ? 0f : palette.SparkRate * (localSimSpace ? 0.78f : 1.0f),
                    BaseSmokeRate = hologramDim ? 0f : palette.SmokeRate * (localSimSpace ? 0.78f : 1.0f)
                });
            }

            if (includePointLight && specs.Length > 0)
            {
                centroid /= specs.Length;
                avgExhaust = avgExhaust.sqrMagnitude > 0.001f ? avgExhaust.normalized : Vector3.back;
                var lightGo = new GameObject("RearTurbineGlowLight");
                lightGo.transform.SetParent(transform, false);
                lightGo.transform.localPosition = centroid + avgExhaust * (0.26f * fitRadius) + new Vector3(0f, -0.04f * fitRadius, 0f);
                _rearGlowLight = lightGo.AddComponent<Light>();
                _rearGlowLight.type = LightType.Point;
                _rearGlowLight.color = palette.LightColor;
                _rearGlowLight.range = Mathf.Clamp(fitRadius * 2.65f, 4.0f, 14.0f);
                _baseLightIntensity = (hologramDim ? 0.45f : 1.15f) * _globalBaseIntensity;
                _rearGlowLight.intensity = _baseLightIntensity;
                _rearGlowLight.shadows = LightShadows.None;
            }

            _built = true;
            ApplyFrameVisuals(Application.isPlaying ? Time.unscaledTime : 0f);
        }

        private void Update()
        {
            if (!_built) return;
            ApplyFrameVisuals(Time.unscaledTime);
        }

        private void ApplyFrameVisuals(float t)
        {
            float m = _intensityMultiplier * _globalBaseIntensity;
            bool visible = m > 0.02f;
            float throttleLen = Mathf.Lerp(0.62f, 1.0f, Mathf.Clamp01(_throttle))
                                + Mathf.Max(0f, _throttle - 1.0f) * 0.36f
                                + _boostBlend * 0.28f;
            float boostGlow = 1.0f + _boostBlend * 0.30f;
            float psThrottle = Mathf.Clamp01(_throttle);

            float sumBreath = 0f;
            for (int i = 0; i < _nozzles.Count; i++)
            {
                var n = _nozzles[i];
                if (n.Root != null && n.Root.gameObject.activeSelf != visible)
                    n.Root.gameObject.SetActive(visible);
                if (!visible) continue;

                float pt = t + n.PhaseSeed;
                // Respiração realista multi-harmônica de pós-combustor / turbina a jato
                float breath = 0.89f
                               + Mathf.Sin(pt * 4.2f) * 0.085f
                               + Mathf.Sin(pt * 14.8f + 0.8f) * 0.055f
                               + Mathf.Sin(pt * 33.5f + 1.9f) * 0.032f;
                float lenPulse = 0.90f + Mathf.Sin(pt * 6.4f) * 0.13f + Mathf.Sin(pt * 24.0f) * 0.055f;
                float intensityLen = Mathf.Lerp(0.45f, 1.0f, Mathf.Clamp01(m)) * throttleLen;
                sumBreath += breath;

                if (n.IrisTr != null)
                {
                    float isc = n.BaseRadius * (0.98f + (breath - 0.89f) * 0.05f);
                    n.IrisTr.localScale = new Vector3(isc, isc, 1f);
                }
                if (n.PlumeTr != null)
                {
                    float r = n.BaseRadius * (0.88f + 0.045f * breath + _boostBlend * 0.06f);
                    n.PlumeTr.localScale = new Vector3(r, r, (n.BasePlumeLength + n.BaseRecessZ * 0.92f) * lenPulse * intensityLen);
                }
                if (n.CoreTr != null)
                {
                    float r = n.BaseRadius * (0.39f + 0.035f * breath + _boostBlend * 0.05f);
                    n.CoreTr.localScale = new Vector3(r, r, 0.56f * (n.BasePlumeLength + n.BaseRecessZ * 0.96f) * lenPulse * intensityLen);
                }
                if (n.HazeTr != null)
                {
                    float r = n.BaseRadius * (1.01f + 0.040f * breath + _boostBlend * 0.08f);
                    n.HazeTr.localScale = new Vector3(r, r, 1.18f * n.BasePlumeLength * (0.94f + 0.09f * lenPulse) * intensityLen);
                }

                float scaleM = Mathf.Clamp(m, 0f, 1.85f);
                float drive = scaleM * boostGlow;
                SetMatFrameParams(n.IrisMat, n.BaseAlphaIris * Mathf.Clamp01(scaleM * 1.15f), 0.78f * breath * drive, _throttle, _boostBlend);
                SetMatFrameParams(n.PlumeMat, n.BaseAlphaPlume * scaleM, 0.74f * breath * drive, _throttle, _boostBlend);
                SetMatFrameParams(n.CoreMat, n.BaseAlphaCore * scaleM, 0.86f * breath * drive, _throttle, _boostBlend);
                SetMatFrameParams(n.HazeMat, n.BaseAlphaHaze * scaleM, 0.52f * breath * drive, _throttle, _boostBlend);

                if (n.FirePs != null)
                {
                    var em = n.FirePs.emission;
                    em.rateOverTime = n.BaseFireRate * Mathf.Clamp01(scaleM) * Mathf.Lerp(0.35f, 1.0f, psThrottle) * (1.0f + _boostBlend * 0.65f);
                }
                if (n.SparksPs != null)
                {
                    var em = n.SparksPs.emission;
                    em.rateOverTime = n.BaseSparkRate * Mathf.Clamp01(scaleM) * Mathf.Lerp(0.25f, 1.0f, psThrottle) * (1.0f + _boostBlend * 0.85f);
                }
                if (n.SmokePs != null)
                {
                    var em = n.SmokePs.emission;
                    em.rateOverTime = n.BaseSmokeRate * Mathf.Clamp01(scaleM) * Mathf.Lerp(0.45f, 1.0f, psThrottle) * (1.0f + _boostBlend * 0.35f);
                }
            }

            if (_rearGlowLight != null)
            {
                _rearGlowLight.enabled = visible;
                if (visible && _nozzles.Count > 0)
                {
                    float avg = sumBreath / _nozzles.Count;
                    float lightPulseMult = Mathf.Clamp(_intensityMultiplier * avg * (1.0f + _boostBlend * 0.25f), 0f, 1.45f);
                    _rearGlowLight.intensity = _baseLightIntensity * lightPulseMult;
                }
            }
        }

        private static void SetMatFrameParams(Material mat, float alpha, float intensity, float throttle, float boostBlend)
        {
            if (mat == null) return;
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
            if (mat.HasProperty("_IdleIntensity")) mat.SetFloat("_IdleIntensity", intensity);
            if (mat.HasProperty("_Throttle")) mat.SetFloat("_Throttle", throttle);
            if (mat.HasProperty("_BoostBlend")) mat.SetFloat("_BoostBlend", boostBlend);
        }

        private Material CreateLayerMaterial(
            float layerMode, NozzlePalette palette, float seed,
            float intensity, float alpha, float spinSpeed, float bladeCount, float machCount, float fresnel)
        {
            Material mat;
            if (_cachedShader != null && _cachedShader.isSupported)
            {
                mat = new Material(_cachedShader) { name = $"Mat_HangarJetIdle_M{layerMode:0}" };
                bool hasRealNoise = _sharedNoisePackA != null;
                Texture2D primaryNoise = hasRealNoise ? _sharedNoisePackA : _sharedNoiseTex;
                Texture2D flowTex = _sharedFlowPackB != null ? _sharedFlowPackB : primaryNoise;
                if (primaryNoise != null && mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", primaryNoise);
                if (flowTex != null && mat.HasProperty("_FlowTex")) mat.SetTexture("_FlowTex", flowTex);
                if (mat.HasProperty("_HasNoiseTex")) mat.SetFloat("_HasNoiseTex", hasRealNoise ? 1.0f : 0.0f);
                mat.SetColor("_CoreColor", palette.CoreHdr);
                mat.SetColor("_OuterColor", palette.OuterHdr);
                mat.SetColor("_WakeColor", palette.WakeHdr);
                mat.SetColor("_MachColor", palette.MachHdr);
                mat.SetFloat("_LayerMode", layerMode);
                mat.SetFloat("_FlameStyle", (float)palette.Style);
                mat.SetFloat("_IdleIntensity", intensity);
                mat.SetFloat("_SpinSpeed", spinSpeed);
                mat.SetFloat("_BladeCount", bladeCount);
                mat.SetFloat("_MachCount", machCount);
                mat.SetFloat("_FresnelPower", fresnel);
                mat.SetFloat("_Alpha", alpha);
                mat.SetFloat("_Seed", seed);
                if (mat.HasProperty("_RecessDepth")) mat.SetFloat("_RecessDepth", 0.42f);
                if (mat.HasProperty("_DepthFadeDistance")) mat.SetFloat("_DepthFadeDistance", 0.18f);
                if (mat.HasProperty("_ToneMapRollOff")) mat.SetFloat("_ToneMapRollOff", _ldrSafeStage ? 0.90f : 0.18f);
                if (mat.HasProperty("_RefractEnabled")) mat.SetFloat("_RefractEnabled", _ldrSafeStage ? 0.0f : 1.0f);
                if (mat.HasProperty("_RefractStrength")) mat.SetFloat("_RefractStrength", 0.005f);
                if (mat.HasProperty("_Throttle")) mat.SetFloat("_Throttle", _throttle);
                if (mat.HasProperty("_BoostBlend")) mat.SetFloat("_BoostBlend", _boostBlend);
                bool isIris = layerMode < 0.5f;
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(isIris ? BlendMode.OneMinusSrcAlpha : BlendMode.One));
                mat.renderQueue = (int)RenderQueue.Transparent + (isIris ? 16 : (layerMode < 1.5f ? 19 : 21));
            }
            else
            {
                Shader fb = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                mat = new Material(fb) { name = $"Mat_HangarJetIdleFallback_M{layerMode:0}" };
                Color c = new Color(palette.LightColor.r, palette.LightColor.g, palette.LightColor.b, Mathf.Clamp01(alpha * 0.65f));
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
                if (mat.HasProperty("_MainTex") && _sharedSoftDotTex != null) mat.SetTexture("_MainTex", _sharedSoftDotTex);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)RenderQueue.Transparent + 18;
            }
            _instanceMaterials.Add(mat);
            return mat;
        }

        private Material CreateParticleMaterial(float mode, Texture2D map, Color coreHdr, Color midHdr, Color tipHdr, float intensity, float alpha, bool additive)
        {
            Material mat;
            if (_cachedParticleShader != null && _cachedParticleShader.isSupported)
            {
                mat = new Material(_cachedParticleShader) { name = $"Mat_HangarJetPs_M{mode:0}" };
                if (map != null) mat.SetTexture("_BaseMap", map);
                mat.SetVector("_FlipbookGrid", mode < 1.5f ? new Vector4(4f, 4f, 0f, 0f) : new Vector4(1f, 1f, 0f, 0f));
                mat.SetColor("_CoreColor", coreHdr);
                mat.SetColor("_MidColor", midHdr);
                mat.SetColor("_TipColor", tipHdr);
                mat.SetFloat("_Mode", mode);
                mat.SetFloat("_Intensity", intensity);
                mat.SetFloat("_Alpha", alpha);
                mat.SetFloat("_FlickerStrength", mode < 0.5f ? 0.28f : 0.16f);
                mat.SetFloat("_FlickerSpeed", mode < 0.5f ? 28.0f : 18.0f);
                if (mat.HasProperty("_DepthFadeDistance")) mat.SetFloat("_DepthFadeDistance", 0.18f);
                if (mat.HasProperty("_ToneMapRollOff")) mat.SetFloat("_ToneMapRollOff", _ldrSafeStage ? 0.90f : 0.18f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                mat.renderQueue = (int)RenderQueue.Transparent + (mode < 0.5f ? 24 : (mode < 1.5f ? 22 : 26));
            }
            else
            {
                Shader fb = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                mat = new Material(fb) { name = $"Mat_HangarJetPsFallback_M{mode:0}" };
                Texture2D useTex = map ?? _sharedSoftDotTex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", useTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", useTex);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", midHdr);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)RenderQueue.Transparent + 23;
            }
            _instanceMaterials.Add(mat);
            return mat;
        }

        private static void AttachMeshRenderer(GameObject go, Mesh mesh, Material mat)
        {
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private ParticleSystem CreateJetFirePs(Transform parent, float nozzleRadius, float recessZ, NozzlePalette palette, float rate, bool localSimSpace)
        {
            var go = new GameObject("IdleJetFirePs");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, recessZ * 0.72f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // Cone +Z aponta para -Z traseiro!

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = localSimSpace ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.44f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f + nozzleRadius * 3.1f, 3.8f + nozzleRadius * 4.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.38f * nozzleRadius, 0.68f * nozzleRadius);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.32f, 0.32f);
            main.gravityModifier = -0.055f; // Leve empuxo térmico ascendente nas línguas de fogo
            main.maxParticles = 26;
            main.startColor = Color.white; // Rampa térmica real HDR vive no shader!

            var em = ps.emission;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 4.5f;
            sh.radius = 0.28f * nozzleRadius;

            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = 4;
            tsa.numTilesY = 4;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f)));
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
            tsa.cycleCount = 1;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(0.22f, 0.92f), new Keyframe(1f, 0.18f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.95f, 0.92f, 0.90f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.92f, 0.14f), new GradientAlphaKey(0.55f, 0.56f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = CreateParticleMaterial(
                mode: 0f,
                map: _sharedFlameFlipbook,
                coreHdr: palette.CoreHdr,
                midHdr: palette.OuterHdr,
                tipHdr: palette.WakeHdr,
                intensity: 0.78f,
                alpha: 0.50f,
                additive: true);
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateJetEmbersPs(Transform parent, float nozzleRadius, float recessZ, NozzlePalette palette, float rate, bool localSimSpace)
        {
            var go = new GameObject("IdleJetEmbersPs");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, recessZ * 0.65f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = localSimSpace ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.68f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.4f + nozzleRadius * 3.8f, 7.2f + nozzleRadius * 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Max(0.018f, 0.065f * nozzleRadius), Mathf.Max(0.042f, 0.125f * nozzleRadius));
            main.gravityModifier = -0.065f;
            main.maxParticles = 24;
            main.startColor = Color.white;

            var em = ps.emission;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 7.5f;
            sh.radius = 0.34f * nozzleRadius;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1.0f), new Keyframe(0.55f, 0.72f), new Keyframe(1f, 0f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(palette.LightColor, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.75f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = CreateParticleMaterial(
                mode: 2f,
                map: _sharedSoftDotTex,
                coreHdr: palette.CoreHdr,
                midHdr: palette.OuterHdr,
                tipHdr: palette.WakeHdr,
                intensity: 1.15f,
                alpha: 0.84f,
                additive: true);
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.036f;
            psr.lengthScale = 2.4f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateJetSmokePs(Transform parent, float nozzleRadius, float recessZ, NozzlePalette palette, float rate, bool localSimSpace)
        {
            var go = new GameObject("IdleJetSmokePs");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.22f * nozzleRadius);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = localSimSpace ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.62f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f + nozzleRadius * 1.45f, 2.3f + nozzleRadius * 2.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.58f * nozzleRadius, 1.05f * nozzleRadius);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.08f; // Vapor/fumaça quente sobe suavemente
            main.maxParticles = 18;
            main.startColor = Color.white;

            var em = ps.emission;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 10.5f;
            sh.radius = 0.42f * nozzleRadius;

            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = 4;
            tsa.numTilesY = 4;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f)));
            tsa.cycleCount = 1;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(0.40f, 1.25f), new Keyframe(1f, 2.05f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.88f, 0.88f, 0.90f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.68f, 0.20f), new GradientAlphaKey(0.32f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = CreateParticleMaterial(
                mode: 1f,
                map: _sharedSmokeFlipbook,
                coreHdr: palette.OuterHdr * 0.45f,
                midHdr: palette.SmokeMid,
                tipHdr: palette.SmokeTip,
                intensity: 1.0f,
                alpha: palette.SmokeAlpha,
                additive: false);
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _instanceMaterials.Count; i++)
            {
                if (_instanceMaterials[i] == null) continue;
                if (Application.isPlaying) Destroy(_instanceMaterials[i]);
                else DestroyImmediate(_instanceMaterials[i]);
            }
            _instanceMaterials.Clear();
        }

        private static NozzleSpec[] ResolveNozzleSpecs(string shipId)
        {
            string id = (shipId ?? "").Trim().ToLowerInvariant();
            if (id == "ship_cosmic_base" || id == "anu-00") id = PlayableShipCatalog.SovereignShipId;
            else if (id == "hangar_starfighter_light" || id == "xf-01") id = PlayableShipCatalog.FalconShipId;
            else if (id == "ship_vyper_t1" || id == "ship_interceptor_t1" || id == "ship_interceptor_upg") id = "ship_anu_solar_interceptor";
            else if (id == "ship_titan_mk2" || id == "ship_bomber_t1" || id == "ship_bomber_upg") id = "ship_anu_missile_cruiser";
            else if (id == "ship_artillery_t1" || id == "ship_artillery_upg") id = "ship_anu_railgun_destroyer";

            switch (id)
            {
                case PlayableShipCatalog.SovereignShipId: // ANU-00 (4 turbinas exatas medidas no Blender 4.0.2, recuadas nas cavidades)
                    return new[]
                    {
                        new NozzleSpec( 0.0003f,  0.1788f, -0.9732f, 0.0600f, 1.08f, null, 0.0500f), // Center_Upper (prof. 0.0590, floorR 0.0610, innerLipR 0.0840)
                        new NozzleSpec(-0.0009f, -0.0432f, -0.9723f, 0.0470f, 0.94f, null, 0.0390f), // Center_Lower (prof. 0.0458, floorR 0.0490, innerLipR 0.0650)
                        new NozzleSpec(-0.3856f, -0.0194f, -0.8196f, 0.0630f, 1.00f, null, 0.0560f), // Port_Wing (prof. 0.0670, floorR 0.0690, innerLipR 0.0840)
                        new NozzleSpec( 0.3855f, -0.0204f, -0.8193f, 0.0610f, 1.00f, null, 0.0560f)  // Stbd_Wing (prof. 0.0669, floorR 0.0630, innerLipR 0.0845)
                    };
                case PlayableShipCatalog.FalconShipId: // XF-01 (2 bocais gêmeos convergentes medidos via BVH no Blender 4.0.2, yaw 17.24°)
                {
                    Vector3 falconExh = new Vector3(-0.2963f, 0f, -0.9551f).normalized;
                    return new[]
                    {
                        new NozzleSpec(-0.0005f,  0.0622f, -0.8841f, 0.045f, 1.18f, falconExh, 0.078f), // East_Main (prof. 0.0926, floorMed 0.0484, innerLipMed 0.0580)
                        new NozzleSpec(-0.4052f,  0.0631f, -0.7607f, 0.045f, 1.18f, falconExh, 0.078f)  // West_Main (prof. 0.0952, floorMed 0.0480, innerLipMed 0.0597)
                    };
                }
                case "ship_anu_solar_interceptor": // ANU-F1 (3 bocais exatos verificados no Blender 4.0.2)
                    return new[]
                    {
                        new NozzleSpec( 0.0000f, -0.0376f, -0.9661f, 0.0460f, 1.18f, null, 0.0100f), // Center_Main
                        new NozzleSpec(-0.1902f, -0.0833f, -0.9655f, 0.0430f, 1.04f, null, 0.0100f), // Port_Main
                        new NozzleSpec( 0.1902f, -0.0833f, -0.9655f, 0.0430f, 1.04f, null, 0.0100f)  // Stbd_Main
                    };
                case "ship_anu_astrolabe_frigate": // ANU-S2 (4 bocais exatos verificados no Blender 4.0.2)
                    return new[]
                    {
                        new NozzleSpec(-0.1630f, -0.0860f, -0.8758f, 0.0380f, 0.94f, null, 0.0060f), // Port_Upper
                        new NozzleSpec( 0.1630f, -0.0860f, -0.8758f, 0.0380f, 0.94f, null, 0.0060f), // Stbd_Upper
                        new NozzleSpec(-0.1630f, -0.2060f, -0.8816f, 0.0420f, 1.06f, null, 0.0055f), // Port_Lower
                        new NozzleSpec( 0.1630f, -0.2060f, -0.8816f, 0.0420f, 1.06f, null, 0.0055f)  // Stbd_Lower
                    };
                case "ship_anu_railgun_destroyer": // ANU-R3 (4 bocais 2x2 fechados verificados no Blender 4.0.2)
                    return new[]
                    {
                        new NozzleSpec(-0.1150f, -0.0100f, -0.9864f, 0.0420f, 1.08f, null, 0.0240f), // Port_Upper
                        new NozzleSpec( 0.1150f, -0.0100f, -0.9864f, 0.0420f, 1.08f, null, 0.0240f), // Stbd_Upper
                        new NozzleSpec(-0.1150f, -0.1180f, -0.9864f, 0.0420f, 1.08f, null, 0.0120f), // Port_Lower
                        new NozzleSpec( 0.1150f, -0.1180f, -0.9864f, 0.0420f, 1.08f, null, 0.0120f)  // Stbd_Lower
                    };
                case "ship_anu_missile_cruiser": // ANU-M3 (7 bocais exatos verificados no Blender 4.0.2)
                    return new[]
                    {
                        new NozzleSpec( 0.0000f, -0.0780f, -0.9860f, 0.0520f, 1.18f, null, 0.0100f), // Center_Main
                        new NozzleSpec(-0.1420f, -0.0180f, -0.9562f, 0.0380f, 1.02f, null, 0.0065f), // Port_Upper
                        new NozzleSpec( 0.1420f, -0.0180f, -0.9562f, 0.0380f, 1.02f, null, 0.0065f), // Stbd_Upper
                        new NozzleSpec(-0.1420f, -0.1550f, -0.9180f, 0.0420f, 1.00f, null, 0.0060f), // Port_Lower
                        new NozzleSpec( 0.1420f, -0.1550f, -0.9180f, 0.0420f, 1.00f, null, 0.0060f), // Stbd_Lower
                        new NozzleSpec(-0.2420f, -0.0840f, -0.9026f, 0.0220f, 0.84f, null, 0.0140f), // Port_Outer vernier
                        new NozzleSpec( 0.2420f, -0.0840f, -0.9026f, 0.0220f, 0.84f, null, 0.0140f)  // Stbd_Outer vernier
                    };
                case "ship_anu_ziggurat_battlecruiser": // ANU-Z4 (6 bocais exatos verificados no Blender 4.0.2)
                    return new[]
                    {
                        new NozzleSpec(-0.0880f,  0.0600f, -0.9871f, 0.0460f, 1.08f, null, 0.0060f), // Port_Upper
                        new NozzleSpec( 0.0880f,  0.0600f, -0.9871f, 0.0460f, 1.08f, null, 0.0060f), // Stbd_Upper
                        new NozzleSpec(-0.0880f, -0.1060f, -0.9657f, 0.0470f, 1.12f, null, 0.0070f), // Port_Lower
                        new NozzleSpec( 0.0880f, -0.1060f, -0.9657f, 0.0470f, 1.12f, null, 0.0070f), // Stbd_Lower
                        new NozzleSpec(-0.2050f, -0.0220f, -0.9209f, 0.0360f, 0.94f, null, 0.0065f), // Port_Flank vernier
                        new NozzleSpec( 0.2050f, -0.0220f, -0.9209f, 0.0360f, 0.94f, null, 0.0065f)  // Stbd_Flank vernier
                    };
                case "ship_anu_ark_planetary": // ANU-X5 Arca Planetaria (8 bocais exatos medidos via Blender 4.0.2; RadiusFrac = innerLipR * 0.94, InnerRecessFrac = plugDepth * 0.52)
                    return new[]
                    {
                        new NozzleSpec(-0.13182f, -0.01513f, -0.97417f, 0.0335f, 1.14f, Vector3.back, 0.0034f), // Port_Upper_Inner
                        new NozzleSpec( 0.13190f, -0.01523f, -0.97416f, 0.0334f, 1.14f, Vector3.back, 0.0035f), // Stbd_Upper_Inner
                        new NozzleSpec(-0.26089f, -0.05243f, -0.95023f, 0.0296f, 1.04f, Vector3.back, 0.0045f), // Port_Upper_Outer
                        new NozzleSpec( 0.26106f, -0.05270f, -0.95027f, 0.0296f, 1.04f, Vector3.back, 0.0044f), // Stbd_Upper_Outer
                        new NozzleSpec(-0.13110f, -0.17795f, -0.96060f, 0.0332f, 1.10f, Vector3.back, 0.0029f), // Port_Lower_Inner
                        new NozzleSpec( 0.13124f, -0.17804f, -0.96065f, 0.0332f, 1.10f, Vector3.back, 0.0029f), // Stbd_Lower_Inner
                        new NozzleSpec(-0.25917f, -0.18300f, -0.94696f, 0.0266f, 0.96f, Vector3.back, 0.0032f), // Port_Lower_Outer
                        new NozzleSpec( 0.25906f, -0.18282f, -0.94697f, 0.0265f, 0.96f, Vector3.back, 0.0032f)  // Stbd_Lower_Outer
                    };
                case "ship_archon_void_scythe": // ARC-F1 (2 bocais exatos verificados no Blender 4.0.2)
                    return new[]
                    {
                        new NozzleSpec(-0.1800f, -0.0850f, -0.7631f, 0.0480f, 1.14f, null, 0.0040f), // Port_Main
                        new NozzleSpec( 0.1800f, -0.0850f, -0.7631f, 0.0480f, 1.14f, null, 0.0040f)  // Stbd_Main
                    };
                case "ship_archon_lightning_lance": // ARC-T2 (5 bocais exatos verificados no Blender 4.0.2)
                    return new[]
                    {
                        new NozzleSpec( 0.0000f, -0.0051f, -0.9871f, 0.0480f, 1.16f, null, 0.0050f), // Center_Main
                        new NozzleSpec(-0.1750f, -0.0150f, -0.9439f, 0.0385f, 0.98f, null, 0.0045f), // Port_Mid
                        new NozzleSpec( 0.1750f, -0.0150f, -0.9439f, 0.0385f, 0.98f, null, 0.0045f), // Stbd_Mid
                        new NozzleSpec(-0.1225f, -0.1288f, -0.9209f, 0.0400f, 1.02f, null, 0.0045f), // Port_Lower
                        new NozzleSpec( 0.1225f, -0.1288f, -0.9209f, 0.0400f, 1.02f, null, 0.0045f)  // Stbd_Lower
                    };
                case "ship_archon_siege_dreadnought": // ARC-D4 (6 bocais exatos verificados no Blender 4.0.2)
                    return new[]
                    {
                        new NozzleSpec( 0.0000f,  0.0900f, -0.9631f, 0.0370f, 1.00f, null, 0.0050f), // Top_Center
                        new NozzleSpec(-0.1180f, -0.0180f, -0.9469f, 0.0410f, 1.06f, null, 0.0060f), // Port_Mid
                        new NozzleSpec( 0.1180f, -0.0180f, -0.9469f, 0.0410f, 1.06f, null, 0.0060f), // Stbd_Mid
                        new NozzleSpec( 0.0000f, -0.0820f, -0.9613f, 0.0320f, 0.96f, null, 0.0045f), // Center_Core
                        new NozzleSpec(-0.0768f, -0.1808f, -0.9464f, 0.0300f, 0.94f, null, 0.0060f), // Port_Lower
                        new NozzleSpec( 0.0768f, -0.1808f, -0.9464f, 0.0300f, 0.94f, null, 0.0060f)  // Stbd_Lower
                    };
                case "ship_archon_singularity_leviathan": // ARC-L4 (4 bocais exatos verificados no Blender 4.0.2)
                    return new[]
                    {
                        new NozzleSpec( 0.0000f,  0.0542f, -0.9771f, 0.0360f, 1.06f, null, 0.0040f), // Top_Center
                        new NozzleSpec(-0.1107f, -0.0485f, -0.9784f, 0.0370f, 1.08f, null, 0.0050f), // Port_Mid
                        new NozzleSpec( 0.1107f, -0.0485f, -0.9784f, 0.0370f, 1.08f, null, 0.0050f), // Stbd_Mid
                        new NozzleSpec( 0.0000f, -0.1822f, -0.9771f, 0.0360f, 1.00f, null, 0.0040f)  // Bot_Center
                    };
                case "ship_archon_world_eater": // ARC-X5 (9 bocais exatos verificados no Blender 4.0.2)
                    return new[]
                    {
                        new NozzleSpec( 0.0000f, -0.0050f, -0.8497f, 0.0600f, 1.24f, null, 0.0060f), // Center_Core
                        new NozzleSpec( 0.0000f,  0.1680f, -0.8781f, 0.0400f, 1.02f, null, 0.0050f), // North
                        new NozzleSpec( 0.0000f, -0.2050f, -0.8977f, 0.0420f, 1.02f, null, 0.0085f), // South
                        new NozzleSpec(-0.1780f, -0.0240f, -0.8800f, 0.0420f, 1.04f, null, 0.0050f), // West
                        new NozzleSpec( 0.1780f, -0.0240f, -0.8800f, 0.0420f, 1.04f, null, 0.0050f), // East
                        new NozzleSpec(-0.1220f,  0.1140f, -0.8773f, 0.0320f, 0.90f, null, 0.0060f), // NW vernier
                        new NozzleSpec( 0.1220f,  0.1140f, -0.8773f, 0.0320f, 0.90f, null, 0.0060f), // NE vernier
                        new NozzleSpec(-0.1297f, -0.1340f, -0.8826f, 0.0320f, 0.90f, null, 0.0070f), // SW vernier
                        new NozzleSpec( 0.1297f, -0.1340f, -0.8826f, 0.0320f, 0.90f, null, 0.0070f)  // SE vernier
                    };
                default:
                    return new[]
                    {
                        new NozzleSpec(-0.180f, 0.000f, -0.920f, 0.052f, 1.00f, null, 0.0080f),
                        new NozzleSpec( 0.180f, 0.000f, -0.920f, 0.052f, 1.00f, null, 0.0080f)
                    };
            }
        }

        private static NozzlePalette ResolvePalette(PlayableShipDefinition def, bool hologramDim)
        {
            if (hologramDim)
            {
                return new NozzlePalette(
                    JetPropulsionStyle.IonCryoJet,
                    coreHdr: new Color(0.28f, 1.12f, 2.15f, 1f),
                    outerHdr: new Color(0.04f, 0.55f, 1.55f, 1f),
                    wakeHdr: new Color(0.02f, 0.18f, 0.90f, 1f),
                    machHdr: new Color(0.22f, 1.28f, 2.25f, 1f),
                    smokeMid: new Color(0.18f, 0.34f, 0.52f, 1f),
                    smokeTip: new Color(0.06f, 0.10f, 0.18f, 1f),
                    lightColor: new Color(0.14f, 0.72f, 1.00f, 1f),
                    fireRate: 0f, sparkRate: 0f, smokeRate: 0f, smokeAlpha: 0f);
            }

            JetPropulsionStyle style = ResolvePropulsionStyle(def);
            Color acc = new Color(def.AccentR, def.AccentG, def.AccentB, 1f);

            switch (style)
            {
                case JetPropulsionStyle.AfterburnerJet:
                    // Corpo negro físico JP-8: núcleo âmbar-quente, chama laranja saturada, cauda carmesim e diamantes Mach azul-violeta (sem wash branco).
                    return new NozzlePalette(
                        style,
                        coreHdr: new Color(2.75f, 1.98f, 0.92f, 1f),
                        outerHdr: new Color(2.35f, 0.72f, 0.08f, 1f),
                        wakeHdr: new Color(1.05f, 0.14f, 0.02f, 1f),
                        machHdr: new Color(0.62f, 1.05f, 2.35f, 1f),
                        smokeMid: new Color(0.36f, 0.30f, 0.26f, 1f),
                        smokeTip: new Color(0.12f, 0.12f, 0.14f, 1f),
                        lightColor: new Color(1.00f, 0.54f, 0.16f, 1f),
                        fireRate: 22f, sparkRate: 18f, smokeRate: 8f, smokeAlpha: 0.22f);

                case JetPropulsionStyle.SolarPlasmaJet:
                    // Plasma Solar ANU: núcleo ouro intenso, casca âmbar-cobre saturada e choques Mach ciano-solar contrastantes.
                    return new NozzlePalette(
                        style,
                        coreHdr: new Color(2.85f, 2.18f, 0.78f, 1f),
                        outerHdr: Color.Lerp(new Color(2.25f, 0.98f, 0.10f, 1f), acc * 2.05f, 0.30f),
                        wakeHdr: new Color(1.18f, 0.30f, 0.03f, 1f),
                        machHdr: new Color(0.45f, 1.55f, 2.45f, 1f),
                        smokeMid: new Color(0.42f, 0.31f, 0.20f, 1f),
                        smokeTip: new Color(0.12f, 0.14f, 0.18f, 1f),
                        lightColor: new Color(1.00f, 0.68f, 0.22f, 1f),
                        fireRate: 20f, sparkRate: 16f, smokeRate: 6.5f, smokeAlpha: 0.17f);

                case JetPropulsionStyle.IonCryoJet:
                    // Plasma iônico elétrico calibrado para ACES Tonemapping (R baixo evita whiteout; safira -> ciano -> azul-gelo)!
                    return new NozzlePalette(
                        style,
                        coreHdr: new Color(0.26f, 1.24f, 2.35f, 1f),
                        outerHdr: new Color(0.04f, 0.54f, 1.68f, 1f),
                        wakeHdr: new Color(0.02f, 0.20f, 1.24f, 1f),
                        machHdr: new Color(0.20f, 1.32f, 2.28f, 1f),
                        smokeMid: new Color(0.11f, 0.28f, 0.50f, 1f),
                        smokeTip: new Color(0.03f, 0.08f, 0.16f, 1f),
                        lightColor: new Color(0.14f, 0.72f, 1.00f, 1f),
                        fireRate: 16f, sparkRate: 12f, smokeRate: 5.5f, smokeAlpha: 0.11f);

                case JetPropulsionStyle.VoltaicStormJet:
                    // Arco Voltaico Catedral: núcleo gelo-elétrico, cobalto saturado e esteira índigo sem estourar em branco.
                    return new NozzlePalette(
                        style,
                        coreHdr: new Color(1.45f, 1.95f, 2.95f, 1f),
                        outerHdr: new Color(0.42f, 0.85f, 2.45f, 1f),
                        wakeHdr: new Color(0.32f, 0.12f, 1.38f, 1f),
                        machHdr: new Color(1.25f, 1.85f, 2.85f, 1f),
                        smokeMid: new Color(0.24f, 0.30f, 0.56f, 1f),
                        smokeTip: new Color(0.08f, 0.08f, 0.18f, 1f),
                        lightColor: new Color(0.48f, 0.68f, 1.00f, 1f),
                        fireRate: 19f, sparkRate: 22f, smokeRate: 6.5f, smokeAlpha: 0.15f);

                case JetPropulsionStyle.AbyssalVoidFlame:
                default:
                    // Fogo Abissal / Carmesim Arconte: violeta profundo (Foice/Leviatã) ou carmesim-brasa (Dreadnought/World-Eater), sem wash branco.
                    bool isCrimson = acc.r > 0.82f && acc.b < 0.65f;
                    return new NozzlePalette(
                        style,
                        coreHdr: isCrimson ? new Color(2.85f, 1.18f, 0.32f, 1f) : new Color(1.95f, 0.68f, 2.85f, 1f),
                        outerHdr: isCrimson ? new Color(2.15f, 0.28f, 0.08f, 1f) : Color.Lerp(new Color(1.05f, 0.16f, 2.15f, 1f), acc * 1.95f, 0.45f),
                        wakeHdr: isCrimson ? new Color(0.95f, 0.06f, 0.10f, 1f) : new Color(0.32f, 0.04f, 0.88f, 1f),
                        machHdr: isCrimson ? new Color(2.65f, 0.85f, 0.28f, 1f) : new Color(1.55f, 0.62f, 2.65f, 1f),
                        smokeMid: isCrimson ? new Color(0.36f, 0.14f, 0.14f, 1f) : new Color(0.24f, 0.12f, 0.32f, 1f),
                        smokeTip: new Color(0.08f, 0.06f, 0.10f, 1f),
                        lightColor: isCrimson ? new Color(1.00f, 0.32f, 0.14f, 1f) : Color.Lerp(acc, new Color(0.68f, 0.28f, 1.00f, 1f), 0.35f),
                        fireRate: 22f, sparkRate: 18f, smokeRate: 9f, smokeAlpha: 0.22f);
            }
        }

        private static void EnsureSharedResources()
        {
            if (_cachedShader == null)
                _cachedShader = Resources.Load<Shader>(ShaderResourcePath) ?? Shader.Find(ShaderName);

            if (_cachedParticleShader == null)
                _cachedParticleShader = Resources.Load<Shader>(ParticleShaderResourcePath) ?? Shader.Find(ParticleShaderName);

            if (_sharedNoisePackA == null)
                _sharedNoisePackA = Resources.Load<Texture2D>(NoisePackAResourcePath);

            if (_sharedFlowPackB == null)
                _sharedFlowPackB = Resources.Load<Texture2D>(FlowPackBResourcePath);

            if (_sharedNoisePackA == null && _sharedNoiseTex == null)
                _sharedNoiseTex = BuildSeamlessTurbulenceTexture(128);

            if (_sharedSoftDotTex == null)
                _sharedSoftDotTex = BuildSoftRadialDotTexture(64);

            if (_sharedFlameFlipbook == null)
                _sharedFlameFlipbook = Resources.Load<Texture2D>(FlameFlipbookResourcePath);

            if (_sharedSmokeFlipbook == null)
                _sharedSmokeFlipbook = Resources.Load<Texture2D>(SmokeFlipbookResourcePath);

            if (_sharedIrisMesh == null)
                _sharedIrisMesh = BuildSoftIrisDiscMesh();

            if (_sharedPlumeMesh == null)
                _sharedPlumeMesh = BuildTaperedJetPlumeMesh();
        }

        private static Texture2D BuildSeamlessTurbulenceTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "HangarJetIdleTurbulence",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float a = u * Mathf.PI * 2f;
                    float b = v * Mathf.PI * 2f;
                    float n = 0.5f
                              + 0.25f * Mathf.Sin(a * 2f + Mathf.Cos(b * 3f))
                              + 0.15f * Mathf.Sin(b * 5f - Mathf.Sin(a * 4f + 0.7f))
                              + 0.10f * Mathf.Cos(a * 7f + b * 6f + 1.3f);
                    byte val = (byte)Mathf.Clamp(Mathf.RoundToInt(n * 255f), 0, 255);
                    px[y * size + x] = new Color32(val, val, val, 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildSoftRadialDotTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "HangarJetIdleSoftDot",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(1f - d, 2.2f);
                    byte av = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
                    px[y * size + x] = new Color32(255, 255, 255, av);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Mesh BuildSoftIrisDiscMesh()
        {
            const int segs = 32;
            var verts = new Vector3[segs + 1];
            var norms = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var tris = new int[segs * 3];

            verts[0] = Vector3.zero;
            norms[0] = Vector3.back;
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < segs; i++)
            {
                float ang = (float)i / segs * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                verts[i + 1] = new Vector3(c, s, 0f);
                norms[i + 1] = Vector3.back;
                uvs[i + 1] = new Vector2(0.5f + c * 0.5f, 0.5f + s * 0.5f);

                int next = (i + 1) % segs;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }

            var mesh = new Mesh { name = "AAA_HangarJetIrisDiscMesh" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float EvalDeLavalPlumeRadius(float v)
        {
            v = Mathf.Clamp01(v);
            if (v < 0.14f)
            {
                float t = v / 0.14f;
                return Mathf.Lerp(0.84f, 1.01f, Mathf.SmoothStep(0f, 1f, t));
            }
            float tailT = (v - 0.14f) / 0.86f;
            float baseRad = Mathf.Lerp(1.01f, 0.03f, Mathf.Pow(tailT, 0.78f));
            float machPinch = 1.0f - 0.04f * Mathf.Sin(Mathf.Clamp01(tailT / 0.45f) * Mathf.PI);
            return Mathf.Max(0.03f, baseRad * machPinch);
        }

        /// <summary>Malha De Laval convergente-divergente 28x18 ao longo de -Z (garganta recuada r=0.84 em z=0, expansão r=1.01 em v=0.14, estrangulamento supersônico suave até ponta r=0.03 em z=-1).</summary>
        private static Mesh BuildTaperedJetPlumeMesh()
        {
            const int radial = 28;
            const int rings = 18;
            int vCount = (rings + 1) * (radial + 1);
            var verts = new Vector3[vCount];
            var norms = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[rings * radial * 6];

            int idx = 0;
            for (int ry = 0; ry <= rings; ry++)
            {
                float v = (float)ry / rings;
                float rad = EvalDeLavalPlumeRadius(v);
                float rPrev = EvalDeLavalPlumeRadius(Mathf.Max(0f, v - 0.01f));
                float rNext = EvalDeLavalPlumeRadius(Mathf.Min(1f, v + 0.01f));
                float dv = Mathf.Max(0.005f, Mathf.Min(1f, v + 0.01f) - Mathf.Max(0f, v - 0.01f));
                float slopeZ = Mathf.Clamp((rNext - rPrev) / dv, -0.85f, 0.85f);
                float z = -v;
                for (int rx = 0; rx <= radial; rx++)
                {
                    float u = (float)rx / radial;
                    float ang = u * Mathf.PI * 2f;
                    float c = Mathf.Cos(ang);
                    float s = Mathf.Sin(ang);
                    verts[idx] = new Vector3(c * rad, s * rad, z);
                    norms[idx] = new Vector3(c, s, slopeZ).normalized;
                    uvs[idx] = new Vector2(u, v);
                    idx++;
                }
            }

            int ti = 0;
            int stride = radial + 1;
            for (int ry = 0; ry < rings; ry++)
            {
                for (int rx = 0; rx < radial; rx++)
                {
                    int a = ry * stride + rx;
                    int b = a + 1;
                    int c = (ry + 1) * stride + rx;
                    int d = c + 1;
                    tris[ti++] = a;
                    tris[ti++] = c;
                    tris[ti++] = b;
                    tris[ti++] = b;
                    tris[ti++] = c;
                    tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = "AAA_HangarJetIdlePlumeMesh" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
