using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    public enum DoorFrameAuraStyle
    {
        Auto = 0,
        StainedGlassArch = 1,
        GothicArchedPortal = 2,
        ImperialDoubleGate = 3,
        CosmicPortalArch = 4
    }

    /// <summary>
    /// Subtle, translucent pulsing perimeter aura for Aurea-Nexo doors.
    /// Hugs each door FBX's real arch opening contour (leaving the doorway 100% open),
    /// combining two tapered pulsing energy ribbons, sparse arch-emitted ethereal wisps,
    /// twinkling floating motes, and a single soft dual-harmonic point light.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DoorFrameAuraVfxController : MonoBehaviour
    {
        public const string ChildRootName = "DoorFrameAuraVfx";

        private const string OrbitRibbonResourcePath = "Shaders/VFX/VFX_SpaceOrbitRibbon";
        private const string OrbitRibbonShaderName = "PlanetDiscover/VFX/SpaceOrbitRibbon";
        private const string MicroParticleResourcePath = "Shaders/VFX/VFX_SkillMicroParticle";
        private const string MicroParticleShaderName = "PlanetDiscover/VFX/SkillMicroParticle";

        private const string OuterHaloName = "ArchAura_OuterHalo";
        private const string InnerRimName = "ArchAura_InnerRim";
        private const string SoftWispsName = "ArchAura_SoftWisps";
        private const string FloatingMotesName = "ArchAura_FloatingMotes";
        private const string PulseLightName = "DoorAura_PulseLight";
        private const string LegacyBeaconLightName = "PortalSoftBeaconLight";

        private const int LeftJambSegments = 8;
        private const int ArchCurveSegments = 22; // Total = 39 points (vertex 19 sits exactly on the apex)
        private const int RightJambSegments = 8;
        private const int TotalContourPoints = LeftJambSegments + ArchCurveSegments + RightJambSegments + 1;

        private const float CullDistanceMeters = 38f;
        private const float CullCheckIntervalSeconds = 0.35f;
        // Sits just forward of each door FBX's frontmost stone relief (keystone/plinth) so ZTest LEqual ribbons never clip.
        private const float FrontZPaddingMeters = 0.03f;

        private const float WispEmitRatePerSec = 3.5f;
        private const int WispMaxParticles = 16;
        private const float WispPeakAlphaCap = 0.21f;

        private const float MoteEmitRatePerSec = 6.0f;
        private const int MoteMaxParticles = 24;

        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int PulseSpeedPropId = Shader.PropertyToID("_PulseSpeed");
        private static readonly int PulseFreqPropId = Shader.PropertyToID("_PulseFreq");
        private static readonly int CoreSharpnessPropId = Shader.PropertyToID("_CoreSharpness");

        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private static readonly int ShapeModePropId = Shader.PropertyToID("_ShapeMode");
        private static readonly int EmissionPowerPropId = Shader.PropertyToID("_EmissionPower");
        private static readonly int CoreBoostPropId = Shader.PropertyToID("_CoreBoost");
        private static readonly int SoftnessPropId = Shader.PropertyToID("_Softness");
        private static readonly int TwinkleSpeedPropId = Shader.PropertyToID("_TwinkleSpeed");

        private static readonly string[] IgnoredBoundsTokens =
        {
            ChildRootName,
            "EtherealAssetMistAura",
            "CosmicPortalArch_AnimatedVortexVfx",
            "Fallback",
            "Light",
            "Label",
            "Ring",
            "Rim",
            "Vortex",
            "Mist"
        };

        private struct DoorArchProfile
        {
            public DoorFrameAuraStyle Style;
            public float CenterX;
            public float ArchBottomY;
            public float HalfWidth;
            public float SpringHeight;
            public float ApexHeight;
            public float FrontZ;
            public bool PointedGothic;
            public Color PrimaryColor;
            public Color SecondaryColor;
            public float IntensityScale;
        }

        private GameObject _vfxRoot;
        private LineRenderer _outerHaloLr;
        private LineRenderer _innerRimLr;
        private ParticleSystem _softWispsPs;
        private ParticleSystem _floatingMotesPs;
        private Light _pulseLight;
        private bool _ownsPulseLight;

        private Material _outerHaloMat;
        private Material _innerRimMat;
        private Material _softWispsMat;
        private Material _floatingMotesMat;

        private DoorArchProfile _profile;
        private bool _isConfigured;
        private bool _hasPrewarmed;
        private float _intensity01 = 1f;
        private float _pulseClock;
        private float _phaseOffset;
        private float _wispEmitAccum;
        private float _moteEmitAccum;
        private int _moteSpawnCounter;
        private uint _rngState;

        private bool _isCulled;
        private float _cullCheckTimer;
        private float _cullLightFactor = 1f;

        private readonly Vector3[] _contourPointsBuffer = new Vector3[TotalContourPoints];

        public DoorFrameAuraStyle ResolvedStyle => _profile.Style;
        public bool HasPulsingLight => _pulseLight != null && _pulseLight.enabled && _pulseLight.gameObject.activeInHierarchy;
        public bool HasPerimeterAura => (_outerHaloLr != null && _outerHaloLr.enabled) || (_innerRimLr != null && _innerRimLr.enabled);
        public bool HasFloatingParticles => (_softWispsPs != null && _softWispsPs.gameObject.activeInHierarchy) || (_floatingMotesPs != null && _floatingMotesPs.gameObject.activeInHierarchy);
        public float MeasuredArchWidth => _profile.HalfWidth * 2f;
        public float MeasuredArchHeight => _profile.ApexHeight;

        /// <summary>
        /// Idempotently attaches or reconfigures the door-frame aura on the given door slot root.
        /// </summary>
        public static DoorFrameAuraVfxController Attach(
            GameObject doorSlotRoot,
            string modelHint = null,
            Color? primaryOverride = null,
            Color? secondaryOverride = null)
        {
            if (doorSlotRoot == null) return null;

            DoorFrameAuraVfxController ctrl = doorSlotRoot.GetComponent<DoorFrameAuraVfxController>();
            if (ctrl == null)
                ctrl = doorSlotRoot.AddComponent<DoorFrameAuraVfxController>();

            ctrl.Configure(modelHint, primaryOverride, secondaryOverride);
            return ctrl;
        }

        public void SetDynamicIntensity(float intensity01)
        {
            _intensity01 = Mathf.Clamp01(intensity01);
            if (_isConfigured)
                ApplyPulseVisuals();
        }

        /// <summary>
        /// Advances the breath pulse timer and emits/simulates arch particles deterministically.
        /// Safe to call in EditMode tests and batchmode capture harnesses.
        /// </summary>
        public void StepSimulation(float dt)
        {
            if (dt <= 0f || !_isConfigured) return;

            const float maxSubStep = 0.1f;
            const int maxSteps = 60;

            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / maxSubStep), 1, maxSteps);
            float stepDt = dt / steps;
            bool simulateParticles = !Application.isPlaying;

            for (int i = 0; i < steps; i++)
            {
                _pulseClock += stepDt;

                if (!_isCulled && _intensity01 > 0.01f)
                    EmitParticlesForDelta(stepDt);

                if (simulateParticles)
                {
                    if (_softWispsPs != null)
                        _softWispsPs.Simulate(stepDt, false, false, false);
                    if (_floatingMotesPs != null)
                        _floatingMotesPs.Simulate(stepDt, false, false, false);
                }
            }

            ApplyPulseVisuals();
        }

        private void Update()
        {
            if (!_isConfigured || !Application.isPlaying) return;

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;

            _cullCheckTimer -= dt;
            if (_cullCheckTimer <= 0f)
            {
                _cullCheckTimer = CullCheckIntervalSeconds;
                UpdateCameraCulling();
            }

            float targetLightFactor = _isCulled ? 0.15f : 1f;
            _cullLightFactor = Mathf.MoveTowards(_cullLightFactor, targetLightFactor, dt * 2.5f);

            _pulseClock += dt;
            if (!_isCulled && _intensity01 > 0.01f)
                EmitParticlesForDelta(dt);

            ApplyPulseVisuals();
        }

        private void OnDestroy()
        {
            DestroyOwnedMaterial(ref _outerHaloMat);
            DestroyOwnedMaterial(ref _innerRimMat);
            DestroyOwnedMaterial(ref _softWispsMat);
            DestroyOwnedMaterial(ref _floatingMotesMat);
        }

        private void Configure(string modelHint, Color? primaryOverride, Color? secondaryOverride)
        {
            InitializeDeterministicSeeds();

            bool hasMeshBounds = MeasureDoorMeshLocalBounds(transform, out Vector3 minLocal, out Vector3 maxLocal);
            DoorFrameAuraStyle style = ResolveDoorStyle(modelHint, transform);
            _profile = BuildArchProfile(style, hasMeshBounds, minLocal, maxLocal, primaryOverride, secondaryOverride);

            EnsureHierarchyAndLayers();
            UpdateContourGeometry();
            ApplyMaterialProperties();
            ConfigurePulseLight();

            if (!_hasPrewarmed && _intensity01 > 0.01f)
            {
                _hasPrewarmed = true;
                PrewarmInitialParticles();
            }

            _isConfigured = true;
            _cullCheckTimer = 0f;
            ApplyPulseVisuals();
        }

        private void InitializeDeterministicSeeds()
        {
            int hash = 17;
            string n = gameObject != null ? gameObject.name : string.Empty;
            for (int i = 0; i < n.Length; i++)
                hash = hash * 31 + n[i];

            uint unsignedHash = hash == 0 ? 0x9E3779B9u : unchecked((uint)hash);
            _phaseOffset = (unsignedHash % 1000u) / 1000f * (Mathf.PI * 2f);
            if (_rngState == 0u)
                _rngState = unsignedHash ^ 0xA511E9B3u;
        }

        private void UpdateCameraCulling()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                _isCulled = false;
                return;
            }

            float distSq = (cam.transform.position - transform.position).sqrMagnitude;
            _isCulled = distSq > CullDistanceMeters * CullDistanceMeters;
        }

        private void EnsureHierarchyAndLayers()
        {
            if (_vfxRoot == null)
            {
                Transform existing = transform.Find(ChildRootName);
                if (existing != null)
                {
                    // Remove stale duplicates before creating a clean managed hierarchy.
                    existing.gameObject.SetActive(false);
                    DestroyObjectSafe(existing.gameObject);
                }

                _vfxRoot = new GameObject(ChildRootName);
                _vfxRoot.transform.SetParent(transform, false);
                _vfxRoot.transform.localPosition = Vector3.zero;
                _vfxRoot.transform.localRotation = Quaternion.identity;
                _vfxRoot.transform.localScale = Vector3.one;
            }

            Shader ribbonShader = LoadValidShader(OrbitRibbonResourcePath, OrbitRibbonShaderName);
            Shader particleShader = LoadValidShader(MicroParticleResourcePath, MicroParticleShaderName);

            if (ribbonShader != null)
            {
                if (_outerHaloMat == null)
                {
                    _outerHaloMat = new Material(ribbonShader) { name = "PD_DoorFrameAura_OuterHalo_Mat" };
                }
                if (_innerRimMat == null)
                {
                    _innerRimMat = new Material(ribbonShader) { name = "PD_DoorFrameAura_InnerRim_Mat" };
                }

                _outerHaloLr = EnsureRibbonLayer(OuterHaloName, _outerHaloMat, sortingOrder: 80);
                _innerRimLr = EnsureRibbonLayer(InnerRimName, _innerRimMat, sortingOrder: 84);
            }
            else
            {
                DisableExistingRendererChild(OuterHaloName);
                DisableExistingRendererChild(InnerRimName);
                _outerHaloLr = null;
                _innerRimLr = null;
            }

            if (particleShader != null)
            {
                if (_softWispsMat == null)
                {
                    _softWispsMat = new Material(particleShader) { name = "PD_DoorFrameAura_SoftWisps_Mat" };
                }
                if (_floatingMotesMat == null)
                {
                    _floatingMotesMat = new Material(particleShader) { name = "PD_DoorFrameAura_FloatingMotes_Mat" };
                }

                _softWispsPs = EnsureParticleLayer(
                    SoftWispsName,
                    _softWispsMat,
                    WispMaxParticles,
                    defaultLife: 2.6f,
                    sortingOrder: 88,
                    isWisp: true);

                _floatingMotesPs = EnsureParticleLayer(
                    FloatingMotesName,
                    _floatingMotesMat,
                    MoteMaxParticles,
                    defaultLife: 3.4f,
                    sortingOrder: 92,
                    isWisp: false);
            }
            else
            {
                DisableExistingRendererChild(SoftWispsName);
                DisableExistingRendererChild(FloatingMotesName);
                _softWispsPs = null;
                _floatingMotesPs = null;
            }

            if (_pulseLight == null)
            {
                Light reused = FindReusableBeaconLight();
                if (reused != null)
                {
                    _pulseLight = reused;
                    _ownsPulseLight = false;
                }
                else
                {
                    GameObject lightGo = new GameObject(PulseLightName);
                    lightGo.transform.SetParent(_vfxRoot.transform, false);
                    _pulseLight = lightGo.AddComponent<Light>();
                    _ownsPulseLight = true;
                }
            }
        }

        private LineRenderer EnsureRibbonLayer(string childName, Material mat, int sortingOrder)
        {
            Transform child = _vfxRoot.transform.Find(childName);
            GameObject go;
            if (child == null)
            {
                go = new GameObject(childName);
                go.transform.SetParent(_vfxRoot.transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
            }
            else
            {
                go = child.gameObject;
            }

            LineRenderer lr = go.GetComponent<LineRenderer>();
            if (lr == null)
                lr = go.AddComponent<LineRenderer>();

            lr.enabled = true;
            lr.useWorldSpace = false;
            lr.loop = false;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.allowOcclusionWhenDynamic = true;
            lr.numCapVertices = 0;
            lr.numCornerVertices = 4;
            lr.sortingOrder = sortingOrder;
            lr.sharedMaterial = mat;

            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.11f),
                    new GradientAlphaKey(1f, 0.89f),
                    new GradientAlphaKey(0f, 1f)
                });
            lr.colorGradient = grad;

            return lr;
        }

        private ParticleSystem EnsureParticleLayer(
            string childName,
            Material mat,
            int maxParticles,
            float defaultLife,
            int sortingOrder,
            bool isWisp)
        {
            Transform child = _vfxRoot.transform.Find(childName);
            GameObject go;
            if (child == null)
            {
                go = new GameObject(childName);
                go.transform.SetParent(_vfxRoot.transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
            }
            else
            {
                go = child.gameObject;
            }

            ParticleSystem ps = go.GetComponent<ParticleSystem>();
            if (ps == null)
                ps = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.maxParticles = maxParticles;
            main.startLifetime = defaultLife;
            main.startSpeed = 0f;
            main.startSize = isWisp ? 0.56f : 0.10f;
            main.startColor = Color.white;
            main.gravityModifier = 0f;

            // Emission is driven strictly along the arch curve via Emit(EmitParams, 1).
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient alphaGrad = new Gradient();
            alphaGrad.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                isWisp
                    ? new GradientAlphaKey[]
                    {
                        new GradientAlphaKey(0f, 0f),
                        new GradientAlphaKey(1f, 0.25f),
                        new GradientAlphaKey(0.78f, 0.65f),
                        new GradientAlphaKey(0f, 1f)
                    }
                    : new GradientAlphaKey[]
                    {
                        new GradientAlphaKey(0f, 0f),
                        new GradientAlphaKey(1f, 0.18f),
                        new GradientAlphaKey(0.90f, 0.72f),
                        new GradientAlphaKey(0f, 1f)
                    });
            col.color = new ParticleSystem.MinMaxGradient(alphaGrad);

            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            AnimationCurve curve = isWisp
                ? new AnimationCurve(
                    new Keyframe(0f, 0.60f),
                    new Keyframe(0.35f, 1.05f),
                    new Keyframe(1f, 0.80f))
                : new AnimationCurve(
                    new Keyframe(0f, 0.45f),
                    new Keyframe(0.22f, 1.00f),
                    new Keyframe(0.72f, 0.88f),
                    new Keyframe(1f, 0.20f));
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.enabled = true;
                psr.renderMode = ParticleSystemRenderMode.Billboard;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                psr.sortingOrder = sortingOrder;
                psr.sharedMaterial = mat;
            }

            if (Application.isPlaying && !ps.isPlaying)
                ps.Play(false);

            return ps;
        }

        private void DisableExistingRendererChild(string childName)
        {
            if (_vfxRoot == null) return;
            Transform child = _vfxRoot.transform.Find(childName);
            if (child == null) return;

            Renderer r = child.GetComponent<Renderer>();
            if (r != null) r.enabled = false;
            child.gameObject.SetActive(false);
        }

        private Light FindReusableBeaconLight()
        {
            Light[] lights = GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                Light lt = lights[i];
                if (lt == null) continue;
                if (IsUnderForeignVfxSubtree(lt.transform, transform)) continue;
                if (string.Equals(lt.gameObject.name, LegacyBeaconLightName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(lt.gameObject.name, PulseLightName, StringComparison.OrdinalIgnoreCase))
                {
                    return lt;
                }
            }

            return null;
        }

        private static bool IsUnderForeignVfxSubtree(Transform candidate, Transform stopRoot)
        {
            Transform cur = candidate;
            while (cur != null && cur != stopRoot)
            {
                string n = cur.name;
                // Skip any DoorFrameAuraVfx subtree so a stale child pending deferred Destroy() is never reused.
                if (ContainsOrdinalIgnoreCase(n, ChildRootName)
                    || ContainsOrdinalIgnoreCase(n, "EtherealAssetMistAura")
                    || ContainsOrdinalIgnoreCase(n, "CosmicPortalArch_AnimatedVortexVfx"))
                {
                    return true;
                }
                cur = cur.parent;
            }
            return false;
        }

        private void UpdateContourGeometry()
        {
            float heightScale = Mathf.Clamp(_profile.ApexHeight / 4.7f, 0.72f, 1.15f);

            if (_outerHaloLr != null)
            {
                FillContourPoints(_profile, _profile.FrontZ, _contourPointsBuffer);
                _outerHaloLr.positionCount = TotalContourPoints;
                _outerHaloLr.SetPositions(_contourPointsBuffer);
                _outerHaloLr.widthCurve = BuildTaperedWidthCurve(0.49f * heightScale);
            }

            if (_innerRimLr != null)
            {
                FillContourPoints(_profile, _profile.FrontZ + 0.03f, _contourPointsBuffer);
                _innerRimLr.positionCount = TotalContourPoints;
                _innerRimLr.SetPositions(_contourPointsBuffer);
                _innerRimLr.widthCurve = BuildTaperedWidthCurve(0.145f * heightScale);
            }
        }

        private static AnimationCurve BuildTaperedWidthCurve(float crownWidth)
        {
            return new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.12f, crownWidth * 0.78f),
                new Keyframe(0.50f, crownWidth),
                new Keyframe(0.88f, crownWidth * 0.78f),
                new Keyframe(1f, 0f));
        }

        private void ApplyMaterialProperties()
        {
            if (_outerHaloMat != null)
            {
                if (_outerHaloMat.HasProperty(PulseSpeedPropId))
                    _outerHaloMat.SetFloat(PulseSpeedPropId, 0.45f);
                if (_outerHaloMat.HasProperty(PulseFreqPropId))
                    _outerHaloMat.SetFloat(PulseFreqPropId, 3.0f);
                if (_outerHaloMat.HasProperty(CoreSharpnessPropId))
                    _outerHaloMat.SetFloat(CoreSharpnessPropId, 10.0f);
            }

            if (_innerRimMat != null)
            {
                if (_innerRimMat.HasProperty(PulseSpeedPropId))
                    _innerRimMat.SetFloat(PulseSpeedPropId, 0.78f);
                if (_innerRimMat.HasProperty(PulseFreqPropId))
                    _innerRimMat.SetFloat(PulseFreqPropId, 4.8f);
                if (_innerRimMat.HasProperty(CoreSharpnessPropId))
                    _innerRimMat.SetFloat(CoreSharpnessPropId, 26.0f);
            }

            if (_softWispsMat != null)
            {
                if (_softWispsMat.HasProperty(ColorPropId))
                    _softWispsMat.SetColor(ColorPropId, Color.white);
                if (_softWispsMat.HasProperty(ShapeModePropId))
                    _softWispsMat.SetFloat(ShapeModePropId, 4.0f); // Wisp (hard circular discard)
                if (_softWispsMat.HasProperty(EmissionPowerPropId))
                    _softWispsMat.SetFloat(EmissionPowerPropId, 0.85f);
                if (_softWispsMat.HasProperty(CoreBoostPropId))
                    _softWispsMat.SetFloat(CoreBoostPropId, 0.25f);
                if (_softWispsMat.HasProperty(SoftnessPropId))
                    _softWispsMat.SetFloat(SoftnessPropId, 2.0f);
                if (_softWispsMat.HasProperty(TwinkleSpeedPropId))
                    _softWispsMat.SetFloat(TwinkleSpeedPropId, 0.8f);
            }

            if (_floatingMotesMat != null)
            {
                if (_floatingMotesMat.HasProperty(ColorPropId))
                    _floatingMotesMat.SetColor(ColorPropId, Color.white);
                if (_floatingMotesMat.HasProperty(ShapeModePropId))
                    _floatingMotesMat.SetFloat(ShapeModePropId, 2.0f); // 4-point star (hard circular discard)
                if (_floatingMotesMat.HasProperty(EmissionPowerPropId))
                    _floatingMotesMat.SetFloat(EmissionPowerPropId, 1.25f);
                if (_floatingMotesMat.HasProperty(CoreBoostPropId))
                    _floatingMotesMat.SetFloat(CoreBoostPropId, 0.70f);
                if (_floatingMotesMat.HasProperty(SoftnessPropId))
                    _floatingMotesMat.SetFloat(SoftnessPropId, 2.0f);
                if (_floatingMotesMat.HasProperty(TwinkleSpeedPropId))
                    _floatingMotesMat.SetFloat(TwinkleSpeedPropId, 3.4f);
            }
        }

        private void ConfigurePulseLight()
        {
            if (_pulseLight == null) return;

            _pulseLight.type = LightType.Point;
            _pulseLight.shadows = LightShadows.None;
            _pulseLight.range = 8.2f;
            _pulseLight.color = Color.Lerp(_profile.PrimaryColor, _profile.SecondaryColor, 0.22f);

            Vector3 desiredDoorLocal = new Vector3(
                _profile.CenterX,
                _profile.ArchBottomY + _profile.ApexHeight * 0.56f,
                _profile.FrontZ + 0.85f);

            if (_ownsPulseLight || _pulseLight.transform.parent == _vfxRoot.transform)
            {
                _pulseLight.transform.localPosition = desiredDoorLocal;
            }
            else if (_pulseLight.transform.parent != null)
            {
                Vector3 worldPos = transform.TransformPoint(desiredDoorLocal);
                _pulseLight.transform.localPosition = _pulseLight.transform.parent.InverseTransformPoint(worldPos);
            }
        }

        private void ApplyPulseVisuals()
        {
            float breath = Mathf.Sin(_pulseClock * 1.35f + _phaseOffset) * 0.65f
                + Mathf.Sin(_pulseClock * 2.9f + _phaseOffset * 1.7f) * 0.35f;
            float breath01 = 0.5f + 0.5f * breath;
            float effectiveScale = _intensity01 * _profile.IntensityScale;

            if (_outerHaloMat != null && _outerHaloMat.HasProperty(BaseColorPropId))
            {
                Color outerCol = _profile.PrimaryColor;
                outerCol.a = Mathf.Lerp(0.16f, 0.32f, breath01) * effectiveScale;
                _outerHaloMat.SetColor(BaseColorPropId, outerCol);
            }

            if (_innerRimMat != null && _innerRimMat.HasProperty(BaseColorPropId))
            {
                Color innerCol = _profile.SecondaryColor;
                innerCol.a = Mathf.Lerp(0.26f, 0.48f, breath01) * effectiveScale;
                _innerRimMat.SetColor(BaseColorPropId, innerCol);
            }

            if (_pulseLight != null)
            {
                // Base 2.09 * EnvironmentAccentLightScale (0.55) = 1.15; wave +/-0.52 -> [0.85, 1.45] * styleScale.
                float intensity = EnchantedLookRules.AccentLight(2.09f, 1f + breath * 0.52f)
                    * effectiveScale
                    * _cullLightFactor;
                _pulseLight.intensity = Mathf.Max(0f, intensity);
                _pulseLight.enabled = intensity > 0.005f;
            }
        }

        private void PrewarmInitialParticles()
        {
            const int initialWisps = 3;
            const int initialMotes = 5;

            for (int i = 0; i < initialWisps; i++)
                EmitSingleWisp();
            for (int i = 0; i < initialMotes; i++)
                EmitSingleMote();
        }

        private void EmitParticlesForDelta(float dt)
        {
            float emitScale = Mathf.Clamp01(_intensity01);

            if (_softWispsPs != null)
            {
                _wispEmitAccum += dt * WispEmitRatePerSec * emitScale;
                while (_wispEmitAccum >= 1f)
                {
                    _wispEmitAccum -= 1f;
                    if (_softWispsPs.particleCount < WispMaxParticles)
                        EmitSingleWisp();
                }
            }

            if (_floatingMotesPs != null)
            {
                _moteEmitAccum += dt * MoteEmitRatePerSec * emitScale;
                while (_moteEmitAccum >= 1f)
                {
                    _moteEmitAccum -= 1f;
                    if (_floatingMotesPs.particleCount < MoteMaxParticles)
                        EmitSingleMote();
                }
            }
        }

        private void EmitSingleWisp()
        {
            if (_softWispsPs == null) return;

            float u = NextRange(0.05f, 0.95f);
            Vector3 pos = EvaluateArchPoint(_profile, u, _profile.FrontZ + NextRange(-0.02f, 0.14f), out Vector3 outwardNormal);
            pos += outwardNormal * NextRange(-0.03f, 0.10f);

            float speed = NextRange(0.08f, 0.22f);
            Vector3 vel = (outwardNormal * 0.65f + Vector3.up * 0.76f + Vector3.forward * NextRange(0.05f, 0.25f)).normalized * speed;

            float tintMix = NextRange(0f, 0.55f);
            Color tint = Color.Lerp(_profile.PrimaryColor, _profile.SecondaryColor, tintMix);
            float alpha = Mathf.Min(WispPeakAlphaCap, NextRange(0.13f, WispPeakAlphaCap) * _intensity01 * _profile.IntensityScale);
            tint.a = alpha;

            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startSize = NextRange(0.42f, 0.72f),
                startLifetime = NextRange(1.8f, 2.6f),
                startColor = tint,
                rotation = NextRange(0f, 360f),
                angularVelocity = NextRange(-14f, 14f),
                applyShapeToPosition = false
            };

            _softWispsPs.Emit(ep, 1);
        }

        private void EmitSingleMote()
        {
            if (_floatingMotesPs == null) return;

            float u = NextRange(0.04f, 0.96f);
            Vector3 pos = EvaluateArchPoint(_profile, u, _profile.FrontZ + NextRange(0.02f, 0.22f), out Vector3 outwardNormal);
            pos += outwardNormal * NextRange(-0.05f, 0.18f);

            float riseSpeed = NextRange(0.15f, 0.38f);
            Vector3 vel = new Vector3(
                outwardNormal.x * riseSpeed * 0.28f + NextRange(-0.04f, 0.04f),
                riseSpeed,
                NextRange(-0.03f, 0.08f));

            bool usePrimary = (_moteSpawnCounter++ & 1) == 0;
            Color tint = usePrimary ? _profile.PrimaryColor : _profile.SecondaryColor;
            tint.a = Mathf.Clamp01(NextRange(0.72f, 0.92f) * _intensity01 * _profile.IntensityScale);

            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startSize = NextRange(0.06f, 0.14f),
                startLifetime = NextRange(2.2f, 3.4f),
                startColor = tint,
                applyShapeToPosition = false
            };

            _floatingMotesPs.Emit(ep, 1);
        }

        private float NextUnitFloat()
        {
            uint x = _rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _rngState = x == 0u ? 0x6D2B79F5u : x;
            return (_rngState & 0x00FFFFFFu) / 16777216f;
        }

        private float NextRange(float min, float max)
        {
            return min + (max - min) * NextUnitFloat();
        }

        private static void FillContourPoints(DoorArchProfile profile, float zPos, Vector3[] buffer)
        {
            int idx = 0;

            for (int i = 0; i <= LeftJambSegments; i++)
            {
                float t = i / (float)LeftJambSegments;
                float u = t * 0.24f;
                buffer[idx++] = EvaluateArchPoint(profile, u, zPos, out _);
            }

            for (int i = 1; i <= ArchCurveSegments; i++)
            {
                float t = i / (float)ArchCurveSegments;
                float u = 0.24f + t * 0.52f;
                buffer[idx++] = EvaluateArchPoint(profile, u, zPos, out _);
            }

            for (int i = 1; i <= RightJambSegments; i++)
            {
                float t = i / (float)RightJambSegments;
                float u = 0.76f + t * 0.24f;
                buffer[idx++] = EvaluateArchPoint(profile, u, zPos, out _);
            }
        }

        private static Vector3 EvaluateArchPoint(DoorArchProfile profile, float u01, float zPos, out Vector3 outwardNormal)
        {
            float u = Mathf.Clamp01(u01);
            float baseFootY = profile.ArchBottomY + 0.04f;
            float springY = profile.ArchBottomY + profile.SpringHeight;
            float apexY = profile.ArchBottomY + profile.ApexHeight;
            float rise = Mathf.Max(0.2f, apexY - springY);
            float halfW = Mathf.Max(0.25f, profile.HalfWidth);

            // 0.00..0.24 = left jamb, 0.24..0.76 = arch curve (0.50 = exact apex), 0.76..1.00 = right jamb.
            if (u < 0.24f)
            {
                float t = u / 0.24f;
                outwardNormal = Vector3.left;
                return new Vector3(profile.CenterX - halfW, Mathf.Lerp(baseFootY, springY, t), zPos);
            }

            if (u > 0.76f)
            {
                float t = (u - 0.76f) / 0.24f;
                outwardNormal = Vector3.right;
                return new Vector3(profile.CenterX + halfW, Mathf.Lerp(springY, baseFootY, t), zPos);
            }

            float archT = (u - 0.24f) / 0.52f;
            if (profile.PointedGothic)
            {
                Vector2 p;
                Vector2 d;
                if (archT <= 0.5f)
                {
                    float s = archT * 2f;
                    Vector2 p0 = new Vector2(-halfW, springY);
                    Vector2 p1 = new Vector2(-halfW, springY + rise * 0.68f);
                    Vector2 p2 = new Vector2(0f, apexY);
                    p = EvalQuadraticBezier(p0, p1, p2, s);
                    d = EvalQuadraticBezierDerivative(p0, p1, p2, s);
                }
                else
                {
                    float s = (archT - 0.5f) * 2f;
                    Vector2 p0 = new Vector2(0f, apexY);
                    Vector2 p1 = new Vector2(halfW, springY + rise * 0.68f);
                    Vector2 p2 = new Vector2(halfW, springY);
                    p = EvalQuadraticBezier(p0, p1, p2, s);
                    d = EvalQuadraticBezierDerivative(p0, p1, p2, s);
                }

                // Going clockwise (+Y on left, -Y on right), outward normal is (-dy, dx).
                Vector2 n2 = new Vector2(-d.y, d.x);
                outwardNormal = n2.sqrMagnitude > 1e-6f
                    ? new Vector3(n2.x, n2.y, 0f).normalized
                    : Vector3.up;

                return new Vector3(profile.CenterX + p.x, p.y, zPos);
            }
            else
            {
                float theta = Mathf.Lerp(Mathf.PI, 0f, archT);
                float cos = Mathf.Cos(theta);
                float sin = Mathf.Sin(theta);

                float x = profile.CenterX + cos * halfW;
                float y = springY + sin * rise;

                Vector2 n2 = new Vector2(cos / halfW, sin / rise);
                outwardNormal = n2.sqrMagnitude > 1e-6f
                    ? new Vector3(n2.x, n2.y, 0f).normalized
                    : Vector3.up;

                return new Vector3(x, y, zPos);
            }
        }

        private static Vector2 EvalQuadraticBezier(Vector2 p0, Vector2 p1, Vector2 p2, float t)
        {
            float omt = 1f - t;
            return (omt * omt) * p0 + (2f * omt * t) * p1 + (t * t) * p2;
        }

        private static Vector2 EvalQuadraticBezierDerivative(Vector2 p0, Vector2 p1, Vector2 p2, float t)
        {
            return 2f * (1f - t) * (p1 - p0) + 2f * t * (p2 - p1);
        }

        private static DoorFrameAuraStyle ResolveDoorStyle(string modelHint, Transform root)
        {
            DoorFrameAuraStyle style = MatchStyleToken(modelHint);
            if (style != DoorFrameAuraStyle.Auto) return style;

            style = MatchStyleToken(root.name);
            if (style != DoorFrameAuraStyle.Auto) return style;

            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                if (IsUnderExcludedSubtree(mf.transform, root)) continue;

                style = MatchStyleToken(mf.gameObject.name);
                if (style != DoorFrameAuraStyle.Auto) return style;

                style = MatchStyleToken(mf.sharedMesh.name);
                if (style != DoorFrameAuraStyle.Auto) return style;

                Transform p = mf.transform.parent;
                while (p != null && p != root)
                {
                    style = MatchStyleToken(p.name);
                    if (style != DoorFrameAuraStyle.Auto) return style;
                    p = p.parent;
                }
            }

            return DoorFrameAuraStyle.Auto;
        }

        private static DoorFrameAuraStyle MatchStyleToken(string name)
        {
            if (string.IsNullOrEmpty(name)) return DoorFrameAuraStyle.Auto;

            if (ContainsOrdinalIgnoreCase(name, "stained_glass_arch") || ContainsOrdinalIgnoreCase(name, "stained_glass"))
                return DoorFrameAuraStyle.StainedGlassArch;

            if (ContainsOrdinalIgnoreCase(name, "gothic_arched_portal") || ContainsOrdinalIgnoreCase(name, "gothic_arch"))
                return DoorFrameAuraStyle.GothicArchedPortal;

            if (ContainsOrdinalIgnoreCase(name, "imperial_double_gate") || ContainsOrdinalIgnoreCase(name, "double_gate"))
                return DoorFrameAuraStyle.ImperialDoubleGate;

            if (ContainsOrdinalIgnoreCase(name, "cosmic_portal_arch") || ContainsOrdinalIgnoreCase(name, "cosmic_portal"))
                return DoorFrameAuraStyle.CosmicPortalArch;

            return DoorFrameAuraStyle.Auto;
        }

        private static DoorArchProfile BuildArchProfile(
            DoorFrameAuraStyle style,
            bool hasMeshBounds,
            Vector3 minLocal,
            Vector3 maxLocal,
            Color? primaryOverride,
            Color? secondaryOverride)
        {
            float width = hasMeshBounds ? Mathf.Max(0.8f, maxLocal.x - minLocal.x) : 4.0f;
            float height = hasMeshBounds ? Mathf.Max(1.2f, maxLocal.y - minLocal.y) : 4.7f;
            float centerX = hasMeshBounds ? (minLocal.x + maxLocal.x) * 0.5f : 0f;
            float bottomY = hasMeshBounds ? minLocal.y : 0f;
            float maxZ = hasMeshBounds ? maxLocal.z : 0.64f;

            DoorArchProfile p = new DoorArchProfile
            {
                Style = style,
                CenterX = centerX,
                ArchBottomY = bottomY,
                IntensityScale = 1.0f
            };

            switch (style)
            {
                case DoorFrameAuraStyle.StainedGlassArch:
                    p.HalfWidth = hasMeshBounds ? width * 0.168f : 1.19f;
                    p.SpringHeight = hasMeshBounds ? height * 0.56f : 3.02f;
                    p.ApexHeight = hasMeshBounds ? height * 0.875f : 4.72f;
                    p.FrontZ = hasMeshBounds ? Mathf.Max(0.08f, maxZ + FrontZPaddingMeters) : 0.83f;
                    p.PointedGothic = true;
                    p.PrimaryColor = new Color(1.00f, 0.80f, 0.42f, 1f);
                    p.SecondaryColor = new Color(0.36f, 0.82f, 1.00f, 1f);
                    p.IntensityScale = 1.0f;
                    break;

                case DoorFrameAuraStyle.GothicArchedPortal:
                    p.HalfWidth = hasMeshBounds ? width * 0.31f : 1.87f;
                    p.SpringHeight = hasMeshBounds ? height * 0.54f : 3.02f;
                    p.ApexHeight = hasMeshBounds ? height * 0.83f : 4.65f;
                    p.FrontZ = hasMeshBounds ? Mathf.Max(0.08f, maxZ + FrontZPaddingMeters) : 0.88f;
                    p.PointedGothic = true;
                    p.PrimaryColor = new Color(1.00f, 0.76f, 0.38f, 1f);
                    p.SecondaryColor = new Color(0.42f, 0.86f, 0.96f, 1f);
                    p.IntensityScale = 1.0f;
                    break;

                case DoorFrameAuraStyle.ImperialDoubleGate:
                    p.HalfWidth = hasMeshBounds ? width * 0.37f : 3.19f;
                    p.SpringHeight = hasMeshBounds ? height * 0.62f : 3.59f;
                    p.ApexHeight = hasMeshBounds ? height * 0.88f : 5.10f;
                    p.FrontZ = hasMeshBounds ? Mathf.Max(0.08f, maxZ + FrontZPaddingMeters) : 0.76f;
                    p.PointedGothic = false;
                    p.PrimaryColor = new Color(1.00f, 0.82f, 0.46f, 1f);
                    p.SecondaryColor = new Color(0.62f, 0.92f, 1.00f, 1f);
                    p.IntensityScale = 1.0f;
                    break;

                case DoorFrameAuraStyle.CosmicPortalArch:
                    p.HalfWidth = hasMeshBounds ? width * 0.315f : 2.26f;
                    p.SpringHeight = hasMeshBounds ? height * 0.52f : 3.22f;
                    p.ApexHeight = hasMeshBounds ? height * 0.84f : 5.21f;
                    p.FrontZ = hasMeshBounds ? Mathf.Max(0.08f, maxZ + FrontZPaddingMeters) : 0.96f;
                    p.PointedGothic = false;
                    p.PrimaryColor = new Color(0.32f, 0.86f, 1.00f, 1f);
                    p.SecondaryColor = new Color(0.76f, 0.66f, 1.00f, 1f);
                    p.IntensityScale = 0.72f;
                    break;

                default:
                    p.HalfWidth = hasMeshBounds ? width * 0.30f : 1.2f;
                    p.SpringHeight = hasMeshBounds ? height * 0.55f : 2.5f;
                    p.ApexHeight = hasMeshBounds ? height * 0.85f : 4.0f;
                    p.FrontZ = hasMeshBounds ? Mathf.Max(0.08f, maxZ + FrontZPaddingMeters) : 0.67f;
                    p.PointedGothic = false;
                    p.PrimaryColor = new Color(1.00f, 0.80f, 0.44f, 1f);
                    p.SecondaryColor = new Color(0.42f, 0.86f, 1.00f, 1f);
                    p.IntensityScale = 1.0f;
                    break;
            }

            if (primaryOverride.HasValue)
            {
                Color c = primaryOverride.Value;
                c.a = 1f;
                p.PrimaryColor = c;
            }

            if (secondaryOverride.HasValue)
            {
                Color c = secondaryOverride.Value;
                c.a = 1f;
                p.SecondaryColor = c;
            }

            p.SpringHeight = Mathf.Max(0.6f, p.SpringHeight);
            p.ApexHeight = Mathf.Max(p.SpringHeight + 0.35f, p.ApexHeight);
            p.HalfWidth = Mathf.Max(0.35f, p.HalfWidth);
            return p;
        }

        private static bool MeasureDoorMeshLocalBounds(Transform root, out Vector3 minLocal, out Vector3 maxLocal)
        {
            minLocal = Vector3.zero;
            maxLocal = Vector3.zero;

            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            bool any = false;
            Matrix4x4 worldToRoot = root.worldToLocalMatrix;

            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                if (IsUnderExcludedSubtree(mf.transform, root)) continue;

                Bounds b = mf.sharedMesh.bounds;
                Matrix4x4 toRoot = worldToRoot * mf.transform.localToWorldMatrix;

                Vector3 c0 = toRoot.MultiplyPoint3x4(new Vector3(b.min.x, b.min.y, b.min.z));
                Vector3 c1 = toRoot.MultiplyPoint3x4(new Vector3(b.max.x, b.min.y, b.min.z));
                Vector3 c2 = toRoot.MultiplyPoint3x4(new Vector3(b.min.x, b.max.y, b.min.z));
                Vector3 c3 = toRoot.MultiplyPoint3x4(new Vector3(b.max.x, b.max.y, b.min.z));
                Vector3 c4 = toRoot.MultiplyPoint3x4(new Vector3(b.min.x, b.min.y, b.max.z));
                Vector3 c5 = toRoot.MultiplyPoint3x4(new Vector3(b.max.x, b.min.y, b.max.z));
                Vector3 c6 = toRoot.MultiplyPoint3x4(new Vector3(b.min.x, b.max.y, b.max.z));
                Vector3 c7 = toRoot.MultiplyPoint3x4(new Vector3(b.max.x, b.max.y, b.max.z));

                if (!any)
                {
                    minLocal = maxLocal = c0;
                    any = true;
                }
                else
                {
                    minLocal = Vector3.Min(minLocal, c0);
                    maxLocal = Vector3.Max(maxLocal, c0);
                }

                EncapsulatePoint(c1, ref minLocal, ref maxLocal);
                EncapsulatePoint(c2, ref minLocal, ref maxLocal);
                EncapsulatePoint(c3, ref minLocal, ref maxLocal);
                EncapsulatePoint(c4, ref minLocal, ref maxLocal);
                EncapsulatePoint(c5, ref minLocal, ref maxLocal);
                EncapsulatePoint(c6, ref minLocal, ref maxLocal);
                EncapsulatePoint(c7, ref minLocal, ref maxLocal);
            }

            return any;
        }

        private static void EncapsulatePoint(Vector3 p, ref Vector3 min, ref Vector3 max)
        {
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }

        private static bool IsUnderExcludedSubtree(Transform candidate, Transform stopRoot)
        {
            Transform cur = candidate;
            while (cur != null && cur != stopRoot)
            {
                string n = cur.name;
                for (int i = 0; i < IgnoredBoundsTokens.Length; i++)
                {
                    if (ContainsOrdinalIgnoreCase(n, IgnoredBoundsTokens[i]))
                        return true;
                }
                cur = cur.parent;
            }
            return false;
        }

        private static bool ContainsOrdinalIgnoreCase(string haystack, string needle)
        {
            if (string.IsNullOrEmpty(haystack) || string.IsNullOrEmpty(needle)) return false;
            return haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static Shader LoadValidShader(string resourcesPath, string shaderName)
        {
            Shader sh = Resources.Load<Shader>(resourcesPath);
            if (IsShaderValid(sh)) return sh;

            sh = Shader.Find(shaderName);
            if (IsShaderValid(sh)) return sh;

            return null;
        }

        private static bool IsShaderValid(Shader sh)
        {
            return sh != null
                && sh.isSupported
                && !string.Equals(sh.name, "Hidden/InternalErrorShader", StringComparison.Ordinal)
                && !sh.name.StartsWith("Hidden/InternalError", StringComparison.Ordinal);
        }

        private static void DestroyOwnedMaterial(ref Material mat)
        {
            if (mat == null) return;
            DestroyObjectSafe(mat);
            mat = null;
        }

        private static void DestroyObjectSafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }
    }
}
