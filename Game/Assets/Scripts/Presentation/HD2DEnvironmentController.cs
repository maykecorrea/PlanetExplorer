using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controla iluminação solar/lunar 24h conectada ao tempo do mundo real e pós-processamento URP:
    /// - Ciclo de 24h contínuo com Alvorada, Dia Planetário, Crepúsculo e Noite Planetária
    /// - Bloom para realçar os cristais ciano/magenta e detalhes neon das construções durante a noite
    /// - Tonemapping ACES, Depth of Field tipo diorama/maquete e cores dinâmicas por bioma.
    /// </summary>
    public class HD2DEnvironmentController : MonoBehaviour
    {
        public Light SunLight;
        public Volume GlobalVolume;
        public ReflectionProbe GlobalReflectionProbe;

        private DepthOfField _dof;
        private Bloom _bloom;
        private ColorAdjustments _colorAdj;
        private Vignette _vignette;
        private ScreenSpaceLensFlare _lensFlare;
        private Material _skyboxMat;
        private Texture2D _daySkyTex;
        private Texture2D _nightSkyTex;
        private int _lastProbeHash = -1;

        // Energia Escura (Dark Abyss Atmosphere — Cavernas & Planetas da Escuridão Eterna)
        private Light _heroDarknessLantern;
        private Light _heroWarmEmberLight;
        private ParticleSystem _darkAbyssMistParticles;
        private ParticleSystem _darkAbyssEmberMotes;
        private Texture2D _radialSoftMistTex;
        private bool _darkAtmosphereActive;

        public bool IsDarkAtmosphereActive => _darkAtmosphereActive;
        public bool HasDarkAbyssRig => _heroDarknessLantern != null && _heroWarmEmberLight != null &&
                                       _darkAbyssMistParticles != null && _darkAbyssEmberMotes != null;

        /// <summary>
        /// Planetas oficialmente classificados como "Escuridão Eterna" (clima dark opressivo estilo PoE2/Diablo IV):
        /// Santuário do Eclipse Perpétuo, Fenda dos Destroços, Mar de Névoa Ômega e Coração Estilhaçado de ANU.
        /// </summary>
        public static bool IsEternalDarknessPlanet(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string low = planetId.Trim().ToLowerInvariant();
            return low == "planet_eclipse"
                || low == "planet_fenda"
                || low == "planet_anu_core"
                || low == "planet_mar_nevoa_omega";
        }

        /// <summary>
        /// Gera uma textura radial suave (RGBA32) para partículas de névoa/cinzas sombrias sem bordas quadradas.
        /// </summary>
        public static Texture2D CreateSoftRadialMistTexture(int size = 64)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "Procedural_DarkAbyss_SoftRadialMist";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float half = (size - 1) * 0.5f;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float falloff = Mathf.Clamp01(1f - r);
                    // Curva suave cúbica: núcleo macio + bordas 100% transparentes
                    float a = falloff * falloff * (3f - 2f * falloff);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>
        /// Cria um material URP transparente macio (alpha blend ou aditivo) para névoa/cinzas da Energia Escura.
        /// </summary>
        public static Material CreateDarkAbyssParticleMaterial(string matName, Texture2D radialTex, Color tint, bool additive)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                  ?? Shader.Find("Particles/Standard Unlit")
                  ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;

            var mat = new Material(sh) { name = matName };
            if (mat.HasProperty("_BaseMap") && radialTex != null) mat.SetTexture("_BaseMap", radialTex);
            if (mat.HasProperty("_MainTex") && radialTex != null) mat.SetTexture("_MainTex", radialTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f); // 0=Alpha, 2=Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            return mat;
        }

        public void EnsureSetup()
        {
            if (SunLight == null)
            {
                SunLight = FindFirstObjectByType<Light>();
                if (SunLight == null)
                {
                    var lightGo = new GameObject("Directional Sun");
                    SunLight = lightGo.AddComponent<Light>();
                    SunLight.type = LightType.Directional;
                }
            }

            SunLight.shadows = LightShadows.Soft;
            SunLight.shadowStrength = EnchantedLookRules.OpenShadowStrength;
            SunLight.shadowBias = 0.04f;
            SunLight.shadowNormalBias = 0.35f;

            if (GlobalVolume == null)
            {
                GlobalVolume = FindFirstObjectByType<Volume>();
                if (GlobalVolume == null)
                {
                    var volGo = new GameObject("HD2D_PostProcessVolume");
                    GlobalVolume = volGo.AddComponent<Volume>();
                    GlobalVolume.isGlobal = true;
                }
            }

            if (GlobalVolume.profile == null)
                GlobalVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var profile = GlobalVolume.profile;
            if (!profile.TryGet(out Tonemapping tm)) tm = profile.Add<Tonemapping>(true);
            tm.active = true;
            tm.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out _bloom)) _bloom = profile.Add<Bloom>(true);
            _bloom.active = true;
            // Calibração HDR Harmonizada AAA (threshold alto = ZERO chão/armadura estourada de brilho; só VFX/cristais reais brilham!)
            float bloomScale = GameSettingsManager.BloomIntensityScale;
            _bloom.threshold.Override(EnchantedLookRules.OpenBloomThreshold);
            _bloom.intensity.Override(EnchantedLookRules.OpenBloomIntensity * bloomScale);
            _bloom.scatter.Override(EnchantedLookRules.OpenBloomScatter);
            _bloom.highQualityFiltering.Override(true);

            // Desativa o Gaussian DoF que desfocava as construções e árvores ao fundo (visual AAA ultra-nítido!)
            if (!profile.TryGet(out _dof)) _dof = profile.Add<DepthOfField>(true);
            _dof.active = false;

            if (!profile.TryGet(out _colorAdj)) _colorAdj = profile.Add<ColorAdjustments>(true);
            _colorAdj.active = true;
            _colorAdj.postExposure.Override(EnchantedLookRules.OpenPostExposure);
            _colorAdj.saturation.Override(EnchantedLookRules.OpenSaturation);
            _colorAdj.contrast.Override(EnchantedLookRules.OpenContrast);

            if (!profile.TryGet(out _vignette)) _vignette = profile.Add<Vignette>(true);
            _vignette.active = true;
            _vignette.intensity.Override(EnchantedLookRules.OpenVignette);
            _vignette.smoothness.Override(0.48f);
            _vignette.color.Override(new Color(0.02f, 0.04f, 0.09f));

            // Desativa ScreenSpaceLensFlare invasivo (criava riscos claros artificiais estourando o cenário!)
            if (!profile.TryGet(out _lensFlare)) _lensFlare = profile.Add<ScreenSpaceLensFlare>(true);
            _lensFlare.active = false;

            EnsureDesktopSkyboxAndReflections();
            EnsureDarkAbyssAtmosphereRig();

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.72f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.009f;
        }

        /// <summary>
        /// Harmoniza em runtime TODOS os Global Volumes da cena ativa (Khar-Dûn A/B/C, Arenas Paralelas,
        /// Nave-Mãe ou Planeta Principal), garantindo ACES Tonemapping, Bloom contido e respeito imediato
        /// ao controle de Brilho/Bloom HDR em Configurações — elimina 100% do brilho estourado herdado de cenas salvas.
        /// </summary>
        public static void HarmonizeActiveSceneVolumes(bool? forceDarkCavern = null)
        {
            // DS-228: preenchimento global do chao da caverna B; qualquer outra cena o zera (cenario B religa depois).
            PlanetDiscover.Presentation.Environment.BiomeVisualPolishUtility.SetKharDunCavernBFloorFill(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.Contains("CenarioB"));
            var env = FindFirstObjectByType<HD2DEnvironmentController>();
            bool isDark = forceDarkCavern ?? (env != null && env.IsDarkAtmosphereActive);
            float bloomScale = GameSettingsManager.BloomIntensityScale;

            var volumes = FindObjectsByType<Volume>(FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                var vol = volumes[i];
                if (vol == null) continue;
                var profile = vol.profile != null ? vol.profile : vol.sharedProfile;
                if (profile == null) continue;

                if (!profile.TryGet(out Tonemapping tm)) tm = profile.Add<Tonemapping>(true);
                tm.active = true;
                tm.mode.Override(TonemappingMode.ACES);

                if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
                bloom.active = bloomScale > 0.01f;
                bloom.threshold.Override(isDark ? EnchantedLookRules.CaveBloomThreshold : EnchantedLookRules.OpenBloomThreshold);
                bloom.intensity.Override((isDark ? EnchantedLookRules.CaveBloomIntensity : EnchantedLookRules.OpenBloomIntensity) * bloomScale);
                bloom.scatter.Override(isDark ? EnchantedLookRules.CaveBloomScatter : EnchantedLookRules.OpenBloomScatter);
                bloom.highQualityFiltering.Override(true);

                if (profile.TryGet(out ScreenSpaceLensFlare flare))
                    flare.active = false;

                if (profile.TryGet(out DepthOfField dof))
                    dof.active = false;

                // Perfil ENCANTADO: nada de aberração cromática, grão, distorção de lente ou vinheta pesada herdados de cenas salvas.
                if (profile.TryGet(out ChromaticAberration chroma)) chroma.active = false;
                if (profile.TryGet(out FilmGrain grain)) grain.active = false;
                if (profile.TryGet(out LensDistortion lens)) lens.active = false;
                if (profile.TryGet(out PaniniProjection panini)) panini.active = false;
                if (profile.TryGet(out Vignette vig) && vig.intensity.overrideState)
                    vig.intensity.Override(isDark ? EnchantedLookRules.CaveVignette : EnchantedLookRules.Vignette(vig.intensity.value));

                if (!profile.TryGet(out ColorAdjustments adj)) adj = profile.Add<ColorAdjustments>(true);
                adj.active = true;
                if (isDark)
                {
                    adj.postExposure.Override(EnchantedLookRules.CavePostExposure);
                    adj.saturation.Override(EnchantedLookRules.CaveSaturation);
                    adj.contrast.Override(EnchantedLookRules.CaveContrast);
                    adj.colorFilter.Override(EnchantedLookRules.CaveColorFilter);
                }
                else
                {
                    adj.postExposure.Override(EnchantedLookRules.OpenPostExposure);
                    adj.saturation.Override(EnchantedLookRules.OpenSaturation);
                    adj.contrast.Override(EnchantedLookRules.OpenContrast);
                    adj.colorFilter.Override(Color.white);
                }
            }
        }

        private void EnsureDesktopSkyboxAndReflections()
        {
            if (_daySkyTex == null)
                _daySkyTex = Resources.Load<Texture2D>("Textures/PBR/sky_alien_day");
            if (_nightSkyTex == null)
                _nightSkyTex = Resources.Load<Texture2D>("Textures/PBR/sky_cosmic_night");

            if (_skyboxMat == null)
            {
                var skyShader = Shader.Find("Skybox/Panoramic") ?? Shader.Find("Skybox/Procedural");
                if (skyShader != null)
                {
                    _skyboxMat = new Material(skyShader);
                    _skyboxMat.name = "PlanetDiscover_Desktop_Skybox360";
                    if (_daySkyTex != null && _skyboxMat.HasProperty("_MainTex"))
                        _skyboxMat.SetTexture("_MainTex", _daySkyTex);
                    if (_skyboxMat.HasProperty("_Exposure"))
                        _skyboxMat.SetFloat("_Exposure", 1.12f);
                }
            }

            if (GlobalReflectionProbe == null)
            {
                GlobalReflectionProbe = FindFirstObjectByType<ReflectionProbe>();
                if (GlobalReflectionProbe == null)
                {
                    var probeGo = new GameObject("PlanetDiscover_GlobalReflectionProbe");
                    probeGo.transform.position = new Vector3(0f, 18f, 0f);
                    GlobalReflectionProbe = probeGo.AddComponent<ReflectionProbe>();
                    GlobalReflectionProbe.mode = ReflectionProbeMode.Realtime;
                    GlobalReflectionProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                    GlobalReflectionProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
                    GlobalReflectionProbe.resolution = 256;
                    GlobalReflectionProbe.hdr = true;
                    GlobalReflectionProbe.boxProjection = false;
                    GlobalReflectionProbe.size = new Vector3(320f, 120f, 320f);
                    GlobalReflectionProbe.intensity = 1.15f;
                    GlobalReflectionProbe.clearFlags = ReflectionProbeClearFlags.Skybox;
                    GlobalReflectionProbe.cullingMask = 0; // Reflete apenas o Skybox 360° (custo 0 de geometria e reflexo puro!)
                }
            }
        }

        private void ApplySkyboxAndProbe(Texture2D skyTex, Color tint, float exposure, float rotationDeg, Color fallbackBg, bool useSkybox)
        {
            if (!useSkybox || _skyboxMat == null)
            {
                if (Camera.main != null)
                {
                    Camera.main.clearFlags = CameraClearFlags.SolidColor;
                    Camera.main.backgroundColor = fallbackBg;
                }
                return;
            }

            if (skyTex != null && _skyboxMat.HasProperty("_MainTex"))
                _skyboxMat.SetTexture("_MainTex", skyTex);
            if (_skyboxMat.HasProperty("_Tint"))
                _skyboxMat.SetColor("_Tint", tint);
            if (_skyboxMat.HasProperty("_Exposure"))
                _skyboxMat.SetFloat("_Exposure", exposure);
            if (_skyboxMat.HasProperty("_Rotation"))
                _skyboxMat.SetFloat("_Rotation", rotationDeg);

            RenderSettings.skybox = _skyboxMat;

            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.Skybox;
                Camera.main.backgroundColor = fallbackBg;
            }

            if (GlobalReflectionProbe != null && !Application.isBatchMode)
            {
                int stateHash = (skyTex != null ? Unity67IdCompat.LegacyInstanceId(skyTex) : 0)
                              ^ (Mathf.RoundToInt(exposure * 10f) << 4)
                              ^ (Mathf.RoundToInt(tint.r * 10f) << 8)
                              ^ (Mathf.RoundToInt(tint.b * 10f) << 12);
                if (stateHash != _lastProbeHash)
                {
                    _lastProbeHash = stateHash;
                    GlobalReflectionProbe.RenderProbe();
                }
            }
        }

        private void EnsureDarkAbyssAtmosphereRig()
        {
            if (_radialSoftMistTex == null)
                _radialSoftMistTex = CreateSoftRadialMistTexture(64);

            // 1. Lanterna principal fria-azulada que revela suavemente o chão e monstros ao redor do herói
            if (_heroDarknessLantern == null)
            {
                var lanternGo = new GameObject("DarkAbyss_HeroLanternLight");
                lanternGo.transform.SetParent(transform, false);
                _heroDarknessLantern = lanternGo.AddComponent<Light>();
                _heroDarknessLantern.type = LightType.Point;
                _heroDarknessLantern.color = new Color(0.76f, 0.84f, 0.96f);
                _heroDarknessLantern.range = 11.5f;
                _heroDarknessLantern.intensity = 2.8f;
                _heroDarknessLantern.shadows = LightShadows.None;
                _heroDarknessLantern.enabled = false;
            }

            // 2. Micro-aura quente âmbar próxima aos pés/corpo do herói (contraste quente vs pedra fria estilo PoE2/Diablo IV)
            if (_heroWarmEmberLight == null)
            {
                var emberGo = new GameObject("DarkAbyss_HeroWarmRimLight");
                emberGo.transform.SetParent(transform, false);
                _heroWarmEmberLight = emberGo.AddComponent<Light>();
                _heroWarmEmberLight.type = LightType.Point;
                _heroWarmEmberLight.color = new Color(1.0f, 0.62f, 0.28f);
                _heroWarmEmberLight.range = 4.2f;
                _heroWarmEmberLight.intensity = 1.45f;
                _heroWarmEmberLight.shadows = LightShadows.None;
                _heroWarmEmberLight.enabled = false;
            }

            // 3. Névoa rasteira escura suave (textura radial — zero quadrados duros!)
            if (_darkAbyssMistParticles == null)
            {
                var mistGo = new GameObject("DarkAbyss_AmbientMistVfx");
                mistGo.transform.SetParent(transform, false);
                _darkAbyssMistParticles = mistGo.AddComponent<ParticleSystem>();

                var main = _darkAbyssMistParticles.main;
                main.loop = true;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 96;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 9.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.45f);
                main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.03f, 0.04f, 0.07f, 0.26f),
                    new Color(0.08f, 0.11f, 0.17f, 0.16f));

                var emission = _darkAbyssMistParticles.emission;
                emission.rateOverTime = 14f;

                var shape = _darkAbyssMistParticles.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(26f, 2.2f, 26f);

                var colLife = _darkAbyssMistParticles.colorOverLifetime;
                colLife.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(0.05f, 0.07f, 0.11f), 0f), new GradientColorKey(new Color(0.02f, 0.03f, 0.05f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.34f, 0.35f), new GradientAlphaKey(0.24f, 0.72f), new GradientAlphaKey(0f, 1f) });
                colLife.color = new ParticleSystem.MinMaxGradient(grad);

                var rend = _darkAbyssMistParticles.GetComponent<ParticleSystemRenderer>();
                if (rend != null)
                {
                    var mat = CreateDarkAbyssParticleMaterial("Mat_DarkAbyssMist", _radialSoftMistTex, new Color(0.10f, 0.13f, 0.20f, 0.36f), additive: false);
                    if (mat != null) rend.sharedMaterial = mat;
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }
                _darkAbyssMistParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            // 4. Cinzas e esporos abissais flutuantes (micro-partículas fantasmagóricas que dão vida ao ar escuro)
            if (_darkAbyssEmberMotes == null)
            {
                var motesGo = new GameObject("DarkAbyss_VoidAshMotesVfx");
                motesGo.transform.SetParent(transform, false);
                _darkAbyssEmberMotes = motesGo.AddComponent<ParticleSystem>();

                var main = _darkAbyssEmberMotes.main;
                main.loop = true;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 72;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 7.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.20f, 0.65f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.22f);
                main.gravityModifier = -0.025f; // Flutua lentamente para cima
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.45f, 0.62f, 0.92f, 0.52f),
                    new Color(0.68f, 0.50f, 0.96f, 0.42f));

                var emission = _darkAbyssEmberMotes.emission;
                emission.rateOverTime = 12f;

                var shape = _darkAbyssEmberMotes.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(22f, 4.5f, 22f);

                var colLife = _darkAbyssEmberMotes.colorOverLifetime;
                colLife.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(0.55f, 0.72f, 1.0f), 0f), new GradientColorKey(new Color(0.42f, 0.28f, 0.72f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.65f, 0.30f), new GradientAlphaKey(0.40f, 0.75f), new GradientAlphaKey(0f, 1f) });
                colLife.color = new ParticleSystem.MinMaxGradient(grad);

                var rend = _darkAbyssEmberMotes.GetComponent<ParticleSystemRenderer>();
                if (rend != null)
                {
                    var mat = CreateDarkAbyssParticleMaterial("Mat_DarkAbyssMotes", _radialSoftMistTex, new Color(0.75f, 0.85f, 1.0f, 0.65f), additive: true);
                    if (mat != null) rend.sharedMaterial = mat;
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }
                _darkAbyssEmberMotes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void SetDarkAbyssRigActive(bool active, Vector3? focusWorldPos, bool isCavern)
        {
            _darkAtmosphereActive = active;
            Vector3 anchor = focusWorldPos ?? Vector3.zero;
            float subtlePulse = 1f + Mathf.Sin(Time.time * 2.4f) * 0.06f;

            if (_heroDarknessLantern != null)
            {
                _heroDarknessLantern.enabled = active;
                if (active)
                {
                    _heroDarknessLantern.transform.position = anchor + new Vector3(0f, 2.8f, 0f);
                    // Não empilha com as luzes da Fase 1 (cristal/fogo/lava) quando o herói está perto delas.
                    _heroDarknessLantern.intensity = (isCavern ? 3.2f : 2.5f) * subtlePulse * KharDunEnvLight.LanternScale(0.45f);
                    _heroDarknessLantern.range = isCavern ? 10.8f : 12.8f;
                }
            }
            if (_heroWarmEmberLight != null)
            {
                _heroWarmEmberLight.enabled = active;
                if (active)
                {
                    _heroWarmEmberLight.transform.position = anchor + new Vector3(0f, 1.05f, 0f);
                    _heroWarmEmberLight.intensity = (isCavern ? 1.55f : 1.25f) * subtlePulse * KharDunEnvLight.LanternScale(0.6f);
                    _heroWarmEmberLight.range = isCavern ? 4.4f : 4.0f;
                }
            }
            if (_darkAbyssMistParticles != null)
            {
                if (active)
                {
                    _darkAbyssMistParticles.transform.position = anchor + new Vector3(0f, 0.95f, 0f);
                    if (!_darkAbyssMistParticles.isPlaying)
                        _darkAbyssMistParticles.Play();
                }
                else if (_darkAbyssMistParticles.isPlaying)
                {
                    _darkAbyssMistParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
            if (_darkAbyssEmberMotes != null)
            {
                if (active)
                {
                    _darkAbyssEmberMotes.transform.position = anchor + new Vector3(0f, 2.1f, 0f);
                    if (!_darkAbyssEmberMotes.isPlaying)
                        _darkAbyssEmberMotes.Play();
                }
                else if (_darkAbyssEmberMotes.isPlaying)
                {
                    _darkAbyssEmberMotes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        private PlanetDiscover.Presentation.Environment.DynamicCloudAndRainController _cloudAndRain;
        private Vector3 _cloudAnchorWorldPos;
        private bool _cloudOutdoorAllowed;
        private bool _cloudStandingInWater;

        private static ScenarioWeatherPreset ResolvePlanetWeatherPreset(PlanetBiome biome)
        {
            switch (biome)
            {
                case PlanetBiome.Oceanic:
                case PlanetBiome.Temperate:
                    return ScenarioWeatherPreset.PlanetSurfaceLush;
                case PlanetBiome.Crystalline:
                    return ScenarioWeatherPreset.PlanetSurfaceFrozen;
                case PlanetBiome.Volcanic:
                    return ScenarioWeatherPreset.PlanetSurfaceVolcanic;
                case PlanetBiome.Arid:
                    return ScenarioWeatherPreset.PlanetSurfaceArid;
                default:
                    return ScenarioWeatherPreset.PlanetSurfaceLush;
            }
        }

        private void SyncDynamicCloudAndRain(PlanetBiome biome, bool allowOutdoorWeather, Vector3 anchorPos, bool standingInWater)
        {
            _cloudAnchorWorldPos = anchorPos;
            _cloudOutdoorAllowed = allowOutdoorWeather;
            _cloudStandingInWater = standingInWater;

            if (!allowOutdoorWeather && _cloudAndRain == null)
                return;

            var preset = allowOutdoorWeather ? ResolvePlanetWeatherPreset(biome) : ScenarioWeatherPreset.IndoorOrSpace;
            if (_cloudAndRain == null)
            {
                _cloudAndRain = PlanetDiscover.Presentation.Environment.DynamicCloudAndRainController.EnsureFor(
                    this,
                    preset,
                    anchorGetter: () => _cloudAnchorWorldPos,
                    sunLightGetter: () => SunLight,
                    outdoorSkyActiveGetter: () => _cloudOutdoorAllowed,
                    standingInWaterGetter: () => _cloudStandingInWater,
                    cloudAltitudeAboveGround: 40f);
            }
            else if (allowOutdoorWeather)
            {
                _cloudAndRain.SetPreset(preset);
            }
        }

        public void UpdateAtmosphere(
            float normalizedDayTime,
            PlanetBiome biome,
            bool isStarMap,
            bool isEclipse,
            bool isWhiteboxSandbox = false,
            bool isDarkCavern = false,
            string planetId = null,
            Vector3? heroFocusWorldPos = null,
            bool allowDynamicWeather = true,
            bool standingInWater = false)
        {
            if (SunLight == null) return;
            Vector3 weatherAnchor = heroFocusWorldPos ?? (Camera.main != null ? Camera.main.transform.position : Vector3.zero);

            if (isWhiteboxSandbox)
            {
                SyncDynamicCloudAndRain(biome, allowOutdoorWeather: false, weatherAnchor, standingInWater);
                SetDarkAbyssRigActive(false, null, false);
                SunLight.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
                SunLight.color = new Color(1.0f, 0.99f, 0.97f);
                SunLight.intensity = 1.65f;
                RenderSettings.ambientLight = new Color(0.76f, 0.80f, 0.86f);
                RenderSettings.ambientSkyColor = new Color(0.92f, 0.95f, 0.99f);
                RenderSettings.ambientEquatorColor = new Color(0.84f, 0.87f, 0.92f);
                RenderSettings.ambientGroundColor = new Color(0.78f, 0.81f, 0.85f);
                RenderSettings.fogColor = new Color(0.93f, 0.95f, 0.98f);
                RenderSettings.fogDensity = 0.004f;
                if (_colorAdj != null)
                {
                    _colorAdj.postExposure.Override(0.08f);
                    _colorAdj.saturation.Override(12f);
                    _colorAdj.contrast.Override(10f);
                    _colorAdj.colorFilter.Override(Color.white);
                }
                if (_vignette != null) _vignette.intensity.Override(0.10f);
                if (_dof != null) _dof.active = false;
                if (Camera.main != null)
                {
                    Camera.main.clearFlags = CameraClearFlags.SolidColor;
                    Camera.main.backgroundColor = new Color(0.93f, 0.95f, 0.98f);
                }
                return;
            }

            if (isStarMap)
            {
                SyncDynamicCloudAndRain(biome, allowOutdoorWeather: false, weatherAnchor, standingInWater: false);
                SetDarkAbyssRigActive(false, null, false);
                SunLight.transform.rotation = Quaternion.Euler(35f, 120f, 0f);
                SunLight.color = new Color(0.82f, 0.90f, 1.0f);
                SunLight.intensity = 1.25f;
                RenderSettings.ambientLight = new Color(0.16f, 0.20f, 0.34f);
                if (_colorAdj != null)
                {
                    _colorAdj.postExposure.Override(0.06f);
                    _colorAdj.saturation.Override(6f);
                    _colorAdj.contrast.Override(8f);
                    _colorAdj.colorFilter.Override(Color.white);
                }
                if (_vignette != null) _vignette.intensity.Override(0.16f);
                if (_dof != null) _dof.active = false;
                ApplySkyboxAndProbe(_nightSkyTex, new Color(0.55f, 0.68f, 0.95f), 0.85f, Time.time * 0.6f, new Color(0.02f, 0.03f, 0.08f), _nightSkyTex != null);
                return;
            }

            // =========================================================================
            // ENERGIA ESCURA OFICIAL: CAVERNAS & PLANETAS DA ESCURIDÃO ETERNA (PoE2/Diablo IV)
            // Ambiente frio-dessaturado + sombras profundas + vinheta fechada + névoa rasteira +
            // lanterna suave no herói -> faz todas as magias, rastros e cristais brilharem com contraste AAA!
            // =========================================================================
            bool eternalDarkPlanet = IsEternalDarknessPlanet(planetId);
            if (isDarkCavern || eternalDarkPlanet)
            {
                SyncDynamicCloudAndRain(biome, allowOutdoorWeather: allowDynamicWeather && !isDarkCavern, weatherAnchor, standingInWater);
                SunLight.transform.rotation = Quaternion.Euler(isDarkCavern ? 58f : 44f, isDarkCavern ? -40f : 135f, 0f);
                // Perfil ENCANTADO: caverna mágica (ciano/violeta), não breu Diablo — luz-lua suave e sombras macias.
                SunLight.color = isDarkCavern
                    ? EnchantedLookRules.CaveSunColor
                    : new Color(0.66f, 0.62f, 0.86f);
                SunLight.intensity = isDarkCavern ? EnchantedLookRules.CaveSunIntensity : 0.70f;
                SunLight.shadowStrength = EnchantedLookRules.ShadowStrengthMax;

                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = isDarkCavern
                    ? EnchantedLookRules.CaveAmbientSky
                    : new Color(0.24f, 0.20f, 0.36f);
                RenderSettings.ambientEquatorColor = isDarkCavern
                    ? EnchantedLookRules.CaveAmbientEquator
                    : new Color(0.16f, 0.13f, 0.25f);
                RenderSettings.ambientGroundColor = EnchantedLookRules.CaveAmbientGround;
                RenderSettings.reflectionIntensity = 0.62f;

                Color darkFog = isDarkCavern
                    ? EnchantedLookRules.CaveFog
                    : new Color(0.12f, 0.10f, 0.22f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = darkFog;
                RenderSettings.fogDensity = isDarkCavern ? EnchantedLookRules.CaveFogDensity : 0.008f;

                if (_colorAdj != null)
                {
                    _colorAdj.active = true;
                    _colorAdj.postExposure.Override(EnchantedLookRules.CavePostExposure);
                    _colorAdj.saturation.Override(EnchantedLookRules.CaveSaturation);
                    _colorAdj.contrast.Override(EnchantedLookRules.CaveContrast);
                    _colorAdj.colorFilter.Override(EnchantedLookRules.CaveColorFilter);
                }
                if (_vignette != null)
                {
                    _vignette.active = true;
                    _vignette.intensity.Override(EnchantedLookRules.CaveVignette);
                    _vignette.smoothness.Override(0.48f);
                    _vignette.color.Override(EnchantedLookRules.CaveVignetteColor);
                }
                if (_bloom != null)
                {
                    // Escuridão Eterna harmonizada: glow contido e elegante em magias/cristais sem estourar a tela!
                    float bloomScale = GameSettingsManager.BloomIntensityScale;
                    _bloom.active = bloomScale > 0.01f;
                    _bloom.threshold.Override(EnchantedLookRules.CaveBloomThreshold);
                    _bloom.intensity.Override(EnchantedLookRules.CaveBloomIntensity * bloomScale);
                    _bloom.scatter.Override(EnchantedLookRules.CaveBloomScatter);
                }
                if (_dof != null) _dof.active = false;

                SetDarkAbyssRigActive(true, heroFocusWorldPos, isDarkCavern);
                ApplySkyboxAndProbe(
                    _nightSkyTex,
                    new Color(0.20f, 0.22f, 0.34f),
                    0.35f,
                    (normalizedDayTime * 180f) % 360f,
                    darkFog,
                    !isDarkCavern && _nightSkyTex != null);
                return;
            }

            // Planetas normais: grading equilibrado, natural e descansado (zero saturação/brilho estourado!)
            SyncDynamicCloudAndRain(biome, allowOutdoorWeather: allowDynamicWeather, weatherAnchor, standingInWater);
            SetDarkAbyssRigActive(false, null, false);
            SunLight.shadowStrength = EnchantedLookRules.OpenShadowStrength;
            RenderSettings.reflectionIntensity = 0.72f;
            float globalBloomScale = GameSettingsManager.BloomIntensityScale;
            if (_colorAdj != null)
            {
                _colorAdj.postExposure.Override(EnchantedLookRules.OpenPostExposure);
                _colorAdj.saturation.Override(EnchantedLookRules.OpenSaturation);
                _colorAdj.contrast.Override(EnchantedLookRules.OpenContrast);
                _colorAdj.colorFilter.Override(Color.white);
            }
            if (_vignette != null)
            {
                _vignette.intensity.Override(EnchantedLookRules.OpenVignette);
                _vignette.smoothness.Override(0.48f);
                _vignette.color.Override(new Color(0.02f, 0.04f, 0.09f));
            }
            if (_bloom != null)
            {
                _bloom.active = globalBloomScale > 0.01f;
                _bloom.threshold.Override(EnchantedLookRules.OpenBloomThreshold);
                _bloom.scatter.Override(EnchantedLookRules.OpenBloomScatter);
            }

            if (_dof != null) _dof.active = false;

            PlanetaryDayPhase phase = GalacticClock.GetPhaseForNormalizedTime(normalizedDayTime);
            float hours24 = ((normalizedDayTime % 1f) + 1f) % 1f * 24f;

            // Arco solar/lunar 24h: durante o dia (06h..18h) o sol cruza o céu; à noite a lua ilumina em ângulo suave
            float sunPitch;
            float sunYaw;
            if (hours24 >= 6f && hours24 <= 18f)
            {
                float dayT = (hours24 - 6f) / 12f; // 0..1
                sunPitch = Mathf.Lerp(22f, 65f, Mathf.Sin(dayT * Mathf.PI));
                sunYaw = Mathf.Lerp(-35f, 65f, dayT);
            }
            else
            {
                float nightHours = hours24 < 6f ? hours24 + 6f : hours24 - 18f; // 0..12
                float nightT = nightHours / 12f;
                sunPitch = Mathf.Lerp(28f, 52f, Mathf.Sin(nightT * Mathf.PI));
                sunYaw = Mathf.Lerp(120f, 210f, nightT);
            }
            SunLight.transform.rotation = Quaternion.Euler(sunPitch, sunYaw, 0f);

            Color dayTint = new Color(1.0f, 0.95f, 0.85f);
            Color skyBg = new Color(0.36f, 0.62f, 0.90f);

            if (biome == PlanetBiome.Volcanic)
            {
                dayTint = new Color(1.0f, 0.68f, 0.48f);
                skyBg = new Color(0.24f, 0.10f, 0.08f);
            }
            else if (biome == PlanetBiome.Crystalline)
            {
                dayTint = new Color(0.78f, 0.92f, 1.0f);
                skyBg = new Color(0.14f, 0.20f, 0.42f);
            }
            else if (biome == PlanetBiome.Arid)
            {
                dayTint = new Color(1.0f, 0.88f, 0.66f);
                skyBg = new Color(0.68f, 0.54f, 0.36f);
            }

            if (isEclipse)
            {
                SunLight.color = new Color(0.65f, 0.45f, 0.95f);
                SunLight.intensity = 0.78f;
                RenderSettings.ambientSkyColor = new Color(0.32f, 0.24f, 0.48f);
                RenderSettings.ambientEquatorColor = new Color(0.22f, 0.16f, 0.34f);
                RenderSettings.ambientGroundColor = new Color(0.10f, 0.08f, 0.16f);
                skyBg = new Color(0.10f, 0.06f, 0.18f);
                if (_bloom != null) _bloom.intensity.Override(EnchantedLookRules.BloomIntensity(0.30f) * globalBloomScale);
            }
            else if (phase == PlanetaryDayPhase.Night)
            {
                SunLight.color = new Color(0.56f, 0.74f, 1.00f);
                SunLight.intensity = 0.78f;
                RenderSettings.ambientSkyColor = new Color(0.24f, 0.34f, 0.56f);
                RenderSettings.ambientEquatorColor = new Color(0.16f, 0.24f, 0.38f);
                RenderSettings.ambientGroundColor = new Color(0.08f, 0.10f, 0.16f);
                skyBg = Color.Lerp(skyBg, new Color(0.06f, 0.11f, 0.24f), 0.78f);
                if (_bloom != null) _bloom.intensity.Override(EnchantedLookRules.BloomIntensity(0.28f) * globalBloomScale);
            }
            else if (phase == PlanetaryDayPhase.Dawn || phase == PlanetaryDayPhase.Dusk)
            {
                Color goldenTint = phase == PlanetaryDayPhase.Dawn
                    ? new Color(1.0f, 0.80f, 0.60f)
                    : new Color(1.0f, 0.66f, 0.48f);
                SunLight.color = Color.Lerp(dayTint, goldenTint, 0.60f);
                SunLight.intensity = 1.04f;
                RenderSettings.ambientSkyColor = Color.Lerp(goldenTint, new Color(0.55f, 0.72f, 0.96f), 0.35f) * 0.58f;
                RenderSettings.ambientEquatorColor = goldenTint * 0.42f;
                RenderSettings.ambientGroundColor = new Color(0.18f, 0.14f, 0.12f);
                skyBg = Color.Lerp(skyBg, new Color(0.45f, 0.32f, 0.52f), 0.42f);
                if (_bloom != null) _bloom.intensity.Override(EnchantedLookRules.BloomIntensity(0.26f) * globalBloomScale);
            }
            else
            {
                // Dia Planetário equilibrado AAA (iluminação limpa e natural sem brilho estourado!)
                SunLight.color = dayTint;
                SunLight.intensity = 1.18f;
                RenderSettings.ambientSkyColor = new Color(0.46f, 0.64f, 0.88f);
                RenderSettings.ambientEquatorColor = new Color(0.38f, 0.44f, 0.48f);
                RenderSettings.ambientGroundColor = new Color(0.18f, 0.22f, 0.16f);
                if (_bloom != null) _bloom.intensity.Override(EnchantedLookRules.OpenBloomIntensity * globalBloomScale);
            }

            RenderSettings.fog = true;
            RenderSettings.fogColor = skyBg;
            RenderSettings.fogDensity = phase == PlanetaryDayPhase.Night ? 0.010f : 0.007f;

            bool useNightSky = isEclipse || phase == PlanetaryDayPhase.Night;
            Texture2D activeSky = useNightSky ? (_nightSkyTex ?? _daySkyTex) : (_daySkyTex ?? _nightSkyTex);
            Color skyTint = isEclipse
                ? new Color(0.62f, 0.42f, 0.92f)
                : (phase == PlanetaryDayPhase.Night
                    ? new Color(0.58f, 0.72f, 0.98f)
                    : (phase == PlanetaryDayPhase.Dawn || phase == PlanetaryDayPhase.Dusk
                        ? new Color(0.95f, 0.74f, 0.62f)
                        : new Color(0.82f, 0.90f, 1.00f)));
            float skyExposure = isEclipse ? 0.82f : (phase == PlanetaryDayPhase.Night ? 0.95f : (phase == PlanetaryDayPhase.Dawn || phase == PlanetaryDayPhase.Dusk ? 1.05f : 1.18f));
            float skyRot = (normalizedDayTime * 360f) % 360f;
            ApplySkyboxAndProbe(activeSky, skyTint, skyExposure, skyRot, skyBg, activeSky != null);
        }
    }
}
