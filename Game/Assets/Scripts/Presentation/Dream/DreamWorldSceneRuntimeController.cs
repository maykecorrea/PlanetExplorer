using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.Loading;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Loading;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>
    /// Scene_DreamWorld: constrói o Mundo dos Sonhos procedural (~500×500 m), traz o Portador (com Koor e o pet),
    /// roda o relógio do sono e acorda de volta para a cena/pose exatas. Sem menus, sem pausa, sem save.
    /// </summary>
    public sealed partial class DreamWorldSceneRuntimeController : MonoBehaviour
    {
        [Header("Sem sonho ativo (abrir a cena direto / capturas)")]
        public DreamTier DebugTier = DreamTier.Errante;
        public int DebugCrystals = 1;

        public const string ValeriusModelResourcePath = "Models/Characters/Legendaries/Legendary_02_ValeriusKorr";
        public const float WalkSpeed = TerraNovaLocomotionRules.UnifiedHeroMoveSpeedMetersPerSec, SprintSpeed = TerraNovaLocomotionRules.UnifiedHeroMoveSpeedMetersPerSec * TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier, Gravity = 24f, HeroMaxHp = 200f;
        public float EffectiveWalkSpeed => WalkSpeed * (_session != null ? _session.HeroMovementSpeedMultiplier : 1f);
        public float EffectiveSprintSpeed => SprintSpeed * (_session != null ? _session.HeroMovementSpeedMultiplier : 1f);
        private const int IgnoreRaycastLayer = 2;

        public DreamWorld World { get; private set; }
        public DreamTier Tier { get; private set; }
        public int Crystals { get; private set; }
        public float SleepTotal { get; private set; }
        public float SleepRemaining { get; private set; }
        public Transform Hero => _hero;
        public Transform Partner => _partner;
        public Camera Cam => _cam;
        public DreamHud Hud => _hud;
        public bool Initialized { get; private set; }
        /// <summary>Mundo montado e atores prontos (a montagem orçada leva vários frames em Play).</summary>
        public bool Ready { get; private set; }
        public int LastVisualGuardFailures { get; private set; }
        public int CurrentBasicComboStep => _dreamBasicComboStep;
        public bool IsBeamingToMotherShip => _beamToMotherShipStarted || (_dreamMinimap != null && _dreamMinimap.IsBeamingToShip);
        /// <summary>Orçamento de montagem por frame em Play (o vídeo/nebulosa do loading continua fluido).</summary>
        public const double BuildBudgetMs = 4.0;
        public static string LastBuildReport { get; private set; } = "";
        private float _buildFrameWorstMs, _buildStartedAt; private int _buildFrames;
        private Light _rimLight, _fillLight;
        private Light _partnerRim, _partnerFill, _petRim, _petFill; // só quando o perfil pede (Pesadelo)
        private DreamPalette _pal;

        private GameSession _session;
        private Transform _hero, _partner;
        private HeroAnimationController _heroAnim, _partnerAnim;
        private float _heroFoot, _partnerFoot;
        private PetCompanionController _pet;
        private Camera _cam;
        private DreamHud _hud;
        private DreamNightmare _nightmare;
        private Volume _volume;
        private VolumeProfile _profile;
        private Vignette _vignette;

        private float _vy, _camYaw, _camPitch = 16f, _camDist = 7.5f, _lucidExtended, _heroHp = HeroMaxHp, _deathT = -1f, _talkT = -1f;
        private bool _grounded, _waking, _revealing;
        private bool _beamToMotherShipStarted;
        private float _revealK;
        private Vector3 _lastSafe, _prevHeroPos;
        private float _safeTimer;
        private float _voidFallTimer;
        private Vector3? _pendingFallSafePos;
        private float _partnerVy;
        private bool _partnerGrounded = true;
        private float _partnerStuckTimer;
        private float _partnerSideSign = 1f;
        private Vector3 _partnerLastSafe;
        private const float CompanionRadius = 0.38f;
        private const float CompanionMaxStepUp = 0.95f;
        private const float CompanionMaxSafeDrop = 3.2f;
        private const float CompanionHeroClearance = 0.96f;
        private readonly List<PlanetDiscover.Core.Navigation.SolidBodyCircle> _dreamBodyScratch = new List<PlanetDiscover.Core.Navigation.SolidBodyCircle>(2);
        private const float MapWalkStuckTimeoutSeconds = 1.25f;
        private const float MapWalkMinProgressMeters = 0.2f;
        private readonly List<NavPoint> _mapWalkPath = new List<NavPoint>(32);
        private int _mapWalkIndex;
        private bool _hasMapWalkTarget;
        private float _mapWalkDestX;
        private float _mapWalkDestZ;
        private float _mapWalkStuckTimer;
        private float _mapWalkLastX;
        private float _mapWalkLastZ;
        private bool _mapWalkProgressInitialized;
        private Transform _pendingTeleport;
        private SurrealTeleporter _talkingTp;
        private readonly List<Renderer> _hiddenBridgeRenderers = new List<Renderer>();
        private readonly List<Collider> _hiddenBridgeColliders = new List<Collider>();
        private bool _pt = true;

        // ------------------------------------------------------------------ ciclo de vida
        private void Awake()
        {
            // segura a tela de loading até o mundo terminar de montar (montagem orçada em vários frames)
            if (Application.isPlaying && !LoadingPreloadDirector.SuppressSceneInitialization) LoadingSceneReadyGate.Hold(this);
        }

        private void Start()
        {
            if (LoadingPreloadDirector.SuppressSceneInitialization) { LoadingSceneReadyGate.Release(this); enabled = false; return; }
            if (Initialized) return;
            _buildStartedAt = Time.realtimeSinceStartup;
            StartCoroutine(BuildAndReport());
        }

        private IEnumerator BuildAndReport()
        {
            var run = DreamBudget.Run(InitializeRoutine(null, null, true, true), BuildBudgetMs);
            while (run.MoveNext()) yield return run.Current;
            LastBuildReport = $"[DreamBuild] orçamento={BuildBudgetMs:0.0}ms/frame {DreamBudget.Last} quadros_em_play={_buildFrames} pior_frame_play={_buildFrameWorstMs:0.0}ms " +
                              $"(1º frame inclui a ativação da cena) segundos={Time.realtimeSinceStartup - _buildStartedAt:0.00} shadersSync={DreamMaterials.SyncShaderLoads} kit={DreamKit.Count}";
            if (World != null) World.Log.Add(LastBuildReport);
            Debug.Log(LastBuildReport);
            LoadingSceneReadyGate.Release(this, LastBuildReport);
        }

        /// <summary>Constrói tudo no mesmo frame. Usado pela captura offscreen (EditMode) e pelos testes.</summary>
        public void Initialize(DreamTier? forceTier, int? forceCrystals, bool spawnActors, bool withHud)
        {
            if (Initialized) return;
            DreamBudget.RunSync(InitializeRoutine(forceTier, forceCrystals, spawnActors, withHud));
            LoadingSceneReadyGate.Release(this);
        }

        private IEnumerator InitializeRoutine(DreamTier? forceTier, int? forceCrystals, bool spawnActors, bool withHud)
        {
            if (Initialized) yield break;
            Initialized = true;
            _pt = LocalizationCatalog.IsPortuguese(LocalizationCatalog.ActiveLanguage);
            if (DreamWorldState.IsDreaming && !forceTier.HasValue)
            {
                Tier = DreamWorldState.Tier; Crystals = DreamWorldState.CrystalsAtSleep;
                _session = DreamWorldDirector.Session ?? KharDunSceneRuntimeController.SharedPhase1Session;
            }
            else
            {
                Tier = forceTier ?? DebugTier; Crystals = forceCrystals ?? DebugCrystals;
                _session = KharDunSceneRuntimeController.SharedPhase1Session;
            }

            yield return DreamWorldBuilder.BuildRoutine(transform, Tier, Crystals, w => World = w);
            _pal = DreamWorldBuilder.Palette;
            DreamWorldBuilder.WireDestinations(World);
            DreamBudget.CurrentStep = "camera/post"; SetupCameraAndPost();
            if (DreamBudget.Over) yield return null;
            DreamBudget.CurrentStep = "lighting"; SetupLighting();
            if (DreamBudget.Over) yield return null;
            DreamBudget.CurrentStep = "tier"; ApplyTierToWorld();
            if (DreamBudget.Over) yield return null;

            SleepTotal = DreamWorldRules.RollSleepSeconds(Random.value);
            SleepRemaining = SleepTotal;

            if (spawnActors)
            {
                // modelos dos atores: LoadAsync antes (o Resources.Load dentro do spawn vira acerto de cache)
                if (!DreamBudget.Synchronous)
                {
                    DreamBudget.CurrentStep = "actor-settings";
                    GameSettingsManager.EnsureLoaded(); // idempotente; tira do frame do spawn do herói
                    yield return null;
                    DreamBudget.CurrentStep = "actor-assets";
                    foreach (var path in new[] { GameSettingsManager.GetHeroModelResourcePath(), ValeriusModelResourcePath, ValeriusKnightIntroDirector.ArmedWeaponPath })
                    {
                        if (string.IsNullOrWhiteSpace(path)) continue;
                        var rq = Resources.LoadAsync<GameObject>(path);
                        while (!rq.isDone) yield return null;
                        if (rq.asset != null) _prefetched.Add(rq.asset);
                    }
                    // clipes de animação (o Koor/herói chamam LoadAllClipsFromResources síncrono: ~1,7 s no 1º uso)
                    DreamBudget.CurrentStep = "actor-clips";
                    var reqs = new List<ResourceRequest>();
                    foreach (var kv in HeroAnimationController.ClipResourceNames)
                        reqs.Add(Resources.LoadAsync<AnimationClip>("Animations/Hero/" + kv.Value));
                    reqs.Add(Resources.LoadAsync<AnimationClip>("Animations/Hero/masculinocorrendo"));
                    reqs.Add(Resources.LoadAsync<AnimationClip>("Animations/Hero/IdleSOLDADOPARADO"));
                    foreach (var rq in reqs)
                    {
                        while (!rq.isDone) yield return null;
                        if (rq.asset != null) _prefetched.Add(rq.asset);
                    }
                    yield return null;
                }
                yield return SpawnActors();
                if (DreamBudget.Over) yield return null;
                CreateActorLights();
            }
            DreamBudget.CurrentStep = "hud";
            if (withHud && Application.isPlaying)
            {
                UguiEventSystemBootstrap.Ensure();
                if (!DreamBudget.Synchronous) yield return null; // t563u: EventSystem/InputModule.OnEnable num frame, HUD no outro
                DreamBudget.CurrentStep = "hud.build";
                _hud = DreamHud.Create(transform);
                if (!DreamBudget.Synchronous) yield return null;
                DreamBudget.CurrentStep = "hud.setup";
                _hud.WakeClicked += () => BeginWake(DreamWakeReason.Button);
                _hud.SetWakeLabel(L(DreamLines.WakeButton));
                var title = Tier == DreamTier.Pesadelo ? DreamLines.HudPesadelo : Tier == DreamTier.Lucido ? DreamLines.HudLucido : DreamLines.HudErrante;
                var tc = Tier == DreamTier.Pesadelo ? new Color(1f, 0.35f, 0.4f) : Tier == DreamTier.Lucido ? new Color(1f, 0.86f, 0.5f) : new Color(0.85f, 0.8f, 1f);
                _hud.SetTier(L(title), tc);
                string hint = L(DreamLines.HudHint);
                if (Tier == DreamTier.Lucido) hint += "  ·  " + L(DreamLines.HudHintLucid);
                if (Tier == DreamTier.Pesadelo) hint += "  ·  " + L(DreamLines.HudHintNightmare);
                _hud.SetHints(hint);
                _hud.SetVignetteTint(Tier == DreamTier.Pesadelo ? new Color(0.22f, 0.03f, 0.04f) : Tier == DreamTier.Lucido ? new Color(0.25f, 0.6f, 0.65f) : new Color(0.45f, 0.4f, 0.8f));
                var arrival = Tier == DreamTier.Pesadelo ? DreamLines.ArrivalNightmare : Tier == DreamTier.Lucido ? DreamLines.ArrivalLucid : DreamLines.Arrival;
                _hud.ShowLine(L(arrival), 5f);
                _hud.SetHpVisible(Tier == DreamTier.Pesadelo);
                if (DreamWorldRules.ShowsNightmareFissures(Crystals) && Tier != DreamTier.Pesadelo) _hud.Toast(L(DreamLines.FissureWhisper), 6f);
                DreamBudget.CurrentStep = "hud.unified";
                EnsureDreamUnifiedHud();
            }
            if (Tier == DreamTier.Pesadelo) _nightmare = new DreamNightmare(World, World.DynamicRoot);

            DreamBudget.CurrentStep = "visual-guard";
            LastVisualGuardFailures = InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "DreamWorld." + Tier);

            DreamWorldState.ForcedAwake += OnForcedAwake;
            if (Application.isPlaying) LoadingPreloadDirector.Ensure()?.RegisterSource(this, CollectPreloadCandidates);
            World.Log.Add($"[Dream] tier={Tier} crystals={Crystals} sleep={SleepTotal:0}s partner={_partner != null} visualGuardFailures={LastVisualGuardFailures}");
            Ready = true;
            Debug.Log(string.Join("\n", World.Log));
        }

        private readonly Transform[] _dreamActorIgnore = new Transform[2];

        private Transform[] RefreshDreamActorIgnore()
        {
            _dreamActorIgnore[0] = _hero;
            _dreamActorIgnore[1] = _partner;
            return _dreamActorIgnore;
        }

        private void OnDisable()
        {
            ClearDreamInputGates();
        }

        private void OnDestroy()
        {
            _dreamOccluderFader.RestoreAll();
            ClearDreamInputGates();
            DreamWorldState.ForcedAwake -= OnForcedAwake;
            LoadingSceneReadyGate.Release(this);
            if (LoadingPreloadDirector.Instance != null) LoadingPreloadDirector.Instance.UnregisterSource(this);
            if (_profile != null) DreamWorldBuilder.Kill(_profile);
            if (_envCube != null)
            {
                if (RenderSettings.customReflectionTexture == _envCube)
                    RenderSettings.customReflectionTexture = null;
                DreamWorldBuilder.Kill(_envCube);
                _envCube = null;
            }
            if (World != null && World.WaterMaterial != null) DreamWorldBuilder.Kill(World.WaterMaterial);
            DreamMaterials.ReleaseAll();
        }

        private void OnForcedAwake()
        {
            // load de save no meio do sonho: o save restaura a cena — só limpamos o estado local e retorno pendente
            _waking = true;
            ClearMapWalkTarget();
            _dreamBasicCombo.Reset();
            _dreamBasicComboStep = 0;
            KharDunSceneRuntimeController.PendingDreamReturn = default;
        }

        private string L(DreamLine l) => DreamLines.T(l, _pt);

        // ------------------------------------------------------------------ montagem
        private void SetupCameraAndPost()
        {
            _cam = Camera.main;
            if (_cam == null)
            {
                var cgo = new GameObject("Main Camera") { tag = "MainCamera" };
                _cam = cgo.AddComponent<Camera>();
                cgo.AddComponent<AudioListener>();
            }
            _cam.clearFlags = CameraClearFlags.Skybox;
            _cam.nearClipPlane = 0.15f; _cam.farClipPlane = PlanetDiscover.Core.World.EndlessHorizonVistaRules.MinFarClipMeters; _cam.fieldOfView = 55f;
            var data = _cam.GetComponent<UniversalAdditionalCameraData>() ?? _cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            data.requiresDepthTexture = true; // névoa em camadas e god rays fazem fade suave pela profundidade
            RealisticWaterSurfaceLibrary.EnsureCameraWaterFeatures(_cam); // refração de Snell e absorção Beer-Lambert nos lagos do sonho

            var p = _pal ?? DreamPalette.For(Tier);
            var vgo = new GameObject("DreamVolume"); vgo.transform.SetParent(transform, false);
            _volume = vgo.AddComponent<Volume>(); _volume.isGlobal = true; _volume.priority = 50;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>(); _profile.name = "DreamProfile";
            var bloom = _profile.Add<Bloom>(true);
            bloom.intensity.Override(p.BloomIntensity * GameSettingsManager.BloomIntensityScale); bloom.threshold.Override(EnchantedLookRules.BloomThresholdMin); bloom.scatter.Override(EnchantedLookRules.BloomScatterMax); bloom.tint.Override(p.BloomTint);
            var tone = _profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var ca = _profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(p.Exposure); ca.contrast.Override(Mathf.Min(p.Contrast, 12f)); ca.saturation.Override(EnchantedLookRules.Saturation(p.Saturation)); ca.colorFilter.Override(p.ColorFilter);
            // tom dividido: sombras na cor-base da fase, luzes no acento complementar (dourado / prata / âmbar)
            var split = _profile.Add<SplitToning>(true);
            split.shadows.Override(Color.Lerp(EnchantedLookRules.SplitNeutral, p.SplitShadows, 0.55f)); split.highlights.Override(Color.Lerp(EnchantedLookRules.SplitNeutral, p.SplitHighlights, 0.55f)); split.balance.Override(-10f);
            var smh = _profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.92f, 0.92f, 0.96f, -0.12f)); smh.midtones.Override(new Vector4(1f, 1f, 1f, 0.02f)); smh.highlights.Override(new Vector4(1f, 1f, 1f, 0f));
            _vignette = _profile.Add<Vignette>(true);
            _vignette.intensity.Override(Mathf.Min(p.Vignette, 0.22f)); _vignette.smoothness.Override(0.5f); _vignette.color.Override(p.VignetteColor);
            var chroma = _profile.Add<ChromaticAberration>(true); chroma.intensity.Override(EnchantedLookRules.ChromaticAberration(p.Chroma));
            _volume.sharedProfile = _profile;
        }

        private void SetupLighting()
        {
            var p = _pal ?? DreamPalette.For(Tier);
            bool night = Tier == DreamTier.Pesadelo;
            World.Sky = DreamMaterials.Sky();
            World.Sky.SetFloat("_Nightmare", night ? 1f : 0f);
            // Pesadelo: poucas rachaduras finas (antes 0.35 com linhas sobrepostas); 6º cristal: aviso discreto
            World.Sky.SetFloat("_Fissures", night ? 0.55f : (DreamWorldRules.ShowsNightmareFissures(Crystals) ? 0.45f : 0f));
            World.Sky.SetColor("_TopColor", p.SkyTop); World.Sky.SetColor("_HorizonColor", p.SkyHorizon); World.Sky.SetColor("_BottomColor", p.SkyBottom);
            World.Sky.SetColor("_NebulaA", p.NebA); World.Sky.SetColor("_NebulaB", p.NebB); World.Sky.SetColor("_MoonColor", p.MoonDisc);
            World.Sky.SetColor("_IrisColor", p.Iris); World.Sky.SetColor("_RingColor", p.Ring); World.Sky.SetColor("_AuroraColor", p.Aurora);
            World.Sky.SetColor("_FissureColor", p.SkyFissure); World.Sky.SetFloat("_NebulaAmount", p.NebulaAmount);
            World.Sky.SetVector("_MoonDir", new Vector4(DreamWorldBuilder.MoonDir.x, DreamWorldBuilder.MoonDir.y, DreamWorldBuilder.MoonDir.z, 0f));
            RenderSettings.skybox = DreamAssetSlots.Sky() ?? World.Sky; // skybox do Mayke (Resources/DreamAssets/Sky/<Fase>|Default), se existir

            var moonDir = DreamWorldBuilder.MoonDir;
            var lgo = new GameObject("DreamMoonLight"); lgo.transform.SetParent(transform, false);
            var moon = lgo.AddComponent<Light>(); moon.type = LightType.Directional;
            lgo.transform.rotation = Quaternion.LookRotation(-moonDir, Vector3.up);
            moon.color = p.MoonLight; moon.intensity = p.MoonIntensity;
            moon.shadows = LightShadows.Soft; moon.shadowStrength = 0.85f;
            World.Moon = moon;
            RenderSettings.sun = moon;

            // probe ambiente (trilight) com meios-tons de verdade: atores e cavidades nunca viram silhueta preta
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.AmbSky; RenderSettings.ambientEquatorColor = p.AmbEquator; RenderSettings.ambientGroundColor = p.AmbGround;
            RenderSettings.ambientIntensity = 1f;
            // reflexo: cubemap gradiente da paleta (o céu procedural é quase preto -> metais/couro dos atores viravam buracos)
            if (_envCube == null) _envCube = MakeEnvCube(p);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = _envCube;
            RenderSettings.reflectionIntensity = 1f;
            Shader.SetGlobalColor("_DreamBounce", p.FogMid * 0.8f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = p.Fog; RenderSettings.fogDensity = p.FogDensity;
            foreach (var l in World.Lights)
            {
                if (l == null) continue;
                l.color = Color.Lerp(l.color, p.RegionTint, p.RegionTintK);
                l.intensity *= p.RegionIntensityK;
            }
            DynamicGI.UpdateEnvironment();

            PlanetDiscover.Presentation.Environment.DynamicCloudAndRainController.EnsureFor(
                this,
                PlanetDiscover.Core.World.ScenarioWeatherPreset.DreamWorld,
                anchorGetter: () => _hero != null ? (_hero.position - Vector3.up * _heroFoot) : Vector3.zero,
                sunLightGetter: () => World != null ? World.Moon : RenderSettings.sun,
                outdoorSkyActiveGetter: () => true,
                standingInWaterGetter: () =>
                {
                    if (World == null || _hero == null || World.MirrorLakeRadius <= 0.1f) return false;
                    Vector3 f = _hero.position - Vector3.up * _heroFoot;
                    float dx = f.x - World.MirrorLakeCenter.x;
                    float dz = f.z - World.MirrorLakeCenter.z;
                    return (dx * dx + dz * dz) <= (World.MirrorLakeRadius * World.MirrorLakeRadius)
                           && Mathf.Abs(f.y - World.MirrorLakeCenter.y) <= 1.35f;
                },
                cloudAltitudeAboveGround: 44f);
        }

        private Cubemap _envCube;
        private readonly List<Object> _prefetched = new List<Object>(); // segura os assets pré-carregados até o spawn

        /// <summary>Cubemap 16² HDR em gradiente (céu ambiente -> névoa do horizonte com o acento do rim -> chão), gerado na CPU (~0,2 ms).</summary>
        public static Cubemap MakeEnvCube(DreamPalette p)
        {
            const int N = 16;
            var cube = new Cubemap(N, TextureFormat.RGBAHalf, true) { name = "DreamEnvCube", hideFlags = HideFlags.DontSave };
            var px = new Color[N * N];
            Color top = p.AmbSky * 2.2f + p.FogHigh * 0.5f, hor = p.FogMid * 1.6f + p.Rim * 0.12f, bot = p.AmbGround * 1.5f + p.FogLow * 0.4f;
            for (int f = 0; f < 6; f++)
            {
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    Vector3 d;
                    switch ((CubemapFace)f)
                    {
                        case CubemapFace.PositiveX: d = new Vector3(1, -v, -u); break;
                        case CubemapFace.NegativeX: d = new Vector3(-1, -v, u); break;
                        case CubemapFace.PositiveY: d = new Vector3(u, 1, v); break;
                        case CubemapFace.NegativeY: d = new Vector3(u, -1, -v); break;
                        case CubemapFace.PositiveZ: d = new Vector3(u, -v, 1); break;
                        default: d = new Vector3(-u, -v, -1); break;
                    }
                    float h = d.normalized.y;
                    px[y * N + x] = h >= 0f ? Color.Lerp(hor, top, Mathf.Pow(h, 0.6f)) : Color.Lerp(hor, bot, Mathf.Pow(-h, 0.5f));
                }
                cube.SetPixels(px, (CubemapFace)f);
            }
            cube.Apply(true, false);
            return cube;
        }

        /// <summary>Camada de luz exclusiva dos atores: rim/fill só acendem herói, Koor e pet (o mundo não ganha "holofote").</summary>
        public const int ActorLightLayer = 5;
        private const uint ActorLayerBit = 1u << ActorLightLayer;
        private Transform _petRoot; private float _petMaskT;

        public static void MarkActorRenderers(Transform t)
        {
            if (t == null) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                if ((r.renderingLayerMask & ActorLayerBit) == 0) r.renderingLayerMask |= ActorLayerBit;
        }

        // ------------------------------------------------------------------ luz dos atores (rim + preenchimento)
        private void CreateActorLights()
        {
            var p = _pal ?? DreamPalette.For(Tier);
            Light Make(string n, Color c, float intensity, float range)
            {
                var go = new GameObject(n); go.transform.SetParent(transform, false);
                var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range;
                l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel;
                l.renderingLayerMask = (int)ActorLayerBit;
                var ad = go.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>() ?? go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                ad.renderingLayers = ActorLayerBit;
                return l;
            }
            _rimLight = Make("DreamHeroRim", p.Rim, p.RimIntensity, p.RimRange);
            _fillLight = Make("DreamHeroFill", p.Fill, p.FillIntensity, p.FillRange);
            if (p.CompanionRimIntensity > 0f || p.CompanionFillIntensity > 0f)
            {
                _partnerRim = Make("DreamPartnerRim", p.Rim, p.CompanionRimIntensity, 7f);
                _partnerFill = Make("DreamPartnerFill", p.Fill, p.CompanionFillIntensity, 9f);
                _petRim = Make("DreamPetRim", p.Rim, p.CompanionRimIntensity * 0.5f, 4f);
                _petFill = Make("DreamPetFill", p.Fill, p.CompanionFillIntensity * 0.5f, 5f);
            }
            UpdateActorLights(true);
        }

        /// <summary>Rim atrás do herói (relativo à câmera, recorta a silhueta no acento da fase) e fill frontal suave.</summary>
        public void UpdateActorLights(bool snapDust = false)
        {
            if (_cam == null) return;
            var ct = _cam.transform;
            if (_hero != null)
            {
                var chest = _hero.position - Vector3.up * _heroFoot + Vector3.up * 1.5f;
                var fwd = Vector3.ProjectOnPlane(ct.forward, Vector3.up).normalized; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                var right = Vector3.Cross(Vector3.up, fwd);
                if (_rimLight != null) _rimLight.transform.position = chest + fwd * 2.2f + right * 0.9f + Vector3.up * 1.1f;
                if (_fillLight != null) _fillLight.transform.position = chest - fwd * 2.6f - right * 1.6f + Vector3.up * 0.4f;
                if (_partnerRim != null)
                {
                    // Koor: mesmo esquema relativo à câmera, no peito dele (2 m de altura)
                    bool has = _partner != null && _partner.gameObject.activeInHierarchy;
                    _partnerRim.enabled = _partnerFill.enabled = has;
                    if (has)
                    {
                        var pc = _partner.position - Vector3.up * _partnerFoot + Vector3.up * 1.6f;
                        _partnerRim.transform.position = pc + fwd * 2.0f - right * 0.9f + Vector3.up * 1.2f;
                        _partnerFill.transform.position = pc - fwd * 2.4f + right * 1.4f + Vector3.up * 0.3f;
                    }
                    Transform pet = _petRoot != null && _petRoot.childCount > 0 ? _petRoot.GetChild(0) : null;
                    bool hasPet = pet != null && pet.gameObject.activeInHierarchy;
                    _petRim.enabled = _petFill.enabled = hasPet;
                    if (hasPet)
                    {
                        var pp = pet.position + Vector3.up * 0.6f;
                        _petRim.transform.position = pp + fwd * 1.2f + Vector3.up * 0.8f;
                        _petFill.transform.position = pp - fwd * 1.5f + Vector3.up * 0.4f;
                    }
                }
            }
            if (World != null && World.Root != null && (snapDust || Time.unscaledTime > _petMaskT))
            {
                _petMaskT = Time.unscaledTime + 0.5f;
                if (_petRoot == null) _petRoot = World.Root.Find("PetCompanionsRoot");
                MarkActorRenderers(_petRoot);
            }
            if (World != null)
            {
                foreach (var d in new[] { World.Dust, World.Dust2 })
                {
                    if (d == null) continue;
                    d.transform.position = ct.position + ct.forward * 12f;
                    if (snapDust) d.Simulate(6f, true, true);
                }
            }
        }

        private void LateUpdate()
        {
            if (Ready) UpdateActorLights();
        }

        /// <summary>Aplica as regras por tier: pontes ocultas, fissuras, abismos do Pesadelo.</summary>
        private void ApplyTierToWorld()
        {
            bool night = Tier == DreamTier.Pesadelo;
            DreamMaterials.SetNightmare(night ? 1f : 0f);
            bool fissures = night || DreamWorldRules.ShowsNightmareFissures(Crystals);
            foreach (var f in World.FissureObjects) if (f != null) f.SetActive(fissures);
            foreach (var a in World.AbyssOnly) if (a != null) a.SetActive(night);
            foreach (var c in World.CalmOnly) if (c != null) c.SetActive(!night);
            foreach (var b in World.BrightHallFloors) if (b != null) b.SetActive(!night);
            foreach (var tp in World.Teleporters)
            {
                if (tp == null) continue;
                if (night && (tp.name.StartsWith("FakeWallTp_", System.StringComparison.Ordinal) || tp.name == "VaseTp")) tp.Enabled = false;
            }
            foreach (var bridge in World.HiddenBridges)
            {
                if (bridge == null) continue;
                var r = bridge.GetComponent<Renderer>(); var c = bridge.GetComponent<Collider>();
                if (r != null) _hiddenBridgeRenderers.Add(r);
                if (c != null) _hiddenBridgeColliders.Add(c);
                if (night)
                {
                    if (r != null) { r.enabled = true; r.sharedMaterial.SetFloat("_Reveal", 1f); var vp = _pal ?? DreamPalette.Pesadelo(); r.sharedMaterial.SetColor("_Color", vp.VeilSoft * 0.6f); r.sharedMaterial.SetColor("_RimColor", vp.VeilFissure * 0.5f); r.sharedMaterial.SetFloat("_Alpha", 0.35f); }
                    if (c != null) c.enabled = true;
                }
                else
                {
                    if (r != null) { r.enabled = Tier == DreamTier.Lucido; r.sharedMaterial.SetFloat("_Reveal", 0f); }
                    if (c != null) c.enabled = false;
                }
            }
            foreach (var rp in World.RandomPortals) { rp.HopTimer = 4f + rp.AnchorIndex; if (rp.Label != null) rp.Label.gameObject.SetActive(false); }
        }

        /// <summary>Atores em unidades separadas (herói / Koor / pet), cada uma em seu frame, com tempo registrado no log.</summary>
        private IEnumerator SpawnActors()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            DreamBudget.CurrentStep = "actors.hero";
            yield return null;
            sw.Restart();
            var spawn = World.HeroSpawn;
            float g = SampleGround(spawn + Vector3.up * 2f) ?? spawn.y;
            // Spawn fatiado (t562u): sob o portão do loading o herói é montado em vários frames com orçamento; no modo
            // síncrono (capturas/EditMode) usa o caminho antigo — o resultado final é o mesmo.
            HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig rig = null;
            bool sliced = !DreamBudget.Synchronous && Application.isPlaying;
            if (sliced)
                yield return HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHeroSliced(null, new Vector3(spawn.x, g, spawn.z), World.HeroSpawnYaw, _session,
                    r => rig = r, World.Root, Tier == DreamTier.Pesadelo, true, 4f);
            else
                rig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(null, new Vector3(spawn.x, g, spawn.z), World.HeroSpawnYaw, _session, World.Root,
                    Tier == DreamTier.Pesadelo, true);
            if (rig != null && rig.Transform != null)
            {
                _hero = rig.Transform; _heroAnim = rig.AnimatorController; _heroFoot = rig.FootOffsetY;
                PrepActor(_hero);
                _hero.position = new Vector3(spawn.x, g + _heroFoot, spawn.z);
                _hero.rotation = Quaternion.Euler(0, World.HeroSpawnYaw, 0);
            }
            else
            {
                var fb = SpawnAstralAvatarFallback("DreamHero_Fallback", World.Root);
                _hero = fb.transform; _heroFoot = 0f; PrepActor(_hero);
                _hero.position = new Vector3(spawn.x, g, spawn.z);
            }
            _camYaw = World.HeroSpawnYaw;
            _lastSafe = _hero.position; _prevHeroPos = _hero.position;
            World.Log.Add(sliced
                ? $"[DreamActors] hero(fatiado) parede={sw.Elapsed.TotalMilliseconds:0.0}ms frames={HeroRuntimeSpawnAndLocomotion.LastSpawnFrames} maior_fatia={HeroRuntimeSpawnAndLocomotion.LastSpawnMaxSliceMs:0.0}ms ({HeroRuntimeSpawnAndLocomotion.LastSpawnTimings})"
                : $"[DreamActors] hero={sw.Elapsed.TotalMilliseconds:0.0}ms ({HeroRuntimeSpawnAndLocomotion.LastSpawnTimings})");

            bool partner = DreamWorldState.IsDreaming ? DreamWorldDirector.PartnerInParty : true;
            if (partner)
            {
                DreamBudget.CurrentStep = "actors.partner";
                yield return null;
                sw.Restart();
                yield return SpawnPartner();
                World.Log.Add($"[DreamActors] partner={sw.Elapsed.TotalMilliseconds:0.0}ms");
            }

            DreamBudget.CurrentStep = "actors.pet";
            if (_session != null)
            {
                _pet = gameObject.GetComponent<PetCompanionController>() ?? gameObject.AddComponent<PetCompanionController>();
                _pet.EnsureRoot(World.Root);
                _pet.WalkableConstraint = IsDreamPointWalkableForPet;
            }
            SnapCamera();
        }

        private static GameObject SpawnAstralAvatarFallback(string objectName, Transform parent)
        {
            var prefab = DreamWorldBuilder.LoadDreamAssetPrefab("dream_astral_avatar_fallback");
            if (prefab != null)
            {
                var inst = Instantiate(prefab, parent, false);
                inst.name = objectName;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) DreamWorldBuilder.Kill(c);
                return inst;
            }
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var profile = new List<Vector2>
            {
                new Vector2(0.32f, 0f), new Vector2(0.28f, 0.9f), new Vector2(0.24f, 1.4f), new Vector2(0.16f, 1.78f), new Vector2(0.03f, 1.82f)
            };
            go.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Lathe(profile, 16, objectName + "_Mesh", new Color(0.55f, 0.72f, 1f), Color.white);
            go.AddComponent<MeshRenderer>().sharedMaterial = DreamMaterials.Surface("AstralAvatarFallback", new Color(0.2f, 0.25f, 0.45f), new Color(0.45f, 0.75f, 1f), new Color(0.7f, 0.9f, 1f), 0.2f, 0.35f, 0.55f);
            return go;
        }

        /// <summary>Koor em etapas (instância / clipes / perfil / espada / pé), um frame cada; mesma sequência de
        /// <see cref="HeroRuntimeSpawnAndLocomotion.ConfigureExistingPartnerActor"/>, só que fatiada e cronometrada.</summary>
        private IEnumerator SpawnPartner()
        {
            var p = World.PartnerSpawn;
            float g = SampleGround(p + Vector3.up * 2f) ?? p.y;
            var sw = System.Diagnostics.Stopwatch.StartNew(); string tl = "";
            void Mark(string k) { tl += $" {k}={sw.Elapsed.TotalMilliseconds:0}"; sw.Restart(); }
            var prefab = Resources.Load<GameObject>(ValeriusModelResourcePath);
            GameObject go;
            if (prefab != null) go = Instantiate(prefab, World.Root);
            else go = SpawnAstralAvatarFallback("Dream_Partner_ValeriusKorr", World.Root);
            go.name = "Dream_Partner_ValeriusKorr";
            go.transform.position = new Vector3(p.x, g, p.z); go.transform.rotation = Quaternion.Euler(0, World.HeroSpawnYaw, 0); go.transform.localScale = Vector3.one;
            PrepActor(go.transform);
            Mark("inst");
            if (prefab != null)
            {
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, HeroRuntimeSpawnAndLocomotion.DefaultPartnerHeightMeters);
                Mark("prep");
            }
            DreamBudget.CurrentStep = "actors.partner.clips"; yield return null; sw.Restart();
            var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
            anim.LoadAllClipsFromResources();
            Mark("clips");
            DreamBudget.CurrentStep = "actors.partner.profile"; yield return null; sw.Restart();
            anim.ApplyProfile("grao_arquiteto_lamina", combatStance: false, preferredIdleClipOverride: CharacterIdlePersonalityCatalog.IdleParadoMasculino);
            anim.SetCombatStance(false, playTransitionAnim: false);
            anim.PlayPersonalityIdle("grao_arquiteto_lamina", 0.15f, fullLayer: false);
            Mark("profile");
            DreamBudget.CurrentStep = "actors.partner.bladetex"; yield return null; sw.Restart();
            // texturas procedurais da Lâmina de Lava (Voronoi 256²) em fatias — antes eram ~1,6 s num frame só
            var wt = LavaBladeLook.WarmTexturesSliced(4);
            while (wt.MoveNext()) if (DreamBudget.Over) yield return null;
            Mark("bladetex");
            DreamBudget.CurrentStep = "actors.partner.blade"; yield return null; sw.Restart();
            ValeriusKnightIntroDirector.EquipValeriusLavaBlade(go.transform);
            Mark("blade");
            DreamBudget.CurrentStep = "actors.partner.foot"; yield return null; sw.Restart();
            _partnerAnim = anim;
            _partnerFoot = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(go.transform);
            Mark("foot");
            World.Log.Add("[DreamActors] partner breakdown ms:" + tl);
            _partner = go.transform;
            _partner.position = new Vector3(p.x, g + _partnerFoot, p.z);
            _partnerLastSafe = new Vector3(p.x, g, p.z);
            _partnerVy = 0f;
            _partnerGrounded = true;
            _partnerStuckTimer = 0f;
            PrepActor(_partner);
        }

        private static void PrepActor(Transform t)
        {
            foreach (var c in t.GetComponentsInChildren<Collider>(true)) DreamWorldBuilder.Kill(c);
            foreach (var tr in t.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = IgnoreRaycastLayer;
            MarkActorRenderers(t);
        }

        // ------------------------------------------------------------------ física simples
        private const int GroundMask = ~(1 << IgnoreRaycastLayer);

        public static bool SampleGroundHit(Vector3 from, out RaycastHit hit, float maxDown = 120f)
        {
            return Physics.Raycast(from, Vector3.down, out hit, maxDown, GroundMask, QueryTriggerInteraction.Ignore);
        }

        public static float? SampleGround(Vector3 from, float maxDown = 120f)
        {
            if (SampleGroundHit(from, out var hit, maxDown)) return hit.point.y;
            return null;
        }

        private static bool SampleWalkableFloor(Vector3 from, out float groundY, float maxDown = 120f)
        {
            if (SampleGroundHit(from, out var hit, maxDown) && hit.normal.y >= 0.55f)
            {
                groundY = hit.point.y;
                return true;
            }
            groundY = 0f;
            return false;
        }

        private float? GroundUnder(Vector3 feet) => SampleGround(feet + Vector3.up * 0.75f);

        // ------------------------------------------------------------------ update
        private void Update()
        {
            if (!Ready)
            {
                if (Initialized) { _buildFrames++; _buildFrameWorstMs = Mathf.Max(_buildFrameWorstMs, Time.unscaledDeltaTime * 1000f); }
                return;
            }
            if (World == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            AnimateWorld(dt);
            if (_waking) { UpdateCamera(dt); return; }
            if (IsBeamingToMotherShip)
            {
                LockExitForBeamToMotherShip();
                UpdateCamera(dt);
                return;
            }
            if (_hero == null) { UpdateCamera(dt); return; }

            PollDreamUnifiedShortcutsAndMenuGate();
            TickDreamUnifiedHud(dt);

            TickSleep(dt);
            TickReveal(dt);
            TickRandomPortals(dt);

            if (_deathT >= 0f)
            {
                _deathT += dt;
                if (_deathT > 2.4f) { _hud?.ShowLine(L(DreamLines.NightmareDeath), 4f); BeginWake(DreamWakeReason.NightmareDeath); }
                UpdateCamera(dt);
                return;
            }

            bool talking = _talkT >= 0f;
            if ((_pendingTeleport != null || _pendingFallSafePos.HasValue) && (_hud == null || _hud.FlashAtPeak))
            {
                if (_pendingFallSafePos.HasValue)
                    DoTeleportToPoint(_pendingFallSafePos.Value, _camYaw);
                else
                    DoTeleport(_pendingTeleport);
            }

            bool keysBlocked = IsDreamMenuOpen || UIInputBlocker.AreGameplayKeysBlocked;
            Vector3 move = Vector3.zero; bool sprint = false;
            bool movingWithKeys = false;
            if (!talking && !keysBlocked && _pendingTeleport == null && !_pendingFallSafePos.HasValue)
            {
                var kb = Keyboard.current;
                Vector2 mv = DesktopInputRouter.GetMoveVector();
                var fwd = Quaternion.Euler(0, _camYaw, 0) * Vector3.forward; var right = Quaternion.Euler(0, _camYaw, 0) * Vector3.right;
                move = fwd * mv.y + right * mv.x;
                if (move.sqrMagnitude > 0.001f)
                {
                    movingWithKeys = true;
                    if (move.sqrMagnitude > 1f) move.Normalize();
                    ClearMapWalkTarget();
                    _dreamAutoHuntChain = false;
                    if (AutoAttackToggleRules.ShouldDropTargetOnManualMove(true, _dreamExplicitClickedEcho))
                    {
                        _dreamTargetEcho = null;
                        _dreamTargetJackpot = null;
                        ResetDreamStuckTracker();
                    }
                }
                sprint = DesktopInputRouter.IsSprintHeld();
            }

            if (!_hasMapWalkTarget)
                TickDreamAutoAttackToggle(dt, talking || keysBlocked); // t812u
            if (!movingWithKeys && !talking && !keysBlocked && _pendingTeleport == null && !_pendingFallSafePos.HasValue)
            {
                Vector3 autoDir = ResolveDreamNightmareAutoMove(dt);
                if (autoDir.sqrMagnitude > 0.001f)
                {
                    ClearMapWalkTarget();
                    move = autoDir;
                }
                else if (_dreamTargetEcho != null || _dreamTargetJackpot != null)
                {
                    ClearMapWalkTarget();
                }
                else
                {
                    move = ResolveDreamMapWalkMove(dt);
                }
            }
            else
            {
                ResetDreamStuckTracker();
            }

            bool jumpPressed = !talking && !keysBlocked && _pendingTeleport == null && !_pendingFallSafePos.HasValue && DesktopInputRouter.WasJumpPressed();
            MoveHero(move * (sprint ? EffectiveSprintSpeed : EffectiveWalkSpeed), dt, sprint, jumpPressed);
            CheckWalkTeleporters();
            TickInteractions(dt);
            if (!keysBlocked) TickLucidRing();
            TickNightmare(dt);
            if (_nightmare != null && _dreamTargetEcho != null && _nightmare.TryGetEchoHp01(_dreamTargetEcho, out float echoHp01))
            {
                float echoDist = _hero != null ? Vector3.Distance(_hero.position, _dreamTargetEcho.position) : 0f;
                string echoName = LocalizationCatalog.IsEnglishActive ? DreamLines.EchoName.En : DreamLines.EchoName.Pt;
                int baseHeroLv = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0)
                    ? Mathf.Max(1, _session.PlayerSquad[0].Level)
                    : 1;
                Vector3 echoPos = _dreamTargetEcho.position;
                int echoLv = MapDepthLevelRules.ComputeLinearDepthLevel(
                    echoPos.x, echoPos.z,
                    DreamWorldBuilder.Hearth.x, DreamWorldBuilder.Hearth.z,
                    17f, 235f,
                    baseHeroLv, baseHeroLv + 4);
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.SetActiveSelectedTarget(
                    _dreamTargetEcho, echoName, echoLv, echoHp01, 2.0f, echoDist, isBossOrElite: false);
            }
            else if (_dreamTargetJackpot != null && IsDreamJackpotEligible(_dreamTargetJackpot))
            {
                float jDist = _hero != null ? Vector3.Distance(_hero.position, _dreamTargetJackpot.WorldPosition) : 0f;
                float jHp01 = Mathf.Clamp01(_dreamTargetJackpot.Hp / Mathf.Max(1f, _dreamTargetJackpot.MaxHp));
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.SetActiveSelectedTarget(
                    _dreamTargetJackpot.transform,
                    _dreamTargetJackpot.DisplayName,
                    _dreamTargetJackpot.Level,
                    jHp01,
                    _dreamTargetJackpot.VisualHeightMeters,
                    jDist,
                    isBossOrElite: true);
            }
            else
            {
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
            }
            TickCompanions(dt);
            TickDreamWaterRipples(dt);
            TickRegionName();
            UpdateDreamWorldPrompt(dt);
            UpdateCamera(dt);
            _prevHeroPos = _hero.position;
        }

        private readonly WaterSurfaceRippleTracker _dreamWaterRipples = new WaterSurfaceRippleTracker();

        // t812u: modo ATAQUE AUTOMÁTICO (botão da espada cósmica ao lado do minimapa dos Sonhos).
        private float _dreamAutoAttackIdleSeconds = 99f;
        private bool _dreamAutoAttackWasOn;
        private readonly Dictionary<Transform, float> _dreamUnreachableUntil = new Dictionary<Transform, float>();
        private readonly List<Transform> _dreamUnreachablePruneScratch = new List<Transform>();
        private Transform _dreamStuckEcho;
        private Vector3 _dreamStuckAnchor;
        private float _dreamStuckElapsed;
        private int _dreamDetourSide = 1;
        private bool _dreamExplicitClickedEcho;
        private PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor _dreamTargetJackpot;
        private PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor _dreamCachedJackpot;
        private float _dreamJackpotAttackCd;

        private void PruneDreamUnreachable()
        {
            if (_dreamUnreachableUntil.Count == 0) return;
            float now = Time.unscaledTime;
            _dreamUnreachablePruneScratch.Clear();
            foreach (var kv in _dreamUnreachableUntil)
            {
                if (kv.Key == null || kv.Value <= now)
                    _dreamUnreachablePruneScratch.Add(kv.Key);
            }
            for (int i = 0; i < _dreamUnreachablePruneScratch.Count; i++)
                _dreamUnreachableUntil.Remove(_dreamUnreachablePruneScratch[i]);
        }

        private bool IsDreamTransformOnUnreachableCooldown(Transform t)
        {
            if (t == null) return true;
            if (_dreamUnreachableUntil.TryGetValue(t, out float until))
            {
                if (Time.unscaledTime < until) return true;
                _dreamUnreachableUntil.Remove(t);
            }
            return false;
        }

        private void MarkDreamTargetUnreachable(Transform t)
        {
            if (t == null) return;
            _dreamUnreachableUntil[t] = Time.unscaledTime + AutoAttackToggleRules.UnreachableCooldownSeconds;
            ResetDreamStuckTracker();
        }

        private void ResetDreamStuckTracker()
        {
            _dreamStuckEcho = null;
            _dreamStuckElapsed = 0f;
        }

        private bool IsDreamEchoEligibleForAuto(Transform t)
        {
            return t != null && !IsDreamTransformOnUnreachableCooldown(t);
        }

        private static bool IsDreamJackpotEligible(PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor j)
        {
            if (j == null || !j.IsTargetable) return false;
            var phase = j.Phase;
            return phase == PlanetDiscover.Core.Monsters.JackpotGoblinPhase.IdleWaiting
                || phase == PlanetDiscover.Core.Monsters.JackpotGoblinPhase.Fleeing;
        }

        private PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor GetDreamJackpotActor()
        {
            if (_dreamCachedJackpot != null && _dreamCachedJackpot.Alive)
                return _dreamCachedJackpot;
            _dreamCachedJackpot = PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor.ActiveInScene(gameObject.scene);
            return (_dreamCachedJackpot != null && _dreamCachedJackpot.Alive) ? _dreamCachedJackpot : null;
        }

        private bool IsDreamTargetValidForAuto(Transform target, Vector3 heroFeet, float maxDist, bool requireLos)
        {
            if (target == null || _hero == null) return false;
            if (IsDreamTransformOnUnreachableCooldown(target)) return false;
            Vector3 pos = target.position;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroFeet.y, pos.y)) return false;
            Vector3 to = pos - heroFeet;
            to.y = 0f;
            if (to.magnitude > maxDist) return false;
            if (requireLos && !CombatLineOfSightAndDetour.HasCombatLineOfSight(heroFeet, pos, _hero, target))
                return false;
            return true;
        }

        private bool CheckDreamAutoChaseStuck(Transform target, Vector3 heroFeet, float dt)
        {
            if (target == null)
            {
                ResetDreamStuckTracker();
                return false;
            }
            if (_dreamStuckEcho != target)
            {
                _dreamStuckEcho = target;
                _dreamStuckAnchor = heroFeet;
                _dreamStuckElapsed = 0f;
                return false;
            }
            Vector3 moved = heroFeet - _dreamStuckAnchor;
            moved.y = 0f;
            if (moved.sqrMagnitude >= 0.16f)
            {
                _dreamStuckAnchor = heroFeet;
                _dreamStuckElapsed = 0f;
                return false;
            }
            _dreamStuckElapsed += dt;
            if (_dreamStuckElapsed >= 1.2f)
            {
                MarkDreamTargetUnreachable(target);
                return true;
            }
            return false;
        }

        private void ClearDreamCombatTargets()
        {
            _dreamTargetEcho = null;
            _dreamTargetJackpot = null;
            _dreamExplicitClickedEcho = false;
            _dreamAutoHuntChain = false;
            ResetDreamStuckTracker();
        }

        private void TickDreamAutoAttackToggle(float dt, bool blocked)
        {
            if (!AutoAttackToggleState.Enabled)
            {
                if (_dreamAutoAttackWasOn)
                {
                    _dreamAutoAttackWasOn = false;
                    ClearDreamCombatTargets();
                }
                return;
            }
            _dreamAutoAttackWasOn = true;
            if (_hero == null) return;
            bool manual = DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.01f;
            bool paused = AutoAttackToggleRules.UpdatePause(manual, dt, ref _dreamAutoAttackIdleSeconds);
            if (manual)
            {
                _dreamAutoHuntChain = false;
                if (AutoAttackToggleRules.ShouldDropTargetOnManualMove(true, _dreamExplicitClickedEcho))
                {
                    _dreamTargetEcho = null;
                    _dreamTargetJackpot = null;
                    ResetDreamStuckTracker();
                }
                return;
            }
            if (!AutoAttackToggleRules.CanAct(true, _heroHp <= 0f, false, paused, blocked || _pendingTeleport != null || _pendingFallSafePos.HasValue)) return;
            PruneDreamUnreachable();
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;
            if (_dreamTargetEcho != null)
            {
                if (_nightmare != null && _nightmare.IsEchoAlive(_dreamTargetEcho)
                    && IsDreamTargetValidForAuto(_dreamTargetEcho, feet, AutoAttackToggleRules.LeashMeters, requireLos: !_dreamExplicitClickedEcho))
                {
                    _dreamAutoHuntChain = true;
                    return;
                }
                _dreamTargetEcho = null;
                _dreamExplicitClickedEcho = false;
                ResetDreamStuckTracker();
            }
            if (_dreamTargetJackpot != null)
            {
                if (IsDreamJackpotEligible(_dreamTargetJackpot)
                    && IsDreamTargetValidForAuto(_dreamTargetJackpot.transform, feet, AutoAttackToggleRules.LeashMeters, requireLos: true))
                {
                    _dreamAutoHuntChain = true;
                    return;
                }
                _dreamTargetJackpot = null;
                ResetDreamStuckTracker();
            }

            float aggro = AutoAttackToggleRules.AggroRadiusMeters;
            Transform nextEcho = _nightmare != null
                ? _nightmare.FindBestAutoAttackEcho(feet, aggro, _hero, IsDreamEchoEligibleForAuto)
                : null;
            float nextEchoDist = float.MaxValue;
            if (nextEcho != null)
            {
                Vector3 toE = nextEcho.position - feet;
                toE.y = 0f;
                nextEchoDist = toE.magnitude;
            }

            var jackpot = GetDreamJackpotActor();
            bool jackpotValid = IsDreamJackpotEligible(jackpot)
                && IsDreamTargetValidForAuto(jackpot.transform, feet, aggro, requireLos: true);
            if (jackpotValid)
            {
                Vector3 toJ = jackpot.WorldPosition - feet;
                toJ.y = 0f;
                float jScore = toJ.magnitude - AutoAttackToggleRules.JackpotPriorityBonusMeters;
                if (nextEcho == null || jScore < nextEchoDist)
                {
                    _dreamTargetJackpot = jackpot;
                    _dreamTargetEcho = null;
                    _dreamExplicitClickedEcho = false;
                    _dreamAutoHuntChain = true;
                    ResetDreamStuckTracker();
                    return;
                }
            }
            if (nextEcho != null)
            {
                _dreamTargetEcho = nextEcho;
                _dreamTargetJackpot = null;
                _dreamExplicitClickedEcho = false;
                _dreamAutoHuntChain = true;
                ResetDreamStuckTracker();
            }
        }

        private void TickDreamWaterRipples(float dt)
        {
            if (World == null || World.WaterMaterial == null || _hero == null || World.MirrorLakeRadius <= 0.1f) return;
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;
            float dx = feet.x - World.MirrorLakeCenter.x;
            float dz = feet.z - World.MirrorLakeCenter.z;
            bool onMirrorLake = (dx * dx + dz * dz) <= (World.MirrorLakeRadius * World.MirrorLakeRadius)
                                && Mathf.Abs(feet.y - World.MirrorLakeCenter.y) <= 1.25f;
            _dreamWaterRipples.TickAndPush(dt, World.WaterMaterial, feet, onMirrorLake, World.MirrorLakeCenter.y);
        }

        private Transform _dreamTargetEcho;
        private bool _dreamAutoHuntChain;
        private readonly DreamBasicComboTracker _dreamBasicCombo = new DreamBasicComboTracker();
        private int _dreamBasicComboStep;

        private WeaponBasicAttackProfile ResolveDreamHeroBasicWeaponProfile()
        {
            var leader = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0) ? _session.PlayerSquad[0] : null;
            var wpnCtrl = _hero != null ? (_hero.GetComponent<CharacterWeaponAttachmentController>() ?? _hero.GetComponentInChildren<CharacterWeaponAttachmentController>()) : null;
            return WeaponBasicAttackDynamics.ResolveForUnit(leader, wpnCtrl?.ActiveRightModelPath);
        }

        private void TryAcquireDreamChainTarget(Vector3 heroFeet, float chainSearch)
        {
            _dreamTargetEcho = null;
            _dreamTargetJackpot = null;
            _dreamExplicitClickedEcho = false;
            if (!_dreamAutoHuntChain) return;

            Transform bestEcho = _nightmare != null
                ? _nightmare.FindBestAutoAttackEcho(heroFeet, chainSearch, _hero, IsDreamEchoEligibleForAuto)
                : null;
            float bestEchoDist = float.MaxValue;
            if (bestEcho != null)
            {
                Vector3 toE = bestEcho.position - heroFeet;
                toE.y = 0f;
                bestEchoDist = toE.magnitude;
            }

            var jackpot = GetDreamJackpotActor();
            bool jackpotValid = IsDreamJackpotEligible(jackpot)
                && IsDreamTargetValidForAuto(jackpot.transform, heroFeet, chainSearch, requireLos: true);
            if (jackpotValid)
            {
                Vector3 toJ = jackpot.WorldPosition - heroFeet;
                toJ.y = 0f;
                if (bestEcho == null || toJ.magnitude - AutoAttackToggleRules.JackpotPriorityBonusMeters < bestEchoDist)
                {
                    _dreamTargetJackpot = jackpot;
                    return;
                }
            }

            _dreamTargetEcho = bestEcho;
            if (_dreamTargetEcho == null && _dreamTargetJackpot == null)
                _dreamAutoHuntChain = false;
        }

        private Vector3 ResolveDreamNightmareAutoMove(float dt)
        {
            if (_hero == null) return Vector3.zero;
            Vector3 heroFeet = _hero.position - Vector3.up * _heroFoot;
            var weaponProfile = ResolveDreamHeroBasicWeaponProfile();
            float stopReach = weaponProfile != null && weaponProfile.IsRanged
                ? Mathf.Max(DreamNightmare.HeroAttackRange - 0.35f, weaponProfile.ReachMeters - 0.65f)
                : DreamNightmare.HeroAttackRange - 0.35f;
            float chainSearch = AutoAttackToggleRules.AggroRadiusMeters;

            if (_dreamTargetEcho != null)
            {
                bool echoValid = _nightmare != null
                    && _nightmare.IsEchoAlive(_dreamTargetEcho)
                    && !IsDreamTransformOnUnreachableCooldown(_dreamTargetEcho)
                    && AutoAttackToggleRules.HasVerticalDeltaOk(heroFeet.y, _dreamTargetEcho.position.y)
                    && (_dreamExplicitClickedEcho
                        || IsDreamTargetValidForAuto(_dreamTargetEcho, heroFeet, AutoAttackToggleRules.LeashMeters, requireLos: true));
                if (!echoValid)
                {
                    ResetDreamStuckTracker();
                    TryAcquireDreamChainTarget(heroFeet, chainSearch);
                }
            }

            if (_dreamTargetEcho == null && _dreamTargetJackpot != null)
            {
                bool jValid = IsDreamJackpotEligible(_dreamTargetJackpot)
                    && IsDreamTargetValidForAuto(_dreamTargetJackpot.transform, heroFeet, AutoAttackToggleRules.LeashMeters, requireLos: true);
                if (!jValid)
                {
                    ResetDreamStuckTracker();
                    TryAcquireDreamChainTarget(heroFeet, chainSearch);
                }
            }

            bool targetingJackpot = _dreamTargetEcho == null && _dreamTargetJackpot != null;
            Transform activeTarget = targetingJackpot ? _dreamTargetJackpot.transform : _dreamTargetEcho;
            if (activeTarget == null)
            {
                ResetDreamStuckTracker();
                return Vector3.zero;
            }

            Vector3 targetPos = targetingJackpot ? _dreamTargetJackpot.WorldPosition : activeTarget.position;
            Vector3 to = targetPos - heroFeet;
            to.y = 0f;
            float dist = to.magnitude;
            float targetStopReach = targetingJackpot
                ? stopReach + PlanetDiscover.Core.Monsters.JackpotGoblinRules.CollisionRadiusMeters * 0.5f
                : stopReach;
            bool hasLos = CombatLineOfSightAndDetour.HasCombatLineOfSight(heroFeet, targetPos, _hero, activeTarget);
            if (dist <= targetStopReach && hasLos)
            {
                ResetDreamStuckTracker();
                if (dist > 0.01f) _hero.rotation = Quaternion.LookRotation(to / dist, Vector3.up);
                return Vector3.zero;
            }

            if (CheckDreamAutoChaseStuck(activeTarget, heroFeet, dt))
            {
                TryAcquireDreamChainTarget(heroFeet, chainSearch);
                return Vector3.zero;
            }

            Vector3 baseDir = dist > 0.01f ? to / dist : _hero.forward;
            float probeLen = Mathf.Min(1.5f, Mathf.Max(0.4f, dist));
            if (!hasLos || !CombatLineOfSightAndDetour.HasClearBodyStep(heroFeet, heroFeet + baseDir * probeLen, _hero))
            {
                return CombatLineOfSightAndDetour.ChooseDetourDirection(
                    heroFeet, targetPos, 2.0f, ref _dreamDetourSide, null, _hero, activeTarget);
            }
            return baseDir;
        }

        private void ClearMapWalkTarget()
        {
            _hasMapWalkTarget = false;
            _mapWalkIndex = 0;
            _mapWalkDestX = 0f;
            _mapWalkDestZ = 0f;
            _mapWalkStuckTimer = 0f;
            _mapWalkLastX = 0f;
            _mapWalkLastZ = 0f;
            _mapWalkProgressInitialized = false;
            _mapWalkPath.Clear();
        }

        private Vector3 ResolveDreamMapWalkMove(float dt)
        {
            if (!_hasMapWalkTarget || _hero == null)
                return Vector3.zero;

            Vector3 heroFeet = _hero.position - Vector3.up * _heroFoot;
            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    heroFeet.x, heroFeet.z,
                    _mapWalkDestX, _mapWalkDestZ,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMapWalkTarget();
                return Vector3.zero;
            }

            if (!_mapWalkProgressInitialized)
            {
                _mapWalkLastX = heroFeet.x;
                _mapWalkLastZ = heroFeet.z;
                _mapWalkStuckTimer = 0f;
                _mapWalkProgressInitialized = true;
            }
            else
            {
                float progressX = heroFeet.x - _mapWalkLastX;
                float progressZ = heroFeet.z - _mapWalkLastZ;
                if (progressX * progressX + progressZ * progressZ >= MapWalkMinProgressMeters * MapWalkMinProgressMeters)
                {
                    _mapWalkLastX = heroFeet.x;
                    _mapWalkLastZ = heroFeet.z;
                    _mapWalkStuckTimer = 0f;
                }
                else
                {
                    _mapWalkStuckTimer += dt;
                    if (_mapWalkStuckTimer >= MapWalkStuckTimeoutSeconds)
                    {
                        ClearMapWalkTarget();
                        return Vector3.zero;
                    }
                }
            }

            const float waypointReachMeters = 0.85f;
            while (_mapWalkIndex < _mapWalkPath.Count - 1)
            {
                NavPoint wp = _mapWalkPath[_mapWalkIndex];
                if (MapDoubleClickWalkRules.HasArrivedXZ(heroFeet.x, heroFeet.z, wp.X, wp.Z, waypointReachMeters))
                    _mapWalkIndex++;
                else
                    break;
            }

            float targetX = _mapWalkDestX;
            float targetZ = _mapWalkDestZ;
            if (_mapWalkIndex < _mapWalkPath.Count)
            {
                NavPoint cur = _mapWalkPath[_mapWalkIndex];
                targetX = cur.X;
                targetZ = cur.Z;
            }

            float dx = targetX - heroFeet.x;
            float dz = targetZ - heroFeet.z;
            float distSq = dx * dx + dz * dz;
            if (distSq <= 1e-4f)
            {
                if (_mapWalkIndex < _mapWalkPath.Count - 1)
                {
                    _mapWalkIndex++;
                    NavPoint next = _mapWalkPath[_mapWalkIndex];
                    dx = next.X - heroFeet.x;
                    dz = next.Z - heroFeet.z;
                    distSq = dx * dx + dz * dz;
                }
                else
                {
                    ClearMapWalkTarget();
                    return Vector3.zero;
                }
            }

            if (distSq <= 1e-4f)
                return Vector3.zero;

            float invDist = 1f / Mathf.Sqrt(distSq);
            return new Vector3(dx * invDist, 0f, dz * invDist);
        }

        private void MoveHero(Vector3 vel, float dt, bool sprint, bool jumpPressed = false)
        {
            var pos = _hero.position; var feet = pos - Vector3.up * _heroFoot;
            if (_pendingFallSafePos.HasValue || _pendingTeleport != null)
            {
                _vy = 0f;
                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_heroAnim, Vector3.zero, feet.y, dt, false, EffectiveWalkSpeed);
                return;
            }

            var step = vel * dt;
            if (step.sqrMagnitude > 1e-6f)
            {
                var dir = step.normalized; float dist = step.magnitude;
                if (Physics.SphereCast(feet + Vector3.up * 1.0f, 0.38f, dir, out var hit, dist + 0.25f, GroundMask, QueryTriggerInteraction.Ignore) && hit.normal.y < 0.55f)
                {
                    var n = hit.normal; n.y = 0f; n.Normalize();
                    step -= n * Vector3.Dot(step, n); // desliza na parede
                }
                if (_partner != null && _partner.gameObject.activeInHierarchy)
                {
                    Vector3 pFeet = _partner.position - Vector3.up * _partnerFoot;
                    if (Mathf.Abs(pFeet.y - feet.y) < 1.8f)
                    {
                        _dreamBodyScratch.Clear();
                        _dreamBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(
                            pFeet.x, pFeet.z,
                            WorldCharacterBodyConflictResolver.ResolveCompanionRadius(_partner),
                            movable: true, weight: 1.15f));
                        if (PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                                feet.x, feet.z, feet.x + step.x, feet.z + step.z,
                                PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius,
                                _dreamBodyScratch, out float sx, out float sz))
                        {
                            step.x = sx - feet.x;
                            step.z = sz - feet.z;
                        }
                    }
                }
                feet += step;
                _hero.rotation = Quaternion.Slerp(_hero.rotation, Quaternion.LookRotation(dir), 12f * dt);
            }

            float? ground = GroundUnder(feet);

            // gravidade estranha: colunas que levantam / campos de queda lenta (só sobre piso válido acima do Mar)
            bool inLift = false, slowFall = false; float liftTop = 0f;
            foreach (var z in World.GravityZones)
            {
                var d = feet - z.Center; float h = new Vector2(d.x, d.z).magnitude;
                if (h > z.Radius) continue;
                if (z.Lift && d.y > -1.5f && d.y < z.Height + 2f) { inLift = true; liftTop = z.Center.y + z.Height; }
                if (!z.Lift && ground.HasValue && feet.y >= DreamWorldBuilder.Sea.y - 1.5f && d.y > -40f && d.y < z.Height) slowFall = true;
            }

            if (jumpPressed && _grounded && !inLift)
            {
                _vy = 8.6f;
                _grounded = false;
                _heroAnim?.TriggerJump(vel.magnitude > 1.5f);
            }
            else if (inLift)
            {
                float target = feet.y < liftTop ? 7f : 0.6f * Mathf.Sin(Time.time * 2f);
                _vy = Mathf.MoveTowards(_vy, target, 18f * dt);
                _grounded = false;
            }
            else
            {
                _vy -= Gravity * dt;
                if (slowFall) _vy = Mathf.Max(_vy, -2.2f);
            }
            feet.y += _vy * dt;
            if (ground.HasValue && feet.y <= ground.Value + 0.02f && _vy <= 0.5f)
            {
                feet.y = ground.Value; _vy = 0f; _grounded = true; _voidFallTimer = 0f;
                _safeTimer += dt;
                if (_safeTimer > 0.35f) { _lastSafe = feet + Vector3.up * _heroFoot; _safeTimer = 0f; }
            }
            else if (ground.HasValue && feet.y - ground.Value < 0.35f && _vy <= 0f && _grounded)
            {
                feet.y = ground.Value; _vy = 0f; _voidFallTimer = 0f;
            }
            else
            {
                _grounded = false;
                if (!inLift && !ground.HasValue && _vy < -0.5f) _voidFallTimer += dt;
                else _voidFallTimer = 0f;
            }

            // Queda no vazio: retorno RÁPIDO (~0,35 s ou ~6 m abaixo da última plataforma) sem ficar caindo na névoa!
            float lastSafeFeetY = _lastSafe.y - _heroFoot;
            bool fastVoidCatch = !inLift && !ground.HasValue && (_voidFallTimer >= 0.35f || (lastSafeFeetY - feet.y) >= 6.0f || feet.y < -18f);
            if (fastVoidCatch || feet.y < World.KillY)
            {
                _voidFallTimer = 0f;
                _vy = 0f;
                _hud?.ShowLine(L(DreamLines.FellOut), 1.8f);
                TriggerFastFallRecovery();
                return;
            }
            _hero.position = feet + Vector3.up * _heroFoot;
            var hv = vel; hv.y = 0f;
            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_heroAnim, _grounded ? hv : hv * 0.5f, feet.y, dt, sprint, EffectiveWalkSpeed);
        }

        private void TriggerFastFallRecovery()
        {
            // Tenta devolver direto para a borda segura onde o jogador escorregou (se tiver chão sólido), senão âncora mais próxima
            Vector3 safeFoot = _lastSafe - Vector3.up * _heroFoot;
            if (SampleWalkableFloor(safeFoot + Vector3.up * 2.5f, out float safeGy, 8f))
            {
                _pendingFallSafePos = new Vector3(safeFoot.x, safeGy, safeFoot.z);
                if (_hud != null) _hud.Flash(new Color(0.9f, 0.8f, 1f), 0.22f);
                else DoTeleportToPoint(_pendingFallSafePos.Value, _camYaw);
                return;
            }

            Transform best = null; float bd = float.MaxValue;
            foreach (var a in World.RegionAnchors)
            {
                if (a == null) continue;
                float d = (a.position - _lastSafe).sqrMagnitude;
                if (d < bd) { bd = d; best = a; }
            }
            if (best != null)
            {
                _pendingTeleport = best;
                if (_hud != null) _hud.Flash(new Color(0.9f, 0.8f, 1f), 0.22f);
                else DoTeleport(best);
            }
        }

        private void CheckWalkTeleporters()
        {
            if (_pendingTeleport != null || _pendingFallSafePos.HasValue) return;
            var a = _prevHeroPos - Vector3.up * (_heroFoot - 1.0f); var b = _hero.position - Vector3.up * (_heroFoot - 1.0f);
            foreach (var tp in World.Teleporters)
            {
                if (tp == null || !tp.isActiveAndEnabled || tp.Mode != SurrealTeleporter.TriggerMode.OnWalkThrough) continue;
                if (tp.EvaluateWalk(a, b)) { tp.StartCooldown(); RequestTeleport(tp.Destination, tp.FlashColor); return; }
            }
        }

        public void RequestTeleport(Transform dest, Color flash)
        {
            if (dest == null) return;
            _pendingFallSafePos = null;
            _pendingTeleport = dest;
            if (_hud != null) _hud.Flash(flash, 0.42f);
        }

        private void DoTeleport(Transform dest)
        {
            _pendingTeleport = null;
            if (dest == null || _hero == null) return;
            DoTeleportToPoint(dest.position, dest.eulerAngles.y);
        }

        private void DoTeleportToPoint(Vector3 p, float yaw)
        {
            _pendingTeleport = null;
            _pendingFallSafePos = null;
            ClearMapWalkTarget();
            ClearDreamCombatTargets();
            if (_hero == null) return;
            float g = SampleGround(p + Vector3.up * 3f) ?? p.y;
            _hero.position = new Vector3(p.x, g + _heroFoot, p.z);
            _hero.rotation = Quaternion.Euler(0, yaw, 0);
            _prevHeroPos = _hero.position; _lastSafe = _hero.position; _vy = 0f; _voidFallTimer = 0f; _grounded = true;
            foreach (var tp in World.Teleporters) if (tp != null) tp.StartCooldown(); // não re-dispara na chegada
            if (_partner != null)
            {
                Vector3 safeFeet = ResolvePartnerSafeSpawnFeet(new Vector3(p.x, g, p.z));
                _partner.position = safeFeet + Vector3.up * _partnerFoot;
                _partner.rotation = _hero.rotation;
                _partnerVy = 0f;
                _partnerGrounded = true;
                _partnerStuckTimer = 0f;
                _partnerLastSafe = safeFeet;
            }
            _pet?.NotifyHeroTeleported();
            _camYaw = yaw;
            SnapCamera();
        }

        private void TickInteractions(float dt)
        {
            if (_talkT >= 0f)
            {
                _talkT += dt;
                if (_talkT >= DreamWorldRules.VaseLineSeconds)
                {
                    _talkT = -1f;
                    if (_talkingTp != null) { _talkingTp.StartCooldown(); RequestTeleport(_talkingTp.Destination, new Color(0.92f, 0.82f, 1f)); }
                    _talkingTp = null;
                }
                _focusedDreamInteractable = null;
                _focusedDreamTeleporter = null;
                _hud?.SetPrompt(null);
                return;
            }
            var heroPos = _hero.position;
            DreamInteractable bestI = null; SurrealTeleporter bestT = null; float bd = float.MaxValue;
            foreach (var it in World.Interactables)
            {
                if (it == null || it.Consumed || it.T == null || !it.T.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(heroPos, it.T.position);
                if (d < it.Radius && d < bd) { bd = d; bestI = it; }
            }
            foreach (var tp in World.Teleporters)
            {
                if (tp == null || !tp.Enabled || tp.Mode != SurrealTeleporter.TriggerMode.OnInteractTalk || tp.IsCoolingDown) continue;
                float d = Vector3.Distance(heroPos, tp.transform.position);
                if (tp.InInteractRange(heroPos) && d < bd) { bd = d; bestT = tp; bestI = null; }
            }
            _focusedDreamInteractable = bestI;
            _focusedDreamTeleporter = bestT;

            string key = "[F] ";
            if (bestT != null) _hud?.SetPrompt(key + (_pt ? bestT.PromptPt : bestT.PromptEn));
            else if (bestI != null)
            {
                if (bestI.T != null) InteractableVisualGuard.VerifyRuntime(bestI.T.gameObject, "DreamWorld.Prompt");
                _hud?.SetPrompt(key + (_pt ? bestI.PromptPt : bestI.PromptEn));
            }
            else _hud?.SetPrompt(null);

            if (IsDreamMenuOpen || UIInputBlocker.AreConfirmKeysBlocked) return;
            if (!GameInputBindings.WasPressed(GameInputAction.Interact)) return;
            TryTriggerFocusedDreamInteractable();
        }

        private void UseInteractable(DreamInteractable it)
        {
            bool chest = it.T.name.StartsWith("DreamChest_", System.StringComparison.Ordinal);
            it.OnUse?.Invoke();
            if (chest)
            {
                it.Consumed = true;
                bool rare = it.PromptEn == DreamLines.ChestRare.En;
                var rw = DreamWorldRules.RollChestReward(Tier, rare, Random.value, Random.value);
                if (_session != null)
                {
                    if (_session.Inventory != null) { _session.Inventory.Gold += rw.Gold; if (!string.IsNullOrEmpty(rw.ItemId)) _session.Inventory.AddItem(rw.ItemId, rw.ItemCount); }
                    _session.CrystalDust += rw.CrystalDust;
                }
                PushDreamChestToLootFeed(rw);
                string name = L(rare ? DreamLines.ChestRare : DreamLines.ChestOpened);
                string itemDisplay = "";
                if (!string.IsNullOrEmpty(rw.ItemId))
                {
                    var itemDef = PlanetDiscover.Core.Items.ItemCatalog.Get(rw.ItemId);
                    itemDisplay = itemDef != null
                        ? PlanetDiscover.Core.Localization.HistoricalInventoryLocalization.GetItemName(itemDef, GameSettingsManager.CurrentLanguage)
                        : PlanetDiscover.Core.GroundLootLocalizationCatalog.TranslateItemNameReadOnly(rw.ItemId, GameSettingsManager.CurrentLanguage);
                }
                string item = string.IsNullOrEmpty(itemDisplay) ? "" : $" · {rw.ItemCount}× {itemDisplay}";
                _hud?.Toast($"{name}: +{rw.Gold} {(_pt ? "Soberanos" : "Sovereigns")} · +{rw.CrystalDust} {(_pt ? "Pó de Estrela" : "Star Dust")}{item}", 4f);
            }
            else _hud?.ShowLine(L(DreamLines.CocoonLine), 6f);
        }

        // ------------------------------------------------------------------ Anel Dimensional (Lúcido)
        private void TickLucidRing()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.uKey.wasPressedThisFrame) return; // U: Z é da Pausa Tática (DS-16)
            if (Tier != DreamTier.Lucido) { _hud?.ShowLine(L(DreamLines.RingNotLucid), 2.5f); return; }
            float before = SleepRemaining; float total = _lucidExtended;
            SleepRemaining = DreamWorldRules.ApplyLucidExtension(Tier, SleepRemaining, ref total);
            bool extended = total > _lucidExtended + 0.01f;
            _lucidExtended = total; SleepTotal += SleepRemaining - before;
            _revealing = true;
            foreach (var c in _hiddenBridgeColliders) if (c != null) c.enabled = true;
            foreach (var rp in World.RandomPortals)
            {
                rp.Stabilized = true;
                if (rp.Label != null)
                {
                    rp.Label.gameObject.SetActive(true);
                    rp.Label.text = RegionNameFor(rp.Teleporter != null ? rp.Teleporter.Destination : null);
                }
            }
            _hud?.ShowLine(L(extended ? DreamLines.RingPulse : DreamLines.RingSpent), 3f);
            _hud?.Flash(new Color(1f, 0.86f, 0.5f), 0.5f);
            _heroAnim?.PlaySkillChoreography("skill_basic_strike", _hero.position + _hero.forward * 2f, 0.8f);
        }

        private void TickReveal(float dt)
        {
            if (!_revealing) return;
            _revealK = Mathf.MoveTowards(_revealK, 1f, dt / 1.6f);
            foreach (var r in _hiddenBridgeRenderers) if (r != null) r.sharedMaterial.SetFloat("_Reveal", _revealK);
            if (_revealK >= 1f) _revealing = false;
        }

        private void TickRandomPortals(float dt)
        {
            foreach (var rp in World.RandomPortals)
            {
                if (rp.Stabilized || rp.Anchors.Count < 2 || rp.Visual == null) continue;
                rp.HopTimer -= dt;
                if (rp.HopTimer > 0f) continue;
                rp.HopTimer = Random.Range(5f, 9f);
                rp.AnchorIndex = (rp.AnchorIndex + 1) % rp.Anchors.Count;
                rp.Visual.position = rp.Anchors[rp.AnchorIndex];
                if (rp.Teleporter != null)
                {
                    rp.Teleporter.transform.position = rp.Anchors[rp.AnchorIndex] + Vector3.up * 0.1f;
                    if (rp.Destinations.Count > 0) rp.Teleporter.Destination = rp.Destinations[Random.Range(0, rp.Destinations.Count)];
                }
            }
        }

        private string RegionNameFor(Transform anchor)
        {
            if (anchor == null) return "?";
            string[] order = { "Hearth", "Hourglass", "Library", "Doors", "Sea", "Cocoon" };
            string n = anchor.name.Replace("Anchor_", "");
            if (n == "SkyIsle") n = "Sea";
            int i = System.Array.IndexOf(order, n);
            return i >= 0 ? L(DreamLines.RegionNames[i]) : n;
        }

        private void TickRegionName()
        {
            Vector3[] centers = { DreamWorldBuilder.Hearth, DreamWorldBuilder.Hourglass, DreamWorldBuilder.Library, DreamWorldBuilder.Doors, DreamWorldBuilder.Sea, DreamWorldBuilder.Cocoon };
            int best = -1; float bd = 45f * 45f;
            for (int i = 0; i < centers.Length; i++) { var d = _hero.position - centers[i]; d.y *= 0.3f; if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = i; } }
            if (best >= 0)
            {
                string rn = L(DreamLines.RegionNames[best]);
                _activeDreamRegionTitle = rn;
                _hud?.SetRegion(rn);
            }
        }

        // ------------------------------------------------------------------ Pesadelo
        private void TickNightmare(float dt)
        {
            if (_nightmare == null)
            {
                TickDreamJackpotOnly(dt, !IsDreamMenuOpen && !UIInputBlocker.AreGameplayKeysBlocked);
                return;
            }
            _dreamBasicCombo.Tick(dt);
            float comboResetWindow = DreamNightmare.HeroAttackCooldown + AttackTimingRules.ComboResetSeconds + 0.15f;
            bool allowAttack = !IsDreamMenuOpen && !UIInputBlocker.AreGameplayKeysBlocked;
            Vector3 heroFeet = _hero.position - Vector3.up * _heroFoot;
            bool attack = false;

            if (allowAttack && _cam != null && Mouse.current != null && !UIInputBlocker.IsWorldPointerBlocked)
            {
                bool leftClick = Mouse.current.leftButton.wasPressedThisFrame;
                bool rightClick = Mouse.current.rightButton.wasPressedThisFrame;
                if (leftClick || rightClick)
                {
                    Ray ray = _cam.ScreenPointToRay(Mouse.current.position.ReadValue());
                    var hitEcho = _nightmare.FindEchoNearRay(ray, 1.85f);
                    var intent = AutoCombatRules.ResolveWorldClickIntent(leftClick, rightClick, hitEcho != null);
                    if (intent != WorldPointerClickIntent.None)
                    {
                        ClearMapWalkTarget();
                        _dreamTargetEcho = hitEcho;
                        _dreamTargetJackpot = null;
                        _dreamExplicitClickedEcho = hitEcho != null;
                        _dreamAutoHuntChain = true;
                        ResetDreamStuckTracker();
                        if (intent == WorldPointerClickIntent.AttackEnemyAutoChain)
                            CameraOrbitInput.CancelGesture();
                        attack = true;
                    }
                }
            }

            var weaponProfile = ResolveDreamHeroBasicWeaponProfile();
            bool isRangedWeapon = weaponProfile != null && weaponProfile.IsRanged;
            float heroAttackReach = isRangedWeapon
                ? Mathf.Max(DreamNightmare.HeroAttackRange, weaponProfile.ReachMeters)
                : DreamNightmare.HeroAttackRange;

            if (allowAttack && _dreamTargetEcho != null)
            {
                if (_nightmare.IsEchoAlive(_dreamTargetEcho))
                {
                    Vector3 echoPos = _dreamTargetEcho.position;
                    Vector3 to = echoPos - heroFeet;
                    to.y = 0f;
                    if (to.magnitude <= heroAttackReach
                        && AutoAttackToggleRules.HasVerticalDeltaOk(heroFeet.y, echoPos.y)
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(heroFeet, echoPos, _hero, _dreamTargetEcho))
                    {
                        if (to.sqrMagnitude > 0.001f)
                            _hero.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
                        attack = true;
                    }
                    // Aproximação automática roda exclusivamente via ResolveDreamNightmareAutoMove -> MoveHero (SphereCast + detour + stuck cooldown).
                }
                else
                {
                    float dreamChainR = Mathf.Min(Mathf.Max(5.0f, heroAttackReach + 1.0f), AutoAttackToggleRules.AggroRadiusMeters);
                    _dreamExplicitClickedEcho = false;
                    _dreamTargetEcho = _dreamAutoHuntChain
                        ? _nightmare.FindBestAutoAttackEcho(heroFeet, dreamChainR, _hero, IsDreamEchoEligibleForAuto)
                        : null;
                    if (_dreamTargetEcho == null && _dreamAutoHuntChain)
                        TryAcquireDreamChainTarget(heroFeet, dreamChainR);
                    if (_dreamTargetEcho == null && _dreamTargetJackpot == null)
                        _dreamAutoHuntChain = false;
                }
            }

            if (allowAttack && _dreamTargetEcho == null && _dreamTargetJackpot != null)
            {
                if (IsDreamJackpotEligible(_dreamTargetJackpot))
                {
                    Vector3 jPos = _dreamTargetJackpot.WorldPosition;
                    Vector3 toJ = jPos - heroFeet;
                    toJ.y = 0f;
                    float jReach = heroAttackReach + PlanetDiscover.Core.Monsters.JackpotGoblinRules.CollisionRadiusMeters;
                    if (toJ.magnitude <= jReach
                        && AutoAttackToggleRules.HasVerticalDeltaOk(heroFeet.y, jPos.y)
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(heroFeet, jPos, _hero, _dreamTargetJackpot.transform))
                    {
                        if (toJ.sqrMagnitude > 0.001f)
                            _hero.rotation = Quaternion.LookRotation(toJ.normalized, Vector3.up);
                        attack = true;
                    }
                }
                else
                {
                    _dreamTargetJackpot = null;
                    ResetDreamStuckTracker();
                }
            }

            if (allowAttack && (GameInputBindings.WasPressed(GameInputAction.Attack) || DesktopInputRouter.IsPrimaryAttackKeyOrGamepadHeld()))
            {
                float dreamAcquireR = Mathf.Min(Mathf.Max(4.5f, heroAttackReach + 0.5f), AutoAttackToggleRules.AggroRadiusMeters);
                if (_dreamTargetEcho == null || !_nightmare.IsEchoAlive(_dreamTargetEcho))
                {
                    _dreamTargetEcho = _nightmare.FindBestAutoAttackEcho(heroFeet, dreamAcquireR, _hero, IsDreamEchoEligibleForAuto);
                    _dreamExplicitClickedEcho = false;
                }
                if (_dreamTargetEcho != null)
                    _dreamAutoHuntChain = true;
                else if (_dreamTargetJackpot != null && IsDreamJackpotEligible(_dreamTargetJackpot))
                    _dreamAutoHuntChain = true;
                attack = true;
            }

            bool rangedFiredNow = false;
            bool meleeAttackTrigger = attack;
            if (isRangedWeapon && attack && _heroHp > 0f && _nightmare.TryConsumeHeroAttackCooldown(heroAlive: true))
            {
                rangedFiredNow = true;
                meleeAttackTrigger = false;

                Transform aimedEcho = (_dreamTargetEcho != null
                    && _nightmare.IsEchoAlive(_dreamTargetEcho)
                    && AutoAttackToggleRules.HasVerticalDeltaOk(heroFeet.y, _dreamTargetEcho.position.y)
                    && CombatLineOfSightAndDetour.HasCombatLineOfSight(heroFeet, _dreamTargetEcho.position, _hero, _dreamTargetEcho))
                    ? _dreamTargetEcho
                    : _nightmare.FindBestAutoAttackEcho(heroFeet, heroAttackReach, _hero, t =>
                    {
                        if (!IsDreamEchoEligibleForAuto(t)) return false;
                        Vector3 f = _hero.forward; f.y = 0f;
                        if (f.sqrMagnitude < 0.001f) f = Vector3.forward;
                        Vector3 dtEcho = t.position - heroFeet; dtEcho.y = 0f;
                        return dtEcho.sqrMagnitude <= 0.0025f || Vector3.Angle(f.normalized, dtEcho.normalized) <= 65f;
                    });

                bool aimAtJackpot = aimedEcho == null
                    && _dreamTargetJackpot != null
                    && IsDreamJackpotEligible(_dreamTargetJackpot)
                    && AutoAttackToggleRules.HasVerticalDeltaOk(heroFeet.y, _dreamTargetJackpot.WorldPosition.y)
                    && CombatLineOfSightAndDetour.HasCombatLineOfSight(heroFeet, _dreamTargetJackpot.WorldPosition, _hero, _dreamTargetJackpot.transform);

                Vector3 aimPos = aimedEcho != null
                    ? aimedEcho.position + Vector3.up * 1.35f
                    : (aimAtJackpot
                        ? _dreamTargetJackpot.WorldPosition + Vector3.up * 0.9f
                        : heroFeet + _hero.forward * heroAttackReach + Vector3.up * 1.25f);

                if (aimedEcho != null || aimAtJackpot)
                {
                    Vector3 face = (aimedEcho != null ? aimedEcho.position : _dreamTargetJackpot.WorldPosition) - heroFeet;
                    face.y = 0f;
                    if (face.sqrMagnitude > 0.001f) _hero.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
                }

                int comboStep = _dreamBasicCombo.Advance(comboResetWindow);
                _dreamBasicComboStep = comboStep;
                string basicTag = "basic_" + (comboStep + 1);
                if (_heroAnim != null)
                {
                    string dreamWeaponId = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                        ? _session.PlayerSquad[0].EquippedWeaponId
                        : null;
                    _heroAnim.SyncBasicVisualComboStep(comboStep - 1, DreamBasicComboTracker.StepCount);
                    string clip = KharDunWorldCombatController.ResolveWeaponAwareComboClip(_heroAnim, comboStep, weaponProfile, out var st, dreamWeaponId);
                    _heroAnim.PlayTimedAction(clip, st, CombatTuning.PlayerAdjustedSeconds(CombatTuning.FasterSeconds(0.18f)), basicTag, aimPos, HeroAnimationController.IntraComboBlendSeconds, CombatTuning.PlayerAdjustedPlayback(CombatTuning.FasterPlayback(0.7f)), CombatTuning.PlayerAdjustedPlayback(CombatTuning.FasterPlayback(2.2f)), CombatTuning.PlayerAdjustedSeconds(CombatTuning.FasterSeconds(0.85f)));
                }

                var wpnCtrl = _hero.GetComponent<CharacterWeaponAttachmentController>() ?? _hero.GetComponentInChildren<CharacterWeaponAttachmentController>();
                wpnCtrl?.TriggerWeaponSwingTrail(0.32f, new Color(weaponProfile.PrimaryR, weaponProfile.PrimaryG, weaponProfile.PrimaryB), comboStep == DreamBasicComboTracker.StepCount - 1 ? 1.22f : 1.05f);

                var runner = WeaponBasicProjectileRunner.EnsureFor(this);
                Transform capturedEcho = aimedEcho;
                Vector3 capturedFeet = heroFeet;
                Vector3 capturedFwd = _hero.forward;
                float capturedReach = heroAttackReach;
                if (runner != null)
                {
                    runner.LaunchWeaponBurst(
                        weaponProfile,
                        useOffHand => WeaponBasicProjectileRunner.ResolveWeaponLaunchOrigin(_hero, wpnCtrl, _heroAnim, weaponProfile, aimPos, useOffHand),
                        aimPos,
                        () => capturedEcho != null && _nightmare.IsEchoAlive(capturedEcho) ? capturedEcho.position + Vector3.up * 1.35f : (Vector3?)null,
                        (shotIdx, totalShots, hitPos) =>
                        {
                            float shotDmg = totalShots > 1 ? DreamNightmare.HeroAttackDamage * (1.12f / totalShots) : DreamNightmare.HeroAttackDamage;
                            var wetMod = PlanetDiscover.Core.World.WetEnvironmentElementalRules.EvaluateCurrent(weaponProfile.ImpactElement, basicTag);
                            if (wetMod.IsModified) shotDmg = Mathf.Max(1f, shotDmg * wetMod.DamageMultiplier);
                            if (capturedEcho != null
                                && _nightmare.IsEchoAlive(capturedEcho)
                                && CombatLineOfSightAndDetour.HasCombatLineOfSight(capturedFeet, capturedEcho.position, _hero, capturedEcho))
                            {
                                var echoArc = PlanetDiscover.Core.Combat.TacticalTerrainRules.ComputeArc(
                                    capturedFeet.x, capturedFeet.z,
                                    capturedEcho.position.x, capturedEcho.position.z,
                                    capturedEcho.eulerAngles.y);
                                _nightmare.ApplyRangedHeroHit(capturedEcho, capturedFeet, shotDmg);
                                FloatingDamageNumberSystem.Spawn(hitPos + Vector3.up * 0.45f, Mathf.RoundToInt(shotDmg),
                                    FloatingDamageNumberSystem.ResolveKindFromHit(null, weaponProfile.ImpactElement, weaponProfile.UsesMagicStat),
                                    attackArc: echoArc);
                                if (wetMod.IsModified && !string.IsNullOrEmpty(wetMod.ShortTagPt))
                                    FloatingDamageNumberSystem.Spawn(hitPos + Vector3.up * 1.15f, 0,
                                        wetMod.Affinity == PlanetDiscover.Core.World.WetElementalAffinity.Boosted ? DamagePopupKind.Lightning : DamagePopupKind.Fire,
                                        false, false, wetMod.ShortTagPt);
                            }
                            // Coletor Dourado (Jackpot): o disparo à distância também o acerta se estiver no alcance, no cone e com LoS limpa.
                            if (_nightmare.TryHitJackpotRanged(capturedFeet, capturedFwd, capturedReach, shotDmg))
                                FloatingDamageNumberSystem.Spawn(hitPos + Vector3.up * 0.45f, Mathf.RoundToInt(shotDmg),
                                    FloatingDamageNumberSystem.ResolveKindFromHit(null, weaponProfile.ImpactElement, weaponProfile.UsesMagicStat));
                        },
                        comboStep);
                }
                else
                {
                    if (capturedEcho != null
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(capturedFeet, capturedEcho.position, _hero, capturedEcho))
                        _nightmare.ApplyRangedHeroHit(capturedEcho, capturedFeet, DreamNightmare.HeroAttackDamage);
                    _nightmare.TryHitJackpotRanged(capturedFeet, capturedFwd, capturedReach, DreamNightmare.HeroAttackDamage);
                }
            }

            float dmg = _nightmare.Tick(dt, heroFeet, _heroHp > 0f, p => SampleGround(p), out bool swung, meleeAttackTrigger, _hero.forward);
            // Durante tutoriais/vídeos (InvulnerabilityGuard), o sonho segue vivo sem dano, flash de hit ou morte do herói.
            if (InvulnerabilityGuard.IsInvulnerable) dmg = 0f;
            if (swung && !rangedFiredNow)
            {
                int comboStep = _dreamBasicCombo.Advance(comboResetWindow);
                _dreamBasicComboStep = comboStep;
                string basicTag = "basic_" + (comboStep + 1);
                Vector3 meleeAim = (_dreamTargetEcho != null && _nightmare.IsEchoAlive(_dreamTargetEcho))
                    ? _dreamTargetEcho.position
                    : ((_dreamTargetJackpot != null && IsDreamJackpotEligible(_dreamTargetJackpot))
                        ? _dreamTargetJackpot.WorldPosition
                        : (_hero.position + _hero.forward * 2.2f));
                if (_heroAnim != null)
                {
                    string dreamWeaponId = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                        ? _session.PlayerSquad[0].EquippedWeaponId
                        : null;
                    _heroAnim.SyncBasicVisualComboStep(comboStep - 1, DreamBasicComboTracker.StepCount);
                    string clip = KharDunWorldCombatController.ResolveWeaponAwareComboClip(_heroAnim, comboStep, weaponProfile, out var st, dreamWeaponId);
                    var tempo = weaponProfile != null ? AttackTimingRules.TempoFor(weaponProfile.WeaponKind) : AttackTempoClass.Standard;
                    float desiredImpact = AttackTimingRules.ImpactSecondsFor(
                        DreamNightmare.HeroAttackCooldown,
                        DreamNightmare.HeroAttackCooldown,
                        tempo,
                        finisher: comboStep == DreamBasicComboTracker.StepCount - 1);
                    _heroAnim.PlayCycleAction(clip, st, desiredImpact, DreamNightmare.HeroAttackCooldown, basicTag, meleeAim, HeroAnimationController.IntraComboBlendSeconds);
                }
                var wpnCtrl = _hero.GetComponent<CharacterWeaponAttachmentController>() ?? _hero.GetComponentInChildren<CharacterWeaponAttachmentController>();
                string dreamClassId = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                    ? _session.PlayerSquad[0].ArcanaClassId
                    : null;
                if (PlanetDiscover.Core.Combat.SamuraiFlameBladeRules.ShouldUseSamuraiFlame(dreamClassId))
                    wpnCtrl?.TriggerVolumetricFlameSwing(PlanetDiscover.Core.Combat.SamuraiFlameBladeRules.ResolveForBasicStrike(comboStep), 0.38f);
                else
                    wpnCtrl?.TriggerWeaponSwingTrail(0.30f, null, comboStep == DreamBasicComboTracker.StepCount - 1 ? 1.15f : 1.0f);
            }
            if (dmg > 0f && _heroHp > 0f)
            {
                _heroHp -= dmg;
                _heroAnim?.TriggerDirectionalHit(_hero.position + _hero.forward);
                _hud?.Flash(new Color(0.7f, 0f, 0.1f), 0.35f);
                if (_heroHp <= 0f && DreamWorldRules.DeathWakesWithoutPenalty(Tier))
                {
                    _heroHp = 0f;
                    _deathT = 0f;
                    ClearMapWalkTarget();
                    _dreamBasicCombo.Reset();
                    _dreamBasicComboStep = 0;
                    _heroAnim?.TriggerDeath();
                }
                else if (_heroHp > 0f && AutoAttackToggleState.Enabled && _nightmare != null)
                {
                    var attacker = _nightmare.FindBestAutoAttackEcho(heroFeet, AutoAttackToggleRules.LeashMeters, _hero, IsDreamEchoEligibleForAuto);
                    if (attacker != null)
                    {
                        _dreamTargetEcho = attacker;
                        _dreamTargetJackpot = null;
                        _dreamExplicitClickedEcho = false;
                        _dreamAutoHuntChain = true;
                        _dreamAutoAttackIdleSeconds = AutoAttackToggleRules.ResumeIdleSeconds;
                        ResetDreamStuckTracker();
                    }
                }
            }
            float denom = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null && _session.PlayerSquad[0].MaxHp > 0)
                ? _session.PlayerSquad[0].MaxHp
                : HeroMaxHp;
            _hud?.SetHp(_heroHp / denom);
        }

        private void TickDreamJackpotOnly(float dt, bool allowAttack)
        {
            _dreamBasicCombo.Tick(dt);
            _dreamJackpotAttackCd = Mathf.Max(0f, _dreamJackpotAttackCd - dt);
            if (_hero == null || _dreamTargetJackpot == null) return;
            if (!IsDreamJackpotEligible(_dreamTargetJackpot))
            {
                _dreamTargetJackpot = null;
                ResetDreamStuckTracker();
                return;
            }
            if (!allowAttack || _heroHp <= 0f) return;

            Vector3 heroFeet = _hero.position - Vector3.up * _heroFoot;
            var weaponProfile = ResolveDreamHeroBasicWeaponProfile();
            bool isRangedWeapon = weaponProfile != null && weaponProfile.IsRanged;
            float heroAttackReach = isRangedWeapon
                ? Mathf.Max(DreamNightmare.HeroAttackRange, weaponProfile.ReachMeters)
                : DreamNightmare.HeroAttackRange;

            Vector3 jPos = _dreamTargetJackpot.WorldPosition;
            Vector3 to = jPos - heroFeet;
            to.y = 0f;
            float reach = heroAttackReach + PlanetDiscover.Core.Monsters.JackpotGoblinRules.CollisionRadiusMeters;
            if (to.magnitude > reach) return;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroFeet.y, jPos.y)) return;
            if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(heroFeet, jPos, _hero, _dreamTargetJackpot.transform)) return;
            if (_dreamJackpotAttackCd > 0f) return;

            _dreamJackpotAttackCd = DreamNightmare.HeroAttackCooldown;
            if (to.sqrMagnitude > 0.001f)
                _hero.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);

            float comboResetWindow = DreamNightmare.HeroAttackCooldown + AttackTimingRules.ComboResetSeconds + 0.15f;
            int comboStep = _dreamBasicCombo.Advance(comboResetWindow);
            _dreamBasicComboStep = comboStep;
            string basicTag = "basic_" + (comboStep + 1);
            Vector3 aimPos = jPos + Vector3.up * 0.9f;
            var wpnCtrl = _hero.GetComponent<CharacterWeaponAttachmentController>() ?? _hero.GetComponentInChildren<CharacterWeaponAttachmentController>();
            string dreamWeaponId = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                ? _session.PlayerSquad[0].EquippedWeaponId
                : null;
            if (_heroAnim != null)
            {
                _heroAnim.SyncBasicVisualComboStep(comboStep - 1, DreamBasicComboTracker.StepCount);
                string clip = KharDunWorldCombatController.ResolveWeaponAwareComboClip(_heroAnim, comboStep, weaponProfile, out var st, dreamWeaponId);
                if (isRangedWeapon)
                {
                    _heroAnim.PlayTimedAction(clip, st, CombatTuning.PlayerAdjustedSeconds(CombatTuning.FasterSeconds(0.18f)), basicTag, aimPos, HeroAnimationController.IntraComboBlendSeconds, CombatTuning.PlayerAdjustedPlayback(CombatTuning.FasterPlayback(0.7f)), CombatTuning.PlayerAdjustedPlayback(CombatTuning.FasterPlayback(2.2f)), CombatTuning.PlayerAdjustedSeconds(CombatTuning.FasterSeconds(0.85f)));
                }
                else
                {
                    var tempo = weaponProfile != null ? AttackTimingRules.TempoFor(weaponProfile.WeaponKind) : AttackTempoClass.Standard;
                    float desiredImpact = AttackTimingRules.ImpactSecondsFor(
                        DreamNightmare.HeroAttackCooldown,
                        DreamNightmare.HeroAttackCooldown,
                        tempo,
                        finisher: comboStep == DreamBasicComboTracker.StepCount - 1);
                    _heroAnim.PlayCycleAction(clip, st, desiredImpact, DreamNightmare.HeroAttackCooldown, basicTag, aimPos, HeroAnimationController.IntraComboBlendSeconds);
                }
            }

            var capturedJackpot = _dreamTargetJackpot;
            if (isRangedWeapon)
            {
                wpnCtrl?.TriggerWeaponSwingTrail(0.32f, new Color(weaponProfile.PrimaryR, weaponProfile.PrimaryG, weaponProfile.PrimaryB), comboStep == DreamBasicComboTracker.StepCount - 1 ? 1.22f : 1.05f);
                var runner = WeaponBasicProjectileRunner.EnsureFor(this);
                Vector3 capturedFeet = heroFeet;
                if (runner != null)
                {
                    runner.LaunchWeaponBurst(
                        weaponProfile,
                        useOffHand => WeaponBasicProjectileRunner.ResolveWeaponLaunchOrigin(_hero, wpnCtrl, _heroAnim, weaponProfile, aimPos, useOffHand),
                        aimPos,
                        () => capturedJackpot != null && IsDreamJackpotEligible(capturedJackpot) ? capturedJackpot.WorldPosition + Vector3.up * 0.9f : (Vector3?)null,
                        (shotIdx, totalShots, hitPos) =>
                        {
                            if (capturedJackpot == null || !capturedJackpot.IsTargetable) return;
                            if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(capturedFeet, capturedJackpot.WorldPosition, _hero, capturedJackpot.transform)) return;
                            float shotDmg = totalShots > 1 ? DreamNightmare.HeroAttackDamage * (1.12f / totalShots) : DreamNightmare.HeroAttackDamage;
                            int dmgInt = Mathf.Max(1, Mathf.RoundToInt(shotDmg));
                            if (capturedJackpot.ApplyDamage(dmgInt, false) > 0)
                                FloatingDamageNumberSystem.Spawn(hitPos + Vector3.up * 0.45f, dmgInt,
                                    FloatingDamageNumberSystem.ResolveKindFromHit(null, weaponProfile.ImpactElement, weaponProfile.UsesMagicStat));
                        },
                        comboStep);
                    return;
                }
            }
            else
            {
                string dreamClassId = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                    ? _session.PlayerSquad[0].ArcanaClassId
                    : null;
                if (PlanetDiscover.Core.Combat.SamuraiFlameBladeRules.ShouldUseSamuraiFlame(dreamClassId))
                    wpnCtrl?.TriggerVolumetricFlameSwing(PlanetDiscover.Core.Combat.SamuraiFlameBladeRules.ResolveForBasicStrike(comboStep), 0.38f);
                else
                    wpnCtrl?.TriggerWeaponSwingTrail(0.30f, null, comboStep == DreamBasicComboTracker.StepCount - 1 ? 1.15f : 1.0f);
            }

            int dealt = Mathf.Max(1, Mathf.RoundToInt(DreamNightmare.HeroAttackDamage));
            if (capturedJackpot.ApplyDamage(dealt, false) > 0)
            {
                DamagePopupKind popupKind = weaponProfile != null
                    ? FloatingDamageNumberSystem.ResolveKindFromHit(null, weaponProfile.ImpactElement, weaponProfile.UsesMagicStat)
                    : DamagePopupKind.Physical;
                FloatingDamageNumberSystem.Spawn(aimPos + Vector3.up * 0.45f, dealt, popupKind);
            }
        }

        // ------------------------------------------------------------------ companheiros (física real 3D)
        private void TickCompanions(float dt)
        {
            if (_partner != null)
                TickPartnerPhysics(dt);

            if (_pet != null && _session != null)
            {
                if (_pet.WalkableConstraint == null)
                    _pet.WalkableConstraint = IsDreamPointWalkableForPet;
                _pet.UpdateLiveForActor(_session, _hero, SampleDreamPetGroundY, dt, true, Tier == DreamTier.Pesadelo);
            }
        }

        private void TickPartnerPhysics(float dt)
        {
            var heroFeet = _hero.position - Vector3.up * _heroFoot;
            var pfeet = _partner.position - Vector3.up * _partnerFoot;
            Vector3 targetFeet = ResolvePartnerFollowTarget(heroFeet, pfeet);

            var to = targetFeet - pfeet;
            to.y = 0f;
            float dist = to.magnitude;
            float heroFlatDist = Vector2.Distance(new Vector2(heroFeet.x, heroFeet.z), new Vector2(pfeet.x, pfeet.z));

            // Teleporte / queda no vazio / preso longe: reposiciona sobre piso sólido validado ao lado do herói
            bool fellIntoVoid = pfeet.y < World.KillY || (!SampleWalkableFloor(pfeet + Vector3.up * 1.2f, out _, 18f) && pfeet.y < heroFeet.y - 16f);
            if (heroFlatDist > 26f || fellIntoVoid || (_partnerStuckTimer > 3.5f && heroFlatDist > 7f))
            {
                Vector3 safeFeet = ResolvePartnerSafeSpawnFeet(heroFeet);
                _partner.position = safeFeet + Vector3.up * _partnerFoot;
                _partnerVy = 0f;
                _partnerGrounded = true;
                _partnerStuckTimer = 0f;
                _partnerLastSafe = safeFeet;
                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_partnerAnim, Vector3.zero, safeFeet.y, dt, false);
                return;
            }

            // 1) Verifica zonas de gravidade (colunas de levitação e campos de queda lenta — idêntico ao herói)
            bool inLift = false, slowFall = false;
            float liftTop = 0f;
            foreach (var z in World.GravityZones)
            {
                var d = pfeet - z.Center;
                float h = new Vector2(d.x, d.z).magnitude;
                if (h > z.Radius) continue;
                if (z.Lift && d.y > -1.5f && d.y < z.Height + 2f) { inLift = true; liftTop = z.Center.y + z.Height; }
                if (!z.Lift && pfeet.y >= DreamWorldBuilder.Sea.y - 1.5f && d.y > -40f && d.y < z.Height) slowFall = true;
            }

            // 2) Passo horizontal com colisão física em paredes/colunas (SphereCast), limite de degrau e proteção de abismo
            Vector3 desiredVel = Vector3.zero;
            if (dist > 0.42f)
            {
                float speed = Mathf.Clamp(dist * 2.5f, 1.0f, EffectiveSprintSpeed);
                desiredVel = (to / dist) * speed;
            }

            // Separação física suave para o parceiro nunca fundir o corpo com o herói
            Vector3 fromHero = pfeet - heroFeet;
            fromHero.y = 0f;
            float hd = fromHero.magnitude;
            if (hd > 1e-4f && hd < CompanionHeroClearance)
                desiredVel += (fromHero / hd) * ((CompanionHeroClearance - hd) * 5.5f);

            Vector3 prevFeet = pfeet;
            Vector3 step = desiredVel * dt;
            if (step.sqrMagnitude > 1e-6f)
            {
                Vector3 dir = step.normalized;
                float stepDist = step.magnitude;
                if (Physics.SphereCast(pfeet + Vector3.up * 0.95f, CompanionRadius, dir, out var wallHit, stepDist + 0.28f, GroundMask, QueryTriggerInteraction.Ignore)
                    && wallHit.normal.y < 0.55f)
                {
                    var n = wallHit.normal; n.y = 0f;
                    if (n.sqrMagnitude > 1e-5f)
                    {
                        n.Normalize();
                        step -= n * Vector3.Dot(step, n); // desliza ao longo da parede/pilar sem atravessar
                    }
                }

                Vector3 cand = pfeet + step;
                bool hasNextFloor = SampleWalkableFloor(new Vector3(cand.x, pfeet.y + CompanionMaxStepUp + 0.15f, cand.z), out float nextFloorY, 16f);
                bool stepTooHigh = hasNextFloor && (nextFloorY - pfeet.y > CompanionMaxStepUp);
                bool cliffAhead = _partnerGrounded && !inLift && _grounded
                                  && (!hasNextFloor || (pfeet.y - nextFloorY > CompanionMaxSafeDrop));
                float candBaseY = hasNextFloor ? Mathf.Max(pfeet.y, nextFloorY) : pfeet.y;
                var dreamIgnore = RefreshDreamActorIgnore();
                bool blockedByCapsule = CharacterCollisionSweep.IsMoveBlockedBySolid(
                    pfeet, cand, candBaseY, CompanionRadius * 0.85f, 1.55f, CompanionMaxStepUp, dreamIgnore);

                if (!stepTooHigh && !cliffAhead && !blockedByCapsule)
                {
                    pfeet.x = cand.x;
                    pfeet.z = cand.z;
                }
                else
                {
                    // Tenta deslizar eixo por eixo (X ou Z) respeitando parede e borda de plataforma
                    bool moved = false;
                    for (int a = 0; a < 2; a++)
                    {
                        float ax = a == 0 ? step.x : 0f;
                        float az = a == 1 ? step.z : 0f;
                        if (ax * ax + az * az < 1e-6f) continue;
                        Vector3 ac = new Vector3(pfeet.x + ax, pfeet.y, pfeet.z + az);
                        bool ah = SampleWalkableFloor(new Vector3(ac.x, pfeet.y + CompanionMaxStepUp + 0.15f, ac.z), out float afy, 16f);
                        bool aHigh = ah && (afy - pfeet.y > CompanionMaxStepUp);
                        bool aCliff = _partnerGrounded && !inLift && _grounded && (!ah || pfeet.y - afy > CompanionMaxSafeDrop);
                        float aBaseY = ah ? Mathf.Max(pfeet.y, afy) : pfeet.y;
                        bool aCap = CharacterCollisionSweep.IsMoveBlockedBySolid(
                            pfeet, ac, aBaseY, CompanionRadius * 0.85f, 1.55f, CompanionMaxStepUp, dreamIgnore);
                        if (!aHigh && !aCliff && !aCap)
                        {
                            pfeet.x = ac.x;
                            pfeet.z = ac.z;
                            moved = true;
                            break;
                        }
                    }
                    if (!moved && dist > 1.8f)
                        _partnerStuckTimer += dt;
                }
            }

            Vector3 actualHoriz = new Vector3(pfeet.x - prevFeet.x, 0f, pfeet.z - prevFeet.z);
            Vector3 actualVel = dt > 1e-5f ? actualHoriz / dt : Vector3.zero;
            if (actualHoriz.magnitude > 0.01f)
                _partnerStuckTimer = Mathf.Max(0f, _partnerStuckTimer - dt * 2f);

            // 3) Gravidade real e assentamento sólido no piso (ZERO flutuação no ar!)
            bool hasGround = SampleWalkableFloor(pfeet + Vector3.up * (CompanionMaxStepUp + 0.15f), out float groundY, 120f);
            if (hasGround && groundY > pfeet.y + CompanionMaxStepUp + 0.05f)
                hasGround = false;

            if (inLift)
            {
                float targetVy = pfeet.y < liftTop ? 7f : 0.6f * Mathf.Sin(Time.time * 2f);
                _partnerVy = Mathf.MoveTowards(_partnerVy, targetVy, 18f * dt);
                _partnerGrounded = false;
                pfeet.y += _partnerVy * dt;
            }
            else if (hasGround && _partnerGrounded && groundY >= pfeet.y - 0.42f && groundY <= pfeet.y + CompanionMaxStepUp + 0.05f)
            {
                // Subida/descida suave em degraus e rampas sem atravessar piso
                pfeet.y = Mathf.MoveTowards(pfeet.y, groundY, 10f * dt);
                _partnerVy = 0f;
                _partnerGrounded = true;
                _partnerLastSafe = pfeet;
            }
            else
            {
                _partnerVy -= Gravity * dt;
                if (slowFall) _partnerVy = Mathf.Max(_partnerVy, -2.2f);
                pfeet.y += _partnerVy * dt;
                if (hasGround && pfeet.y <= groundY + 0.04f && _partnerVy <= 0.5f)
                {
                    pfeet.y = groundY;
                    _partnerVy = 0f;
                    _partnerGrounded = true;
                    _partnerLastSafe = pfeet;
                }
                else
                {
                    _partnerGrounded = false;
                }
            }

            // 3b) Separação rígida pós-passo (nunca permite Herói e Valerius permanecerem fundidos na mesma cota)
            if (Mathf.Abs(pfeet.y - heroFeet.y) < 1.8f)
            {
                float heroR = PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius;
                float partR = WorldCharacterBodyConflictResolver.ResolveCompanionRadius(_partner);
                float minSep = heroR + partR;
                float sdx = pfeet.x - heroFeet.x;
                float sdz = pfeet.z - heroFeet.z;
                float sDistSq = sdx * sdx + sdz * sdz;
                if (sDistSq < minSep * minSep)
                {
                    float sDist = Mathf.Sqrt(sDistSq);
                    float nx = sDist > 1e-4f ? sdx / sDist : -_hero.forward.x;
                    float nz = sDist > 1e-4f ? sdz / sDist : -_hero.forward.z;
                    float push = (minSep - sDist) + PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.SeparationEpsilon;
                    if (PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.TryPickClearDisplacement(
                            pfeet.x, pfeet.z, nx * push, nz * push,
                            (cx, cz) =>
                            {
                                bool ch = SampleWalkableFloor(new Vector3(cx, pfeet.y + CompanionMaxStepUp + 0.15f, cz), out float cfy, 16f);
                                if (!ch || cfy - pfeet.y > CompanionMaxStepUp) return false;
                                if (_partnerGrounded && !inLift && (pfeet.y - cfy > CompanionMaxSafeDrop)) return false;
                                float cBase = Mathf.Max(pfeet.y, cfy);
                                return !CharacterCollisionSweep.IsMoveBlockedBySolid(
                                    pfeet, new Vector3(cx, cBase, cz), cBase, CompanionRadius * 0.85f, 1.55f, CompanionMaxStepUp, RefreshDreamActorIgnore());
                            },
                            out float rx, out float rz))
                    {
                        pfeet.x = rx;
                        pfeet.z = rz;
                    }
                }
            }

            _partner.position = pfeet + Vector3.up * _partnerFoot;

            Vector3 face = actualVel.sqrMagnitude > 0.12f ? actualVel : (_hero.forward);
            face.y = 0f;
            if (face.sqrMagnitude > 0.001f)
                _partner.rotation = Quaternion.Slerp(_partner.rotation, Quaternion.LookRotation(face.normalized), 10f * dt);

            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                _partnerAnim,
                _partnerGrounded ? actualVel : actualVel * 0.45f,
                pfeet.y,
                dt,
                actualVel.magnitude > EffectiveWalkSpeed * 1.15f,
                EffectiveWalkSpeed);
        }

        private Vector3 ResolvePartnerFollowTarget(Vector3 heroFeet, Vector3 currentPartnerFeet)
        {
            Vector3 fwd = _hero.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

            // Histerese de lado para evitar ziguezague desnecessário atrás do herói
            float curSide = Vector3.Dot(currentPartnerFeet - heroFeet, right);
            if (Mathf.Abs(curSide) > 0.65f) _partnerSideSign = Mathf.Sign(curSide);

            Vector3[] slots =
            {
                heroFeet - fwd * 0.85f + right * (1.85f * _partnerSideSign),
                heroFeet - fwd * 0.85f - right * (1.85f * _partnerSideSign),
                heroFeet - fwd * 1.75f,
                heroFeet - fwd * 1.15f
            };
            var dreamIgnore = RefreshDreamActorIgnore();
            for (int i = 0; i < slots.Length; i++)
            {
                var c = slots[i];
                if (SampleWalkableFloor(new Vector3(c.x, heroFeet.y + 1.8f, c.z), out float gy, 5.5f)
                    && Mathf.Abs(gy - heroFeet.y) <= 2.6f
                    && !CharacterCollisionSweep.IsBlockedAt(c, gy, CompanionRadius * 0.85f, 1.55f, CompanionMaxStepUp, dreamIgnore))
                {
                    return new Vector3(c.x, gy, c.z);
                }
            }
            return heroFeet;
        }

        private Vector3 ResolvePartnerSafeSpawnFeet(Vector3 heroFeet)
        {
            Vector3 cand = ResolvePartnerFollowTarget(heroFeet, heroFeet);
            if (SampleWalkableFloor(new Vector3(cand.x, heroFeet.y + 2.5f, cand.z), out float gy, 10f))
                return new Vector3(cand.x, gy, cand.z);
            if (SampleWalkableFloor(new Vector3(heroFeet.x, heroFeet.y + 2.5f, heroFeet.z), out float hgy, 12f))
                return new Vector3(heroFeet.x, hgy, heroFeet.z);
            return _partnerLastSafe != Vector3.zero ? _partnerLastSafe : heroFeet;
        }

        private bool IsDreamPointWalkableForPet(Vector3 flatPos)
        {
            if (_hero == null) return false;
            float refY = _hero.position.y - _heroFoot;
            if (!SampleWalkableFloor(new Vector3(flatPos.x, refY + 2.0f, flatPos.z), out float gy, 7.0f))
                return false;
            if (Mathf.Abs(gy - refY) > CompanionMaxSafeDrop)
                return false;
            return !CharacterCollisionSweep.IsBlockedAt(flatPos, gy, 0.26f, 0.96f, 0.42f, RefreshDreamActorIgnore());
        }

        private float SampleDreamPetGroundY(Vector3 worldPos)
        {
            float refY = _hero != null ? (_hero.position.y - _heroFoot) : worldPos.y;
            if (SampleWalkableFloor(new Vector3(worldPos.x, refY + 2.2f, worldPos.z), out float gy, 24f))
                return gy;
            if (SampleGround(new Vector3(worldPos.x, refY + 2.2f, worldPos.z), 40f) is float anyY)
                return anyY;
            return refY;
        }

        // ------------------------------------------------------------------ sono / acordar
        private void LockExitForBeamToMotherShip()
        {
            if (_beamToMotherShipStarted) return;
            _beamToMotherShipStarted = true;
            _dreamBasicCombo.Reset();
            _dreamBasicComboStep = 0;
            ClearDreamInputGates();
            _nightmare?.Clear();
            DreamWorldState.End();
            DreamWorldState.ClearTicket();
            KharDunSceneRuntimeController.PendingDreamReturn = default;
        }

        private void TickSleep(float dt)
        {
            if (_waking || IsBeamingToMotherShip) return;
            SleepRemaining -= dt;
            float warn = DreamWorldRules.WakeWarningAlpha(SleepRemaining, Time.time);
            if (_hud != null)
            {
                _hud.SetSleep(SleepTotal > 0f ? SleepRemaining / SleepTotal : 0f, SleepRemaining);
                _hud.SetWarning(warn);
                if (SleepRemaining < DreamWorldRules.WakeWarningSeconds && SleepRemaining + dt >= DreamWorldRules.WakeWarningSeconds) _hud.ShowLine(L(DreamLines.WakeSoon), 2.5f);
            }
            if (_vignette != null) _vignette.intensity.Override(Mathf.Min(_pal != null ? _pal.Vignette : 0.22f, 0.22f) + 0.25f * warn);
            if (DreamWorldRules.ShouldWake(SleepRemaining)) BeginWake(DreamWakeReason.Timer);
        }

        public void BeginWake(DreamWakeReason reason)
        {
            if (_waking || IsBeamingToMotherShip) return;
            _waking = true;
            _dreamBasicCombo.Reset();
            _dreamBasicComboStep = 0;
            ClearDreamInputGates();
            _nightmare?.Clear();
            if (!DreamWorldDirector.Wake(reason))
            {
                _waking = false;
                Debug.Log("[Dream] Acordar sem sonho ativo (cena aberta direto) — permanecendo.");
            }
        }

        private float _dreamCamAutoFollowGrace;

        // ------------------------------------------------------------------ câmera
        private void UpdateCamera(float dt)
        {
            if (_cam == null || _hero == null) return;
            var mouse = Mouse.current;
            if (!IsDreamMenuOpen && !UIInputBlocker.IsModalOpen)
            {
                bool manualOrbit = false;
                Vector2 orbit = CameraOrbitInput.Poll().OrbitDelta;
                if (orbit.sqrMagnitude > 0f)
                {
                    _camYaw = CameraOrbitRules.ApplyYaw(_camYaw, orbit.x);
                    _camPitch = CameraOrbitRules.ApplyPitch(_camPitch, orbit.y, -15f, 70f);
                    manualOrbit = true;
                }
                if (!UIInputBlocker.AreGameplayKeysBlocked)
                {
                    if (GameInputBindings.IsHeld(GameInputAction.CameraLeft)) { _camYaw -= 90f * dt; manualOrbit = true; }
                    if (GameInputBindings.IsHeld(GameInputAction.CameraRight)) { _camYaw += 90f * dt; manualOrbit = true; }
                }

                Vector3 heroFwd = _hero.forward;
                heroFwd.y = 0f;
                bool hasCombatTarget = _dreamTargetEcho != null || _dreamTargetJackpot != null;
                bool heroMoving = DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.02f || hasCombatTarget || _hasMapWalkTarget;
                CameraAutoFollowRules.StepFluidFollow(
                    GameSettingsManager.CameraMode,
                    dt,
                    manualOrbit,
                    heroMoving,
                    inCombat: hasCombatTarget,
                    heroFwd,
                    heroMoving ? heroFwd : Vector3.zero,
                    ref _dreamCamAutoFollowGrace,
                    ref _camYaw,
                    ref _camPitch,
                    CameraAutoFollowRules.IdealPitchDegrees);

                if (mouse != null && !UIInputBlocker.IsWorldPointerBlocked)
                {
                    float s = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(s) > 0.01f) _camDist = Mathf.Clamp(_camDist - Mathf.Sign(s) * 0.8f, 3.5f, 13f);
                }
            }
            else
            {
                CameraOrbitInput.Poll();
            }
            PlaceCamera(Mathf.Clamp01(dt * 10f));
        }

        private void SnapCamera() => PlaceCamera(1f);

        private float _dreamSmartPitchLift;
        private float _dreamSmartYawOffset;
        private float _dreamSmartDist = float.NaN;
        private readonly SmartCameraOccluderFader _dreamOccluderFader = new SmartCameraOccluderFader();
        private readonly Transform[] _dreamCamIgnore = new Transform[1];

        private void PlaceCamera(float lerp)
        {
            if (_cam == null || _hero == null) return;
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;
            var pivot = feet + Vector3.up * 1.65f;
            float floorMinY = feet.y + 0.42f;
            float emergencyFloor = Mathf.Min(_camDist, CameraCollisionRules.EmergencyMinDistance);
            _dreamCamIgnore[0] = _hero;
            CameraCollisionRules.ResolveSmartCameraPoseIntelligent(
                pivot, _camYaw, _camPitch, _camDist, 1.8f, emergencyFloor,
                _dreamSmartYawOffset, _dreamCamIgnore, out float smartYawOffset, out float smartPitch, out float smartDist,
                floorMinY: floorMinY);
            float targetLift = Mathf.Max(0f, smartPitch - _camPitch);
            float dt = Time.unscaledDeltaTime;
            _dreamSmartYawOffset = lerp >= 0.999f
                ? smartYawOffset
                : CameraCollisionRules.SmoothSmartYawOffset(_dreamSmartYawOffset, smartYawOffset, dt);
            _dreamSmartPitchLift = lerp >= 0.999f
                ? targetLift
                : CameraCollisionRules.SmoothSmartPitchOffset(_dreamSmartPitchLift, targetLift, dt);
            float effYaw = _camYaw + _dreamSmartYawOffset;
            float effPitch = Mathf.Clamp(_camPitch + _dreamSmartPitchLift, -12f, CameraCollisionRules.MaxSmartPitchDegrees);
            Vector3 effFullPos = CameraCollisionRules.ComputeCandidateCameraPosition(pivot, effYaw, effPitch, _camDist, floorMinY);
            float liveBlocked = CameraCollisionRules.ResolveLineOfSightDistance(pivot, effFullPos, emergencyFloor, _dreamCamIgnore);
            float targetDist = Mathf.Min(smartDist, liveBlocked);
            _dreamSmartDist = lerp >= 0.999f || float.IsNaN(_dreamSmartDist)
                ? targetDist
                : CameraCollisionRules.SmoothDistance(_dreamSmartDist, targetDist, dt);

            Vector3 delta = effFullPos - pivot;
            float fullLen = delta.magnitude;
            float dist = _dreamSmartDist;
            Vector3 want = fullLen > 0.05f ? pivot + (delta / fullLen) * Mathf.Min(dist, fullLen) : effFullPos;
            var back = (want - pivot).sqrMagnitude > 0.0001f ? (want - pivot).normalized : Vector3.back;
            if (Physics.SphereCast(pivot, 0.3f, back, out var hit, dist, GroundMask, QueryTriggerInteraction.Ignore))
                want = pivot + back * Mathf.Max(emergencyFloor, hit.distance - 0.1f);
            if (want.y < floorMinY) want.y = floorMinY;
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, want, lerp);
            _cam.transform.rotation = Quaternion.LookRotation(pivot - _cam.transform.position, Vector3.up);
            _dreamOccluderFader.Update(_cam, feet, pivot, _dreamCamIgnore, lerp >= 0.999f);
        }

        // ------------------------------------------------------------------ decoração viva
        public void AnimateWorld(float dt)
        {
            float t = Application.isPlaying ? Time.time : 0f;
            for (int i = 0; i < World.Spinners.Count; i++)
                if (World.Spinners[i] != null) World.Spinners[i].Rotate(World.SpinnerAxes[i], World.SpinnerSpeeds[i] * dt, Space.World);
            for (int i = 0; i < World.Bobbers.Count; i++)
                if (World.Bobbers[i] != null) World.Bobbers[i].position = World.BobberBase[i] + Vector3.up * Mathf.Sin(t * 0.6f + i * 1.7f) * 0.6f;
            if (World.Whale != null)
            {
                float a = t * 0.03f;
                World.Whale.position = new Vector3(Mathf.Cos(a) * 230f, 95f + Mathf.Sin(a * 3f) * 6f, Mathf.Sin(a) * 230f);
                World.Whale.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0.05f, Mathf.Cos(a)));
            }
        }

        // ------------------------------------------------------------------ pré-carregamento (acordar)
        private bool CollectPreloadCandidates(List<PreloadCandidate> into, out bool heavy)
        {
            heavy = _nightmare != null && _nightmare.Alive > 0;
            var t = DreamWorldState.Ticket;
            if (!DreamWorldState.IsDreaming || !t.IsValid || _waking || IsBeamingToMotherShip) return false;
            // "distância" = segundos de sono restantes: o vídeo dream_wake fica sempre preparado; a cena de volta
            // só estaciona nos últimos ~25 s (e nunca em combate) — o despertar por timer fica instantâneo.
            into.Add(new PreloadCandidate
            {
                Id = "dream_wake_video", SceneName = t.SceneName, MapId = DreamWorldRules.MapIdWake,
                Distance = 0f, StartRadius = ScenePreloadRules.CampStartRadius,
                Available = true, Approaching = false, AllowSceneLoad = false,
            });
            into.Add(new PreloadCandidate
            {
                Id = "dream_wake_scene", SceneName = t.SceneName, MapId = DreamWorldRules.MapIdWake,
                Distance = Mathf.Max(0f, SleepRemaining), StartRadius = ScenePreloadRules.MinStartRadius,
                Available = true, Approaching = true, AllowSceneLoad = Tier != DreamTier.Pesadelo,
            });
            return true;
        }

        // ------------------------------------------------------------------ captura (EditMode)
        /// <summary>Coloca câmera num ponto (captura offscreen). Também posiciona o herói lá quando pedido.</summary>
        public void CaptureLook(Vector3 camPos, Vector3 lookAt, float fov = 55f)
        {
            if (_cam == null) return;
            _cam.fieldOfView = fov;
            _cam.transform.position = camPos;
            _cam.transform.rotation = Quaternion.LookRotation(lookAt - camPos, Vector3.up);
            UpdateActorLights(true);
        }

        public void CapturePlaceHero(Vector3 feet, float yaw)
        {
            if (_hero == null) return;
            float g = SampleGround(feet + Vector3.up * 3f) ?? feet.y;
            _hero.position = new Vector3(feet.x, g + _heroFoot, feet.z); _hero.rotation = Quaternion.Euler(0, yaw, 0);
            if (_partner != null)
            {
                var pp = _hero.position - _hero.forward * 0.4f + _hero.right * 2.0f;
                float pg = SampleGround(pp + Vector3.up * 3f) ?? g;
                _partner.position = new Vector3(pp.x, pg + _partnerFoot, pp.z); _partner.rotation = _hero.rotation;
            }
        }

        public void CaptureRevealBridges()
        {
            foreach (var r in _hiddenBridgeRenderers) if (r != null) { r.enabled = true; r.sharedMaterial.SetFloat("_Reveal", 1f); }
        }

        public void CaptureSpawnEchoes(Vector3 near, int n)
        {
            if (_nightmare == null) _nightmare = new DreamNightmare(World, World.DynamicRoot);
            for (int i = 0; i < n; i++)
            {
                float a = i * 1.3f; var p = near + new Vector3(Mathf.Cos(a) * (4f + i), 3f, Mathf.Sin(a) * (4f + i));
                float g = SampleGround(p) ?? near.y; _nightmare.SpawnAt(new Vector3(p.x, g, p.z));
            }
        }
    }
}
