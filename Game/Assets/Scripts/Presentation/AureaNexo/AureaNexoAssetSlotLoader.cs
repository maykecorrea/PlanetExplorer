using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.AureaNexo
{
    /// <summary>Rotação suave para Astrolábio, Esfera Celeste, Obeliscos e Faróis Astrais.</summary>
    public sealed class AureaNexoAmbientSpinner : MonoBehaviour
    {
        public float DegreesPerSecond = 12f;
        public bool BobVertically;
        public float BobAmplitude = 0.25f;
        private Vector3 _baseLocalPos;
        private float _phase;

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
            _phase = (transform.position.x * 0.13f + transform.position.z * 0.17f);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (Mathf.Abs(DegreesPerSecond) > 0.01f)
                transform.Rotate(0f, DegreesPerSecond * Time.deltaTime, 0f, Space.Self);
            if (BobVertically)
            {
                var p = _baseLocalPos;
                p.y += Mathf.Sin(Time.time * 1.4f + _phase) * BobAmplitude;
                transform.localPosition = p;
            }
        }
    }

    /// <summary>
    /// Movimento contínuo AAA para a cidade viva de Áurea-Nexo:
    /// - Veículos Hover e Fragatas em patrulha circular 360°;
    /// - Arraias-do-Éter planando sobre a Praça da Estrela;
    /// - Carpas Cósmicas nadando na Fonte Central e nos canais internos;
    /// - Corujas-de-Prisma circulando o Liceu Astral e o Conclave.
    /// </summary>
    public sealed class AureaNexoOrbitMover : MonoBehaviour
    {
        public AureaNexoAmbientMotionKind MotionKind;
        public Vector3 OrbitCenter;
        public float OrbitRadius = 48f;
        public float AngularSpeedRad = 0.15f;
        public float PhaseOffset;

        private float _angle;

        private void Awake()
        {
            _angle = PhaseOffset;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float t = Time.time;
            _angle += AngularSpeedRad * Time.deltaTime;
            float dir = AngularSpeedRad >= 0f ? 1f : -1f;

            float ca = Mathf.Cos(_angle);
            float sa = Mathf.Sin(_angle);
            float bobY = 0f;
            float rollDeg = 0f;
            float pitchDeg = 0f;
            float radius = OrbitRadius;

            switch (MotionKind)
            {
                case AureaNexoAmbientMotionKind.HoverOrbitVehicle:
                    bobY = Mathf.Sin(t * 0.65f + PhaseOffset) * 0.045f;
                    rollDeg = -dir * 2.2f;
                    break;
                case AureaNexoAmbientMotionKind.GlideSkyManta:
                    radius = OrbitRadius + Mathf.Sin(_angle * 2f) * 8.5f;
                    bobY = Mathf.Sin(t * 0.85f + PhaseOffset) * 2.6f;
                    rollDeg = -dir * (12f + Mathf.Sin(t * 1.1f + PhaseOffset) * 6f);
                    pitchDeg = Mathf.Cos(t * 0.85f + PhaseOffset) * 7f;
                    break;
                case AureaNexoAmbientMotionKind.SwimCanalKoi:
                    bobY = Mathf.Sin(t * 2.2f + PhaseOffset) * 0.14f;
                    rollDeg = Mathf.Sin(t * 3.6f + PhaseOffset) * 6.5f;
                    break;
                case AureaNexoAmbientMotionKind.CirclePrismOwl:
                    bobY = Mathf.Sin(t * 1.65f + PhaseOffset) * 1.5f;
                    rollDeg = -dir * 16f;
                    pitchDeg = Mathf.Cos(t * 1.65f + PhaseOffset) * 8f;
                    break;
            }

            Vector3 pos = new Vector3(
                OrbitCenter.x + ca * radius,
                OrbitCenter.y + bobY,
                OrbitCenter.z + sa * radius);
            transform.localPosition = pos;

            // Tangente exata ao movimento circular (+Z forward!)
            Vector3 tangent = new Vector3(-sa * dir, 0f, ca * dir);
            if (tangent.sqrMagnitude > 0.0001f)
            {
                Quaternion look = Quaternion.LookRotation(tangent.normalized, Vector3.up);
                transform.localRotation = look * Quaternion.Euler(pitchDeg, 0f, rollDeg);
            }
        }
    }

    /// <summary>
    /// Reprodutor reutilizavel de clipe esqueletico em loop (Fly/Swim) via PlayableGraph + AnimationClipPlayable,
    /// com defasagem de fase e variacao sutil de velocidade para fauna aerea/aquatica nunca sincronizar em unissono.
    /// </summary>
    public sealed class AureaNexoFaunaClipPlayer : MonoBehaviour
    {
        private static readonly Dictionary<string, AnimationClip[]> ClipCache =
            new Dictionary<string, AnimationClip[]>(StringComparer.OrdinalIgnoreCase);

        private PlayableGraph _graph;
        private AnimationClipPlayable _playable;
        private Animator _animator;
        private float _clipLength;
        private float _elapsed;
        private float _speedMultiplier = 1f;
        private bool _graphReady;
        private string _activeClipName;

        public bool IsPlaying => _graphReady && _graph.IsValid();
        public string ActiveClipName => _activeClipName;

        public static void ClearClipCache()
        {
            ClipCache.Clear();
        }

        public static AureaNexoFaunaClipPlayer AttachLoop(
            GameObject target,
            string resourcePath,
            string preferredClipName,
            float phaseOffsetSeconds,
            float speedMultiplier = 1f)
        {
            return AttachLoop(target, resourcePath, preferredClipName, phaseOffsetSeconds, speedMultiplier, true);
        }

        public static AureaNexoFaunaClipPlayer AttachLoop(
            GameObject target,
            string resourcePath,
            string preferredClipName,
            float phaseOffsetSeconds,
            float speedMultiplier,
            bool alwaysAnimate)
        {
            if (target == null || string.IsNullOrEmpty(resourcePath))
                return null;

            var clip = LoadLoopClip(resourcePath, preferredClipName);
            if (clip == null)
                return null;

            var animator = target.GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                if (target.GetComponentInChildren<SkinnedMeshRenderer>(true) == null)
                    return null;
                animator = target.AddComponent<Animator>();
            }

            var player = animator.gameObject.GetComponent<AureaNexoFaunaClipPlayer>();
            if (player == null)
                player = animator.gameObject.AddComponent<AureaNexoFaunaClipPlayer>();

            player.Initialize(animator, clip, phaseOffsetSeconds, speedMultiplier, alwaysAnimate);
            return player.IsPlaying ? player : null;
        }

        private void Initialize(
            Animator animator,
            AnimationClip clip,
            float phaseOffsetSeconds,
            float speedMultiplier,
            bool alwaysAnimate)
        {
            DisposeGraph();

            if (animator == null || clip == null || clip.length <= 0.05f)
                return;

            _animator = animator;
            _animator.enabled = true;
            _animator.applyRootMotion = false;
            _animator.runtimeAnimatorController = null;
            _animator.cullingMode = alwaysAnimate
                ? AnimatorCullingMode.AlwaysAnimate
                : AnimatorCullingMode.CullUpdateTransforms;

            _clipLength = Mathf.Max(0.05f, clip.length);
            float safePhase = (float.IsNaN(phaseOffsetSeconds) || float.IsInfinity(phaseOffsetSeconds))
                ? 0f
                : phaseOffsetSeconds;
            _elapsed = Mathf.Repeat(safePhase, _clipLength);
            _speedMultiplier = (float.IsNaN(speedMultiplier) || float.IsInfinity(speedMultiplier) || speedMultiplier <= 0.01f)
                ? 1f
                : speedMultiplier;
            _activeClipName = clip.name;

            try
            {
                _graph = PlayableGraph.Create("AureaNexoFauna_" + gameObject.name);
                _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(_graph, "FaunaLoopAnim", _animator);
                _playable = AnimationClipPlayable.Create(_graph, clip);
                _playable.SetApplyFootIK(false);
                _playable.SetTime(_elapsed);
                output.SetSourcePlayable(_playable);
                _graphReady = true;
                _graph.Play();
                _graph.Evaluate(0f);
            }
            catch
            {
                DisposeGraph();
            }
        }

        private static AnimationClip LoadLoopClip(string resourcePath, string preferredClipName)
        {
            if (string.IsNullOrEmpty(resourcePath))
                return null;

            string key = resourcePath.Trim().Replace('\\', '/');
            if (!ClipCache.TryGetValue(key, out var clips))
            {
                try
                {
                    clips = Resources.LoadAll<AnimationClip>(key);
                }
                catch
                {
                    clips = null;
                }
                ClipCache[key] = clips;
            }

            if (clips == null || clips.Length == 0)
                return null;

            AnimationClip exactMatch = null;
            AnimationClip containsMatch = null;
            AnimationClip fallback = null;
            string pref = string.IsNullOrEmpty(preferredClipName) ? string.Empty : preferredClipName.Trim();

            for (int i = 0; i < clips.Length; i++)
            {
                var c = clips[i];
                if (c == null || c.legacy || c.length <= 0.05f)
                    continue;
                string rawName = c.name ?? string.Empty;
                if (rawName.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (fallback == null)
                    fallback = c;

                if (pref.Length == 0)
                    continue;

                string token = rawName.Trim();
                int pipe = token.LastIndexOf('|');
                if (pipe >= 0 && pipe + 1 < token.Length)
                    token = token.Substring(pipe + 1).Trim();

                if (string.Equals(token, pref, StringComparison.OrdinalIgnoreCase))
                {
                    exactMatch = c;
                    break;
                }
                if (containsMatch == null && token.IndexOf(pref, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    containsMatch = c;
                }
            }

            return exactMatch ?? containsMatch ?? fallback;
        }

        private void Update()
        {
            if (!Application.isPlaying || !_graphReady || !_graph.IsValid() || _animator == null)
                return;
            float dt = Time.deltaTime;
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f)
                return;
            _elapsed = Mathf.Repeat(_elapsed + dt * _speedMultiplier, _clipLength);
            _playable.SetTime(_elapsed);
            _graph.Evaluate(0f);
        }

        private void DisposeGraph()
        {
            if (_graph.IsValid())
                _graph.Destroy();
            _graphReady = false;
            _playable = default;
        }

        private void OnDestroy()
        {
            if (_graph.IsValid())
                _graph.Destroy();
            _graphReady = false;
            _playable = default;
            _animator = null;
        }
    }

    /// <summary>Pulso suave legado de luz nas entradas 3D [F], preservando a escala original do objeto.</summary>
    public sealed class AureaNexoEntrancePortalBeacon : MonoBehaviour
    {
        public Transform GlowRingTransform;
        public Light AccentLight;
        private float _phase;
        private float _baseIntensity;
        private Vector3 _baseRingScale = Vector3.one;
        private bool _hasBaseRingScale;

        private void Awake()
        {
            _phase = (transform.position.x * 0.11f + transform.position.z * 0.19f);
            if (AccentLight != null) _baseIntensity = AccentLight.intensity;
        }

        private void Start()
        {
            if (GlowRingTransform != null)
            {
                _baseRingScale = GlowRingTransform.localScale;
                _hasBaseRingScale = true;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.3f + _phase);
            if (GlowRingTransform != null)
            {
                if (!_hasBaseRingScale)
                {
                    _baseRingScale = GlowRingTransform.localScale;
                    _hasBaseRingScale = true;
                }
                float s = 0.96f + pulse * 0.08f;
                GlowRingTransform.localScale = new Vector3(_baseRingScale.x * s, _baseRingScale.y, _baseRingScale.z * s);
            }
            if (AccentLight != null)
                AccentLight.intensity = _baseIntensity * (0.82f + pulse * 0.36f);
        }
    }

    public sealed class AureaNexoPopulatedSlot
    {
        public AureaNexoAssetSlotSpec Spec;
        public GameObject RootObject;
        public bool IsCustomModelLoaded;
    }

    public sealed class AureaNexoAssetLoadReport
    {
        public readonly List<AureaNexoPopulatedSlot> Slots = new List<AureaNexoPopulatedSlot>();
        public int CustomLoadedCount;
        public int ProxyActiveCount;
        public int LodGroupCount;
        public int StaticBatchedCount;
        public int CompoundColliderCount;

        public string BuildSummaryText()
        {
            var sb = new StringBuilder(512);
            sb.AppendLine($"Áurea-Nexo 3D Real: {CustomLoadedCount}/{Slots.Count} modelos reais carregados ({ProxyActiveCount} proxies, {LodGroupCount} LODGroups, {StaticBatchedCount} estáticos em batch, {CompoundColliderCount} colisores compostos).");
            var uniqueMissing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Slots.Count; i++)
            {
                if (!Slots[i].IsCustomModelLoaded)
                    uniqueMissing.Add($"{Slots[i].Spec.ResourcePath} ({Slots[i].Spec.ExpectedSizeX:0.#}×{Slots[i].Spec.ExpectedSizeY:0.#}×{Slots[i].Spec.ExpectedSizeZ:0.#}m)");
            }
            foreach (string m in uniqueMissing)
                sb.AppendLine("  • [Faltando 3D] " + m);
            return sb.ToString();
        }
    }

    /// <summary>
    /// Motor AAA de Carregamento 3D e Materiais PBR URP de <b>Áurea-Nexo</b>:
    /// - Vincula as 6 texturas mestras PBR nas malhas base da cidade circular estelar;
    /// - Vincula automaticamente todas as texturas PBR (_albedo, _normal, _emissive, _metallic, _ao) e cores/metálico/emissão
    ///   de todos os modelos 3D reais via <c>aurea_nexo_assets_materials.json</c> (incluindo Assets/, HeroArch/ e NPCs/);
    /// - Configura LODGroup para props/postes/balaustradas/vegetação/casas repetidas preservando landmarks do horizonte;
    /// - Agrupa malhas estáticas elegíveis com StaticBatchingUtility preservando colisores e animação de fauna/naves/veículos;
    /// - Aplica colisores compostos fiéis para rotundas, cidadelas, naves, fontes e pilares sem cantos invisíveis.
    /// </summary>
    public sealed class AureaNexoAssetSlotLoader
    {
        [Serializable]
        private sealed class MatManifestEntry
        {
            public string assetName;
            public string name;
            public string materialName;
            public string originalName;
            public string albedo;
            public string normal;
            public string emissive;
            public string metallicMap;
            public string metallicGlossMap;
            public string roughnessMap;
            public string occlusionMap;
            public string ao;
            public float[] baseColor;
            public float metallic;
            public float smoothness;
            public float[] emissionColor;
            public float emissionStrength;
        }

        [Serializable]
        private sealed class MatManifestDoc
        {
            public string roomKey;
            public int assetCount;
            public int materialCount;
            public MatManifestEntry[] items;
        }

        private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<MatManifestEntry>> _assetEntries = new Dictionary<string, List<MatManifestEntry>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Material> _assetMatCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<MatManifestEntry>> _interiorEntries = new Dictionary<string, List<MatManifestEntry>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Material> _interiorMatCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _loadedInteriorManifestPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _assetsManifestLoaded;
        private Shader _litShader;
        private bool _loggedMissingShader;

        public Material GetOrCreateMasterMaterial(string key)
        {
            if (_matCache.TryGetValue(key, out var existing) && existing != null)
                return existing;

            EnsureShader();
            Material mat;
            switch (key)
            {
                case "obsidian_floor":
                case "MAT_Obsidian_Gold_Floor":
                    mat = BuildUrpMat("MAT_Obsidian_Gold_Floor", "tex_floor_obsidian_gold_inlay", new Color(0.95f, 0.95f, 0.95f), 0.35f, 0.76f, false, Color.black, 0f);
                    break;
                case "imperial_stone":
                case "MAT_Dark_Imperial_Stone":
                    mat = BuildUrpMat("MAT_Dark_Imperial_Stone", "tex_wall_dark_imperial_stone", new Color(0.92f, 0.92f, 0.94f), 0.12f, 0.34f, false, Color.black, 0f);
                    break;
                case "gold_trim":
                case "MAT_Antique_Gold_Trim":
                    mat = BuildUrpMat("MAT_Antique_Gold_Trim", "tex_trim_antique_gold_filigree", new Color(1.00f, 0.95f, 0.85f), 0.86f, 0.72f, false, Color.black, 0f);
                    break;
                case "cyan_crystal":
                case "MAT_Energy_Crystal_Cyan":
                    mat = BuildUrpMat("MAT_Energy_Crystal_Cyan", "tex_energy_crystal_cyan_veins", new Color(0.82f, 0.98f, 1.00f), 0.12f, 0.86f, true, new Color(0.10f, 0.86f, 1.00f), 2.4f);
                    break;
                case "stained_glass":
                case "MAT_Cosmic_Stained_Glass":
                    mat = BuildUrpMat("MAT_Cosmic_Stained_Glass", "tex_dome_cosmic_stained_glass", new Color(0.94f, 0.90f, 1.00f), 0.28f, 0.84f, true, new Color(0.46f, 0.30f, 0.95f), 1.35f);
                    break;
                case "dock_metal":
                case "MAT_Dock_Heavy_Metal":
                    mat = BuildUrpMat("MAT_Dock_Heavy_Metal", "tex_floor_dock_heavy_metal", new Color(0.94f, 0.94f, 0.95f), 0.76f, 0.58f, false, Color.black, 0f);
                    break;
                default:
                    mat = BuildUrpMat("MAT_Dark_Imperial_Stone", "tex_wall_dark_imperial_stone", new Color(0.88f, 0.88f, 0.90f), 0.15f, 0.38f, false, Color.black, 0f);
                    break;
            }
            if (mat != null)
            {
                _matCache[key] = mat;
                _matCache[mat.name] = mat;
            }
            return mat;
        }

        private static string NormalizeResourcePath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return string.Empty;
            string p = rawPath.Trim().Replace('\\', '/');
            if (p.StartsWith("Assets/Resources/", StringComparison.OrdinalIgnoreCase))
                p = p.Substring("Assets/Resources/".Length);
            else if (p.StartsWith("Resources/", StringComparison.OrdinalIgnoreCase))
                p = p.Substring("Resources/".Length);
            string[] exts = { ".json", ".png", ".jpg", ".jpeg", ".tga", ".fbx", ".glb", ".prefab" };
            for (int i = 0; i < exts.Length; i++)
            {
                if (p.EndsWith(exts[i], StringComparison.OrdinalIgnoreCase))
                {
                    p = p.Substring(0, p.Length - exts[i].Length);
                    break;
                }
            }
            return p.Trim('/');
        }

        public void BindManifestMaterials(GameObject root, string manifestResourcePath)
        {
            if (root == null) return;
            EnsureShader();

            var manifestAsset = !string.IsNullOrEmpty(manifestResourcePath)
                ? Resources.Load<TextAsset>(NormalizeResourcePath(manifestResourcePath))
                : null;
            if (manifestAsset != null && !string.IsNullOrEmpty(manifestAsset.text))
            {
                try
                {
                    var doc = JsonUtility.FromJson<MatManifestDoc>(manifestAsset.text);
                    if (doc?.items != null)
                    {
                        for (int i = 0; i < doc.items.Length; i++)
                        {
                            var it = doc.items[i];
                            if (it == null) continue;
                            string matKey = !string.IsNullOrEmpty(it.materialName) ? it.materialName : it.name;
                            if (string.IsNullOrEmpty(matKey) || _matCache.ContainsKey(matKey)) continue;

                            Color baseC = ParseColor(it.baseColor, Color.white);
                            Color emC = ParseColor(it.emissionColor, Color.black);
                            string texKey = ExtractFileName(it.albedo);
                            var mat = BuildUrpMat(matKey, texKey, baseC, it.metallic, it.smoothness, it.emissionStrength > 0.01f, emC, it.emissionStrength);
                            if (mat != null) _matCache[matKey] = mat;
                        }
                    }
                }
                catch { /* fallback para materiais mestres */ }
            }

            GetOrCreateMasterMaterial("MAT_Obsidian_Gold_Floor");
            GetOrCreateMasterMaterial("MAT_Dark_Imperial_Stone");
            GetOrCreateMasterMaterial("MAT_Antique_Gold_Trim");
            GetOrCreateMasterMaterial("MAT_Energy_Crystal_Cyan");
            GetOrCreateMasterMaterial("MAT_Cosmic_Stained_Glass");
            GetOrCreateMasterMaterial("MAT_Dock_Heavy_Metal");

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    string clean = CleanMatName(shared[i].name);
                    int dot = clean.IndexOf('.');
                    string baseClean = dot > 0 ? clean.Substring(0, dot) : clean;
                    if (_matCache.TryGetValue(clean, out var m) || _matCache.TryGetValue(baseClean, out m))
                    {
                        shared[i] = m;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }
        }

        private void EnsureAssetsManifestLoaded()
        {
            if (_assetsManifestLoaded) return;
            _assetsManifestLoaded = true;
            var ta = Resources.Load<TextAsset>(AureaNexoWorldData.AssetsMaterialManifestPath);
            if (ta == null || string.IsNullOrEmpty(ta.text)) return;
            try
            {
                var doc = JsonUtility.FromJson<MatManifestDoc>(ta.text);
                if (doc?.items == null) return;
                for (int i = 0; i < doc.items.Length; i++)
                {
                    var it = doc.items[i];
                    if (it == null || string.IsNullOrEmpty(it.assetName)) continue;
                    if (!_assetEntries.TryGetValue(it.assetName, out var list))
                    {
                        list = new List<MatManifestEntry>();
                        _assetEntries[it.assetName] = list;
                    }
                    list.Add(it);
                }
            }
            catch { /* ignora manifesto corrompido */ }
        }

        private void EnsureInteriorManifestLoaded(string manifestResourcePath)
        {
            string normPath = NormalizeResourcePath(manifestResourcePath);
            if (string.IsNullOrEmpty(normPath) || !_loadedInteriorManifestPaths.Add(normPath))
                return;
            var ta = Resources.Load<TextAsset>(normPath);
            if (ta == null || string.IsNullOrEmpty(ta.text)) return;
            try
            {
                var doc = JsonUtility.FromJson<MatManifestDoc>(ta.text);
                if (doc?.items == null) return;
                for (int i = 0; i < doc.items.Length; i++)
                {
                    var it = doc.items[i];
                    if (it == null || string.IsNullOrEmpty(it.assetName)) continue;
                    if (!_interiorEntries.TryGetValue(it.assetName, out var list))
                    {
                        list = new List<MatManifestEntry>();
                        _interiorEntries[it.assetName] = list;
                    }
                    list.Add(it);
                }
            }
            catch { /* ignora manifesto corrompido */ }
        }

        private Material GetOrBuildAssetMaterial(MatManifestEntry it)
        {
            return GetOrBuildMaterial(it, _assetMatCache, smoothnessOverride: null);
        }

        private Material GetOrBuildMaterial(MatManifestEntry it, Dictionary<string, Material> cache, float? smoothnessOverride)
        {
            string matName = !string.IsNullOrEmpty(it.materialName)
                ? it.materialName
                : (!string.IsNullOrEmpty(it.name) ? it.name : $"{it.assetName}_mat");
            string baseKey = !string.IsNullOrEmpty(it.assetName)
                ? $"{it.assetName}::{matName}"
                : matName;
            string cacheKey = smoothnessOverride.HasValue
                ? $"{baseKey}::s{Mathf.RoundToInt(smoothnessOverride.Value * 100f)}"
                : baseKey;
            if (cache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            EnsureShader();
            if (!IsShaderValid(_litShader)) return null;
            var mat = new Material(_litShader) { name = matName, enableInstancing = true };

            string albedoPath = NormalizeResourcePath(it.albedo);
            string normalPath = NormalizeResourcePath(it.normal);
            string emissivePath = NormalizeResourcePath(it.emissive);
            string metallicPath = NormalizeResourcePath(!string.IsNullOrEmpty(it.metallicGlossMap) ? it.metallicGlossMap : it.metallicMap);
            string occlusionPath = NormalizeResourcePath(!string.IsNullOrEmpty(it.occlusionMap) ? it.occlusionMap : it.ao);

            var albedo = !string.IsNullOrEmpty(albedoPath) ? Resources.Load<Texture2D>(albedoPath) : null;
            var normal = !string.IsNullOrEmpty(normalPath) ? Resources.Load<Texture2D>(normalPath) : null;
            var emTex = !string.IsNullOrEmpty(emissivePath) ? Resources.Load<Texture2D>(emissivePath) : null;
            var metTex = !string.IsNullOrEmpty(metallicPath) ? Resources.Load<Texture2D>(metallicPath) : null;
            var aoTex = !string.IsNullOrEmpty(occlusionPath) ? Resources.Load<Texture2D>(occlusionPath) : null;

            // Se possui textura albedo real (de Assets/, HeroArch/, NPCs/, Interiors/, etc.), usa branco puro para não escurecer o mapa difuso!
            Color rawBase = ParseColor(it.baseColor, new Color(0.85f, 0.85f, 0.88f, 1f));
            bool isEmissiveSlot = it.emissionStrength > 0.02f;
            float bumpScale = normal != null && !string.IsNullOrEmpty(normalPath) ? 1.0f : 0.85f;
            bool usedFallbackAlbedo = false;
            if (albedo == null)
            {
                usedFallbackAlbedo = true;
                if (isEmissiveSlot)
                {
                    albedo = Resources.Load<Texture2D>("Textures/AureaNexo/tex_energy_crystal_cyan_veins");
                    if (normal == null) normal = Resources.Load<Texture2D>("Textures/AureaNexo/tex_energy_crystal_cyan_veins_normal");
                    if (emTex == null) emTex = Resources.Load<Texture2D>("Textures/AureaNexo/tex_energy_crystal_cyan_veins_emissive") ?? albedo;
                    bumpScale = 0.85f;
                }
                else if (rawBase.r > 0.24f && rawBase.r > rawBase.b * 1.35f)
                {
                    albedo = Resources.Load<Texture2D>("Textures/AureaNexo/tex_trim_antique_gold_filigree");
                    if (normal == null) normal = Resources.Load<Texture2D>("Textures/AureaNexo/tex_trim_antique_gold_filigree_normal");
                    bumpScale = 0.95f;
                }
                else if (it.metallic >= 0.4f)
                {
                    albedo = Resources.Load<Texture2D>("Textures/AureaNexo/tex_floor_dock_heavy_metal");
                    if (normal == null) normal = Resources.Load<Texture2D>("Textures/AureaNexo/tex_floor_dock_heavy_metal_normal");
                    bumpScale = 0.90f;
                }
                else
                {
                    albedo = Resources.Load<Texture2D>("Textures/AureaNexo/tex_wall_dark_imperial_stone");
                    if (normal == null) normal = Resources.Load<Texture2D>("Textures/AureaNexo/tex_wall_dark_imperial_stone_normal");
                    bumpScale = 1.05f;
                }
            }

            Color baseC;
            if (albedo != null && !usedFallbackAlbedo)
            {
                baseC = Color.white;
            }
            else if (albedo != null && isEmissiveSlot)
            {
                baseC = Color.Lerp(rawBase, Color.white, 0.35f);
            }
            else if (albedo != null)
            {
                // Ao multiplicar sobre textura PBR escura de fallback, evita esmagar o albedo em preto sólido.
                baseC = new Color(
                    Mathf.Clamp(rawBase.r * 1.55f + 0.22f, 0.36f, 1.0f),
                    Mathf.Clamp(rawBase.g * 1.55f + 0.22f, 0.36f, 1.0f),
                    Mathf.Clamp(rawBase.b * 1.55f + 0.22f, 0.36f, 1.0f),
                    1f);
            }
            else
            {
                baseC = rawBase;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseC);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseC);

            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                mat.mainTexture = albedo;
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metTex != null && mat.HasProperty("_MetallicGlossMap"))
            {
                bool isStandardShader = mat.shader != null
                    && string.Equals(mat.shader.name, "Standard", StringComparison.Ordinal);
                float smoothScale = smoothnessOverride ?? 1f;
                mat.SetTexture("_MetallicGlossMap", metTex);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothScale);
                if (isStandardShader && mat.HasProperty("_GlossMapScale")) mat.SetFloat("_GlossMapScale", smoothScale);
                mat.EnableKeyword(isStandardShader ? "_METALLICGLOSSMAP" : "_METALLICSPECGLOSSMAP");
            }
            else
            {
                bool missingConfiguredMetMap = metTex == null
                    && !string.IsNullOrEmpty(metallicPath)
                    && it.metallic >= 0.9f
                    && it.smoothness >= 0.9f;
                float metVal = missingConfiguredMetMap ? 0.08f : Mathf.Clamp01(it.metallic);
                float sm = missingConfiguredMetMap
                    ? (smoothnessOverride ?? 0.34f)
                    : (smoothnessOverride ?? Mathf.Clamp(it.smoothness, 0.08f, 0.92f));
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metVal);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", sm);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", sm);
            }
            if (aoTex != null && mat.HasProperty("_OcclusionMap"))
            {
                mat.SetTexture("_OcclusionMap", aoTex);
                if (mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", 0.85f);
            }

            if (isEmissiveSlot && mat.HasProperty("_EmissionColor"))
            {
                Color emC = !string.IsNullOrEmpty(emissivePath)
                    ? Color.white
                    : ParseColor(it.emissionColor, rawBase);
                if (emC.maxColorComponent < 0.05f) emC = new Color(0.15f, 0.85f, 1f);
                mat.EnableKeyword("_EMISSION");
                float maxStr = emTex != null && string.IsNullOrEmpty(emissivePath) ? 1.55f : 2.4f;
                mat.SetColor("_EmissionColor", emC * Mathf.Min(maxStr, it.emissionStrength));
                if (emTex != null && mat.HasProperty("_EmissionMap"))
                    mat.SetTexture("_EmissionMap", emTex);
            }

            cache[cacheKey] = mat;
            return mat;
        }

        /// <summary>
        /// Aplica os materiais PBR URP oficiais de <c>aurea_nexo_assets_materials.json</c> (albedo, normal,
        /// emissive, metallic/smoothness/AO) em qualquer modelo de Áurea-Nexo instanciado em outra cena.
        /// </summary>
        public bool ApplyAssetMaterials(GameObject inst, string assetFileName)
        {
            if (inst == null || string.IsNullOrEmpty(assetFileName)) return false;
            EnsureAssetsManifestLoaded();
            if (!_assetEntries.TryGetValue(assetFileName, out var entries) || entries.Count == 0)
                return false;
            BindMaterialsFromEntries(inst, entries, _assetMatCache, applyInteriorPrefixRules: false);
            return true;
        }

        /// <summary>
        /// Aplica materiais PBR URP de uma Pocket Room a partir de um manifesto dedicado (ex.:
        /// <c>Textures/AureaNexo/aurea_nexo_interiors_materials</c>), usando cache separado sem poluir
        /// <c>staticBatchBuckets</c> nem o cache exterior. Aplica fallback mestre se algum material faltar.
        /// </summary>
        public bool ApplyInteriorMaterials(
            GameObject inst,
            string assetFileName,
            string manifestResourcePath = "Textures/AureaNexo/aurea_nexo_interiors_materials")
        {
            if (inst == null || string.IsNullOrEmpty(assetFileName)) return false;
            EnsureInteriorManifestLoaded(manifestResourcePath);
            if (_interiorEntries.TryGetValue(assetFileName, out var entries) && entries.Count > 0)
            {
                BindMaterialsFromEntries(inst, entries, _interiorMatCache, applyInteriorPrefixRules: true);
                return true;
            }

            // Fallback gracioso caso o manifesto ainda não contenha este interior
            EnsureShader();
            var fallbackStone = GetOrCreateMasterMaterial("imperial_stone");
            var fallbackGold = GetOrCreateMasterMaterial("gold_trim");
            var fallbackFloor = GetOrCreateMasterMaterial("obsidian_floor");
            var stopAt = inst.transform;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                bool isBackdrop = HasTransformAncestorPrefix(r.transform, stopAt, "Backdrop_");
                bool isWater = HasTransformAncestorPrefix(r.transform, stopAt, "Water_");
                var shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    var cur = shared[i];
                    bool broken = cur == null || !IsShaderValid(cur.shader);
                    if (broken)
                    {
                        var replacement = HasTransformAncestorPrefix(r.transform, stopAt, "Floor_")
                            ? fallbackFloor
                            : (i % 2 == 1 ? fallbackGold : fallbackStone);
                        if (replacement != null)
                        {
                            shared[i] = replacement;
                            changed = true;
                        }
                    }
                    else if (isWater)
                    {
                        if (cur.HasProperty("_Smoothness") && cur.GetFloat("_Smoothness") < 0.90f)
                            cur.SetFloat("_Smoothness", 0.92f);
                    }
                }
                if (changed) r.sharedMaterials = shared;
                r.shadowCastingMode = (isBackdrop || isWater) ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.receiveShadows = !isBackdrop;
            }
            return false;
        }

        private void BindAssetMaterials(GameObject inst, string assetFileName)
        {
            if (inst == null || string.IsNullOrEmpty(assetFileName)) return;
            EnsureAssetsManifestLoaded();
            if (!_assetEntries.TryGetValue(assetFileName, out var entries) || entries.Count == 0)
                return;
            BindMaterialsFromEntries(inst, entries, _assetMatCache, applyInteriorPrefixRules: false);
        }

        private void BindMaterialsFromEntries(
            GameObject inst,
            List<MatManifestEntry> entries,
            Dictionary<string, Material> cache,
            bool applyInteriorPrefixRules)
        {
            var byMatName = new Dictionary<string, MatManifestEntry>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (!string.IsNullOrEmpty(e.materialName)) byMatName[e.materialName] = e;
                if (!string.IsNullOrEmpty(e.name)) byMatName[e.name] = e;
                if (!string.IsNullOrEmpty(e.originalName)) byMatName[e.originalName] = e;
            }

            Transform stopAt = inst.transform;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;
                bool isBackdrop = applyInteriorPrefixRules && HasTransformAncestorPrefix(r.transform, stopAt, "Backdrop_");
                bool isWater = applyInteriorPrefixRules && HasTransformAncestorPrefix(r.transform, stopAt, "Water_");
                float? smoothOverride = isWater ? (float?)0.92f : null;

                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    MatManifestEntry match = null;
                    if (shared[i] != null)
                    {
                        string clean = CleanMatName(shared[i].name);
                        if (!byMatName.TryGetValue(clean, out match))
                        {
                            int dot = clean.IndexOf('.');
                            string baseClean = dot > 0 ? clean.Substring(0, dot) : clean;
                            if (!byMatName.TryGetValue(baseClean, out match) && baseClean.Length >= 24)
                            {
                                // Compatível com truncamento de 63 chars do exportador FBX do Blender
                                for (int k = 0; k < entries.Count; k++)
                                {
                                    var cand = entries[k];
                                    if (!string.IsNullOrEmpty(cand.materialName) &&
                                        (cand.materialName.StartsWith(baseClean, StringComparison.OrdinalIgnoreCase) ||
                                         baseClean.StartsWith(cand.materialName, StringComparison.OrdinalIgnoreCase)))
                                    {
                                        match = cand;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    if (match == null && i < entries.Count)
                        match = entries[i];
                    if (match == null)
                        match = entries[0];

                    var builtMat = GetOrBuildMaterial(match, cache, smoothOverride);
                    if (builtMat != null)
                    {
                        shared[i] = builtMat;
                        changed = true;
                    }
                }
                if (changed)
                {
                    r.sharedMaterials = shared;
                    r.shadowCastingMode = (isBackdrop || isWater) ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    r.receiveShadows = !isBackdrop;
                }
            }
        }

        private static bool HasTransformAncestorPrefix(Transform node, Transform stopAt, string prefix)
        {
            Transform cur = node;
            while (cur != null)
            {
                if (cur.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (cur == stopAt) break;
                cur = cur.parent;
            }
            return false;
        }

        public AureaNexoAssetLoadReport PopulateSlots(
            Transform parent,
            IReadOnlyList<AureaNexoAssetSlotSpec> slots,
            bool addColliders = true)
        {
            var report = new AureaNexoAssetLoadReport();
            if (parent == null || slots == null) return report;

            var staticBatchBuckets = new Dictionary<AureaNexoDistrict, List<GameObject>>();

            for (int i = 0; i < slots.Count; i++)
            {
                var spec = slots[i];
                if (spec == null) continue;

                var slotRoot = new GameObject($"Slot_{spec.SlotId}");
                slotRoot.transform.SetParent(parent, false);
                slotRoot.transform.localPosition = new Vector3(spec.PosX, spec.PosY, spec.PosZ);
                slotRoot.transform.localRotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);
                slotRoot.transform.localScale = Vector3.one * Mathf.Max(0.05f, spec.Scale);

                string loadedResourcePath = spec.ResourcePath;
                var customPrefab = Resources.Load<GameObject>(spec.ResourcePath);
                if (customPrefab == null && !string.IsNullOrEmpty(spec.FlatFallbackResourcePath))
                {
                    customPrefab = Resources.Load<GameObject>(spec.FlatFallbackResourcePath);
                    loadedResourcePath = spec.FlatFallbackResourcePath;
                }
                bool loadedCustom = false;
                GameObject visualRoot;

                if (customPrefab != null)
                {
                    visualRoot = UnityEngine.Object.Instantiate(customPrefab, slotRoot.transform);
                    visualRoot.name = spec.AssetFileName;
                    visualRoot.transform.localPosition = Vector3.zero;
                    visualRoot.transform.localRotation = Quaternion.identity;
                    NormalizeLoadedModel(visualRoot, spec);
                    if (!string.IsNullOrEmpty(spec.AssetFileName) &&
                        spec.AssetFileName.IndexOf("door_cosmic_portal_arch", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        PlanetDiscover.Presentation.Vfx.CosmicPortalArchVfx.AttachIfNeeded(visualRoot);
                    }
                    loadedCustom = true;
                    report.CustomLoadedCount++;
                }
                else
                {
                    visualRoot = BuildArchitecturalProxy(slotRoot.transform, spec);
                    report.ProxyActiveCount++;
                }

                // 0) Driver procedural vivo para NPCs estaticos nomeados (ex.: Npc_Plaza_Guide_E e Npc_Plaza_Sentinel_N)
                if (spec.Category == AureaNexoAssetCategory.Npc && visualRoot != null)
                {
                    float expectedHeight = Mathf.Max(0.25f, spec.ExpectedSizeY);
                    if (slotRoot.GetComponent<Collider>() == null)
                    {
                        var triggerCol = slotRoot.AddComponent<CapsuleCollider>();
                        triggerCol.isTrigger = true;
                        triggerCol.direction = 1; // Y axis
                        triggerCol.radius = Mathf.Max(0.32f, Mathf.Min(spec.ExpectedSizeX, spec.ExpectedSizeZ) * 0.45f);
                        triggerCol.height = Mathf.Max(triggerCol.radius * 2f, expectedHeight);
                        triggerCol.center = new Vector3(0f, expectedHeight * 0.5f, 0f);
                    }
                    AureaNexoStaticNpcLivingDriver.Attach(slotRoot, spec.SlotId, spec.YawDegrees, expectedHeight);
                }

                // 1) Rotação ambiente (Astrolábio, Esfera Celeste, Obeliscos, Waypoints)
                if (Mathf.Abs(spec.AmbientSpinDegPerSec) > 0.05f && visualRoot != null)
                {
                    var sp = visualRoot.AddComponent<AureaNexoAmbientSpinner>();
                    sp.DegreesPerSecond = spec.AmbientSpinDegPerSec;
                    sp.BobVertically = spec.AssetFileName.IndexOf("obelisk", StringComparison.OrdinalIgnoreCase) >= 0
                                    || spec.AssetFileName.IndexOf("sphere", StringComparison.OrdinalIgnoreCase) >= 0;
                }

                // 2) Movimento vivo orbital / aéreo / aquático (Veículos Hover, Arraias, Carpas, Corujas, Fragatas)
                if (spec.MotionKind == AureaNexoAmbientMotionKind.HoverOrbitVehicle ||
                    spec.MotionKind == AureaNexoAmbientMotionKind.GlideSkyManta ||
                    spec.MotionKind == AureaNexoAmbientMotionKind.SwimCanalKoi ||
                    spec.MotionKind == AureaNexoAmbientMotionKind.CirclePrismOwl)
                {
                    var mover = slotRoot.AddComponent<AureaNexoOrbitMover>();
                    mover.MotionKind = spec.MotionKind;
                    bool centerAtOrigin = spec.MotionKind == AureaNexoAmbientMotionKind.HoverOrbitVehicle
                                       || spec.MotionKind == AureaNexoAmbientMotionKind.GlideSkyManta
                                       || spec.MotionKind == AureaNexoAmbientMotionKind.SwimCanalKoi;
                    mover.OrbitCenter = centerAtOrigin
                        ? new Vector3(0f, spec.PosY, 0f)
                        : new Vector3(spec.PosX, spec.PosY, spec.PosZ);
                    mover.OrbitRadius = Mathf.Max(2f, spec.MotionOrbitRadius);
                    mover.AngularSpeedRad = spec.MotionSpeed;
                    mover.PhaseOffset = spec.MotionPhaseOffset;

                    if (loadedCustom && visualRoot != null &&
                        (spec.MotionKind == AureaNexoAmbientMotionKind.GlideSkyManta ||
                         spec.MotionKind == AureaNexoAmbientMotionKind.CirclePrismOwl ||
                         spec.MotionKind == AureaNexoAmbientMotionKind.SwimCanalKoi))
                    {
                        string preferredClip = spec.MotionKind == AureaNexoAmbientMotionKind.SwimCanalKoi ? "Swim" : "Fly";
                        float phaseSeed = Mathf.Repeat(spec.MotionPhaseOffset * 1.37f + i * 0.6180339f, 1f);
                        float phaseOffset = phaseSeed * 7.5f;
                        float speedVar = Mathf.Lerp(0.90f, 1.14f, Mathf.Repeat(phaseSeed * 2.71828f + i * 0.381966f, 1f));
                        bool alwaysAnimate = spec.MotionKind != AureaNexoAmbientMotionKind.SwimCanalKoi;
                        AureaNexoFaunaClipPlayer.AttachLoop(visualRoot, loadedResourcePath, preferredClip, phaseOffset, speedVar, alwaysAnimate);
                    }
                }

                // 3) Aura de portal luminosa nas Entradas 3D [F] dos prédios funcionais
                if (spec.MotionKind == AureaNexoAmbientMotionKind.EntrancePortalBeacon)
                {
                    AttachEntrancePortalVfx(slotRoot);
                }

                // 4) Colisor sólido fiel (composto/cilíndrico para rotundas, cidadelas, fontes, pilares e naves!)
                if (addColliders && spec.SolidCollider && slotRoot.GetComponentInChildren<Collider>(true) == null)
                {
                    if (AttachFaithfulCollider(slotRoot, spec))
                        report.CompoundColliderCount++;
                }

                // 5) LODGroup / distance culling para props, postes, balaustradas, flora e casas repetidas
                //    (pula landmarks do horizonte, naves, monumentos centrais, portais e fauna animada)
                if (visualRoot != null && TryAttachLodCulling(slotRoot, visualRoot, spec))
                    report.LodGroupCount++;

                // 6) Agrupamento seguro para static batching (exclui fauna, naves/veículos em órbita, spinners, portais e NPCs)
                if (visualRoot != null && IsEligibleForStaticBatching(spec))
                {
                    MarkHierarchyStatic(visualRoot);
                    if (!staticBatchBuckets.TryGetValue(spec.District, out var bucket))
                    {
                        bucket = new List<GameObject>();
                        staticBatchBuckets[spec.District] = bucket;
                    }
                    bucket.Add(visualRoot);
                }

                report.Slots.Add(new AureaNexoPopulatedSlot
                {
                    Spec = spec,
                    RootObject = slotRoot,
                    IsCustomModelLoaded = loadedCustom
                });
            }

            // Combina malhas estáticas por distrito apenas em runtime (preserva colisores intactos em Slot_*!)
            // Filtra apenas objetos cujos MeshFilters tenham malha legível (SRP Batcher cuida dos demais em Player).
            foreach (var kv in staticBatchBuckets)
            {
                if (kv.Value.Count < 2) continue;
                var batchable = new List<GameObject>(kv.Value.Count);
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    var go = kv.Value[i];
                    if (AreAllMeshesReadable(go))
                        batchable.Add(go);
                }
                if (batchable.Count < 2) continue;
                report.StaticBatchedCount += batchable.Count;
                if (Application.isPlaying)
                {
                    try
                    {
                        StaticBatchingUtility.Combine(batchable.ToArray(), parent.gameObject);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[AureaNexoAssetSlotLoader] StaticBatchingUtility.Combine falhou no distrito '{kv.Key}' ({batchable.Count} objetos): {ex.Message}");
                    }
                }
            }

            return report;
        }

        private static bool IsEligibleForStaticBatching(AureaNexoAssetSlotSpec spec)
        {
            if (spec == null) return false;
            if (spec.Category == AureaNexoAssetCategory.Fauna ||
                spec.Category == AureaNexoAssetCategory.Npc ||
                spec.Category == AureaNexoAssetCategory.MacroOrbital)
                return false;
            if (spec.MotionKind != AureaNexoAmbientMotionKind.None)
                return false;
            if (Mathf.Abs(spec.AmbientSpinDegPerSec) > 0.05f)
                return false;
            if (spec.IsInteractable && spec.Category == AureaNexoAssetCategory.Tech)
                return false;
            string n = (spec.AssetFileName ?? "").ToLowerInvariant();
            if (n.Contains("portal_arch") || n.Contains("obelisk") || n.Contains("astrolabe") || n.Contains("armillary"))
                return false;
            return true;
        }

        private static bool AreAllMeshesReadable(GameObject root)
        {
            if (root == null) return false;
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            if (filters == null || filters.Length == 0) return false;
            for (int i = 0; i < filters.Length; i++)
            {
                var filter = filters[i];
                if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
                    return false;
            }
            return true;
        }

        private static void MarkHierarchyStatic(GameObject root)
        {
            if (root == null) return;
            root.isStatic = true;
            var children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
                children[i].gameObject.isStatic = true;
        }

        private static bool TryAttachLodCulling(GameObject slotRoot, GameObject visualRoot, AureaNexoAssetSlotSpec spec)
        {
            if (spec == null || slotRoot == null || visualRoot == null) return false;
            if (slotRoot.GetComponent<LODGroup>() != null) return false;

            // Nunca oculta landmarks do horizonte, macro orbital, fauna animada, veículos/naves, portais [F] ou objetos giratórios
            if (spec.Category == AureaNexoAssetCategory.MacroOrbital ||
                spec.Category == AureaNexoAssetCategory.Fauna ||
                spec.Category == AureaNexoAssetCategory.Ship ||
                spec.Category == AureaNexoAssetCategory.Vehicle ||
                spec.Category == AureaNexoAssetCategory.Npc)
                return false;
            if (spec.MotionKind != AureaNexoAmbientMotionKind.None || Mathf.Abs(spec.AmbientSpinDegPerSec) > 0.05f)
                return false;
            if (spec.IsInteractable)
                return false;

            string slotId = spec.SlotId ?? "";
            string n = (spec.AssetFileName ?? "").ToLowerInvariant();

            // Skyline landmarks permanecem sempre visíveis a qualquer distância
            bool isHeroSkyline =
                n.Contains("conclave_citadel") ||
                n.Contains("hydro_aether_forge") ||
                n.Contains("astral_lyceum_rotunda") ||
                n.Contains("chamber_of_contracts") ||
                n.Contains("grand_emporium") ||
                n.Contains("quantum_bank_vault") ||
                n.Contains("prismatic_exchange_spire") ||
                n.Contains("imperial_tavern_salon") ||
                n.Contains("floating_cyan_crystal_obelisk") ||
                n.Contains("sovereign_astrolabe") ||
                n.Contains("celestial_armillary") ||
                n.Contains("bridge_vault_gate") ||
                n.Contains("bridge_tunnel") ||
                n.Contains("bridge_ornate");
            if (isHeroSkyline) return false;

            bool isRepeatedHouse = slotId.StartsWith("Bld_Quarter_", StringComparison.OrdinalIgnoreCase);
            bool isCullablePropOrArch =
                spec.Category == AureaNexoAssetCategory.Prop ||
                n.Contains("market_stall") ||
                n.Contains("cargo_container") ||
                n.Contains("floor_") ||
                n.Contains("duct_") ||
                n.Contains("sidewalk") ||
                n.Contains("pillar_corinthian") ||
                n.Contains("flying_buttress") ||
                n.Contains("floating_crystal_steps");

            if (!isRepeatedHouse && !isCullablePropOrArch)
                return false;

            var renderers = visualRoot.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
                return false;

            float maxDim = Mathf.Max(spec.ExpectedSizeX, Mathf.Max(spec.ExpectedSizeY, spec.ExpectedSizeZ));
            float cullRatio;
            if (isRepeatedHouse)
                cullRatio = 0.052f;
            else if (maxDim <= 4.5f)
                cullRatio = 0.036f;
            else if (maxDim <= 9.0f)
                cullRatio = 0.042f;
            else
                cullRatio = 0.048f;

            var lodGroup = slotRoot.AddComponent<LODGroup>();
            lodGroup.fadeMode = LODFadeMode.None;
            lodGroup.SetLODs(new[] { new LOD(cullRatio, renderers) });
            lodGroup.RecalculateBounds();
            return true;
        }

        private static bool AttachFaithfulCollider(GameObject slotRoot, AureaNexoAssetSlotSpec spec)
        {
            float sx = Mathf.Max(0.5f, spec.ExpectedSizeX);
            float sy = Mathf.Max(0.8f, spec.ExpectedSizeY);
            float sz = Mathf.Max(0.5f, spec.ExpectedSizeZ);
            string n = (spec.AssetFileName ?? "").ToLowerInvariant();

            // 1) Cidadela Suprema do Conclave: rotunda central + torres gêmeas laterais + alas traseiras (frente livre para a porta!)
            if (n.Contains("conclave_citadel"))
            {
                AddCapsule(slotRoot, new Vector3(0f, sy * 0.48f, -sz * 0.04f), Mathf.Min(sx, sz) * 0.34f, sy * 0.96f);
                AddCapsule(slotRoot, new Vector3(-sx * 0.34f, sy * 0.36f, -sz * 0.08f), sx * 0.14f, sy * 0.72f);
                AddCapsule(slotRoot, new Vector3( sx * 0.34f, sy * 0.36f, -sz * 0.08f), sx * 0.14f, sy * 0.72f);
                AddBox(slotRoot, new Vector3(0f, sy * 0.18f, -sz * 0.22f), new Vector3(sx * 0.76f, sy * 0.36f, sz * 0.30f));
                return true;
            }

            // 2) Forja Hidrelétrica Aether, Grande Empório, Câmara dos Contratos, Banco Quântico (núcleo cilíndrico + alas laterais sem bloquear entrada frontal!)
            if (n.Contains("hydro_aether_forge") || n.Contains("grand_emporium") || n.Contains("chamber_of_contracts") || n.Contains("quantum_bank_vault"))
            {
                AddCapsule(slotRoot, new Vector3(0f, sy * 0.46f, -sz * 0.05f), Mathf.Min(sx, sz) * 0.36f, sy * 0.92f);
                AddBox(slotRoot, new Vector3(-sx * 0.28f, sy * 0.26f, -sz * 0.10f), new Vector3(sx * 0.26f, sy * 0.52f, sz * 0.46f));
                AddBox(slotRoot, new Vector3( sx * 0.28f, sy * 0.26f, -sz * 0.10f), new Vector3(sx * 0.26f, sy * 0.52f, sz * 0.46f));
                return true;
            }

            // 3) Rotundas e domos redondos (Liceu Astral, Taverna, Espira Prismática, Fontes, Astrolábio, Esfera) -> Capsule circular fiel
            if (n.Contains("lyceum_rotunda") || n.Contains("tavern_salon") || n.Contains("prismatic_exchange_spire") ||
                n.Contains("district_crystal_fountain") || n.Contains("sovereign_astrolabe") || n.Contains("celestial_armillary"))
            {
                float r = Mathf.Min(sx, sz) * (n.Contains("fountain") ? 0.44f : 0.40f);
                AddCapsule(slotRoot, new Vector3(0f, sy * 0.45f, 0f), r, Mathf.Max(r * 2f, sy * 0.90f));
                return true;
            }

            // 4) Torres e casas estreitas (Noble Spire, Apothecary, Mansion) -> núcleo octogonal/cilíndrico + base compacta
            if (n.Contains("noble_spire") || n.Contains("cosmic_apothecary") || n.Contains("imperial_mansion"))
            {
                float r = Mathf.Min(sx, sz) * 0.34f;
                AddCapsule(slotRoot, new Vector3(0f, sy * 0.48f, 0f), r, sy * 0.96f);
                AddBox(slotRoot, new Vector3(0f, sy * 0.16f, -sz * 0.04f), new Vector3(sx * 0.66f, sy * 0.32f, sz * 0.60f));
                return true;
            }

            // 5) Naves espaciais estacionadas -> fuselagem alongada (Capsule em Z) + estabilizadores laterais
            if (spec.Category == AureaNexoAssetCategory.Ship)
            {
                var cap = slotRoot.AddComponent<CapsuleCollider>();
                cap.direction = 2; // Z axis
                cap.radius = Mathf.Max(0.8f, Mathf.Min(sx, sy) * 0.32f);
                cap.height = Mathf.Max(cap.radius * 2f, sz * 0.88f);
                cap.center = new Vector3(0f, sy * 0.48f, 0f);
                AddBox(slotRoot, new Vector3(0f, sy * 0.46f, -sz * 0.08f), new Vector3(sx * 0.86f, sy * 0.24f, sz * 0.36f));
                return true;
            }

            // 6) Veículos estacionados -> Capsule alongada em Z
            if (spec.Category == AureaNexoAssetCategory.Vehicle)
            {
                var cap = slotRoot.AddComponent<CapsuleCollider>();
                cap.direction = 2;
                cap.radius = Mathf.Max(0.5f, Mathf.Min(sx, sy) * 0.38f);
                cap.height = Mathf.Max(cap.radius * 2f, sz * 0.86f);
                cap.center = new Vector3(0f, sy * 0.46f, 0f);
                return false;
            }

            // 7) Pilares, postes, lanternas, sinalizadores, obeliscos, estátuas, holo-pilares e telescópios -> Capsule fina fiel
            if (n.Contains("pillar_corinthian") || n.Contains("street_lamp") || n.Contains("lantern_cage") ||
                n.Contains("signpost") || n.Contains("obelisk") || n.Contains("guardian_statue") ||
                n.Contains("holo_pillar") || n.Contains("telescope"))
            {
                float r = Mathf.Max(0.28f, Mathf.Min(sx, sz) * 0.34f);
                AddCapsule(slotRoot, new Vector3(0f, sy * 0.46f, 0f), r, Mathf.Max(r * 2f, sy * 0.92f));
                return false;
            }

            // 8) Demais caixas/muros/bancos/quiosques/jardineiras -> Box ajustado sem sobras
            if (n.Contains("market_stall"))
                AddBox(slotRoot, new Vector3(0f, sy * 0.32f, 0f), new Vector3(sx * 0.78f, sy * 0.64f, sz * 0.70f));
            else
                AddBox(slotRoot, new Vector3(0f, sy * 0.44f, 0f), new Vector3(sx * 0.78f, sy * 0.88f, sz * 0.78f));
            return false;
        }

        private static void AddBox(GameObject go, Vector3 center, Vector3 size)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = new Vector3(Mathf.Max(0.2f, size.x), Mathf.Max(0.2f, size.y), Mathf.Max(0.2f, size.z));
        }

        private static void AddCapsule(GameObject go, Vector3 center, float radius, float height)
        {
            var cap = go.AddComponent<CapsuleCollider>();
            cap.direction = 1; // Y axis
            cap.radius = Mathf.Max(0.2f, radius);
            cap.height = Mathf.Max(cap.radius * 2f, height);
            cap.center = center;
        }

        internal void AttachEntrancePortalVfx(GameObject slotRoot)
        {
            if (slotRoot == null) return;
            string modelHint = DetectDoorModelHint(slotRoot);
            DoorFrameAuraVfxController.Attach(slotRoot, modelHint);
        }

        private static string DetectDoorModelHint(GameObject slotRoot)
        {
            if (slotRoot == null) return null;
            string hint = MatchKnownDoorModel(slotRoot.name);
            if (hint != null) return hint;

            var transforms = slotRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                var tr = transforms[i];
                if (tr == null) continue;
                hint = MatchKnownDoorModel(tr.name);
                if (hint != null) return hint;
            }
            return null;
        }

        private static string MatchKnownDoorModel(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (name.IndexOf("door_stained_glass_arch", StringComparison.OrdinalIgnoreCase) >= 0)
                return "door_stained_glass_arch";
            if (name.IndexOf("door_gothic_arched_portal", StringComparison.OrdinalIgnoreCase) >= 0)
                return "door_gothic_arched_portal";
            if (name.IndexOf("door_imperial_double_gate", StringComparison.OrdinalIgnoreCase) >= 0)
                return "door_imperial_double_gate";
            if (name.IndexOf("door_cosmic_portal_arch", StringComparison.OrdinalIgnoreCase) >= 0)
                return "door_cosmic_portal_arch";
            return null;
        }

        private void NormalizeLoadedModel(GameObject inst, AureaNexoAssetSlotSpec spec)
        {
            BindAssetMaterials(inst, spec.AssetFileName);

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

            if (spec.AutoFitToExpectedBounds && b.size.y > 0.001f && spec.ExpectedSizeY > 0.1f)
            {
                float ratio = spec.ExpectedSizeY / b.size.y;
                inst.transform.localScale *= ratio;
                b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            }

            // Assenta pivô no chão para prédios/props/NPCs (não altera altitude de fauna aérea/aquática ou naves em órbita)
            bool airborne = spec.MotionKind == AureaNexoAmbientMotionKind.GlideSkyManta
                         || spec.MotionKind == AureaNexoAmbientMotionKind.SwimCanalKoi
                         || spec.MotionKind == AureaNexoAmbientMotionKind.CirclePrismOwl
                         || spec.MotionKind == AureaNexoAmbientMotionKind.HoverOrbitVehicle;
            if (!airborne)
            {
                float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
                float dy = parentY - b.min.y;
                if (Mathf.Abs(dy) > 0.005f && Mathf.Abs(dy) < 50f)
                    inst.transform.position += new Vector3(0f, dy, 0f);
            }
        }

        // ==================== PROXIES ARQUITETÔNICOS DE FALLBACK (USADOS APENAS SE ALGUM FBX FALTAR) ====================
        private GameObject BuildArchitecturalProxy(Transform parent, AureaNexoAssetSlotSpec spec)
        {
            var root = new GameObject($"PROXY_{spec.AssetFileName}");
            root.transform.SetParent(parent, false);

            float sx = Mathf.Max(0.4f, spec.ExpectedSizeX);
            float sy = Mathf.Max(0.4f, spec.ExpectedSizeY);
            float sz = Mathf.Max(0.4f, spec.ExpectedSizeZ);
            string n = (spec.AssetFileName ?? "").ToLowerInvariant();

            var stone = GetOrCreateMasterMaterial("imperial_stone");
            var gold = GetOrCreateMasterMaterial("gold_trim");
            var cyan = GetOrCreateMasterMaterial("cyan_crystal");
            var glass = GetOrCreateMasterMaterial("stained_glass");
            var dock = GetOrCreateMasterMaterial("dock_metal");

            if (n.Contains("door_"))
            {
                Prim(PrimitiveType.Cube, "FrameL", root.transform, new Vector3(-sx * 0.42f, sy * 0.5f, 0), new Vector3(0.9f, sy, sz), stone);
                Prim(PrimitiveType.Cube, "FrameR", root.transform, new Vector3(sx * 0.42f, sy * 0.5f, 0), new Vector3(0.9f, sy, sz), stone);
                Prim(PrimitiveType.Cube, "ArchTop", root.transform, new Vector3(0, sy * 0.92f, 0), new Vector3(sx, 0.9f, sz * 1.1f), gold);
                Prim(PrimitiveType.Cube, "PortalGlow", root.transform, new Vector3(0, sy * 0.48f, 0), new Vector3(sx * 0.72f, sy * 0.84f, 0.25f), cyan);
            }
            else if (n.Contains("citadel"))
            {
                Prim(PrimitiveType.Cylinder, "BaseTower", root.transform, new Vector3(0, sy * 0.22f, 0), new Vector3(sx * 0.85f, sy * 0.22f, sz * 0.85f), stone);
                Prim(PrimitiveType.Cylinder, "UpperHall", root.transform, new Vector3(0, sy * 0.48f, 0), new Vector3(sx * 0.56f, sy * 0.16f, sz * 0.56f), gold);
                Prim(PrimitiveType.Cylinder, "CrystalSpire", root.transform, new Vector3(0, sy * 0.78f, 0), new Vector3(sx * 0.22f, sy * 0.22f, sz * 0.22f), cyan);
            }
            else if (n.Contains("lyceum"))
            {
                Prim(PrimitiveType.Cylinder, "MacroRotunda", root.transform, new Vector3(0, sy * 0.26f, 0), new Vector3(sx * 0.92f, sy * 0.26f, sz * 0.92f), stone);
                Prim(PrimitiveType.Sphere, "MacroGlassDome", root.transform, new Vector3(0, sy * 0.56f, 0), new Vector3(sx * 0.84f, sy * 0.72f, sz * 0.84f), glass);
            }
            else if (n.Contains("astrolabe") || n.Contains("celestial_armillary"))
            {
                Material coreMat = n.Contains("celestial") ? glass : cyan;
                Prim(PrimitiveType.Sphere, "AstralCore", root.transform, new Vector3(0, sy * 0.50f, 0), Vector3.one * (sx * 0.34f), coreMat);
                Prim(PrimitiveType.Cylinder, "RingA", root.transform, new Vector3(0, sy * 0.50f, 0), new Vector3(sx * 0.88f, 0.18f, sx * 0.88f), gold, Quaternion.Euler(26f, 0f, 18f));
                Prim(PrimitiveType.Cylinder, "RingB", root.transform, new Vector3(0, sy * 0.50f, 0), new Vector3(sx * 0.74f, 0.16f, sx * 0.74f), gold, Quaternion.Euler(-48f, 35f, 12f));
            }
            else if (n.Contains("ship_") || n.Contains("frigate") || n.Contains("freighter") || n.Contains("vehicle_"))
            {
                Prim(PrimitiveType.Cube, "HullMain", root.transform, new Vector3(0, sy * 0.48f, 0), new Vector3(sx * 0.55f, sy * 0.50f, sz * 0.92f), dock);
                Prim(PrimitiveType.Cube, "HullGoldTrim", root.transform, new Vector3(0, sy * 0.66f, sz * 0.05f), new Vector3(sx * 0.60f, sy * 0.14f, sz * 0.68f), gold);
                Prim(PrimitiveType.Cylinder, "Thruster", root.transform, new Vector3(0f, sy * 0.44f, -sz * 0.46f), new Vector3(sx * 0.22f, sz * 0.07f, sx * 0.22f), cyan, Quaternion.Euler(90f, 0f, 0f));
            }
            else if (n.Contains("obelisk") || n.Contains("beacon"))
            {
                Prim(PrimitiveType.Cylinder, "Plinth", root.transform, new Vector3(0, sy * 0.16f, 0), new Vector3(sx * 0.72f, sy * 0.16f, sz * 0.72f), stone);
                Prim(PrimitiveType.Cube, "CrystalSpire", root.transform, new Vector3(0, sy * 0.62f, 0), new Vector3(sx * 0.38f, sy * 0.64f, sz * 0.38f), cyan, Quaternion.Euler(0f, 45f, 0f));
                Prim(PrimitiveType.Cylinder, "GoldRing", root.transform, new Vector3(0, sy * 0.42f, 0), new Vector3(sx * 0.82f, 0.35f, sz * 0.82f), gold);
            }
            else if (spec.Category == AureaNexoAssetCategory.Npc)
            {
                Prim(PrimitiveType.Capsule, "NpcBody", root.transform, new Vector3(0, sy * 0.44f, 0), new Vector3(0.54f, sy * 0.38f, 0.46f), stone);
                Prim(PrimitiveType.Cube, "NpcMantle", root.transform, new Vector3(0, sy * 0.58f, 0), new Vector3(0.68f, 0.24f, 0.52f), gold);
                Prim(PrimitiveType.Sphere, "NpcHead", root.transform, new Vector3(0, sy * 0.84f, 0), Vector3.one * 0.34f, gold);
            }
            else
            {
                Prim(PrimitiveType.Cube, "Body", root.transform, new Vector3(0, sy * 0.38f, 0), new Vector3(sx, sy * 0.76f, sz), stone);
                Prim(PrimitiveType.Cube, "RoofTrim", root.transform, new Vector3(0, sy * 0.86f, 0), new Vector3(sx * 0.88f, sy * 0.22f, sz * 0.92f), gold);
            }

            return root;
        }

        private static GameObject Prim(
            PrimitiveType type, string name, Transform parent,
            Vector3 localPos, Vector3 localScale, Material mat, Quaternion? localRot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                else UnityEngine.Object.DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }
            return go;
        }

        private void EnsureShader()
        {
            if (IsShaderValid(_litShader)) return;

            _litShader = FindValidShader("Universal Render Pipeline/Lit")
                      ?? FindValidShader("Standard")
                      ?? FindValidShader("Universal Render Pipeline/Unlit");
            if (_litShader == null && !_loggedMissingShader)
            {
                _loggedMissingShader = true;
                Debug.LogWarning("[AureaNexoAssetSlotLoader] Nenhum shader valido suportado encontrado (URP/Lit, Standard, URP/Unlit).");
            }
        }

        private static Shader FindValidShader(string shaderName)
        {
            var sh = Shader.Find(shaderName);
            return IsShaderValid(sh) ? sh : null;
        }

        private static bool IsShaderValid(Shader sh)
        {
            return sh != null
                && sh.isSupported
                && !string.Equals(sh.name, "Hidden/InternalErrorShader", StringComparison.Ordinal)
                && !sh.name.StartsWith("Hidden/InternalError", StringComparison.Ordinal);
        }

        private Material BuildUrpMat(
            string matName, string texKey, Color baseColor, float metallic, float smoothness,
            bool emissive, Color emColor, float emStrength)
        {
            EnsureShader();
            if (!IsShaderValid(_litShader)) return null;
            var mat = new Material(_litShader) { name = matName, enableInstancing = true };

            var albedo = !string.IsNullOrEmpty(texKey) ? Resources.Load<Texture2D>(AureaNexoWorldData.TextureRoot + texKey) : null;
            var normal = !string.IsNullOrEmpty(texKey) ? Resources.Load<Texture2D>(AureaNexoWorldData.TextureRoot + texKey + "_normal") : null;
            var emTex = (emissive && !string.IsNullOrEmpty(texKey)) ? Resources.Load<Texture2D>(AureaNexoWorldData.TextureRoot + texKey + "_emissive") : null;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                mat.mainTexture = albedo;
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.85f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (emissive && emStrength > 0.01f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emColor * emStrength);
                if (emTex != null && mat.HasProperty("_EmissionMap"))
                    mat.SetTexture("_EmissionMap", emTex);
            }

            return mat;
        }

        private static Color ParseColor(float[] arr, Color fallback)
        {
            if (arr == null || arr.Length < 3) return fallback;
            return new Color(arr[0], arr[1], arr[2], arr.Length > 3 ? arr[3] : 1f);
        }

        private static string CleanMatName(string name)
        {
            return string.IsNullOrEmpty(name) ? "" : name.Replace(" (Instance)", "").Trim();
        }

        private static string ExtractFileName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            int slash = path.LastIndexOf('/');
            return slash >= 0 ? path.Substring(slash + 1) : path;
        }
    }
}
