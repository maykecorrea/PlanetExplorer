using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.Loading;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Loading;
using PlanetDiscover.Presentation.UI;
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
    public sealed class DreamWorldSceneRuntimeController : MonoBehaviour
    {
        [Header("Sem sonho ativo (abrir a cena direto / capturas)")]
        public DreamTier DebugTier = DreamTier.Errante;
        public int DebugCrystals = 1;

        public const string ValeriusModelResourcePath = "Models/Characters/Legendaries/Legendary_02_ValeriusKorr";
        public const float WalkSpeed = 5.2f, SprintSpeed = 9.5f, Gravity = 24f, HeroMaxHp = 200f;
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
        private float _revealK;
        private Vector3 _lastSafe, _prevHeroPos;
        private float _safeTimer;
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
            }
            if (Tier == DreamTier.Pesadelo) _nightmare = new DreamNightmare(World, World.DynamicRoot);

            DreamWorldState.ForcedAwake += OnForcedAwake;
            if (Application.isPlaying) LoadingPreloadDirector.Ensure()?.RegisterSource(this, CollectPreloadCandidates);
            World.Log.Add($"[Dream] tier={Tier} crystals={Crystals} sleep={SleepTotal:0}s partner={_partner != null}");
            Ready = true;
            Debug.Log(string.Join("\n", World.Log));
        }

        private void OnDestroy()
        {
            DreamWorldState.ForcedAwake -= OnForcedAwake;
            LoadingSceneReadyGate.Release(this);
            if (LoadingPreloadDirector.Instance != null) LoadingPreloadDirector.Instance.UnregisterSource(this);
            if (_profile != null) DreamWorldBuilder.Kill(_profile);
            DreamMaterials.ReleaseAll();
        }

        private void OnForcedAwake()
        {
            // load de save no meio do sonho: o save restaura a cena — só limpamos o estado local
            _waking = true;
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
            _cam.nearClipPlane = 0.15f; _cam.farClipPlane = 900f; _cam.fieldOfView = 55f;
            var data = _cam.GetComponent<UniversalAdditionalCameraData>() ?? _cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            data.requiresDepthTexture = true; // névoa em camadas e god rays fazem fade suave pela profundidade

            var p = _pal ?? DreamPalette.For(Tier);
            var vgo = new GameObject("DreamVolume"); vgo.transform.SetParent(transform, false);
            _volume = vgo.AddComponent<Volume>(); _volume.isGlobal = true; _volume.priority = 50;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>(); _profile.name = "DreamProfile";
            var bloom = _profile.Add<Bloom>(true);
            bloom.intensity.Override(p.BloomIntensity); bloom.threshold.Override(1.0f); bloom.scatter.Override(0.7f); bloom.tint.Override(p.BloomTint);
            var tone = _profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var ca = _profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(p.Exposure); ca.contrast.Override(p.Contrast); ca.saturation.Override(p.Saturation); ca.colorFilter.Override(p.ColorFilter);
            // tom dividido: sombras na cor-base da fase, luzes no acento complementar (dourado / prata / âmbar)
            var split = _profile.Add<SplitToning>(true);
            split.shadows.Override(p.SplitShadows); split.highlights.Override(p.SplitHighlights); split.balance.Override(-15f);
            var smh = _profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.92f, 0.92f, 0.96f, -0.12f)); smh.midtones.Override(new Vector4(1f, 1f, 1f, 0.02f)); smh.highlights.Override(new Vector4(1f, 1f, 1f, 0f));
            _vignette = _profile.Add<Vignette>(true);
            _vignette.intensity.Override(p.Vignette); _vignette.smoothness.Override(0.5f); _vignette.color.Override(p.VignetteColor);
            var chroma = _profile.Add<ChromaticAberration>(true); chroma.intensity.Override(p.Chroma);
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
                var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule); cap.name = "DreamHero_Fallback";
                cap.transform.SetParent(World.Root, false); _hero = cap.transform; _heroFoot = 1f; PrepActor(_hero);
                _hero.position = new Vector3(spawn.x, g + 1f, spawn.z);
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
            }
            SnapCamera();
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
            else { go = GameObject.CreatePrimitive(PrimitiveType.Capsule); go.transform.SetParent(World.Root, false); }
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
            anim.ApplyProfile("grao_arquiteto_lamina", combatStance: false);
            anim.SetCombatStance(false, playTransitionAnim: false);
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

        public static float? SampleGround(Vector3 from, float maxDown = 120f)
        {
            if (Physics.Raycast(from, Vector3.down, out var hit, maxDown, GroundMask, QueryTriggerInteraction.Ignore)) return hit.point.y;
            return null;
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
            if (_hero == null || _waking) { UpdateCamera(dt); return; }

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
            if (_pendingTeleport != null && (_hud == null || _hud.FlashAtPeak)) DoTeleport(_pendingTeleport);

            Vector3 move = Vector3.zero; bool sprint = false;
            if (!talking && _pendingTeleport == null)
            {
                var kb = Keyboard.current;
                float f = (GameInputBindings.IsHeld(GameInputAction.MoveForward) ? 1f : 0f) - (GameInputBindings.IsHeld(GameInputAction.MoveBack) ? 1f : 0f);
                float r = (GameInputBindings.IsHeld(GameInputAction.MoveRight) ? 1f : 0f) - (GameInputBindings.IsHeld(GameInputAction.MoveLeft) ? 1f : 0f);
                var fwd = Quaternion.Euler(0, _camYaw, 0) * Vector3.forward; var right = Quaternion.Euler(0, _camYaw, 0) * Vector3.right;
                move = fwd * f + right * r; if (move.sqrMagnitude > 1f) move.Normalize();
                sprint = kb != null && (kb.leftShiftKey.isPressed || GameInputBindings.IsHeld(GameInputAction.SprintDodge));
            }
            MoveHero(move * (sprint ? SprintSpeed : WalkSpeed), dt, sprint);
            CheckWalkTeleporters();
            TickInteractions(dt);
            TickLucidRing();
            TickNightmare(dt);
            TickCompanions(dt);
            TickRegionName();
            UpdateCamera(dt);
            _prevHeroPos = _hero.position;
        }

        private void MoveHero(Vector3 vel, float dt, bool sprint)
        {
            var pos = _hero.position; var feet = pos - Vector3.up * _heroFoot;
            var step = vel * dt;
            if (step.sqrMagnitude > 1e-6f)
            {
                var dir = step.normalized; float dist = step.magnitude;
                if (Physics.SphereCast(feet + Vector3.up * 1.0f, 0.38f, dir, out var hit, dist + 0.25f, GroundMask, QueryTriggerInteraction.Ignore) && hit.normal.y < 0.55f)
                {
                    var n = hit.normal; n.y = 0f; n.Normalize();
                    step -= n * Vector3.Dot(step, n); // desliza na parede
                }
                feet += step;
                _hero.rotation = Quaternion.Slerp(_hero.rotation, Quaternion.LookRotation(dir), 12f * dt);
            }

            // gravidade estranha: colunas que levantam / campos de queda lenta
            bool inLift = false, slowFall = false; float liftTop = 0f;
            foreach (var z in World.GravityZones)
            {
                var d = feet - z.Center; float h = new Vector2(d.x, d.z).magnitude;
                if (h > z.Radius) continue;
                if (z.Lift && d.y > -1.5f && d.y < z.Height + 2f) { inLift = true; liftTop = z.Center.y + z.Height; }
                if (!z.Lift && d.y > -40f && d.y < z.Height) slowFall = true;
            }

            float? ground = GroundUnder(feet);
            if (inLift)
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
                feet.y = ground.Value; _vy = 0f; _grounded = true;
                _safeTimer += dt;
                if (_safeTimer > 0.6f) { _lastSafe = feet + Vector3.up * _heroFoot; _safeTimer = 0f; }
            }
            else if (ground.HasValue && feet.y - ground.Value < 0.35f && _vy <= 0f && _grounded) { feet.y = ground.Value; _vy = 0f; }
            else _grounded = false;

            if (feet.y < World.KillY)
            {
                // caiu do sonho: o sonho te pega de volta (flash + âncora mais próxima)
                Transform best = null; float bd = float.MaxValue;
                foreach (var a in World.RegionAnchors) { if (a == null) continue; float d = (a.position - _lastSafe).sqrMagnitude; if (d < bd) { bd = d; best = a; } }
                _hud?.ShowLine(L(DreamLines.FellOut), 3f);
                RequestTeleport(best, new Color(0.9f, 0.8f, 1f));
                if (_hud == null) DoTeleport(best);
                _vy = 0f; feet.y = World.KillY + 0.1f;
            }
            _hero.position = feet + Vector3.up * _heroFoot;
            var hv = vel; hv.y = 0f;
            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_heroAnim, _grounded ? hv : hv * 0.5f, feet.y, dt, sprint);
        }

        private void CheckWalkTeleporters()
        {
            if (_pendingTeleport != null) return;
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
            _pendingTeleport = dest;
            if (_hud != null) _hud.Flash(flash, 0.8f);
        }

        private void DoTeleport(Transform dest)
        {
            _pendingTeleport = null;
            if (dest == null || _hero == null) return;
            var p = dest.position;
            float g = SampleGround(p + Vector3.up * 3f) ?? p.y;
            _hero.position = new Vector3(p.x, g + _heroFoot, p.z);
            _hero.rotation = Quaternion.Euler(0, dest.eulerAngles.y, 0);
            _prevHeroPos = _hero.position; _lastSafe = _hero.position; _vy = 0f;
            foreach (var tp in World.Teleporters) if (tp != null) tp.StartCooldown(); // não re-dispara na chegada
            if (_partner != null)
            {
                var pp = _hero.position - _hero.forward * 0.4f + _hero.right * 2.0f;
                float pg = SampleGround(pp + Vector3.up * 3f) ?? g;
                _partner.position = new Vector3(pp.x, pg + _partnerFoot, pp.z); _partner.rotation = _hero.rotation;
            }
            _pet?.NotifyHeroTeleported();
            _camYaw = dest.eulerAngles.y;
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
            string key = "[F] ";
            if (bestT != null) _hud?.SetPrompt(key + (_pt ? bestT.PromptPt : bestT.PromptEn));
            else if (bestI != null) _hud?.SetPrompt(key + (_pt ? bestI.PromptPt : bestI.PromptEn));
            else _hud?.SetPrompt(null);

            if (!GameInputBindings.WasPressed(GameInputAction.Interact)) return;
            if (bestT != null)
            {
                var lines = DreamLines.VaseLines;
                _hud?.ShowLine(L(lines[Random.Range(0, lines.Length)]), DreamWorldRules.VaseLineSeconds + 0.2f);
                _talkT = 0f; _talkingTp = bestT;
            }
            else if (bestI != null) UseInteractable(bestI);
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
                string name = L(rare ? DreamLines.ChestRare : DreamLines.ChestOpened);
                string item = string.IsNullOrEmpty(rw.ItemId) ? "" : $" · {rw.ItemCount}× {rw.ItemId}";
                _hud?.Toast($"{name}: +{rw.Gold} {(_pt ? "Soberanos" : "Sovereigns")} · +{rw.CrystalDust} {(_pt ? "Pó de Cristal" : "Crystal Dust")}{item}", 4f);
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
            if (_hud == null) return;
            Vector3[] centers = { DreamWorldBuilder.Hearth, DreamWorldBuilder.Hourglass, DreamWorldBuilder.Library, DreamWorldBuilder.Doors, DreamWorldBuilder.Sea, DreamWorldBuilder.Cocoon };
            int best = -1; float bd = 45f * 45f;
            for (int i = 0; i < centers.Length; i++) { var d = _hero.position - centers[i]; d.y *= 0.3f; if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = i; } }
            if (best >= 0) _hud.SetRegion(L(DreamLines.RegionNames[best]));
        }

        // ------------------------------------------------------------------ Pesadelo
        private void TickNightmare(float dt)
        {
            if (_nightmare == null) return;
            bool attack = GameInputBindings.WasPressed(GameInputAction.Attack) || (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame);
            float dmg = _nightmare.Tick(dt, _hero.position - Vector3.up * _heroFoot, _heroHp > 0f, p => SampleGround(p), out bool swung, attack, _hero.forward);
            if (swung) _heroAnim?.PlaySkillChoreography("skill_basic_strike", _hero.position + _hero.forward * 2f, 0.6f);
            if (dmg > 0f && _heroHp > 0f)
            {
                _heroHp -= dmg;
                _heroAnim?.TriggerDirectionalHit(_hero.position + _hero.forward);
                _hud?.Flash(new Color(0.7f, 0f, 0.1f), 0.35f);
                if (_heroHp <= 0f && DreamWorldRules.DeathWakesWithoutPenalty(Tier)) { _heroHp = 0f; _deathT = 0f; _heroAnim?.TriggerDeath(); }
            }
            _hud?.SetHp(_heroHp / HeroMaxHp);
        }

        // ------------------------------------------------------------------ companheiros
        private void TickCompanions(float dt)
        {
            if (_partner != null)
            {
                var target = _hero.position - _hero.forward * 0.6f + _hero.right * 2.0f;
                var pfeet = _partner.position - Vector3.up * _partnerFoot;
                var to = target - _partner.position; to.y = 0f;
                float d = to.magnitude;
                if (d > 25f) // longe demais (teleporte/queda): reaparece ao lado
                {
                    float g = SampleGround(target + Vector3.up * 3f) ?? (_hero.position.y - _heroFoot);
                    _partner.position = new Vector3(target.x, g + _partnerFoot, target.z);
                    pfeet = _partner.position - Vector3.up * _partnerFoot;
                }
                else
                {
                    float speed = Mathf.Clamp(d * 2.2f, 0f, SprintSpeed);
                    var v = d > 0.35f ? to / d * speed : Vector3.zero;
                    pfeet += v * dt;
                    float? g = SampleGround(pfeet + Vector3.up * 1.2f);
                    float heroFeetY = _hero.position.y - _heroFoot;
                    pfeet.y = g.HasValue && Mathf.Abs(g.Value - heroFeetY) < 6f ? Mathf.Lerp(pfeet.y, g.Value, 0.5f) : Mathf.Lerp(pfeet.y, heroFeetY, 0.2f);
                    _partner.position = pfeet + Vector3.up * _partnerFoot;
                    if (v.sqrMagnitude > 0.1f) _partner.rotation = Quaternion.Slerp(_partner.rotation, Quaternion.LookRotation(v), 8f * dt);
                    HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_partnerAnim, v, pfeet.y, dt, speed > 7f);
                }
            }
            if (_pet != null && _session != null)
                _pet.UpdateLiveForActor(_session, _hero, p => SampleGround(p + Vector3.up * 2f) ?? (_hero.position.y - _heroFoot), dt, true, Tier == DreamTier.Pesadelo);
        }

        // ------------------------------------------------------------------ sono / acordar
        private void TickSleep(float dt)
        {
            SleepRemaining -= dt;
            float warn = DreamWorldRules.WakeWarningAlpha(SleepRemaining, Time.time);
            if (_hud != null)
            {
                _hud.SetSleep(SleepTotal > 0f ? SleepRemaining / SleepTotal : 0f, SleepRemaining);
                _hud.SetWarning(warn);
                if (SleepRemaining < DreamWorldRules.WakeWarningSeconds && SleepRemaining + dt >= DreamWorldRules.WakeWarningSeconds) _hud.ShowLine(L(DreamLines.WakeSoon), 2.5f);
            }
            if (_vignette != null) _vignette.intensity.Override((_pal != null ? _pal.Vignette : 0.3f) + 0.25f * warn);
            if (DreamWorldRules.ShouldWake(SleepRemaining)) BeginWake(DreamWakeReason.Timer);
        }

        public void BeginWake(DreamWakeReason reason)
        {
            if (_waking) return;
            _waking = true;
            _nightmare?.Clear();
            if (!DreamWorldDirector.Wake(reason))
                Debug.Log("[Dream] Acordar sem sonho ativo (cena aberta direto) — permanecendo.");
        }

        // ------------------------------------------------------------------ câmera
        private void UpdateCamera(float dt)
        {
            if (_cam == null || _hero == null) return;
            var mouse = Mouse.current;
            Vector2 orbit = CameraOrbitInput.Poll().OrbitDelta;
            if (orbit.sqrMagnitude > 0f)
            {
                _camYaw = CameraOrbitRules.ApplyYaw(_camYaw, orbit.x);
                _camPitch = CameraOrbitRules.ApplyPitch(_camPitch, orbit.y, -15f, 70f);
            }
            if (GameInputBindings.IsHeld(GameInputAction.CameraLeft)) _camYaw -= 90f * dt;
            if (GameInputBindings.IsHeld(GameInputAction.CameraRight)) _camYaw += 90f * dt;
            if (mouse != null && !UIInputBlocker.IsWorldPointerBlocked && !UIInputBlocker.IsModalOpen)
            {
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.01f) _camDist = Mathf.Clamp(_camDist - Mathf.Sign(s) * 0.8f, 3.5f, 13f);
            }
            PlaceCamera(Mathf.Clamp01(dt * 10f));
        }

        private void SnapCamera() => PlaceCamera(1f);

        private void PlaceCamera(float lerp)
        {
            if (_cam == null || _hero == null) return;
            var pivot = _hero.position - Vector3.up * _heroFoot + Vector3.up * 1.65f;
            var rot = Quaternion.Euler(_camPitch, _camYaw, 0f);
            var back = rot * Vector3.back;
            float dist = _camDist;
            if (Physics.SphereCast(pivot, 0.3f, back, out var hit, _camDist, GroundMask, QueryTriggerInteraction.Ignore)) dist = Mathf.Max(1.2f, hit.distance - 0.1f);
            var want = pivot + back * dist;
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, want, lerp);
            _cam.transform.rotation = Quaternion.LookRotation(pivot - _cam.transform.position, Vector3.up);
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
            if (!DreamWorldState.IsDreaming || !t.IsValid || _waking) return false;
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
