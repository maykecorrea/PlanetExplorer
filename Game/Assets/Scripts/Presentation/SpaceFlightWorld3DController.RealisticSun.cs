using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Sol Central Realista AAA (Sol Hélios-ANU) para o Espaço 3D:
    /// - Esfera procedural de alta resolução (64×48) — zero silhueta poligonal facetada!
    /// - Fotosfera viva triplanar (<c>PD_RealisticSunSurface.shader</c>) com granulação solar NASA SDO,
    ///   convecção dupla suave, manchas solares, escurecimento físico de limbo e cromosfera incandescente.
    /// - Coroa volumétrica dupla aditiva (<c>PD_RealisticSunCorona.shader</c>) — zero bolha branca dura!
    /// - Billboard radial de proeminências e raios solares (<c>vfx_solar_corona_flare.png</c>) perfeitamente
    ///   calibrado no limbo solar (profundidade ocluída pela esfera opaca do Sol).
    /// - 2 sistemas de partículas 3D vivos: erupções/proeminências solares na superfície + vento solar dourado.
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public const string SunSurfaceShaderResource = "Shaders/Environment/PD_RealisticSunSurface";
        public const string SunCoronaShaderResource = "Shaders/Environment/PD_RealisticSunCorona";
        public const string SunPhotosphereTexResource = "Textures/VFX/vfx_solar_photosphere_albedo";
        public const string SunTurbulenceTexResource = "Textures/VFX/vfx_solar_turbulence_flow";
        public const string SunCoronaFlareTexResource = "Textures/VFX/vfx_solar_corona_flare";
        public const string SolarCssUssResource = "UI/SpaceSolarAtmosphere";

        private const float SunInnerCoronaBaseAlpha = 0.24f;
        private const float SunOuterCoronaBaseAlpha = 0.10f;
        private const float SunFlareBillboardBaseScale = 1.40f;
        private const float SunFlareBillboardBaseAlpha = 0.18f;
        private const float SunPointLightBaseIntensity = 3.4f;
        private static readonly Color SunFlareBillboardBaseTint = new Color(0.95f, 0.72f, 0.42f, SunFlareBillboardBaseAlpha);

        private Transform _sunCoreTransform;
        private Transform _sunCoronaOuter;
        private Transform _sunFlareBillboard;
        private MeshRenderer _sunCoronaInnerRenderer;
        private MeshRenderer _sunCoronaOuterRenderer;
        private MeshRenderer _sunFlareRenderer;
        private Material _sunSurfaceMat;
        private Material _sunCoronaInnerMat;
        private Material _sunCoronaOuterMat;
        private Material _sunFlareMat;
        private ParticleSystem _sunProminenceParticles;
        private ParticleSystem _sunWindParticles;
        private Light _sunPointLight;
        private float _sunFlareRollDeg;

        public Vector3 CentralSunWorldPosition => _sunCoreTransform != null ? _sunCoreTransform.position : SpaceOriginOffset;
        public bool HasRealisticSunBuilt =>
            _sunCoreTransform != null &&
            _sunSurfaceMat != null &&
            _sunCoronaInnerMat != null &&
            _sunFlareBillboard != null &&
            _sunProminenceParticles != null &&
            _sunWindParticles != null;

        private void BuildRealisticCentralSun()
        {
            var sunBody = PhysicsWorld.Bodies.Count > 0 ? PhysicsWorld.Bodies[0] : null;
            float r = sunBody != null ? sunBody.SurfaceRadius : 18f;

            var photosphereTex = Resources.Load<Texture2D>(SunPhotosphereTexResource);
            var turbulenceTex = Resources.Load<Texture2D>(SunTurbulenceTexResource) ?? photosphereTex;
            var coronaFlareTex = Resources.Load<Texture2D>(SunCoronaFlareTexResource) ?? CreateSoftSpaceDustTexture();

            var surfaceShader = Resources.Load<Shader>(SunSurfaceShaderResource)
                             ?? Shader.Find("PlanetDiscover/Environment/RealisticSunSurface")
                             ?? Shader.Find("Universal Render Pipeline/Unlit");
            var coronaShader = Resources.Load<Shader>(SunCoronaShaderResource)
                            ?? Shader.Find("PlanetDiscover/Environment/RealisticSunCorona");

            Mesh smoothSunMesh = BuildSmoothStarSphereMesh("SmoothSolarSphereMesh", lonSegs: 56, latSegs: 40);

            // 1. Núcleo da Fotosfera Solar Viva (malha lisa de alta resolução + shader triplanar animado)
            var sunGo = new GameObject("CentralSolarStar");
            sunGo.transform.SetParent(_worldRoot, false);
            sunGo.transform.localPosition = Vector3.zero;
            sunGo.transform.localScale = Vector3.one * (r * 2f);
            sunGo.AddComponent<MeshFilter>().sharedMesh = smoothSunMesh;
            var sunMr = sunGo.AddComponent<MeshRenderer>();
            sunMr.shadowCastingMode = ShadowCastingMode.Off;
            sunMr.receiveShadows = false;

            _sunSurfaceMat = new Material(surfaceShader) { name = "Mat_CentralSolarStar_Photosphere" };
            if (photosphereTex != null)
            {
                if (_sunSurfaceMat.HasProperty("_PhotosphereMap")) _sunSurfaceMat.SetTexture("_PhotosphereMap", photosphereTex);
                if (_sunSurfaceMat.HasProperty("_BaseMap")) _sunSurfaceMat.SetTexture("_BaseMap", photosphereTex);
                if (_sunSurfaceMat.HasProperty("_MainTex")) _sunSurfaceMat.SetTexture("_MainTex", photosphereTex);
            }
            if (turbulenceTex != null && _sunSurfaceMat.HasProperty("_TurbulenceMap"))
                _sunSurfaceMat.SetTexture("_TurbulenceMap", turbulenceTex);
            if (_sunSurfaceMat.HasProperty("_SunspotColor")) _sunSurfaceMat.SetColor("_SunspotColor", new Color(0.28f, 0.035f, 0.008f, 1f));
            if (_sunSurfaceMat.HasProperty("_PlasmaMidColor")) _sunSurfaceMat.SetColor("_PlasmaMidColor", new Color(1.95f, 0.62f, 0.06f, 1f));
            if (_sunSurfaceMat.HasProperty("_FlareHotColor")) _sunSurfaceMat.SetColor("_FlareHotColor", new Color(3.15f, 2.30f, 0.92f, 1f));
            if (_sunSurfaceMat.HasProperty("_LimbRimColor")) _sunSurfaceMat.SetColor("_LimbRimColor", new Color(2.65f, 0.92f, 0.14f, 1f));
            if (_sunSurfaceMat.HasProperty("_FlowSpeed")) _sunSurfaceMat.SetFloat("_FlowSpeed", 0.036f);
            if (_sunSurfaceMat.HasProperty("_WarpStrength")) _sunSurfaceMat.SetFloat("_WarpStrength", 0.14f);
            if (_sunSurfaceMat.HasProperty("_LimbDarkening")) _sunSurfaceMat.SetFloat("_LimbDarkening", 0.56f);
            if (_sunSurfaceMat.HasProperty("_EmissionIntensity")) _sunSurfaceMat.SetFloat("_EmissionIntensity", 1.12f);
            if (_sunSurfaceMat.HasProperty("_GranulationScale")) _sunSurfaceMat.SetFloat("_GranulationScale", 18.0f);
            if (_sunSurfaceMat.HasProperty("_DifferentialSpin")) _sunSurfaceMat.SetFloat("_DifferentialSpin", 0.55f);
            if (_sunSurfaceMat.HasProperty("_SunspotCoverage")) _sunSurfaceMat.SetFloat("_SunspotCoverage", 0.46f);
            if (_sunSurfaceMat.HasProperty("_ProminenceGlow")) _sunSurfaceMat.SetFloat("_ProminenceGlow", 1.18f);
            sunMr.sharedMaterial = _sunSurfaceMat;
            _sunCoreTransform = sunGo.transform;

            // 2. Cromosfera Interna Volumétrica (Cull Front back-face ray-shell — ZERO borda dura de bolha!)
            const float innerCoronaScale = 1.14f;
            var innerCoronaGo = new GameObject("SunPlasmaCorona");
            innerCoronaGo.transform.SetParent(sunGo.transform, false);
            innerCoronaGo.transform.localPosition = Vector3.zero;
            innerCoronaGo.transform.localScale = Vector3.one * innerCoronaScale;
            innerCoronaGo.AddComponent<MeshFilter>().sharedMesh = smoothSunMesh;
            var innerMr = innerCoronaGo.AddComponent<MeshRenderer>();
            innerMr.shadowCastingMode = ShadowCastingMode.Off;
            innerMr.receiveShadows = false;
            _sunCoronaInnerRenderer = innerMr;
            _sunCoronaInnerMat = CreateSolarCoronaMaterial(coronaShader, turbulenceTex,
                "Mat_SunChromosphereInner",
                innerHdr: new Color(1.12f, 0.59f, 0.10f, 1f),
                outerHdr: new Color(0.95f, 0.22f, 0.03f, 1f),
                tiling: 2.35f, flowSpeed: 0.085f, edgeFalloff: 3.4f, rimPeak: 1.55f, intensity: 0.85f, alpha: SunInnerCoronaBaseAlpha,
                innerRadiusRatio: 1f / innerCoronaScale, streamerStrength: 0.95f, prominenceStrength: 1.25f);
            innerMr.sharedMaterial = _sunCoronaInnerMat;
            _sunCorona = innerCoronaGo.transform;

            // 3. Coroa Solar Externa Fluida (helmet streamers radiais + contra-rotacao suave)
            const float outerCoronaScale = 1.44f;
            var outerCoronaGo = new GameObject("SunPlasmaCoronaOuter");
            outerCoronaGo.transform.SetParent(sunGo.transform, false);
            outerCoronaGo.transform.localPosition = Vector3.zero;
            outerCoronaGo.transform.localScale = Vector3.one * outerCoronaScale;
            outerCoronaGo.AddComponent<MeshFilter>().sharedMesh = smoothSunMesh;
            var outerMr = outerCoronaGo.AddComponent<MeshRenderer>();
            outerMr.shadowCastingMode = ShadowCastingMode.Off;
            outerMr.receiveShadows = false;
            _sunCoronaOuterRenderer = outerMr;
            _sunCoronaOuterMat = CreateSolarCoronaMaterial(coronaShader, turbulenceTex,
                "Mat_SunCoronaOuter",
                innerHdr: new Color(0.96f, 0.42f, 0.07f, 1f),
                outerHdr: new Color(0.72f, 0.14f, 0.02f, 1f),
                tiling: 1.75f, flowSpeed: -0.055f, edgeFalloff: 4.2f, rimPeak: 1.85f, intensity: 0.65f, alpha: SunOuterCoronaBaseAlpha,
                innerRadiusRatio: 1f / outerCoronaScale, streamerStrength: 1.45f, prominenceStrength: 0.72f);
            outerMr.sharedMaterial = _sunCoronaOuterMat;
            _sunCoronaOuter = outerCoronaGo.transform;

            // 4. Billboard Radial de Proeminencias & Raios da Coroa (compacto e sutil para nao ofuscar a tela)
            _sunFlareMat = CreateAdditiveSolarBillboardMaterial(coronaFlareTex);
            var flareGo = CreateMeshVisualObject("SunRadialCoronaBillboard", sunGo.transform, GetOrCreateUnitQuadMesh(), _sunFlareMat);
            flareGo.transform.localPosition = Vector3.zero;
            flareGo.transform.localScale = Vector3.one * SunFlareBillboardBaseScale;
            _sunFlareBillboard = flareGo.transform;
            _sunFlareRenderer = flareGo.GetComponent<MeshRenderer>();

            // 5. Particulas 3D de Erupcoes & Proeminencias na Superficie do Sol
            _sunProminenceParticles = CreateSolarProminenceParticles(sunGo.transform);

            // 6. Particulas 3D de Vento Solar & Faiscas da Coroa
            _sunWindParticles = CreateSolarWindParticles(sunGo.transform);

            // 7. Luz Principal Estelar do Sistema (intensidade contida para evitar estourar a tela)
            var lightGo = new GameObject("SolarPointLight");
            lightGo.transform.SetParent(sunGo.transform, false);
            _sunPointLight = lightGo.AddComponent<Light>();
            _sunPointLight.type = LightType.Point;
            _sunPointLight.color = new Color(1.00f, 0.91f, 0.74f);
            _sunPointLight.intensity = SunPointLightBaseIntensity;
            _sunPointLight.range = 160000f;
            _sunPointLight.shadows = LightShadows.None;
        }

        private Material CreateSolarCoronaMaterial(
            Shader coronaShader, Texture2D noiseTex, string matName,
            Color innerHdr, Color outerHdr,
            float tiling, float flowSpeed, float edgeFalloff, float rimPeak, float intensity, float alpha,
            float innerRadiusRatio, float streamerStrength, float prominenceStrength)
        {
            if (coronaShader != null)
            {
                var mat = new Material(coronaShader) { name = matName };
                if (noiseTex != null && mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noiseTex);
                if (mat.HasProperty("_InnerColor")) mat.SetColor("_InnerColor", innerHdr);
                if (mat.HasProperty("_OuterColor")) mat.SetColor("_OuterColor", outerHdr);
                if (mat.HasProperty("_Tiling")) mat.SetFloat("_Tiling", tiling);
                if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", flowSpeed);
                if (mat.HasProperty("_EdgeFalloff")) mat.SetFloat("_EdgeFalloff", edgeFalloff);
                if (mat.HasProperty("_RimPeak")) mat.SetFloat("_RimPeak", rimPeak);
                if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
                if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
                if (mat.HasProperty("_InnerRadiusRatio")) mat.SetFloat("_InnerRadiusRatio", Mathf.Clamp(innerRadiusRatio, 0.35f, 0.98f));
                if (mat.HasProperty("_StreamerStrength")) mat.SetFloat("_StreamerStrength", streamerStrength);
                if (mat.HasProperty("_ProminenceStrength")) mat.SetFloat("_ProminenceStrength", prominenceStrength);
                return mat;
            }

            var fallback = CreateAdditiveSolarBillboardMaterial(CreateSoftSpaceDustTexture());
            fallback.name = matName;
            if (fallback.HasProperty("_BaseColor")) fallback.SetColor("_BaseColor", new Color(0.95f, 0.56f, 0.16f, alpha));
            return fallback;
        }

        private Material CreateAdditiveSolarBillboardMaterial(Texture2D tex)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                  ?? Shader.Find("Particles/Standard Unlit")
                  ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = "Mat_SunRadialCoronaBillboard" };
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            Color hdrTint = SunFlareBillboardBaseTint;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrTint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdrTint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)RenderQueue.Transparent + 18;
            return mat;
        }

        private ParticleSystem CreateSolarProminenceParticles(Transform sunParent)
        {
            var go = new GameObject("SolarProminenceArcs");
            go.transform.SetParent(sunParent, false);
            go.transform.localPosition = Vector3.zero;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.035f, 0.105f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.145f);
            main.maxParticles = 320;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.92f, 0.56f, 0.92f),
                new Color(1.00f, 0.46f, 0.08f, 0.88f));

            var em = ps.emission;
            em.rateOverTime = 78f;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.502f;
            sh.radiusThickness = 0.05f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.048f;
            noise.frequency = 1.65f;
            noise.scrollSpeed = 0.52f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.25f),
                new Keyframe(0.28f, 1.05f),
                new Keyframe(1f, 0.0f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.72f), 0.0f),
                    new GradientColorKey(new Color(1.00f, 0.54f, 0.08f), 0.42f),
                    new GradientColorKey(new Color(0.86f, 0.14f, 0.02f), 0.85f),
                    new GradientColorKey(new Color(0.45f, 0.04f, 0.01f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.92f, 0.18f),
                    new GradientAlphaKey(0.68f, 0.62f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            col.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.sharedMaterial = SkillWorldVfx.MaterialFor(CreateSoftSpaceDustTexture(), additive: true);
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
            return ps;
        }

        private ParticleSystem CreateSolarWindParticles(Transform sunParent)
        {
            var go = new GameObject("SolarWindCoronaSparks");
            go.transform.SetParent(sunParent, false);
            go.transform.localPosition = Vector3.zero;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 4.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.11f, 0.26f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.038f);
            main.maxParticles = 280;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.94f, 0.70f, 0.85f),
                new Color(1.00f, 0.66f, 0.18f, 0.78f));

            var em = ps.emission;
            em.rateOverTime = 62f;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.56f;
            sh.radiusThickness = 0.16f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.80f), 0.0f),
                    new GradientColorKey(new Color(1.00f, 0.70f, 0.20f), 0.55f),
                    new GradientColorKey(new Color(0.95f, 0.34f, 0.06f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.85f, 0.20f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            col.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.sharedMaterial = SkillWorldVfx.MaterialFor(CreateSoftSpaceDustTexture(), additive: true);
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.25f;
                pr.lengthScale = 2.4f;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
            return ps;
        }

        private void SyncRealisticCentralSunVisuals(float dt)
        {
            if (_sunCoreTransform == null) return;

            // Rotação axial física da fotosfera (catálogo solar ~609.12 h -> 0.354°/s) + contra-rotação suave das 2 coroas
            float sunSpin = 0.354f;
            var sunBody = PhysicsWorld?.GetBody(PlanetDiscover.Core.Cosmos.SpaceFlightPhysicsWorld.CentralSunId);
            if (sunBody != null && Mathf.Abs(sunBody.SpinDegPerSec) > 0.001f)
                sunSpin = sunBody.SpinDegPerSec;
            _sunCoreTransform.Rotate(Vector3.up, sunSpin * dt, Space.Self);
            if (_sunCorona != null)
                _sunCorona.Rotate(new Vector3(0.18f, 1f, 0.08f).normalized, 4.5f * dt, Space.Self);
            if (_sunCoronaOuter != null)
                _sunCoronaOuter.Rotate(new Vector3(-0.14f, -1f, 0.12f).normalized, 3.1f * dt, Space.Self);

            // Suprime coroas e billboard suavemente quando a camera chega perto do Sol (< 2.2x raio)
            Camera cam = FlightCamera;
            float coronaNearFade = 1f;
            if (cam != null)
            {
                float sunRadius = Mathf.Max(1f, _sunCoreTransform.lossyScale.x * 0.5f);
                float camDist = Vector3.Distance(cam.transform.position, _sunCoreTransform.position);
                float t = Mathf.InverseLerp(sunRadius * 1.25f, sunRadius * 2.2f, camDist);
                coronaNearFade = t * t * (3f - 2f * t);
            }
            ApplyCoronaMaterialFade(_sunCoronaInnerMat, _sunCoronaInnerRenderer, SunInnerCoronaBaseAlpha * coronaNearFade);
            ApplyCoronaMaterialFade(_sunCoronaOuterMat, _sunCoronaOuterRenderer, SunOuterCoronaBaseAlpha * coronaNearFade);
            ApplyBillboardMaterialFade(_sunFlareMat, _sunFlareRenderer, SunFlareBillboardBaseAlpha * coronaNearFade);

            // Orienta suavemente o billboard radial da coroa solar para a camera com giro organico dos raios
            if (_sunFlareBillboard != null)
            {
                _sunFlareRollDeg = (_sunFlareRollDeg + 3.2f * dt) % 360f;
                if (cam != null)
                {
                    Vector3 toCam = (cam.transform.position - _sunFlareBillboard.position);
                    if (toCam.sqrMagnitude > 0.01f)
                    {
                        Quaternion lookCam = Quaternion.LookRotation(-toCam.normalized, cam.transform.up);
                        _sunFlareBillboard.rotation = lookCam * Quaternion.Euler(0f, 0f, _sunFlareRollDeg);
                    }
                }
                float breathe = 1.0f + Mathf.Sin(Time.time * 1.45f) * 0.035f;
                _sunFlareBillboard.localScale = Vector3.one * (SunFlareBillboardBaseScale * breathe);
            }

            // Respiracao sutil da luminosidade solar (teto estrito em 3.4)
            if (_sunPointLight != null)
            {
                _sunPointLight.intensity = (SunPointLightBaseIntensity - 0.12f) + Mathf.Sin(Time.time * 1.9f) * 0.12f;
            }
        }

        private static void ApplyCoronaMaterialFade(Material mat, MeshRenderer renderer, float alpha)
        {
            if (renderer != null)
                renderer.enabled = alpha > 0.001f;
            if (mat == null) return;
            if (mat.HasProperty("_Alpha"))
            {
                mat.SetFloat("_Alpha", alpha);
            }
            else
            {
                Color tint = new Color(0.95f, 0.56f, 0.16f, alpha);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            }
        }

        private static void ApplyBillboardMaterialFade(Material mat, MeshRenderer renderer, float alpha)
        {
            if (renderer != null)
                renderer.enabled = alpha > 0.001f;
            if (mat == null) return;
            Color tint = new Color(SunFlareBillboardBaseTint.r, SunFlareBillboardBaseTint.g, SunFlareBillboardBaseTint.b, alpha);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
        }

        /// <summary>
        /// Constrói uma esfera UV lisa de alta resolução (raio 0.5m, diâmetro 1.0m) para substituir a esfera
        /// primitiva facetada do Unity no Sol Central.
        /// </summary>
        internal static Mesh BuildSmoothStarSphereMesh(string meshName, int lonSegs, int latSegs)
        {
            int vertCols = lonSegs + 1;
            int vertRows = latSegs + 1;
            var verts = new Vector3[vertCols * vertRows];
            var normals = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var colors = new Color[verts.Length];
            var tris = new int[lonSegs * latSegs * 6];

            const float radius = 0.5f;
            for (int y = 0; y <= latSegs; y++)
            {
                float v = y / (float)latSegs;
                float phi = v * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int x = 0; x <= lonSegs; x++)
                {
                    float u = x / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    float sinTheta = Mathf.Sin(theta);
                    float cosTheta = Mathf.Cos(theta);

                    Vector3 n = new Vector3(sinPhi * cosTheta, cosPhi, sinPhi * sinTheta);
                    int idx = y * vertCols + x;
                    verts[idx] = n * radius;
                    normals[idx] = n;
                    uvs[idx] = new Vector2(u, v);
                    colors[idx] = Color.white;
                }
            }

            int ti = 0;
            for (int y = 0; y < latSegs; y++)
            {
                for (int x = 0; x < lonSegs; x++)
                {
                    int a = y * vertCols + x;
                    int b = a + 1;
                    int c = (y + 1) * vertCols + x;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
