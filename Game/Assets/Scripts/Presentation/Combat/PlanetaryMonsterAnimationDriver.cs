using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Combat
{
    /// <summary>
    /// Driver de animacao esqueletica 8-clipes (Spawn, Idle, Walk, Attack, Defend, CastMagic, Skill, Death)
    /// via PlayableGraph manual + AnimationMixerPlayable + upgrade automatico URP/Lit PBR e emissao via
    /// MaterialPropertyBlock para os 16 Monstros Planetarios AAA de Ferrum-IX (Mapa 3) e No-Zero (Mapa 4).
    /// </summary>
    public sealed class PlanetaryMonsterAnimationDriver : MonoBehaviour
    {
        private const int SlotCount = PlanetaryMonsterAnimRules.ClipCount;
        private const float CrossfadeDurationSec = 0.12f;
        private const float CrossfadeTimeConstantSec = 0.04f;
        private const float DefendAuraPulseSpeed = 1.2f;
        private const float DefaultSpawnDurationSec = 1.50f;
        private const float DefaultAttackDurationSec = 1.07f;
        private const float DefaultDefendDurationSec = 1.20f;
        private const float DefaultCastMagicDurationSec = 1.60f;
        private const float DefaultSkillDurationSec = 1.80f;
        private const float DefaultDeathDurationSec = 1.73f;
        private const float HitFlashDurationSec = 0.18f;
        private const float MaxBankRollDeg = 24f;

        private const string TranslucentJellyId = "pm_agua_viva_osso";
        private const string TranslucentCathedralId = "pm_lesma_catedral";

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
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");

        private static readonly Color WardCyan = new Color(0.26f, 0.90f, 1.00f);
        private static readonly Color WardGold = new Color(1.00f, 0.85f, 0.42f);
        private static readonly Color HitFlashTint = new Color(1.00f, 0.94f, 0.84f);

        private static readonly Dictionary<string, AnimationClip[]> ClipCache =
            new Dictionary<string, AnimationClip[]>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, SpeciesTextureSet> TextureCache =
            new Dictionary<string, SpeciesTextureSet>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, Texture2D> SmoothnessCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private struct SpeciesTextureSet
        {
            public bool Loaded;
            public Texture2D Albedo;
            public Texture2D Normal;
            public Texture2D Roughness;
            public Texture2D MetallicSmoothness;
            public Texture2D Emissive;
        }

        private PlanetaryMonsterSpeciesDef _species;
        private Transform _modelRoot;
        private Animator _animator;

        private Color _primaryColor = new Color(0.35f, 0.82f, 1.00f);
        private Color _secondaryColor = new Color(0.85f, 0.56f, 0.25f);
        private float _scaleMeters = 2.6f;
        private PlanetaryMonsterLocomotionMode _locomotionMode = PlanetaryMonsterLocomotionMode.Grounded;
        private bool _isTranslucentJelly;
        private bool _isTranslucentCathedral;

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

        private Transform _primaryHeadBone;
        private readonly List<Transform> _headBones = new List<Transform>(3);

        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot = Quaternion.identity;
        private Vector3 _baseLocalScale = Vector3.one;

        private PlanetaryMonsterAnimState _activeState = PlanetaryMonsterAnimState.Idle;
        private bool _initialized;
        private bool _isDead;
        private float _clock;
        private float _idleLoopClock;
        private float _walkLoopClock;
        private float _internalPhase;
        private float _currentRollDeg;

        private float _spawnElapsed;
        private float _spawnDuration = DefaultSpawnDurationSec;
        private bool _spawnActive;

        private float _attackElapsed;
        private float _attackDuration = DefaultAttackDurationSec;
        private bool _attackActive;

        private float _defendElapsed;
        private float _defendDuration = DefaultDefendDurationSec;
        private bool _defendActive;
        private bool _defendAuraActive;
        private bool _defendAuraFromActive;
        private float _defendAuraClock;

        private float _castElapsed;
        private float _castDuration = DefaultCastMagicDurationSec;
        private bool _castActive;

        private float _skillElapsed;
        private float _skillDuration = DefaultSkillDurationSec;
        private bool _skillActive;

        private float _deathElapsed;
        private float _deathDuration = DefaultDeathDurationSec;

        private float _hitFlashRemaining;

        public bool IsInitialized => _initialized;
        public int LoadedClipCount => _loadedClipCount;
        public PlanetaryMonsterAnimState ActiveState => _activeState;

        public static void ClearCaches()
        {
            ClipCache.Clear();
            TextureCache.Clear();
            foreach (var kv in SmoothnessCache)
            {
                Texture2D tex = kv.Value;
                if (tex == null) continue;
                if (Application.isPlaying) Destroy(tex);
                else DestroyImmediate(tex);
            }
            SmoothnessCache.Clear();
        }

        public void RefreshBaseTransform()
        {
            if (_modelRoot == null) return;
            _baseLocalPos = _modelRoot.localPosition;
            _baseLocalRot = _modelRoot.localRotation;
            _baseLocalScale = _modelRoot.localScale;
        }

        public void Initialize(PlanetaryMonsterSpeciesDef species, Transform modelRoot)
        {
            DisposeGraph();
            DisposeOwnedMaterials();

            _species = species;
            _modelRoot = modelRoot != null ? modelRoot : transform;

            string speciesId = species != null ? (species.SpeciesId ?? string.Empty) : string.Empty;
            _locomotionMode = species != null ? species.LocomotionMode : PlanetaryMonsterLocomotionMode.Grounded;
            _scaleMeters = species != null ? Mathf.Max(0.8f, species.ScaleMeters) : 2.6f;
            _primaryColor = ParseHex(species != null ? species.PrimaryHex : null, new Color(0.35f, 0.82f, 1.00f));
            _secondaryColor = ParseHex(species != null ? species.SecondaryHex : null, new Color(0.85f, 0.56f, 0.25f));
            _isTranslucentJelly = string.Equals(speciesId, TranslucentJellyId, StringComparison.OrdinalIgnoreCase);
            _isTranslucentCathedral = string.Equals(speciesId, TranslucentCathedralId, StringComparison.OrdinalIgnoreCase);

            _baseLocalPos = _modelRoot.localPosition;
            _baseLocalRot = _modelRoot.localRotation;
            _baseLocalScale = _modelRoot.localScale;
            _internalPhase = ComputePhaseOffset(gameObject);
            _clock = 0f;
            _idleLoopClock = _internalPhase;
            _walkLoopClock = _internalPhase * 0.65f;
            _currentRollDeg = 0f;
            _mpb = new MaterialPropertyBlock();

            InitDefaultDurationsAndRedirects();
            ResetTimersAndWeights(clearDeath: true);

            ConfigureHierarchyAndBounds();
            UpgradeMaterialsToUrpPbr(speciesId);
            BuildPlayableGraph(speciesId);

            _activeState = PlanetaryMonsterAnimState.Idle;
            _initialized = true;
        }

        private void InitDefaultDurationsAndRedirects()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                _hasClip[i] = false;
                _clipDurations[i] = PlanetaryMonsterAnimRules.GetReferenceDurationSec((PlanetaryMonsterAnimState)i);
                _redirectSlot[i] = -1;
                _targetWeights[i] = 0f;
                _currentWeights[i] = 0f;
                _mixerWeights[i] = 0f;
            }
            _currentWeights[(int)PlanetaryMonsterAnimState.Idle] = 1f;
        }

        private void ResetTimersAndWeights(bool clearDeath)
        {
            _spawnActive = false;
            _spawnElapsed = 0f;
            _spawnDuration = DefaultSpawnDurationSec;

            _attackActive = false;
            _attackElapsed = 0f;
            _attackDuration = DefaultAttackDurationSec;

            _defendActive = false;
            _defendElapsed = 0f;
            _defendDuration = DefaultDefendDurationSec;
            _defendAuraActive = false;
            _defendAuraFromActive = false;
            _defendAuraClock = 0f;

            _castActive = false;
            _castElapsed = 0f;
            _castDuration = DefaultCastMagicDurationSec;

            _skillActive = false;
            _skillElapsed = 0f;
            _skillDuration = DefaultSkillDurationSec;

            _hitFlashRemaining = 0f;

            if (clearDeath)
            {
                _isDead = false;
                _deathElapsed = 0f;
                _deathDuration = Mathf.Max(0.6f, _clipDurations[(int)PlanetaryMonsterAnimState.Death]);
            }

            for (int i = 0; i < SlotCount; i++)
            {
                _targetWeights[i] = 0f;
                _currentWeights[i] = 0f;
                _mixerWeights[i] = 0f;
            }
            _currentWeights[(int)PlanetaryMonsterAnimState.Idle] = 1f;
        }

        private void ConfigureHierarchyAndBounds()
        {
            _primaryHeadBone = null;
            _headBones.Clear();

            Transform exactHeadC = null;
            Transform exactHeadL = null;
            Transform exactHeadR = null;
            List<Transform> fallbackHeadBones = null;

            var allTransforms = _modelRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;
                t.gameObject.isStatic = false;

                if (t == _modelRoot) continue;
                string boneName = t.name;
                if (string.IsNullOrEmpty(boneName)) continue;

                if (string.Equals(boneName, "Head_C", StringComparison.OrdinalIgnoreCase))
                {
                    if (exactHeadC == null) exactHeadC = t;
                }
                else if (string.Equals(boneName, "Head_L", StringComparison.OrdinalIgnoreCase))
                {
                    if (exactHeadL == null) exactHeadL = t;
                }
                else if (string.Equals(boneName, "Head_R", StringComparison.OrdinalIgnoreCase))
                {
                    if (exactHeadR == null) exactHeadR = t;
                }
                else if (boneName.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         boneName.IndexOf("mouth", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (fallbackHeadBones == null)
                        fallbackHeadBones = new List<Transform>(3);
                    fallbackHeadBones.Add(t);
                }
            }

            if (exactHeadC != null || exactHeadL != null || exactHeadR != null)
            {
                if (exactHeadC != null) _headBones.Add(exactHeadC);
                if (exactHeadL != null) _headBones.Add(exactHeadL);
                if (exactHeadR != null) _headBones.Add(exactHeadR);
                _primaryHeadBone = exactHeadC != null ? exactHeadC : _headBones[0];
            }
            else if (fallbackHeadBones != null && fallbackHeadBones.Count > 0)
            {
                for (int i = 0; i < fallbackHeadBones.Count; i++)
                    _headBones.Add(fallbackHeadBones[i]);
                _primaryHeadBone = _headBones[0];
            }

            _animator = _modelRoot.GetComponentInChildren<Animator>(true);
            if (_animator == null)
                _animator = _modelRoot.gameObject.AddComponent<Animator>();
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.runtimeAnimatorController = null;

            _renderers.Clear();
            var smrs = _modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            float boundExtent = Mathf.Max(8f, _scaleMeters * 3.5f);
            Bounds expandedBounds = new Bounds(Vector3.zero, new Vector3(boundExtent, boundExtent, boundExtent));

            for (int i = 0; i < smrs.Length; i++)
            {
                var smr = smrs[i];
                if (smr == null) continue;
                smr.updateWhenOffscreen = true;
                smr.localBounds = expandedBounds;
                _renderers.Add(smr);
            }

            var mrs = _modelRoot.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                var mr = mrs[i];
                if (mr != null)
                    _renderers.Add(mr);
            }
        }

        public bool TryGetPrimaryHeadWorldPosition(out Vector3 worldPos)
        {
            if (_primaryHeadBone != null)
            {
                worldPos = _primaryHeadBone.position;
                return true;
            }

            for (int i = 0; i < _headBones.Count; i++)
            {
                Transform bone = _headBones[i];
                if (bone != null)
                {
                    worldPos = bone.position;
                    return true;
                }
            }

            worldPos = Vector3.zero;
            return false;
        }

        public int TryGetHeadWorldPositions(List<Vector3> results)
        {
            if (results == null)
                return 0;

            results.Clear();
            for (int i = 0; i < _headBones.Count; i++)
            {
                Transform bone = _headBones[i];
                if (bone != null)
                    results.Add(bone.position);
            }

            return results.Count;
        }

        private void UpgradeMaterialsToUrpPbr(string speciesId)
        {
            string texPrefix = _species != null && !string.IsNullOrEmpty(_species.TexturePrefix)
                ? _species.TexturePrefix
                : (!string.IsNullOrEmpty(speciesId) ? $"{PlanetaryMonsterCatalog.TexturesRoot}/tex_{speciesId}" : string.Empty);

            SpeciesTextureSet texSet = LoadSpeciesTextures(texPrefix);
            Texture2D derivedSmoothness = (texSet.MetallicSmoothness == null && texSet.Roughness != null)
                ? TryGetOrBuildSmoothnessMap(texPrefix, texSet.Roughness)
                : null;

            Shader urpLit = FindUsableUrpLitShader();

            bool isTranslucentSpecies = _isTranslucentJelly || _isTranslucentCathedral;
            _baseEmissionColors.Clear();

            for (int r = 0; r < _renderers.Count; r++)
            {
                var renderer = _renderers[r];
                if (renderer == null) continue;

                Material[] mats = renderer.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    _baseEmissionColors.Add(ComputeFallbackBaseEmission(hasEmissiveMap: false, isTranslucentSpecies));
                    continue;
                }

                bool replacedAny = false;
                Color cachedRendererEmission = Color.black;
                bool hasCachedEmission = false;

                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (urpLit == null)
                    {
                        if (!hasCachedEmission)
                        {
                            cachedRendererEmission = ReadOrFallbackEmission(src, texSet.Emissive != null, isTranslucentSpecies);
                            hasCachedEmission = true;
                        }
                        continue;
                    }

                    Material upgraded = new Material(urpLit)
                    {
                        name = src != null
                            ? (src.name + "_PM_URP")
                            : ($"PM_{speciesId}_{r}_{m}")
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
                        else tint = Color.Lerp(_primaryColor, Color.white, 0.35f);
                    }
                    else if (src != null && src.HasProperty(BaseColorId))
                    {
                        Color srcColor = src.GetColor(BaseColorId);
                        if (srcColor.maxColorComponent > 0.05f)
                            tint = Color.Lerp(Color.white, srcColor, 0.15f);
                    }

                    if (texSet.Normal != null && upgraded.HasProperty(BumpMapId))
                    {
                        upgraded.SetTexture(BumpMapId, texSet.Normal);
                        if (upgraded.HasProperty(BumpScaleId)) upgraded.SetFloat(BumpScaleId, 1.0f);
                        upgraded.EnableKeyword("_NORMALMAP");
                    }

                    // Vincula roughness se o shader expoe _RoughnessMap; caso contrario so converte para
                    // _MetallicGlossMap se a textura for legivel para evitar A=1 (efeito espelho plastico).
                    if (texSet.Roughness != null && upgraded.HasProperty(RoughnessMapId))
                    {
                        upgraded.SetTexture(RoughnessMapId, texSet.Roughness);
                    }
                    if (upgraded.HasProperty(MetallicGlossMapId) && texSet.MetallicSmoothness != null)
                    {
                        upgraded.SetTexture(MetallicGlossMapId, texSet.MetallicSmoothness);
                        upgraded.EnableKeyword("_METALLICSPECGLOSSMAP");
                        if (upgraded.HasProperty(SmoothnessId)) upgraded.SetFloat(SmoothnessId, 1.0f);
                    }
                    else if (derivedSmoothness != null && upgraded.HasProperty(MetallicGlossMapId))
                    {
                        upgraded.SetTexture(MetallicGlossMapId, derivedSmoothness);
                        upgraded.EnableKeyword("_METALLICSPECGLOSSMAP");
                        if (upgraded.HasProperty(SmoothnessId)) upgraded.SetFloat(SmoothnessId, 1.0f);
                    }
                    else if (upgraded.HasProperty(MetallicGlossMapId) &&
                             src != null && src.HasProperty(MetallicGlossMapId) && src.GetTexture(MetallicGlossMapId) != null)
                    {
                        upgraded.SetTexture(MetallicGlossMapId, src.GetTexture(MetallicGlossMapId));
                        upgraded.EnableKeyword("_METALLICSPECGLOSSMAP");
                        if (upgraded.HasProperty(SmoothnessId)) upgraded.SetFloat(SmoothnessId, 1.0f);
                    }
                    else if (upgraded.HasProperty(SmoothnessId))
                    {
                        float smoothness = _isTranslucentJelly ? 0.72f : (_isTranslucentCathedral ? 0.68f : 0.42f);
                        upgraded.SetFloat(SmoothnessId, smoothness);
                    }

                    if (upgraded.HasProperty(MetallicId))
                    {
                        float metallic = isTranslucentSpecies ? 0.08f : 0.14f;
                        upgraded.SetFloat(MetallicId, metallic);
                    }

                    bool hasEmissiveMap = texSet.Emissive != null;
                    if (hasEmissiveMap && upgraded.HasProperty(EmissionMapId))
                    {
                        upgraded.SetTexture(EmissionMapId, texSet.Emissive);
                        upgraded.EnableKeyword("_EMISSION");
                    }

                    Color baseEmis = ComputeFallbackBaseEmission(hasEmissiveMap, isTranslucentSpecies);
                    if (upgraded.HasProperty(EmissionColorId))
                    {
                        upgraded.EnableKeyword("_EMISSION");
                        upgraded.SetColor(EmissionColorId, baseEmis);
                    }

                    if (_isTranslucentJelly)
                    {
                        ApplyTranslucentSurface(ref tint, upgraded, alpha: 0.76f, writeDepth: false);
                    }
                    else if (_isTranslucentCathedral)
                    {
                        ApplyTranslucentSurface(ref tint, upgraded, alpha: 0.84f, writeDepth: true);
                    }
                    else
                    {
                        tint.a = 1f;
                    }

                    if (upgraded.HasProperty(BaseColorId)) upgraded.SetColor(BaseColorId, tint);
                    if (upgraded.HasProperty(ColorId)) upgraded.SetColor(ColorId, tint);

                    mats[m] = upgraded;
                    replacedAny = true;

                    if (!hasCachedEmission)
                    {
                        cachedRendererEmission = baseEmis;
                        hasCachedEmission = true;
                    }
                }

                if (replacedAny)
                    renderer.sharedMaterials = mats;

                _baseEmissionColors.Add(hasCachedEmission
                    ? cachedRendererEmission
                    : ComputeFallbackBaseEmission(texSet.Emissive != null, isTranslucentSpecies));
            }
        }

        private Color ComputeFallbackBaseEmission(bool hasEmissiveMap, bool isTranslucentSpecies)
        {
            if (_isTranslucentJelly)
            {
                Color iridescent = Color.Lerp(_primaryColor, _secondaryColor, 0.45f);
                return hasEmissiveMap
                    ? Color.Lerp(Color.white, iridescent, 0.35f) * 1.15f
                    : iridescent * 0.72f;
            }

            if (_isTranslucentCathedral)
            {
                Color stained = Color.Lerp(_primaryColor, _secondaryColor, 0.40f);
                return hasEmissiveMap
                    ? Color.Lerp(Color.white, stained, 0.30f) * 1.05f
                    : stained * 0.50f;
            }

            if (hasEmissiveMap)
                return Color.Lerp(Color.white, _primaryColor, 0.18f) * 1.10f;

            return _primaryColor * (isTranslucentSpecies ? 0.55f : 0.24f);
        }

        private Color ReadOrFallbackEmission(Material mat, bool hasEmissiveMap, bool isTranslucentSpecies)
        {
            if (mat != null && mat.HasProperty(EmissionColorId))
            {
                Color e = mat.GetColor(EmissionColorId);
                if (e.maxColorComponent > 0.02f) return e;
            }
            return ComputeFallbackBaseEmission(hasEmissiveMap, isTranslucentSpecies);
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

        private static void ApplyTranslucentSurface(ref Color tint, Material mat, float alpha, bool writeDepth)
        {
            tint.a = alpha;
            if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 1f);
            if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, 0f);
            if (mat.HasProperty(ZWriteId)) mat.SetFloat(ZWriteId, writeDepth ? 1f : 0f);
            if (mat.HasProperty(SrcBlendId)) mat.SetInt(SrcBlendId, (int)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendId)) mat.SetInt(DstBlendId, (int)BlendMode.OneMinusSrcAlpha);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        private static Shader FindUsableUrpLitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (!IsBrokenShader(s)) return s;
            s = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (!IsBrokenShader(s)) return s;
            s = Shader.Find("Universal Render Pipeline/Unlit");
            if (!IsBrokenShader(s)) return s;
            s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            return IsBrokenShader(s) ? null : s;
        }

        private static bool IsBrokenShader(Shader s)
        {
            return s == null || string.IsNullOrEmpty(s.name) || string.Equals(s.name, "Hidden/InternalErrorShader", StringComparison.Ordinal);
        }

        private static SpeciesTextureSet LoadSpeciesTextures(string texPrefix)
        {
            if (string.IsNullOrEmpty(texPrefix))
                return default;
            if (TextureCache.TryGetValue(texPrefix, out var cached) && cached.Loaded)
                return cached;

            var set = new SpeciesTextureSet { Loaded = true };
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

            TextureCache[texPrefix] = set;
            return set;
        }

        private static Texture2D TryGetOrBuildSmoothnessMap(string texPrefix, Texture2D roughnessTex)
        {
            if (roughnessTex == null || string.IsNullOrEmpty(texPrefix))
                return null;
            if (SmoothnessCache.TryGetValue(texPrefix, out var cached))
                return cached;

            if (!roughnessTex.isReadable)
            {
                SmoothnessCache[texPrefix] = null;
                return null;
            }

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

                Texture2D packed = new Texture2D(w, h, TextureFormat.RGBA32, true, true)
                {
                    name = texPrefix + "_metallic_smoothness",
                    wrapMode = roughnessTex.wrapMode,
                    filterMode = roughnessTex.filterMode,
                    hideFlags = HideFlags.DontSave
                };
                packed.SetPixels32(dst);
                packed.Apply(true, true);
                SmoothnessCache[texPrefix] = packed;
                return packed;
            }
            catch
            {
                SmoothnessCache[texPrefix] = null;
                return null;
            }
        }

        private void BuildPlayableGraph(string speciesId)
        {
            if (_species == null || string.IsNullOrEmpty(_species.ModelResourcePath) || _animator == null)
            {
                if (_animator != null) _animator.enabled = false;
                return;
            }

            AnimationClip[] clips = LoadIndexedClips(_species.ModelResourcePath);
            int found = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                if (clips != null && clips[i] != null)
                    found++;
            }

            if (found == 0)
            {
                _loadedClipCount = 0;
                _graphReady = false;
                _animator.enabled = false;
                return;
            }

            _animator.enabled = true;
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.runtimeAnimatorController = null;

            string graphName = string.IsNullOrEmpty(speciesId) ? "PlanetaryMonster" : ("PM_" + speciesId);
            _graph = PlayableGraph.Create(graphName);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

            var output = AnimationPlayableOutput.Create(_graph, graphName + "_Output", _animator);
            _mixer = AnimationMixerPlayable.Create(_graph, SlotCount);
            output.SetSourcePlayable(_mixer);

            int firstValidSlot = FindFirstValidSlot(clips);
            int initialSlot = clips[(int)PlanetaryMonsterAnimState.Idle] != null
                ? (int)PlanetaryMonsterAnimState.Idle
                : firstValidSlot;

            for (int i = 0; i < SlotCount; i++)
            {
                AnimationClip clip = clips[i];
                if (clip == null) continue;

                var playable = AnimationClipPlayable.Create(_graph, clip);
                playable.SetApplyFootIK(false);
                playable.SetSpeed(0.0);
                double initTime = (PlanetaryMonsterAnimState)i == PlanetaryMonsterAnimState.Idle
                    ? (_idleLoopClock % Mathf.Max(0.1f, clip.length))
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

                PlanetaryMonsterAnimState cursor = (PlanetaryMonsterAnimState)i;
                int resolved = firstValidSlot;
                for (int step = 0; step < SlotCount; step++)
                {
                    PlanetaryMonsterAnimState next = PlanetaryMonsterAnimRules.GetRedirectFallback(cursor);
                    int nextIdx = (int)next;
                    if (nextIdx >= 0 && nextIdx < SlotCount && _hasClip[nextIdx])
                    {
                        resolved = nextIdx;
                        break;
                    }
                    if (next == cursor)
                        break;
                    cursor = next;
                }
                _redirectSlot[i] = resolved;
            }
        }

        private static AnimationClip[] LoadIndexedClips(string resourcePath)
        {
            if (ClipCache.TryGetValue(resourcePath, out var cached))
                return cached;

            var bySlot = new AnimationClip[SlotCount];
            var isExactMatch = new bool[SlotCount];

            try
            {
                AnimationClip[] raw = Resources.LoadAll<AnimationClip>(resourcePath);
                if (raw != null)
                {
                    for (int i = 0; i < raw.Length; i++)
                    {
                        AnimationClip clip = raw[i];
                        if (clip == null || clip.legacy) continue;
                        if (!PlanetaryMonsterAnimRules.TryParseClipName(clip.name, out PlanetaryMonsterAnimState state))
                            continue;

                        int idx = (int)state;
                        if (idx < 0 || idx >= SlotCount) continue;

                        bool exact = IsCanonicalExactClipName(clip.name, state);
                        if (bySlot[idx] == null || (exact && !isExactMatch[idx]))
                        {
                            bySlot[idx] = clip;
                            isExactMatch[idx] = exact;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PlanetaryMonsterAnimationDriver] Failed loading clips for " + resourcePath + ": " + ex.Message);
            }

            ClipCache[resourcePath] = bySlot;
            return bySlot;
        }

        private static bool IsCanonicalExactClipName(string rawName, PlanetaryMonsterAnimState state)
        {
            if (string.IsNullOrEmpty(rawName)) return false;
            int bar = rawName.LastIndexOf('|');
            string clean = (bar >= 0 ? rawName.Substring(bar + 1) : rawName).Trim();
            return string.Equals(clean, PlanetaryMonsterAnimRules.GetClipName(state), StringComparison.OrdinalIgnoreCase);
        }

        private static int FindFirstValidSlot(AnimationClip[] clips)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (clips[i] != null)
                    return i;
            }
            return 0;
        }

        private void ClearCompetingActionFlags()
        {
            _spawnActive = false;
            _attackActive = false;
            _defendActive = false;
            _castActive = false;
            _skillActive = false;
            _defendAuraActive = false;
            _defendAuraFromActive = false;
            _defendAuraClock = 0f;
        }

        public void TriggerSpawn()
        {
            _isDead = false;
            ClearCompetingActionFlags();

            _spawnActive = true;
            _spawnElapsed = 0f;
            _spawnDuration = DefaultSpawnDurationSec;
            _activeState = PlanetaryMonsterAnimState.Spawn;
            ResetPlayableTime(PlanetaryMonsterAnimState.Spawn);
        }

        public void TriggerAttack(float durationSec = DefaultAttackDurationSec)
        {
            if (_isDead) return;
            ClearCompetingActionFlags();
            _attackActive = true;
            _attackElapsed = 0f;
            _attackDuration = Mathf.Max(0.25f, durationSec);
            _activeState = PlanetaryMonsterAnimState.Attack;
            ResetPlayableTime(PlanetaryMonsterAnimState.Attack);
            ResetRedirectedPlayableTime(PlanetaryMonsterAnimState.Attack);
        }

        public void TriggerDefend(float durationSec = DefaultDefendDurationSec)
        {
            if (_isDead) return;
            ClearCompetingActionFlags();
            _defendActive = true;
            _defendElapsed = 0f;
            _defendDuration = Mathf.Max(0.30f, durationSec);
            _activeState = PlanetaryMonsterAnimState.Defend;
            ResetPlayableTime(PlanetaryMonsterAnimState.Defend);
            ResetRedirectedPlayableTime(PlanetaryMonsterAnimState.Defend);
        }

        public void TriggerCastMagic(float castDurationSec = DefaultCastMagicDurationSec)
        {
            if (_isDead) return;
            ClearCompetingActionFlags();
            _castActive = true;
            _castElapsed = 0f;
            _castDuration = Mathf.Max(0.25f, castDurationSec);
            _activeState = PlanetaryMonsterAnimState.CastMagic;
            ResetPlayableTime(PlanetaryMonsterAnimState.CastMagic);
            ResetRedirectedPlayableTime(PlanetaryMonsterAnimState.CastMagic);
        }

        public void TriggerSkill(float skillDurationSec = DefaultSkillDurationSec)
        {
            if (_isDead) return;
            ClearCompetingActionFlags();
            _skillActive = true;
            _skillElapsed = 0f;
            _skillDuration = Mathf.Max(0.25f, skillDurationSec);
            _activeState = PlanetaryMonsterAnimState.Skill;
            ResetPlayableTime(PlanetaryMonsterAnimState.Skill);
            ResetRedirectedPlayableTime(PlanetaryMonsterAnimState.Skill);
        }

        public void CancelActionOneShot(bool clearDefend = false)
        {
            if (_isDead) return;

            _spawnActive = false;
            _spawnElapsed = 0f;
            _attackActive = false;
            _attackElapsed = 0f;
            _castActive = false;
            _castElapsed = 0f;
            _skillActive = false;
            _skillElapsed = 0f;

            if (clearDefend)
            {
                _defendActive = false;
                _defendElapsed = 0f;
                _defendAuraActive = false;
                _defendAuraFromActive = false;
                _defendAuraClock = 0f;
            }
        }

        public void TriggerHitFlash()
        {
            _hitFlashRemaining = HitFlashDurationSec;
        }

        public void TriggerDeath()
        {
            if (_isDead) return;
            _isDead = true;
            ClearCompetingActionFlags();
            _deathElapsed = 0f;
            _deathDuration = Mathf.Max(0.60f, _clipDurations[(int)PlanetaryMonsterAnimState.Death]);
            _activeState = PlanetaryMonsterAnimState.Death;
            ResetPlayableTime(PlanetaryMonsterAnimState.Death);
        }

        public void ResetAfterRespawn()
        {
            if (_modelRoot != null)
            {
                _modelRoot.localPosition = _baseLocalPos;
                _modelRoot.localRotation = _baseLocalRot;
                _modelRoot.localScale = _baseLocalScale;
            }

            _currentRollDeg = 0f;
            _idleLoopClock = _internalPhase;
            _walkLoopClock = _internalPhase * 0.65f;
            ResetTimersAndWeights(clearDeath: true);
            TriggerSpawn();
            ApplyDynamicEmission(isDefendingAura: false, phaseOffset: 0f);
        }

        private void ResetPlayableTime(PlanetaryMonsterAnimState slot)
        {
            int idx = (int)slot;
            if (_graphReady && _graph.IsValid() && idx >= 0 && idx < SlotCount && _hasClip[idx])
                _playables[idx].SetTime(0.0);
        }

        private void ResetRedirectedPlayableTime(PlanetaryMonsterAnimState slot)
        {
            int idx = (int)slot;
            if (!_graphReady || !_graph.IsValid() || idx < 0 || idx >= SlotCount || _hasClip[idx])
                return;
            int target = _redirectSlot[idx];
            if (target >= 0 && target < SlotCount && _hasClip[target])
                _playables[target].SetTime(0.0);
        }

        public void TickAnimation(float dt, float normalizedSpeed01, float rollDeg = 0f, bool isDefendingAura = false, float phaseOffset = 0f)
        {
            float safeDt = (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f) ? 0f : dt;
            float speed01 = Mathf.Clamp01(normalizedSpeed01);

            _clock += safeDt;
            _idleLoopClock += safeDt;
            if (speed01 > 0.02f || _currentWeights[(int)PlanetaryMonsterAnimState.Walk] > 0.05f)
                _walkLoopClock += safeDt * Mathf.Lerp(0.78f, 1.38f, speed01);

            AdvanceTimers(safeDt, isDefendingAura);

            float death01 = _isDead ? 1f : 0f;
            float spawn01 = (!_isDead && _spawnActive) ? 1f : 0f;
            float skill01 = (!_isDead && _skillActive) ? 1f : 0f;
            float cast01 = (!_isDead && _castActive) ? 1f : 0f;
            float defend01 = (!_isDead && (_defendActive || _defendAuraActive)) ? 1f : 0f;
            float attack01 = (!_isDead && _attackActive) ? 1f : 0f;

            PlanetaryMonsterAnimRules.EvaluateMix8(
                speed01,
                spawn01,
                attack01,
                defend01,
                cast01,
                skill01,
                death01,
                _targetWeights);

            _activeState = ResolveDominantState(_isDead, _targetWeights);

            // Crossfade suave independente de frame-rate (~95% em 0.12s) entre os 8 slots com soma sempre normalizada em 1.0
            float blendAlpha = safeDt > 0f ? (1f - Mathf.Exp(-safeDt / CrossfadeTimeConstantSec)) : 1f;
            float weightSum = 0f;
            for (int i = 0; i < SlotCount; i++)
            {
                _currentWeights[i] = Mathf.Lerp(_currentWeights[i], _targetWeights[i], blendAlpha);
                weightSum += _currentWeights[i];
            }
            if (weightSum <= 1e-5f)
            {
                int fallbackIdx = _isDead ? (int)PlanetaryMonsterAnimState.Death : (int)PlanetaryMonsterAnimState.Idle;
                _currentWeights[fallbackIdx] = 1f;
            }
            else
            {
                float inv = 1f / weightSum;
                for (int i = 0; i < SlotCount; i++)
                    _currentWeights[i] *= inv;
            }

            if (_graphReady && _graph.IsValid())
                EvaluatePlayableGraph(safeDt, phaseOffset);

            ApplyProceduralOffsetsAndBanking(safeDt, speed01, rollDeg, phaseOffset);
            ApplyDynamicEmission(isDefendingAura, phaseOffset);
        }

        private void AdvanceTimers(float dt, bool isDefendingAura)
        {
            if (_hitFlashRemaining > 0f)
                _hitFlashRemaining = Mathf.Max(0f, _hitFlashRemaining - dt);

            if (_isDead)
            {
                // Mantem o ultimo quadro de Death enquanto morto - nunca volta para Idle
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

            if (_defendActive)
            {
                _defendElapsed += dt;
                if (_defendElapsed >= _defendDuration)
                {
                    _defendActive = false;
                    _defendElapsed = 0f;
                    if (isDefendingAura)
                    {
                        // Transicao continua do fim do clip (1.0) para guarda pulsante sem travar no frame 0.0
                        _defendAuraActive = true;
                        _defendAuraFromActive = true;
                        _defendAuraClock = 0f;
                    }
                    else
                    {
                        _defendAuraActive = false;
                        _defendAuraFromActive = false;
                        _defendAuraClock = 0f;
                    }
                }
                else
                {
                    _defendAuraActive = false;
                    _defendAuraFromActive = false;
                    _defendAuraClock = 0f;
                }
            }
            else if (isDefendingAura && !_spawnActive && !_attackActive && !_castActive && !_skillActive)
            {
                if (!_defendAuraActive)
                {
                    _defendAuraActive = true;
                    _defendAuraFromActive = false;
                    _defendAuraClock = 0f;
                }
                else
                {
                    _defendAuraClock += dt;
                }
            }
            else
            {
                _defendAuraActive = false;
                _defendAuraFromActive = false;
                _defendAuraClock = 0f;
            }
        }

        private static PlanetaryMonsterAnimState ResolveDominantState(bool isDead, float[] weights)
        {
            if (isDead) return PlanetaryMonsterAnimState.Death;
            int bestIdx = (int)PlanetaryMonsterAnimState.Idle;
            float bestWeight = -1f;
            for (int i = 0; i < SlotCount; i++)
            {
                if (weights[i] > bestWeight)
                {
                    bestWeight = weights[i];
                    bestIdx = i;
                }
            }
            return (PlanetaryMonsterAnimState)bestIdx;
        }

        private void EvaluatePlayableGraph(float dt, float phaseOffset)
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
                if (_hasClip[i]) total += _mixerWeights[i];

            float inv = total > 1e-5f ? 1f / total : 1f;

            for (int i = 0; i < SlotCount; i++)
            {
                if (!_hasClip[i]) continue;

                float dur = _clipDurations[i];
                float maxTime = Mathf.Max(0.005f, dur - 0.005f);
                var slot = (PlanetaryMonsterAnimState)i;

                if (slot == PlanetaryMonsterAnimState.Idle)
                {
                    _playables[i].SetTime(PositiveMod(_idleLoopClock + phaseOffset, dur));
                }
                else if (slot == PlanetaryMonsterAnimState.Walk)
                {
                    _playables[i].SetTime(PositiveMod(_walkLoopClock + phaseOffset * 0.65f, dur));
                }
                else if (TryResolveActiveOneShotSample(slot, dur, maxTime, out double sampleTime))
                {
                    // Speed=0 garante tempo deterministico controlado por SetTime mesmo com Evaluate(dt)
                    _playables[i].SetTime(sampleTime);
                }
                // One-shots inativos mantem o ultimo quadro avaliado durante o crossfade de saida (sem snap para 0.0)

                _mixer.SetInputWeight(i, _mixerWeights[i] * inv);
            }

            _graph.Evaluate(dt);
        }

        private bool TryResolveActiveOneShotSample(PlanetaryMonsterAnimState slot, float dur, float maxTime, out double sampleTime)
        {
            sampleTime = 0.0;

            // Primeiro verifica o estado proprio do slot
            if (TrySampleDirectOneShot(slot, dur, maxTime, out sampleTime))
                return true;

            // Se outro slot sem clipe estiver ativo e redirecionar para este slot, usa o timer dele
            for (int src = 0; src < SlotCount; src++)
            {
                if (_hasClip[src] || _redirectSlot[src] != (int)slot)
                    continue;
                if (TrySampleDirectOneShot((PlanetaryMonsterAnimState)src, dur, maxTime, out sampleTime))
                    return true;
            }

            return false;
        }

        private bool TrySampleDirectOneShot(PlanetaryMonsterAnimState slot, float dur, float maxTime, out double sampleTime)
        {
            sampleTime = 0.0;
            switch (slot)
            {
                case PlanetaryMonsterAnimState.Spawn:
                    if (!_spawnActive) return false;
                    sampleTime = Mathf.Clamp01(_spawnElapsed / Mathf.Max(0.10f, _spawnDuration)) * maxTime;
                    return true;
                case PlanetaryMonsterAnimState.Attack:
                    if (!_attackActive) return false;
                    sampleTime = Mathf.Clamp01(_attackElapsed / Mathf.Max(0.10f, _attackDuration)) * maxTime;
                    return true;
                case PlanetaryMonsterAnimState.Defend:
                    if (_defendActive)
                    {
                        sampleTime = Mathf.Clamp01(_defendElapsed / Mathf.Max(0.10f, _defendDuration)) * maxTime;
                        return true;
                    }
                    if (_defendAuraActive)
                    {
                        float safeDur = Mathf.Max(0.30f, dur);
                        if (_defendAuraFromActive)
                        {
                            float loopWave = 0.92f + 0.08f * Mathf.Cos(_defendAuraClock * DefendAuraPulseSpeed);
                            sampleTime = loopWave * maxTime;
                        }
                        else if (_defendAuraClock < safeDur)
                        {
                            sampleTime = Mathf.Clamp01(_defendAuraClock / safeDur) * maxTime;
                        }
                        else
                        {
                            float loopWave = 0.92f + 0.08f * Mathf.Cos((_defendAuraClock - safeDur) * DefendAuraPulseSpeed);
                            sampleTime = loopWave * maxTime;
                        }
                        return true;
                    }
                    return false;
                case PlanetaryMonsterAnimState.CastMagic:
                    if (!_castActive) return false;
                    sampleTime = Mathf.Clamp01(_castElapsed / Mathf.Max(0.10f, _castDuration)) * maxTime;
                    return true;
                case PlanetaryMonsterAnimState.Skill:
                    if (!_skillActive) return false;
                    sampleTime = Mathf.Clamp01(_skillElapsed / Mathf.Max(0.10f, _skillDuration)) * maxTime;
                    return true;
                case PlanetaryMonsterAnimState.Death:
                    if (!_isDead) return false;
                    sampleTime = Mathf.Clamp01(_deathElapsed / Mathf.Max(0.10f, _deathDuration)) * maxTime;
                    return true;
                default:
                    return false;
            }
        }

        private void ApplyProceduralOffsetsAndBanking(float dt, float speed01, float targetRollDeg, float phaseOffset)
        {
            if (_modelRoot == null) return;

            bool isGrounded = _locomotionMode == PlanetaryMonsterLocomotionMode.Grounded;
            bool fullProcedural = !_graphReady || _loadedClipCount == 0;
            float t = _clock + _internalPhase + phaseOffset;

            Vector3 posOff = Vector3.zero;
            Vector3 rotOff = Vector3.zero;
            float scaleMult = 1f;

            if (_isDead)
            {
                bool hasRealDeathClip = _graphReady && _hasClip[(int)PlanetaryMonsterAnimState.Death];
                if (!hasRealDeathClip)
                {
                    float u = Mathf.Clamp01(_deathElapsed / Mathf.Max(0.25f, _deathDuration));
                    float ease = u * u;
                    rotOff.x = ease * 72f;
                    posOff.y = -ease * 0.14f * _scaleMeters;
                    scaleMult = Mathf.Lerp(1f, 0.92f, ease);
                }
            }
            else if (_spawnActive)
            {
                float u = Mathf.Clamp01(_spawnElapsed / Mathf.Max(0.25f, _spawnDuration));
                float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                if (fullProcedural)
                {
                    float overshoot = 1f + Mathf.Sin(u * Mathf.PI) * 0.10f;
                    scaleMult = Mathf.Lerp(0.18f, 1f, easeOut) * overshoot;
                }
                if (!isGrounded)
                    posOff.y = (1f - easeOut) * -0.18f * _scaleMeters;
            }
            else if (_skillActive)
            {
                float u = Mathf.Clamp01(_skillElapsed / Mathf.Max(0.20f, _skillDuration));
                float swell = Mathf.Sin(u * Mathf.PI) * 0.045f;
                scaleMult = 1f + swell;
                if (fullProcedural)
                    rotOff.x = -Mathf.Sin(u * Mathf.PI) * 10f;
            }
            else if (_castActive)
            {
                float u = Mathf.Clamp01(_castElapsed / Mathf.Max(0.20f, _castDuration));
                scaleMult = 1f + Mathf.Sin(u * Mathf.PI) * 0.028f;
                if (fullProcedural && !isGrounded)
                    posOff.y = Mathf.Sin(t * 3.2f) * 0.04f * _scaleMeters;
            }
            else if (_attackActive && fullProcedural)
            {
                float u = Mathf.Clamp01(_attackElapsed / Mathf.Max(0.20f, _attackDuration));
                float lunge = Mathf.Sin(u * Mathf.PI);
                posOff.z = lunge * 0.14f * _scaleMeters;
                rotOff.x = lunge * 12f;
            }
            else if (fullProcedural)
            {
                float breath = Mathf.Sin(t * (speed01 > 0.1f ? 3.8f : 1.6f));
                scaleMult = 1f + breath * 0.02f;
                if (!isGrounded)
                    posOff.y = breath * 0.04f * _scaleMeters;
            }

            // Banking sutil no eixo Z apenas para especies Hovering/Floating3D; Grounded fica sempre nivelado.
            float clampedTargetRoll = (!isGrounded && !_isDead)
                ? Mathf.Clamp(targetRollDeg, -MaxBankRollDeg, MaxBankRollDeg)
                : 0f;
            float rollLerp = dt > 0f ? Mathf.Clamp01(dt * 8f) : 1f;
            _currentRollDeg = Mathf.Lerp(_currentRollDeg, clampedTargetRoll, rollLerp);
            rotOff.z = _currentRollDeg;

            _modelRoot.localPosition = _baseLocalPos + posOff;
            _modelRoot.localRotation = _baseLocalRot * Quaternion.Euler(rotOff);
            _modelRoot.localScale = _baseLocalScale * scaleMult;
        }

        private void ApplyDynamicEmission(bool isDefendingAura, float phaseOffset)
        {
            if (_mpb == null || _renderers.Count == 0) return;

            float t = _clock + _internalPhase + phaseOffset;
            float ambientPulse = 0.5f + 0.5f * Mathf.Sin(t * 2.4f);

            float deathFade = _isDead
                ? Mathf.Clamp01(1f - (_deathElapsed / Mathf.Max(0.25f, _deathDuration)))
                : 1f;

            float spawnPulse = (!_isDead && _spawnActive)
                ? Mathf.Sin(Mathf.Clamp01(_spawnElapsed / Mathf.Max(0.15f, _spawnDuration)) * Mathf.PI)
                : 0f;

            float defendWeight = 0f;
            if (!_isDead)
            {
                if (_defendActive)
                    defendWeight = 1f;
                else if (isDefendingAura)
                    defendWeight = 0.65f;
            }
            float defendPulse = 0.55f + 0.45f * Mathf.Sin(t * 6.0f);
            Color wardColor = Color.Lerp(WardCyan, WardGold, 0.35f + 0.30f * Mathf.Sin(t * 3.8f));

            float castCharge = (!_isDead && _castActive)
                ? Mathf.Clamp01(_castElapsed / Mathf.Max(0.15f, _castDuration))
                : 0f;

            float skillProgress = (!_isDead && _skillActive)
                ? Mathf.Clamp01(_skillElapsed / Mathf.Max(0.15f, _skillDuration))
                : 0f;
            float skillIntensity = _skillActive
                ? Mathf.Sin(Mathf.Clamp01(skillProgress) * Mathf.PI * 0.85f + 0.15f)
                : 0f;

            float hitFlash = _hitFlashRemaining > 0f
                ? Mathf.Clamp01(_hitFlashRemaining / HitFlashDurationSec)
                : 0f;

            Color castColor = Color.Lerp(_primaryColor, _secondaryColor, castCharge * 0.65f);
            Color skillColor = Color.Lerp(_primaryColor, _secondaryColor, 0.35f + 0.45f * Mathf.Sin(t * 7.5f));
            Color iridescentShift = (_isTranslucentJelly || _isTranslucentCathedral)
                ? Color.Lerp(_primaryColor, _secondaryColor, 0.5f + 0.5f * Mathf.Sin(t * 1.9f)) * (_isTranslucentJelly ? 0.24f : 0.16f)
                : Color.black;

            for (int i = 0; i < _renderers.Count; i++)
            {
                Renderer r = _renderers[i];
                if (r == null) continue;

                Color baseEmis = i < _baseEmissionColors.Count
                    ? _baseEmissionColors[i]
                    : (_primaryColor * 0.24f);

                Color finalEmis = baseEmis * (0.86f + ambientPulse * 0.28f) + iridescentShift;

                if (spawnPulse > 0.01f)
                    finalEmis += Color.Lerp(_primaryColor, WardCyan, 0.45f) * (spawnPulse * 1.25f);
                if (defendWeight > 0.01f)
                    finalEmis += wardColor * (defendWeight * defendPulse * 1.35f);
                if (castCharge > 0.01f)
                    finalEmis += castColor * (Mathf.Pow(castCharge, 0.85f) * (1.55f + ambientPulse * 0.45f));
                if (skillIntensity > 0.01f)
                    finalEmis += skillColor * (skillIntensity * (2.35f + ambientPulse * 0.65f));
                if (hitFlash > 0.01f)
                    finalEmis += HitFlashTint * (hitFlash * 2.40f);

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

        private static Color ParseHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color parsed))
                return parsed;
            return fallback;
        }

        private static float ComputePhaseOffset(GameObject go)
        {
            if (go == null) return 0f;
            return Mathf.Abs(go.GetHashCode() % 113) * 0.317f;
        }

        private void DisposeGraph()
        {
            if (_graph.IsValid())
                _graph.Destroy();
            _graphReady = false;
            _loadedClipCount = 0;
        }

        private void DisposeOwnedMaterials()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                Material mat = _ownedMaterials[i];
                if (mat == null) continue;
                if (Application.isPlaying) Destroy(mat);
                else DestroyImmediate(mat);
            }
            _ownedMaterials.Clear();
        }

        private void OnDestroy()
        {
            DisposeGraph();
            DisposeOwnedMaterials();
        }
    }
}
