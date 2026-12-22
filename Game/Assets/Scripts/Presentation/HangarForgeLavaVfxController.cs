using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador VFX AAA da Forja Espacial de Lava Fundida do Hangar 360° (<c>Hangar_ForgeMoltenMetal</c> + <c>Hangar_ForgeConsole_19</c>):
    /// - Garante ZERO quadrados opacos em qualquer plataforma/preset (texturas RGBA radiais com borda alpha=0 verificada,
    ///   fallback procedural radial suave, shaders URP transparentes/aditivos dedicados e autoconfiguração segura de blend).
    /// - Orquestra 10 camadas coordenadas de VFX 3D AAA:
    ///   1) Superfície animada de lava fundida (<c>VFX_HangarMoltenLava</c>) com escoamento vertical, ondulação física,
    ///      crosta de basalto rachada com normal map, bolhas em ebulição e rampa blackbody HDR;
    ///   2) Brilho animado do cadinho de magma (<c>VFX_ForgeCrucibleMagmaGlow</c>) + halo luminoso da coluna de metal fundido
    ///      (<c>VFX_ForgeStreamCoreGlow</c>);
    ///   3) Filetes delicados de vapor térmico e fumaça translúcida (<c>VFX_ForgeSmokePlume</c> + <c>VFX_ForgeHotWispSmoke</c>)
    ///      emoldurando o fluxo sem nunca obstruir a lava ou virar blocos opacos;
    ///   4) Pingos incandescentes do bico (<c>VFX_ForgeNozzleDrips</c>) + respingos balísticos (<c>VFX_ForgeSplashDroplets</c>)
    ///      + coroas líquidas de impacto (<c>VFX_ForgeSplashCrowns</c>);
    ///   5) Faíscas metálicas velozes (<c>VFX_ForgeEmberSparks</c>) + brasas macias flutuando até a abóbada (<c>VFX_ForgeFloatingCinders</c>);
    ///   6) Línguas de fogo no cadinho (<c>VFX_ForgeFlameLicks</c>) + véu de distorção térmica ascendente (<c>VFX_ForgeHeatHaze</c>);
    ///   7) Anel holográfico ciano de Blueprints flutuando sobre o Console da Forja (<c>VFX_ForgeConsoleHoloRoot</c>:
    ///      duplo anel astrolábio contra-rotativo, cone de projeção volumétrico suave, partículas de dados ciano e luz de acento);
    ///   8) Flicker multi-harmônico das luzes da forja + surto celebratório via <see cref="TriggerForgeCraftBurst"/> + áudio 3D espacial.
    /// </summary>
    public sealed class HangarForgeLavaVfxController : MonoBehaviour
    {
        public const string LavaShaderResourcePath = "Shaders/VFX/VFX_HangarMoltenLava";
        public const string LavaShaderName = "PlanetDiscover/VFX/HangarMoltenLava";
        public const string SmokeShaderResourcePath = "Shaders/VFX/VFX_HangarForgeSmoke";
        public const string SmokeShaderName = "PlanetDiscover/VFX/HangarForgeSmoke";
        public const string FireParticleShaderResourcePath = "Shaders/VFX/VFX_HangarForgeFireParticle";
        public const string FireParticleShaderName = "PlanetDiscover/VFX/HangarForgeFireParticle";
        public const string HeatHazeShaderResourcePath = "Shaders/VFX/VFX_HangarHeatHaze";
        public const string HeatHazeShaderName = "PlanetDiscover/VFX/HangarHeatHaze";
        public const string HoloRingShaderResourcePath = "Textures/Hangar/Vfx/VFX_HangarForgeHoloRing";
        public const string HoloRingShaderName = "PlanetDiscover/VFX/HangarForgeHoloRing";

        public const string LavaCrustAlbedoPath = "Textures/Hangar/ForgeVfx/hangar_lava_crust_albedo";
        public const string LavaCrustNormalPath = "Textures/Hangar/ForgeVfx/hangar_lava_crust_normal";
        public const string LavaHeatFlowPath = "Textures/Hangar/ForgeVfx/hangar_lava_heat_flow";
        public const string MoltenDropletTexPath = "Textures/Hangar/ForgeVfx/vfx_forge_molten_droplet";
        public const string SplashCrownTexPath = "Textures/Hangar/ForgeVfx/vfx_forge_splash_crown";
        public const string EmberSparkSheetTexPath = "Textures/Hangar/ForgeVfx/vfx_forge_ember_spark_sheet";
        public const string FlameLickSheetTexPath = "Textures/Hangar/ForgeVfx/vfx_forge_flame_lick_4x4";
        public const string SmokeSheetTexPath = "Textures/Hangar/ForgeVfx/vfx_forge_smoke_4x4";
        public const string HeatHazeNormalTexPath = "Textures/Hangar/ForgeVfx/vfx_forge_heat_haze_normal";

        public const string SteamWispTexPath = "Textures/Hangar/Vfx/vfx_hangar_forge_steam_wisp";
        public const string EmberGlowTexPath = "Textures/Hangar/Vfx/vfx_hangar_forge_ember_glow";
        public const string CrucibleGlowTexPath = "Textures/Hangar/Vfx/vfx_hangar_forge_crucible_glow";
        public const string HoloBlueprintRingTexPath = "Textures/Hangar/Vfx/vfx_hangar_forge_holo_blueprint_ring";
        public const string LavaLoopAudioPath = "Audio/SFX/world/sfx_hangar_forge_lava_loop";

        // Coordenadas calibradas na malha real Hangar_ForgeMoltenMetal e Hangar_ForgeConsole_19 de hangar_360_interior.fbx
        public static readonly Vector3 DefaultForgeBaseWorldPos = new Vector3(8.94f, 0.0f, -0.88f);
        public static readonly Vector3 DefaultForgeConsoleWorldPos = new Vector3(7.01f, 1.05f, 3.50f);
        public const float DefaultPoolSurfaceY = 1.02f;
        public const float DefaultPoolRadius = 1.15f;
        public const float DefaultSpoutTopY = 4.40f;

        public bool IsBuilt { get; private set; }
        public GameObject VfxRoot => _vfxRoot;
        public Material LavaSurfaceMaterial => _lavaMaterial;
        public GameObject CrucibleMagmaGlowObject => _crucibleMagmaGlowGo;
        public GameObject ConsoleHoloRoot => _consoleHoloRoot;
        public Light ConsoleHoloLight => _consoleHoloLight;
        public int ActiveParticleSystemCount => _particleSystems.Count;

        private GameObject _vfxRoot;
        private GameObject _crucibleMagmaGlowGo;
        private GameObject _consoleHoloRoot;
        private Transform _consoleHoloOuterRing;
        private Transform _consoleHoloInnerRing;

        private Light _primaryGlowLight;
        private Light _upperFillLight;
        private Light _crucibleRimLight;
        private Light _consoleHoloLight;

        private float _primaryBaseIntensity = 18.0f;
        private float _upperBaseIntensity = 9.0f;
        private float _rimBaseIntensity = 11.5f;
        private float _holoBaseIntensity = 2.15f;

        private Vector2 _forgeCenterXZ = new Vector2(DefaultForgeBaseWorldPos.x, DefaultForgeBaseWorldPos.z);
        private float _poolSurfaceY = DefaultPoolSurfaceY;
        private float _poolRadius = DefaultPoolRadius;
        private float _spoutTopY = DefaultSpoutTopY;
        private Vector3 _consoleTopWorldPos = DefaultForgeConsoleWorldPos;

        private Material _lavaMaterial;
        private Material _crucibleGlowMaterial;
        private Material _holoOuterMaterial;
        private Material _holoInnerMaterial;
        private Texture2D _proceduralSoftFallbackTex;

        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>();
        private readonly List<Texture2D> _runtimeTextures = new List<Texture2D>();
        private readonly List<ParticleSystem> _particleSystems = new List<ParticleSystem>();

        private ParticleSystem _splashDropletsPs;
        private ParticleSystem _splashCrownsPs;
        private ParticleSystem _emberSparksPs;
        private ParticleSystem _holoMotesPs;
        private AudioSource _lavaAudioSource;

        private float _nextSplashBurstTime = 1.1f;
        private float _splashFlareEnergy;
        private float _craftSurgeEnergy;
        private float _holoPulseEnergy;
        private float _audioVolumeRefreshTimer;
        private System.Random _rng;

        /// <summary>
        /// Monta todo o sistema AAA da Forja Espacial: lava fundida animada, brilho do cadinho,
        /// filetes suaves de vapor, pingos incandescentes, faíscas/brasas, chamas, distorção térmica,
        /// anel holográfico ciano sobre o Console da Forja, iluminação dinâmica e som 3D espacial.
        /// </summary>
        public void Initialize(GameObject roomRoot, Transform vfxParent, Light primaryGlowLight, Light upperFillLight)
        {
            if (IsBuilt) return;
            IsBuilt = true;
            _rng = new System.Random(20261217);

            _primaryGlowLight = primaryGlowLight;
            _upperFillLight = upperFillLight;
            if (_primaryGlowLight != null) _primaryBaseIntensity = _primaryGlowLight.intensity;
            if (_upperFillLight != null) _upperBaseIntensity = _upperFillLight.intensity;

            Renderer moltenRenderer = FindMoltenMetalRenderer(roomRoot);
            CalibrateGeometryFromRenderer(moltenRenderer);
            CalibrateForgeConsolePosition(roomRoot);

            _vfxRoot = new GameObject("VFX_HangarMoltenForgeRoot");
            if (vfxParent != null)
                _vfxRoot.transform.SetParent(vfxParent, false);
            _vfxRoot.transform.position = new Vector3(_forgeCenterXZ.x, 0f, _forgeCenterXZ.y);

            ApplyAnimatedLavaSurfaceShader(moltenRenderer);
            BuildCrucibleRimLight();
            BuildCrucibleMagmaGlowAndStreamHalo();
            BuildSmokePlumeLayers();
            BuildMoltenFireDropletLayers();
            BuildSplashCrownLayer();
            BuildEmberSparkAndCinderLayers();
            BuildFlameLickLayer();
            BuildHeatHazeVeil();
            BuildConsoleHoloBlueprintRing();
            BuildSpatialLavaAudio();

            _nextSplashBurstTime = 0.85f;
        }

        /// <summary>
        /// Dispara um surto visual cinematográfico na Forja 3D quando o jogador forja um módulo ou decodifica um Blueprint.
        /// </summary>
        public void TriggerForgeCraftBurst(bool blueprintDecoded = false)
        {
            if (!IsBuilt) return;
            if (_rng == null) _rng = new System.Random(20261217);

            if (blueprintDecoded)
            {
                _holoPulseEnergy = 1.0f;
                if (_holoMotesPs != null)
                    _holoMotesPs.Emit(24);
                if (_emberSparksPs != null)
                    _emberSparksPs.Emit(12);
            }
            else
            {
                _craftSurgeEnergy = 1.0f;
                _holoPulseEnergy = 0.65f;
                if (_splashDropletsPs != null)
                    _splashDropletsPs.Emit(14);
                if (_splashCrownsPs != null)
                    _splashCrownsPs.Emit(4);
                if (_emberSparksPs != null)
                    _emberSparksPs.Emit(32);
                if (_holoMotesPs != null)
                    _holoMotesPs.Emit(16);
            }
        }

        /// <summary>
        /// Audita em runtime/EditMode todos os renderers de partículas e malhas VFX da Forja,
        /// garantindo ZERO quadrados opacos, ZERO materiais nulos e ZERO shaders de erro/rosa.
        /// </summary>
        public bool ValidateNoOpaqueParticleQuads(out List<string> issues)
        {
            issues = new List<string>();
            if (_vfxRoot == null)
            {
                issues.Add("VfxRoot ausente.");
                return false;
            }

            var psRenderers = _vfxRoot.GetComponentsInChildren<ParticleSystemRenderer>(true);
            if (psRenderers.Length == 0)
            {
                issues.Add("Nenhum ParticleSystemRenderer encontrado na Forja.");
                return false;
            }

            for (int i = 0; i < psRenderers.Length; i++)
            {
                var r = psRenderers[i];
                var mat = r.sharedMaterial;
                if (mat == null)
                {
                    issues.Add($"ParticleSystemRenderer '{r.name}' sem material.");
                    continue;
                }
                if (mat.shader == null || mat.shader.name.IndexOf("InternalErrorShader", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    issues.Add($"ParticleSystemRenderer '{r.name}' com shader nulo/erro.");
                    continue;
                }

                bool usesUrpParticlesUnlit = string.Equals(mat.shader.name, "Universal Render Pipeline/Particles/Unlit", StringComparison.OrdinalIgnoreCase);
                if (usesUrpParticlesUnlit)
                {
                    bool transparentSurface = mat.HasProperty("_Surface") && mat.GetFloat("_Surface") >= 0.5f;
                    bool zWriteOff = !mat.HasProperty("_ZWrite") || mat.GetFloat("_ZWrite") <= 0.5f;
                    bool dstBlendValid = mat.HasProperty("_DstBlend") && mat.GetFloat("_DstBlend") > 0.5f;
                    if (!transparentSurface || !zWriteOff || !dstBlendValid || mat.renderQueue < 2900)
                        issues.Add($"ParticleSystemRenderer '{r.name}' usa URP/Particles/Unlit em modo opaco.");
                }

                Texture mainTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : mat.mainTexture;
                if (mainTex == null)
                    issues.Add($"ParticleSystemRenderer '{r.name}' sem textura alfa radial (risco de quadrado sólido).");
            }

            return issues.Count == 0;
        }

        private void Update()
        {
            if (!IsBuilt || !Application.isPlaying) return;

            float dt = Time.deltaTime;
            float t = Time.time;

            // Pulso periódico de respingo / bolha explodindo no cadinho de lava
            _nextSplashBurstTime -= dt;
            if (_nextSplashBurstTime <= 0f)
            {
                TriggerVolcanicSplashPulse();
                _nextSplashBurstTime = 1.15f + (float)_rng.NextDouble() * 1.45f;
            }

            if (_splashFlareEnergy > 0.001f)
                _splashFlareEnergy = Mathf.MoveTowards(_splashFlareEnergy, 0f, dt * 2.5f);
            if (_craftSurgeEnergy > 0.001f)
                _craftSurgeEnergy = Mathf.MoveTowards(_craftSurgeEnergy, 0f, dt * 1.15f);
            if (_holoPulseEnergy > 0.001f)
                _holoPulseEnergy = Mathf.MoveTowards(_holoPulseEnergy, 0f, dt * 1.35f);

            // Flicker multi-harmônico realista + clarão quente nos respingos & forja
            float slowBreath = Mathf.Sin(t * 2.65f) * 0.45f;
            float midChurn = Mathf.Sin(t * 6.50f + 0.7f) * 0.35f;
            float crispSpark = Mathf.Sin(t * 15.8f + 1.9f) * 0.20f;
            float wave = slowBreath + midChurn + crispSpark;
            float flare = Mathf.Clamp01(_splashFlareEnergy + _craftSurgeEnergy * 1.25f);

            if (_primaryGlowLight != null)
            {
                _primaryGlowLight.intensity = Mathf.Max(4f, _primaryBaseIntensity + wave * 2.4f + flare * 6.2f);
                _primaryGlowLight.color = Color.Lerp(
                    new Color(1.00f, 0.44f, 0.10f),
                    new Color(1.00f, 0.70f, 0.26f),
                    Mathf.Clamp01(0.35f + wave * 0.20f + flare * 0.65f));
            }

            if (_upperFillLight != null)
                _upperFillLight.intensity = Mathf.Max(2f, _upperBaseIntensity + wave * 1.35f + flare * 3.2f);

            if (_crucibleRimLight != null)
                _crucibleRimLight.intensity = Mathf.Max(3f, _rimBaseIntensity + wave * 2.1f + flare * 7.0f);

            // Respiração viva no shader da lava + corona luminosa do cadinho
            if (_lavaMaterial != null && _lavaMaterial.HasProperty("_EmissionBoost"))
                _lavaMaterial.SetFloat("_EmissionBoost", 1.38f + slowBreath * 0.12f + flare * 0.55f);

            if (_crucibleGlowMaterial != null && _crucibleGlowMaterial.HasProperty("_Intensity"))
                _crucibleGlowMaterial.SetFloat("_Intensity", 1.25f + wave * 0.16f + flare * 0.85f);

            if (_crucibleMagmaGlowGo != null)
            {
                float pulseScale = 1.0f + Mathf.Sin(t * 2.4f) * 0.035f + flare * 0.07f;
                float baseSpan = _poolRadius * 2.12f;
                _crucibleMagmaGlowGo.transform.localScale = new Vector3(baseSpan * pulseScale, 1f, baseSpan * pulseScale);
            }

            // Animação suave do Anel Holográfico Ciano de Blueprints sobre o Console da Forja
            float holoWave = Mathf.Sin(t * 2.1f);
            if (_consoleHoloOuterRing != null)
            {
                _consoleHoloOuterRing.localPosition = new Vector3(0f, 0.48f + holoWave * 0.018f, 0f);
                _consoleHoloOuterRing.localRotation = Quaternion.Euler(82f + holoWave * 1.5f, -90f, 0f);
            }
            if (_consoleHoloInnerRing != null)
            {
                _consoleHoloInnerRing.localPosition = new Vector3(0f, 0.59f + Mathf.Sin(t * 2.8f + 1.1f) * 0.022f, 0f);
                _consoleHoloInnerRing.localRotation = Quaternion.Euler(85f + Mathf.Sin(t * 1.7f) * 2.8f, -90f, Mathf.Cos(t * 1.3f) * 2.2f);
            }
            if (_holoOuterMaterial != null && _holoOuterMaterial.HasProperty("_Intensity"))
                _holoOuterMaterial.SetFloat("_Intensity", 1.30f + holoWave * 0.12f + _holoPulseEnergy * 1.15f);
            if (_holoInnerMaterial != null && _holoInnerMaterial.HasProperty("_Intensity"))
                _holoInnerMaterial.SetFloat("_Intensity", 1.45f - holoWave * 0.10f + _holoPulseEnergy * 1.35f);
            if (_consoleHoloLight != null)
                _consoleHoloLight.intensity = _holoBaseIntensity + holoWave * 0.25f + _holoPulseEnergy * 2.2f;

            // Sincroniza volume do áudio espacial 3D da lava com o controle SFX do jogador
            if (_lavaAudioSource != null)
            {
                _audioVolumeRefreshTimer -= dt;
                if (_audioVolumeRefreshTimer <= 0f)
                {
                    _audioVolumeRefreshTimer = 0.25f;
                    _lavaAudioSource.volume = 0.42f * GameSettingsManager.AmbientVolume;
                }
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] == null) continue;
                if (Application.isPlaying) Destroy(_runtimeMaterials[i]);
                else DestroyImmediate(_runtimeMaterials[i]);
            }
            _runtimeMaterials.Clear();

            for (int i = 0; i < _runtimeMeshes.Count; i++)
            {
                if (_runtimeMeshes[i] == null) continue;
                if (Application.isPlaying) Destroy(_runtimeMeshes[i]);
                else DestroyImmediate(_runtimeMeshes[i]);
            }
            _runtimeMeshes.Clear();

            for (int i = 0; i < _runtimeTextures.Count; i++)
            {
                if (_runtimeTextures[i] == null) continue;
                if (Application.isPlaying) Destroy(_runtimeTextures[i]);
                else DestroyImmediate(_runtimeTextures[i]);
            }
            _runtimeTextures.Clear();

            _particleSystems.Clear();
            _lavaMaterial = null;
            _crucibleGlowMaterial = null;
            _holoOuterMaterial = null;
            _holoInnerMaterial = null;
            _proceduralSoftFallbackTex = null;
        }

        private void TriggerVolcanicSplashPulse()
        {
            if (_rng == null) _rng = new System.Random(20261217);
            if (_splashDropletsPs != null)
                _splashDropletsPs.Emit(_rng.Next(5, 11));
            if (_splashCrownsPs != null)
                _splashCrownsPs.Emit(_rng.Next(2, 4));
            if (_emberSparksPs != null)
                _emberSparksPs.Emit(_rng.Next(8, 16));
            _splashFlareEnergy = Mathf.Clamp01(_splashFlareEnergy + 0.85f);
        }

        // =========================================================================
        // 1. CALIBRAÇÃO DA MALHA DE LAVA + CONSOLE DA FORJA + SHADER URP ANIMADO
        // =========================================================================
        private static Renderer FindMoltenMetalRenderer(GameObject roomRoot)
        {
            if (roomRoot == null) return null;
            Renderer fallbackByMat = null;
            foreach (var r in roomRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (r.gameObject.name.IndexOf("ForgeMoltenMetal", StringComparison.OrdinalIgnoreCase) >= 0)
                    return r;

                var mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].name.IndexOf("ForgeMolten", StringComparison.OrdinalIgnoreCase) >= 0)
                        fallbackByMat = r;
                }
            }
            return fallbackByMat;
        }

        private void CalibrateGeometryFromRenderer(Renderer moltenRenderer)
        {
            _forgeCenterXZ = new Vector2(DefaultForgeBaseWorldPos.x, DefaultForgeBaseWorldPos.z);
            _poolSurfaceY = DefaultPoolSurfaceY;
            _poolRadius = DefaultPoolRadius;
            _spoutTopY = DefaultSpoutTopY;

            if (moltenRenderer == null) return;
            Bounds b = moltenRenderer.bounds;
            if (b.size.sqrMagnitude < 0.05f) return;

            _forgeCenterXZ = new Vector2(b.center.x, b.center.z);
            _poolRadius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), 0.70f, 1.80f);
            _poolSurfaceY = Mathf.Clamp(b.min.y + 0.16f, 0.55f, 1.60f);
            _spoutTopY = Mathf.Clamp(b.max.y, _poolSurfaceY + 1.5f, 6.5f);
        }

        private void CalibrateForgeConsolePosition(GameObject roomRoot)
        {
            _consoleTopWorldPos = DefaultForgeConsoleWorldPos;
            if (roomRoot == null) return;

            foreach (var r in roomRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (r.gameObject.name.IndexOf("ForgeConsole", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Bounds b = r.bounds;
                    if (b.size.sqrMagnitude > 0.05f)
                    {
                        _consoleTopWorldPos = new Vector3(b.center.x, Mathf.Clamp(b.max.y, 0.90f, 1.38f), b.center.z);
                        return;
                    }
                }
            }

            foreach (var t in roomRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                if (string.Equals(t.name, "Anchor_ForgeConsole", StringComparison.OrdinalIgnoreCase))
                {
                    _consoleTopWorldPos = new Vector3(t.position.x, t.position.y + 1.05f, t.position.z);
                    return;
                }
            }
        }

        private void ApplyAnimatedLavaSurfaceShader(Renderer moltenRenderer)
        {
            Shader lavaShader = LoadShaderSafe(LavaShaderResourcePath, LavaShaderName);
            if (lavaShader == null)
            {
                Debug.LogWarning($"[HangarForgeLavaVfxController] Shader de lava ausente: {LavaShaderResourcePath} ({LavaShaderName})");
                return;
            }

            _lavaMaterial = new Material(lavaShader)
            {
                name = "Hangar_ForgeMoltenLava_AAA_Mat",
                enableInstancing = true
            };
            _runtimeMaterials.Add(_lavaMaterial);

            Texture2D crustAlb = Resources.Load<Texture2D>(LavaCrustAlbedoPath);
            Texture2D crustNrm = Resources.Load<Texture2D>(LavaCrustNormalPath);
            Texture2D heatFlow = Resources.Load<Texture2D>(LavaHeatFlowPath);

            if (crustAlb != null) _lavaMaterial.SetTexture("_BaseMap", crustAlb);
            if (crustNrm != null) _lavaMaterial.SetTexture("_BumpMap", crustNrm);
            if (heatFlow != null) _lavaMaterial.SetTexture("_HeatFlowMap", heatFlow);

            _lavaMaterial.SetVector("_ForgeCenterXZ", new Vector4(_forgeCenterXZ.x, _forgeCenterXZ.y, 0f, 0f));
            _lavaMaterial.SetFloat("_PoolSurfaceY", _poolSurfaceY);
            _lavaMaterial.SetFloat("_PoolRadius", _poolRadius);
            _lavaMaterial.SetFloat("_SpoutTopY", _spoutTopY);
            _lavaMaterial.SetFloat("_EmissionBoost", 1.38f);
            _lavaMaterial.SetFloat("_StreamFlowSpeed", 1.62f);
            _lavaMaterial.SetFloat("_PoolFlowSpeed", 0.25f);
            _lavaMaterial.SetFloat("_CrustStrength", 0.80f);
            _lavaMaterial.SetFloat("_BlisterStrength", 0.90f);

            if (moltenRenderer != null)
            {
                var shared = moltenRenderer.sharedMaterials;
                if (shared == null || shared.Length <= 1)
                {
                    moltenRenderer.sharedMaterial = _lavaMaterial;
                }
                else
                {
                    for (int i = 0; i < shared.Length; i++)
                        shared[i] = _lavaMaterial;
                    moltenRenderer.sharedMaterials = shared;
                }
                moltenRenderer.shadowCastingMode = ShadowCastingMode.Off;
                moltenRenderer.receiveShadows = false;
            }
        }

        private void BuildCrucibleRimLight()
        {
            var go = new GameObject("L_ForgeCrucibleCoreLight");
            go.transform.SetParent(_vfxRoot.transform, false);
            go.transform.position = new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.48f, _forgeCenterXZ.y);
            _crucibleRimLight = go.AddComponent<Light>();
            _crucibleRimLight.type = LightType.Point;
            _crucibleRimLight.color = new Color(1.00f, 0.42f, 0.08f);
            _crucibleRimLight.intensity = _rimBaseIntensity;
            _crucibleRimLight.range = 8.8f;
            _crucibleRimLight.shadows = LightShadows.None;
        }

        // =========================================================================
        // 2. CORONA ANIMADA DE MAGMA DO CADINHO + HALO LUMINOSO DO FLUXO DE LAVA
        // =========================================================================
        private void BuildCrucibleMagmaGlowAndStreamHalo()
        {
            // Corona aditiva animada pulsando rente ao banho fundido do cadinho
            _crucibleGlowMaterial = CreateHoloRingMaterial(
                "Hangar_ForgeCrucibleMagmaGlow_Mat",
                CrucibleGlowTexPath,
                tint: new Color(1.55f, 0.68f, 0.16f, 0.86f),
                intensity: 1.28f,
                rotateSpeed: 0.22f,
                pulseSpeed: 2.6f,
                pulseAmp: 0.16f,
                scanStrength: 0.08f,
                scanSpeed: 0.45f,
                alpha: 0.78f);

            Mesh discMesh = BuildHorizontalQuadMesh("HangarForgeCrucibleMagmaGlowQuad");
            _runtimeMeshes.Add(discMesh);

            _crucibleMagmaGlowGo = new GameObject("VFX_ForgeCrucibleMagmaGlow");
            _crucibleMagmaGlowGo.transform.SetParent(_vfxRoot.transform, false);
            _crucibleMagmaGlowGo.transform.position = new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.045f, _forgeCenterXZ.y);
            float span = _poolRadius * 2.12f;
            _crucibleMagmaGlowGo.transform.localScale = new Vector3(span, 1f, span);

            var mf = _crucibleMagmaGlowGo.AddComponent<MeshFilter>();
            mf.sharedMesh = discMesh;
            var mr = _crucibleMagmaGlowGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _crucibleGlowMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Halo suave aditivo ao longo da coluna de metal fundido descendo do bico
            Material streamHaloMat = CreateFireParticleMaterial(
                "Hangar_ForgeStreamCoreGlow_Mat",
                EmberGlowTexPath,
                gridCols: 1,
                gridRows: 1,
                tint: new Color(1.45f, 0.62f, 0.14f, 0.36f),
                intensity: 1.35f,
                coreBoost: 0.55f,
                flickerStrength: 0.14f,
                flickerSpeed: 10f,
                softFade: 0.42f);

            float streamHeight = Mathf.Max(1.2f, _spoutTopY - _poolSurfaceY);
            var haloPs = CreateParticleSystem("VFX_ForgeStreamCoreGlow", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + streamHeight * 0.50f, _forgeCenterXZ.y));
            var hm = haloPs.main;
            hm.duration = 4f;
            hm.loop = true;
            hm.prewarm = true;
            hm.simulationSpace = ParticleSystemSimulationSpace.World;
            hm.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.45f);
            hm.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            hm.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.92f);
            hm.startColor = new Color(1.00f, 0.62f, 0.20f, 0.34f);
            hm.gravityModifier = 0.06f;
            hm.maxParticles = 24;

            var hem = haloPs.emission;
            hem.rateOverTime = 9f;

            var hsh = haloPs.shape;
            hsh.shapeType = ParticleSystemShapeType.ConeVolume;
            hsh.radius = 0.18f;
            hsh.scale = new Vector3(1f, 1f, streamHeight * 0.82f);
            hsh.rotation = new Vector3(90f, 0f, 0f);

            var hcol = haloPs.colorOverLifetime;
            hcol.enabled = true;
            var hg = new Gradient();
            hg.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.85f, 0.48f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.48f, 0.10f), 0.65f),
                    new GradientColorKey(new Color(0.90f, 0.20f, 0.04f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.42f, 0.25f),
                    new GradientAlphaKey(0.32f, 0.72f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            hcol.color = hg;

            ConfigureRenderer(haloPs, streamHaloMat, ParticleSystemRenderMode.Billboard);
            PlayIfRuntime(haloPs);
        }

        // =========================================================================
        // 3. FILETES DELICADOS DE VAPOR TÉRMICO & FUMAÇA TRANSLÚCIDA (ZERO BLOCOS!)
        // =========================================================================
        private void BuildSmokePlumeLayers()
        {
            Material smokeMat = CreateSmokeMaterial(
                "Hangar_ForgeSmokePlume_Mat",
                SmokeSheetTexPath,
                gridCols: 4,
                gridRows: 4,
                underGlowStrength: 0.78f,
                opacity: 0.34f,
                glowFadeHeight: 3.4f);

            Material hotWispMat = CreateSmokeMaterial(
                "Hangar_ForgeHotWisp_Mat",
                SteamWispTexPath,
                gridCols: 1,
                gridRows: 1,
                underGlowStrength: 1.08f,
                opacity: 0.32f,
                glowFadeHeight: 2.8f);

            // Camada 1: Fumaça vulcânica delicada subindo pela borda externa do cadinho sem tapar a lava
            var plumePs = CreateParticleSystem("VFX_ForgeSmokePlume", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.28f, _forgeCenterXZ.y));
            var m = plumePs.main;
            m.duration = 6f;
            m.loop = true;
            m.prewarm = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(3.0f, 4.8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.68f, 1.25f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.56f, 0.98f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.58f, 0.60f, 0.66f, 0.42f),
                new Color(0.76f, 0.74f, 0.76f, 0.54f));
            m.gravityModifier = -0.05f;
            m.maxParticles = 36;

            var em = plumePs.emission;
            em.rateOverTime = 5.5f;

            var sh = plumePs.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = _poolRadius * 0.74f;
            sh.radiusThickness = 0.55f; // concentra suavemente na borda do cadinho, mantendo o jato central nítido!
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var vel = plumePs.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.14f, 0.14f);
            vel.y = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.14f, 0.14f);

            var col = plumePs.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.95f, 0.76f, 0.62f), 0.00f),
                    new GradientColorKey(new Color(0.58f, 0.60f, 0.68f), 0.40f),
                    new GradientColorKey(new Color(0.32f, 0.36f, 0.44f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.42f, 0.18f),
                    new GradientAlphaKey(0.28f, 0.60f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            col.color = g;

            var sol = plumePs.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.52f),
                new Keyframe(0.48f, 1.00f),
                new Keyframe(1.0f, 1.34f)));

            var rot = plumePs.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.38f, 0.38f);

            var noise = plumePs.noise;
            noise.enabled = true;
            noise.strength = 0.38f;
            noise.frequency = 0.42f;
            noise.scrollSpeed = 0.48f;
            noise.damping = true;
            noise.octaveCount = 2;

            ConfigureFlipbook(plumePs, 4, 4, playSequential: true);
            ConfigureRenderer(plumePs, smokeMat, ParticleSystemRenderMode.Billboard);
            PlayIfRuntime(plumePs);

            // Camada 2: Filetes sedosos de vapor quente usando textura radial dedicada (1×1, alpha=0 na borda)
            var wispPs = CreateParticleSystem("VFX_ForgeHotWispSmoke", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.32f, _forgeCenterXZ.y));
            var wm = wispPs.main;
            wm.duration = 4f;
            wm.loop = true;
            wm.prewarm = true;
            wm.simulationSpace = ParticleSystemSimulationSpace.World;
            wm.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.9f);
            wm.startSpeed = new ParticleSystem.MinMaxCurve(0.85f, 1.55f);
            wm.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.64f);
            wm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            wm.startColor = new Color(0.92f, 0.80f, 0.70f, 0.42f);
            wm.gravityModifier = -0.07f;
            wm.maxParticles = 32;

            var wem = wispPs.emission;
            wem.rateOverTime = 8.5f;

            var wsh = wispPs.shape;
            wsh.shapeType = ParticleSystemShapeType.ConeVolume;
            wsh.radius = 0.36f;
            wsh.radiusThickness = 0.42f;
            wsh.scale = new Vector3(1f, 1f, Mathf.Max(1.0f, (_spoutTopY - _poolSurfaceY) * 0.72f));
            wsh.position = new Vector3(0f, (_spoutTopY - _poolSurfaceY) * 0.38f, 0f);
            wsh.rotation = new Vector3(-90f, 0f, 0f);

            var wcol = wispPs.colorOverLifetime;
            wcol.enabled = true;
            var wg = new Gradient();
            wg.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.78f, 0.56f), 0.00f),
                    new GradientColorKey(new Color(0.66f, 0.66f, 0.72f), 0.55f),
                    new GradientColorKey(new Color(0.36f, 0.40f, 0.48f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.38f, 0.22f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            wcol.color = wg;

            var wsol = wispPs.sizeOverLifetime;
            wsol.enabled = true;
            wsol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.55f),
                new Keyframe(1.0f, 1.38f)));

            var wrot = wispPs.rotationOverLifetime;
            wrot.enabled = true;
            wrot.z = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);

            var wnoise = wispPs.noise;
            wnoise.enabled = true;
            wnoise.strength = 0.48f;
            wnoise.frequency = 0.65f;
            wnoise.scrollSpeed = 0.72f;

            ConfigureRenderer(wispPs, hotWispMat, ParticleSystemRenderMode.Billboard);
            PlayIfRuntime(wispPs);
        }

        // =========================================================================
        // 4. PINGOS DE FOGO (GOTAS DE LAVA ESCORRENDO DO BICO & SALTANDO DO IMPACTO)
        // =========================================================================
        private void BuildMoltenFireDropletLayers()
        {
            Material dropletMat = CreateFireParticleMaterial(
                "Hangar_ForgeMoltenDroplet_Mat",
                MoltenDropletTexPath,
                gridCols: 1,
                gridRows: 1,
                tint: new Color(1.85f, 1.15f, 0.55f, 1f),
                intensity: 2.35f,
                coreBoost: 1.45f,
                flickerStrength: 0.16f,
                flickerSpeed: 14f,
                softFade: 0.22f);

            float fallHeight = Mathf.Max(1.6f, _spoutTopY - _poolSurfaceY - 0.12f);
            float approxFallTime = Mathf.Sqrt(2f * fallHeight / (9.81f * 1.12f));

            var nozzlePs = CreateParticleSystem("VFX_ForgeNozzleDrips", new Vector3(_forgeCenterXZ.x, _spoutTopY - 0.08f, _forgeCenterXZ.y));
            var nm = nozzlePs.main;
            nm.duration = 4f;
            nm.loop = true;
            nm.prewarm = true;
            nm.simulationSpace = ParticleSystemSimulationSpace.World;
            nm.startLifetime = new ParticleSystem.MinMaxCurve(approxFallTime * 0.84f, approxFallTime * 1.02f);
            nm.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            nm.startSize = new ParticleSystem.MinMaxCurve(0.085f, 0.165f);
            nm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.92f, 0.68f, 1f),
                new Color(1.00f, 0.62f, 0.18f, 1f));
            nm.gravityModifier = 1.12f;
            nm.maxParticles = 48;

            var nem = nozzlePs.emission;
            nem.rateOverTime = 16f;

            var nsh = nozzlePs.shape;
            nsh.shapeType = ParticleSystemShapeType.Donut;
            nsh.radius = 0.27f;
            nsh.donutRadius = 0.06f;
            nsh.rotation = new Vector3(90f, 0f, 0f);

            var nvel = nozzlePs.velocityOverLifetime;
            nvel.enabled = true;
            nvel.radial = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);

            var ncol = nozzlePs.colorOverLifetime;
            ncol.enabled = true;
            var ng = new Gradient();
            ng.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.80f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.58f, 0.14f), 0.65f),
                    new GradientColorKey(new Color(0.95f, 0.24f, 0.04f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(1.00f, 0.08f),
                    new GradientAlphaKey(1.00f, 0.88f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            ncol.color = ng;

            ConfigureRenderer(nozzlePs, dropletMat, ParticleSystemRenderMode.Stretch, lengthScale: 1.45f, velocityScale: 0.11f);
            PlayIfRuntime(nozzlePs);

            var splashPs = CreateParticleSystem("VFX_ForgeSplashDroplets", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.08f, _forgeCenterXZ.y));
            _splashDropletsPs = splashPs;
            var sm = splashPs.main;
            sm.duration = 4f;
            sm.loop = true;
            sm.prewarm = true;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.88f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 4.1f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.075f, 0.155f);
            sm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.95f, 0.72f, 1f),
                new Color(1.00f, 0.55f, 0.12f, 1f));
            sm.gravityModifier = 1.48f;
            sm.maxParticles = 96;

            var sem = splashPs.emission;
            sem.rateOverTime = 22f;

            var ssh = splashPs.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 44f;
            ssh.radius = 0.36f;
            ssh.radiusThickness = 0.65f;
            ssh.rotation = new Vector3(-90f, 0f, 0f);

            var scol = splashPs.colorOverLifetime;
            scol.enabled = true;
            var sg = new Gradient();
            sg.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.98f, 0.82f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.58f, 0.12f), 0.45f),
                    new GradientColorKey(new Color(0.88f, 0.16f, 0.03f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0.00f),
                    new GradientAlphaKey(1.00f, 0.62f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            scol.color = sg;

            var ssol = splashPs.sizeOverLifetime;
            ssol.enabled = true;
            ssol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.85f),
                new Keyframe(0.35f, 1.05f),
                new Keyframe(1.0f, 0.25f)));

            ConfigureRenderer(splashPs, dropletMat, ParticleSystemRenderMode.Stretch, lengthScale: 1.35f, velocityScale: 0.13f);
            PlayIfRuntime(splashPs);
        }

        // =========================================================================
        // 5. COROAS DE RESPINGO LÍQUIDO NO IMPACTO DA LAVA
        // =========================================================================
        private void BuildSplashCrownLayer()
        {
            Material crownMat = CreateFireParticleMaterial(
                "Hangar_ForgeSplashCrown_Mat",
                SplashCrownTexPath,
                gridCols: 1,
                gridRows: 1,
                tint: new Color(1.70f, 0.98f, 0.40f, 1f),
                intensity: 2.05f,
                coreBoost: 1.25f,
                flickerStrength: 0.12f,
                flickerSpeed: 18f,
                softFade: 0.25f);

            var crownPs = CreateParticleSystem("VFX_ForgeSplashCrowns", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.12f, _forgeCenterXZ.y));
            _splashCrownsPs = crownPs;
            var m = crownPs.main;
            m.duration = 4f;
            m.loop = true;
            m.prewarm = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.46f, 0.84f);
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            m.startColor = new Color(1.00f, 0.86f, 0.58f, 0.88f);
            m.maxParticles = 24;

            var em = crownPs.emission;
            em.rateOverTime = 7.5f;

            var sh = crownPs.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.26f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var col = crownPs.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.78f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.52f, 0.12f), 0.55f),
                    new GradientColorKey(new Color(0.85f, 0.16f, 0.03f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.90f, 0.18f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            col.color = g;

            var sol = crownPs.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.42f),
                new Keyframe(0.32f, 1.12f),
                new Keyframe(1.0f, 0.78f)));

            ConfigureRenderer(crownPs, crownMat, ParticleSystemRenderMode.VerticalBillboard);
            PlayIfRuntime(crownPs);
        }

        // =========================================================================
        // 6. FAÍSCAS METÁLICAS VELOZES & BRASAS SUAVES FLUTUANTES
        // =========================================================================
        private void BuildEmberSparkAndCinderLayers()
        {
            Material sparkMat = CreateFireParticleMaterial(
                "Hangar_ForgeEmberSparks_Mat",
                EmberSparkSheetTexPath,
                gridCols: 2,
                gridRows: 2,
                tint: new Color(2.00f, 1.20f, 0.48f, 1f),
                intensity: 2.65f,
                coreBoost: 1.55f,
                flickerStrength: 0.34f,
                flickerSpeed: 22f,
                softFade: 0.16f);

            Material cinderMat = CreateFireParticleMaterial(
                "Hangar_ForgeFloatingCinders_Mat",
                EmberGlowTexPath,
                gridCols: 1,
                gridRows: 1,
                tint: new Color(2.10f, 1.15f, 0.38f, 1f),
                intensity: 2.35f,
                coreBoost: 1.35f,
                flickerStrength: 0.28f,
                flickerSpeed: 12f,
                softFade: 0.20f);

            // Faíscas velozes de fornalha/solda jorrando do cadinho
            var sparkPs = CreateParticleSystem("VFX_ForgeEmberSparks", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.12f, _forgeCenterXZ.y));
            _emberSparksPs = sparkPs;
            var sm = sparkPs.main;
            sm.duration = 4f;
            sm.loop = true;
            sm.prewarm = true;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.75f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.042f, 0.105f);
            sm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.94f, 0.72f, 1f),
                new Color(1.00f, 0.56f, 0.12f, 1f));
            sm.gravityModifier = 0.85f;
            sm.maxParticles = 140;

            var sem = sparkPs.emission;
            sem.rateOverTime = 38f;

            var ssh = sparkPs.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 40f;
            ssh.radius = 0.56f;
            ssh.rotation = new Vector3(-90f, 0f, 0f);

            var scol = sparkPs.colorOverLifetime;
            scol.enabled = true;
            var sg = new Gradient();
            sg.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.98f, 0.86f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.60f, 0.14f), 0.50f),
                    new GradientColorKey(new Color(0.92f, 0.18f, 0.03f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(1.00f, 0.00f),
                    new GradientAlphaKey(0.95f, 0.68f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            scol.color = sg;

            var snoise = sparkPs.noise;
            snoise.enabled = true;
            snoise.strength = 0.65f;
            snoise.frequency = 1.6f;
            snoise.scrollSpeed = 1.8f;

            ConfigureFlipbook(sparkPs, 2, 2, playSequential: false);
            ConfigureRenderer(sparkPs, sparkMat, ParticleSystemRenderMode.Stretch, lengthScale: 1.55f, velocityScale: 0.14f);
            PlayIfRuntime(sparkPs);

            // Brasas suaves radiais flutuando lentamente na corrente de ar quente até o teto
            var cinderPs = CreateParticleSystem("VFX_ForgeFloatingCinders", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.20f, _forgeCenterXZ.y));
            var cm = cinderPs.main;
            cm.duration = 6f;
            cm.loop = true;
            cm.prewarm = true;
            cm.simulationSpace = ParticleSystemSimulationSpace.World;
            cm.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 5.8f);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.50f);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.115f);
            cm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            cm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.82f, 0.40f, 0.95f),
                new Color(1.00f, 0.42f, 0.08f, 0.92f));
            cm.gravityModifier = -0.06f;
            cm.maxParticles = 96;

            var cem = cinderPs.emission;
            cem.rateOverTime = 22f;

            var csh = cinderPs.shape;
            csh.shapeType = ParticleSystemShapeType.Circle;
            csh.radius = _poolRadius * 0.95f;
            csh.rotation = new Vector3(-90f, 0f, 0f);

            var ccol = cinderPs.colorOverLifetime;
            ccol.enabled = true;
            var cg = new Gradient();
            cg.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.88f, 0.46f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.46f, 0.08f), 0.58f),
                    new GradientColorKey(new Color(0.68f, 0.12f, 0.02f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(1.00f, 0.14f),
                    new GradientAlphaKey(0.85f, 0.72f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            ccol.color = cg;

            var cnoise = cinderPs.noise;
            cnoise.enabled = true;
            cnoise.strength = 0.70f;
            cnoise.frequency = 0.52f;
            cnoise.scrollSpeed = 0.65f;
            cnoise.octaveCount = 2;

            ConfigureRenderer(cinderPs, cinderMat, ParticleSystemRenderMode.Billboard);
            PlayIfRuntime(cinderPs);
        }

        // =========================================================================
        // 7. LÍNGUAS DE FOGO 4×4 LAMBENDO O BANHO FUNDIDO + DISTORÇÃO TÉRMICA
        // =========================================================================
        private void BuildFlameLickLayer()
        {
            Material flameMat = CreateFireParticleMaterial(
                "Hangar_ForgeFlameLicks_Mat",
                FlameLickSheetTexPath,
                gridCols: 4,
                gridRows: 4,
                tint: new Color(1.60f, 0.92f, 0.36f, 0.90f),
                intensity: 1.80f,
                coreBoost: 1.02f,
                flickerStrength: 0.18f,
                flickerSpeed: 15f,
                softFade: 0.34f);

            var flamePs = CreateParticleSystem("VFX_ForgeFlameLicks", new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.14f, _forgeCenterXZ.y));
            var m = flamePs.main;
            m.duration = 4f;
            m.loop = true;
            m.prewarm = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.98f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.38f, 0.92f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.52f, 0.96f);
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
            m.startColor = new Color(1.00f, 0.88f, 0.62f, 0.84f);
            m.maxParticles = 32;

            var em = flamePs.emission;
            em.rateOverTime = 13f;

            var sh = flamePs.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = _poolRadius * 0.52f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var col = flamePs.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.94f, 0.72f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.56f, 0.14f), 0.52f),
                    new GradientColorKey(new Color(0.85f, 0.18f, 0.03f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.84f, 0.22f),
                    new GradientAlphaKey(0.56f, 0.68f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            col.color = g;

            var sol = flamePs.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.62f),
                new Keyframe(0.45f, 1.06f),
                new Keyframe(1.0f, 0.52f)));

            ConfigureFlipbook(flamePs, 4, 4, playSequential: true, cyclicLoop: true);
            ConfigureRenderer(flamePs, flameMat, ParticleSystemRenderMode.VerticalBillboard);
            PlayIfRuntime(flamePs);
        }

        private void BuildHeatHazeVeil()
        {
            Shader hazeShader = LoadShaderSafe(HeatHazeShaderResourcePath, HeatHazeShaderName);
            if (hazeShader == null) return;

            var hazeMat = new Material(hazeShader) { name = "Hangar_ForgeHeatHaze_Mat" };
            _runtimeMaterials.Add(hazeMat);
            Texture2D hazeNrm = Resources.Load<Texture2D>(HeatHazeNormalTexPath);
            if (hazeNrm != null) hazeMat.SetTexture("_DistortionNormal", hazeNrm);
            hazeMat.SetFloat("_DistortionStrength", 0.010f);
            hazeMat.SetFloat("_ScrollSpeed", 0.88f);
            hazeMat.SetFloat("_Alpha", 0.62f);

            float height = Mathf.Max(2.6f, (_spoutTopY - _poolSurfaceY) + 0.55f);
            Mesh veilMesh = BuildOpenCylinderMesh("HangarForgeHeatHazeCylinder", radiusBottom: _poolRadius * 1.02f, radiusTop: _poolRadius * 0.78f, height: height, segments: 24, fadeEndsAlpha: false);
            _runtimeMeshes.Add(veilMesh);

            var go = new GameObject("VFX_ForgeHeatHaze");
            go.transform.SetParent(_vfxRoot.transform, false);
            go.transform.position = new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 0.05f, _forgeCenterXZ.y);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = veilMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = hazeMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // =========================================================================
        // 8. ANEL HOLOGRÁFICO CIANO DE BLUEPRINTS ACIMA DO CONSOLE DA FORJA
        // =========================================================================
        private void BuildConsoleHoloBlueprintRing()
        {
            _consoleHoloRoot = new GameObject("VFX_ForgeConsoleHoloRoot");
            _consoleHoloRoot.transform.SetParent(_vfxRoot.transform, false);
            _consoleHoloRoot.transform.position = _consoleTopWorldPos;

            Mesh ringQuad = BuildVerticalFacingQuadMesh("HangarForgeHoloRingQuad");
            _runtimeMeshes.Add(ringQuad);

            // Anel astrolábio externo ciano (rotação anti-horária)
            _holoOuterMaterial = CreateHoloRingMaterial(
                "Hangar_ForgeConsoleHoloOuter_Mat",
                HoloBlueprintRingTexPath,
                tint: new Color(0.24f, 1.32f, 1.72f, 0.90f),
                intensity: 1.30f,
                rotateSpeed: 0.34f,
                pulseSpeed: 2.1f,
                pulseAmp: 0.14f,
                scanStrength: 0.32f,
                scanSpeed: 0.62f,
                alpha: 0.84f);

            var outerGo = new GameObject("VFX_ForgeConsoleHoloRingOuter");
            outerGo.transform.SetParent(_consoleHoloRoot.transform, false);
            outerGo.transform.localPosition = new Vector3(0f, 0.48f, 0f);
            outerGo.transform.localRotation = Quaternion.Euler(82f, -90f, 0f);
            outerGo.transform.localScale = new Vector3(1.18f, 1.18f, 1.18f);
            outerGo.AddComponent<MeshFilter>().sharedMesh = ringQuad;
            var outerMr = outerGo.AddComponent<MeshRenderer>();
            outerMr.sharedMaterial = _holoOuterMaterial;
            outerMr.shadowCastingMode = ShadowCastingMode.Off;
            outerMr.receiveShadows = false;
            _consoleHoloOuterRing = outerGo.transform;

            // Anel interno de telemetria contra-rotativo (ciano-aqua com reflexo dourado)
            _holoInnerMaterial = CreateHoloRingMaterial(
                "Hangar_ForgeConsoleHoloInner_Mat",
                HoloBlueprintRingTexPath,
                tint: new Color(0.45f, 1.48f, 1.58f, 0.78f),
                intensity: 1.45f,
                rotateSpeed: -0.62f,
                pulseSpeed: 3.1f,
                pulseAmp: 0.16f,
                scanStrength: 0.38f,
                scanSpeed: 0.92f,
                alpha: 0.72f);

            var innerGo = new GameObject("VFX_ForgeConsoleHoloRingInner");
            innerGo.transform.SetParent(_consoleHoloRoot.transform, false);
            innerGo.transform.localPosition = new Vector3(0f, 0.59f, 0f);
            innerGo.transform.localRotation = Quaternion.Euler(85f, -90f, 0f);
            innerGo.transform.localScale = new Vector3(0.68f, 0.68f, 0.68f);
            innerGo.AddComponent<MeshFilter>().sharedMesh = ringQuad;
            var innerMr = innerGo.AddComponent<MeshRenderer>();
            innerMr.sharedMaterial = _holoInnerMaterial;
            innerMr.shadowCastingMode = ShadowCastingMode.Off;
            innerMr.receiveShadows = false;
            _consoleHoloInnerRing = innerGo.transform;

            // Cone sutil de projeção holográfica subindo do console até o anel (fade suave nas extremidades)
            Material beamMat = CreateFireParticleMaterial(
                "Hangar_ForgeConsoleHoloBeam_Mat",
                EmberGlowTexPath,
                gridCols: 1,
                gridRows: 1,
                tint: new Color(0.20f, 0.95f, 1.25f, 0.22f),
                intensity: 1.05f,
                coreBoost: 0.20f,
                flickerStrength: 0.08f,
                flickerSpeed: 6f,
                softFade: 0.25f);
            if (beamMat.HasProperty("_EdgeGuardStrength"))
                beamMat.SetFloat("_EdgeGuardStrength", 0.0f);

            Mesh coneMesh = BuildOpenCylinderMesh("HangarForgeHoloBeamCone", radiusBottom: 0.16f, radiusTop: 0.48f, height: 0.46f, segments: 24, fadeEndsAlpha: true);
            _runtimeMeshes.Add(coneMesh);
            var beamGo = new GameObject("VFX_ForgeConsoleHoloBeam");
            beamGo.transform.SetParent(_consoleHoloRoot.transform, false);
            beamGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            beamGo.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            var beamMr = beamGo.AddComponent<MeshRenderer>();
            beamMr.sharedMaterial = beamMat;
            beamMr.shadowCastingMode = ShadowCastingMode.Off;
            beamMr.receiveShadows = false;

            // Micro-partículas holográficas ciano flutuando suavemente através do anel de blueprint
            Material holoMoteMat = CreateFireParticleMaterial(
                "Hangar_ForgeConsoleHoloMotes_Mat",
                EmberGlowTexPath,
                gridCols: 1,
                gridRows: 1,
                tint: new Color(0.32f, 1.55f, 1.90f, 0.92f),
                intensity: 1.95f,
                coreBoost: 1.10f,
                flickerStrength: 0.22f,
                flickerSpeed: 11f,
                softFade: 0.15f);

            var motesPs = CreateParticleSystem("VFX_ForgeConsoleHoloMotes", _consoleTopWorldPos + new Vector3(0f, 0.24f, 0f));
            _holoMotesPs = motesPs;
            var mm = motesPs.main;
            mm.duration = 5f;
            mm.loop = true;
            mm.prewarm = true;
            mm.simulationSpace = ParticleSystemSimulationSpace.World;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.028f, 0.068f);
            mm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.42f, 0.95f, 1.00f, 0.90f),
                new Color(0.78f, 0.98f, 1.00f, 0.85f));
            mm.gravityModifier = -0.02f;
            mm.maxParticles = 40;

            var mem = motesPs.emission;
            mem.rateOverTime = 11f;

            var msh = motesPs.shape;
            msh.shapeType = ParticleSystemShapeType.Circle;
            msh.radius = 0.46f;
            msh.rotation = new Vector3(-90f, 0f, 0f);

            var mcol = motesPs.colorOverLifetime;
            mcol.enabled = true;
            var mg = new Gradient();
            mg.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.32f, 0.92f, 1.00f), 0.00f),
                    new GradientColorKey(new Color(0.80f, 0.98f, 1.00f), 0.50f),
                    new GradientColorKey(new Color(0.18f, 0.72f, 1.00f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.85f, 0.22f),
                    new GradientAlphaKey(0.62f, 0.72f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            mcol.color = mg;

            var mnoise = motesPs.noise;
            mnoise.enabled = true;
            mnoise.strength = 0.14f;
            mnoise.frequency = 0.85f;
            mnoise.scrollSpeed = 0.55f;

            ConfigureRenderer(motesPs, holoMoteMat, ParticleSystemRenderMode.Billboard);
            PlayIfRuntime(motesPs);

            // Luz ciano sutil iluminando o console e o anel de blueprints
            var lightGo = new GameObject("L_ForgeConsoleHoloLight");
            lightGo.transform.SetParent(_consoleHoloRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.58f, 0f);
            _consoleHoloLight = lightGo.AddComponent<Light>();
            _consoleHoloLight.type = LightType.Point;
            _consoleHoloLight.color = new Color(0.24f, 0.88f, 1.00f);
            _consoleHoloLight.intensity = _holoBaseIntensity;
            _consoleHoloLight.range = 3.4f;
            _consoleHoloLight.shadows = LightShadows.None;
        }

        // =========================================================================
        // 9. ÁUDIO AMBIENTE 3D ESPACIAL DA FORNALHA FUNDIDA
        // =========================================================================
        private void BuildSpatialLavaAudio()
        {
            AudioClip clip = Resources.Load<AudioClip>(LavaLoopAudioPath);
            if (clip == null) return;

            var go = new GameObject("SFX_ForgeLavaAmbience");
            go.transform.SetParent(_vfxRoot.transform, false);
            go.transform.position = new Vector3(_forgeCenterXZ.x, _poolSurfaceY + 1.1f, _forgeCenterXZ.y);

            _lavaAudioSource = go.AddComponent<AudioSource>();
            GameSettingsManager.RegisterAmbientSource(_lavaAudioSource);
            _lavaAudioSource.clip = clip;
            _lavaAudioSource.loop = true;
            _lavaAudioSource.playOnAwake = false;
            _lavaAudioSource.spatialBlend = 0.88f;
            _lavaAudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            _lavaAudioSource.minDistance = 2.6f;
            _lavaAudioSource.maxDistance = 22.0f;
            _lavaAudioSource.volume = 0.42f * GameSettingsManager.AmbientVolume;
            if (Application.isPlaying)
                _lavaAudioSource.Play();
        }

        // =========================================================================
        // HELPERS DE MALHAS, MATERIAIS BLINDADOS (ZERO QUADRADOS OPACOS) & PARTÍCULAS
        // =========================================================================
        private static Mesh BuildHorizontalQuadMesh(string meshName)
        {
            var mesh = new Mesh { name = meshName };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildVerticalFacingQuadMesh(string meshName)
        {
            var mesh = new Mesh { name = meshName };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildOpenCylinderMesh(string meshName, float radiusBottom, float radiusTop, float height, int segments, bool fadeEndsAlpha)
        {
            var mesh = new Mesh { name = meshName };
            int ringVerts = segments + 1;
            int rows = fadeEndsAlpha ? 3 : 2;
            var verts = new Vector3[ringVerts * rows];
            var norms = new Vector3[ringVerts * rows];
            var uvs = new Vector2[ringVerts * rows];
            var colors = new Color[ringVerts * rows];
            var tris = new int[segments * (rows - 1) * 6];

            for (int r = 0; r < rows; r++)
            {
                float v = rows == 2 ? r : (r == 0 ? 0f : (r == 1 ? 0.32f : 1f));
                float rad = Mathf.Lerp(radiusBottom, radiusTop, v);
                float y = height * v;
                float a = !fadeEndsAlpha ? 1f : (r == 1 ? 0.72f : 0f);
                for (int i = 0; i <= segments; i++)
                {
                    float u = i / (float)segments;
                    float ang = u * Mathf.PI * 2f;
                    float cs = Mathf.Cos(ang);
                    float sn = Mathf.Sin(ang);
                    int idx = r * ringVerts + i;
                    verts[idx] = new Vector3(cs * rad, y, sn * rad);
                    norms[idx] = new Vector3(cs, 0f, sn);
                    uvs[idx] = fadeEndsAlpha ? new Vector2(0.5f, 0.5f) : new Vector2(u, v);
                    colors[idx] = new Color(1f, 1f, 1f, a);
                }
            }

            int ti = 0;
            for (int r = 0; r < rows - 1; r++)
            {
                for (int i = 0; i < segments; i++)
                {
                    int b0 = r * ringVerts + i;
                    int b1 = b0 + 1;
                    int t0 = (r + 1) * ringVerts + i;
                    int t1 = t0 + 1;

                    tris[ti++] = b0;
                    tris[ti++] = t0;
                    tris[ti++] = b1;

                    tris[ti++] = b1;
                    tris[ti++] = t0;
                    tris[ti++] = t1;
                }
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Shader LoadShaderSafe(string resourcePath, string shaderName)
        {
            Shader s = Resources.Load<Shader>(resourcePath);
            if (s != null) return s;
            return Shader.Find(shaderName);
        }

        /// <summary>
        /// Gera textura procedural RGBA radial suave com borda estritamente alpha=0 (rede de segurança absoluta
        /// caso qualquer textura de Resources falhe ao carregar — impede 100% quadrados sólidos opacos).
        /// </summary>
        public static Texture2D CreateProceduralSoftRadialTexture(int size = 64)
        {
            int n = Mathf.Clamp(size, 16, 256);
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "HangarForge_ProceduralSoftRadial_Fallback",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[n * n];
            float half = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < n; x++)
                {
                    float nx = (x - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float env = Mathf.Clamp01(1f - Mathf.SmoothStep(0.08f, 0.92f, r));
                    float soft = env * env;
                    byte a = (byte)Mathf.RoundToInt(soft * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private Texture2D EnsureProceduralFallbackTexture()
        {
            if (_proceduralSoftFallbackTex == null)
            {
                _proceduralSoftFallbackTex = CreateProceduralSoftRadialTexture(64);
                _runtimeTextures.Add(_proceduralSoftFallbackTex);
            }
            return _proceduralSoftFallbackTex;
        }

        /// <summary>
        /// Configura completamente um material URP/Particles/Unlit ou Particles/Standard Unlit fallback
        /// com todos os keywords e blend states necessários para transparência/aditivo real (ZERO quadrados opacos!).
        /// </summary>
        public static void ConfigureSafeUrpFallbackMaterial(Material mat, bool additive, Texture2D radialTex)
        {
            if (mat == null) return;
            if (radialTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", radialTex);
                mat.mainTexture = radialTex;
            }
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            if (additive)
            {
                mat.EnableKeyword("_BLENDMODE_ADD");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            else
            {
                mat.DisableKeyword("_BLENDMODE_ADD");
            }
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = additive ? 3030 : 3020;
        }

        private Material CreateSmokeMaterial(
            string matName,
            string textureResourcePath,
            int gridCols,
            int gridRows,
            float underGlowStrength,
            float opacity,
            float glowFadeHeight)
        {
            Shader custom = LoadShaderSafe(SmokeShaderResourcePath, SmokeShaderName);
            bool usedFallback = custom == null;
            Shader s = custom
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
            var mat = new Material(s) { name = matName };
            _runtimeMaterials.Add(mat);

            Texture2D tex = Resources.Load<Texture2D>(textureResourcePath) ?? EnsureProceduralFallbackTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;

            if (usedFallback)
            {
                ConfigureSafeUrpFallbackMaterial(mat, additive: false, tex);
                return mat;
            }

            if (mat.HasProperty("_FlipbookGrid")) mat.SetVector("_FlipbookGrid", new Vector4(gridCols, gridRows, 0f, 0f));
            if (mat.HasProperty("_ForgeCenterXZ")) mat.SetVector("_ForgeCenterXZ", new Vector4(_forgeCenterXZ.x, _forgeCenterXZ.y, 0f, 0f));
            if (mat.HasProperty("_PoolSurfaceY")) mat.SetFloat("_PoolSurfaceY", _poolSurfaceY);
            if (mat.HasProperty("_GlowFadeHeight")) mat.SetFloat("_GlowFadeHeight", glowFadeHeight);
            if (mat.HasProperty("_GlowRadius")) mat.SetFloat("_GlowRadius", _poolRadius * 2.15f);
            if (mat.HasProperty("_GlowStrength")) mat.SetFloat("_GlowStrength", underGlowStrength);
            if (mat.HasProperty("_Opacity")) mat.SetFloat("_Opacity", opacity);
            return mat;
        }

        private Material CreateFireParticleMaterial(
            string matName,
            string textureResourcePath,
            int gridCols,
            int gridRows,
            Color tint,
            float intensity,
            float coreBoost,
            float flickerStrength,
            float flickerSpeed,
            float softFade)
        {
            Shader custom = LoadShaderSafe(FireParticleShaderResourcePath, FireParticleShaderName);
            bool usedFallback = custom == null;
            Shader s = custom
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
            var mat = new Material(s) { name = matName };
            _runtimeMaterials.Add(mat);

            Texture2D tex = Resources.Load<Texture2D>(textureResourcePath) ?? EnsureProceduralFallbackTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;

            if (usedFallback)
            {
                ConfigureSafeUrpFallbackMaterial(mat, additive: true, tex);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                return mat;
            }

            if (mat.HasProperty("_FlipbookGrid")) mat.SetVector("_FlipbookGrid", new Vector4(gridCols, gridRows, 0f, 0f));
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
            if (mat.HasProperty("_CoreBoost")) mat.SetFloat("_CoreBoost", coreBoost);
            if (mat.HasProperty("_FlickerStrength")) mat.SetFloat("_FlickerStrength", flickerStrength);
            if (mat.HasProperty("_FlickerSpeed")) mat.SetFloat("_FlickerSpeed", flickerSpeed);
            if (mat.HasProperty("_SoftParticleFade")) mat.SetFloat("_SoftParticleFade", softFade);
            return mat;
        }

        private Material CreateHoloRingMaterial(
            string matName,
            string textureResourcePath,
            Color tint,
            float intensity,
            float rotateSpeed,
            float pulseSpeed,
            float pulseAmp,
            float scanStrength,
            float scanSpeed,
            float alpha)
        {
            Shader custom = LoadShaderSafe(HoloRingShaderResourcePath, HoloRingShaderName)
                         ?? LoadShaderSafe(FireParticleShaderResourcePath, FireParticleShaderName);
            bool usedFallback = custom == null;
            Shader s = custom
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
            var mat = new Material(s) { name = matName };
            _runtimeMaterials.Add(mat);

            Texture2D tex = Resources.Load<Texture2D>(textureResourcePath) ?? EnsureProceduralFallbackTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;

            if (usedFallback)
            {
                ConfigureSafeUrpFallbackMaterial(mat, additive: true, tex);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                return mat;
            }

            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
            if (mat.HasProperty("_RotateSpeed")) mat.SetFloat("_RotateSpeed", rotateSpeed);
            if (mat.HasProperty("_PulseSpeed")) mat.SetFloat("_PulseSpeed", pulseSpeed);
            if (mat.HasProperty("_PulseAmp")) mat.SetFloat("_PulseAmp", pulseAmp);
            if (mat.HasProperty("_ScanStrength")) mat.SetFloat("_ScanStrength", scanStrength);
            if (mat.HasProperty("_ScanSpeed")) mat.SetFloat("_ScanSpeed", scanSpeed);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
            return mat;
        }

        private ParticleSystem CreateParticleSystem(string goName, Vector3 worldPos)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(_vfxRoot.transform, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            _particleSystems.Add(ps);
            return ps;
        }

        private static void ConfigureFlipbook(ParticleSystem ps, int cols, int rows, bool playSequential, bool cyclicLoop = false)
        {
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = cols;
            tsa.numTilesY = rows;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            if (playSequential)
            {
                tsa.cycleCount = 1;
                if (cyclicLoop)
                {
                    tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
                    tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.999f));
                }
                else
                {
                    tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.08f);
                    tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.91f));
                }
            }
            else
            {
                tsa.cycleCount = 1;
                tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
                tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            }
        }

        private static void ConfigureRenderer(
            ParticleSystem ps,
            Material mat,
            ParticleSystemRenderMode mode,
            float lengthScale = 1f,
            float velocityScale = 0f)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r == null) return;
            r.renderMode = mode;
            r.alignment = ParticleSystemRenderSpace.View;
            if (mode == ParticleSystemRenderMode.Stretch)
            {
                r.lengthScale = lengthScale;
                r.velocityScale = velocityScale;
            }
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private static void PlayIfRuntime(ParticleSystem ps)
        {
            if (ps != null && Application.isPlaying)
                ps.Play(true);
        }
    }
}
