using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Portal dourado multicamada AAA usado na entrada e na fuga do Monstro Jackpot (Coletor Dourado).
    /// Arquitetura sem primitivas cilíndricas, sem cantos quadrados e com duplo-lado (<c>_Cull = 0</c>):
    /// 1) Núcleo de vórtice oval (<c>PlanetDiscover/VFX/CosmicPortalVortex</c>, <c>_ArchMode = 1</c>);
    /// 2) Névoa espiral dourada aditiva em contrarrotação no eixo local Z;
    /// 3) Anel rúnico de tesouro dourado ornamentado girando no eixo local Z;
    /// 4) Clarão de corona solar na abertura e no fechamento;
    /// 5) Runa de contato ancorada no solo;
    /// 6) Fagulhas celestiais orbitais em espaço mundial (sem escala dupla);
    /// 7) Luz pontual dourada pulsante com cintilação sutil.
    /// </summary>
    public sealed class GoldenJackpotPortalVfx : MonoBehaviour
    {
        private const string VortexShaderResourcePath = "Shaders/VFX/VFX_CosmicPortalVortex";
        private const string SwirlMistTexPath = "Textures/VFX/vfx_vortex_swirl";
        private const string RuneRingTexPath = "Textures/VFX/GoldenPortal/tex_golden_portal_ring";
        private const string FlashCoronaTexPath = "Textures/VFX/vfx_solar_corona_flare";
        private const string GroundRuneTexPath = "Textures/Checkpoint/Tex_Checkpoint_RuneCircle";
        private const string SparkStarTexPath = "Textures/VFX/GoldenPortal/tex_golden_spark_star";

        private const float CenterHeightOffset = 1.48f;
        private const float OpenSeconds = 0.28f;
        private const float CloseSeconds = 0.50f;
        private const float SparkTailMaxSeconds = 0.35f;

        private const float CoreWidth = 2.05f;
        private const float CoreHeight = 2.55f;
        private const float CoreBaseIntensity = 1.45f;

        private const float MistWidth = 2.32f;
        private const float MistHeight = 2.86f;
        private const float MistLocalZ = -0.02f;
        private const float MistSpinDegPerSec = -36f;

        private const float RingWidth = 2.55f;
        private const float RingHeight = 3.12f;
        private const float RingLocalZ = -0.045f;
        private const float RingSpinDegPerSec = 22f;

        private const float FlashSize = 3.2f;
        private const float FlashLocalZ = -0.06f;
        private const float FlashOpenDuration = 0.32f;

        private const float GroundRuneSize = 2.4f;
        private const float GroundRuneOffsetY = -1.44f;
        private const float GroundRuneSpinDegPerSec = 18f;

        private const float LightRange = 10.5f;
        private const float BaseLightIntensity = 5.8f;

        private static readonly Color CoreDeepColor = new Color(0.18f, 0.08f, 0.01f, 1f);
        private static readonly Color CoreSwirlPrimary = new Color(1.00f, 0.72f, 0.14f, 1f) * 1.45f;
        private static readonly Color CoreSwirlSecondary = new Color(1.00f, 0.94f, 0.56f, 1f) * 1.65f;
        private static readonly Color CoreRimGold = new Color(1.00f, 0.88f, 0.42f, 1f) * 1.9f;
        private static readonly Color MistGoldHdr = new Color(1.00f, 0.78f, 0.24f, 1f) * 1.35f;
        private static readonly Color RingGoldHdr = new Color(1.00f, 0.88f, 0.52f, 1f) * 1.30f;
        private static readonly Color FlashGoldHdr = new Color(1.00f, 0.90f, 0.50f, 1f) * 1.85f;
        private static readonly Color GroundRuneGoldHdr = new Color(1.00f, 0.78f, 0.26f, 1f) * 1.25f;
        private static readonly Color PointLightColor = new Color(1.00f, 0.80f, 0.28f, 1f);

        private static Mesh _cachedSubdividedQuad;
        private static Mesh _cachedFlatQuad;
        private static Texture2D _fallbackStarTex;

        private readonly List<Material> _runtimeMaterials = new List<Material>(6);

        private Transform _bodyRoot;
        private Transform _swirlMistSpinner;
        private Transform _runeRingSpinner;
        private Transform _flashTransform;
        private Renderer _flashRenderer;
        private Transform _groundRuneTransform;
        private Light _pointLight;
        private ParticleSystem _sparks;

        private Material _coreMat;
        private Material _mistMat;
        private Material _ringMat;
        private Material _flashMat;
        private Material _groundRuneMat;

        private float _age;
        private float _holdSeconds = 1.15f;
        private float _baseScale = 1.05f;
        private bool _sparksStopped;
        private bool _visualsHidden;

        /// <summary>
        /// Instancia o portal dourado multicamada orientado por <paramref name="rotation"/> com base em <paramref name="worldPos"/>.
        /// </summary>
        public static GoldenJackpotPortalVfx Spawn(Vector3 worldPos, Quaternion rotation, float holdSeconds = 1.25f, float scale = 1.0f)
        {
            float clampedScale = Mathf.Max(0.5f, scale);
            var root = new GameObject("GoldenJackpotPortalVfx");
            root.transform.position = worldPos + Vector3.up * (CenterHeightOffset * clampedScale);
            root.transform.rotation = rotation;
            root.transform.localScale = Vector3.one;

            var fx = root.AddComponent<GoldenJackpotPortalVfx>();
            fx._holdSeconds = Mathf.Max(0.4f, holdSeconds);
            fx._baseScale = clampedScale;
            fx.BuildVisuals();
            return fx;
        }

        private void BuildVisuals()
        {
            // Raiz animada apenas para as camadas verticais ovais (mantém solo e partículas sem escala dupla).
            var bodyGo = new GameObject("GoldenPortalBodyRoot");
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localPosition = Vector3.zero;
            bodyGo.transform.localRotation = Quaternion.identity;
            bodyGo.transform.localScale = Vector3.zero;
            _bodyRoot = bodyGo.transform;

            BuildCoreLayer(_bodyRoot);
            BuildSwirlMistLayer(_bodyRoot);
            BuildRuneRingLayer(_bodyRoot);
            BuildFlashLayer(_bodyRoot);
            BuildGroundRuneLayer(transform);
            BuildSparksLayer(transform);
            BuildPointLight(transform);

            ApplyAnimationState(0f);
        }

        private void BuildCoreLayer(Transform parent)
        {
            var go = new GameObject("GoldenPortalVortexCore");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(CoreWidth, CoreHeight, 1f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateSubdividedQuad();

            var mr = go.AddComponent<MeshRenderer>();
            ConfigureRendererNoShadows(mr);

            Shader vortexShader = Resources.Load<Shader>(VortexShaderResourcePath)
                ?? Shader.Find(CosmicPortalArchVfx.ShaderName);

            if (vortexShader != null && vortexShader.isSupported)
            {
                _coreMat = TrackMaterial(new Material(vortexShader) { name = "Mat_GoldenPortalVortexCore" });
                if (_coreMat.HasProperty("_ArchMode")) _coreMat.SetFloat("_ArchMode", 1f);
                if (_coreMat.HasProperty("_DeepColor")) _coreMat.SetColor("_DeepColor", CoreDeepColor);
                if (_coreMat.HasProperty("_SwirlPrimary")) _coreMat.SetColor("_SwirlPrimary", CoreSwirlPrimary);
                if (_coreMat.HasProperty("_SwirlSecondary")) _coreMat.SetColor("_SwirlSecondary", CoreSwirlSecondary);
                if (_coreMat.HasProperty("_RimGold")) _coreMat.SetColor("_RimGold", CoreRimGold);
                if (_coreMat.HasProperty("_SwirlSpeed")) _coreMat.SetFloat("_SwirlSpeed", 1.65f);
                if (_coreMat.HasProperty("_InwardFlow")) _coreMat.SetFloat("_InwardFlow", 0.9f);
                if (_coreMat.HasProperty("_Turbulence")) _coreMat.SetFloat("_Turbulence", 1.15f);
                if (_coreMat.HasProperty("_Intensity")) _coreMat.SetFloat("_Intensity", CoreBaseIntensity);
                if (_coreMat.HasProperty("_EdgeSoftness")) _coreMat.SetFloat("_EdgeSoftness", 0.22f);
                if (_coreMat.HasProperty("_Cull")) _coreMat.SetFloat("_Cull", 0f);
                _coreMat.renderQueue = (int)RenderQueue.Transparent + 15;
            }
            else
            {
                // Fallback URP transparente configurado corretamente (nunca bloco opaco).
                _coreMat = CreateUrpQuadMaterial(
                    "Mat_GoldenPortalVortexCoreFallback",
                    Resources.Load<Texture2D>(SwirlMistTexPath),
                    new Color(1.00f, 0.78f, 0.20f, 0.88f),
                    additive: false,
                    renderQueue: (int)RenderQueue.Transparent + 15);
            }

            mr.sharedMaterial = _coreMat;
        }

        private void BuildSwirlMistLayer(Transform parent)
        {
            // Pai aplica a proporção oval fixa; filho gira limpo em local Z sem distorcer a elipse.
            var ovalWrapper = new GameObject("GoldenPortalSwirlMistOval");
            ovalWrapper.transform.SetParent(parent, false);
            ovalWrapper.transform.localPosition = new Vector3(0f, 0f, MistLocalZ);
            ovalWrapper.transform.localRotation = Quaternion.identity;
            ovalWrapper.transform.localScale = new Vector3(MistWidth, MistHeight, 1f);

            var spinner = new GameObject("GoldenPortalSwirlMist");
            spinner.transform.SetParent(ovalWrapper.transform, false);
            spinner.transform.localPosition = Vector3.zero;
            spinner.transform.localRotation = Quaternion.identity;
            spinner.transform.localScale = Vector3.one;
            _swirlMistSpinner = spinner.transform;

            var mf = spinner.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateFlatQuad();

            var mr = spinner.AddComponent<MeshRenderer>();
            ConfigureRendererNoShadows(mr);

            var tex = Resources.Load<Texture2D>(SwirlMistTexPath);
            _mistMat = CreateUrpQuadMaterial(
                "Mat_GoldenPortalSwirlMist",
                tex,
                WithAlpha(MistGoldHdr, 0f),
                additive: true,
                renderQueue: (int)RenderQueue.Transparent + 18);
            mr.sharedMaterial = _mistMat;
        }

        private void BuildRuneRingLayer(Transform parent)
        {
            // Pai mantém a moldura oval ereta; filho rotaciona o anel rúnico no eixo local Z.
            var ovalWrapper = new GameObject("GoldenPortalRuneRingOval");
            ovalWrapper.transform.SetParent(parent, false);
            ovalWrapper.transform.localPosition = new Vector3(0f, 0f, RingLocalZ);
            ovalWrapper.transform.localRotation = Quaternion.identity;
            ovalWrapper.transform.localScale = new Vector3(RingWidth, RingHeight, 1f);

            var spinner = new GameObject("GoldenPortalRuneRing");
            spinner.transform.SetParent(ovalWrapper.transform, false);
            spinner.transform.localPosition = Vector3.zero;
            spinner.transform.localRotation = Quaternion.identity;
            spinner.transform.localScale = Vector3.one;
            _runeRingSpinner = spinner.transform;

            var mf = spinner.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateFlatQuad();

            var mr = spinner.AddComponent<MeshRenderer>();
            ConfigureRendererNoShadows(mr);

            Texture2D tex = Resources.Load<Texture2D>(RuneRingTexPath)
                ?? Resources.Load<Texture2D>(GroundRuneTexPath);
            _ringMat = CreateUrpQuadMaterial(
                "Mat_GoldenPortalRuneRing",
                tex,
                WithAlpha(RingGoldHdr, 0f),
                additive: false,
                renderQueue: (int)RenderQueue.Transparent + 22);
            mr.sharedMaterial = _ringMat;
        }

        private void BuildFlashLayer(Transform parent)
        {
            var go = new GameObject("GoldenPortalFlash");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, FlashLocalZ);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(FlashSize, FlashSize, 1f);
            _flashTransform = go.transform;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateFlatQuad();

            var mr = go.AddComponent<MeshRenderer>();
            ConfigureRendererNoShadows(mr);
            _flashRenderer = mr;

            var tex = Resources.Load<Texture2D>(FlashCoronaTexPath);
            _flashMat = CreateUrpQuadMaterial(
                "Mat_GoldenPortalFlash",
                tex,
                WithAlpha(FlashGoldHdr, 0f),
                additive: true,
                renderQueue: (int)RenderQueue.Transparent + 28);
            mr.sharedMaterial = _flashMat;
        }

        private void BuildGroundRuneLayer(Transform rootParent)
        {
            var go = new GameObject("GoldenPortalGroundRune");
            go.transform.SetParent(rootParent, false);
            go.transform.localPosition = new Vector3(0f, GroundRuneOffsetY * _baseScale, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(GroundRuneSize * _baseScale, GroundRuneSize * _baseScale, 1f);
            _groundRuneTransform = go.transform;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateFlatQuad();

            var mr = go.AddComponent<MeshRenderer>();
            ConfigureRendererNoShadows(mr);

            var tex = Resources.Load<Texture2D>(GroundRuneTexPath);
            _groundRuneMat = CreateUrpQuadMaterial(
                "Mat_GoldenPortalGroundRune",
                tex,
                WithAlpha(GroundRuneGoldHdr, 0f),
                additive: true,
                renderQueue: (int)RenderQueue.Transparent + 10);
            mr.sharedMaterial = _groundRuneMat;
        }

        private void BuildSparksLayer(Transform rootParent)
        {
            var psGo = new GameObject("GoldenPortalSparks");
            psGo.transform.SetParent(rootParent, false);
            psGo.transform.localPosition = Vector3.zero;
            psGo.transform.localRotation = Quaternion.identity;
            psGo.transform.localScale = Vector3.one;

            _sparks = psGo.AddComponent<ParticleSystem>();

            var main = _sparks.main;
            main.duration = Mathf.Max(1.0f, OpenSeconds + _holdSeconds);
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f * _baseScale, 0.28f * _baseScale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.98f, 0.82f, 1.0f),
                new Color(1.00f, 0.80f, 0.26f, 0.95f));
            main.maxParticles = 96;

            var em = _sparks.emission;
            em.enabled = true;
            em.rateOverTime = 44f;

            // Raio base não escalado multiplicado uma única vez via shape.scale (acompanha o oval).
            var shape = _sparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.05f;
            shape.radiusThickness = 0.38f;
            shape.scale = new Vector3(_baseScale, _baseScale * (CoreHeight / CoreWidth), 1f);

            var vel = _sparks.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.30f, 0.30f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(1.45f, 2.35f);
            vel.radial = new ParticleSystem.MinMaxCurve(-0.32f, 0.12f);

            var sizeLife = _sparks.sizeOverLifetime;
            sizeLife.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 4f, 4f),
                new Keyframe(0.22f, 1.05f, 0f, 0f),
                new Keyframe(0.68f, 0.82f, -1f, -1f),
                new Keyframe(1f, 0f, -2.5f, 0f));
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colLife = _sparks.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.98f, 0.86f), 0f),
                    new GradientColorKey(new Color(1.00f, 0.80f, 0.26f), 0.52f),
                    new GradientColorKey(new Color(1.00f, 0.56f, 0.10f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.18f),
                    new GradientAlphaKey(0.85f, 0.68f),
                    new GradientAlphaKey(0f, 1f)
                });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var rotLife = _sparks.rotationOverLifetime;
            rotLife.enabled = true;
            rotLife.z = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);

            var noise = _sparks.noise;
            noise.enabled = true;
            noise.strength = 0.28f;
            noise.frequency = 1.15f;
            noise.scrollSpeed = 0.45f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            ConfigureRendererNoShadows(psr);

            var tmpl = Resources.Load<Material>("VFX/SkillVfxAdditive");
            Shader pShader = (tmpl != null && tmpl.shader != null && tmpl.shader.isSupported)
                ? tmpl.shader
                : (Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Particles/Standard Unlit")
                    ?? Shader.Find("Sprites/Default"));

            var sparkMat = TrackMaterial(new Material(pShader) { name = "Mat_GoldenPortalSparks" });
            Texture2D starTex = Resources.Load<Texture2D>(SparkStarTexPath) ?? GetOrCreateFallbackStarTexture();
            if (sparkMat.HasProperty("_BaseMap")) sparkMat.SetTexture("_BaseMap", starTex);
            if (sparkMat.HasProperty("_MainTex")) sparkMat.SetTexture("_MainTex", starTex);
            SetMatColor(sparkMat, Color.white);
            ConfigureTransparentBlend(sparkMat, additive: true, renderQueue: (int)RenderQueue.Transparent + 35);

            if (sparkMat.HasProperty("_SoftParticlesEnabled"))
            {
                sparkMat.SetFloat("_SoftParticlesEnabled", 1f);
                if (sparkMat.HasProperty("_SoftParticlesNearFadeDistance")) sparkMat.SetFloat("_SoftParticlesNearFadeDistance", 0f);
                if (sparkMat.HasProperty("_SoftParticlesFarFadeDistance")) sparkMat.SetFloat("_SoftParticlesFarFadeDistance", 0.55f);
                sparkMat.EnableKeyword("_SOFTPARTICLES_ON");
                sparkMat.EnableKeyword("_FADING_ON");
            }

            psr.sharedMaterial = sparkMat;
            _sparks.Emit(22);
        }

        private void BuildPointLight(Transform rootParent)
        {
            var lightGo = new GameObject("GoldenPortalLight");
            lightGo.transform.SetParent(rootParent, false);
            lightGo.transform.localPosition = Vector3.zero;
            _pointLight = lightGo.AddComponent<Light>();
            _pointLight.type = LightType.Point;
            _pointLight.color = PointLightColor;
            _pointLight.range = LightRange * Mathf.Max(0.75f, _baseScale);
            _pointLight.intensity = 0f;
            _pointLight.shadows = LightShadows.None;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            float total = OpenSeconds + _holdSeconds + CloseSeconds;

            if (_age >= total)
            {
                if (!_visualsHidden)
                {
                    _visualsHidden = true;
                    StopSparksEmitting();
                    if (_bodyRoot != null) _bodyRoot.gameObject.SetActive(false);
                    if (_groundRuneTransform != null) _groundRuneTransform.gameObject.SetActive(false);
                    if (_pointLight != null) _pointLight.enabled = false;
                }

                if (_sparks == null || _sparks.particleCount == 0 || _age >= total + SparkTailMaxSeconds)
                    Destroy(gameObject);
                return;
            }

            if (_age >= OpenSeconds + _holdSeconds)
                StopSparksEmitting();

            ApplyAnimationState(dt);
        }

        private void ApplyAnimationState(float dt)
        {
            float holdEnd = OpenSeconds + _holdSeconds;
            float scaleX;
            float scaleY;
            float coreIntensityMul;
            float mistAlpha;
            float ringAlpha;
            float groundAlpha;
            float groundScaleMul;
            float lightEnvelope;

            if (_age < OpenSeconds)
            {
                float t = Mathf.Clamp01(_age / OpenSeconds);
                float easeBack = EaseOutBack(t);
                float easeCubic = EaseOutCubic(t);

                // Fenda vertical que se abre rapidamente em um oval dourado com leve overshoot.
                scaleX = easeBack * Mathf.Lerp(0.32f, 1f, easeCubic);
                scaleY = easeBack * Mathf.Lerp(0.72f, 1f, easeCubic);
                coreIntensityMul = Mathf.Lerp(0.28f, 1.42f, Mathf.Clamp01(t * 2.8f)) * Mathf.Lerp(1.18f, 1f, easeCubic);
                mistAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.4f)) * 0.88f;
                ringAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.55f));
                groundAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.4f)) * 0.82f;
                groundScaleMul = Mathf.Lerp(0.45f, 1f, easeCubic);
                lightEnvelope = easeCubic * (1f + 0.48f * (1f - t));
            }
            else if (_age < holdEnd)
            {
                float holdAge = _age - OpenSeconds;
                float breathe = 1f + Mathf.Sin(holdAge * 6.5f) * 0.025f;
                scaleX = breathe;
                scaleY = 1f + Mathf.Sin(holdAge * 6.5f + 1.1f) * 0.020f;
                coreIntensityMul = 1f + 0.08f * Mathf.Sin(holdAge * 8.2f);
                mistAlpha = 0.88f * (0.92f + 0.08f * Mathf.Sin(holdAge * 5.0f));
                ringAlpha = 1f;
                groundAlpha = 0.82f * (0.90f + 0.10f * Mathf.Sin(holdAge * 4.2f));
                groundScaleMul = 1f + 0.03f * Mathf.Sin(holdAge * 4.2f);
                lightEnvelope = 1f;
            }
            else
            {
                float t = Mathf.Clamp01((_age - holdEnd) / CloseSeconds);
                float inv = 1f - t;
                scaleX = Mathf.Max(0f, inv * inv * (1f + 0.12f * Mathf.Sin(t * Mathf.PI)));
                scaleY = Mathf.Max(0f, Mathf.Pow(inv, 1.45f));
                coreIntensityMul = Mathf.Max(0f, inv * (1f + 0.45f * Mathf.Sin(Mathf.Clamp01(t * 2.2f) * Mathf.PI)));
                mistAlpha = Mathf.Max(0f, inv * 0.88f);
                ringAlpha = Mathf.Max(0f, Mathf.Pow(inv, 1.25f));
                groundAlpha = Mathf.Max(0f, inv * inv * 0.82f);
                groundScaleMul = Mathf.Lerp(1f, 0.35f, t * t);
                lightEnvelope = inv * inv;
            }

            if (_bodyRoot != null)
                _bodyRoot.localScale = new Vector3(_baseScale * scaleX, _baseScale * scaleY, _baseScale);

            if (dt > 0f)
            {
                if (_swirlMistSpinner != null)
                    _swirlMistSpinner.Rotate(0f, 0f, MistSpinDegPerSec * dt, Space.Self);
                if (_runeRingSpinner != null)
                    _runeRingSpinner.Rotate(0f, 0f, RingSpinDegPerSec * dt, Space.Self);
                if (_groundRuneTransform != null)
                    _groundRuneTransform.Rotate(0f, 0f, GroundRuneSpinDegPerSec * dt, Space.Self);
            }

            if (_coreMat != null)
            {
                if (_coreMat.HasProperty("_Intensity"))
                    _coreMat.SetFloat("_Intensity", CoreBaseIntensity * coreIntensityMul);
                else
                    SetMatColor(_coreMat, WithAlpha(new Color(1.00f, 0.78f, 0.20f, 1f), Mathf.Clamp01(coreIntensityMul * 0.88f)));
            }

            if (_mistMat != null)
                SetMatColor(_mistMat, WithAlpha(MistGoldHdr, mistAlpha));

            if (_ringMat != null)
                SetMatColor(_ringMat, WithAlpha(RingGoldHdr, ringAlpha));

            if (_groundRuneTransform != null)
            {
                float gSize = GroundRuneSize * _baseScale * groundScaleMul;
                _groundRuneTransform.localScale = new Vector3(gSize, gSize, 1f);
            }
            if (_groundRuneMat != null)
                SetMatColor(_groundRuneMat, WithAlpha(GroundRuneGoldHdr, groundAlpha));

            UpdateFlashLayer(holdEnd);

            if (_pointLight != null)
            {
                float shimmer = 1f + 0.08f * Mathf.Sin(_age * 13.7f) + 0.05f * Mathf.Sin(_age * 29.3f);
                _pointLight.intensity = Mathf.Max(0f, BaseLightIntensity * lightEnvelope * shimmer);
            }
        }

        private void UpdateFlashLayer(float holdEnd)
        {
            if (_flashRenderer == null || _flashTransform == null || _flashMat == null)
                return;

            float flashAlpha = 0f;
            float flashScaleMul = 1f;

            if (_age < FlashOpenDuration)
            {
                float ft = Mathf.Clamp01(_age / FlashOpenDuration);
                float rise = Mathf.Sin(Mathf.Min(1f, ft * 3.0f) * Mathf.PI * 0.5f);
                flashAlpha = rise * Mathf.Pow(1f - ft, 1.8f) * 0.95f;
                flashScaleMul = Mathf.Lerp(0.55f, 1.24f, EaseOutCubic(ft));
            }
            else if (_age >= holdEnd)
            {
                float ct = Mathf.Clamp01((_age - holdEnd) / Mathf.Min(0.42f, CloseSeconds));
                flashAlpha = Mathf.Sin(ct * Mathf.PI) * 0.62f;
                flashScaleMul = Mathf.Lerp(0.95f, 0.25f, ct);
            }

            bool visible = flashAlpha > 0.005f;
            if (_flashRenderer.enabled != visible)
                _flashRenderer.enabled = visible;

            if (visible)
            {
                float sz = FlashSize * flashScaleMul;
                _flashTransform.localScale = new Vector3(sz, sz, 1f);
                SetMatColor(_flashMat, WithAlpha(FlashGoldHdr, flashAlpha));
            }
        }

        private void StopSparksEmitting()
        {
            if (_sparksStopped) return;
            _sparksStopped = true;
            if (_sparks != null)
                _sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private Material CreateUrpQuadMaterial(string matName, Texture2D tex, Color color, bool additive, int renderQueue)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = TrackMaterial(new Material(sh) { name = matName });
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            SetMatColor(mat, color);
            ConfigureTransparentBlend(mat, additive, renderQueue);
            return mat;
        }

        private static void ConfigureTransparentBlend(Material mat, bool additive, int renderQueue)
        {
            if (mat == null) return;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_BlendOp")) mat.SetFloat("_BlendOp", (float)BlendOp.Add);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = renderQueue;
        }

        private static void SetMatColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        private static void ConfigureRendererNoShadows(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private Material TrackMaterial(Material mat)
        {
            if (mat != null)
                _runtimeMaterials.Add(mat);
            return mat;
        }

        private static Color WithAlpha(Color rgb, float alpha)
        {
            return new Color(rgb.r, rgb.g, rgb.b, alpha);
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private static Mesh GetOrCreateSubdividedQuad()
        {
            if (_cachedSubdividedQuad != null) return _cachedSubdividedQuad;
            _cachedSubdividedQuad = BuildGridQuad("PD_GoldenPortalSubdividedQuad", 12, 16);
            return _cachedSubdividedQuad;
        }

        private static Mesh GetOrCreateFlatQuad()
        {
            if (_cachedFlatQuad != null) return _cachedFlatQuad;
            _cachedFlatQuad = BuildGridQuad("PD_GoldenPortalFlatQuad", 1, 1);
            return _cachedFlatQuad;
        }

        private static Mesh BuildGridQuad(string meshName, int segX, int segY)
        {
            var verts = new Vector3[(segX + 1) * (segY + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segX * segY * 6];

            int vi = 0;
            for (int y = 0; y <= segY; y++)
            {
                float v = y / (float)segY;
                for (int x = 0; x <= segX; x++)
                {
                    float u = x / (float)segX;
                    verts[vi] = new Vector3(u - 0.5f, v - 0.5f, 0f);
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            for (int y = 0; y < segY; y++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int i0 = y * (segX + 1) + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + (segX + 1);
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Texture2D GetOrCreateFallbackStarTexture()
        {
            if (_fallbackStarTex != null) return _fallbackStarTex;
            const int sz = 128;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "PD_GoldenPortalFallbackStar128",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = (y + 0.5f) / sz * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x + 0.5f) / sz * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float edge = 1f - Mathf.InverseLerp(0.72f, 0.98f, r);
                    float ax = Mathf.Abs(nx);
                    float ay = Mathf.Abs(ny);
                    float spikeH = Mathf.Exp(-ay * ay * 95f) * Mathf.Exp(-ax * 3.4f);
                    float spikeV = Mathf.Exp(-ax * ax * 95f) * Mathf.Exp(-ay * 3.4f);
                    float core = Mathf.Exp(-r * r * 14f);
                    float a = Mathf.Clamp01((core + 0.85f * (spikeH + spikeV)) * edge);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            _fallbackStarTex = tex;
            return _fallbackStarTex;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                Material mat = _runtimeMaterials[i];
                if (mat == null) continue;
                if (Application.isPlaying) Destroy(mat);
                else DestroyImmediate(mat);
            }
            _runtimeMaterials.Clear();
        }
    }
}
