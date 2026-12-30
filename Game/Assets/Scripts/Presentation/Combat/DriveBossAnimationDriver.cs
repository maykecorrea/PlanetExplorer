using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Driver de animacao esqueletica 8-clipes (Spawn, Idle, Walk, Attack, Defend, CastMagic, Skill, Death)
    /// via PlayableGraph manual + AnimationMixerPlayable, fallback procedural rico por arquetipo de rig,
    /// upgrade automatico URP/Lit PBR opaco e emissao dinamica via MaterialPropertyBlock para os 12 Drive Bosses.
    /// </summary>
    public sealed class DriveBossAnimationDriver : MonoBehaviour
    {
        public const int SlotCount = 8;

        public const int SlotSpawn = 0;
        public const int SlotIdle = 1;
        public const int SlotWalk = 2;
        public const int SlotAttack = 3;
        public const int SlotDefend = 4;
        public const int SlotCastMagic = 5;
        public const int SlotSkill = 6;
        public const int SlotDeath = 7;

        private const int RigBiped = 0;
        private const int RigBipedTail = 1;
        private const int RigBipedFourArmTail = 2;
        private const int RigBipedFourArmRobed = 3;
        private const int RigQuadruped = 4;
        private const int RigCrustacean = 5;

        private const float CrossfadeTimeConstantSec = 0.04f; // ~95% concluido em 0.12s
        private const float DefaultSpawnDurationSec = 1.50f;
        private const float DefaultAttackDurationSec = 0.65f;
        private const float DefaultDefendDurationSec = 1.40f;
        private const float DefaultCastMagicDurationSec = 1.20f;
        private const float DefaultSkillDurationSec = 1.35f;
        private const float DefaultDeathDurationSec = 2.15f;
        private const float HitFlashDurationSec = 0.18f;
        private const float PhaseFlareDurationSec = 0.72f;
        private const float MaxFrameStepSec = 0.10f;
        private const float MoveBlendSpeed = 7.5f;

        private const float SpawnMinScale = 0.15f;
        private const float SpawnOvershootAmp = 0.103f; // Pico ~1.06 em u ~ 0.70, final exato 1.00
        private const float DeathToppleDegrees = 76f;
        private const float DeathSinkHeightRatio = 0.16f;

        private static readonly string[] CanonicalClipNames =
        {
            "Spawn",
            "Idle",
            "Walk",
            "Attack",
            "Defend",
            "CastMagic",
            "Skill",
            "Death"
        };

        private static readonly float[] ReferenceDurationsSec =
        {
            1.50f, // Spawn (45f @ 30fps)
            3.00f, // Idle (90f @ 30fps)
            1.60f, // Walk (48f @ 30fps)
            1.07f, // Attack (32f @ 30fps)
            1.20f, // Defend (36f @ 30fps)
            1.60f, // CastMagic (48f @ 30fps)
            1.80f, // Skill (54f @ 30fps)
            1.73f  // Death (52f @ 30fps)
        };

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int RoughnessMapId = Shader.PropertyToID("_RoughnessMap");
        private static readonly int MetallicGlossMapId = Shader.PropertyToID("_MetallicGlossMap");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");

        private static readonly Color WardCyan = new Color(0.28f, 0.90f, 1.00f);
        private static readonly Color WardGold = new Color(1.00f, 0.84f, 0.40f);
        private static readonly Color HitFlashTint = new Color(1.00f, 0.95f, 0.86f);
        private static readonly Color EnrageCrimson = new Color(1.00f, 0.22f, 0.14f);

        private static readonly Dictionary<string, ClipCacheEntry> ClipCache =
            new Dictionary<string, ClipCacheEntry>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, TextureCacheEntry> TextureCache =
            new Dictionary<string, TextureCacheEntry>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, SmoothnessCacheEntry> SmoothnessCache =
            new Dictionary<string, SmoothnessCacheEntry>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<DriveBossAnimationDriver> ActiveDrivers =
            new HashSet<DriveBossAnimationDriver>();

        private static bool _sceneUnloadHooked;
        private static Shader _cachedUrpLitShader;
        private static bool _urpShaderLookupDone;

        private sealed class ClipCacheEntry
        {
            public AnimationClip[] Clips;
            public int RefCount;
            public bool Disposed;
        }

        private sealed class TextureCacheEntry
        {
            public BossTextureSet Set;
            public int RefCount;
            public bool Disposed;
        }

        private sealed class SmoothnessCacheEntry
        {
            public Texture2D Texture;
            public int RefCount;
            public bool LoadFailed;
            public bool Disposed;
        }

        private struct BossTextureSet
        {
            public bool Loaded;
            public Texture2D Albedo;
            public Texture2D Normal;
            public Texture2D Roughness;
            public Texture2D MetallicSmoothness;
            public Texture2D Emissive;
        }

        private string _bossId = string.Empty;
        private string _modelResourcePath = string.Empty;
        private string _texturePrefix = string.Empty;
        private Color _primaryColor = new Color(0.35f, 0.82f, 1.00f);
        private Color _secondaryColor = new Color(0.88f, 0.58f, 0.24f);
        private float _scaleMeters = 4.0f;
        private int _rigArchetype = RigBiped;

        private Transform _visualRoot;
        private Animator _animator;

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _playables = new AnimationClipPlayable[SlotCount];
        private readonly bool[] _hasClip = new bool[SlotCount];
        private readonly float[] _clipDurations = new float[SlotCount];
        private readonly int[] _redirectSlot = new int[SlotCount];
        private readonly float[] _targetWeights = new float[SlotCount];
        private readonly float[] _currentWeights = new float[SlotCount];
        private readonly float[] _mixerWeights = new float[SlotCount];
        private bool _graphReady;
        private int _loadedClipCount;

        private readonly List<Renderer> _renderers = new List<Renderer>(8);
        private readonly List<Material> _ownedMaterials = new List<Material>(8);
        private readonly List<Color> _baseEmissionColors = new List<Color>(8);
        private MaterialPropertyBlock _mpb;

        private string _retainedClipKey = string.Empty;
        private ClipCacheEntry _retainedClipEntry;
        private string _retainedTextureKey = string.Empty;
        private TextureCacheEntry _retainedTextureEntry;
        private string _retainedSmoothnessKey = string.Empty;
        private SmoothnessCacheEntry _retainedSmoothnessEntry;

        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot = Quaternion.identity;
        private Vector3 _baseLocalScale = Vector3.one;

        private bool _initialized;
        private int _activeStateSlot = SlotIdle;
        private int _phase = 1;
        private bool _isEnraged;
        private bool _isMoving;
        private float _moveSpeed01;

        private float _clock;
        private float _idleLoopClock;
        private float _walkLoopClock;
        private float _internalPhase;

        private bool _isDead;
        private float _deathElapsed;
        private float _deathDuration = DefaultDeathDurationSec;

        private bool _spawnActive;
        private float _spawnElapsed;
        private float _spawnDuration = DefaultSpawnDurationSec;

        private bool _attackActive;
        private float _attackElapsed;
        private float _attackDuration = DefaultAttackDurationSec;

        private bool _defendActive;
        private float _defendElapsed;
        private float _defendDuration = DefaultDefendDurationSec;

        private bool _castActive;
        private float _castElapsed;
        private float _castDuration = DefaultCastMagicDurationSec;

        private bool _skillActive;
        private float _skillElapsed;
        private float _skillDuration = DefaultSkillDurationSec;

        private float _hitFlashRemaining;
        private float _phaseFlareRemaining;

        public bool IsInitialized => _initialized;
        public int LoadedClipCount => _loadedClipCount;
        public int ActiveStateSlot => _activeStateSlot;
        public bool IsDying => _isDead;
        public bool IsSpawning => !_isDead && _spawnActive;

        public bool HasRealClip(int slot)
        {
            return slot >= 0 && slot < SlotCount && _hasClip[slot];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCachesOnDomainLoad()
        {
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            _sceneUnloadHooked = false;
            ActiveDrivers.Clear();
            ClearCaches();
            EnsureSceneUnloadHook();
        }

        private static void EnsureSceneUnloadHook()
        {
            if (_sceneUnloadHooked) return;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            _sceneUnloadHooked = true;
        }

        private static void OnSceneUnloaded(Scene unloadedScene)
        {
            PruneUnusedCaches();
        }

        private static void PruneUnusedCaches()
        {
            List<DriveBossAnimationDriver> deadDrivers = null;
            foreach (DriveBossAnimationDriver driver in ActiveDrivers)
            {
                if (driver == null)
                {
                    if (deadDrivers == null)
                        deadDrivers = new List<DriveBossAnimationDriver>();
                    deadDrivers.Add(driver);
                }
            }
            if (deadDrivers != null)
            {
                for (int i = 0; i < deadDrivers.Count; i++)
                {
                    DriveBossAnimationDriver dead = deadDrivers[i];
                    ActiveDrivers.Remove(dead);
                    if (!ReferenceEquals(dead, null))
                        dead.ReleaseAllRetainedCacheRefs();
                }
            }

            List<string> staleSmoothnessKeys = null;
            foreach (KeyValuePair<string, SmoothnessCacheEntry> kv in SmoothnessCache)
            {
                SmoothnessCacheEntry entry = kv.Value;
                bool shouldPrune = entry == null
                    || entry.Disposed
                    || entry.RefCount <= 0
                    || (!entry.LoadFailed && entry.Texture == null);
                if (!shouldPrune) continue;

                if (entry != null && entry.Texture != null && IsSmoothnessTextureReferencedByLiveDriver(entry.Texture))
                    continue;

                if (staleSmoothnessKeys == null)
                    staleSmoothnessKeys = new List<string>();
                staleSmoothnessKeys.Add(kv.Key);
            }
            if (staleSmoothnessKeys != null)
            {
                for (int i = 0; i < staleSmoothnessKeys.Count; i++)
                {
                    string key = staleSmoothnessKeys[i];
                    if (SmoothnessCache.TryGetValue(key, out SmoothnessCacheEntry entry))
                    {
                        SmoothnessCache.Remove(key);
                        if (entry != null && !entry.Disposed)
                        {
                            entry.Disposed = true;
                            if (entry.Texture != null && !IsSmoothnessTextureReferencedByLiveDriver(entry.Texture))
                                DestroyUnityObject(entry.Texture);
                            entry.Texture = null;
                        }
                    }
                }
            }

            List<string> staleClipKeys = null;
            foreach (KeyValuePair<string, ClipCacheEntry> kv in ClipCache)
            {
                ClipCacheEntry entry = kv.Value;
                if (entry == null || entry.Disposed || entry.RefCount <= 0)
                {
                    if (staleClipKeys == null)
                        staleClipKeys = new List<string>();
                    staleClipKeys.Add(kv.Key);
                }
            }
            if (staleClipKeys != null)
            {
                for (int i = 0; i < staleClipKeys.Count; i++)
                {
                    string key = staleClipKeys[i];
                    if (ClipCache.TryGetValue(key, out ClipCacheEntry entry) && entry != null)
                        entry.Disposed = true;
                    ClipCache.Remove(key);
                }
            }

            List<string> staleTextureKeys = null;
            foreach (KeyValuePair<string, TextureCacheEntry> kv in TextureCache)
            {
                TextureCacheEntry entry = kv.Value;
                if (entry == null || entry.Disposed || entry.RefCount <= 0)
                {
                    if (staleTextureKeys == null)
                        staleTextureKeys = new List<string>();
                    staleTextureKeys.Add(kv.Key);
                }
            }
            if (staleTextureKeys != null)
            {
                for (int i = 0; i < staleTextureKeys.Count; i++)
                {
                    string key = staleTextureKeys[i];
                    if (TextureCache.TryGetValue(key, out TextureCacheEntry entry) && entry != null)
                        entry.Disposed = true;
                    TextureCache.Remove(key);
                }
            }
        }

        private static bool IsSmoothnessTextureReferencedByLiveDriver(Texture2D tex)
        {
            if (tex == null) return false;
            foreach (DriveBossAnimationDriver driver in ActiveDrivers)
            {
                if (driver == null) continue;
                if (driver._retainedSmoothnessEntry != null &&
                    ReferenceEquals(driver._retainedSmoothnessEntry.Texture, tex))
                {
                    return true;
                }
                for (int i = 0; i < driver._ownedMaterials.Count; i++)
                {
                    Material mat = driver._ownedMaterials[i];
                    if (mat != null &&
                        mat.HasProperty(MetallicGlossMapId) &&
                        ReferenceEquals(mat.GetTexture(MetallicGlossMapId), tex))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static void DestroyUnityObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        public static void ClearCaches()
        {
            foreach (KeyValuePair<string, ClipCacheEntry> kv in ClipCache)
            {
                if (kv.Value != null)
                    kv.Value.Disposed = true;
            }
            ClipCache.Clear();

            foreach (KeyValuePair<string, TextureCacheEntry> kv in TextureCache)
            {
                if (kv.Value != null)
                    kv.Value.Disposed = true;
            }
            TextureCache.Clear();

            foreach (KeyValuePair<string, SmoothnessCacheEntry> kv in SmoothnessCache)
            {
                SmoothnessCacheEntry entry = kv.Value;
                if (entry == null) continue;
                entry.Disposed = true;
                DestroyUnityObject(entry.Texture);
                entry.Texture = null;
            }
            SmoothnessCache.Clear();

            ActiveDrivers.RemoveWhere(d => d == null);

            _cachedUrpLitShader = null;
            _urpShaderLookupDone = false;
        }

        private void OnEnable()
        {
            EnsureSceneUnloadHook();
            ActiveDrivers.Add(this);
        }

        public void Initialize(
            string bossId,
            string modelResourcePath,
            string texturePrefix,
            Color primaryColor,
            Color secondaryColor,
            float scaleMeters,
            int rigArchetypeInt = 0)
        {
            EnsureSceneUnloadHook();
            ActiveDrivers.Add(this);

            DisposeGraph();
            DisposeOwnedMaterials();

            _bossId = bossId ?? string.Empty;
            _modelResourcePath = modelResourcePath ?? string.Empty;
            _texturePrefix = !string.IsNullOrEmpty(texturePrefix)
                ? texturePrefix
                : (!string.IsNullOrEmpty(_bossId) ? ("Textures/DriveBosses/tex_" + _bossId) : string.Empty);

            _primaryColor = primaryColor.maxColorComponent > 0.01f
                ? primaryColor
                : new Color(0.35f, 0.82f, 1.00f);
            _secondaryColor = secondaryColor.maxColorComponent > 0.01f
                ? secondaryColor
                : new Color(0.88f, 0.58f, 0.24f);
            _scaleMeters = Mathf.Max(0.5f, scaleMeters);
            _rigArchetype = (rigArchetypeInt >= RigBiped && rigArchetypeInt <= RigCrustacean)
                ? rigArchetypeInt
                : RigBiped;

            _visualRoot = ResolveVisualRoot();
            _baseLocalPos = _visualRoot.localPosition;
            _baseLocalRot = _visualRoot.localRotation;
            _baseLocalScale = _visualRoot.localScale;

            _internalPhase = ComputePhaseOffset(gameObject);
            _clock = 0f;
            _idleLoopClock = _internalPhase;
            _walkLoopClock = _internalPhase * 0.65f;
            _phase = 1;
            _isEnraged = false;
            _isMoving = false;
            _moveSpeed01 = 0f;
            _phaseFlareRemaining = 0f;
            _mpb = new MaterialPropertyBlock();

            InitDefaultDurationsAndRedirects();
            ResetTimersAndWeights(clearDeath: true);

            ConfigureHierarchyAndBounds();
            UpgradeMaterialsToUrpPbr();
            BuildPlayableGraph();

            _activeStateSlot = SlotIdle;
            _initialized = true;

            ApplyDynamicEmission();
        }

        public void TriggerSpawn()
        {
            _isDead = false;
            ClearCompetingActionFlags();

            _spawnActive = true;
            _spawnElapsed = 0f;
            _spawnDuration = _hasClip[SlotSpawn]
                ? Mathf.Max(0.45f, _clipDurations[SlotSpawn])
                : DefaultSpawnDurationSec;
            _activeStateSlot = SlotSpawn;
            ResetPlayableTime(SlotSpawn);
            ResetRedirectedPlayableTime(SlotSpawn);

            if (_initialized)
                ApplyProceduralOffsets();
        }

        public void TriggerAttack(float duration = DefaultAttackDurationSec)
        {
            if (_isDead) return;
            ClearCompetingActionFlags();

            _attackActive = true;
            _attackElapsed = 0f;
            _attackDuration = Mathf.Max(0.20f, duration);
            _activeStateSlot = SlotAttack;
            ResetPlayableTime(SlotAttack);
            ResetRedirectedPlayableTime(SlotAttack);
        }

        public void TriggerDefend(float duration = DefaultDefendDurationSec)
        {
            if (_isDead) return;
            ClearCompetingActionFlags();

            _defendActive = true;
            _defendElapsed = 0f;
            _defendDuration = Mathf.Max(0.25f, duration);
            _activeStateSlot = SlotDefend;
            ResetPlayableTime(SlotDefend);
            ResetRedirectedPlayableTime(SlotDefend);
        }

        public void TriggerCastMagic(float duration = DefaultCastMagicDurationSec)
        {
            if (_isDead) return;
            ClearCompetingActionFlags();

            _castActive = true;
            _castElapsed = 0f;
            _castDuration = Mathf.Max(0.25f, duration);
            _activeStateSlot = SlotCastMagic;
            ResetPlayableTime(SlotCastMagic);
            ResetRedirectedPlayableTime(SlotCastMagic);
        }

        public void TriggerSkill(float duration = DefaultSkillDurationSec)
        {
            if (_isDead) return;
            ClearCompetingActionFlags();

            _skillActive = true;
            _skillElapsed = 0f;
            _skillDuration = Mathf.Max(0.25f, duration);
            _activeStateSlot = SlotSkill;
            ResetPlayableTime(SlotSkill);
            ResetRedirectedPlayableTime(SlotSkill);
        }

        public void TriggerDeath(float duration = DefaultDeathDurationSec)
        {
            if (_isDead) return;

            _isDead = true;
            _isMoving = false;
            _moveSpeed01 = 0f;
            ClearCompetingActionFlags();

            _deathElapsed = 0f;
            _deathDuration = Mathf.Max(0.25f, duration);
            _activeStateSlot = SlotDeath;
            ResetPlayableTime(SlotDeath);
            ResetRedirectedPlayableTime(SlotDeath);
        }

        public void TriggerHitFlash()
        {
            _hitFlashRemaining = HitFlashDurationSec;
        }

        public void SetMoving(bool moving)
        {
            _isMoving = moving;
        }

        public void SetEnraged(bool enraged)
        {
            if (!_isEnraged && enraged && !_isDead)
                _phaseFlareRemaining = Mathf.Max(_phaseFlareRemaining, PhaseFlareDurationSec + 0.15f);
            _isEnraged = enraged;
        }

        public void SetPhase(int phase)
        {
            int clamped = Mathf.Clamp(phase, 1, 3);
            if (clamped > _phase && !_isDead)
                _phaseFlareRemaining = Mathf.Max(_phaseFlareRemaining, PhaseFlareDurationSec);
            _phase = clamped;
        }

        public void ResetAfterRespawn()
        {
            if (_visualRoot != null)
            {
                _visualRoot.localPosition = _baseLocalPos;
                _visualRoot.localRotation = _baseLocalRot;
                _visualRoot.localScale = _baseLocalScale;
            }

            _phase = 1;
            _isEnraged = false;
            _isMoving = false;
            _moveSpeed01 = 0f;
            _phaseFlareRemaining = 0f;
            _idleLoopClock = _internalPhase;
            _walkLoopClock = _internalPhase * 0.65f;

            ResetTimersAndWeights(clearDeath: true);
            TriggerSpawn();
            ApplyDynamicEmission();
        }

        private void Update()
        {
            if (!_initialized) return;

            float rawDt = Time.deltaTime;
            if (float.IsNaN(rawDt) || float.IsInfinity(rawDt) || rawDt < 0f)
                return;

            float dt = rawDt > MaxFrameStepSec ? MaxFrameStepSec : rawDt;
            StepAnimation(dt);
        }

        private void StepAnimation(float dt)
        {
            float cadenceBoost = (_isEnraged ? 1.28f : 1.0f) * (_phase >= 3 ? 1.15f : (_phase == 2 ? 1.06f : 1.0f));
            _clock += dt;

            if (!_isDead || _hasClip[SlotDeath])
                _idleLoopClock += dt * cadenceBoost;

            float targetSpeed = (!_isDead && _isMoving) ? 1f : 0f;
            float speedBlend = dt > 0f ? Mathf.Clamp01(dt * MoveBlendSpeed) : 1f;
            _moveSpeed01 = Mathf.Lerp(_moveSpeed01, targetSpeed, speedBlend);

            if (!_isDead && (_moveSpeed01 > 0.02f || _currentWeights[SlotWalk] > 0.05f))
                _walkLoopClock += dt * Mathf.Lerp(0.82f, 1.32f, _moveSpeed01) * cadenceBoost;

            AdvanceTimers(dt);

            float death01 = _isDead ? 1f : 0f;
            float spawn01 = (!_isDead && _spawnActive) ? 1f : 0f;
            float skill01 = (!_isDead && _skillActive) ? 1f : 0f;
            float cast01 = (!_isDead && _castActive) ? 1f : 0f;
            float defend01 = (!_isDead && _defendActive) ? 1f : 0f;
            float attack01 = (!_isDead && _attackActive) ? 1f : 0f;

            EvaluateMix8(_moveSpeed01, spawn01, attack01, defend01, cast01, skill01, death01, _targetWeights);
            _activeStateSlot = ResolveDominantSlot(_isDead, _targetWeights);

            float blendAlpha = dt > 0f ? (1f - Mathf.Exp(-dt / CrossfadeTimeConstantSec)) : 1f;
            float weightSum = 0f;
            for (int i = 0; i < SlotCount; i++)
            {
                _currentWeights[i] = Mathf.Lerp(_currentWeights[i], _targetWeights[i], blendAlpha);
                weightSum += _currentWeights[i];
            }

            if (weightSum <= 1e-5f)
            {
                _currentWeights[_isDead ? SlotDeath : SlotIdle] = 1f;
            }
            else
            {
                float inv = 1f / weightSum;
                for (int i = 0; i < SlotCount; i++)
                    _currentWeights[i] *= inv;
            }

            if (_graphReady && _graph.IsValid())
                EvaluatePlayableGraph(dt);

            ApplyProceduralOffsets();
            ApplyDynamicEmission();
        }

        private void AdvanceTimers(float dt)
        {
            if (_hitFlashRemaining > 0f)
                _hitFlashRemaining = Mathf.Max(0f, _hitFlashRemaining - dt);

            if (_phaseFlareRemaining > 0f)
                _phaseFlareRemaining = Mathf.Max(0f, _phaseFlareRemaining - dt);

            if (_isDead)
            {
                _deathElapsed = Mathf.Min(_deathDuration, _deathElapsed + dt);
                return;
            }

            if (_spawnActive)
            {
                _spawnElapsed += dt;
                if (_spawnElapsed >= _spawnDuration)
                {
                    _spawnActive = false;
                    _spawnElapsed = 0f;
                }
            }

            if (_attackActive)
            {
                _attackElapsed += dt;
                if (_attackElapsed >= _attackDuration)
                {
                    _attackActive = false;
                    _attackElapsed = 0f;
                }
            }

            if (_defendActive)
            {
                _defendElapsed += dt;
                if (_defendElapsed >= _defendDuration)
                {
                    _defendActive = false;
                    _defendElapsed = 0f;
                }
            }

            if (_castActive)
            {
                _castElapsed += dt;
                if (_castElapsed >= _castDuration)
                {
                    _castActive = false;
                    _castElapsed = 0f;
                }
            }

            if (_skillActive)
            {
                _skillElapsed += dt;
                if (_skillElapsed >= _skillDuration)
                {
                    _skillActive = false;
                    _skillElapsed = 0f;
                }
            }
        }

        private void InitDefaultDurationsAndRedirects()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                _hasClip[i] = false;
                _clipDurations[i] = ReferenceDurationsSec[i];
                _redirectSlot[i] = -1;
                _targetWeights[i] = 0f;
                _currentWeights[i] = 0f;
                _mixerWeights[i] = 0f;
            }
            _currentWeights[SlotIdle] = 1f;
        }

        private void ResetTimersAndWeights(bool clearDeath)
        {
            ClearCompetingActionFlags();
            _hitFlashRemaining = 0f;

            if (clearDeath)
            {
                _isDead = false;
                _deathElapsed = 0f;
                _deathDuration = DefaultDeathDurationSec;
            }

            for (int i = 0; i < SlotCount; i++)
            {
                _targetWeights[i] = 0f;
                _currentWeights[i] = 0f;
                _mixerWeights[i] = 0f;
            }
            _currentWeights[SlotIdle] = 1f;
        }

        private void ClearCompetingActionFlags()
        {
            _spawnActive = false;
            _spawnElapsed = 0f;

            _attackActive = false;
            _attackElapsed = 0f;

            _defendActive = false;
            _defendElapsed = 0f;

            _castActive = false;
            _castElapsed = 0f;

            _skillActive = false;
            _skillElapsed = 0f;
        }

        private Transform ResolveVisualRoot()
        {
            if (GetComponent<Renderer>() != null || GetComponent<Animator>() != null)
                return transform;

            int childCount = transform.childCount;
            if (childCount == 0)
                return transform;

            Transform animatorChild = null;
            int animatorChildCount = 0;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child != null && child.GetComponentInChildren<Animator>(true) != null)
                {
                    animatorChild = child;
                    animatorChildCount++;
                }
            }
            if (animatorChildCount == 1 && animatorChild != null)
                return animatorChild;

            if (childCount == 1)
            {
                Transform only = transform.GetChild(0);
                if (only != null) return only;
            }

            Transform rendererChild = null;
            int rendererChildCount = 0;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child != null && child.GetComponentInChildren<Renderer>(true) != null)
                {
                    rendererChild = child;
                    rendererChildCount++;
                }
            }
            if (rendererChildCount == 1 && rendererChild != null)
                return rendererChild;

            return transform;
        }

        private void ConfigureHierarchyAndBounds()
        {
            Transform[] allTransforms = _visualRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t != null)
                    t.gameObject.isStatic = false;
            }

            _animator = _visualRoot.GetComponentInChildren<Animator>(true);
            if (_animator == null)
                _animator = _visualRoot.gameObject.AddComponent<Animator>();

            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.runtimeAnimatorController = null;

            _renderers.Clear();
            float boundExtent = Mathf.Max(8f, _scaleMeters * 3.5f);
            Bounds expandedBounds = new Bounds(Vector3.zero, new Vector3(boundExtent, boundExtent, boundExtent));

            SkinnedMeshRenderer[] smrs = _visualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                SkinnedMeshRenderer smr = smrs[i];
                if (smr == null) continue;
                smr.updateWhenOffscreen = true;
                smr.localBounds = expandedBounds;
                _renderers.Add(smr);
            }

            MeshRenderer[] mrs = _visualRoot.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                MeshRenderer mr = mrs[i];
                if (mr != null)
                    _renderers.Add(mr);
            }
        }

        private void UpgradeMaterialsToUrpPbr()
        {
            BossTextureSet texSet = AcquireBossTextures(_texturePrefix, out TextureCacheEntry textureEntry);
            if (textureEntry != null)
            {
                _retainedTextureKey = _texturePrefix;
                _retainedTextureEntry = textureEntry;
            }

            SmoothnessCacheEntry smoothnessEntry = null;
            Texture2D derivedSmoothness = texSet.Roughness != null
                ? TryAcquireSmoothnessMap(_texturePrefix, texSet.Roughness, out smoothnessEntry)
                : null;
            if (smoothnessEntry != null)
            {
                _retainedSmoothnessKey = _texturePrefix;
                _retainedSmoothnessEntry = smoothnessEntry;
            }
            bool derivedSmoothnessAssigned = false;

            Shader urpLit = FindUsableUrpLitShader();
            _baseEmissionColors.Clear();

            for (int r = 0; r < _renderers.Count; r++)
            {
                Renderer rend = _renderers[r];
                if (rend == null)
                {
                    _baseEmissionColors.Add(_primaryColor * 0.24f);
                    continue;
                }

                Material[] mats = rend.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    _baseEmissionColors.Add(ComputeBaseEmission(texSet.Emissive != null));
                    continue;
                }

                bool replacedAny = false;
                Color cachedEmission = Color.black;
                bool hasCachedEmission = false;

                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (urpLit == null)
                    {
                        if (!hasCachedEmission)
                        {
                            cachedEmission = ReadOrFallbackEmission(src, texSet.Emissive != null);
                            hasCachedEmission = true;
                        }
                        continue;
                    }

                    Material upgraded = new Material(urpLit)
                    {
                        name = src != null
                            ? (src.name + "_DB_URP")
                            : ("DB_" + _bossId + "_" + r + "_" + m)
                    };
                    _ownedMaterials.Add(upgraded);

                    Texture existingAlbedo = ExtractExistingAlbedo(src);
                    Texture finalAlbedo = texSet.Albedo != null ? texSet.Albedo : existingAlbedo;
                    if (finalAlbedo != null)
                    {
                        if (upgraded.HasProperty(BaseMapId)) upgraded.SetTexture(BaseMapId, finalAlbedo);
                        if (upgraded.HasProperty(MainTexId)) upgraded.SetTexture(MainTexId, finalAlbedo);
                    }

                    Color tint = Color.white;
                    if (finalAlbedo == null)
                    {
                        if (src != null && src.HasProperty(BaseColorId)) tint = src.GetColor(BaseColorId);
                        else if (src != null && src.HasProperty(ColorId)) tint = src.GetColor(ColorId);
                        else tint = Color.Lerp(_primaryColor, Color.white, 0.30f);
                    }
                    else if (src != null && src.HasProperty(BaseColorId))
                    {
                        Color srcColor = src.GetColor(BaseColorId);
                        if (srcColor.maxColorComponent > 0.05f)
                            tint = Color.Lerp(Color.white, srcColor, 0.14f);
                    }

                    if (texSet.Normal != null && upgraded.HasProperty(BumpMapId))
                    {
                        upgraded.SetTexture(BumpMapId, texSet.Normal);
                        if (upgraded.HasProperty(BumpScaleId)) upgraded.SetFloat(BumpScaleId, 1.0f);
                        upgraded.EnableKeyword("_NORMALMAP");
                    }

                    if (texSet.Roughness != null && upgraded.HasProperty(RoughnessMapId))
                        upgraded.SetTexture(RoughnessMapId, texSet.Roughness);

                    if (derivedSmoothness != null && upgraded.HasProperty(MetallicGlossMapId))
                    {
                        upgraded.SetTexture(MetallicGlossMapId, derivedSmoothness);
                        upgraded.EnableKeyword("_METALLICSPECGLOSSMAP");
                        if (upgraded.HasProperty(SmoothnessId)) upgraded.SetFloat(SmoothnessId, 1.0f);
                        derivedSmoothnessAssigned = true;
                    }
                    else if (upgraded.HasProperty(MetallicGlossMapId) &&
                             (texSet.MetallicSmoothness != null ||
                              (src != null && src.HasProperty(MetallicGlossMapId) && src.GetTexture(MetallicGlossMapId) != null)))
                    {
                        Texture msTex = texSet.MetallicSmoothness != null
                            ? texSet.MetallicSmoothness
                            : src.GetTexture(MetallicGlossMapId);
                        upgraded.SetTexture(MetallicGlossMapId, msTex);
                        upgraded.EnableKeyword("_METALLICSPECGLOSSMAP");
                        if (upgraded.HasProperty(SmoothnessId)) upgraded.SetFloat(SmoothnessId, 1.0f);
                    }
                    else if (upgraded.HasProperty(SmoothnessId))
                    {
                        upgraded.SetFloat(SmoothnessId, 0.44f);
                    }

                    if (upgraded.HasProperty(MetallicId))
                        upgraded.SetFloat(MetallicId, 0.16f);

                    bool hasEmissiveMap = texSet.Emissive != null;
                    if (hasEmissiveMap && upgraded.HasProperty(EmissionMapId))
                        upgraded.SetTexture(EmissionMapId, texSet.Emissive);

                    Color baseEmis = ComputeBaseEmission(hasEmissiveMap);
                    if (upgraded.HasProperty(EmissionColorId))
                    {
                        upgraded.EnableKeyword("_EMISSION");
                        upgraded.SetColor(EmissionColorId, baseEmis);
                    }

                    ApplyOpaqueSurface(ref tint, upgraded);

                    if (upgraded.HasProperty(BaseColorId)) upgraded.SetColor(BaseColorId, tint);
                    if (upgraded.HasProperty(ColorId)) upgraded.SetColor(ColorId, tint);

                    mats[m] = upgraded;
                    replacedAny = true;

                    if (!hasCachedEmission)
                    {
                        cachedEmission = baseEmis;
                        hasCachedEmission = true;
                    }
                }

                if (replacedAny)
                    rend.sharedMaterials = mats;

                _baseEmissionColors.Add(hasCachedEmission
                    ? cachedEmission
                    : ComputeBaseEmission(texSet.Emissive != null));
            }

            if (!derivedSmoothnessAssigned && _retainedSmoothnessEntry != null)
                ReleaseRetainedSmoothness();
        }

        private Color ComputeBaseEmission(bool hasEmissiveMap)
        {
            if (hasEmissiveMap)
                return Color.Lerp(Color.white, _primaryColor, 0.18f) * 1.15f;
            return _primaryColor * 0.24f;
        }

        private Color ReadOrFallbackEmission(Material mat, bool hasEmissiveMap)
        {
            if (mat != null && mat.HasProperty(EmissionColorId))
            {
                Color e = mat.GetColor(EmissionColorId);
                if (e.maxColorComponent > 0.02f) return e;
            }
            return ComputeBaseEmission(hasEmissiveMap);
        }

        private static void ApplyOpaqueSurface(ref Color tint, Material mat)
        {
            tint.a = 1f;
            if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 0f);
            if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, 0f);
            if (mat.HasProperty(AlphaClipId)) mat.SetFloat(AlphaClipId, 0f);
            if (mat.HasProperty(ZWriteId)) mat.SetFloat(ZWriteId, 1f);
            if (mat.HasProperty(SrcBlendId)) mat.SetInt(SrcBlendId, (int)BlendMode.One);
            if (mat.HasProperty(DstBlendId)) mat.SetInt(DstBlendId, (int)BlendMode.Zero);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = (int)RenderQueue.Geometry;
        }

        private static Texture ExtractExistingAlbedo(Material src)
        {
            if (src == null) return null;
            if (src.HasProperty(BaseMapId))
            {
                Texture t = src.GetTexture(BaseMapId);
                if (t != null) return t;
            }
            if (src.HasProperty(MainTexId))
            {
                Texture t = src.GetTexture(MainTexId);
                if (t != null) return t;
            }
            return null;
        }

        private static Shader FindUsableUrpLitShader()
        {
            if (_urpShaderLookupDone)
                return _cachedUrpLitShader;

            _urpShaderLookupDone = true;

            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (IsBrokenShader(s))
                s = Shader.Find("Universal Render Pipeline/Simple Lit");

            _cachedUrpLitShader = IsBrokenShader(s) ? null : s;
            return _cachedUrpLitShader;
        }

        private static bool IsBrokenShader(Shader s)
        {
            return s == null
                || string.IsNullOrEmpty(s.name)
                || string.Equals(s.name, "Hidden/InternalErrorShader", StringComparison.Ordinal);
        }

        private static BossTextureSet AcquireBossTextures(string texPrefix, out TextureCacheEntry entry)
        {
            entry = null;
            if (string.IsNullOrEmpty(texPrefix))
                return default;
            if (TextureCache.TryGetValue(texPrefix, out TextureCacheEntry cached) &&
                cached != null &&
                !cached.Disposed &&
                cached.Set.Loaded)
            {
                cached.RefCount++;
                entry = cached;
                return cached.Set;
            }

            BossTextureSet set = new BossTextureSet { Loaded = true };
            try
            {
                set.Albedo = Resources.Load<Texture2D>(texPrefix + "_albedo");
                set.Normal = Resources.Load<Texture2D>(texPrefix + "_normal");
                set.Roughness = Resources.Load<Texture2D>(texPrefix + "_roughness");
                set.MetallicSmoothness = Resources.Load<Texture2D>(texPrefix + "_metallic_smoothness");
                set.Emissive = Resources.Load<Texture2D>(texPrefix + "_emissive");
            }
            catch
            {
                // Mantem fallback seguro em contextos headless sem Resources.
            }

            entry = new TextureCacheEntry
            {
                Set = set,
                RefCount = 1
            };
            TextureCache[texPrefix] = entry;
            return set;
        }

        private static Texture2D TryAcquireSmoothnessMap(
            string texPrefix,
            Texture2D roughnessTex,
            out SmoothnessCacheEntry entry)
        {
            entry = null;
            if (roughnessTex == null || string.IsNullOrEmpty(texPrefix))
                return null;
            if (SmoothnessCache.TryGetValue(texPrefix, out SmoothnessCacheEntry cached) &&
                cached != null &&
                !cached.Disposed)
            {
                if (cached.LoadFailed)
                    return null;
                if (cached.Texture != null)
                {
                    cached.RefCount++;
                    entry = cached;
                    return cached.Texture;
                }
                cached.Disposed = true;
                SmoothnessCache.Remove(texPrefix);
            }

            if (!roughnessTex.isReadable)
            {
                SmoothnessCache[texPrefix] = new SmoothnessCacheEntry
                {
                    Texture = null,
                    LoadFailed = true,
                    RefCount = 0
                };
                return null;
            }

            Texture2D packed = null;
            try
            {
                int w = roughnessTex.width;
                int h = roughnessTex.height;
                Color32[] src = roughnessTex.GetPixels32();
                Color32[] dst = new Color32[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    byte smoothness = (byte)(255 - src[i].g);
                    dst[i] = new Color32(25, 25, 25, smoothness);
                }

                packed = new Texture2D(w, h, TextureFormat.RGBA32, true, true)
                {
                    name = texPrefix + "_metallic_smoothness",
                    wrapMode = roughnessTex.wrapMode,
                    filterMode = roughnessTex.filterMode,
                    hideFlags = HideFlags.HideAndDontSave
                };
                packed.SetPixels32(dst);
                packed.Apply(true, true);

                entry = new SmoothnessCacheEntry
                {
                    Texture = packed,
                    LoadFailed = false,
                    RefCount = 1
                };
                SmoothnessCache[texPrefix] = entry;
                return packed;
            }
            catch
            {
                DestroyUnityObject(packed);
                SmoothnessCache[texPrefix] = new SmoothnessCacheEntry
                {
                    Texture = null,
                    LoadFailed = true,
                    RefCount = 0
                };
                return null;
            }
        }

        private void BuildPlayableGraph()
        {
            if (string.IsNullOrEmpty(_modelResourcePath) || _animator == null)
            {
                if (_animator != null) _animator.enabled = false;
                return;
            }

            AnimationClip[] clips = AcquireIndexedClips(_modelResourcePath, out ClipCacheEntry clipEntry);
            int found = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                if (clips != null && clips[i] != null)
                    found++;
            }

            if (found == 0)
            {
                ReleaseClipEntry(_modelResourcePath, clipEntry);
                _loadedClipCount = 0;
                _graphReady = false;
                _animator.enabled = false;
                return;
            }

            try
            {
                _animator.enabled = true;
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                _animator.runtimeAnimatorController = null;

                string graphName = string.IsNullOrEmpty(_bossId) ? "DriveBoss" : ("DB_" + _bossId);
                _graph = PlayableGraph.Create(graphName);
                _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

                AnimationPlayableOutput output = AnimationPlayableOutput.Create(_graph, graphName + "_Output", _animator);
                _mixer = AnimationMixerPlayable.Create(_graph, SlotCount);
                output.SetSourcePlayable(_mixer);

                int firstValidSlot = FindFirstValidSlot(clips);
                int initialSlot = clips[SlotIdle] != null ? SlotIdle : firstValidSlot;

                for (int i = 0; i < SlotCount; i++)
                {
                    AnimationClip clip = clips[i];
                    if (clip == null) continue;

                    AnimationClipPlayable playable = AnimationClipPlayable.Create(_graph, clip);
                    playable.SetApplyFootIK(false);
                    playable.SetSpeed(0.0);
                    double initTime = i == SlotIdle
                        ? PositiveMod(_idleLoopClock, Mathf.Max(0.1f, clip.length))
                        : 0.0;
                    playable.SetTime(initTime);

                    _graph.Connect(playable, 0, _mixer, i);
                    _mixer.SetInputWeight(i, i == initialSlot ? 1f : 0f);

                    _playables[i] = playable;
                    _hasClip[i] = true;
                    _clipDurations[i] = Mathf.Max(0.15f, clip.length);
                }

                BuildRedirectTable(firstValidSlot);

                _loadedClipCount = found;
                _graphReady = true;
                _graph.Play();
                _graph.Evaluate(0f);

                _retainedClipKey = _modelResourcePath;
                _retainedClipEntry = clipEntry;
            }
            catch (Exception ex)
            {
                if (_graph.IsValid())
                    _graph.Destroy();
                _graph = default;
                _mixer = default;
                for (int i = 0; i < SlotCount; i++)
                {
                    _playables[i] = default;
                    _hasClip[i] = false;
                    _clipDurations[i] = ReferenceDurationsSec[i];
                    _redirectSlot[i] = -1;
                }
                _loadedClipCount = 0;
                _graphReady = false;
                if (_animator != null)
                    _animator.enabled = false;
                ReleaseClipEntry(_modelResourcePath, clipEntry);
                Debug.LogWarning("[DriveBossAnimationDriver] Failed initializing PlayableGraph for " + _modelResourcePath + ": " + ex.Message);
            }
        }

        private void BuildRedirectTable(int firstValidSlot)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (_hasClip[i])
                {
                    _redirectSlot[i] = i;
                    continue;
                }

                int cursor = i;
                int resolved = firstValidSlot;
                for (int step = 0; step < SlotCount; step++)
                {
                    int next = GetRedirectFallback(cursor);
                    if (next >= 0 && next < SlotCount && _hasClip[next])
                    {
                        resolved = next;
                        break;
                    }
                    if (next == cursor)
                        break;
                    cursor = next;
                }
                _redirectSlot[i] = resolved;
            }
        }

        private static int GetRedirectFallback(int missingSlot)
        {
            switch (missingSlot)
            {
                case SlotCastMagic:
                    return SlotSkill;
                case SlotSkill:
                    return SlotAttack;
                default:
                    return SlotIdle;
            }
        }

        private static AnimationClip[] AcquireIndexedClips(string resourcePath, out ClipCacheEntry entry)
        {
            entry = null;
            if (string.IsNullOrEmpty(resourcePath))
                return null;

            if (ClipCache.TryGetValue(resourcePath, out ClipCacheEntry cached) &&
                cached != null &&
                !cached.Disposed)
            {
                cached.RefCount++;
                entry = cached;
                return cached.Clips;
            }

            AnimationClip[] bySlot = new AnimationClip[SlotCount];
            bool[] isExactMatch = new bool[SlotCount];

            try
            {
                AnimationClip[] raw = Resources.LoadAll<AnimationClip>(resourcePath);
                if (raw != null)
                {
                    for (int i = 0; i < raw.Length; i++)
                    {
                        AnimationClip clip = raw[i];
                        if (clip == null || clip.legacy) continue;
                        if (!TryParseClipName(clip.name, out int slot))
                            continue;

                        bool exact = IsCanonicalExactClipName(clip.name, slot);
                        if (bySlot[slot] == null || (exact && !isExactMatch[slot]))
                        {
                            bySlot[slot] = clip;
                            isExactMatch[slot] = exact;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[DriveBossAnimationDriver] Failed loading clips for " + resourcePath + ": " + ex.Message);
            }

            entry = new ClipCacheEntry
            {
                Clips = bySlot,
                RefCount = 1
            };
            ClipCache[resourcePath] = entry;
            return bySlot;
        }

        private static bool TryParseClipName(string rawName, out int slot)
        {
            slot = SlotIdle;
            if (string.IsNullOrWhiteSpace(rawName)) return false;
            if (rawName.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) return false;

            string clean = StripArmatureAndBlenderSuffix(rawName);
            if (clean.Length == 0) return false;

            for (int i = 0; i < CanonicalClipNames.Length; i++)
            {
                if (string.Equals(clean, CanonicalClipNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    slot = i;
                    return true;
                }
            }

            if (EqualsAny(clean, "birth", "emerge", "appear", "respawn", "revive", "spawn_in"))
            {
                slot = SlotSpawn;
                return true;
            }
            if (EqualsAny(clean, "idle_loop", "idl", "stand", "breath") ||
                clean.EndsWith("_idle", StringComparison.OrdinalIgnoreCase) ||
                clean.EndsWith("_idle_loop", StringComparison.OrdinalIgnoreCase))
            {
                slot = SlotIdle;
                return true;
            }
            if (EqualsAny(clean, "move", "run", "fly", "hover", "float", "stride", "wal", "locomotion", "patrol"))
            {
                slot = SlotWalk;
                return true;
            }
            if (EqualsAny(clean, "att", "atk", "strike", "bite", "slash", "slam", "melee"))
            {
                slot = SlotAttack;
                return true;
            }
            if (EqualsAny(clean, "guard", "block", "brace", "shield", "ward", "parry"))
            {
                slot = SlotDefend;
                return true;
            }
            if (EqualsAny(clean, "cast_magic", "cast", "magic", "spell", "channel", "roar"))
            {
                slot = SlotCastMagic;
                return true;
            }
            if (EqualsAny(clean, "ski", "special", "ultimate", "ult", "ability", "heavy"))
            {
                slot = SlotSkill;
                return true;
            }
            if (EqualsAny(clean, "die", "dead", "defeat", "collapse", "death_fall"))
            {
                slot = SlotDeath;
                return true;
            }

            return false;
        }

        private static string StripArmatureAndBlenderSuffix(string rawName)
        {
            int bar = rawName.LastIndexOf('|');
            string clean = (bar >= 0 ? rawName.Substring(bar + 1) : rawName).Trim();
            while (clean.Length > 4 &&
                   clean[clean.Length - 4] == '.' &&
                   char.IsDigit(clean[clean.Length - 3]) &&
                   char.IsDigit(clean[clean.Length - 2]) &&
                   char.IsDigit(clean[clean.Length - 1]))
            {
                clean = clean.Substring(0, clean.Length - 4).Trim();
            }
            return clean;
        }

        private static bool EqualsAny(string value, params string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (string.Equals(value, candidates[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool IsCanonicalExactClipName(string rawName, int slot)
        {
            if (string.IsNullOrEmpty(rawName) || slot < 0 || slot >= CanonicalClipNames.Length)
                return false;
            int bar = rawName.LastIndexOf('|');
            string clean = (bar >= 0 ? rawName.Substring(bar + 1) : rawName).Trim();
            return string.Equals(clean, CanonicalClipNames[slot], StringComparison.OrdinalIgnoreCase);
        }

        private static int FindFirstValidSlot(AnimationClip[] clips)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (clips[i] != null) return i;
            }
            return SlotIdle;
        }

        private static void EvaluateMix8(
            float speed01,
            float spawn01,
            float attack01,
            float defend01,
            float cast01,
            float skill01,
            float death01,
            float[] weightsOut)
        {
            for (int i = 0; i < SlotCount; i++)
                weightsOut[i] = 0f;

            float remaining = 1f;
            float take;

            take = Mathf.Min(remaining, Mathf.Clamp01(death01));
            weightsOut[SlotDeath] = take;
            remaining -= take;

            take = Mathf.Min(remaining, Mathf.Clamp01(spawn01));
            weightsOut[SlotSpawn] = take;
            remaining -= take;

            take = Mathf.Min(remaining, Mathf.Clamp01(skill01));
            weightsOut[SlotSkill] = take;
            remaining -= take;

            take = Mathf.Min(remaining, Mathf.Clamp01(cast01));
            weightsOut[SlotCastMagic] = take;
            remaining -= take;

            take = Mathf.Min(remaining, Mathf.Clamp01(defend01));
            weightsOut[SlotDefend] = take;
            remaining -= take;

            take = Mathf.Min(remaining, Mathf.Clamp01(attack01));
            weightsOut[SlotAttack] = take;
            remaining -= take;

            if (remaining > 0f)
            {
                float spd = Mathf.Clamp01(speed01);
                weightsOut[SlotWalk] = remaining * spd;
                weightsOut[SlotIdle] = remaining * (1f - spd);
            }

            float sum = 0f;
            for (int i = 0; i < SlotCount; i++)
                sum += weightsOut[i];

            if (sum <= 1e-6f)
            {
                weightsOut[SlotIdle] = 1f;
                return;
            }

            float inv = 1f / sum;
            for (int i = 0; i < SlotCount; i++)
                weightsOut[i] *= inv;
        }

        private static int ResolveDominantSlot(bool isDead, float[] weights)
        {
            if (isDead) return SlotDeath;
            int bestIdx = SlotIdle;
            float bestWeight = -1f;
            for (int i = 0; i < SlotCount; i++)
            {
                if (weights[i] > bestWeight)
                {
                    bestWeight = weights[i];
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private void ResetPlayableTime(int slot)
        {
            if (_graphReady && _graph.IsValid() && slot >= 0 && slot < SlotCount && _hasClip[slot])
                _playables[slot].SetTime(0.0);
        }

        private void ResetRedirectedPlayableTime(int slot)
        {
            if (!_graphReady || !_graph.IsValid() || slot < 0 || slot >= SlotCount || _hasClip[slot])
                return;
            int target = _redirectSlot[slot];
            if (target >= 0 && target < SlotCount && _hasClip[target])
                _playables[target].SetTime(0.0);
        }

        private void EvaluatePlayableGraph(float dt)
        {
            for (int i = 0; i < SlotCount; i++)
                _mixerWeights[i] = 0f;

            for (int i = 0; i < SlotCount; i++)
            {
                float w = _currentWeights[i];
                if (w <= 1e-5f) continue;

                int targetSlot = _hasClip[i] ? i : _redirectSlot[i];
                if (targetSlot >= 0 && targetSlot < SlotCount && _hasClip[targetSlot])
                    _mixerWeights[targetSlot] += w;
            }

            float total = 0f;
            for (int i = 0; i < SlotCount; i++)
            {
                if (_hasClip[i]) total += _mixerWeights[i];
            }
            float inv = total > 1e-5f ? 1f / total : 1f;

            for (int i = 0; i < SlotCount; i++)
            {
                if (!_hasClip[i]) continue;

                float dur = _clipDurations[i];
                float maxTime = Mathf.Max(0.005f, dur - 0.005f);

                if (i == SlotIdle)
                {
                    _playables[i].SetTime(PositiveMod(_idleLoopClock, dur));
                }
                else if (i == SlotWalk)
                {
                    _playables[i].SetTime(PositiveMod(_walkLoopClock, dur));
                }
                else if (TryResolveActiveOneShotSample(i, maxTime, out double sampleTime))
                {
                    _playables[i].SetTime(sampleTime);
                }

                _mixer.SetInputWeight(i, _mixerWeights[i] * inv);
            }

            _graph.Evaluate(dt);
        }

        private bool TryResolveActiveOneShotSample(int slot, float maxTime, out double sampleTime)
        {
            if (TrySampleDirectOneShot(slot, maxTime, out sampleTime))
                return true;

            for (int src = 0; src < SlotCount; src++)
            {
                if (_hasClip[src] || _redirectSlot[src] != slot)
                    continue;
                if (TrySampleDirectOneShot(src, maxTime, out sampleTime))
                    return true;
            }

            sampleTime = 0.0;
            return false;
        }

        private bool TrySampleDirectOneShot(int slot, float maxTime, out double sampleTime)
        {
            sampleTime = 0.0;
            switch (slot)
            {
                case SlotSpawn:
                    if (!_spawnActive) return false;
                    sampleTime = Mathf.Clamp01(_spawnElapsed / Mathf.Max(0.10f, _spawnDuration)) * maxTime;
                    return true;
                case SlotAttack:
                    if (!_attackActive) return false;
                    sampleTime = Mathf.Clamp01(_attackElapsed / Mathf.Max(0.10f, _attackDuration)) * maxTime;
                    return true;
                case SlotDefend:
                    if (!_defendActive) return false;
                    sampleTime = Mathf.Clamp01(_defendElapsed / Mathf.Max(0.10f, _defendDuration)) * maxTime;
                    return true;
                case SlotCastMagic:
                    if (!_castActive) return false;
                    sampleTime = Mathf.Clamp01(_castElapsed / Mathf.Max(0.10f, _castDuration)) * maxTime;
                    return true;
                case SlotSkill:
                    if (!_skillActive) return false;
                    sampleTime = Mathf.Clamp01(_skillElapsed / Mathf.Max(0.10f, _skillDuration)) * maxTime;
                    return true;
                case SlotDeath:
                    if (!_isDead) return false;
                    sampleTime = Mathf.Clamp01(_deathElapsed / Mathf.Max(0.10f, _deathDuration)) * maxTime;
                    return true;
                default:
                    return false;
            }
        }

        private void ApplyProceduralOffsets()
        {
            if (_visualRoot == null) return;

            bool fullProcedural = !_graphReady || _loadedClipCount == 0;
            float intensityFreq = (_isEnraged ? 1.25f : 1.0f) * (_phase >= 3 ? 1.15f : 1.0f);
            float t = _clock + _internalPhase;

            Vector3 posOff = Vector3.zero;
            Vector3 rotOff = Vector3.zero;
            Vector3 scaleMult = Vector3.one;

            if (_isDead)
            {
                if (!HasRealClip(SlotDeath))
                {
                    float u = Mathf.Clamp01(_deathElapsed / Mathf.Max(0.25f, _deathDuration));
                    float ease = 0.45f * (u * u) + 0.55f * (u * u * u);
                    rotOff.x = ease * DeathToppleDegrees;
                    rotOff.z = ease * 10f;
                    posOff.y = -ease * DeathSinkHeightRatio * _scaleMeters;
                    float settle = Mathf.Lerp(1f, 0.92f, ease);
                    scaleMult = new Vector3(settle, settle, settle);
                }
            }
            else if (_spawnActive)
            {
                float u = Mathf.Clamp01(_spawnElapsed / Mathf.Max(0.25f, _spawnDuration));
                float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                float spawnScale = Mathf.Lerp(SpawnMinScale, 1f, easeOut) + Mathf.Sin(u * Mathf.PI) * SpawnOvershootAmp;
                scaleMult = new Vector3(spawnScale, spawnScale, spawnScale);
                float riseDepth = HasRealClip(SlotSpawn) ? 0.08f : 0.22f;
                posOff.y = (1f - easeOut) * -riseDepth * _scaleMeters;
            }
            else if (_skillActive)
            {
                float u = Mathf.Clamp01(_skillElapsed / Mathf.Max(0.20f, _skillDuration));
                if (HasRealClip(SlotSkill) && !fullProcedural)
                {
                    float pulse = Mathf.Sin(u * Mathf.PI) * 0.045f;
                    scaleMult = new Vector3(1f + pulse, 1f + pulse * 0.8f, 1f + pulse);
                }
                else
                {
                    ApplyProceduralSkill(u, ref posOff, ref rotOff, ref scaleMult);
                }
            }
            else if (_castActive)
            {
                float u = Mathf.Clamp01(_castElapsed / Mathf.Max(0.20f, _castDuration));
                float charge = u < 0.78f ? (u / 0.78f) : Mathf.Clamp01(1f - (u - 0.78f) / 0.22f);
                if (HasRealClip(SlotCastMagic) && !fullProcedural)
                {
                    float swell = 1f + charge * 0.028f;
                    scaleMult = new Vector3(swell, swell, swell);
                }
                else
                {
                    float hoverWave = Mathf.Sin(t * 5.2f) * 0.015f * charge;
                    posOff.y = (0.06f * charge + hoverWave) * _scaleMeters;
                    rotOff.x = -12f * charge;
                    float swell = 1f + 0.04f * charge;
                    scaleMult = new Vector3(swell, swell, swell);
                }
            }
            else if (_defendActive)
            {
                float u = Mathf.Clamp01(_defendElapsed / Mathf.Max(0.20f, _defendDuration));
                float guardEnv = u < 0.18f
                    ? (u / 0.18f)
                    : (u > 0.80f ? Mathf.Clamp01((1f - u) / 0.20f) : 1f);
                if (HasRealClip(SlotDefend) && !fullProcedural)
                {
                    float brace = 1f + guardEnv * 0.02f;
                    scaleMult = new Vector3(brace, 1f - guardEnv * 0.012f, brace);
                }
                else
                {
                    posOff.y = -0.04f * guardEnv * _scaleMeters;
                    rotOff.x = -6f * guardEnv;
                    rotOff.y = 6f * guardEnv;
                    scaleMult = new Vector3(
                        1f + 0.05f * guardEnv,
                        1f - 0.08f * guardEnv,
                        1f + 0.05f * guardEnv);
                }
            }
            else if (_attackActive)
            {
                float u = Mathf.Clamp01(_attackElapsed / Mathf.Max(0.18f, _attackDuration));
                if (HasRealClip(SlotAttack) && !fullProcedural)
                {
                    float punch = Mathf.Sin(Mathf.Clamp01((u - 0.25f) / 0.45f) * Mathf.PI) * 0.025f;
                    scaleMult = new Vector3(1f + punch, 1f + punch, 1f + punch);
                }
                else
                {
                    ApplyProceduralAttack(u, ref posOff, ref rotOff, ref scaleMult);
                }
            }
            else
            {
                bool hasWalk = HasRealClip(SlotWalk) && !fullProcedural;
                bool hasIdle = HasRealClip(SlotIdle) && !fullProcedural;

                if (_moveSpeed01 > 0.04f && !hasWalk)
                {
                    ApplyProceduralWalk(t * intensityFreq, _moveSpeed01, ref posOff, ref rotOff, ref scaleMult);
                }
                else if (!hasIdle)
                {
                    float breath = Mathf.Sin(t * 1.75f * intensityFreq);
                    float sway = Mathf.Sin(t * 0.95f * intensityFreq);
                    scaleMult = new Vector3(
                        1f - breath * 0.010f,
                        1f + breath * 0.024f,
                        1f - breath * 0.010f);
                    rotOff.z = sway * 1.6f;
                    rotOff.x = breath * 1.2f;
                }
                else if (_isEnraged || _phase >= 2)
                {
                    float pulse = Mathf.Sin(t * 2.6f * intensityFreq) * (_isEnraged ? 0.014f : 0.008f);
                    scaleMult = new Vector3(1f + pulse, 1f + pulse, 1f + pulse);
                }
            }

            if (!_isDead && _phaseFlareRemaining > 0f)
            {
                float pu = Mathf.Clamp01(_phaseFlareRemaining / PhaseFlareDurationSec);
                float flareScale = Mathf.Sin(pu * Mathf.PI) * 0.048f;
                scaleMult *= (1f + flareScale);
            }

            if (!_isDead && _isEnraged && fullProcedural)
            {
                rotOff.z += Mathf.Sin(t * 23f) * 0.55f;
            }

            _visualRoot.localPosition = _baseLocalPos + posOff;
            _visualRoot.localRotation = _baseLocalRot * Quaternion.Euler(rotOff);
            _visualRoot.localScale = Vector3.Scale(_baseLocalScale, scaleMult);
        }

        private void ApplyProceduralWalk(
            float t,
            float speed01,
            ref Vector3 posOff,
            ref Vector3 rotOff,
            ref Vector3 scaleMult)
        {
            float w = Mathf.Clamp01(speed01);
            switch (_rigArchetype)
            {
                case RigQuadruped:
                {
                    float phase = t * 7.2f;
                    float gallop = Mathf.Abs(Mathf.Sin(phase));
                    posOff.y = gallop * 0.042f * _scaleMeters * w;
                    rotOff.x = (10f + Mathf.Sin(phase) * 2.5f) * w;
                    rotOff.z = Mathf.Sin(phase * 0.5f) * 1.6f * w;
                    scaleMult = new Vector3(1f, 1f + Mathf.Sin(phase) * 0.018f * w, 1f);
                    break;
                }
                case RigCrustacean:
                {
                    float phase = t * 6.4f;
                    float scuttle = Mathf.Sin(phase);
                    posOff.x = scuttle * 0.032f * _scaleMeters * w;
                    posOff.y = Mathf.Abs(Mathf.Cos(phase)) * 0.018f * _scaleMeters * w;
                    rotOff.x = 4f * w;
                    rotOff.z = scuttle * 5.2f * w;
                    break;
                }
                case RigBipedFourArmRobed:
                {
                    float phase = t * 3.2f;
                    posOff.y = Mathf.Sin(phase) * 0.035f * _scaleMeters * w;
                    rotOff.x = 4f * w;
                    rotOff.z = Mathf.Sin(phase * 0.5f) * 1.8f * w;
                    break;
                }
                case RigBipedFourArmTail:
                {
                    float phase = t * 4.1f;
                    posOff.y = Mathf.Abs(Mathf.Sin(phase)) * 0.026f * _scaleMeters * w;
                    rotOff.x = 6f * w;
                    rotOff.y = Mathf.Sin(phase * 0.5f) * 2.0f * w;
                    rotOff.z = Mathf.Sin(phase) * 2.6f * w;
                    break;
                }
                case RigBipedTail:
                {
                    float phase = t * 4.4f;
                    posOff.y = Mathf.Abs(Mathf.Sin(phase)) * 0.030f * _scaleMeters * w;
                    rotOff.x = 7.2f * w;
                    rotOff.y = Mathf.Sin(phase * 0.5f) * 2.4f * w;
                    rotOff.z = Mathf.Sin(phase) * 3.0f * w;
                    break;
                }
                default: // RigBiped
                {
                    float phase = t * 4.8f;
                    posOff.y = Mathf.Abs(Mathf.Sin(phase)) * 0.028f * _scaleMeters * w;
                    rotOff.x = 6.5f * w;
                    rotOff.z = Mathf.Sin(phase) * 2.8f * w;
                    break;
                }
            }
        }

        private void ApplyProceduralAttack(
            float u,
            ref Vector3 posOff,
            ref Vector3 rotOff,
            ref Vector3 scaleMult)
        {
            if (u < 0.32f)
            {
                float a = u / 0.32f;
                float ease = a * a;
                posOff.z = -0.09f * ease * _scaleMeters;
                rotOff.x = -11f * ease;
                scaleMult = new Vector3(1f + 0.03f * ease, 1f - 0.05f * ease, 1f + 0.03f * ease);
            }
            else if (u < 0.62f)
            {
                float a = (u - 0.32f) / 0.30f;
                float lunge = Mathf.Sin(a * Mathf.PI * 0.5f);
                posOff.z = Mathf.Lerp(-0.09f, 0.18f, lunge) * _scaleMeters;
                rotOff.x = Mathf.Lerp(-11f, 15f, lunge);
                scaleMult = new Vector3(
                    Mathf.Lerp(1.03f, 0.98f, lunge),
                    Mathf.Lerp(0.95f, 1.04f, lunge),
                    Mathf.Lerp(1.03f, 1.04f, lunge));
            }
            else
            {
                float a = (u - 0.62f) / 0.38f;
                float rec = 1f - a;
                float smooth = rec * rec;
                posOff.z = 0.18f * smooth * _scaleMeters;
                rotOff.x = 15f * smooth;
                scaleMult = new Vector3(1f - 0.02f * smooth, 1f + 0.04f * smooth, 1f + 0.04f * smooth);
            }
        }

        private void ApplyProceduralSkill(
            float u,
            ref Vector3 posOff,
            ref Vector3 rotOff,
            ref Vector3 scaleMult)
        {
            if (u < 0.38f)
            {
                float a = u / 0.38f;
                float ease = 1f - (1f - a) * (1f - a);
                posOff.y = 0.09f * ease * _scaleMeters;
                rotOff.x = -14f * ease;
                scaleMult = new Vector3(1f - 0.04f * ease, 1f + 0.07f * ease, 1f - 0.04f * ease);
            }
            else if (u < 0.60f)
            {
                float a = (u - 0.38f) / 0.22f;
                float slam = Mathf.Sin(a * Mathf.PI * 0.5f);
                posOff.y = Mathf.Lerp(0.09f, -0.04f, slam) * _scaleMeters;
                rotOff.x = Mathf.Lerp(-14f, 16f, slam);
                scaleMult = new Vector3(
                    Mathf.Lerp(0.96f, 1.10f, slam),
                    Mathf.Lerp(1.07f, 0.86f, slam),
                    Mathf.Lerp(0.96f, 1.10f, slam));
            }
            else
            {
                float a = (u - 0.60f) / 0.40f;
                float rec = 1f - a;
                float smooth = rec * rec;
                posOff.y = -0.04f * smooth * _scaleMeters;
                rotOff.x = 16f * smooth;
                scaleMult = new Vector3(
                    1f + 0.10f * smooth,
                    1f - 0.14f * smooth,
                    1f + 0.10f * smooth);
            }
        }

        private void ApplyDynamicEmission()
        {
            if (_mpb == null || _renderers.Count == 0) return;

            float t = _clock + _internalPhase;
            float pulseSpeed = _isEnraged ? 5.2f : (_phase >= 3 ? 3.8f : (_phase == 2 ? 3.0f : 2.3f));
            float heartbeat = 0.5f + 0.5f * Mathf.Sin(t * pulseSpeed);

            float deathFade = _isDead
                ? Mathf.Clamp01(1f - (_deathElapsed / Mathf.Max(0.25f, _deathDuration)))
                : 1f;

            float spawnFlare = 0f;
            if (!_isDead && _spawnActive)
            {
                float su = Mathf.Clamp01(_spawnElapsed / Mathf.Max(0.15f, _spawnDuration));
                spawnFlare = Mathf.Pow(Mathf.Sin(su * Mathf.PI), 0.75f);
            }

            float defendWeight = (!_isDead && _defendActive) ? 1f : 0f;
            float defendPulse = 0.55f + 0.45f * Mathf.Sin(t * 6.4f);
            Color wardColor = Color.Lerp(WardCyan, WardGold, 0.35f + 0.30f * Mathf.Sin(t * 4.0f));

            float castCharge = (!_isDead && _castActive)
                ? Mathf.Clamp01(_castElapsed / Mathf.Max(0.15f, _castDuration))
                : 0f;
            Color castColor = Color.Lerp(_primaryColor, _secondaryColor, castCharge * 0.70f);

            float skillIntensity = 0f;
            if (!_isDead && _skillActive)
            {
                float ku = Mathf.Clamp01(_skillElapsed / Mathf.Max(0.15f, _skillDuration));
                skillIntensity = Mathf.Sin(ku * Mathf.PI * 0.88f + 0.12f);
            }
            Color skillColor = Color.Lerp(_primaryColor, _secondaryColor, 0.35f + 0.45f * Mathf.Sin(t * 7.8f));

            float phaseWeight = _phase >= 3 ? 0.55f : (_phase == 2 ? 0.28f : 0f);
            Color phaseTint = Color.Lerp(_primaryColor, _secondaryColor, _phase >= 3 ? 0.65f : 0.35f);
            float phaseFlare = (!_isDead && _phaseFlareRemaining > 0f)
                ? Mathf.Clamp01(_phaseFlareRemaining / PhaseFlareDurationSec)
                : 0f;

            float enragePulse = (!_isDead && _isEnraged) ? (0.45f + 0.55f * Mathf.Sin(t * 7.2f)) : 0f;
            float hitFlash = _hitFlashRemaining > 0f
                ? Mathf.Clamp01(_hitFlashRemaining / HitFlashDurationSec)
                : 0f;

            for (int i = 0; i < _renderers.Count; i++)
            {
                Renderer r = _renderers[i];
                if (r == null) continue;

                Color baseEmis = i < _baseEmissionColors.Count
                    ? _baseEmissionColors[i]
                    : (_primaryColor * 0.24f);

                Color finalEmis = baseEmis * (0.84f + heartbeat * 0.32f);

                if (phaseWeight > 0.01f)
                    finalEmis += phaseTint * (phaseWeight * (0.55f + heartbeat * 0.45f));
                if (phaseFlare > 0.01f)
                    finalEmis += Color.Lerp(_secondaryColor, HitFlashTint, 0.35f) * (phaseFlare * 1.95f);
                if (enragePulse > 0.01f)
                    finalEmis += EnrageCrimson * (enragePulse * 1.45f);
                if (spawnFlare > 0.01f)
                    finalEmis += Color.Lerp(_primaryColor, WardCyan, 0.45f) * (spawnFlare * 1.65f);
                if (defendWeight > 0.01f)
                    finalEmis += wardColor * (defendWeight * defendPulse * 1.40f);
                if (castCharge > 0.01f)
                    finalEmis += castColor * (Mathf.Pow(castCharge, 0.85f) * (1.65f + heartbeat * 0.45f));
                if (skillIntensity > 0.01f)
                    finalEmis += skillColor * (skillIntensity * (2.40f + heartbeat * 0.65f));
                if (hitFlash > 0.01f)
                    finalEmis += HitFlashTint * (hitFlash * 2.50f);

                finalEmis *= deathFade;

                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, finalEmis);
                r.SetPropertyBlock(_mpb);
            }
        }

        private static double PositiveMod(float value, float modulus)
        {
            if (modulus <= 1e-4f) return 0.0;
            double r = value % modulus;
            if (r < 0.0) r += modulus;
            return r;
        }

        private static float ComputePhaseOffset(GameObject go)
        {
            if (go == null) return 0f;
            return Mathf.Abs(go.GetHashCode() % 113) * 0.317f;
        }

        private static void ReleaseClipEntry(string key, ClipCacheEntry entry)
        {
            if (entry == null || entry.Disposed) return;
            entry.RefCount = Mathf.Max(0, entry.RefCount - 1);
        }

        private static void ReleaseTextureEntry(string key, TextureCacheEntry entry)
        {
            if (entry == null || entry.Disposed) return;
            entry.RefCount = Mathf.Max(0, entry.RefCount - 1);
        }

        private static void ReleaseSmoothnessEntry(string key, SmoothnessCacheEntry entry)
        {
            if (entry == null || entry.Disposed) return;
            entry.RefCount = Mathf.Max(0, entry.RefCount - 1);
            if (entry.RefCount > 0) return;

            if (entry.Texture != null && IsSmoothnessTextureReferencedByLiveDriver(entry.Texture))
                return;

            entry.Disposed = true;
            if (!string.IsNullOrEmpty(key) &&
                SmoothnessCache.TryGetValue(key, out SmoothnessCacheEntry current) &&
                ReferenceEquals(current, entry))
            {
                SmoothnessCache.Remove(key);
            }
            DestroyUnityObject(entry.Texture);
            entry.Texture = null;
        }

        private void ReleaseRetainedClips()
        {
            string key = _retainedClipKey;
            ClipCacheEntry entry = _retainedClipEntry;
            _retainedClipKey = string.Empty;
            _retainedClipEntry = null;
            ReleaseClipEntry(key, entry);
        }

        private void ReleaseRetainedTextures()
        {
            string key = _retainedTextureKey;
            TextureCacheEntry entry = _retainedTextureEntry;
            _retainedTextureKey = string.Empty;
            _retainedTextureEntry = null;
            ReleaseTextureEntry(key, entry);
        }

        private void ReleaseRetainedSmoothness()
        {
            string key = _retainedSmoothnessKey;
            SmoothnessCacheEntry entry = _retainedSmoothnessEntry;
            _retainedSmoothnessKey = string.Empty;
            _retainedSmoothnessEntry = null;
            ReleaseSmoothnessEntry(key, entry);
        }

        private void ReleaseAllRetainedCacheRefs()
        {
            ReleaseRetainedClips();
            ReleaseRetainedSmoothness();
            ReleaseRetainedTextures();
        }

        private void DisposeGraph()
        {
            if (_graph.IsValid())
                _graph.Destroy();
            _graph = default;
            _mixer = default;
            for (int i = 0; i < SlotCount; i++)
                _playables[i] = default;
            _graphReady = false;
            _loadedClipCount = 0;
            ReleaseRetainedClips();
        }

        private void DisposeOwnedMaterials()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                Material mat = _ownedMaterials[i];
                if (mat == null) continue;
                DestroyUnityObject(mat);
            }
            _ownedMaterials.Clear();
            ReleaseRetainedSmoothness();
            ReleaseRetainedTextures();
        }

        private void OnDestroy()
        {
            ActiveDrivers.Remove(this);
            DisposeGraph();
            DisposeOwnedMaterials();
        }
    }
}
