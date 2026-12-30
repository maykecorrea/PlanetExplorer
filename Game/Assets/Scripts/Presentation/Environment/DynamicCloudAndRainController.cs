using System;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.Environment
{
    /// <summary>
    /// Controlador unificado de Nuvens Volumétricas 3D Estilizadas, Bloqueio Dinâmico de Luz Solar
    /// (sombras móveis de nuvens no chão em 100% de sincronia com as nuvens no céu via URP Directional Light Cookie)
    /// e Sistema de Chuva Sutil Aleatória com memória de umidade para combate elemental.
    ///
    /// Funciona em todos os cenários externos (Khar-Dûn Cenário A, Vael-Mora Superfície, Mundo dos Sonhos
    /// e Planetas/Arena 360°), suprimindo céu/chuva automaticamente dentro de cavernas, abismo, nave ou espaço
    /// enquanto mantém a detecção de água local ativa para bônus/penalidades elementais.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DynamicCloudAndRainController : MonoBehaviour
    {
        private const int CloudClusterCount = 14;
        private const int CookieResolution = 256;
        private const float TileSizeMeters = CloudShadowProjectionRules.DefaultTileSizeMeters;

        private sealed class CloudInstance
        {
            public Transform T;
            public CloudClusterLayout Layout;
            public Vector3 BaseScale;
        }

        private ScenarioWeatherPreset _preset = ScenarioWeatherPreset.VaelMoraSurface;
        private DynamicRainWeatherState _weatherState;
        private CloudClusterLayout[] _clusters;
        private CloudInstance[] _cloudInstances;

        private Transform _cloudDeckRoot;
        private Material _cloudMaterial;
        private Mesh[] _cloudArchetypeMeshes;

        // Bloqueio de luz solar (URP Directional Light Cookie sincronizado ao vento e ângulo do sol)
        private Light _boundSunLight;
        private UniversalAdditionalLightData _boundSunUrpData;
        private Texture2D _cloudCookieTex;
        private Color32[] _cookiePixels;
        private float _lastBakedCoverage = -1f;
        private float _lastBakedRain = -1f;
        private float _cookieRebakeCooldown;
        private float _cookieSizeX = TileSizeMeters;
        private float _cookieSizeY = TileSizeMeters;
        private Vector3 _groundBasisU = Vector3.right;
        private Vector3 _groundBasisV = Vector3.forward;
        private float _cloudAltitudeAboveGround = 42f;
        private bool _cookieCurrentlyApplied;

        // Sistema de Chuva Sutil Aleatória (3 camadas GPU leves + áudio suave procedural)
        private Transform _rainRigRoot;
        private ParticleSystem _rainStreaksPs;
        private ParticleSystem _rainSplashesPs;
        private ParticleSystem _rainMistPs;
        private Material _rainStreakMat;
        private Material _rainSplashMat;
        private Texture2D _rainStreakTex;
        private Texture2D _rainRingTex;
        private AudioSource _rainAudioSource;
        private AudioClip _rainAmbientClip;

        // Referências de rastreamento da cena
        private Func<Vector3> _anchorGetter;
        private Func<Light> _sunLightGetter;
        private Func<bool> _outdoorSkyActiveGetter;
        private Func<bool> _standingInWaterGetter;
        private Light _cachedFallbackSun;
        private float _nextSunSearchTime;
        private const float SunSearchRetrySeconds = 1.0f;
        private bool _initialized;

        public ScenarioWeatherPreset Preset => _preset;
        public DynamicRainWeatherState WeatherState => _weatherState;
        public bool IsOutdoorSkyActive { get; private set; }
        public float RainIntensity01 => _weatherState != null ? _weatherState.RainIntensity01 : 0f;
        public float CloudCoverage01 => _weatherState != null ? _weatherState.CloudCoverage01 : 0f;
        public float EffectiveWetness01 => _weatherState != null ? _weatherState.EffectiveWetness01 : 0f;
        public float CloudShadowAtAnchor01 { get; private set; }
        public int ActiveCloudCount => _cloudInstances != null ? _cloudInstances.Length : 0;
        public Texture2D CloudShadowCookieTexture => _cloudCookieTex;

        /// <summary>Anexa ou reutiliza o controlador de nuvens/sombras/chuva na cena ativa.</summary>
        public static DynamicCloudAndRainController EnsureFor(
            Component host,
            ScenarioWeatherPreset preset,
            Func<Vector3> anchorGetter,
            Func<Light> sunLightGetter,
            Func<bool> outdoorSkyActiveGetter = null,
            Func<bool> standingInWaterGetter = null,
            float cloudAltitudeAboveGround = 42f,
            int seed = 0)
        {
            if (host == null) return null;
            var ctrl = host.GetComponent<DynamicCloudAndRainController>();
            if (ctrl == null) ctrl = host.gameObject.AddComponent<DynamicCloudAndRainController>();
            ctrl.Configure(preset, anchorGetter, sunLightGetter, outdoorSkyActiveGetter, standingInWaterGetter, cloudAltitudeAboveGround, seed);
            return ctrl;
        }

        public void Configure(
            ScenarioWeatherPreset preset,
            Func<Vector3> anchorGetter,
            Func<Light> sunLightGetter,
            Func<bool> outdoorSkyActiveGetter = null,
            Func<bool> standingInWaterGetter = null,
            float cloudAltitudeAboveGround = 42f,
            int seed = 0)
        {
            bool presetChanged = !_initialized || _preset != preset;
            _preset = preset;
            _anchorGetter = anchorGetter;
            _sunLightGetter = sunLightGetter;
            _outdoorSkyActiveGetter = outdoorSkyActiveGetter;
            _standingInWaterGetter = standingInWaterGetter;
            _cloudAltitudeAboveGround = Mathf.Clamp(cloudAltitudeAboveGround, 22f, 88f);

            int resolvedSeed = seed != 0 ? seed : ((int)preset * 1301 + 4207);
            if (_weatherState == null || presetChanged)
                _weatherState = new DynamicRainWeatherState(preset, resolvedSeed);
            if (_clusters == null || presetChanged)
                _clusters = CloudShadowProjectionRules.BuildTileableCloudClusters(CloudClusterCount, resolvedSeed);

            EnsureCloudDeck();
            ApplyBiomeCloudPalette(preset);
            EnsureCloudShadowCookie();
            EnsureSubtleRainRig();

            _initialized = true;
            Step(0.016f);
        }

        public void SetPreset(ScenarioWeatherPreset preset)
        {
            if (_preset == preset && _initialized) return;
            _preset = preset;
            if (_weatherState != null) _weatherState.ConfigurePreset(preset);
            ApplyBiomeCloudPalette(preset);
            _lastBakedCoverage = -1f;
        }

        // Modulação climática temporária acionada pelos estágios das Skills (clima + tempo + gravidade!)
        private float _skillWeatherWeight;
        private float _skillRainDelta;
        private float _skillCloudDarkness;
        private float _skillWeatherTimeScale = 1f;
        private Color _skillCloudTint = Color.white;
        private bool _skillReverseRainUpward;
        private static DynamicCloudAndRainController _activeInstance;
        public static DynamicCloudAndRainController ActiveInstance => _activeInstance;

        public void ApplySkillWeatherModulation(
            float weight01,
            float rainDelta,
            float cloudDarkness01,
            float weatherTimeScale,
            Color tint,
            bool reverseRainUpward)
        {
            _skillWeatherWeight = Mathf.Clamp01(weight01);
            _skillRainDelta = Mathf.Clamp(rainDelta, -0.55f, 0.90f);
            _skillCloudDarkness = Mathf.Clamp01(cloudDarkness01);
            _skillWeatherTimeScale = Mathf.Clamp(weatherTimeScale, -1.5f, 2.5f);
            _skillCloudTint = tint;
            _skillReverseRainUpward = reverseRainUpward;
        }

        public void ClearSkillWeatherModulation()
        {
            _skillWeatherWeight = 0f;
            _skillRainDelta = 0f;
            _skillCloudDarkness = 0f;
            _skillWeatherTimeScale = 1f;
            _skillCloudTint = Color.white;
            _skillReverseRainUpward = false;
        }

        /// <summary>Avança nuvens, sombra de bloqueio solar e chuva sutil. Público para testes EditMode determinísticos.</summary>
        public void Step(float dt)
        {
            _activeInstance = this;
            if (!_initialized || _weatherState == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.25f);

            bool outdoorAllowed = _preset != ScenarioWeatherPreset.IndoorOrSpace
                                  && _preset != ScenarioWeatherPreset.KharDunCavern
                                  && (_outdoorSkyActiveGetter == null || _outdoorSkyActiveGetter());
            bool inWater = _standingInWaterGetter != null && _standingInWaterGetter();
            IsOutdoorSkyActive = outdoorAllowed;

            float effTimeScale = _skillWeatherWeight > 0.01f
                ? Mathf.Lerp(1f, Mathf.Abs(_skillWeatherTimeScale), _skillWeatherWeight)
                : 1f;
            _weatherState.Tick(dt * Mathf.Clamp(effTimeScale, 0.02f, 2.2f), outdoorAllowed, inWater);

            Vector3 anchor = ResolveAnchorWorldPos();
            Light sun = ResolveSunLight();

            if (!outdoorAllowed)
            {
                SetOutdoorVisualsVisible(false);
                ReleaseSunCookieIfApplied();
                CloudShadowAtAnchor01 = 0f;
            }
            else
            {
                SetOutdoorVisualsVisible(true);
                UpdateSunLightAndCloudShadowCookie(sun, anchor, dt);
                UpdateCloudDeckPositions(sun, anchor);
                UpdateSubtleRainEffects(anchor, dt);
                ApplySkillCloudTintAndDarkness();
            }

            WorldWeatherCombatContext.Update(
                _preset,
                _weatherState.Phase,
                Mathf.Clamp01(_weatherState.RainIntensity01 + _skillRainDelta * _skillWeatherWeight),
                _weatherState.CloudCoverage01,
                CloudShadowAtAnchor01,
                _weatherState.RainWetness01,
                _weatherState.LocalWaterWetness01);
        }

        private void ApplySkillCloudTintAndDarkness()
        {
            if (!PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.EnvironmentColorTintEnabled)
                return;
            if (_cloudMaterial == null) return;
            if (_skillWeatherWeight <= 0.005f) return;
            float w = _skillWeatherWeight;
            if (_cloudMaterial.HasProperty("_ShadowColor"))
            {
                Color darkTarget = Color.Lerp(_skillCloudTint * 0.42f, new Color(0.05f, 0.06f, 0.14f, 1f), _skillCloudDarkness);
                darkTarget.a = 1f;
                _cloudMaterial.SetColor("_ShadowColor", Color.Lerp(_cloudMaterial.GetColor("_ShadowColor"), darkTarget, w * 0.35f));
            }
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            Step(Time.deltaTime);
        }

        private void OnDisable()
        {
            ReleaseSunCookieIfApplied();
        }

        private void OnDestroy()
        {
            ReleaseSunCookieIfApplied();
            if (_cloudDeckRoot != null) SafeDestroy(_cloudDeckRoot.gameObject);
            if (_rainRigRoot != null) SafeDestroy(_rainRigRoot.gameObject);
            if (_cloudMaterial != null) SafeDestroy(_cloudMaterial);
            if (_cloudCookieTex != null) SafeDestroy(_cloudCookieTex);
            if (_rainStreakMat != null) SafeDestroy(_rainStreakMat);
            if (_rainSplashMat != null) SafeDestroy(_rainSplashMat);
            if (_rainStreakTex != null) SafeDestroy(_rainStreakTex);
            if (_rainRingTex != null) SafeDestroy(_rainRingTex);
            if (_rainAmbientClip != null) SafeDestroy(_rainAmbientClip);
            if (_cloudArchetypeMeshes != null)
            {
                for (int i = 0; i < _cloudArchetypeMeshes.Length; i++)
                    if (_cloudArchetypeMeshes[i] != null) SafeDestroy(_cloudArchetypeMeshes[i]);
            }
        }

        // =====================================================================
        // 1. NUVENS 3D VOLUMÉTRICAS ESTILIZADAS (CUMULUS MULTI-LÓBULOS)
        // =====================================================================

        private void EnsureCloudDeck()
        {
            if (_cloudMaterial == null)
            {
                Shader sh = Shader.Find("PlanetDiscover/Environment/StylizedVolumetricCloud")
                            ?? Resources.Load<Shader>("Shaders/Environment/PD_StylizedVolumetricCloud")
                            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                            ?? Shader.Find("Universal Render Pipeline/Lit");
                _cloudMaterial = new Material(sh) { name = "MAT_StylizedVolumetricCloud_Runtime" };
            }

            if (_cloudArchetypeMeshes == null || _cloudArchetypeMeshes.Length == 0)
            {
                _cloudArchetypeMeshes = new[]
                {
                    BuildStylizedCumulusMesh(0),
                    BuildStylizedCumulusMesh(1),
                    BuildStylizedCumulusMesh(2)
                };
            }

            if (_cloudDeckRoot == null)
            {
                var rootGo = new GameObject("PD_VolumetricCloudDeck");
                rootGo.transform.SetParent(transform, false);
                _cloudDeckRoot = rootGo.transform;
            }

            if (_cloudInstances == null || _cloudInstances.Length != _clusters.Length)
            {
                if (_cloudInstances != null)
                {
                    for (int i = 0; i < _cloudInstances.Length; i++)
                        if (_cloudInstances[i]?.T != null) SafeDestroy(_cloudInstances[i].T.gameObject);
                }

                _cloudInstances = new CloudInstance[_clusters.Length];
                for (int i = 0; i < _clusters.Length; i++)
                {
                    var layout = _clusters[i];
                    var go = new GameObject($"StylizedCloud_{i:00}");
                    go.transform.SetParent(_cloudDeckRoot, false);
                    go.layer = 0;

                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = _cloudArchetypeMeshes[Mathf.Abs(layout.ArchetypeIndex) % _cloudArchetypeMeshes.Length];

                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = _cloudMaterial;
                    // A sombra nítida e sem serrilhado no chão vem do URP Light Cookie sincronizado em 100% com o raio do sol!
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.lightProbeUsage = LightProbeUsage.Off;
                    mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

                    Vector3 baseScale = new Vector3(layout.ScaleX, layout.ScaleY, layout.ScaleZ);
                    go.transform.localScale = baseScale;
                    go.transform.rotation = Quaternion.Euler(0f, layout.YawDeg, 0f);

                    _cloudInstances[i] = new CloudInstance
                    {
                        T = go.transform,
                        Layout = layout,
                        BaseScale = baseScale
                    };
                }
            }
        }

        private void ApplyBiomeCloudPalette(ScenarioWeatherPreset preset)
        {
            if (_cloudMaterial == null) return;

            Color lit = new Color(1.00f, 0.99f, 0.96f, 1f);
            Color mid = new Color(0.87f, 0.92f, 0.98f, 1f);
            Color shd = new Color(0.56f, 0.68f, 0.84f, 1f);
            Color rim = new Color(1.00f, 0.96f, 0.88f, 1f);
            Color rainTint = new Color(0.58f, 0.66f, 0.77f, 1f);

            switch (preset)
            {
                case ScenarioWeatherPreset.KharDunSurface:
                case ScenarioWeatherPreset.PlanetSurfaceArid:
                    lit = new Color(1.00f, 0.96f, 0.89f, 1f);
                    mid = new Color(0.90f, 0.86f, 0.80f, 1f);
                    shd = new Color(0.62f, 0.59f, 0.66f, 1f);
                    rim = new Color(1.00f, 0.90f, 0.74f, 1f);
                    rainTint = new Color(0.56f, 0.58f, 0.65f, 1f);
                    break;

                case ScenarioWeatherPreset.VaelMoraSurface:
                case ScenarioWeatherPreset.PlanetSurfaceLush:
                    lit = new Color(1.00f, 0.99f, 0.96f, 1f);
                    mid = new Color(0.85f, 0.93f, 0.96f, 1f);
                    shd = new Color(0.52f, 0.68f, 0.80f, 1f);
                    rim = new Color(0.98f, 1.00f, 0.90f, 1f);
                    rainTint = new Color(0.54f, 0.65f, 0.74f, 1f);
                    break;

                case ScenarioWeatherPreset.DreamWorld:
                    lit = new Color(0.96f, 0.93f, 1.00f, 1f);
                    mid = new Color(0.76f, 0.78f, 0.95f, 1f);
                    shd = new Color(0.42f, 0.45f, 0.72f, 1f);
                    rim = new Color(0.92f, 0.88f, 1.00f, 1f);
                    rainTint = new Color(0.52f, 0.54f, 0.76f, 1f);
                    break;

                case ScenarioWeatherPreset.PlanetSurfaceVolcanic:
                    lit = new Color(0.94f, 0.84f, 0.76f, 1f);
                    mid = new Color(0.72f, 0.64f, 0.62f, 1f);
                    shd = new Color(0.42f, 0.36f, 0.40f, 1f);
                    rim = new Color(1.00f, 0.72f, 0.45f, 1f);
                    rainTint = new Color(0.46f, 0.44f, 0.48f, 1f);
                    break;

                case ScenarioWeatherPreset.PlanetSurfaceFrozen:
                    lit = new Color(0.96f, 0.99f, 1.00f, 1f);
                    mid = new Color(0.82f, 0.91f, 0.99f, 1f);
                    shd = new Color(0.52f, 0.66f, 0.86f, 1f);
                    rim = new Color(0.90f, 0.98f, 1.00f, 1f);
                    rainTint = new Color(0.58f, 0.69f, 0.82f, 1f);
                    break;
            }

            if (_cloudMaterial.HasProperty("_LitColor")) _cloudMaterial.SetColor("_LitColor", lit);
            if (_cloudMaterial.HasProperty("_MidColor")) _cloudMaterial.SetColor("_MidColor", mid);
            if (_cloudMaterial.HasProperty("_ShadowColor")) _cloudMaterial.SetColor("_ShadowColor", shd);
            if (_cloudMaterial.HasProperty("_RimColor")) _cloudMaterial.SetColor("_RimColor", rim);
            if (_cloudMaterial.HasProperty("_RainTint")) _cloudMaterial.SetColor("_RainTint", rainTint);
            if (_cloudMaterial.HasProperty("_BaseColor")) _cloudMaterial.SetColor("_BaseColor", lit);
        }

        private void UpdateCloudDeckPositions(Light sun, Vector3 anchor)
        {
            if (_cloudInstances == null || _cloudMaterial == null) return;

            // Escurece gradualmente as nuvens quando nuvens de chuva se formam
            float rainDarken = Mathf.Clamp01((_weatherState.CloudCoverage01 - _weatherState.BaseCloudCoverage01) * 1.9f + _weatherState.RainIntensity01 * 0.48f);
            if (_cloudMaterial.HasProperty("_RainDarken"))
                _cloudMaterial.SetFloat("_RainDarken", rainDarken);

            float groundY = anchor.y;
            float cloudBaseY = groundY + _cloudAltitudeAboveGround;
            Vector3 sunForward = sun != null ? sun.transform.forward : new Vector3(0.42f, -0.76f, 0.49f).normalized;
            if (sunForward.y > -0.18f) sunForward = new Vector3(sunForward.x, -0.55f, sunForward.z).normalized;

            // Deslocamento do raio solar do chão para a altitude da nuvem (a nuvem paira exatamente onde bloqueia o sol!)
            float rayToCloud = (cloudBaseY - groundY) / Mathf.Max(0.18f, -sunForward.y);
            Vector3 sunRayBackToCloud = -sunForward * rayToCloud;
            sunRayBackToCloud.y = 0f;

            Vector3 windWorld = new Vector3(_weatherState.WindOffsetX, 0f, _weatherState.WindOffsetZ);
            float scaleBoost = 0.86f + _weatherState.CloudCoverage01 * 0.44f;
            Camera mainCam = Camera.main;
            Vector3 camPos = mainCam != null ? mainCam.transform.position : anchor + new Vector3(0f, 22f, -22f);

            // Posiciona cada nuvem no tile exato da base (U_ground, V_ground) do Light Cookie ao redor do âncora
            Vector3 sunR = sun != null ? sun.transform.right : Vector3.right;
            Vector3 sunU = sun != null ? sun.transform.up : Vector3.forward;
            Vector3 anchorXZ = new Vector3(anchor.x, 0f, anchor.z);
            float anchorCoordU = Vector3.Dot(anchorXZ - windWorld, sunR) / Mathf.Max(1f, _cookieSizeX);
            float anchorCoordV = Vector3.Dot(anchorXZ - windWorld, sunU) / Mathf.Max(1f, _cookieSizeY);

            float halfExtent = TileSizeMeters * 0.52f;
            float fadeStart = halfExtent * 0.76f;

            for (int i = 0; i < _cloudInstances.Length; i++)
            {
                var inst = _cloudInstances[i];
                if (inst == null || inst.T == null) continue;

                // Envolve o índice da nuvem na célula mais próxima do herói/câmera sem costura
                float du = Mathf.Repeat(inst.Layout.U - anchorCoordU + 0.5f, 1f) - 0.5f;
                float dv = Mathf.Repeat(inst.Layout.V - anchorCoordV + 0.5f, 1f) - 0.5f;
                float uWorld = (anchorCoordU + du) * _cookieSizeX;
                float vWorld = (anchorCoordV + dv) * _cookieSizeY;

                // Ponto exato da sombra no chão -> soma raio inverso do sol para posicionar a nuvem no céu!
                Vector3 groundShadowPos = _groundBasisU * uWorld + _groundBasisV * vWorld + windWorld;
                Vector3 cloudPos = new Vector3(
                    groundShadowPos.x + sunRayBackToCloud.x,
                    cloudBaseY + inst.Layout.AltitudeOffset,
                    groundShadowPos.z + sunRayBackToCloud.z);

                inst.T.position = cloudPos;

                // Fade suave de escala nas bordas do horizonte (nuvens surgem e desaparecem sem popping)
                float flatDist = Vector2.Distance(new Vector2(cloudPos.x, cloudPos.z), new Vector2(anchor.x, anchor.z));
                float horizonScale = 1f - SmoothStep01(fadeStart, halfExtent * 1.15f, flatDist);

                // Proteção anti-clipping se a câmera estiver muito próxima da altitude da nuvem
                float camDist = Vector3.Distance(cloudPos, camPos);
                float camSafeScale = SmoothStep01(8f, 20f, camDist);

                float finalScale = Mathf.Max(0.001f, scaleBoost * horizonScale * camSafeScale);
                inst.T.localScale = inst.BaseScale * finalScale;
            }
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float denom = edge1 - edge0;
            if (Mathf.Abs(denom) <= 1e-6f)
                return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / denom);
            return t * t * (3f - 2f * t);
        }

        // =====================================================================
        // 2. BLOQUEIO DE LUZ SOLAR (SOMBRAS DE NUVENS NO CHÃO VIA URP COOKIE)
        // =====================================================================

        private void EnsureCloudShadowCookie()
        {
            if (_cloudCookieTex != null) return;
            _cloudCookieTex = new Texture2D(CookieResolution, CookieResolution, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "PD_CloudShadow_LightCookie",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            _cookiePixels = new Color32[CookieResolution * CookieResolution];
            BakeCloudShadowCookieTexture(_weatherState.CloudCoverage01, _weatherState.RainIntensity01);
        }

        private void BakeCloudShadowCookieTexture(float coverage01, float rain01)
        {
            if (_cloudCookieTex == null || _cookiePixels == null || _clusters == null) return;

            // Sol aberto = branco limpo (levemente atenuado na chuva para efeito nublado natural sem brigar com ZoneAtmosphere!)
            float sunlitLevel = Mathf.Lerp(1.00f, 0.78f, rain01);
            // Interior da sombra da nuvem = ~48% no sol aberto (contraste rico e macio igual à referência) → ~38% na chuva
            float shadowFloor = Mathf.Lerp(0.46f, 0.36f, Mathf.Clamp01(rain01 * 0.7f + (coverage01 - 0.4f) * 0.4f));

            float invRes = 1f / CookieResolution;
            for (int y = 0; y < CookieResolution; y++)
            {
                float v = (y + 0.5f) * invRes;
                int row = y * CookieResolution;
                for (int x = 0; x < CookieResolution; x++)
                {
                    float u = (x + 0.5f) * invRes;
                    float mask = CloudShadowProjectionRules.EvaluateTileShadowMask01(u, v, _clusters, coverage01);
                    float lightTransmit = Mathf.Lerp(sunlitLevel, shadowFloor, mask);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(lightTransmit * 255f), 0, 255);
                    _cookiePixels[row + x] = new Color32(b, b, b, 255);
                }
            }

            _cloudCookieTex.SetPixels32(_cookiePixels);
            _cloudCookieTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            _lastBakedCoverage = coverage01;
            _lastBakedRain = rain01;
        }

        private void UpdateSunLightAndCloudShadowCookie(Light sun, Vector3 anchor, float dt)
        {
            if (sun == null)
            {
                CloudShadowAtAnchor01 = 0f;
                return;
            }

            if (_boundSunLight != sun)
            {
                ReleaseSunCookieIfApplied();
                _boundSunLight = sun;
                _boundSunUrpData = sun.GetComponent<UniversalAdditionalLightData>() ?? sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            }

            // Re-assa a textura do cookie somente quando cobertura ou chuva variam de forma perceptível (throttle 0.35s)
            _cookieRebakeCooldown -= dt;
            if (_cookieRebakeCooldown <= 0f
                && (Mathf.Abs(_weatherState.CloudCoverage01 - _lastBakedCoverage) > 0.035f
                    || Mathf.Abs(_weatherState.RainIntensity01 - _lastBakedRain) > 0.045f))
            {
                BakeCloudShadowCookieTexture(_weatherState.CloudCoverage01, _weatherState.RainIntensity01);
                _cookieRebakeCooldown = 0.35f;
            }

            // Calcula a base dual exata no plano horizontal do chão para projeção 1:1 sem distorção nem costura
            Vector3 sunR = sun.transform.right;
            Vector3 sunU = sun.transform.up;
            Vector3 sunF = sun.transform.forward;
            float safeFy = sunF.y < -0.18f ? sunF.y : -0.18f;

            _groundBasisU = new Vector3(sunR.x - (sunR.y / safeFy) * sunF.x, 0f, sunR.z - (sunR.y / safeFy) * sunF.z);
            _groundBasisV = new Vector3(sunU.x - (sunU.y / safeFy) * sunF.x, 0f, sunU.z - (sunU.y / safeFy) * sunF.z);

            float lenU = Mathf.Max(0.25f, _groundBasisU.magnitude);
            float lenV = Mathf.Max(0.25f, _groundBasisV.magnitude);
            _cookieSizeX = TileSizeMeters / lenU;
            _cookieSizeY = TileSizeMeters / lenV;

            if (_boundSunLight.cookie != _cloudCookieTex)
                _boundSunLight.cookie = _cloudCookieTex;
            _cookieCurrentlyApplied = true;

            // Deslocamento exato do cookie no espaço local da luz para deslizar na velocidade e direção do vento!
            Vector3 windWorld = new Vector3(_weatherState.WindOffsetX, 0f, _weatherState.WindOffsetZ);
            // Compensa elevação do terreno (anchor.y != 0) projetando o deslocamento pela mesma base dual -(sunR.y/safeFy)*sunF
            Vector3 elevShiftXZ = new Vector3(-(anchor.y / safeFy) * sunF.x, 0f, -(anchor.y / safeFy) * sunF.z);
            float groundCompX = Vector3.Dot(elevShiftXZ, sunR);
            float groundCompY = Vector3.Dot(elevShiftXZ, sunU);
            float offX = -((Vector3.Dot(windWorld, sunR) + groundCompX) / Mathf.Max(1f, _cookieSizeX));
            float offY = -((Vector3.Dot(windWorld, sunU) + groundCompY) / Mathf.Max(1f, _cookieSizeY));

            if (_boundSunUrpData != null)
            {
                _boundSunUrpData.lightCookieSize = new Vector2(_cookieSizeX, _cookieSizeY);
                _boundSunUrpData.lightCookieOffset = new Vector2(offX, offY);
            }

            // Avalia o bloqueio exato de sombra sobre a posição do herói (para feedback, HUD e testes!)
            float heroU = CloudShadowProjectionRules.Wrap01((Vector3.Dot(anchor - windWorld, sunR) - groundCompX) / Mathf.Max(1f, _cookieSizeX));
            float heroV = CloudShadowProjectionRules.Wrap01((Vector3.Dot(anchor - windWorld, sunU) - groundCompY) / Mathf.Max(1f, _cookieSizeY));
            CloudShadowAtAnchor01 = CloudShadowProjectionRules.EvaluateTileShadowMask01(heroU, heroV, _clusters, _weatherState.CloudCoverage01);
        }

        private void ReleaseSunCookieIfApplied()
        {
            if (_cookieCurrentlyApplied && _boundSunLight != null && _boundSunLight.cookie == _cloudCookieTex)
                _boundSunLight.cookie = null;
            _cookieCurrentlyApplied = false;
        }

        // =====================================================================
        // 3. SISTEMA DE CHUVA SUTIL ALEATÓRIA (3 CAMADAS GPU + ÁUDIO SUAVE)
        // =====================================================================

        private void EnsureSubtleRainRig()
        {
            if (_rainRigRoot != null) return;

            _rainStreakTex = CreateRainStreakTexture();
            _rainRingTex = CreateSoftRingTexture();
            _rainStreakMat = CreateTransparentParticleMaterial("MAT_SubtleRainStreaks", _rainStreakTex, new Color(0.82f, 0.92f, 1.0f, 0.34f));
            _rainSplashMat = CreateTransparentParticleMaterial("MAT_SubtleRainSplashes", _rainRingTex, new Color(0.84f, 0.94f, 1.0f, 0.24f));

            var rigGo = new GameObject("PD_SubtleRainRig");
            rigGo.transform.SetParent(transform, false);
            _rainRigRoot = rigGo.transform;

            // Camada 1: Fios delicados de chuva inclinados pelo vento (sutis, sem poluir a visão do combate!)
            var streaksGo = new GameObject("SubtleRain_Streaks");
            streaksGo.transform.SetParent(_rainRigRoot, false);
            streaksGo.transform.localPosition = new Vector3(0f, 19f, 0f);
            _rainStreaksPs = streaksGo.AddComponent<ParticleSystem>();
            _rainStreaksPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            {
                var main = _rainStreaksPs.main;
                main.loop = true;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.05f, 1.45f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(17f, 22f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.075f);
                main.startColor = new Color(0.84f, 0.94f, 1.0f, 0.32f);
                main.maxParticles = 340;

                var em = _rainStreaksPs.emission;
                em.rateOverTime = 0f;

                var sh = _rainStreaksPs.shape;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = new Vector3(36f, 1.2f, 36f);
                streaksGo.transform.localRotation = Quaternion.Euler(96f, 25f, 0f);

                var col = _rainStreaksPs.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(0.85f, 0.95f, 1f), 0f), new GradientColorKey(new Color(0.75f, 0.88f, 0.98f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.14f), new GradientAlphaKey(0.85f, 0.82f), new GradientAlphaKey(0f, 1f) });
                col.color = grad;

                var r = _rainStreaksPs.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 5.4f;
                r.velocityScale = 0.045f;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.sharedMaterial = _rainStreakMat;
            }

            // Camada 2: Micro respingos/ondas sutis no chão molhado
            var splashGo = new GameObject("SubtleRain_GroundSplashes");
            splashGo.transform.SetParent(_rainRigRoot, false);
            splashGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            _rainSplashesPs = splashGo.AddComponent<ParticleSystem>();
            _rainSplashesPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            {
                var main = _rainSplashesPs.main;
                main.loop = true;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.45f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
                main.startColor = new Color(0.86f, 0.95f, 1.0f, 0.24f);
                main.maxParticles = 110;

                var em = _rainSplashesPs.emission;
                em.rateOverTime = 0f;

                var sh = _rainSplashesPs.shape;
                sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = 15f;
                splashGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                var sol = _rainSplashesPs.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(1f, 1.35f)));

                var col = _rainSplashesPs.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.90f, 1f), 1f) },
                    new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
                col.color = grad;

                var r = _rainSplashesPs.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.sharedMaterial = _rainSplashMat;
            }

            // Camada 3: Névoa úmida ultra-leve suspensa no ar durante a chuva
            var mistGo = new GameObject("SubtleRain_AirMist");
            mistGo.transform.SetParent(_rainRigRoot, false);
            mistGo.transform.localPosition = new Vector3(0f, 3.5f, 0f);
            _rainMistPs = mistGo.AddComponent<ParticleSystem>();
            _rainMistPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            {
                var main = _rainMistPs.main;
                main.loop = true;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(2.4f, 4.5f);
                main.startColor = new Color(0.80f, 0.90f, 0.98f, 0.065f);
                main.maxParticles = 32;

                var em = _rainMistPs.emission;
                em.rateOverTime = 0f;

                var sh = _rainMistPs.shape;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = new Vector3(28f, 3.5f, 28f);

                var col = _rainMistPs.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
                col.color = grad;

                var r = _rainMistPs.GetComponent<ParticleSystemRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.sharedMaterial = _rainSplashMat;
            }

            // Áudio procedural super sutil de chuva leve (volume máximo ~0.055)
            if (Application.isPlaying)
            {
                _rainAmbientClip = CreateSubtleRainAudioClip();
                _rainAudioSource = rigGo.AddComponent<AudioSource>();
                _rainAudioSource.clip = _rainAmbientClip;
                _rainAudioSource.loop = true;
                _rainAudioSource.playOnAwake = false;
                _rainAudioSource.spatialBlend = 0f;
                _rainAudioSource.volume = 0f;
                GameSettingsManager.RegisterAmbientSource(_rainAudioSource);
            }
        }

        private void UpdateSubtleRainEffects(Vector3 anchor, float dt)
        {
            if (_rainRigRoot == null) return;
            _rainRigRoot.position = anchor;

            float rain = Mathf.Clamp01(_weatherState.RainIntensity01 + _skillRainDelta * _skillWeatherWeight);
            bool activeRain = rain > 0.02f;
            float simSpeed = _skillWeatherWeight > 0.01f
                ? Mathf.Lerp(1f, Mathf.Clamp(Mathf.Abs(_skillWeatherTimeScale), 0.02f, 2.2f), _skillWeatherWeight)
                : 1f;
            bool reverseUp = _skillWeatherWeight > 0.25f && _skillReverseRainUpward;

            if (_rainStreaksPs != null)
            {
                var main = _rainStreaksPs.main;
                main.simulationSpeed = simSpeed;
                var vel = _rainStreaksPs.velocityOverLifetime;
                vel.enabled = reverseUp;
                if (reverseUp)
                {
                    vel.space = ParticleSystemSimulationSpace.World;
                    vel.y = new ParticleSystem.MinMaxCurve(18f * _skillWeatherWeight);
                }
                var em = _rainStreaksPs.emission;
                em.rateOverTime = activeRain ? Mathf.Lerp(28f, 240f, rain) : 0f;
                if (activeRain && !_rainStreaksPs.isPlaying) _rainStreaksPs.Play();
                else if (!activeRain && _rainStreaksPs.isPlaying) _rainStreaksPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (_rainSplashesPs != null)
            {
                var main = _rainSplashesPs.main;
                main.simulationSpeed = simSpeed;
                var em = _rainSplashesPs.emission;
                em.rateOverTime = activeRain && !reverseUp ? Mathf.Lerp(10f, 58f, rain) : 0f;
                if (activeRain && !reverseUp && !_rainSplashesPs.isPlaying) _rainSplashesPs.Play();
                else if ((!activeRain || reverseUp) && _rainSplashesPs.isPlaying) _rainSplashesPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (_rainMistPs != null)
            {
                var main = _rainMistPs.main;
                main.simulationSpeed = simSpeed;
                var em = _rainMistPs.emission;
                em.rateOverTime = activeRain ? Mathf.Lerp(2f, 14f, rain) : 0f;
                if (activeRain && !_rainMistPs.isPlaying) _rainMistPs.Play();
                else if (!activeRain && _rainMistPs.isPlaying) _rainMistPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (_rainAudioSource != null)
            {
                float targetVol = activeRain ? rain * 0.055f * GameSettingsManager.AmbientVolume : 0f;
                _rainAudioSource.pitch = Mathf.Lerp(1f, reverseUp ? 0.65f : Mathf.Clamp(simSpeed, 0.55f, 1.35f), _skillWeatherWeight);
                _rainAudioSource.volume = Mathf.MoveTowards(_rainAudioSource.volume, targetVol, 0.04f * dt);
                if (targetVol > 0.002f && !_rainAudioSource.isPlaying) _rainAudioSource.Play();
                else if (_rainAudioSource.volume <= 0.001f && _rainAudioSource.isPlaying) _rainAudioSource.Stop();
            }
        }

        private void SetOutdoorVisualsVisible(bool visible)
        {
            if (_cloudDeckRoot != null && _cloudDeckRoot.gameObject.activeSelf != visible)
                _cloudDeckRoot.gameObject.SetActive(visible);

            if (!visible)
            {
                if (_rainStreaksPs != null && _rainStreaksPs.isPlaying) _rainStreaksPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (_rainSplashesPs != null && _rainSplashesPs.isPlaying) _rainSplashesPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (_rainMistPs != null && _rainMistPs.isPlaying) _rainMistPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (_rainAudioSource != null && _rainAudioSource.isPlaying) { _rainAudioSource.volume = 0f; _rainAudioSource.Stop(); }
            }
        }

        private Vector3 ResolveAnchorWorldPos()
        {
            if (_anchorGetter != null) return _anchorGetter();
            var cam = Camera.main;
            return cam != null ? cam.transform.position : transform.position;
        }

        private Light ResolveSunLight()
        {
            Light l = _sunLightGetter != null ? _sunLightGetter() : null;
            if (l != null && l.type == LightType.Directional && l.isActiveAndEnabled) return l;
            if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional && RenderSettings.sun.isActiveAndEnabled)
            {
                _cachedFallbackSun = RenderSettings.sun;
                return _cachedFallbackSun;
            }
            if (_cachedFallbackSun != null && _cachedFallbackSun.type == LightType.Directional && _cachedFallbackSun.isActiveAndEnabled)
                return _cachedFallbackSun;

            if (Application.isPlaying && Time.unscaledTime < _nextSunSearchTime)
                return null;
            _nextSunSearchTime = Application.isPlaying ? Time.unscaledTime + SunSearchRetrySeconds : 0f;

            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional && lights[i].isActiveAndEnabled)
                {
                    _cachedFallbackSun = lights[i];
                    return _cachedFallbackSun;
                }
            }
            return null;
        }

        // =====================================================================
        // GERADOR DE MALHAS 3D DE NUVENS CÚMULOS ESTILIZADAS (NORMAIS SUAVES)
        // =====================================================================

        private struct PuffDef
        {
            public Vector3 Center;
            public Vector3 Radius;
            public PuffDef(float x, float y, float z, float rx, float ry, float rz)
            {
                Center = new Vector3(x, y, z);
                Radius = new Vector3(rx, ry, rz);
            }
        }

        private static Mesh BuildStylizedCumulusMesh(int archetype)
        {
            PuffDef[] puffs;
            switch (archetype % 3)
            {
                case 0: // Grande cúmulo clássico largo com coroa central fofa (estilo referência)
                    puffs = new[]
                    {
                        new PuffDef( 0.00f,  0.22f,  0.00f, 0.44f, 0.36f, 0.40f),
                        new PuffDef(-0.36f,  0.10f,  0.08f, 0.34f, 0.27f, 0.32f),
                        new PuffDef( 0.38f,  0.12f, -0.06f, 0.35f, 0.28f, 0.31f),
                        new PuffDef(-0.62f, -0.02f, -0.04f, 0.26f, 0.20f, 0.25f),
                        new PuffDef( 0.65f, -0.01f,  0.05f, 0.25f, 0.19f, 0.24f),
                        new PuffDef(-0.15f,  0.04f,  0.34f, 0.30f, 0.23f, 0.28f),
                        new PuffDef( 0.20f,  0.05f, -0.32f, 0.30f, 0.24f, 0.28f),
                        new PuffDef( 0.14f,  0.34f,  0.12f, 0.28f, 0.25f, 0.26f),
                        new PuffDef(-0.20f,  0.28f, -0.14f, 0.26f, 0.23f, 0.25f),
                        new PuffDef( 0.00f, -0.06f,  0.00f, 0.56f, 0.16f, 0.46f)
                    };
                    break;

                case 1: // Banco de nuvens alongado em diagonal com 2 cumes
                    puffs = new[]
                    {
                        new PuffDef(-0.22f,  0.24f,  0.05f, 0.38f, 0.33f, 0.35f),
                        new PuffDef( 0.28f,  0.20f, -0.10f, 0.36f, 0.30f, 0.33f),
                        new PuffDef(-0.56f,  0.06f,  0.16f, 0.29f, 0.22f, 0.27f),
                        new PuffDef( 0.62f,  0.04f, -0.16f, 0.28f, 0.21f, 0.26f),
                        new PuffDef( 0.02f,  0.12f,  0.28f, 0.30f, 0.23f, 0.28f),
                        new PuffDef(-0.04f,  0.08f, -0.28f, 0.29f, 0.22f, 0.26f),
                        new PuffDef(-0.34f,  0.34f, -0.04f, 0.23f, 0.22f, 0.22f),
                        new PuffDef( 0.42f,  0.28f,  0.08f, 0.24f, 0.21f, 0.22f),
                        new PuffDef( 0.04f, -0.05f,  0.00f, 0.62f, 0.15f, 0.40f)
                    };
                    break;

                default: // Nuvem fofa arredondada (cúmulo de céu aberto)
                    puffs = new[]
                    {
                        new PuffDef( 0.00f,  0.25f,  0.00f, 0.42f, 0.36f, 0.42f),
                        new PuffDef( 0.32f,  0.10f,  0.18f, 0.31f, 0.24f, 0.30f),
                        new PuffDef(-0.32f,  0.12f,  0.14f, 0.30f, 0.25f, 0.29f),
                        new PuffDef( 0.26f,  0.10f, -0.24f, 0.30f, 0.24f, 0.29f),
                        new PuffDef(-0.28f,  0.08f, -0.22f, 0.29f, 0.23f, 0.28f),
                        new PuffDef( 0.04f,  0.38f, -0.06f, 0.25f, 0.24f, 0.25f),
                        new PuffDef( 0.00f, -0.04f,  0.00f, 0.50f, 0.16f, 0.48f)
                    };
                    break;
            }

            const int segLon = 12;
            const int segLat = 8;
            int vertsPerPuff = (segLon + 1) * (segLat + 1);
            int trisPerPuff = segLon * segLat * 6;

            var verts = new Vector3[puffs.Length * vertsPerPuff];
            var norms = new Vector3[verts.Length];
            var colors = new Color[verts.Length];
            var tris = new int[puffs.Length * trisPerPuff];

            float minY = float.MaxValue;
            float maxY = float.MinValue;

            int vCursor = 0;
            int tCursor = 0;

            for (int p = 0; p < puffs.Length; p++)
            {
                var pf = puffs[p];
                int baseV = vCursor;

                for (int lat = 0; lat <= segLat; lat++)
                {
                    float v = lat / (float)segLat;
                    float theta = v * Mathf.PI;
                    float sinT = Mathf.Sin(theta);
                    float cosT = Mathf.Cos(theta);

                    for (int lon = 0; lon <= segLon; lon++)
                    {
                        float u = lon / (float)segLon;
                        float phi = u * Mathf.PI * 2f;
                        Vector3 unit = new Vector3(sinT * Mathf.Cos(phi), cosT, sinT * Mathf.Sin(phi));

                        // Achata suavemente a barriga inferior de cada lóbulo (base de nuvem realista)
                        float ry = unit.y < 0f ? pf.Radius.y * 0.62f : pf.Radius.y;
                        Vector3 pos = pf.Center + new Vector3(unit.x * pf.Radius.x, unit.y * ry, unit.z * pf.Radius.z);

                        // Normal unificada estilo AAA (mistura normal local + direção global do centro da nuvem)
                        Vector3 macroOut = (pos - new Vector3(0f, -0.18f, 0f)).normalized;
                        Vector3 blendedNormal = Vector3.Slerp(unit, macroOut, 0.48f).normalized;

                        verts[vCursor] = pos;
                        norms[vCursor] = blendedNormal;
                        if (pos.y < minY) minY = pos.y;
                        if (pos.y > maxY) maxY = pos.y;
                        vCursor++;
                    }
                }

                int stride = segLon + 1;
                for (int lat = 0; lat < segLat; lat++)
                {
                    for (int lon = 0; lon < segLon; lon++)
                    {
                        int a = baseV + lat * stride + lon;
                        int b = a + stride;
                        int c = b + 1;
                        int d = a + 1;
                        tris[tCursor++] = a; tris[tCursor++] = d; tris[tCursor++] = b;
                        tris[tCursor++] = d; tris[tCursor++] = c; tris[tCursor++] = b;
                    }
                }
            }

            float spanY = Mathf.Max(0.01f, maxY - minY);
            for (int i = 0; i < verts.Length; i++)
            {
                float h01 = Mathf.Clamp01((verts[i].y - minY) / spanY);
                colors[i] = new Color(h01, h01, h01, 1f);
            }

            var mesh = new Mesh { name = $"PD_StylizedCumulus_{archetype}" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        // =====================================================================
        // TEXTURAS & ÁUDIO PROCEDURAIS LEVES PARA CHUVA SUTIL
        // =====================================================================

        private static Texture2D CreateRainStreakTexture()
        {
            const int w = 16, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                float vy = Mathf.Sin(v * Mathf.PI);
                vy = Mathf.Pow(vy, 0.8f);
                for (int x = 0; x < w; x++)
                {
                    float u = (x / (float)(w - 1) - 0.5f) * 2f;
                    float vx = Mathf.Clamp01(1f - Mathf.Abs(u));
                    float a = vx * vx * vy;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateSoftRingTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x / (float)(size - 1) - 0.5f) * 2f;
                    float dy = (y / (float)(size - 1) - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.68f) / 0.16f, 2f));
                    float softCore = Mathf.Clamp01(1f - r) * 0.22f;
                    float a = Mathf.Clamp01(ring * 0.85f + softCore) * Mathf.Clamp01((1f - r) * 4f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Material CreateTransparentParticleMaterial(string name, Texture2D tex, Color tint)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Particles/Standard Unlit")
                        ?? Shader.Find("Sprites/Default");
            var m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseMap") && tex != null) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex") && tex != null) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f); // Alpha blend sutil
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetInt("_Cull", (int)CullMode.Off);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_BLENDMODE_ADD");
            m.DisableKeyword("_BLENDMODE_ADDITIVE");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        private static AudioClip CreateSubtleRainAudioClip()
        {
            const int sampleRate = 22050;
            const int seconds = 3;
            int total = sampleRate * seconds;
            var data = new float[total];
            var rng = new System.Random(9091);
            float lp = 0f;
            float lp2 = 0f;
            for (int i = 0; i < total; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Filtro passa-baixa duplo para som macio de chuva sutil (sem chiado agudo estridente)
                lp = lp * 0.84f + white * 0.16f;
                lp2 = lp2 * 0.90f + lp * 0.10f;
                // Crossfade nas pontas para loop 100% sem clique
                float edge = 1f;
                if (i < 600) edge = i / 600f;
                else if (i > total - 600) edge = (total - i) / 600f;
                data[i] = lp2 * 0.45f * edge;
            }
            var clip = AudioClip.Create("PD_SubtleRainAmbience", total, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
