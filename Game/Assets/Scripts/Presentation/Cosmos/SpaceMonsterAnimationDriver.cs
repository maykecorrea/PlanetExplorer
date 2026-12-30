using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PlanetDiscover.Presentation.Cosmos
{
    /// <summary>
    /// Driver de animacao 6-clipes (Spawn, Idle, Move, Attack, Skill, Death) via PlayableGraph
    /// + fallback procedural zero-G + upgrade automatico de materiais URP PBR para os 11 monstros espaciais.
    /// </summary>
    public sealed class SpaceMonsterAnimationDriver : MonoBehaviour
    {
        private const int SlotCount = 6;
        private const float DefaultSpawnDuration = 1.50f;
        private const float DefaultAttackDuration = 1.07f;
        private const float DefaultSkillDuration = 1.80f;
        private const float DefaultDeathDuration = 1.75f;
        private const float CrossfadeTimeConstantSec = 0.04f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");

        private static readonly Dictionary<string, AnimationClip[]> ClipCache =
            new Dictionary<string, AnimationClip[]>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, SpeciesTextureSet> TextureCache =
            new Dictionary<string, SpeciesTextureSet>(StringComparer.OrdinalIgnoreCase);

        private struct SpeciesTextureSet
        {
            public bool Loaded;
            public Texture2D Albedo;
            public Texture2D Normal;
            public Texture2D Emissive;
        }

        private SpaceMonsterSpeciesDef _species;
        private Color _primaryColor = new Color(0.25f, 0.90f, 1.0f);
        private Color _secondaryColor = new Color(0.55f, 0.35f, 1.0f);
        private Color _skillAccentColor = Color.cyan;
        private float _scaleMeters = 32f;

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _playables = new AnimationClipPlayable[SlotCount];
        private readonly bool[] _hasClip = new bool[SlotCount];
        private readonly float[] _clipDurations = new float[SlotCount];
        private readonly float[] _weights = new float[SlotCount];
        private readonly float[] _currentWeights = new float[SlotCount];
        private bool _graphReady;
        private int _validClipCount;

        private readonly List<Renderer> _renderers = new List<Renderer>(8);
        private readonly List<Material> _ownedMaterials = new List<Material>(8);
        private readonly List<Color[]> _baseEmissionColorsPerSlot = new List<Color[]>(8);
        private MaterialPropertyBlock _mpb;

        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot = Quaternion.identity;
        private Vector3 _baseLocalScale = Vector3.one;

        private SpaceMonsterAnimState _currentState = SpaceMonsterAnimState.Idle;
        private float _phase;
        private float _clock;
        private float _idleLoopClock;
        private float _moveLoopClock;
        private float _oneShotElapsed;
        private float _oneShotDuration = DefaultAttackDuration;
        private float _activeSkillCastDur = DefaultSkillDuration;
        private float _smoothedSkillCharge01;
        private bool _isDead;
        private bool _initialized;

        public bool HasRealClips => _graphReady && _validClipCount > 0;
        public SpaceMonsterAnimState CurrentState => _currentState;

        public static void ClearCaches()
        {
            ClipCache.Clear();
            TextureCache.Clear();
        }

        public static SpaceMonsterAnimationDriver Attach(GameObject root, SpaceMonsterSpeciesDef species)
        {
            if (root == null) return null;
            var driver = root.GetComponent<SpaceMonsterAnimationDriver>();
            if (driver == null)
                driver = root.AddComponent<SpaceMonsterAnimationDriver>();
            driver.Initialize(species);
            return driver;
        }

        public void Initialize(SpaceMonsterSpeciesDef species)
        {
            if (_initialized && _species == species) return;

            DisposeGraph();

            _species = species;
            _scaleMeters = species != null ? Mathf.Max(8f, species.ScaleMeters) : 32f;
            _primaryColor = ParseHex(species != null ? species.PrimaryHex : null, new Color(0.25f, 0.90f, 1.0f));
            _secondaryColor = ParseHex(species != null ? species.SecondaryHex : null, new Color(0.55f, 0.35f, 1.0f));
            _skillAccentColor = _primaryColor;

            _baseLocalPos = transform.localPosition;
            _baseLocalRot = transform.localRotation;
            _baseLocalScale = transform.localScale;
            _phase = ComputePhaseOffset(gameObject);
            _idleLoopClock = _phase;
            _moveLoopClock = _phase * 0.65f;
            _mpb = new MaterialPropertyBlock();

            InitDefaultDurations();
            ConfigureHierarchyAndBounds();
            UpgradeMaterialsIfNeeded();
            TryBuildPlayableGraph();

            _currentState = SpaceMonsterAnimState.Idle;
            _isDead = false;
            _oneShotElapsed = 0f;
            _smoothedSkillCharge01 = 0f;
            _initialized = true;
        }

        private void InitDefaultDurations()
        {
            _clipDurations[(int)SpaceMonsterAnimState.Spawn] = DefaultSpawnDuration;
            _clipDurations[(int)SpaceMonsterAnimState.Idle] = 3.0f;
            _clipDurations[(int)SpaceMonsterAnimState.Move] = 1.6f;
            _clipDurations[(int)SpaceMonsterAnimState.Attack] = DefaultAttackDuration;
            _clipDurations[(int)SpaceMonsterAnimState.Skill] = DefaultSkillDuration;
            _clipDurations[(int)SpaceMonsterAnimState.Death] = DefaultDeathDuration;
        }

        private void ConfigureHierarchyAndBounds()
        {
            var allTransforms = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                if (allTransforms[i] != null)
                    allTransforms[i].gameObject.isStatic = false;
            }

            _renderers.Clear();
            var smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            float boundSize = Mathf.Max(120f, _scaleMeters * 2.2f);
            Bounds expanded = new Bounds(Vector3.zero, new Vector3(boundSize, boundSize, boundSize));

            for (int i = 0; i < smrs.Length; i++)
            {
                var smr = smrs[i];
                if (smr == null) continue;
                smr.updateWhenOffscreen = true;
                smr.localBounds = expanded;
                _renderers.Add(smr);
            }

            var mrs = GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                if (mrs[i] != null)
                    _renderers.Add(mrs[i]);
            }
        }

        private void UpgradeMaterialsIfNeeded()
        {
            string speciesId = _species != null ? _species.SpeciesId : string.Empty;
            bool isTranslucentSpecies =
                string.Equals(speciesId, "sm_whale_veil", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(speciesId, "sm_phantom_jellyfish", StringComparison.OrdinalIgnoreCase);

            bool isMultiMatExpected =
                string.Equals(speciesId, "sm_sakura_dragon", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(speciesId, "sm_whale_veil", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(speciesId, "sm_leviathan_evo", StringComparison.OrdinalIgnoreCase);

            SpeciesTextureSet texSet = LoadSpeciesTextures(speciesId);
            Shader urpLit = FindUsableUrpLitShader();

            _baseEmissionColorsPerSlot.Clear();

            for (int r = 0; r < _renderers.Count; r++)
            {
                var renderer = _renderers[r];
                if (renderer == null) continue;

                Material[] mats = renderer.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    _baseEmissionColorsPerSlot.Add(Array.Empty<Color>());
                    continue;
                }

                bool replacedAny = false;
                bool isMultiSlot = mats.Length > 1 || isMultiMatExpected;

                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    bool missingOrBroken = src == null
                        || src.shader == null
                        || src.shader.name == "Hidden/InternalErrorShader"
                        || string.IsNullOrEmpty(src.shader.name);

                    bool hasAlbedoTex = !missingOrBroken && HasAnyTexture(src, BaseMapId, MainTexId);
                    bool needsUpgrade = missingOrBroken || !hasAlbedoTex;

                    if (needsUpgrade && urpLit != null)
                    {
                        var upgraded = new Material(urpLit)
                        {
                            name = src != null ? (src.name + "_SM_URP") : ($"SM_{speciesId}_{r}_{m}")
                        };
                        _ownedMaterials.Add(upgraded);

                        // Preserva textura valida se ja existia em material multi-slot (ex.: sakura dragon 4 mats)
                        Texture existingAlbedo = src != null ? (src.HasProperty(BaseMapId) ? src.GetTexture(BaseMapId) : (src.HasProperty(MainTexId) ? src.GetTexture(MainTexId) : null)) : null;
                        Texture finalAlbedo = existingAlbedo != null ? existingAlbedo : texSet.Albedo;
                        if (finalAlbedo != null)
                        {
                            if (upgraded.HasProperty(BaseMapId)) upgraded.SetTexture(BaseMapId, finalAlbedo);
                            if (upgraded.HasProperty(MainTexId)) upgraded.SetTexture(MainTexId, finalAlbedo);
                        }

                        Color tint = Color.white;
                        if (src != null)
                        {
                            if (src.HasProperty(BaseColorId)) tint = src.GetColor(BaseColorId);
                            else if (src.HasProperty(ColorId)) tint = src.GetColor(ColorId);
                        }
                        if (finalAlbedo == null)
                            tint = Color.Lerp(_primaryColor, Color.white, 0.35f);
                        if (upgraded.HasProperty(BaseColorId)) upgraded.SetColor(BaseColorId, tint);
                        if (upgraded.HasProperty(ColorId)) upgraded.SetColor(ColorId, tint);

                        if (!isMultiSlot || existingAlbedo == null)
                        {
                            if (texSet.Normal != null && upgraded.HasProperty(BumpMapId))
                            {
                                upgraded.SetTexture(BumpMapId, texSet.Normal);
                                upgraded.EnableKeyword("_NORMALMAP");
                            }
                            if (texSet.Emissive != null && upgraded.HasProperty(EmissionMapId))
                            {
                                upgraded.SetTexture(EmissionMapId, texSet.Emissive);
                                upgraded.EnableKeyword("_EMISSION");
                            }
                        }

                        if (upgraded.HasProperty(SmoothnessId)) upgraded.SetFloat(SmoothnessId, isTranslucentSpecies ? 0.68f : 0.48f);
                        if (upgraded.HasProperty(MetallicId)) upgraded.SetFloat(MetallicId, 0.14f);

                        ConfigureEmissionAndTranslucency(upgraded, speciesId, isTranslucentSpecies, isMultiSlot, preserveExistingEmission: false);

                        mats[m] = upgraded;
                        replacedAny = true;
                    }
                    else if (src != null)
                    {
                        bool wantsEther = isTranslucentSpecies && ShouldApplyEtherTranslucency(src.name, speciesId);
                        bool hasEmissionProp = src.HasProperty(EmissionColorId);
                        bool missingEmissionKw = hasEmissionProp && !src.IsKeywordEnabled("_EMISSION");
                        bool missingSingleSlotEmisMap = !isMultiSlot && texSet.Emissive != null
                            && src.HasProperty(EmissionMapId) && src.GetTexture(EmissionMapId) == null;

                        if (wantsEther || missingEmissionKw || missingSingleSlotEmisMap)
                        {
                            // Clona o material compartilhado para nunca mutar o asset FBX no Editor/outras instancias
                            var clone = new Material(src)
                            {
                                name = src.name + (wantsEther ? "_SM_Ether" : "_SM_Emis")
                            };
                            _ownedMaterials.Add(clone);

                            if (missingSingleSlotEmisMap)
                                clone.SetTexture(EmissionMapId, texSet.Emissive);

                            if (wantsEther)
                            {
                                ConfigureEmissionAndTranslucency(clone, speciesId, isTranslucentSpecies: true, isMultiSlot: isMultiSlot, preserveExistingEmission: true);
                            }
                            else if (hasEmissionProp)
                            {
                                clone.EnableKeyword("_EMISSION");
                            }

                            mats[m] = clone;
                            replacedAny = true;
                        }
                    }
                }

                if (replacedAny)
                    renderer.sharedMaterials = mats;

                // Guarda cor base de emissao por slot para pulso suave/charge/hit-flash/death-fade sem sobrescrever multi-materiais
                var slotEmis = new Color[mats.Length];
                Color defaultFallback = _primaryColor * (isMultiSlot ? 0.18f : 0.28f);
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat != null && mat.HasProperty(EmissionColorId))
                    {
                        Color existingEmis = mat.GetColor(EmissionColorId);
                        slotEmis[m] = existingEmis.maxColorComponent > 0.02f ? existingEmis : defaultFallback;
                    }
                    else
                    {
                        slotEmis[m] = Color.black;
                    }
                }
                _baseEmissionColorsPerSlot.Add(slotEmis);
            }
        }

        private void ConfigureEmissionAndTranslucency(
            Material mat,
            string speciesId,
            bool isTranslucentSpecies,
            bool isMultiSlot,
            bool preserveExistingEmission = false)
        {
            if (mat == null) return;

            bool makeTranslucent = isTranslucentSpecies && ShouldApplyEtherTranslucency(mat.name, speciesId);
            if (makeTranslucent)
            {
                Color c = mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.white;
                c.a = string.Equals(speciesId, "sm_phantom_jellyfish", StringComparison.OrdinalIgnoreCase) ? 0.78f : 0.66f;
                if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, c);
                if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, c);

                if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 1f);
                if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, 0f);
                if (mat.HasProperty(ZWriteId)) mat.SetFloat(ZWriteId, 0f);
                if (mat.HasProperty(SrcBlendId)) mat.SetInt(SrcBlendId, (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty(DstBlendId)) mat.SetInt(DstBlendId, (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            if (mat.HasProperty(EmissionColorId))
            {
                mat.EnableKeyword("_EMISSION");
                bool hasExistingColor = preserveExistingEmission && mat.GetColor(EmissionColorId).maxColorComponent > 0.02f;
                if (!hasExistingColor)
                {
                    float emisBoost = makeTranslucent ? 0.95f : (isMultiSlot ? 0.25f : 0.40f);
                    mat.SetColor(EmissionColorId, Color.Lerp(_primaryColor, _secondaryColor, 0.35f) * emisBoost);
                }
            }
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

        private static bool ShouldApplyEtherTranslucency(string matName, string speciesId)
        {
            if (string.Equals(speciesId, "sm_phantom_jellyfish", StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.IsNullOrEmpty(matName)) return false;
            string lower = matName.ToLowerInvariant();
            return lower.Contains("ether") || lower.Contains("veil") || lower.Contains("ghost") || lower.Contains("glass");
        }

        private static bool HasAnyTexture(Material mat, int idA, int idB)
        {
            if (mat == null) return false;
            if (mat.HasProperty(idA) && mat.GetTexture(idA) != null) return true;
            if (mat.HasProperty(idB) && mat.GetTexture(idB) != null) return true;
            return false;
        }

        private static SpeciesTextureSet LoadSpeciesTextures(string speciesId)
        {
            if (string.IsNullOrEmpty(speciesId))
                return default;
            if (TextureCache.TryGetValue(speciesId, out var cached) && cached.Loaded)
                return cached;

            var set = new SpeciesTextureSet { Loaded = true };
            string prefix = $"{SpaceMonsterCatalog.TexturesRoot}/tex_{speciesId}";
            try
            {
                set.Albedo = Resources.Load<Texture2D>(prefix + "_albedo");
                set.Normal = Resources.Load<Texture2D>(prefix + "_normal");
                set.Emissive = Resources.Load<Texture2D>(prefix + "_emissive");
            }
            catch
            {
                // Ignora falhas de carregamento em contextos headless
            }

            TextureCache[speciesId] = set;
            return set;
        }

        private void TryBuildPlayableGraph()
        {
            if (_species == null || string.IsNullOrEmpty(_species.ModelResourcePath))
                return;

            var animator = GetComponentInChildren<Animator>(true);
            if (animator == null) return;

            var clips = LoadIndexedClips(_species.ModelResourcePath);
            if (clips == null) return;

            int found = 0;
            for (int i = 0; i < SlotCount; i++)
                if (clips[i] != null) found++;

            if (found == 0)
            {
                animator.enabled = false;
                return;
            }

            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = null;

            _graph = PlayableGraph.Create("SpaceMonster_" + _species.SpeciesId);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "SpaceMonsterAnim", animator);
            _mixer = AnimationMixerPlayable.Create(_graph, SlotCount);
            output.SetSourcePlayable(_mixer);

            int defaultSlot = clips[(int)SpaceMonsterAnimState.Idle] != null
                ? (int)SpaceMonsterAnimState.Idle
                : FindFirstValidSlot(clips);

            for (int i = 0; i < SlotCount; i++)
            {
                _currentWeights[i] = 0f;
                var clip = clips[i];
                if (clip == null) continue;
                var playable = AnimationClipPlayable.Create(_graph, clip);
                playable.SetApplyFootIK(false);
                playable.SetTime(i == (int)SpaceMonsterAnimState.Idle ? (_idleLoopClock % Mathf.Max(0.1f, clip.length)) : 0.0);
                _graph.Connect(playable, 0, _mixer, i);
                _mixer.SetInputWeight(i, i == defaultSlot ? 1f : 0f);
                _playables[i] = playable;
                _hasClip[i] = true;
                _clipDurations[i] = Mathf.Max(0.25f, clip.length);
            }
            if (defaultSlot >= 0 && defaultSlot < SlotCount && _hasClip[defaultSlot])
                _currentWeights[defaultSlot] = 1f;

            _validClipCount = found;
            _graphReady = true;
            _graph.Play();
            _graph.Evaluate(0f);
        }

        private static AnimationClip[] LoadIndexedClips(string resourcePath)
        {
            if (ClipCache.TryGetValue(resourcePath, out var cached))
                return cached;

            var bySlot = new AnimationClip[SlotCount];
            var isExactMatch = new bool[SlotCount];
            try
            {
                var raw = Resources.LoadAll<AnimationClip>(resourcePath);
                if (raw != null)
                {
                    for (int i = 0; i < raw.Length; i++)
                    {
                        var c = raw[i];
                        if (c == null || c.legacy) continue;
                        if (TryParseSlot(c.name, out var slot, out bool isExact))
                        {
                            int idx = (int)slot;
                            if (bySlot[idx] == null || (isExact && !isExactMatch[idx]))
                            {
                                bySlot[idx] = c;
                                isExactMatch[idx] = isExact;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SpaceMonsterAnimationDriver] Failed loading clips for " + resourcePath + ": " + ex.Message);
            }

            ClipCache[resourcePath] = bySlot;
            return bySlot;
        }

        private static bool TryParseSlot(string clipName, out SpaceMonsterAnimState slot)
        {
            return TryParseSlot(clipName, out slot, out _);
        }

        private static bool TryParseSlot(string clipName, out SpaceMonsterAnimState slot, out bool isExact)
        {
            slot = SpaceMonsterAnimState.Idle;
            isExact = false;
            if (string.IsNullOrEmpty(clipName)) return false;

            string token = clipName.Trim();
            if (token.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) return false;
            int pipe = token.LastIndexOf('|');
            if (pipe >= 0 && pipe + 1 < token.Length)
                token = token.Substring(pipe + 1).Trim();
            string lower = token.ToLowerInvariant();

            // Exact canonical names take precedence over any substring fallback.
            if (lower == "spawn") { slot = SpaceMonsterAnimState.Spawn; isExact = true; return true; }
            if (lower == "death") { slot = SpaceMonsterAnimState.Death; isExact = true; return true; }
            if (lower == "die") { slot = SpaceMonsterAnimState.Death; return true; }
            if (lower == "skill") { slot = SpaceMonsterAnimState.Skill; isExact = true; return true; }
            if (lower == "attack") { slot = SpaceMonsterAnimState.Attack; isExact = true; return true; }
            if (lower == "move") { slot = SpaceMonsterAnimState.Move; isExact = true; return true; }
            if (lower == "idle") { slot = SpaceMonsterAnimState.Idle; isExact = true; return true; }

            // Substring fallback only when no exact canonical match applies.
            if (lower.Contains("spawn") || lower.Contains("emerge"))
            { slot = SpaceMonsterAnimState.Spawn; return true; }
            if (lower.Contains("death") || lower.Contains("collapse"))
            { slot = SpaceMonsterAnimState.Death; return true; }
            if (lower.Contains("skill") || lower.Contains("cast") || lower.Contains("breath") || lower.Contains("roar"))
            { slot = SpaceMonsterAnimState.Skill; return true; }
            if (lower.Contains("attack") || lower.Contains("bite") || lower.Contains("claw"))
            { slot = SpaceMonsterAnimState.Attack; return true; }
            if (lower.Contains("move") || lower.Contains("swim") || lower.Contains("fly_forward") || lower.Contains("walk") || lower.Contains("run"))
            { slot = SpaceMonsterAnimState.Move; return true; }
            if (lower.Contains("idle") || lower.Contains("hover"))
            { slot = SpaceMonsterAnimState.Idle; return true; }

            return false;
        }

        private static int FindFirstValidSlot(AnimationClip[] clips)
        {
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null) return i;
            return 0;
        }

        private int FindFirstValidLoadedSlot()
        {
            for (int i = 0; i < SlotCount; i++)
                if (_hasClip[i]) return i;
            return -1;
        }

        public void SetState(SpaceMonsterAnimState state, float moveSpeed01 = 0f)
        {
            if (_isDead)
            {
                if (state != SpaceMonsterAnimState.Spawn) return;
                TriggerSpawn();
                return;
            }
            _currentState = state;
            if (state == SpaceMonsterAnimState.Idle || state == SpaceMonsterAnimState.Move)
                _oneShotElapsed = 0f;
        }

        public void TriggerSpawn()
        {
            _isDead = false;
            _currentState = SpaceMonsterAnimState.Spawn;
            _oneShotElapsed = 0f;
            _oneShotDuration = Mathf.Max(0.8f, _clipDurations[(int)SpaceMonsterAnimState.Spawn]);
            _smoothedSkillCharge01 = 0f;
            ResetPlayableTime(SpaceMonsterAnimState.Spawn);
        }

        public void TriggerAttack()
        {
            if (_isDead) return;
            if (_currentState == SpaceMonsterAnimState.Skill || _currentState == SpaceMonsterAnimState.Spawn) return;
            _currentState = SpaceMonsterAnimState.Attack;
            _oneShotElapsed = 0f;
            _oneShotDuration = Mathf.Max(0.45f, _clipDurations[(int)SpaceMonsterAnimState.Attack]);
            ResetPlayableTime(SpaceMonsterAnimState.Attack);
        }

        public void TriggerSkill(float castDurationSec, Color accentColor)
        {
            if (_isDead) return;
            _currentState = SpaceMonsterAnimState.Skill;
            _skillAccentColor = accentColor;
            _oneShotElapsed = 0f;
            float safeCast = (float.IsNaN(castDurationSec) || float.IsInfinity(castDurationSec) || castDurationSec <= 0f)
                ? _clipDurations[(int)SpaceMonsterAnimState.Skill]
                : castDurationSec;
            _activeSkillCastDur = Mathf.Max(0.45f, safeCast);
            _oneShotDuration = _activeSkillCastDur;
            ResetPlayableTime(SpaceMonsterAnimState.Skill);
            if (!_hasClip[(int)SpaceMonsterAnimState.Skill] && _hasClip[(int)SpaceMonsterAnimState.Attack])
                ResetPlayableTime(SpaceMonsterAnimState.Attack);
        }

        public void TriggerDeath()
        {
            if (_isDead) return;
            _isDead = true;
            _currentState = SpaceMonsterAnimState.Death;
            _oneShotElapsed = 0f;
            _oneShotDuration = Mathf.Max(0.8f, _clipDurations[(int)SpaceMonsterAnimState.Death]);
            _smoothedSkillCharge01 = 0f;
            ResetPlayableTime(SpaceMonsterAnimState.Death);
        }

        public void ResetForRespawn()
        {
            transform.localPosition = _baseLocalPos;
            transform.localRotation = _baseLocalRot;
            transform.localScale = _baseLocalScale;
            _isDead = false;
            _oneShotElapsed = 0f;
            _smoothedSkillCharge01 = 0f;
            _idleLoopClock = _phase;
            _moveLoopClock = _phase * 0.65f;
            for (int i = 0; i < SlotCount; i++)
                _currentWeights[i] = 0f;
            int spawnSlot = _hasClip[(int)SpaceMonsterAnimState.Spawn]
                ? (int)SpaceMonsterAnimState.Spawn
                : (_hasClip[(int)SpaceMonsterAnimState.Idle]
                    ? (int)SpaceMonsterAnimState.Idle
                    : FindFirstValidLoadedSlot());
            if (spawnSlot >= 0)
                _currentWeights[spawnSlot] = 1f;
            TriggerSpawn();
        }

        private void ResetPlayableTime(SpaceMonsterAnimState slot)
        {
            int idx = (int)slot;
            if (_graphReady && _graph.IsValid() && idx >= 0 && idx < SlotCount && _hasClip[idx])
                _playables[idx].SetTime(0.0);
        }

        public void TickAnimation(float dt, bool isMoving, float moveSpeed01, float skillCharge01, float hitFlash01)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f) return;
            _clock += dt;
            _idleLoopClock += dt;
            _moveLoopClock += dt * Mathf.Lerp(0.75f, 1.45f, Mathf.Clamp01(moveSpeed01));

            bool isOneShot = _currentState == SpaceMonsterAnimState.Spawn
                || _currentState == SpaceMonsterAnimState.Attack
                || _currentState == SpaceMonsterAnimState.Skill
                || _currentState == SpaceMonsterAnimState.Death;

            if (isOneShot)
            {
                _oneShotElapsed += dt;
                if (_currentState != SpaceMonsterAnimState.Death && _oneShotElapsed >= _oneShotDuration)
                {
                    _currentState = isMoving ? SpaceMonsterAnimState.Move : SpaceMonsterAnimState.Idle;
                    _oneShotElapsed = 0f;
                }
            }
            else
            {
                _currentState = isMoving ? SpaceMonsterAnimState.Move : SpaceMonsterAnimState.Idle;
            }

            float targetCharge = _isDead ? 0f : Mathf.Clamp01(float.IsNaN(skillCharge01) ? 0f : skillCharge01);
            if (targetCharge >= _smoothedSkillCharge01)
            {
                _smoothedSkillCharge01 = targetCharge;
            }
            else
            {
                float decayAlpha = 1f - Mathf.Exp(-dt * 7.5f);
                _smoothedSkillCharge01 = Mathf.Lerp(_smoothedSkillCharge01, targetCharge, decayAlpha);
                if (targetCharge <= 0f && _smoothedSkillCharge01 <= 0.005f)
                    _smoothedSkillCharge01 = 0f;
            }

            if (_graphReady && _graph.IsValid())
                EvaluatePlayableGraph(dt, moveSpeed01);

            ApplyProceduralMotionAndScale(isMoving, moveSpeed01, _smoothedSkillCharge01);
            ApplyDynamicEmission(_smoothedSkillCharge01, hitFlash01);
        }

        private void EvaluatePlayableGraph(float dt, float moveSpeed01)
        {
            for (int i = 0; i < SlotCount; i++)
                _weights[i] = 0f;

            switch (_currentState)
            {
                case SpaceMonsterAnimState.Spawn:
                    _weights[(int)SpaceMonsterAnimState.Spawn] = 1f;
                    break;
                case SpaceMonsterAnimState.Attack:
                    _weights[(int)SpaceMonsterAnimState.Attack] = 1f;
                    break;
                case SpaceMonsterAnimState.Skill:
                    _weights[(int)SpaceMonsterAnimState.Skill] = 1f;
                    break;
                case SpaceMonsterAnimState.Death:
                    _weights[(int)SpaceMonsterAnimState.Death] = 1f;
                    break;
                case SpaceMonsterAnimState.Move:
                {
                    float m = Mathf.Clamp01(moveSpeed01);
                    _weights[(int)SpaceMonsterAnimState.Move] = Mathf.Lerp(0.35f, 1f, m);
                    _weights[(int)SpaceMonsterAnimState.Idle] = 1f - _weights[(int)SpaceMonsterAnimState.Move];
                    break;
                }
                default:
                    _weights[(int)SpaceMonsterAnimState.Idle] = 1f;
                    break;
            }

            // Redireciona pesos de slots ausentes para evitar bind-pose
            RedirectMissing(SpaceMonsterAnimState.Spawn, SpaceMonsterAnimState.Idle);
            RedirectMissing(SpaceMonsterAnimState.Skill, SpaceMonsterAnimState.Attack);
            RedirectMissing(SpaceMonsterAnimState.Attack, SpaceMonsterAnimState.Idle);
            RedirectMissing(SpaceMonsterAnimState.Move, SpaceMonsterAnimState.Idle);
            RedirectMissing(SpaceMonsterAnimState.Death, SpaceMonsterAnimState.Idle);

            float targetTotal = 0f;
            for (int i = 0; i < SlotCount; i++)
                if (_hasClip[i]) targetTotal += _weights[i];
            if (targetTotal <= 1e-4f)
            {
                int fallback = _hasClip[(int)SpaceMonsterAnimState.Idle]
                    ? (int)SpaceMonsterAnimState.Idle
                    : FindFirstValidLoadedSlot();
                if (fallback >= 0) { _weights[fallback] = 1f; targetTotal = 1f; }
            }
            float targetInv = targetTotal > 1e-4f ? 1f / targetTotal : 1f;

            // Crossfade independente de frame-rate (~95% em 0.12s) entre estados
            float blendAlpha = dt > 0f ? (1f - Mathf.Exp(-dt / CrossfadeTimeConstantSec)) : 1f;
            float weightSum = 0f;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_hasClip[i])
                {
                    _currentWeights[i] = 0f;
                    continue;
                }
                float targetW = _weights[i] * targetInv;
                _currentWeights[i] = Mathf.Lerp(_currentWeights[i], targetW, blendAlpha);
                weightSum += _currentWeights[i];
            }
            if (weightSum <= 1e-4f)
            {
                int fallback = _hasClip[(int)SpaceMonsterAnimState.Idle]
                    ? (int)SpaceMonsterAnimState.Idle
                    : FindFirstValidLoadedSlot();
                if (fallback >= 0) { _currentWeights[fallback] = 1f; weightSum = 1f; }
            }
            float inv = weightSum > 1e-4f ? 1f / weightSum : 1f;

            bool redirectingSkillToAttack = _currentState == SpaceMonsterAnimState.Skill
                && !_hasClip[(int)SpaceMonsterAnimState.Skill]
                && _hasClip[(int)SpaceMonsterAnimState.Attack];

            for (int i = 0; i < SlotCount; i++)
            {
                if (!_hasClip[i]) continue;
                float dur = _clipDurations[i];
                float maxTime = Mathf.Max(0.01f, dur - 0.01f);
                var slot = (SpaceMonsterAnimState)i;
                if (slot == SpaceMonsterAnimState.Idle)
                {
                    _playables[i].SetTime(_idleLoopClock % dur);
                }
                else if (slot == SpaceMonsterAnimState.Move)
                {
                    _playables[i].SetTime(_moveLoopClock % dur);
                }
                else if (slot == SpaceMonsterAnimState.Skill)
                {
                    if (_currentState == SpaceMonsterAnimState.Skill)
                        _playables[i].SetTime(Mathf.Clamp01(_oneShotElapsed / Mathf.Max(0.15f, _activeSkillCastDur)) * maxTime);
                }
                else if (slot == SpaceMonsterAnimState.Attack)
                {
                    if (redirectingSkillToAttack)
                        _playables[i].SetTime(Mathf.Clamp01(_oneShotElapsed / Mathf.Max(0.15f, _activeSkillCastDur)) * maxTime);
                    else if (_currentState == SpaceMonsterAnimState.Attack)
                        _playables[i].SetTime(Mathf.Min(_oneShotElapsed, maxTime));
                }
                else if (slot == _currentState)
                {
                    _playables[i].SetTime(Mathf.Min(_oneShotElapsed, maxTime));
                }
                // One-shots inativos mantem o ultimo quadro durante o crossfade de saida (sem snap para 0.0)

                _mixer.SetInputWeight(i, _currentWeights[i] * inv);
            }

            _graph.Evaluate(0f);
        }

        private void RedirectMissing(SpaceMonsterAnimState from, SpaceMonsterAnimState to)
        {
            int fi = (int)from;
            int ti = (int)to;
            if (!_hasClip[fi])
            {
                _weights[ti] += _weights[fi];
                _weights[fi] = 0f;
            }
        }

        private void ApplyProceduralMotionAndScale(bool isMoving, float moveSpeed01, float skillCharge01)
        {
            Vector3 posOff = Vector3.zero;
            Vector3 rotOff = Vector3.zero;
            float scaleMult = 1f;
            bool fullProc = !HasRealClips;
            float smoothCharge = Mathf.Clamp01(skillCharge01);

            float t = _clock + _phase;
            if (_currentState == SpaceMonsterAnimState.Death)
            {
                bool hasRealDeathClip = HasRealClips && _hasClip[(int)SpaceMonsterAnimState.Death];
                if (!hasRealDeathClip)
                {
                    float u = Mathf.Clamp01(_oneShotElapsed / Mathf.Max(0.3f, _oneShotDuration));
                    float ease = u * u;
                    rotOff.z = ease * 145f;
                    rotOff.x = ease * 58f;
                    posOff.y = -ease * 0.22f * _scaleMeters;
                    scaleMult = Mathf.Lerp(1f, 0.28f, ease);
                }
            }
            else if (_currentState == SpaceMonsterAnimState.Spawn)
            {
                float u = Mathf.Clamp01(_oneShotElapsed / Mathf.Max(0.3f, _oneShotDuration));
                float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                float overshoot = 1f + Mathf.Sin(u * Mathf.PI) * 0.14f;
                scaleMult = Mathf.Lerp(0.14f, 1f, easeOut) * overshoot;
                if (fullProc)
                    rotOff.z = (1f - easeOut) * 65f;
            }
            else if (_currentState == SpaceMonsterAnimState.Skill)
            {
                scaleMult = 1f + Mathf.Sin(t * 9.5f) * 0.035f * smoothCharge + smoothCharge * 0.075f;
                if (fullProc)
                {
                    posOff.y = Mathf.Sin(t * 3.8f) * 0.04f * _scaleMeters;
                    rotOff.x = -smoothCharge * 14f;
                    rotOff.z = Mathf.Sin(t * 5.2f) * 6.5f;
                }
            }
            else if (_currentState == SpaceMonsterAnimState.Attack)
            {
                float u = Mathf.Clamp01(_oneShotElapsed / Mathf.Max(0.2f, _oneShotDuration));
                float lunge = Mathf.Sin(u * Mathf.PI);
                if (fullProc)
                {
                    posOff.z = lunge * 0.18f * _scaleMeters;
                    rotOff.x = lunge * 16f;
                }
                scaleMult = 1f + lunge * 0.06f + smoothCharge * 0.075f;
            }
            else
            {
                // Leve respiracao/flutuacao zero-G mesmo com clipes reais (reforca escala cosmica)
                float amp = fullProc ? 1f : 0.08f;
                float bobFreq = isMoving ? 2.6f : 1.15f;
                posOff.y = Mathf.Sin(t * bobFreq) * 0.035f * _scaleMeters * amp;
                rotOff.z = Mathf.Sin(t * (isMoving ? 3.2f : 0.9f)) * (isMoving ? 8.5f : 3.2f) * amp;
                rotOff.x = Mathf.Cos(t * 0.72f) * 2.4f * amp;
                if (isMoving && fullProc)
                    rotOff.y = Mathf.Sin(t * 3.4f) * (5.5f + moveSpeed01 * 4.5f);
                // Decaimento suave do swell pos-cast sem snap de 1 quadro
                if (smoothCharge > 0.001f)
                    scaleMult = 1f + smoothCharge * 0.075f + Mathf.Sin(t * 9.5f) * 0.035f * smoothCharge;
            }

            transform.localPosition = _baseLocalPos + posOff;
            transform.localRotation = _baseLocalRot * Quaternion.Euler(rotOff);
            transform.localScale = _baseLocalScale * scaleMult;
        }

        private void ApplyDynamicEmission(float skillCharge01, float hitFlash01)
        {
            if (_mpb == null || _renderers.Count == 0) return;

            float pulse = 0.5f + 0.5f * Mathf.Sin((_clock + _phase) * 2.8f);
            float skillGlow = Mathf.Clamp01(skillCharge01);
            float hitGlow = Mathf.Clamp01(hitFlash01);
            float deathFade = _currentState == SpaceMonsterAnimState.Death
                ? Mathf.Clamp01(1f - _oneShotElapsed / Mathf.Max(0.3f, _oneShotDuration))
                : 1f;

            for (int i = 0; i < _renderers.Count; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;

                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                Color[] slotColors = i < _baseEmissionColorsPerSlot.Count ? _baseEmissionColorsPerSlot[i] : null;
                Color fallbackBase = _primaryColor * (mats.Length > 1 ? 0.18f : 0.25f);

                if (mats.Length == 1)
                {
                    if (mats[0] == null || !mats[0].HasProperty(EmissionColorId)) continue;
                    Color baseEmis = (slotColors != null && slotColors.Length > 0) ? slotColors[0] : fallbackBase;
                    Color dynamicEmis = baseEmis * (0.85f + pulse * 0.35f);
                    if (skillGlow > 0.01f)
                        dynamicEmis += _skillAccentColor * (skillGlow * (1.6f + pulse * 0.9f));
                    if (hitGlow > 0.01f)
                        dynamicEmis += new Color(0.85f, 0.95f, 1.0f) * (hitGlow * 2.2f);
                    dynamicEmis *= deathFade;

                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(EmissionColorId, dynamicEmis);
                    r.SetPropertyBlock(_mpb);
                }
                else
                {
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == null || !mats[m].HasProperty(EmissionColorId)) continue;
                        Color baseEmis = (slotColors != null && m < slotColors.Length) ? slotColors[m] : fallbackBase;
                        Color dynamicEmis = baseEmis * (0.85f + pulse * 0.35f);
                        if (skillGlow > 0.01f)
                            dynamicEmis += _skillAccentColor * (skillGlow * (1.6f + pulse * 0.9f));
                        if (hitGlow > 0.01f)
                            dynamicEmis += new Color(0.85f, 0.95f, 1.0f) * (hitGlow * 2.2f);
                        dynamicEmis *= deathFade;

                        r.GetPropertyBlock(_mpb, m);
                        _mpb.SetColor(EmissionColorId, dynamicEmis);
                        r.SetPropertyBlock(_mpb, m);
                    }
                }
            }
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var parsed))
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
            for (int i = 0; i < SlotCount; i++)
            {
                _hasClip[i] = false;
                _weights[i] = 0f;
                _currentWeights[i] = 0f;
                _playables[i] = default;
            }
            _graphReady = false;
            _validClipCount = 0;
        }

        private void OnDestroy()
        {
            DisposeGraph();
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                {
                    if (Application.isPlaying) Destroy(_ownedMaterials[i]);
                    else DestroyImmediate(_ownedMaterials[i]);
                }
            }
            _ownedMaterials.Clear();
        }
    }
}
