using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Combat
{
    /// <summary>
    /// Reusable, pooled URP ground-aligned XZ VFX controller for planetary boss
    /// and Apex positional ultimates. Reuses the Wave 2 NextGen texture kit and
    /// Wave 2/3 URP shaders with zero Built-In shaders and zero per-frame allocations.
    /// </summary>
    public sealed class BossPositionalUltimateVfxController : MonoBehaviour, IDisposable
    {
        public const float GroundElevationOffsetMeters = 0.10f;

        public const string PromptKeySafePocket = "SAFE_POCKET";
        public const string PromptKeySweepingLine = "SWEEPING_LINE";
        public const string PromptKeyClockRays360 = "CLOCK_RAYS_360";
        public const string PromptKeyExpandingRing = "EXPANDING_RING";

        private const int MaxTelegraphSlots = 12;
        private const int MaxBurstSlots = 8;

        private const float SdfModeLineBeam = 0f;
        private const float SdfModeSafePocketRing = 1f;
        private const float SdfModeClockRay360 = 2f;
        private const float SdfModeExpandingShockRing = 4f;

        private const float SdfLineHalfWidth = 0.72f;
        private const float SdfLineHalfLength = 0.94f;
        private const float SdfCircleOuterRadius = 0.90f;
        private const float SdfExpandingStartScale = 0.15f;

        private const string TelegraphShaderResourcePath = "Shaders/VFX/VFX_EnemyTelegraphSDF";
        private const string TelegraphShaderName = "PlanetDiscover/VFX/EnemyTelegraphSDF";
        private const string ExplosionShaderResourcePath = "Shaders/VFX/VFX_VolumetricExplosion";
        private const string ExplosionShaderName = "PlanetDiscover/VFX/VolumetricExplosion";
        private const string ShockwaveShaderResourcePath = "Shaders/VFX/VFX_ShockwaveRing";
        private const string ShockwaveShaderName = "PlanetDiscover/VFX/ShockwaveRing";
        private const string LaserShaderResourcePath = "Shaders/PD_CosmicLaserBeamHDR";
        private const string LaserShaderName = "PlanetDiscover/VFX/CosmicLaserBeamHDR";
        private const string UrpFallbackShaderName = "Universal Render Pipeline/Unlit";

        private const string NextGenTexBase = "Textures/VFX/NextGen/";
        private const string NoisePackAResource = NextGenTexBase + "tex_vfx_noise_pack_a";
        private const string NoisePackBResource = NextGenTexBase + "tex_vfx_noise_pack_b";
        private const string RadialGradientsResource = NextGenTexBase + "tex_vfx_radial_gradients";
        private const string LutThermalResource = NextGenTexBase + "lut_vfx_thermal_magma_gold";
        private const string LutVoidResource = NextGenTexBase + "lut_vfx_cosmic_void_cyan";
        private const string LutAcidResource = NextGenTexBase + "lut_vfx_bio_acid_emerald";
        private const string SigilSafePocketResource = NextGenTexBase + "mask_sigil_safe_pocket";
        private const string SigilClockRayResource = NextGenTexBase + "mask_sigil_clock_ray_360";
        private const string SigilSweepingBeamResource = NextGenTexBase + "mask_sigil_sweeping_beam";
        private const string ImpactStarLensResource = NextGenTexBase + "mask_ui_impact_star_lens";

        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropSecondaryColor = Shader.PropertyToID("_SecondaryColor");
        private static readonly int PropSafeTint = Shader.PropertyToID("_SafeTint");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropGlowColor = Shader.PropertyToID("_GlowColor");
        private static readonly int PropOuterColor = Shader.PropertyToID("_OuterColor");
        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropNoisePackA = Shader.PropertyToID("_NoisePackA");
        private static readonly int PropNoisePackB = Shader.PropertyToID("_NoisePackB");
        private static readonly int PropLutTex = Shader.PropertyToID("_LutTex");
        private static readonly int PropLutRowV = Shader.PropertyToID("_LutRowV");
        private static readonly int PropPatternMode = Shader.PropertyToID("_PatternMode");
        private static readonly int PropProgress = Shader.PropertyToID("_Progress");
        private static readonly int PropDangerPulse = Shader.PropertyToID("_DangerPulse");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropEdgeSharpness = Shader.PropertyToID("_EdgeSharpness");
        private static readonly int PropScrollSpeed = Shader.PropertyToID("_ScrollSpeed");
        private static readonly int PropInnerRadius = Shader.PropertyToID("_InnerRadius");
        private static readonly int PropRayCount = Shader.PropertyToID("_RayCount");
        private static readonly int PropRayWidth = Shader.PropertyToID("_RayWidth");
        private static readonly int PropPhaseRad = Shader.PropertyToID("_PhaseRad");
        private static readonly int PropDissolve = Shader.PropertyToID("_Dissolve");
        private static readonly int PropDisplaceStrength = Shader.PropertyToID("_DisplaceStrength");
        private static readonly int PropGlowIntensity = Shader.PropertyToID("_GlowIntensity");
        private static readonly int PropSootColor = Shader.PropertyToID("_SootColor");
        private static readonly int PropRimPower = Shader.PropertyToID("_RimPower");
        private static readonly int PropEmissionPower = Shader.PropertyToID("_EmissionPower");
        private static readonly int PropDistortStrength = Shader.PropertyToID("_DistortStrength");
        private static readonly int PropBeamMode = Shader.PropertyToID("_BeamMode");
        private static readonly int PropBeamLengthMeters = Shader.PropertyToID("_BeamLengthMeters");
        private static readonly int PropUseMainTex = Shader.PropertyToID("_UseMainTex");
        private static readonly int PropCoreSharpness = Shader.PropertyToID("_CoreSharpness");
        private static readonly int PropAuraFalloff = Shader.PropertyToID("_AuraFalloff");
        private static readonly int PropTurbulence = Shader.PropertyToID("_Turbulence");
        private static readonly int PropInternalArcIntensity = Shader.PropertyToID("_InternalArcIntensity");
        private static readonly int PropChargePulse = Shader.PropertyToID("_ChargePulse");
        private static readonly int PropBeamPattern = Shader.PropertyToID("_BeamPattern");
        private static readonly int PropMissTipFade = Shader.PropertyToID("_MissTipFade");
        private static readonly int PropDepthIntersectFlare = Shader.PropertyToID("_DepthIntersectFlare");
        private static readonly int PropVolumetricSoftness = Shader.PropertyToID("_VolumetricSoftness");

        private static readonly Color DefaultSafeTint = new Color(0.12f, 0.95f, 0.62f, 0.58f);

        private struct UltimatePalette
        {
            public Color Primary;
            public Color Secondary;
            public Color SafeTint;
            public Color Soot;
            public Texture2D LutTex;
        }

        private sealed class TelegraphSlot
        {
            public GameObject Root;
            public MeshFilter SdfFilter;
            public MeshRenderer SdfRenderer;
            public Transform SdfTransform;
            public MeshRenderer SigilRenderer;
            public Transform SigilTransform;
            public MeshRenderer SafeCueRenderer;
            public Transform SafeCueTransform;
            public MeshRenderer BeamGuideRenderer;
            public Transform BeamGuideTransform;
            public MeshRenderer ChargeLensRenderer;
            public Transform ChargeLensTransform;
            public Material MatSdf;
            public Material MatSigil;
            public Material MatSafeCue;
            public Material MatBeamGuide;
            public Material MatChargeLens;

            public bool Active;
            public float Elapsed;
            public float Duration;
            public Transform CasterTransform;
            public bool HadCaster;
            public bool FollowCaster;
            public Vector3 CasterLocalOffset;
            public Vector3 Origin;
            public Vector3 DirectionXZ;
            public float OuterRadius;
            public float InnerRadius;
            public float Length;
            public float Width;
            public int RayCount;
            public float RayWidthNormalized;
            public float StartPhaseRad;
            public float SpinRadPerSec;
            public float SdfMode;
            public PositionalUltimatePattern Pattern;
            public string PromptKey;
            public UltimatePalette Palette;
        }

        private sealed class BurstSlot
        {
            public GameObject Root;
            public MeshRenderer FireballRenderer;
            public Transform FireballTransform;
            public MeshRenderer InnerCoreRenderer;
            public Transform InnerCoreTransform;
            public MeshRenderer GroundRingRenderer;
            public Transform GroundRingTransform;
            public MeshRenderer CrestRingRenderer;
            public Transform CrestRingTransform;
            public MeshRenderer PillarRenderer;
            public Transform PillarTransform;
            public MeshRenderer StarLensRenderer;
            public Transform StarLensTransform;
            public Material MatFireball;
            public Material MatInnerCore;
            public Material MatGroundRing;
            public Material MatCrestRing;
            public Material MatPillar;
            public Material MatStarLens;

            public bool Active;
            public float Elapsed;
            public float Duration;
            public Vector3 GroundPos;
            public float BaseRadius;
            public Vector3 SpinEulerPerSec;
            public UltimatePalette Palette;
        }

        private Func<float, float, float> _groundSampler;
        private bool _disposed;
        private bool _poolsInitialized;
        private bool _assetsLoaded;

        private GameObject _poolRoot;
        private TelegraphSlot[] _telegraphPool;
        private BurstSlot[] _burstPool;
        private readonly List<Material> _ownedMaterials = new List<Material>(128);

        private Mesh _centeredXzQuadMesh;
        private Mesh _lineOriginXzQuadMesh;
        private Mesh _billboardXyQuadMesh;
        private Mesh _beamCrossMesh;
        private Mesh _explosionSphereMesh;

        private Shader _telegraphShader;
        private Shader _explosionShader;
        private Shader _shockwaveShader;
        private Shader _laserShader;
        private Shader _urpFallbackShader;

        private Texture2D _noisePackA;
        private Texture2D _noisePackB;
        private Texture2D _radialGradients;
        private Texture2D _lutThermal;
        private Texture2D _lutVoid;
        private Texture2D _lutAcid;
        private Texture2D _sigilSafePocket;
        private Texture2D _sigilClockRay;
        private Texture2D _sigilSweepingBeam;
        private Texture2D _impactStarLens;

        private bool _hasActiveUltimateTelegraph;
        private string _activePromptKey = string.Empty;
        private float _activeProgress01;
        private float _activeRemainingSec;
        private PositionalUltimatePattern _activePattern;

        public Func<float, float, float> GroundSampler
        {
            get => _groundSampler;
            set => _groundSampler = value;
        }

        public bool HasActiveUltimateTelegraph => !_disposed && _hasActiveUltimateTelegraph;

        public string ActivePromptKey => (!_disposed && _hasActiveUltimateTelegraph) ? _activePromptKey : string.Empty;

        public float ActiveProgress01 => (!_disposed && _hasActiveUltimateTelegraph) ? _activeProgress01 : 0f;

        public float ActiveRemainingSec => (!_disposed && _hasActiveUltimateTelegraph) ? _activeRemainingSec : 0f;

        public PositionalUltimatePattern ActivePattern => _activePattern;

        public void SetGroundSampler(Func<float, float, float> groundSampler)
        {
            _groundSampler = groundSampler;
        }

        public void TriggerSafePocketTelegraph(
            Transform caster,
            Vector3 arenaCenter,
            float outerRadius,
            float innerSafeRadius,
            float durationSec,
            string paletteKey = "thermal")
        {
            if (_disposed || !EnsurePoolsBuilt()) return;

            float safeOuter = Mathf.Clamp(SanitizeFinite(outerRadius, 12f), 1.5f, 180f);
            float safeInner = Mathf.Clamp(SanitizeFinite(innerSafeRadius, safeOuter * 0.42f), safeOuter * 0.06f, safeOuter * 0.88f);
            float safeDur = Mathf.Clamp(SanitizeFinite(durationSec, 2.0f), 0.25f, 30f);
            Vector3 center = SanitizeVector3(arenaCenter, caster != null ? caster.position : Vector3.zero);

            int idx = AcquireTelegraphSlotIndex();
            if (idx < 0) return;

            var slot = _telegraphPool[idx];
            var palette = ResolvePalette(paletteKey);

            slot.Active = true;
            slot.Elapsed = 0f;
            slot.Duration = safeDur;
            slot.CasterTransform = caster;
            slot.HadCaster = caster != null;
            slot.FollowCaster = false;
            slot.CasterLocalOffset = Vector3.zero;
            slot.Origin = center;
            slot.DirectionXZ = Vector3.forward;
            slot.OuterRadius = safeOuter;
            slot.InnerRadius = safeInner;
            slot.Length = 0f;
            slot.Width = 0f;
            slot.RayCount = 0;
            slot.RayWidthNormalized = 0f;
            slot.StartPhaseRad = 0f;
            slot.SpinRadPerSec = 0f;
            slot.SdfMode = SdfModeSafePocketRing;
            slot.Pattern = PositionalUltimatePattern.SafePocketCircles;
            slot.PromptKey = PromptKeySafePocket;
            slot.Palette = palette;

            float innerNormalized = Mathf.Clamp((safeInner / safeOuter) * SdfCircleOuterRadius, 0.05f, 0.85f);
            slot.SdfFilter.sharedMesh = _centeredXzQuadMesh;
            ConfigureTelegraphMaterial(slot.MatSdf, palette, SdfModeSafePocketRing, innerNormalized, 12f, 0.032f, 0f);
            ConfigureAdditiveMaskMaterial(
                slot.MatSigil,
                _sigilSafePocket != null ? _sigilSafePocket : _radialGradients,
                palette.Secondary,
                1.65f,
                0.015f,
                0.68f);
            ConfigureAdditiveMaskMaterial(
                slot.MatSafeCue,
                _radialGradients != null ? _radialGradients : _sigilSafePocket,
                palette.SafeTint,
                1.45f,
                0.0f,
                0.42f);
            ConfigureAdditiveMaskMaterial(
                slot.MatChargeLens,
                _impactStarLens != null ? _impactStarLens : _radialGradients,
                palette.Primary,
                2.5f,
                0.0f,
                0.78f);

            slot.SigilRenderer.enabled = true;
            slot.SafeCueRenderer.enabled = true;
            slot.BeamGuideRenderer.enabled = false;
            slot.ChargeLensRenderer.enabled = true;
            slot.Root.SetActive(true);

            ApplyTelegraphTransformAndUniforms(slot, 0f, ResolveActiveCamera());
            RefreshReadout();
        }

        public void TriggerSweepingLineTelegraph(
            Transform caster,
            Vector3 origin,
            Vector3 dirXZ,
            float length,
            float width,
            float durationSec,
            string paletteKey = "thermal")
        {
            if (_disposed || !EnsurePoolsBuilt()) return;

            float safeLen = Mathf.Clamp(SanitizeFinite(length, 18f), 2.0f, 220f);
            float safeWidth = Mathf.Clamp(SanitizeFinite(width, 3.0f), 0.6f, 60f);
            float safeDur = Mathf.Clamp(SanitizeFinite(durationSec, 1.8f), 0.25f, 30f);
            Vector3 safeOrigin = SanitizeVector3(origin, caster != null ? caster.position : Vector3.zero);
            Vector3 flatDir = SanitizeDirectionXZ(dirXZ, caster != null ? caster.forward : Vector3.forward);

            int idx = AcquireTelegraphSlotIndex();
            if (idx < 0) return;

            var slot = _telegraphPool[idx];
            var palette = ResolvePalette(paletteKey);

            bool shouldFollow = false;
            Vector3 offset = Vector3.zero;
            if (caster != null)
            {
                Vector3 delta = safeOrigin - caster.position;
                delta.y = 0f;
                if (delta.sqrMagnitude <= 16f)
                {
                    shouldFollow = true;
                    offset = new Vector3(delta.x, 0f, delta.z);
                }
            }

            slot.Active = true;
            slot.Elapsed = 0f;
            slot.Duration = safeDur;
            slot.CasterTransform = caster;
            slot.HadCaster = caster != null;
            slot.FollowCaster = shouldFollow;
            slot.CasterLocalOffset = offset;
            slot.Origin = safeOrigin;
            slot.DirectionXZ = flatDir;
            slot.OuterRadius = safeWidth * 0.5f;
            slot.InnerRadius = 0f;
            slot.Length = safeLen;
            slot.Width = safeWidth;
            slot.RayCount = 0;
            slot.RayWidthNormalized = 0f;
            slot.StartPhaseRad = 0f;
            slot.SpinRadPerSec = 0f;
            slot.SdfMode = SdfModeLineBeam;
            slot.Pattern = PositionalUltimatePattern.SweepingStraightLines;
            slot.PromptKey = PromptKeySweepingLine;
            slot.Palette = palette;

            slot.SdfFilter.sharedMesh = _lineOriginXzQuadMesh;
            ConfigureTelegraphMaterial(slot.MatSdf, palette, SdfModeLineBeam, 0.42f, 12f, 0.032f, 0f);
            ConfigureAdditiveMaskMaterial(
                slot.MatSigil,
                _sigilSweepingBeam != null ? _sigilSweepingBeam : _radialGradients,
                palette.Secondary,
                1.55f,
                0.01f,
                0.62f);
            ConfigureBeamMaterial(
                slot.MatBeamGuide,
                0f,
                safeLen,
                palette.Primary,
                palette.Secondary,
                1.35f);
            ConfigureAdditiveMaskMaterial(
                slot.MatChargeLens,
                _impactStarLens != null ? _impactStarLens : _radialGradients,
                palette.Secondary,
                2.8f,
                0.0f,
                0.85f);

            slot.SigilRenderer.enabled = true;
            slot.SafeCueRenderer.enabled = false;
            slot.BeamGuideRenderer.enabled = true;
            slot.ChargeLensRenderer.enabled = true;
            slot.Root.SetActive(true);

            ApplyTelegraphTransformAndUniforms(slot, 0f, ResolveActiveCamera());
            RefreshReadout();
        }

        public void TriggerClockRays360Telegraph(
            Transform caster,
            Vector3 origin,
            float outerRadius,
            int rayCount,
            float rayWidth,
            float startPhaseRad,
            float spinRadPerSec,
            float durationSec,
            string paletteKey = "thermal")
        {
            if (_disposed || !EnsurePoolsBuilt()) return;

            float safeOuter = Mathf.Clamp(SanitizeFinite(outerRadius, 16f), 2.0f, 180f);
            int safeRays = Mathf.Clamp(rayCount, 2, 16);
            float safeRayWidthRaw = SanitizeFinite(rayWidth, 0.032f);
            float safeRayWidthNorm = safeRayWidthRaw > 0.12f
                ? Mathf.Clamp((safeRayWidthRaw * 0.5f / safeOuter) * SdfCircleOuterRadius, 0.008f, 0.12f)
                : Mathf.Clamp(safeRayWidthRaw, 0.008f, 0.12f);
            float safeStartPhase = SanitizeFinite(startPhaseRad, 0f);
            float safeSpin = SanitizeFinite(spinRadPerSec, 0f);
            float safeDur = Mathf.Clamp(SanitizeFinite(durationSec, 2.4f), 0.25f, 30f);
            Vector3 safeOrigin = SanitizeVector3(origin, caster != null ? caster.position : Vector3.zero);

            int idx = AcquireTelegraphSlotIndex();
            if (idx < 0) return;

            var slot = _telegraphPool[idx];
            var palette = ResolvePalette(paletteKey);

            bool shouldFollow = false;
            Vector3 offset = Vector3.zero;
            if (caster != null)
            {
                Vector3 delta = safeOrigin - caster.position;
                delta.y = 0f;
                if (delta.sqrMagnitude <= 16f)
                {
                    shouldFollow = true;
                    offset = new Vector3(delta.x, 0f, delta.z);
                }
            }

            slot.Active = true;
            slot.Elapsed = 0f;
            slot.Duration = safeDur;
            slot.CasterTransform = caster;
            slot.HadCaster = caster != null;
            slot.FollowCaster = shouldFollow;
            slot.CasterLocalOffset = offset;
            slot.Origin = safeOrigin;
            slot.DirectionXZ = Vector3.forward;
            slot.OuterRadius = safeOuter;
            slot.InnerRadius = 0f;
            slot.Length = 0f;
            slot.Width = 0f;
            slot.RayCount = safeRays;
            slot.RayWidthNormalized = safeRayWidthNorm;
            slot.StartPhaseRad = safeStartPhase;
            slot.SpinRadPerSec = safeSpin;
            slot.SdfMode = SdfModeClockRay360;
            slot.Pattern = PositionalUltimatePattern.ClockRays360;
            slot.PromptKey = PromptKeyClockRays360;
            slot.Palette = palette;

            slot.SdfFilter.sharedMesh = _centeredXzQuadMesh;
            ConfigureTelegraphMaterial(slot.MatSdf, palette, SdfModeClockRay360, 0.42f, safeRays, safeRayWidthNorm, safeStartPhase);
            ConfigureAdditiveMaskMaterial(
                slot.MatSigil,
                _sigilClockRay != null ? _sigilClockRay : _radialGradients,
                palette.Secondary,
                1.75f,
                0.015f,
                0.70f);
            ConfigureAdditiveMaskMaterial(
                slot.MatChargeLens,
                _impactStarLens != null ? _impactStarLens : _radialGradients,
                palette.Primary,
                2.6f,
                0.0f,
                0.82f);

            slot.SigilRenderer.enabled = true;
            slot.SafeCueRenderer.enabled = false;
            slot.BeamGuideRenderer.enabled = false;
            slot.ChargeLensRenderer.enabled = true;
            slot.Root.SetActive(true);

            ApplyTelegraphTransformAndUniforms(slot, 0f, ResolveActiveCamera());
            RefreshReadout();
        }

        public void TriggerExpandingShockRingTelegraph(
            Transform caster,
            Vector3 origin,
            float innerRadius,
            float outerRadius,
            float durationSec,
            string paletteKey = "thermal")
        {
            if (_disposed || !EnsurePoolsBuilt()) return;

            float safeOuter = Mathf.Clamp(SanitizeFinite(outerRadius, 18f), 2.0f, 200f);
            float safeInner = Mathf.Clamp(SanitizeFinite(innerRadius, 1.5f), 0.2f, safeOuter * 0.85f);
            float safeDur = Mathf.Clamp(SanitizeFinite(durationSec, 2.0f), 0.25f, 30f);
            Vector3 safeOrigin = SanitizeVector3(origin, caster != null ? caster.position : Vector3.zero);

            int idx = AcquireTelegraphSlotIndex();
            if (idx < 0) return;

            var slot = _telegraphPool[idx];
            var palette = ResolvePalette(paletteKey);

            slot.Active = true;
            slot.Elapsed = 0f;
            slot.Duration = safeDur;
            slot.CasterTransform = caster;
            slot.HadCaster = caster != null;
            slot.FollowCaster = false;
            slot.CasterLocalOffset = Vector3.zero;
            slot.Origin = safeOrigin;
            slot.DirectionXZ = Vector3.forward;
            slot.OuterRadius = safeOuter;
            slot.InnerRadius = safeInner;
            slot.Length = 0f;
            slot.Width = 0f;
            slot.RayCount = 0;
            slot.RayWidthNormalized = 0f;
            slot.StartPhaseRad = 0f;
            slot.SpinRadPerSec = 0f;
            slot.SdfMode = SdfModeExpandingShockRing;
            slot.Pattern = PositionalUltimatePattern.ExpandingShockRings;
            slot.PromptKey = PromptKeyExpandingRing;
            slot.Palette = palette;

            // Mode 4 multiplies _InnerRadius by 0.15 in shader space; compensate and clamp to shader range [0.05, 0.85].
            float targetStartR = (safeInner / safeOuter) * SdfCircleOuterRadius;
            float shaderInnerParam = Mathf.Clamp(targetStartR / SdfExpandingStartScale, 0.05f, 0.85f);

            slot.SdfFilter.sharedMesh = _centeredXzQuadMesh;
            ConfigureTelegraphMaterial(slot.MatSdf, palette, SdfModeExpandingShockRing, shaderInnerParam, 12f, 0.032f, 0f);
            ConfigureAdditiveMaskMaterial(
                slot.MatSigil,
                _radialGradients != null ? _radialGradients : _sigilSafePocket,
                palette.Secondary,
                1.9f,
                0.02f,
                0.72f);
            ConfigureAdditiveMaskMaterial(
                slot.MatChargeLens,
                _impactStarLens != null ? _impactStarLens : _radialGradients,
                palette.Secondary,
                2.7f,
                0.0f,
                0.82f);

            slot.SigilRenderer.enabled = true;
            slot.SafeCueRenderer.enabled = false;
            slot.BeamGuideRenderer.enabled = false;
            slot.ChargeLensRenderer.enabled = true;
            slot.Root.SetActive(true);

            ApplyTelegraphTransformAndUniforms(slot, 0f, ResolveActiveCamera());
            RefreshReadout();
        }

        public void TriggerDetonationBurst(Vector3 worldPos, float radius, string paletteKey = "thermal")
        {
            if (_disposed || !EnsurePoolsBuilt()) return;

            float safeRadius = Mathf.Clamp(SanitizeFinite(radius, 8f), 1.0f, 120f);
            Vector3 safePos = SanitizeVector3(worldPos, Vector3.zero);
            float floorY = SampleGroundY(safePos.x, safePos.z, safePos.y);
            Vector3 groundPos = new Vector3(safePos.x, floorY + GroundElevationOffsetMeters, safePos.z);

            int idx = AcquireBurstSlotIndex();
            if (idx < 0) return;

            var b = _burstPool[idx];
            var palette = ResolvePalette(paletteKey);

            b.Active = true;
            b.Elapsed = 0f;
            b.Duration = Mathf.Clamp(0.85f + safeRadius * 0.03f, 0.85f, 2.25f);
            b.GroundPos = groundPos;
            b.BaseRadius = safeRadius;
            b.Palette = palette;
            b.SpinEulerPerSec = new Vector3(22f, 48f, -18f);

            ConfigureExplosionMaterial(
                b.MatFireball,
                palette.LutTex,
                palette.Primary,
                0.38f,
                4.8f,
                palette.Soot,
                2.5f,
                0.95f);
            ConfigureExplosionMaterial(
                b.MatInnerCore,
                palette.LutTex,
                palette.Secondary,
                0.24f,
                6.2f,
                palette.Soot,
                1.9f,
                1.35f);
            ConfigureAdditiveMaskMaterial(
                b.MatGroundRing,
                _radialGradients != null ? _radialGradients : _sigilSafePocket,
                palette.Primary,
                3.6f,
                0.03f,
                0.95f);
            ConfigureAdditiveMaskMaterial(
                b.MatCrestRing,
                _sigilSafePocket != null ? _sigilSafePocket : _radialGradients,
                palette.Secondary,
                2.8f,
                0.025f,
                0.85f);
            ConfigureBeamMaterial(
                b.MatPillar,
                0f,
                Mathf.Clamp(safeRadius * 2.4f, 8f, 64f),
                palette.Primary,
                palette.Secondary,
                2.4f);
            ConfigureAdditiveMaskMaterial(
                b.MatStarLens,
                _impactStarLens != null ? _impactStarLens : _radialGradients,
                palette.Secondary,
                4.2f,
                0.0f,
                1.0f);

            b.FireballRenderer.enabled = true;
            b.InnerCoreRenderer.enabled = true;
            b.GroundRingRenderer.enabled = true;
            b.CrestRingRenderer.enabled = true;
            b.PillarRenderer.enabled = true;
            b.StarLensRenderer.enabled = true;
            b.Root.SetActive(true);

            ApplyBurstTransformAndUniforms(b, 0f, ResolveActiveCamera());
        }

        public void CancelForCaster(Transform caster)
        {
            if (_disposed || caster == null) return;

            if (_telegraphPool != null)
            {
                for (int i = 0; i < _telegraphPool.Length; i++)
                {
                    var s = _telegraphPool[i];
                    if (s == null || !s.Active) continue;
                    if (s.CasterTransform == caster)
                    {
                        DeactivateTelegraphSlot(s);
                    }
                }
            }

            RefreshReadout();
        }

        public void CancelAll()
        {
            if (_telegraphPool != null)
            {
                for (int i = 0; i < _telegraphPool.Length; i++)
                {
                    var s = _telegraphPool[i];
                    if (s != null && s.Active)
                    {
                        DeactivateTelegraphSlot(s);
                    }
                }
            }

            if (_burstPool != null)
            {
                for (int i = 0; i < _burstPool.Length; i++)
                {
                    var b = _burstPool[i];
                    if (b != null && b.Active)
                    {
                        DeactivateBurstSlot(b);
                    }
                }
            }

            ClearReadout();
        }

        public void Tick(float dt)
        {
            if (_disposed || !_poolsInitialized)
            {
                ClearReadout();
                return;
            }

            bool validStep = dt > 0f && !float.IsNaN(dt) && !float.IsInfinity(dt);
            float step = validStep ? Mathf.Min(dt, 0.25f) : 0f;
            Camera cam = ResolveActiveCamera();

            if (_telegraphPool != null)
            {
                for (int i = 0; i < _telegraphPool.Length; i++)
                {
                    var s = _telegraphPool[i];
                    if (s == null || !s.Active) continue;

                    if (s.HadCaster && s.CasterTransform == null)
                    {
                        DeactivateTelegraphSlot(s);
                        continue;
                    }
                    if (s.CasterTransform != null && !s.CasterTransform.gameObject.activeInHierarchy)
                    {
                        DeactivateTelegraphSlot(s);
                        continue;
                    }

                    if (validStep)
                    {
                        s.Elapsed += step;
                        if (s.Elapsed >= s.Duration)
                        {
                            DeactivateTelegraphSlot(s);
                            continue;
                        }
                    }

                    if (s.FollowCaster && s.CasterTransform != null)
                    {
                        s.Origin = s.CasterTransform.position + s.CasterLocalOffset;
                    }

                    float progress01 = Mathf.Clamp01(s.Elapsed / Mathf.Max(0.05f, s.Duration));
                    ApplyTelegraphTransformAndUniforms(s, progress01, cam);
                }
            }

            if (_burstPool != null)
            {
                for (int i = 0; i < _burstPool.Length; i++)
                {
                    var b = _burstPool[i];
                    if (b == null || !b.Active) continue;

                    if (validStep)
                    {
                        b.Elapsed += step;
                        if (b.Elapsed >= b.Duration)
                        {
                            DeactivateBurstSlot(b);
                            continue;
                        }
                    }

                    float norm01 = Mathf.Clamp01(b.Elapsed / Mathf.Max(0.05f, b.Duration));
                    ApplyBurstTransformAndUniforms(b, norm01, cam);
                }
            }

            RefreshReadout();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            CancelAll();

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                {
                    DestroyAsset(_ownedMaterials[i]);
                }
            }
            _ownedMaterials.Clear();

            DestroyMesh(ref _centeredXzQuadMesh);
            DestroyMesh(ref _lineOriginXzQuadMesh);
            DestroyMesh(ref _billboardXyQuadMesh);
            DestroyMesh(ref _beamCrossMesh);
            DestroyMesh(ref _explosionSphereMesh);

            if (_poolRoot != null)
            {
                DestroyAsset(_poolRoot);
                _poolRoot = null;
            }

            _telegraphPool = null;
            _burstPool = null;
            _poolsInitialized = false;

            _telegraphShader = null;
            _explosionShader = null;
            _shockwaveShader = null;
            _laserShader = null;
            _urpFallbackShader = null;

            _noisePackA = null;
            _noisePackB = null;
            _radialGradients = null;
            _lutThermal = null;
            _lutVoid = null;
            _lutAcid = null;
            _sigilSafePocket = null;
            _sigilClockRay = null;
            _sigilSweepingBeam = null;
            _impactStarLens = null;
            _assetsLoaded = false;

            _groundSampler = null;
            ClearReadout();
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private bool EnsurePoolsBuilt()
        {
            if (_disposed) return false;
            if (_poolsInitialized && _poolRoot != null) return true;

            LoadAssetsOnce();
            BuildSharedMeshes();

            _poolRoot = new GameObject("BossPositionalUltimateVfxPool");
            _poolRoot.transform.SetParent(transform, worldPositionStays: false);

            _telegraphPool = new TelegraphSlot[MaxTelegraphSlots];
            for (int i = 0; i < MaxTelegraphSlots; i++)
            {
                _telegraphPool[i] = CreateTelegraphSlot(i);
            }

            _burstPool = new BurstSlot[MaxBurstSlots];
            for (int i = 0; i < MaxBurstSlots; i++)
            {
                _burstPool[i] = CreateBurstSlot(i);
            }

            _poolsInitialized = true;
            return true;
        }

        private void LoadAssetsOnce()
        {
            if (_assetsLoaded) return;
            _assetsLoaded = true;

            _urpFallbackShader = Shader.Find(UrpFallbackShaderName);
            _telegraphShader = ResolveUrpShader(TelegraphShaderResourcePath, TelegraphShaderName);
            _explosionShader = ResolveUrpShader(ExplosionShaderResourcePath, ExplosionShaderName);
            _shockwaveShader = ResolveUrpShader(ShockwaveShaderResourcePath, ShockwaveShaderName);
            _laserShader = ResolveUrpShader(LaserShaderResourcePath, LaserShaderName);

            _noisePackA = Resources.Load<Texture2D>(NoisePackAResource);
            _noisePackB = Resources.Load<Texture2D>(NoisePackBResource);
            _radialGradients = Resources.Load<Texture2D>(RadialGradientsResource);
            _lutThermal = Resources.Load<Texture2D>(LutThermalResource);
            _lutVoid = Resources.Load<Texture2D>(LutVoidResource);
            _lutAcid = Resources.Load<Texture2D>(LutAcidResource);
            _sigilSafePocket = Resources.Load<Texture2D>(SigilSafePocketResource);
            _sigilClockRay = Resources.Load<Texture2D>(SigilClockRayResource);
            _sigilSweepingBeam = Resources.Load<Texture2D>(SigilSweepingBeamResource);
            _impactStarLens = Resources.Load<Texture2D>(ImpactStarLensResource);
        }

        private Shader ResolveUrpShader(string resourcePath, string shaderName)
        {
            Shader sh = Resources.Load<Shader>(resourcePath);
            if (sh == null) sh = Shader.Find(shaderName);
            if (sh == null) sh = _urpFallbackShader;
            return sh;
        }

        private Material CreateOwnedMaterial(Shader shader)
        {
            Shader effective = shader != null ? shader : _urpFallbackShader;
            if (effective == null) return null;

            var mat = new Material(effective)
            {
                hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
            };
            _ownedMaterials.Add(mat);
            return mat;
        }

        private void BuildSharedMeshes()
        {
            if (_centeredXzQuadMesh == null)
                _centeredXzQuadMesh = BuildXzQuadMesh("BossUltCenteredXzQuad", -0.5f, 0.5f, -0.5f, 0.5f);
            if (_lineOriginXzQuadMesh == null)
                _lineOriginXzQuadMesh = BuildXzQuadMesh("BossUltLineOriginXzQuad", -0.5f, 0.5f, 0f, 1f);
            if (_billboardXyQuadMesh == null)
                _billboardXyQuadMesh = BuildXyQuadMesh("BossUltBillboardXyQuad");
            if (_beamCrossMesh == null)
                _beamCrossMesh = BuildBeamCrossMesh("BossUltBeamCrossMesh");
            if (_explosionSphereMesh == null)
                _explosionSphereMesh = BuildSmoothSphereMesh("BossUltExplosionSphere", 24, 16);
        }

        private TelegraphSlot CreateTelegraphSlot(int index)
        {
            var root = new GameObject($"BossUltTelegraph_{index}");
            root.transform.SetParent(_poolRoot.transform, worldPositionStays: false);
            root.SetActive(false);

            Material matSdf = CreateOwnedMaterial(_telegraphShader);
            Material matSigil = CreateOwnedMaterial(_shockwaveShader);
            Material matSafeCue = CreateOwnedMaterial(_shockwaveShader);
            Material matBeamGuide = CreateOwnedMaterial(_laserShader);
            Material matChargeLens = CreateOwnedMaterial(_shockwaveShader);

            GameObject sdfGo = CreatePooledMeshChild("SdfGroundPlane", root.transform, _centeredXzQuadMesh, matSdf, out var sdfFilter, out var sdfRen);
            GameObject sigilGo = CreatePooledMeshChild("SigilGroundOverlay", root.transform, _centeredXzQuadMesh, matSigil, out _, out var sigilRen);
            GameObject safeGo = CreatePooledMeshChild("SafePocketEmeraldCue", root.transform, _centeredXzQuadMesh, matSafeCue, out _, out var safeRen);
            GameObject beamGo = CreatePooledMeshChild("SweepingBeamGuide", root.transform, _beamCrossMesh, matBeamGuide, out _, out var beamRen);
            GameObject lensGo = CreatePooledMeshChild("ChargeStarLens", root.transform, _billboardXyQuadMesh, matChargeLens, out _, out var lensRen);

            return new TelegraphSlot
            {
                Root = root,
                SdfFilter = sdfFilter,
                SdfRenderer = sdfRen,
                SdfTransform = sdfGo.transform,
                SigilRenderer = sigilRen,
                SigilTransform = sigilGo.transform,
                SafeCueRenderer = safeRen,
                SafeCueTransform = safeGo.transform,
                BeamGuideRenderer = beamRen,
                BeamGuideTransform = beamGo.transform,
                ChargeLensRenderer = lensRen,
                ChargeLensTransform = lensGo.transform,
                MatSdf = matSdf,
                MatSigil = matSigil,
                MatSafeCue = matSafeCue,
                MatBeamGuide = matBeamGuide,
                MatChargeLens = matChargeLens
            };
        }

        private BurstSlot CreateBurstSlot(int index)
        {
            var root = new GameObject($"BossUltBurst_{index}");
            root.transform.SetParent(_poolRoot.transform, worldPositionStays: false);
            root.SetActive(false);

            Material matFireball = CreateOwnedMaterial(_explosionShader);
            Material matInner = CreateOwnedMaterial(_explosionShader);
            Material matGroundRing = CreateOwnedMaterial(_shockwaveShader);
            Material matCrestRing = CreateOwnedMaterial(_shockwaveShader);
            Material matPillar = CreateOwnedMaterial(_laserShader);
            Material matStarLens = CreateOwnedMaterial(_shockwaveShader);

            GameObject fireGo = CreatePooledMeshChild("VolumetricFireball", root.transform, _explosionSphereMesh, matFireball, out _, out var fireRen);
            GameObject innerGo = CreatePooledMeshChild("InnerPlasmaCore", root.transform, _explosionSphereMesh, matInner, out _, out var innerRen);
            GameObject groundRingGo = CreatePooledMeshChild("GroundShockwaveRing", root.transform, _centeredXzQuadMesh, matGroundRing, out _, out var groundRingRen);
            GameObject crestRingGo = CreatePooledMeshChild("CrestShockwaveRing", root.transform, _centeredXzQuadMesh, matCrestRing, out _, out var crestRingRen);
            GameObject pillarGo = CreatePooledMeshChild("DetonationLightPillar", root.transform, _beamCrossMesh, matPillar, out _, out var pillarRen);
            GameObject lensGo = CreatePooledMeshChild("ImpactStarLens", root.transform, _billboardXyQuadMesh, matStarLens, out _, out var lensRen);

            return new BurstSlot
            {
                Root = root,
                FireballRenderer = fireRen,
                FireballTransform = fireGo.transform,
                InnerCoreRenderer = innerRen,
                InnerCoreTransform = innerGo.transform,
                GroundRingRenderer = groundRingRen,
                GroundRingTransform = groundRingGo.transform,
                CrestRingRenderer = crestRingRen,
                CrestRingTransform = crestRingGo.transform,
                PillarRenderer = pillarRen,
                PillarTransform = pillarGo.transform,
                StarLensRenderer = lensRen,
                StarLensTransform = lensGo.transform,
                MatFireball = matFireball,
                MatInnerCore = matInner,
                MatGroundRing = matGroundRing,
                MatCrestRing = matCrestRing,
                MatPillar = matPillar,
                MatStarLens = matStarLens
            };
        }

        private void ApplyTelegraphTransformAndUniforms(TelegraphSlot s, float progress01, Camera cam)
        {
            float urgency = Mathf.SmoothStep(0.75f, 1.0f, progress01);
            float pulse = 0.86f + 0.14f * Mathf.Sin(s.Elapsed * (9f + 20f * urgency));
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;

            float groundY = SampleGroundY(s.Origin.x, s.Origin.z, s.Origin.y);
            float sdfY = groundY + GroundElevationOffsetMeters;
            float phaseRad = s.StartPhaseRad + s.Elapsed * s.SpinRadPerSec;

            if (s.Pattern == PositionalUltimatePattern.SweepingStraightLines)
            {
                Vector3 dir = s.DirectionXZ.sqrMagnitude > 0.0001f ? s.DirectionXZ.normalized : Vector3.forward;
                Vector3 midPoint = s.Origin + dir * (s.Length * 0.5f);
                float midGroundY = SampleGroundY(midPoint.x, midPoint.z, groundY);
                float laneY = Mathf.Max(groundY, midGroundY) + GroundElevationOffsetMeters;
                Vector3 laneOrigin = new Vector3(s.Origin.x, laneY, s.Origin.z);
                Quaternion laneRot = Quaternion.LookRotation(dir, Vector3.up);

                s.SdfTransform.SetPositionAndRotation(laneOrigin, laneRot);
                s.SdfTransform.localScale = new Vector3(s.Width / SdfLineHalfWidth, 1f, s.Length / SdfLineHalfLength);

                Vector3 sigilCenter = laneOrigin + dir * (s.Length * 0.5f) + Vector3.up * 0.015f;
                s.SigilTransform.SetPositionAndRotation(sigilCenter, laneRot);
                s.SigilTransform.localScale = new Vector3(s.Width * 0.92f, 1f, s.Length);

                if (s.BeamGuideRenderer.enabled)
                {
                    float guideW = Mathf.Clamp(s.Width * Mathf.Lerp(0.10f, 0.28f, progress01), 0.18f, 2.2f);
                    s.BeamGuideTransform.SetPositionAndRotation(laneOrigin + Vector3.up * 0.045f, laneRot);
                    s.BeamGuideTransform.localScale = new Vector3(guideW, guideW, s.Length);
                    if (s.MatBeamGuide != null)
                    {
                        float guideBoost = Mathf.Lerp(0.55f, 1.95f, progress01) * (0.88f + 0.35f * urgency);
                        ApplyBeamEnvelopeColors(s.MatBeamGuide, s.Palette.Primary, s.Palette.Secondary, guideBoost);
                        if (s.MatBeamGuide.HasProperty(PropChargePulse))
                            s.MatBeamGuide.SetFloat(PropChargePulse, progress01 * 1.4f);
                        if (s.MatBeamGuide.HasProperty(PropBeamLengthMeters))
                            s.MatBeamGuide.SetFloat(PropBeamLengthMeters, s.Length);
                    }
                }

                float lensScale = Mathf.Clamp(Mathf.Lerp(s.Width * 0.45f, s.Width * 0.95f, progress01), 1.4f, 12f) * pulse;
                s.ChargeLensTransform.SetPositionAndRotation(laneOrigin + Vector3.up * 0.75f, camRot);
                s.ChargeLensTransform.localScale = new Vector3(lensScale, lensScale, 1f);
            }
            else
            {
                Vector3 center = new Vector3(s.Origin.x, sdfY, s.Origin.z);
                float quadDiameter = (s.OuterRadius * 2f) / SdfCircleOuterRadius;

                s.SdfTransform.SetPositionAndRotation(center, Quaternion.identity);
                s.SdfTransform.localScale = new Vector3(quadDiameter, 1f, quadDiameter);

                float sigilSpinDeg = s.Pattern == PositionalUltimatePattern.ClockRays360
                    ? phaseRad * Mathf.Rad2Deg
                    : s.Elapsed * (s.Pattern == PositionalUltimatePattern.ExpandingShockRings ? 18f : -16f);
                s.SigilTransform.SetPositionAndRotation(center + Vector3.up * 0.015f, Quaternion.AngleAxis(sigilSpinDeg, Vector3.up));
                float sigilDiameter = s.Pattern == PositionalUltimatePattern.ExpandingShockRings
                    ? Mathf.Lerp(s.InnerRadius, s.OuterRadius, progress01) * 2.08f
                    : s.OuterRadius * 2.02f;
                s.SigilTransform.localScale = new Vector3(sigilDiameter, 1f, sigilDiameter);

                if (s.SafeCueRenderer.enabled)
                {
                    float safeDiameter = s.InnerRadius * 1.96f * (0.96f + 0.04f * Mathf.Sin(s.Elapsed * 5.0f));
                    s.SafeCueTransform.SetPositionAndRotation(center + Vector3.up * 0.025f, Quaternion.AngleAxis(-s.Elapsed * 22f, Vector3.up));
                    s.SafeCueTransform.localScale = new Vector3(safeDiameter, 1f, safeDiameter);
                    if (s.MatSafeCue != null)
                    {
                        float cueAlpha = Mathf.Clamp01(Mathf.Lerp(0.30f, 0.56f, progress01) * (0.90f + 0.10f * Mathf.Sin(s.Elapsed * 6f)));
                        SetMaterialAlpha(s.MatSafeCue, s.Palette.SafeTint, cueAlpha);
                        if (s.MatSafeCue.HasProperty(PropEmissionPower))
                            s.MatSafeCue.SetFloat(PropEmissionPower, 1.35f + 0.55f * progress01);
                    }
                }

                float lensScale = Mathf.Clamp(Mathf.Lerp(s.OuterRadius * 0.14f, s.OuterRadius * 0.34f, progress01), 1.6f, 14f) * pulse;
                s.ChargeLensTransform.SetPositionAndRotation(center + Vector3.up * 0.85f, camRot);
                s.ChargeLensTransform.localScale = new Vector3(lensScale, lensScale, 1f);
            }

            if (s.MatSdf != null)
            {
                if (s.MatSdf.HasProperty(PropProgress)) s.MatSdf.SetFloat(PropProgress, progress01);
                if (s.MatSdf.HasProperty(PropDangerPulse)) s.MatSdf.SetFloat(PropDangerPulse, 0.90f + urgency * 1.10f);
                if (s.Pattern == PositionalUltimatePattern.ClockRays360 && s.MatSdf.HasProperty(PropPhaseRad))
                {
                    s.MatSdf.SetFloat(PropPhaseRad, phaseRad);
                }
                float alphaFade = Mathf.Clamp01(progress01 * 5.5f) * 0.94f;
                SetMaterialAlpha(s.MatSdf, s.Palette.Primary, alphaFade);
            }

            if (s.MatSigil != null && s.SigilRenderer.enabled)
            {
                float sigilAlpha = Mathf.Lerp(0.20f, 0.72f, progress01) * (0.85f + 0.30f * urgency);
                SetMaterialAlpha(s.MatSigil, s.Palette.Secondary, sigilAlpha);
                if (s.MatSigil.HasProperty(PropEmissionPower))
                    s.MatSigil.SetFloat(PropEmissionPower, 1.35f + progress01 * 2.0f + urgency * 1.35f);
            }

            if (s.MatChargeLens != null && s.ChargeLensRenderer.enabled)
            {
                float lensAlpha = Mathf.Lerp(0.28f, 0.94f, progress01);
                Color lensColor = Color.Lerp(s.Palette.Primary, s.Palette.Secondary, urgency);
                SetMaterialAlpha(s.MatChargeLens, lensColor, lensAlpha);
                if (s.MatChargeLens.HasProperty(PropEmissionPower))
                    s.MatChargeLens.SetFloat(PropEmissionPower, 1.85f + progress01 * 3.1f + urgency * 1.85f);
            }
        }

        private void ApplyBurstTransformAndUniforms(BurstSlot b, float norm01, Camera cam)
        {
            float expand = 1f - Mathf.Pow(1f - norm01, 2.65f);
            float diameter = b.BaseRadius * 2f * Mathf.Lerp(0.26f, 1.35f, expand);
            Quaternion spin = Quaternion.Euler(b.SpinEulerPerSec * b.Elapsed);
            Vector3 ballCenter = b.GroundPos + Vector3.up * (b.BaseRadius * 0.36f * expand + 0.25f);

            b.FireballTransform.SetPositionAndRotation(ballCenter, spin);
            b.FireballTransform.localScale = Vector3.one * diameter;

            float innerDiameter = diameter * Mathf.Lerp(0.74f, 0.22f, norm01);
            b.InnerCoreTransform.SetPositionAndRotation(ballCenter, Quaternion.Inverse(spin));
            b.InnerCoreTransform.localScale = Vector3.one * innerDiameter;

            if (b.MatFireball != null)
            {
                if (b.MatFireball.HasProperty(PropDissolve)) b.MatFireball.SetFloat(PropDissolve, norm01);
                if (b.MatFireball.HasProperty(PropAlpha)) b.MatFireball.SetFloat(PropAlpha, Mathf.Clamp01(1.12f - norm01 * 0.95f));
                if (b.MatFireball.HasProperty(PropGlowIntensity))
                    b.MatFireball.SetFloat(PropGlowIntensity, Mathf.Lerp(5.4f, 0.9f, norm01));
            }

            if (b.MatInnerCore != null)
            {
                float coreDissolve = Mathf.Clamp01(norm01 * 1.48f);
                if (b.MatInnerCore.HasProperty(PropDissolve)) b.MatInnerCore.SetFloat(PropDissolve, coreDissolve);
                if (b.MatInnerCore.HasProperty(PropAlpha)) b.MatInnerCore.SetFloat(PropAlpha, Mathf.Clamp01(1f - coreDissolve));
            }

            float ringDiameter = b.BaseRadius * 2f * Mathf.Lerp(0.28f, 1.85f, expand);
            b.GroundRingTransform.SetPositionAndRotation(b.GroundPos, Quaternion.identity);
            b.GroundRingTransform.localScale = new Vector3(ringDiameter, 1f, ringDiameter);
            if (b.MatGroundRing != null)
            {
                if (b.MatGroundRing.HasProperty(PropDissolve)) b.MatGroundRing.SetFloat(PropDissolve, norm01);
                SetMaterialAlpha(b.MatGroundRing, b.Palette.Primary, Mathf.Clamp01((1f - norm01) * 1.08f));
            }

            float crestDiameter = ringDiameter * 0.84f;
            b.CrestRingTransform.SetPositionAndRotation(
                b.GroundPos + Vector3.up * (0.04f + b.BaseRadius * 0.16f * expand),
                Quaternion.AngleAxis(b.Elapsed * 42f, Vector3.up));
            b.CrestRingTransform.localScale = new Vector3(crestDiameter, 1f, crestDiameter);
            if (b.MatCrestRing != null)
            {
                if (b.MatCrestRing.HasProperty(PropDissolve)) b.MatCrestRing.SetFloat(PropDissolve, Mathf.Clamp01(norm01 * 1.12f));
                SetMaterialAlpha(b.MatCrestRing, b.Palette.Secondary, Mathf.Clamp01((1f - norm01 * 1.05f) * 0.88f));
            }

            float pillarFade = Mathf.Clamp01(1f - norm01 * 2.15f);
            b.PillarRenderer.enabled = pillarFade > 0.01f;
            if (b.PillarRenderer.enabled)
            {
                float pillarW = Mathf.Clamp(b.BaseRadius * 0.42f * Mathf.Lerp(1.1f, 0.25f, norm01), 0.5f, 12f);
                float pillarH = Mathf.Clamp(b.BaseRadius * 2.4f, 8f, 64f);
                b.PillarTransform.SetPositionAndRotation(b.GroundPos, Quaternion.LookRotation(Vector3.up, Vector3.forward));
                b.PillarTransform.localScale = new Vector3(pillarW, pillarW, pillarH);
                if (b.MatPillar != null)
                {
                    ApplyBeamEnvelopeColors(b.MatPillar, b.Palette.Primary, b.Palette.Secondary, 2.5f * pillarFade);
                    if (b.MatPillar.HasProperty(PropChargePulse)) b.MatPillar.SetFloat(PropChargePulse, pillarFade * 1.5f);
                    if (b.MatPillar.HasProperty(PropBeamLengthMeters)) b.MatPillar.SetFloat(PropBeamLengthMeters, pillarH);
                }
            }

            float flashFade = Mathf.Clamp01(1f - norm01 * 2.8f);
            b.StarLensRenderer.enabled = flashFade > 0.01f;
            if (b.StarLensRenderer.enabled)
            {
                Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
                float flashSize = b.BaseRadius * 3.2f * Mathf.Lerp(0.50f, 1.30f, Mathf.Clamp01(norm01 * 3.2f));
                b.StarLensTransform.SetPositionAndRotation(ballCenter, camRot);
                b.StarLensTransform.localScale = new Vector3(flashSize, flashSize, 1f);
                if (b.MatStarLens != null)
                {
                    SetMaterialAlpha(b.MatStarLens, b.Palette.Secondary, flashFade);
                }
            }
        }

        private void ConfigureTelegraphMaterial(
            Material mat,
            UltimatePalette palette,
            float patternMode,
            float innerRadius,
            float rayCount,
            float rayWidth,
            float phaseRad)
        {
            if (mat == null) return;

            Color hdrPrimary = palette.Primary * 2.2f;
            hdrPrimary.a = 1f;
            Color hdrSecondary = palette.Secondary * 2.8f;
            hdrSecondary.a = 1f;

            if (mat.HasProperty(PropColor)) mat.SetColor(PropColor, hdrPrimary);
            if (mat.HasProperty(PropBaseColor)) mat.SetColor(PropBaseColor, hdrPrimary);
            if (mat.HasProperty(PropSecondaryColor)) mat.SetColor(PropSecondaryColor, hdrSecondary);
            if (mat.HasProperty(PropSafeTint)) mat.SetColor(PropSafeTint, palette.SafeTint);
            if (mat.HasProperty(PropNoiseTex) && _noisePackA != null) mat.SetTexture(PropNoiseTex, _noisePackA);
            if (mat.HasProperty(PropBaseMap) && _noisePackA != null) mat.SetTexture(PropBaseMap, _noisePackA);
            if (mat.HasProperty(PropLutTex) && palette.LutTex != null) mat.SetTexture(PropLutTex, palette.LutTex);
            if (mat.HasProperty(PropPatternMode)) mat.SetFloat(PropPatternMode, patternMode);
            if (mat.HasProperty(PropProgress)) mat.SetFloat(PropProgress, 0f);
            if (mat.HasProperty(PropDangerPulse)) mat.SetFloat(PropDangerPulse, 1.0f);
            if (mat.HasProperty(PropAlpha)) mat.SetFloat(PropAlpha, 0.90f);
            if (mat.HasProperty(PropEdgeSharpness)) mat.SetFloat(PropEdgeSharpness, 30f);
            if (mat.HasProperty(PropScrollSpeed)) mat.SetFloat(PropScrollSpeed, 1.75f);
            if (mat.HasProperty(PropInnerRadius)) mat.SetFloat(PropInnerRadius, Mathf.Clamp(innerRadius, 0.05f, 0.85f));
            if (mat.HasProperty(PropRayCount)) mat.SetFloat(PropRayCount, Mathf.Clamp(rayCount, 2f, 16f));
            if (mat.HasProperty(PropRayWidth)) mat.SetFloat(PropRayWidth, Mathf.Clamp(rayWidth, 0.008f, 0.12f));
            if (mat.HasProperty(PropPhaseRad)) mat.SetFloat(PropPhaseRad, phaseRad);
        }

        private void ConfigureExplosionMaterial(
            Material mat,
            Texture2D lut,
            Color tint,
            float displace,
            float glow,
            Color soot,
            float rimPower,
            float scrollSpeed)
        {
            if (mat == null) return;

            if (mat.HasProperty(PropNoisePackA) && _noisePackA != null) mat.SetTexture(PropNoisePackA, _noisePackA);
            if (mat.HasProperty(PropNoisePackB) && _noisePackB != null) mat.SetTexture(PropNoisePackB, _noisePackB);
            if (mat.HasProperty(PropLutTex) && lut != null) mat.SetTexture(PropLutTex, lut);
            if (mat.HasProperty(PropLutRowV)) mat.SetFloat(PropLutRowV, 0.5f);
            if (mat.HasProperty(PropDissolve)) mat.SetFloat(PropDissolve, 0f);
            if (mat.HasProperty(PropDisplaceStrength)) mat.SetFloat(PropDisplaceStrength, displace);
            if (mat.HasProperty(PropGlowIntensity)) mat.SetFloat(PropGlowIntensity, glow);
            if (mat.HasProperty(PropSootColor)) mat.SetColor(PropSootColor, soot);
            if (mat.HasProperty(PropRimPower)) mat.SetFloat(PropRimPower, rimPower);
            if (mat.HasProperty(PropScrollSpeed)) mat.SetFloat(PropScrollSpeed, scrollSpeed);
            if (mat.HasProperty(PropAlpha)) mat.SetFloat(PropAlpha, 1f);
            if (mat.HasProperty(PropColor)) mat.SetColor(PropColor, tint);
            if (mat.HasProperty(PropBaseColor)) mat.SetColor(PropBaseColor, tint);
            if (mat.HasProperty(PropBaseMap) && _noisePackA != null) mat.SetTexture(PropBaseMap, _noisePackA);
        }

        private void ConfigureBeamMaterial(
            Material mat,
            float beamMode,
            float lengthMeters,
            Color primary,
            Color secondary,
            float coreBoost)
        {
            if (mat == null) return;

            ApplyBeamEnvelopeColors(mat, primary, secondary, coreBoost);
            if (mat.HasProperty(PropMainTex) && _sigilSweepingBeam != null) mat.SetTexture(PropMainTex, _sigilSweepingBeam);
            if (mat.HasProperty(PropBaseMap) && _sigilSweepingBeam != null) mat.SetTexture(PropBaseMap, _sigilSweepingBeam);
            if (mat.HasProperty(PropNoiseTex) && _noisePackA != null) mat.SetTexture(PropNoiseTex, _noisePackA);
            if (mat.HasProperty(PropBeamMode)) mat.SetFloat(PropBeamMode, beamMode);
            if (mat.HasProperty(PropBeamLengthMeters)) mat.SetFloat(PropBeamLengthMeters, Mathf.Max(2f, lengthMeters));
            if (mat.HasProperty(PropUseMainTex)) mat.SetFloat(PropUseMainTex, 0.72f);
            if (mat.HasProperty(PropCoreSharpness)) mat.SetFloat(PropCoreSharpness, 16f);
            if (mat.HasProperty(PropAuraFalloff)) mat.SetFloat(PropAuraFalloff, 2.3f);
            if (mat.HasProperty(PropScrollSpeed)) mat.SetFloat(PropScrollSpeed, 38f);
            if (mat.HasProperty(PropTurbulence)) mat.SetFloat(PropTurbulence, 0.22f);
            if (mat.HasProperty(PropInternalArcIntensity)) mat.SetFloat(PropInternalArcIntensity, 2.6f);
            if (mat.HasProperty(PropBeamPattern)) mat.SetFloat(PropBeamPattern, 4f);
            if (mat.HasProperty(PropMissTipFade)) mat.SetFloat(PropMissTipFade, 0f);
            if (mat.HasProperty(PropDepthIntersectFlare)) mat.SetFloat(PropDepthIntersectFlare, 1.35f);
            if (mat.HasProperty(PropVolumetricSoftness)) mat.SetFloat(PropVolumetricSoftness, 1.15f);
        }

        private void ConfigureAdditiveMaskMaterial(
            Material mat,
            Texture2D mainTex,
            Color tint,
            float emissionPower,
            float distortStrength,
            float alpha)
        {
            if (mat == null) return;

            if (mat.HasProperty(PropMainTex) && mainTex != null) mat.SetTexture(PropMainTex, mainTex);
            if (mat.HasProperty(PropBaseMap) && mainTex != null) mat.SetTexture(PropBaseMap, mainTex);
            if (mat.HasProperty(PropNoiseTex) && _noisePackA != null) mat.SetTexture(PropNoiseTex, _noisePackA);
            Color c = tint;
            c.a = Mathf.Clamp01(alpha);
            if (mat.HasProperty(PropColor)) mat.SetColor(PropColor, c);
            if (mat.HasProperty(PropBaseColor)) mat.SetColor(PropBaseColor, c);
            Color coreC = Color.Lerp(tint, Color.white, 0.72f) * 2.6f;
            coreC.a = 1f;
            if (mat.HasProperty(PropCoreColor)) mat.SetColor(PropCoreColor, coreC);
            if (mat.HasProperty(PropEmissionPower)) mat.SetFloat(PropEmissionPower, emissionPower);
            if (mat.HasProperty(PropDistortStrength)) mat.SetFloat(PropDistortStrength, distortStrength);
            if (mat.HasProperty(PropDissolve)) mat.SetFloat(PropDissolve, 0f);
            if (mat.HasProperty(PropAlpha)) mat.SetFloat(PropAlpha, Mathf.Clamp01(alpha));
        }

        private static void ApplyBeamEnvelopeColors(Material mat, Color primary, Color secondary, float boost)
        {
            if (mat == null) return;
            float b = Mathf.Max(0f, boost);
            Color coreHdr = Color.Lerp(primary, Color.white, 0.72f) * (b * 2.3f);
            coreHdr.a = 1f;
            Color glowHdr = primary * (b * 1.85f);
            glowHdr.a = 1f;
            Color outerHdr = secondary * (b * 1.15f);
            outerHdr.a = 1f;

            if (mat.HasProperty(PropCoreColor)) mat.SetColor(PropCoreColor, coreHdr);
            if (mat.HasProperty(PropGlowColor)) mat.SetColor(PropGlowColor, glowHdr);
            if (mat.HasProperty(PropOuterColor)) mat.SetColor(PropOuterColor, outerHdr);
            if (mat.HasProperty(PropBaseColor)) mat.SetColor(PropBaseColor, glowHdr);
        }

        private static void SetMaterialAlpha(Material mat, Color rgb, float alpha)
        {
            if (mat == null) return;
            float a = Mathf.Clamp01(alpha);
            if (mat.HasProperty(PropAlpha))
            {
                mat.SetFloat(PropAlpha, a);
            }
            else if (mat.HasProperty(PropBaseColor))
            {
                Color c = rgb;
                c.a = a;
                mat.SetColor(PropBaseColor, c);
            }
            else if (mat.HasProperty(PropColor))
            {
                Color c = rgb;
                c.a = a;
                mat.SetColor(PropColor, c);
            }
        }

        private UltimatePalette ResolvePalette(string paletteKey)
        {
            string key = string.IsNullOrWhiteSpace(paletteKey) ? string.Empty : paletteKey.Trim();

            if (key.Length > 0 && key[0] == '#' && ColorUtility.TryParseHtmlString(key, out Color parsed))
            {
                Color secondary = Color.Lerp(parsed, Color.white, 0.35f);
                secondary.a = 1f;
                Texture2D lut = ChooseLutByColor(parsed);
                return new UltimatePalette
                {
                    Primary = parsed,
                    Secondary = secondary,
                    SafeTint = DefaultSafeTint,
                    Soot = new Color(0.04f, 0.03f, 0.04f, 1f),
                    LutTex = lut
                };
            }

            if (ContainsAnyIgnoreCase(key, "acid", "bio", "emerald", "poison", "venom", "toxic", "fungal", "mangrove", "nature", "spore", "selva"))
            {
                return new UltimatePalette
                {
                    Primary = new Color(0.56f, 1.00f, 0.16f, 1f),
                    Secondary = new Color(0.14f, 0.96f, 0.62f, 1f),
                    SafeTint = new Color(0.12f, 0.96f, 0.72f, 0.64f),
                    Soot = new Color(0.03f, 0.05f, 0.03f, 1f),
                    LutTex = _lutAcid != null ? _lutAcid : (_lutThermal != null ? _lutThermal : _lutVoid)
                };
            }

            if (ContainsAnyIgnoreCase(key, "void", "cosmic", "cyan", "arcane", "frost", "ice", "lightning", "storm", "eclipse", "astral", "shadow", "violet"))
            {
                return new UltimatePalette
                {
                    Primary = new Color(0.58f, 0.22f, 1.00f, 1f),
                    Secondary = new Color(0.12f, 0.88f, 1.00f, 1f),
                    SafeTint = DefaultSafeTint,
                    Soot = new Color(0.03f, 0.025f, 0.06f, 1f),
                    LutTex = _lutVoid != null ? _lutVoid : (_lutThermal != null ? _lutThermal : _lutAcid)
                };
            }

            return new UltimatePalette
            {
                Primary = new Color(1.00f, 0.24f, 0.12f, 1f),
                Secondary = new Color(1.00f, 0.72f, 0.18f, 1f),
                SafeTint = DefaultSafeTint,
                Soot = new Color(0.05f, 0.03f, 0.03f, 1f),
                LutTex = _lutThermal != null ? _lutThermal : (_lutVoid != null ? _lutVoid : _lutAcid)
            };
        }

        private Texture2D ChooseLutByColor(Color c)
        {
            if (c.g > c.r * 1.18f && c.g > c.b * 1.18f && _lutAcid != null)
                return _lutAcid;
            if (c.b >= c.r * 0.85f && _lutVoid != null)
                return _lutVoid;
            return _lutThermal != null ? _lutThermal : (_lutVoid != null ? _lutVoid : _lutAcid);
        }

        private int AcquireTelegraphSlotIndex()
        {
            if (_telegraphPool == null || _telegraphPool.Length == 0) return -1;

            int oldestIdx = 0;
            float highestNorm = -1f;
            for (int i = 0; i < _telegraphPool.Length; i++)
            {
                var s = _telegraphPool[i];
                if (!s.Active) return i;
                float norm = s.Elapsed / Mathf.Max(0.05f, s.Duration);
                if (norm > highestNorm)
                {
                    highestNorm = norm;
                    oldestIdx = i;
                }
            }
            DeactivateTelegraphSlot(_telegraphPool[oldestIdx]);
            return oldestIdx;
        }

        private int AcquireBurstSlotIndex()
        {
            if (_burstPool == null || _burstPool.Length == 0) return -1;

            int oldestIdx = 0;
            float highestNorm = -1f;
            for (int i = 0; i < _burstPool.Length; i++)
            {
                var b = _burstPool[i];
                if (!b.Active) return i;
                float norm = b.Elapsed / Mathf.Max(0.05f, b.Duration);
                if (norm > highestNorm)
                {
                    highestNorm = norm;
                    oldestIdx = i;
                }
            }
            DeactivateBurstSlot(_burstPool[oldestIdx]);
            return oldestIdx;
        }

        private void DeactivateTelegraphSlot(TelegraphSlot s)
        {
            s.Active = false;
            s.Elapsed = 0f;
            s.CasterTransform = null;
            s.HadCaster = false;
            s.FollowCaster = false;
            s.CasterLocalOffset = Vector3.zero;
            s.PromptKey = string.Empty;
            if (s.Root != null) s.Root.SetActive(false);
        }

        private void DeactivateBurstSlot(BurstSlot b)
        {
            b.Active = false;
            b.Elapsed = 0f;
            if (b.Root != null) b.Root.SetActive(false);
        }

        private void RefreshReadout()
        {
            bool found = false;
            string promptKey = string.Empty;
            float progress01 = 0f;
            float remainingSec = float.MaxValue;
            PositionalUltimatePattern pattern = PositionalUltimatePattern.SafePocketCircles;

            if (_telegraphPool != null)
            {
                for (int i = 0; i < _telegraphPool.Length; i++)
                {
                    var s = _telegraphPool[i];
                    if (s == null || !s.Active) continue;

                    float rem = Mathf.Max(0f, s.Duration - s.Elapsed);
                    if (!found || rem < remainingSec)
                    {
                        found = true;
                        remainingSec = rem;
                        progress01 = Mathf.Clamp01(s.Elapsed / Mathf.Max(0.05f, s.Duration));
                        promptKey = s.PromptKey ?? string.Empty;
                        pattern = s.Pattern;
                    }
                }
            }

            _hasActiveUltimateTelegraph = found;
            _activePromptKey = found ? promptKey : string.Empty;
            _activeProgress01 = found ? progress01 : 0f;
            _activeRemainingSec = found ? remainingSec : 0f;
            _activePattern = pattern;
        }

        private void ClearReadout()
        {
            _hasActiveUltimateTelegraph = false;
            _activePromptKey = string.Empty;
            _activeProgress01 = 0f;
            _activeRemainingSec = 0f;
            _activePattern = PositionalUltimatePattern.SafePocketCircles;
        }

        private float SampleGroundY(float x, float z, float fallbackY)
        {
            if (_groundSampler != null)
            {
                float sampled = _groundSampler(x, z);
                if (!float.IsNaN(sampled) && !float.IsInfinity(sampled))
                {
                    return sampled;
                }
            }
            return SanitizeFinite(fallbackY, 0f);
        }

        private static Camera ResolveActiveCamera()
        {
            return Camera.main;
        }

        private static bool ContainsAnyIgnoreCase(string source, params string[] tokens)
        {
            if (string.IsNullOrEmpty(source) || tokens == null) return false;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (source.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static float SanitizeFinite(float value, float fallback)
        {
            return (!float.IsNaN(value) && !float.IsInfinity(value)) ? value : fallback;
        }

        private static Vector3 SanitizeVector3(Vector3 value, Vector3 fallback)
        {
            if (float.IsNaN(value.x) || float.IsInfinity(value.x)
                || float.IsNaN(value.y) || float.IsInfinity(value.y)
                || float.IsNaN(value.z) || float.IsInfinity(value.z))
            {
                return fallback;
            }
            return value;
        }

        private static Vector3 SanitizeDirectionXZ(Vector3 dirXZ, Vector3 fallback)
        {
            Vector3 flat = new Vector3(
                SanitizeFinite(dirXZ.x, 0f),
                0f,
                SanitizeFinite(dirXZ.z, 0f));
            if (flat.sqrMagnitude > 0.0001f)
                return flat.normalized;

            Vector3 fb = new Vector3(
                SanitizeFinite(fallback.x, 0f),
                0f,
                SanitizeFinite(fallback.z, 1f));
            if (fb.sqrMagnitude > 0.0001f)
                return fb.normalized;

            return Vector3.forward;
        }

        private static GameObject CreatePooledMeshChild(
            string childName,
            Transform parent,
            Mesh mesh,
            Material material,
            out MeshFilter mf,
            out MeshRenderer mr)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(parent, worldPositionStays: false);
            mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        private static Mesh BuildXzQuadMesh(string meshName, float minX, float maxX, float minZ, float maxZ)
        {
            var mesh = new Mesh
            {
                name = meshName,
                vertices = new[]
                {
                    new Vector3(minX, 0f, minZ),
                    new Vector3(maxX, 0f, minZ),
                    new Vector3(maxX, 0f, maxZ),
                    new Vector3(minX, 0f, maxZ)
                },
                normals = new[]
                {
                    Vector3.up, Vector3.up, Vector3.up, Vector3.up
                },
                uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f)
                },
                colors = new[]
                {
                    Color.white, Color.white, Color.white, Color.white
                },
                triangles = new[] { 0, 2, 1, 0, 3, 2 }
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildXyQuadMesh(string meshName)
        {
            var mesh = new Mesh
            {
                name = meshName,
                vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f)
                },
                normals = new[]
                {
                    Vector3.back, Vector3.back, Vector3.back, Vector3.back
                },
                uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f)
                },
                colors = new[]
                {
                    Color.white, Color.white, Color.white, Color.white
                },
                triangles = new[] { 0, 2, 1, 0, 3, 2 }
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildBeamCrossMesh(string meshName)
        {
            const int planes = 3;
            var verts = new Vector3[planes * 4];
            var normals = new Vector3[planes * 4];
            var uvs = new Vector2[planes * 4];
            var colors = new Color[planes * 4];
            var tris = new int[planes * 6];

            for (int p = 0; p < planes; p++)
            {
                float angle = p * 60f * Mathf.Deg2Rad;
                Vector3 side = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 0.5f;
                Vector3 normal = new Vector3(-Mathf.Sin(angle), Mathf.Cos(angle), 0f);

                int v = p * 4;
                verts[v + 0] = -side;
                verts[v + 1] = side;
                verts[v + 2] = side + Vector3.forward;
                verts[v + 3] = -side + Vector3.forward;

                normals[v + 0] = normal;
                normals[v + 1] = normal;
                normals[v + 2] = normal;
                normals[v + 3] = normal;

                // U along +Z (0..1) and V across width (0..1), matching PD_CosmicLaserBeamHDR.
                uvs[v + 0] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(0f, 1f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(1f, 0f);

                colors[v + 0] = Color.white;
                colors[v + 1] = Color.white;
                colors[v + 2] = Color.white;
                colors[v + 3] = Color.white;

                int t = p * 6;
                tris[t + 0] = v + 0;
                tris[t + 1] = v + 2;
                tris[t + 2] = v + 1;
                tris[t + 3] = v + 0;
                tris[t + 4] = v + 3;
                tris[t + 5] = v + 2;
            }

            var mesh = new Mesh
            {
                name = meshName,
                vertices = verts,
                normals = normals,
                uv = uvs,
                colors = colors,
                triangles = tris
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSmoothSphereMesh(string meshName, int lonSegs, int latSegs)
        {
            int lon = Mathf.Max(8, lonSegs);
            int lat = Mathf.Max(6, latSegs);
            int vertCount = (lon + 1) * (lat + 1);
            var verts = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var colors = new Color[vertCount];
            var tris = new int[lon * lat * 6];

            int vi = 0;
            for (int y = 0; y <= lat; y++)
            {
                float v = y / (float)lat;
                float phi = v * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int x = 0; x <= lon; x++)
                {
                    float u = x / (float)lon;
                    float theta = u * Mathf.PI * 2f;
                    float nx = Mathf.Cos(theta) * sinPhi;
                    float ny = cosPhi;
                    float nz = Mathf.Sin(theta) * sinPhi;
                    var n = new Vector3(nx, ny, nz);

                    verts[vi] = n * 0.5f;
                    normals[vi] = n;
                    uvs[vi] = new Vector2(u, v);
                    colors[vi] = Color.white;
                    vi++;
                }
            }

            int ti = 0;
            int stride = lon + 1;
            for (int y = 0; y < lat; y++)
            {
                for (int x = 0; x < lon; x++)
                {
                    int i0 = y * stride + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;

                    tris[ti++] = i0;
                    tris[ti++] = i2;
                    tris[ti++] = i1;
                    tris[ti++] = i1;
                    tris[ti++] = i2;
                    tris[ti++] = i3;
                }
            }

            var mesh = new Mesh
            {
                name = meshName,
                vertices = verts,
                normals = normals,
                uv = uvs,
                colors = colors,
                triangles = tris
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void DestroyMesh(ref Mesh mesh)
        {
            if (mesh != null)
            {
                DestroyAsset(mesh);
                mesh = null;
            }
        }

        private static void DestroyAsset(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }
    }
}
