using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    public enum WeaponEnchantGlowTier
    {
        None = 0,         // +0     : Aço puro / Preta (SEM brilho nem partículas na lâmina!)
        Awakened = 1,     // +1..+4 : Brisa translúcida bem sutil no +1 (partículas + fios geométricos leves) crescendo até +4!
        Vibrant = 2,      // +5..+7 : Ressonância translúcida viva (fios geométricos + motes orbitais + centelhas!)
        Transcendent = 3  // +8..+17: Transcendental & Suprema Cósmica (sempre translúcida: arma 100% visível + anel rúnico!)
    }

    public struct WeaponEnchantGlowProfile
    {
        public int EnhanceLevel;
        public WeaponEnchantGlowTier Tier;
        public bool IsGlowVisible;
        public float BaseEmission;
        public float BaseAlpha;
        public float SheathWidthMultiplier;
        public float SheathFresnelPower;
        public float BladeSurfaceEmission;
        public bool HasPermanentHiltRing;
        public bool HasBladeParticles;
        public float ParticleRate;
        public bool HasGeometricFilaments;
        public float GeometricFilamentRate;
        public float GeometricFilamentLength;
        public bool HasOrbitingSparks;
        public float OrbitSparkRate;
        public float ParticleSize;
        public float ParticleRiseSpeed;
        public float LightIntensity;
        public float LightRange;
        public Color TintOverride;
        public Color SecondaryTint;
        public float TintBlendWeight;
        public string ShortLabelPt;

        public float TotalParticleRate => ParticleRate + OrbitSparkRate + GeometricFilamentRate;
    }

    /// <summary>
    /// Controlador Oficial AAA de Aura Translúcida, Fios Geométricos e Partículas das Armas 3D (+0 → +17):
    /// - +0      : Lâmina limpa (SEM aura, SEM partículas, SEM fios geométricos, SEM emissão extra — aço puro).
    /// - +1      : Bem fraquinho — névoa translúcida delicada de partículas finas + pequenos fios geométricos saindo!
    /// - +2 → +7 : Escalada suave e contínua de partículas, fios geométricos e centelhas orbitais (+4+).
    /// - +8 → +17: Transcendental & Suprema Cósmica — filigrana geométrica, anel rúnico leve e partículas prismáticas,
    ///   SEMPRE com transparência controlada para que o modelo 3D da arma nunca seja encoberto pelo brilho!
    /// </summary>
    public sealed class WeaponBladeAuraController : MonoBehaviour
    {
        public const int MinGlowEnhanceLevel = WeaponEnchantGlowRules.MinGlowEnhanceLevel; // 1
        public const int MaxGlowEnhanceLevel = WeaponEnchantGlowRules.MaxGlowEnhanceLevel; // 17

        private struct WeaponSurfaceMatSlot
        {
            public Renderer Renderer;
            public int MaterialIndex;
            public Material OriginalMaterial;
            public Material InstanceMaterial;
            public Color OriginalEmissionColor;
            public bool OriginallyHadEmissionKeyword;
            public bool HasEmissionMap;
        }

        private Transform _weaponRoot;
        private GameObject _sheathObj;
        private MeshRenderer _sheathMr;
        private MaterialPropertyBlock _sheathMpb;

        private GameObject _combatRingObj;
        private MeshRenderer _combatRingMr;
        private MaterialPropertyBlock _combatRingMpb;

        private ParticleSystem _bladeParticles;
        private ParticleSystem _geometricFilaments;
        private ParticleSystem _orbitSparks;
        private Light _glowLight;

        private readonly List<WeaponSurfaceMatSlot> _surfaceSlots = new List<WeaponSurfaceMatSlot>(4);
        private readonly List<Material> _ownedWeaponMaterials = new List<Material>(4);
        private bool _surfaceMaterialsPrepared;
        private bool _hasLavaBladeLook;

        private Color _baseAuraColor = new Color(0.32f, 0.86f, 1.00f, 0.88f);
        private Color _weaponAuraColor = new Color(0.32f, 0.86f, 1.00f, 0.88f);
        private int _destinyCount;
        private Color _destinyTint = Color.white;
        private Color _combatAccentColor = new Color(1.00f, 0.72f, 0.22f, 0.94f);
        private Vector3 _baseSheathScale = new Vector3(0.45f, 0.70f, 0.45f);
        private int _enhanceLevel;
        private int _lastAppliedEffectiveLevel = -1;
        private WeaponEnchantGlowProfile _profile;
        private float _combatFlareTimer;
        private float _combatFlareDuration = 0.45f;
        private float _clock;

        private static Mesh _geometricFiligreeMesh;
        private static Texture2D _softMoteTex;
        private static Texture2D _geometricFilamentTex;
        private static Material _fallbackAdditiveMoteMat;
        private static Material _geometricFilamentMat;
        private static Texture2D _cachedCausticsTex;
        private static bool _causticsTexLoaded;
        private static Texture2D _cachedRingTex;
        private static bool _ringTexLoaded;
        private static AnimationCurve _moteSizeCurve;
        private static AnimationCurve _filamentSizeCurve;
        private static AnimationCurve _sparkSizeCurve;

        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropRimColor = Shader.PropertyToID("_RimColor");
        private static readonly int PropAccentColor = Shader.PropertyToID("_AccentColor");
        private static readonly int PropFresnelPower = Shader.PropertyToID("_FresnelPower");
        private static readonly int PropEmission = Shader.PropertyToID("_EmissionPower");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

        public bool IsConfigured => _sheathObj != null;
        public int CurrentEnhanceLevel => _enhanceLevel;
        public WeaponEnchantGlowProfile CurrentGlowProfile => _profile;
        public bool IsAuraCurrentlyVisible => _sheathObj != null && _sheathObj.activeSelf && _profile.IsGlowVisible;
        public bool IsPermanentHiltRingVisible => _combatRingObj != null && _combatRingObj.activeSelf && _profile.HasPermanentHiltRing;
        public bool IsCombatFlareActive => _combatFlareTimer > 0f;
        public Color ActiveAuraColor => _baseAuraColor;
        /// <summary>Quantos Cristais do Destino ressoam nesta lâmina (0..7).</summary>
        public int DestinyResonanceCount => _destinyCount;

        public bool AreBladeParticlesActive => _bladeParticles != null && _profile.HasBladeParticles && _bladeParticles.emission.enabled && _bladeParticles.emission.rateOverTime.constant > 0f;
        public bool AreGeometricFilamentsActive => _geometricFilaments != null && _profile.HasGeometricFilaments && _geometricFilaments.emission.enabled && _geometricFilaments.emission.rateOverTime.constant > 0f;
        public bool AreOrbitSparksActive => _orbitSparks != null && _profile.HasOrbitingSparks && _orbitSparks.emission.enabled && _orbitSparks.emission.rateOverTime.constant > 0f;
        public float ActiveParticleRate => _bladeParticles != null && _bladeParticles.emission.enabled ? _bladeParticles.emission.rateOverTime.constant : 0f;
        public float ActiveGeometricFilamentRate => _geometricFilaments != null && _geometricFilaments.emission.enabled ? _geometricFilaments.emission.rateOverTime.constant : 0f;
        public float ActiveOrbitSparkRate => _orbitSparks != null && _orbitSparks.emission.enabled ? _orbitSparks.emission.rateOverTime.constant : 0f;
        public float ActiveTotalParticleRate => ActiveParticleRate + ActiveOrbitSparkRate + ActiveGeometricFilamentRate;
        public float ActiveBladeSurfaceEmission => _profile.IsGlowVisible ? _profile.BladeSurfaceEmission : 0f;
        public float ActiveLightIntensity => (_glowLight != null && _glowLight.enabled) ? _glowLight.intensity : 0f;
        public int EnhancedWeaponMaterialCount => _surfaceSlots.Count;
        public ParticleSystem BladeParticles => _bladeParticles;
        public ParticleSystem GeometricFilaments => _geometricFilaments;
        public ParticleSystem OrbitSparks => _orbitSparks;
        public Light GlowLight => _glowLight;
        public Transform SheathTransform => _sheathObj != null ? _sheathObj.transform : null;
        public Transform HiltRingTransform => _combatRingObj != null ? _combatRingObj.transform : null;

        /// <summary>
        /// Cristais do Destino engastados na Espada do Destino: tingem a aura com a cor média dos cristais ativos e
        /// acendem o brilho mesmo sem encantamento (1 cristal ≈ +2 … 7 cristais ≈ +8 Transcendental).
        /// </summary>
        public void ApplyDestinyResonance(Color tint, int activeCount)
        {
            _destinyCount = Mathf.Clamp(activeCount, 0, 7);
            _destinyTint = tint;
            _baseAuraColor = ResolveDestinyAuraColor(_weaponAuraColor, _destinyTint, _destinyCount);
            SetEnhanceLevel(_enhanceLevel);
        }

        public static Color ResolveDestinyAuraColor(Color weaponColor, Color crystalTint, int activeCount)
        {
            if (activeCount <= 0) return weaponColor;
            float w = Mathf.Clamp01(0.35f + 0.08f * activeCount);
            var c = Color.Lerp(weaponColor, new Color(crystalTint.r, crystalTint.g, crystalTint.b, weaponColor.a), w);
            c.a = Mathf.Max(weaponColor.a, 0.88f);
            return c;
        }

        public static int ResolveGlowLevel(int enhanceLevel, int destinyCount)
            => WeaponEnchantGlowRules.ResolveGlowLevel(enhanceLevel, destinyCount);

        /// <summary>
        /// Tabela oficial progressiva de aura translúcida, fios geométricos e partículas da arma (+0 → +17).
        /// Começa bem fraquinho no +1 e sobe suavemente até +17 (++), sempre mantendo a arma 3D 100% visível!
        /// </summary>
        public static WeaponEnchantGlowProfile EvaluateEnchantGlowProfile(int enhanceLevel)
        {
            var spec = WeaponEnchantGlowRules.Evaluate(enhanceLevel);
            return new WeaponEnchantGlowProfile
            {
                EnhanceLevel = spec.EnhanceLevel,
                Tier = (WeaponEnchantGlowTier)(int)spec.Stage,
                IsGlowVisible = spec.IsGlowVisible,
                BaseEmission = spec.BaseEmission,
                BaseAlpha = spec.BaseAlpha,
                SheathWidthMultiplier = spec.SheathWidthMultiplier,
                SheathFresnelPower = spec.SheathFresnelPower,
                BladeSurfaceEmission = spec.BladeSurfaceEmission,
                HasPermanentHiltRing = spec.HasPermanentHiltRing,
                HasBladeParticles = spec.HasBladeParticles,
                ParticleRate = spec.ParticleRate,
                HasGeometricFilaments = spec.HasGeometricFilaments,
                GeometricFilamentRate = spec.GeometricFilamentRate,
                GeometricFilamentLength = spec.GeometricFilamentLength,
                HasOrbitingSparks = spec.HasOrbitingSparks,
                OrbitSparkRate = spec.OrbitSparkRate,
                ParticleSize = spec.ParticleSize,
                ParticleRiseSpeed = spec.ParticleRiseSpeed,
                LightIntensity = spec.LightIntensity,
                LightRange = spec.LightRange,
                TintOverride = spec.IsGlowVisible ? new Color(spec.TintR, spec.TintG, spec.TintB, 1f) : Color.clear,
                SecondaryTint = spec.IsGlowVisible ? new Color(spec.SecondaryR, spec.SecondaryG, spec.SecondaryB, 1f) : Color.clear,
                TintBlendWeight = spec.TintBlendWeight,
                ShortLabelPt = spec.ShortLabelPt
            };
        }

        public void ConfigureForWeapon(Transform weaponRoot, string weaponResourcePath, int initialEnhanceLevel = 0)
        {
            if (weaponRoot == null) return;
            _weaponRoot = weaponRoot;
            _baseAuraColor = ResolveWeaponAuraColor(weaponResourcePath);
            _weaponAuraColor = _baseAuraColor;
            _destinyCount = 0;
            _combatAccentColor = ResolveWeaponCombatRingColor(weaponResourcePath);
            _hasLavaBladeLook = weaponRoot.GetComponent<LavaBladeLook>() != null;
            _lastAppliedEffectiveLevel = -1;
            ReleaseOwnedSurfaceMaterials();

            Vector3 bladeBase = new Vector3(0f, 0.14f, 0f);
            Vector3 bladeTip = new Vector3(0f, 1.06f, 0f);
            float bladeSpanX = 0.16f;
            float bladeSpanZ = 0.12f;

            MeasureWeaponLocalBounds(weaponRoot, out bool found, out float minX, out float maxX, out float minY, out float maxY, out float minZ, out float maxZ);
            if (found && (maxY - minY) > 0.10f)
            {
                float cx = (minX + maxX) * 0.5f;
                float cz = (minZ + maxZ) * 0.5f;
                bladeBase = new Vector3(cx, Mathf.Lerp(minY, maxY, 0.16f), cz);
                bladeTip = new Vector3(cx, maxY + 0.04f, cz);
                bladeSpanX = Mathf.Clamp(maxX - minX, 0.10f, 0.65f);
                bladeSpanZ = Mathf.Clamp(maxZ - minZ, 0.08f, 0.65f);
            }

            float bladeLen = Mathf.Max(0.28f, Vector3.Distance(bladeBase, bladeTip));
            Vector3 bladeMid = (bladeBase + bladeTip) * 0.5f;

            // 1. Filigrana Geométrica Helicoidal Aberta (ZERO cone sólido tampando a lâmina!
            //    3 fios geométricos cristalinos finos espiralando suavemente em torno da arma sempre visível!)
            if (_sheathObj != null) SafeDestroy(_sheathObj);
            _sheathObj = new GameObject("WeaponBladeAuraSheath");
            _sheathObj.transform.SetParent(weaponRoot, false);
            _sheathObj.transform.localPosition = bladeBase;
            _sheathObj.transform.localRotation = Quaternion.identity;

            WeaponEnchantGlowRules.ComputeSheathFitScale(
                bladeSpanX, bladeLen, bladeSpanZ, usesShardSpikeMesh: true,
                out float sheathSx, out float sheathSy, out float sheathSz);
            _baseSheathScale = new Vector3(sheathSx, sheathSy, sheathSz);
            _sheathObj.transform.localScale = _baseSheathScale;

            var sheathRenderHost = new GameObject("FiligreeMesh");
            sheathRenderHost.transform.SetParent(_sheathObj.transform, false);
            sheathRenderHost.transform.localPosition = Vector3.zero;
            sheathRenderHost.transform.localRotation = Quaternion.identity;
            sheathRenderHost.transform.localScale = Vector3.one;
            var smf = sheathRenderHost.AddComponent<MeshFilter>();
            smf.sharedMesh = GetOrCreateGeometricFiligreeMesh();

            _sheathMr = sheathRenderHost.AddComponent<MeshRenderer>();
            _sheathMr.sharedMaterial = VfxObjectPoolAndLibrary.GetTemplateMaterial(VfxShaderKind.EnergyFresnel);
            _sheathMr.shadowCastingMode = ShadowCastingMode.Off;
            _sheathMr.receiveShadows = false;
            _sheathMpb = new MaterialPropertyBlock();

            // 2. Anel Rúnico Giratório translúcido na Empunhadura (+8+)
            if (_combatRingObj != null) SafeDestroy(_combatRingObj);
            _combatRingObj = new GameObject("WeaponCombatHiltAuraRing");
            _combatRingObj.transform.SetParent(weaponRoot, false);
            _combatRingObj.transform.localPosition = bladeBase + new Vector3(0f, bladeLen * 0.14f, 0f);
            _combatRingObj.transform.localRotation = Quaternion.identity;
            _combatRingObj.transform.localScale = Vector3.one * Mathf.Clamp(bladeLen * 0.44f, 0.24f, 0.64f);

            var ringAxis = new GameObject("MeshAxis");
            ringAxis.transform.SetParent(_combatRingObj.transform, false);
            ringAxis.transform.localPosition = Vector3.zero;
            ringAxis.transform.localRotation = VfxMeshBasis.CorrectionRotation(VfxMeshKind.GroundDisc);
            ringAxis.transform.localScale = Vector3.one;

            var rmf = ringAxis.AddComponent<MeshFilter>();
            rmf.sharedMesh = VfxObjectPoolAndLibrary.GetMesh(VfxMeshKind.GroundDisc);
            _combatRingMr = ringAxis.AddComponent<MeshRenderer>();
            _combatRingMr.sharedMaterial = VfxObjectPoolAndLibrary.GetTemplateMaterial(VfxShaderKind.GroundRuneDecal);
            _combatRingMr.shadowCastingMode = ShadowCastingMode.Off;
            _combatRingMr.receiveShadows = false;
            _combatRingMpb = new MaterialPropertyBlock();

            // 3. Névoa de Partículas Finas Ascendentes ao longo da lâmina (bem fraquinho no +1, crescendo até +17!)
            BuildPrimaryBladeMotes(weaponRoot, bladeMid, bladeSpanX, bladeLen, bladeSpanZ);

            // 4. Pequenos Fios Geométricos Saindo da Arma (stretched diamond filaments translúcidos — +1 até +17!)
            BuildGeometricFilamentEmitter(weaponRoot, bladeMid, bladeSpanX, bladeLen, bladeSpanZ);

            // 5. Centelhas Estelares Orbitais sutis em volta da lâmina (+4 até +17!)
            BuildOrbitingSparkEmitter(weaponRoot, bladeMid, bladeSpanX, bladeLen, bladeSpanZ);

            // 6. Luz Pontual Local suave na lâmina (sem sombras, jamais estoura a arma!)
            BuildEnchantPointLight(weaponRoot, bladeMid);

            SetEnhanceLevel(initialEnhanceLevel);
        }

        private void BuildPrimaryBladeMotes(Transform weaponRoot, Vector3 bladeMid, float bladeSpanX, float bladeLen, float bladeSpanZ)
        {
            if (_bladeParticles != null) SafeDestroy(_bladeParticles.gameObject);
            var pGo = new GameObject("WeaponEnchantBladeMotes");
            pGo.transform.SetParent(weaponRoot, false);
            pGo.transform.localPosition = bladeMid;
            pGo.transform.localRotation = Quaternion.identity;
            pGo.transform.localScale = Vector3.one;

            _bladeParticles = pGo.AddComponent<ParticleSystem>();
            var main = _bladeParticles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            // ScalingMode.Shape escala o volume de emissão pelo lossyScale real da arma (Mixamo 0.01×76=0.76),
            // mantendo tamanho/velocidade das partículas sempre em metros reais consistentes!
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.48f, 0.92f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.09f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.036f, 0.068f);
            main.maxParticles = 140;

            var em = _bladeParticles.emission;
            em.enabled = false;
            em.rateOverTime = 0f;

            var shape = _bladeParticles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(
                Mathf.Max(0.07f, bladeSpanX * 1.15f),
                Mathf.Max(0.26f, bladeLen * 0.88f),
                Mathf.Max(0.07f, bladeSpanZ * 1.15f));

            var vel = _bladeParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            vel.y = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

            var noise = _bladeParticles.noise;
            noise.enabled = true;
            noise.strength = 0.16f;
            noise.frequency = 2.2f;
            noise.scrollSpeed = 0.85f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var colLife = _bladeParticles.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.18f), new GradientAlphaKey(0.75f, 0.68f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            if (_moteSizeCurve == null)
            {
                _moteSizeCurve = new AnimationCurve(
                    new Keyframe(0f, 0.28f),
                    new Keyframe(0.22f, 1.0f),
                    new Keyframe(0.72f, 0.62f),
                    new Keyframe(1f, 0.0f));
            }
            var sizeLife = _bladeParticles.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, _moteSizeCurve);

            var psr = pGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = ResolveParticleMaterial(shapeMode: 0);
        }

        private void BuildOrbitingSparkEmitter(Transform weaponRoot, Vector3 bladeMid, float bladeSpanX, float bladeLen, float bladeSpanZ)
        {
            if (_orbitSparks != null) SafeDestroy(_orbitSparks.gameObject);
            var sGo = new GameObject("WeaponEnchantOrbitSparks");
            sGo.transform.SetParent(weaponRoot, false);
            sGo.transform.localPosition = bladeMid;
            sGo.transform.localRotation = Quaternion.identity;
            sGo.transform.localScale = Vector3.one;

            _orbitSparks = sGo.AddComponent<ParticleSystem>();
            var main = _orbitSparks.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.84f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.090f);
            main.maxParticles = 110;

            var em = _orbitSparks.emission;
            em.enabled = false;
            em.rateOverTime = 0f;

            var shape = _orbitSparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(
                Mathf.Max(0.09f, bladeSpanX * 1.40f),
                Mathf.Max(0.28f, bladeLen * 0.92f),
                Mathf.Max(0.09f, bladeSpanZ * 1.40f));

            var vel = _orbitSparks.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.16f, 0.38f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(1.8f, 3.4f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.radial = new ParticleSystem.MinMaxCurve(0.02f, 0.07f);

            var colLife = _orbitSparks.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1.0f, 0.16f), new GradientAlphaKey(0.82f, 0.70f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            if (_sparkSizeCurve == null)
            {
                _sparkSizeCurve = new AnimationCurve(
                    new Keyframe(0f, 0.20f),
                    new Keyframe(0.25f, 1.0f),
                    new Keyframe(0.75f, 0.55f),
                    new Keyframe(1f, 0.0f));
            }
            var sizeLife = _orbitSparks.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, _sparkSizeCurve);

            var psr = sGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = ResolveParticleMaterial(shapeMode: 2); // Mode 2 = 4-Point Diamond Starlight
        }

        private void BuildGeometricFilamentEmitter(Transform weaponRoot, Vector3 bladeMid, float bladeSpanX, float bladeLen, float bladeSpanZ)
        {
            if (_geometricFilaments != null) SafeDestroy(_geometricFilaments.gameObject);
            var fGo = new GameObject("WeaponEnchantGeometricFilaments");
            fGo.transform.SetParent(weaponRoot, false);
            fGo.transform.localPosition = bladeMid;
            fGo.transform.localRotation = Quaternion.identity;
            fGo.transform.localScale = Vector3.one;

            _geometricFilaments = fGo.AddComponent<ParticleSystem>();
            var main = _geometricFilaments.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.78f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.016f, 0.030f);
            main.maxParticles = 96;

            var em = _geometricFilaments.emission;
            em.enabled = false;
            em.rateOverTime = 0f;

            var shape = _geometricFilaments.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(
                Mathf.Max(0.08f, bladeSpanX * 1.12f),
                Mathf.Max(0.26f, bladeLen * 0.90f),
                Mathf.Max(0.08f, bladeSpanZ * 1.12f));

            var vel = _geometricFilaments.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.14f, 0.14f);
            vel.y = new ParticleSystem.MinMaxCurve(0.24f, 0.56f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.14f, 0.14f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0.95f, 2.25f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.radial = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);

            var colLife = _geometricFilaments.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.74f, 0.16f), new GradientAlphaKey(0.48f, 0.68f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            if (_filamentSizeCurve == null)
            {
                _filamentSizeCurve = new AnimationCurve(
                    new Keyframe(0f, 0.15f),
                    new Keyframe(0.18f, 1.0f),
                    new Keyframe(0.75f, 0.65f),
                    new Keyframe(1f, 0.0f));
            }
            var sizeLife = _geometricFilaments.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, _filamentSizeCurve);

            var psr = fGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 3.6f;
            psr.velocityScale = 0.22f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = ResolveGeometricFilamentMaterial();
        }

        private void BuildEnchantPointLight(Transform weaponRoot, Vector3 bladeMid)
        {
            if (_glowLight != null) SafeDestroy(_glowLight.gameObject);
            var lGo = new GameObject("WeaponBladeAuraLight");
            lGo.transform.SetParent(weaponRoot, false);
            lGo.transform.localPosition = bladeMid;
            lGo.transform.localRotation = Quaternion.identity;

            _glowLight = lGo.AddComponent<Light>();
            _glowLight.type = LightType.Point;
            _glowLight.shadows = LightShadows.None;
            _glowLight.renderMode = LightRenderMode.Auto;
            _glowLight.intensity = 0f;
            _glowLight.range = 1.0f;
            _glowLight.enabled = false;
        }

        /// <summary>
        /// Atualiza aura translúcida, fios geométricos, partículas, centelhas orbitais e luz ao vivo (+0..+17).
        /// +0 fica limpo; +1 desperta bem fraquinho (partículas finas + fios geométricos leves) e sobe até +17 (++),
        /// sempre mantendo transparência controlada para que a arma 3D fique 100% visível!
        /// </summary>
        public void SetEnhanceLevel(int enhanceLevel)
        {
            if (!_hasLavaBladeLook && _weaponRoot != null)
                _hasLavaBladeLook = _weaponRoot.GetComponent<LavaBladeLook>() != null;
            _enhanceLevel = Mathf.Clamp(enhanceLevel, 0, MaxGlowEnhanceLevel);
            int effectiveLevel = ResolveGlowLevel(_enhanceLevel, _destinyCount);
            bool levelRaised = effectiveLevel > _lastAppliedEffectiveLevel;
            _lastAppliedEffectiveLevel = effectiveLevel;

            _profile = EvaluateEnchantGlowProfile(effectiveLevel);
            Color effCol = ResolveEffectiveEnchantColor();
            Color secCol = ResolveSecondarySparkColor(effCol);
            float levelNorm = Mathf.Clamp01((effectiveLevel - 1) / 16f);
            float softParticleAlpha = Mathf.Lerp(0.32f, 0.62f, levelNorm);
            Color softMoteA = new Color(effCol.r, effCol.g, effCol.b, softParticleAlpha);
            Color softMoteB = Color.Lerp(effCol, Color.white, 0.45f);
            softMoteB.a = Mathf.Clamp01(softParticleAlpha * 0.90f);

            if (_sheathObj != null)
            {
                _sheathObj.SetActive(_profile.IsGlowVisible);
                _sheathObj.transform.localScale = new Vector3(
                    _baseSheathScale.x * _profile.SheathWidthMultiplier,
                    _baseSheathScale.y,
                    _baseSheathScale.z * _profile.SheathWidthMultiplier);
            }

            if (_combatRingObj != null)
                _combatRingObj.SetActive(_profile.HasPermanentHiltRing || (_profile.IsGlowVisible && _combatFlareTimer > 0f));

            if (_bladeParticles != null)
            {
                var em = _bladeParticles.emission;
                em.enabled = _profile.HasBladeParticles;
                em.rateOverTime = _profile.ParticleRate;

                var main = _bladeParticles.main;
                float sz = Mathf.Max(0.018f, _profile.ParticleSize);
                main.startSize = new ParticleSystem.MinMaxCurve(sz * 0.65f, sz * 1.25f);
                float life = Mathf.Lerp(0.42f, 0.86f, levelNorm);
                main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.72f, life * 1.22f);
                main.startColor = new ParticleSystem.MinMaxGradient(softMoteA, softMoteB);

                var vel = _bladeParticles.velocityOverLifetime;
                float rise = Mathf.Max(0.14f, _profile.ParticleRiseSpeed);
                vel.y = new ParticleSystem.MinMaxCurve(rise * 0.65f, rise * 1.30f);

                var noise = _bladeParticles.noise;
                noise.strength = Mathf.Lerp(0.08f, 0.26f, levelNorm);

                if (_profile.HasBladeParticles)
                {
                    bool wasPlaying = _bladeParticles.isPlaying;
                    if (!wasPlaying) _bladeParticles.Play();
                    if (Application.isPlaying && (!wasPlaying || levelRaised))
                        _bladeParticles.Emit(Mathf.Clamp(Mathf.RoundToInt(_profile.ParticleRate * 0.35f), 2, 10));
                }
                else
                {
                    _bladeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            if (_geometricFilaments != null)
            {
                var em = _geometricFilaments.emission;
                em.enabled = _profile.HasGeometricFilaments;
                em.rateOverTime = _profile.GeometricFilamentRate;

                var main = _geometricFilaments.main;
                float width = Mathf.Lerp(0.012f, 0.026f, levelNorm);
                main.startSize = new ParticleSystem.MinMaxCurve(width * 0.75f, width * 1.25f);
                float fLife = Mathf.Lerp(0.32f, 0.72f, levelNorm);
                main.startLifetime = new ParticleSystem.MinMaxCurve(fLife * 0.75f, fLife * 1.20f);
                Color filA = new Color(effCol.r, effCol.g, effCol.b, Mathf.Lerp(0.36f, 0.66f, levelNorm));
                Color filB = new Color(secCol.r, secCol.g, secCol.b, Mathf.Lerp(0.30f, 0.58f, levelNorm));
                main.startColor = new ParticleSystem.MinMaxGradient(filA, filB);

                var psr = _geometricFilaments.GetComponent<ParticleSystemRenderer>();
                if (psr != null)
                    psr.lengthScale = Mathf.Lerp(3.2f, 5.4f, Mathf.Clamp01((_profile.GeometricFilamentLength - 0.16f) / 0.28f));

                if (_profile.HasGeometricFilaments)
                {
                    bool wasPlaying = _geometricFilaments.isPlaying;
                    if (!wasPlaying) _geometricFilaments.Play();
                    if (Application.isPlaying && (!wasPlaying || levelRaised))
                        _geometricFilaments.Emit(Mathf.Clamp(Mathf.RoundToInt(_profile.GeometricFilamentRate * 0.35f), 1, 8));
                }
                else
                {
                    _geometricFilaments.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            if (_orbitSparks != null)
            {
                var em = _orbitSparks.emission;
                em.enabled = _profile.HasOrbitingSparks;
                em.rateOverTime = _profile.OrbitSparkRate;

                var main = _orbitSparks.main;
                float sz = Mathf.Max(0.026f, _profile.ParticleSize * 1.05f);
                main.startSize = new ParticleSystem.MinMaxCurve(sz * 0.65f, sz * 1.30f);
                Color sparkA = new Color(secCol.r, secCol.g, secCol.b, Mathf.Lerp(0.40f, 0.68f, levelNorm));
                Color sparkB = Color.Lerp(effCol, Color.white, 0.55f);
                sparkB.a = Mathf.Lerp(0.35f, 0.62f, levelNorm);
                main.startColor = new ParticleSystem.MinMaxGradient(sparkA, sparkB);

                var vel = _orbitSparks.velocityOverLifetime;
                float orbSpeed = Mathf.Lerp(1.6f, 3.8f, Mathf.Clamp01((effectiveLevel - 4) / 13f));
                vel.orbitalY = new ParticleSystem.MinMaxCurve(orbSpeed * 0.75f, orbSpeed * 1.25f);

                if (_profile.HasOrbitingSparks)
                {
                    bool wasPlaying = _orbitSparks.isPlaying;
                    if (!wasPlaying) _orbitSparks.Play();
                    if (Application.isPlaying && (!wasPlaying || levelRaised))
                        _orbitSparks.Emit(Mathf.Clamp(Mathf.RoundToInt(_profile.OrbitSparkRate * 0.35f), 2, 8));
                }
                else
                {
                    _orbitSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            if (_glowLight != null)
            {
                bool allowLight = _profile.IsGlowVisible && !_hasLavaBladeLook && _profile.LightIntensity > 0.001f;
                _glowLight.enabled = allowLight;
                if (allowLight)
                {
                    _glowLight.color = effCol;
                    _glowLight.range = _profile.LightRange;
                    _glowLight.intensity = _profile.LightIntensity;
                }
                else
                {
                    _glowLight.intensity = 0f;
                }
            }

            if (_profile.IsGlowVisible && !_hasLavaBladeLook)
                EnsureWeaponSurfaceMaterialsPrepared();

            float flareFactor = _combatFlareTimer > 0f ? 1f : 0f;
            if (_profile.IsGlowVisible)
                ApplyAuraMaterialState(flareFactor);
            else
                ApplyWeaponSurfaceEmission(effCol, 0f, breath: 1f);
        }

        /// <summary>
        /// Realça suavemente a aura e os fios geométricos da arma durante ataques/skills (ativo a partir de +1!).
        /// </summary>
        public void TriggerCombatAuraFlare(float durationSeconds = 0.52f, Color? overrideColor = null)
        {
            if (!_profile.IsGlowVisible) return; // +0 permanece aço puro sem aura luminosa
            _combatFlareDuration = Mathf.Max(0.18f, durationSeconds);
            _combatFlareTimer = _combatFlareDuration;
            if (overrideColor.HasValue)
                _combatAccentColor = overrideColor.Value;
            if (_combatRingObj != null) _combatRingObj.SetActive(true);
            if (Application.isPlaying)
            {
                if (_bladeParticles != null && _profile.HasBladeParticles)
                    _bladeParticles.Emit(Mathf.Clamp(Mathf.RoundToInt(_profile.ParticleRate * 0.28f), 2, 12));
                if (_geometricFilaments != null && _profile.HasGeometricFilaments)
                    _geometricFilaments.Emit(Mathf.Clamp(Mathf.RoundToInt(_profile.GeometricFilamentRate * 0.32f), 2, 10));
                if (_orbitSparks != null && _profile.HasOrbitingSparks)
                    _orbitSparks.Emit(Mathf.Clamp(Mathf.RoundToInt(_profile.OrbitSparkRate * 0.25f), 2, 8));
            }
            ApplyAuraMaterialState(flareFactor: 1f);
        }

        public static Color ResolveWeaponAuraColor(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return new Color(0.32f, 0.86f, 1.00f, 0.86f);
            string low = resourcePath.ToLowerInvariant();
            if (low.Contains("void") || low.Contains("abissal") || low.Contains("inquisidor") ||
                low.Contains("katana_prisma") || low.Contains("grimorio_singular") || low.Contains("arco_nebula") ||
                low.Contains("ametista"))
                return new Color(0.76f, 0.28f, 1.00f, 0.90f);
            if (low.Contains("paladina") || low.Contains("solar") || low.Contains("grao_arquiteto") ||
                low.Contains("pistola_pulso") || low.Contains("ouro") || low.Contains("colmeia"))
                return new Color(1.00f, 0.78f, 0.28f, 0.88f);
            if (low.Contains("mercenario") || low.Contains("corsario") || low.Contains("lanca") ||
                low.Contains("machado_orbital") || low.Contains("magma") || low.Contains("brasa") ||
                low.Contains("coral_sangue") || low.Contains("carmesim"))
                return new Color(1.00f, 0.38f, 0.18f, 0.88f);
            if (low.Contains("hibrida") || low.Contains("ampulheta") || low.Contains("lamina_titanio") ||
                low.Contains("arco_composto") || low.Contains("cajado_eter") || low.Contains("machado_plasma") ||
                low.Contains("veneno") || low.Contains("acido"))
                return new Color(0.22f, 0.95f, 0.76f, 0.88f);
            if (low.Contains("sabre_foton") || low.Contains("orbe_safira") || low.Contains("gelo"))
                return new Color(0.24f, 0.62f, 1.00f, 0.90f);
            if (low.Contains("pistolas_quanticas") || low.Contains("rifle_pulso"))
                return new Color(0.26f, 0.94f, 1.00f, 0.90f);
            return new Color(0.30f, 0.86f, 1.00f, 0.88f);
        }

        private static Color ResolveWeaponCombatRingColor(string resourcePath)
        {
            if (!string.IsNullOrEmpty(resourcePath) && resourcePath.ToLowerInvariant().Contains("void"))
                return new Color(0.95f, 0.18f, 0.36f, 0.95f);
            return new Color(1.00f, 0.72f, 0.20f, 0.95f);
        }

        private Color ResolveEffectiveEnchantColor()
        {
            if (_profile.TintBlendWeight <= 0.001f || _profile.TintOverride.a <= 0.001f)
                return _baseAuraColor;
            Color merged = Color.Lerp(_baseAuraColor, _profile.TintOverride, _profile.TintBlendWeight);
            merged.a = Mathf.Max(_baseAuraColor.a, 0.88f);
            return merged;
        }

        private Color ResolveSecondarySparkColor(Color primaryCol)
        {
            if (_profile.SecondaryTint.a <= 0.001f)
                return Color.Lerp(primaryCol, Color.white, 0.38f);
            Color sec = Color.Lerp(primaryCol, _profile.SecondaryTint, 0.72f);
            sec.a = 1f;
            return sec;
        }

        private void Update()
        {
            if (!_profile.IsGlowVisible) return;
            float dt = Time.deltaTime;
            _clock += dt;

            float flare = 0f;
            if (_combatFlareTimer > 0f)
            {
                _combatFlareTimer = Mathf.Max(0f, _combatFlareTimer - dt);
                flare = Mathf.Clamp01(_combatFlareTimer / Mathf.Max(0.1f, _combatFlareDuration));
                if (_combatRingObj != null && _combatFlareTimer <= 0f && !_profile.HasPermanentHiltRing)
                    _combatRingObj.SetActive(false);
            }

            if (_sheathObj != null && _sheathObj.activeSelf)
            {
                // Giro lento da filigrana geométrica em volta da arma — mantém os fios vivos sem jamais tampar a lâmina
                float filigreeSpin = 16f + _enhanceLevel * 1.9f + flare * 55f;
                _sheathObj.transform.Rotate(0f, filigreeSpin * dt, 0f, Space.Self);
            }

            if (_combatRingObj != null && _combatRingObj.activeSelf)
            {
                float spinSpeed = _profile.HasPermanentHiltRing ? (90f + _enhanceLevel * 5f + flare * 160f) : 210f;
                _combatRingObj.transform.Rotate(0f, spinSpeed * dt, 0f, Space.Self);
            }

            ApplyAuraMaterialState(flare);
        }

        private void ApplyAuraMaterialState(float flareFactor)
        {
            if (!_profile.IsGlowVisible) return;

            float breath = 0.90f + 0.10f * Mathf.Sin(_clock * (2.6f + _enhanceLevel * 0.16f));
            Color enchantCol = ResolveEffectiveEnchantColor();
            Color col = Color.Lerp(enchantCol, _combatAccentColor, flareFactor * 0.26f);
            Color rim = new Color(col.r * 1.35f + 0.25f, col.g * 1.35f + 0.25f, col.b * 1.45f + 0.30f, 1f);

            // Teto rígido de transparência e emissão suave: o brilho nunca encobre a malha 3D da arma!
            float emission = Mathf.Min(2.15f, (_profile.BaseEmission + flareFactor * (0.38f + _enhanceLevel * 0.025f)) * breath);
            float alpha = Mathf.Min(0.42f, _profile.BaseAlpha + flareFactor * 0.08f);

            var caustics = GetCachedCausticsTexture();
            if (_sheathMr != null && _sheathMpb != null)
            {
                _sheathMpb.Clear();
                if (caustics != null) _sheathMpb.SetTexture(PropNoiseTex, caustics);
                _sheathMpb.SetColor(PropColor, col);
                _sheathMpb.SetColor(PropRimColor, rim);
                _sheathMpb.SetFloat(PropFresnelPower, _profile.SheathFresnelPower);
                _sheathMpb.SetFloat(PropEmission, emission);
                _sheathMpb.SetFloat(PropAlpha, alpha);
                _sheathMr.SetPropertyBlock(_sheathMpb);
            }

            ApplyWeaponSurfaceEmission(col, flareFactor, breath);

            if (_glowLight != null && _glowLight.enabled)
            {
                _glowLight.color = col;
                _glowLight.intensity = Mathf.Min(1.05f, (_profile.LightIntensity + flareFactor * (0.28f + _enhanceLevel * 0.02f)) * breath);
            }

            if (_combatRingMr != null && _combatRingObj != null && _combatRingObj.activeSelf)
            {
                var ringTex = GetCachedRingTexture();
                float ringFactor = _profile.HasPermanentHiltRing ? Mathf.Max(0.58f, flareFactor) : flareFactor;
                _combatRingMpb.Clear();
                if (ringTex != null) _combatRingMpb.SetTexture(PropMainTex, ringTex);
                if (caustics != null) _combatRingMpb.SetTexture(PropNoiseTex, caustics);
                _combatRingMpb.SetColor(PropColor, _profile.HasPermanentHiltRing ? enchantCol : _combatAccentColor);
                _combatRingMpb.SetColor(PropAccentColor, new Color(1.55f, 1.38f, 0.95f, 1f));
                _combatRingMpb.SetFloat(PropEmission, (1.15f + _enhanceLevel * 0.06f) * ringFactor);
                _combatRingMpb.SetFloat(PropAlpha, Mathf.Min(0.52f, ringFactor * 0.50f));
                _combatRingMr.SetPropertyBlock(_combatRingMpb);
            }
        }

        private void EnsureWeaponSurfaceMaterialsPrepared()
        {
            if (_surfaceMaterialsPrepared || _weaponRoot == null) return;
            _surfaceMaterialsPrepared = true;
            if (_weaponRoot.GetComponent<LavaBladeLook>() != null)
            {
                _hasLavaBladeLook = true;
                return;
            }

            var renderers = _weaponRoot.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null || IsExcludedVfxRenderer(ren, _weaponRoot)) continue;
                var shared = ren.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;

                bool clonedAny = false;
                var updated = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    var src = shared[i];
                    updated[i] = src;
                    if (src == null || !src.HasProperty(PropEmissionColor)) continue;
                    if (!string.IsNullOrEmpty(src.name) && src.name.IndexOf("LavaObsidian", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    var inst = new Material(src) { name = $"{src.name}_EnchantGlow" };
                    bool hadKw = src.IsKeywordEnabled("_EMISSION");
                    Color origEm = hadKw ? src.GetColor(PropEmissionColor) : Color.black;
                    bool hasMap = src.HasProperty("_EmissionMap") && src.GetTexture("_EmissionMap") != null;

                    updated[i] = inst;
                    clonedAny = true;
                    _ownedWeaponMaterials.Add(inst);
                    _surfaceSlots.Add(new WeaponSurfaceMatSlot
                    {
                        Renderer = ren,
                        MaterialIndex = i,
                        OriginalMaterial = src,
                        InstanceMaterial = inst,
                        OriginalEmissionColor = origEm,
                        OriginallyHadEmissionKeyword = hadKw,
                        HasEmissionMap = hasMap
                    });
                }

                if (clonedAny)
                    ren.sharedMaterials = updated;
            }
        }

        private void ApplyWeaponSurfaceEmission(Color enchantCol, float flareFactor, float breath)
        {
            if (_surfaceSlots.Count == 0) return;

            if (!_profile.IsGlowVisible)
            {
                for (int i = 0; i < _surfaceSlots.Count; i++)
                {
                    var slot = _surfaceSlots[i];
                    if (slot.InstanceMaterial == null) continue;
                    slot.InstanceMaterial.SetColor(PropEmissionColor, slot.OriginalEmissionColor);
                    if (!slot.OriginallyHadEmissionKeyword)
                        slot.InstanceMaterial.DisableKeyword("_EMISSION");
                }
                return;
            }

            float surfIntensity = Mathf.Min(0.86f, (_profile.BladeSurfaceEmission + flareFactor * (0.20f + _enhanceLevel * 0.015f)) * breath);
            for (int i = 0; i < _surfaceSlots.Count; i++)
            {
                var slot = _surfaceSlots[i];
                if (slot.InstanceMaterial == null) continue;
                slot.InstanceMaterial.EnableKeyword("_EMISSION");
                slot.InstanceMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

                Color targetEm = slot.HasEmissionMap
                    ? (slot.OriginalEmissionColor + enchantCol * (surfIntensity * 1.15f))
                    : (enchantCol * surfIntensity);
                targetEm.a = 1f;
                slot.InstanceMaterial.SetColor(PropEmissionColor, targetEm);
            }
        }

        /// <summary>
        /// Gera uma malha procedural aberta de filigrana geométrica (3 fios helicoidais facetados ultra-finos)
        /// no volume normalizado X=[-0.24, 0.24], Y=[0, 1.35], Z=[-0.2078, 0.2078].
        /// Substitui definitivamente o antigo cone sólido que escondia a arma!
        /// </summary>
        private static Mesh GetOrCreateGeometricFiligreeMesh()
        {
            if (_geometricFiligreeMesh != null) return _geometricFiligreeMesh;

            const int strandCount = 3;
            const int segsPerStrand = 22;
            const float halfW = WeaponEnchantGlowRules.ShardSpikeHalfWidth;   // 0.24
            const float halfD = WeaponEnchantGlowRules.ShardSpikeHalfDepth;   // 0.2078
            const float totalLen = WeaponEnchantGlowRules.ShardSpikeLength;   // 1.35

            var verts = new List<Vector3>(strandCount * (segsPerStrand + 1) * 4);
            var uvs = new List<Vector2>(strandCount * (segsPerStrand + 1) * 4);
            var tris = new List<int>(strandCount * segsPerStrand * 24);

            for (int s = 0; s < strandCount; s++)
            {
                float baseAngle = s * (Mathf.PI * 2f / strandCount);
                float turns = (s == 1) ? -1.15f : 1.35f; // contra-espiral elegante
                float radiusMult = (s == 1) ? 0.92f : 1.0f;
                int strandBaseVert = verts.Count;

                for (int i = 0; i <= segsPerStrand; i++)
                {
                    float t = i / (float)segsPerStrand;
                    // Afina suavemente nas pontas (base e ponta da lâmina) para silhueta geométrica de diamante
                    float env = Mathf.Sin(t * Mathf.PI);
                    float y = Mathf.Lerp(0.05f, totalLen - 0.03f, t);
                    float taper = Mathf.Lerp(0.95f, 0.22f, t * t);
                    float angle = baseAngle + t * turns * Mathf.PI * 2f;

                    float rx = halfW * taper * radiusMult;
                    float rz = halfD * taper * radiusMult;
                    Vector3 center = new Vector3(Mathf.Cos(angle) * rx, y, Mathf.Sin(angle) * rz);

                    // Fio facetado ultra-fino (largura geométrica ~0.015): >88% de espaço vazio mostrando a arma 3D!
                    float wireW = (0.006f + 0.014f * env);
                    Vector3 radialDir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)).normalized;
                    Vector3 sideDir = new Vector3(-radialDir.z, 0.25f, radialDir.x).normalized;

                    verts.Add(center + radialDir * wireW);
                    verts.Add(center + sideDir * (wireW * 0.72f));
                    verts.Add(center - radialDir * (wireW * 0.55f));
                    verts.Add(center - sideDir * (wireW * 0.72f));

                    uvs.Add(new Vector2(0.0f, t));
                    uvs.Add(new Vector2(0.33f, t));
                    uvs.Add(new Vector2(0.66f, t));
                    uvs.Add(new Vector2(1.0f, t));
                }

                for (int i = 0; i < segsPerStrand; i++)
                {
                    int ring0 = strandBaseVert + i * 4;
                    int ring1 = ring0 + 4;
                    for (int k = 0; k < 4; k++)
                    {
                        int kNext = (k + 1) & 3;
                        int a = ring0 + k;
                        int b = ring0 + kNext;
                        int c = ring1 + k;
                        int d = ring1 + kNext;
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(b); tris.Add(c); tris.Add(d);
                    }
                }
            }

            var mesh = new Mesh { name = "PD_WeaponEnchantGeometricFiligree" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _geometricFiligreeMesh = mesh;
            return _geometricFiligreeMesh;
        }

        private static void MeasureWeaponLocalBounds(
            Transform weaponRoot,
            out bool found,
            out float minX, out float maxX,
            out float minY, out float maxY,
            out float minZ, out float maxZ)
        {
            found = false;
            minX = minY = minZ = float.MaxValue;
            maxX = maxY = maxZ = float.MinValue;
            Matrix4x4 invRoot = weaponRoot.worldToLocalMatrix;

            var filters = weaponRoot.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                if (IsOwnedVfxTransform(mf.transform, weaponRoot)) continue;
                AccumulateBounds(mf.sharedMesh.bounds, invRoot * mf.transform.localToWorldMatrix,
                    ref found, ref minX, ref maxX, ref minY, ref maxY, ref minZ, ref maxZ);
            }

            if (!found)
            {
                var smrs = weaponRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < smrs.Length; i++)
                {
                    var smr = smrs[i];
                    if (smr == null || smr.sharedMesh == null) continue;
                    if (IsOwnedVfxTransform(smr.transform, weaponRoot)) continue;
                    AccumulateBounds(smr.sharedMesh.bounds, invRoot * smr.transform.localToWorldMatrix,
                        ref found, ref minX, ref maxX, ref minY, ref maxY, ref minZ, ref maxZ);
                }
            }
        }

        private static void AccumulateBounds(
            Bounds b,
            Matrix4x4 toRoot,
            ref bool found,
            ref float minX, ref float maxX,
            ref float minY, ref float maxY,
            ref float minZ, ref float maxZ)
        {
            Vector3 c = b.center;
            Vector3 e = b.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 p = toRoot.MultiplyPoint3x4(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z));
                if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
                if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;
                found = true;
            }
        }

        private static bool IsExcludedVfxRenderer(Renderer ren, Transform weaponRoot)
        {
            if (ren is ParticleSystemRenderer || ren is TrailRenderer || ren is LineRenderer)
                return true;
            return IsOwnedVfxTransform(ren.transform, weaponRoot);
        }

        private static bool IsOwnedVfxTransform(Transform tr, Transform weaponRoot)
        {
            for (Transform cur = tr; cur != null && cur != weaponRoot; cur = cur.parent)
            {
                string n = cur.name;
                if (string.IsNullOrEmpty(n)) continue;
                if (n.IndexOf("WeaponBladeAura", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("WeaponCombatHiltAura", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("WeaponEnchant", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("SwingEchoRibbon", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("SwingTrail", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Bowstring", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("LavaBladeGlow", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static Texture2D GetCachedCausticsTexture()
        {
            if (!_causticsTexLoaded)
            {
                _causticsTexLoaded = true;
                _cachedCausticsTex = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.CausticsFine)
                    ?? VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.VoronoiEnergy);
            }
            return _cachedCausticsTex;
        }

        private static Texture2D GetCachedRingTexture()
        {
            if (!_ringTexLoaded)
            {
                _ringTexLoaded = true;
                _cachedRingTex = Resources.Load<Texture2D>("Textures/VFX/vfx_vortex_swirl")
                    ?? VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.AnuCircle);
            }
            return _cachedRingTex;
        }

        private static Material ResolveParticleMaterial(int shapeMode)
        {
            var micro = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(shapeMode);
            if (micro != null && micro.shader != null && micro.shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) < 0)
                return micro;

            var skillMat = SkillWorldVfx.MaterialFor(GetSoftMoteTexture(), additive: true);
            if (skillMat != null && skillMat.shader != null && skillMat.shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) < 0)
                return skillMat;

            if (_fallbackAdditiveMoteMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    var tex = GetSoftMoteTexture();
                    var m = new Material(sh) { name = "WeaponBladeFallbackAdditiveMote" };
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                    if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
                    if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                    if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
                    if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)BlendMode.One);
                    if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.EnableKeyword("_BLENDMODE_ADD");
                    m.renderQueue = 3050;
                    _fallbackAdditiveMoteMat = m;
                }
            }
            return _fallbackAdditiveMoteMat;
        }

        private static Material ResolveGeometricFilamentMaterial()
        {
            if (_geometricFilamentMat != null) return _geometricFilamentMat;
            var tex = GetGeometricFilamentTexture();
            var skillMat = SkillWorldVfx.MaterialFor(tex, additive: true);
            if (skillMat != null && skillMat.shader != null && skillMat.shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) < 0)
            {
                _geometricFilamentMat = skillMat;
                return _geometricFilamentMat;
            }

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (sh != null)
            {
                var m = new Material(sh) { name = "WeaponBladeGeometricFilamentMat" };
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
                if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)BlendMode.One);
                if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.EnableKeyword("_BLENDMODE_ADD");
                m.renderQueue = 3052;
                _geometricFilamentMat = m;
            }
            return _geometricFilamentMat ?? ResolveParticleMaterial(shapeMode: 0);
        }

        /// <summary>Textura geométrica de fio cristalino fino com losango central e pontas afiadas para partículas esticadas.</summary>
        private static Texture2D GetGeometricFilamentTexture()
        {
            if (_geometricFilamentTex != null) return _geometricFilamentTex;
            const int w = 64, h = 64;
            _geometricFilamentTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "WeaponBladeGeometricFilamentTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = ((y + 0.5f) / h) * 2f - 1f; // ao longo do comprimento do fio
                float lenMask = Mathf.Clamp01(1f - Mathf.Abs(ny));
                float taper = Mathf.Pow(lenMask, 0.72f);
                for (int x = 0; x < w; x++)
                {
                    float nx = ((x + 0.5f) / w) * 2f - 1f;
                    // Fio central agudo + micro-faceta geométrica losangular no meio
                    float coreWidth = Mathf.Max(0.05f, 0.14f * taper);
                    float core = Mathf.Clamp01(1f - Mathf.Abs(nx) / coreWidth);
                    float diamond = Mathf.Clamp01(1f - (Mathf.Abs(nx) * 2.4f + Mathf.Abs(ny) * 1.15f));
                    float v = Mathf.Clamp01(core * core * 0.85f + diamond * diamond * 0.45f) * lenMask;
                    px[y * w + x] = new Color(v, v, v, v);
                }
            }
            _geometricFilamentTex.SetPixels(px);
            _geometricFilamentTex.Apply(false, false);
            return _geometricFilamentTex;
        }

        private static Texture2D GetSoftMoteTexture()
        {
            if (_softMoteTex != null) return _softMoteTex;
            const int sz = 64;
            _softMoteTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "WeaponBladeSoftMotePremult",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = ((y + 0.5f) / sz) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = ((x + 0.5f) / sz) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = r >= 0.94f ? 0f : Mathf.Clamp01(1f - r / 0.94f);
                    float v = a * a * a;
                    px[y * sz + x] = new Color(v, v, v, v);
                }
            }
            _softMoteTex.SetPixels(px);
            _softMoteTex.Apply(false, false);
            return _softMoteTex;
        }

        private void ReleaseOwnedSurfaceMaterials()
        {
            for (int i = 0; i < _surfaceSlots.Count; i++)
            {
                var slot = _surfaceSlots[i];
                if (slot.Renderer != null && slot.OriginalMaterial != null)
                {
                    var mats = slot.Renderer.sharedMaterials;
                    if (mats != null && slot.MaterialIndex >= 0 && slot.MaterialIndex < mats.Length && mats[slot.MaterialIndex] == slot.InstanceMaterial)
                    {
                        mats[slot.MaterialIndex] = slot.OriginalMaterial;
                        slot.Renderer.sharedMaterials = mats;
                    }
                }
            }
            for (int i = 0; i < _ownedWeaponMaterials.Count; i++)
                SafeDestroy(_ownedWeaponMaterials[i]);
            _ownedWeaponMaterials.Clear();
            _surfaceSlots.Clear();
            _surfaceMaterialsPrepared = false;
        }

        private void OnDestroy()
        {
            ReleaseOwnedSurfaceMaterials();
            if (_sheathObj != null) SafeDestroy(_sheathObj);
            if (_combatRingObj != null) SafeDestroy(_combatRingObj);
            if (_bladeParticles != null) SafeDestroy(_bladeParticles.gameObject);
            if (_geometricFilaments != null) SafeDestroy(_geometricFilaments.gameObject);
            if (_orbitSparks != null) SafeDestroy(_orbitSparks.gameObject);
            if (_glowLight != null) SafeDestroy(_glowLight.gameObject);
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
