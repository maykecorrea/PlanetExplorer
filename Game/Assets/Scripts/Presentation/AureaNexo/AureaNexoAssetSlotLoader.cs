using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core.World;
using UnityEngine;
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
        private Vector3 _baseScale;

        private void Awake()
        {
            _angle = PhaseOffset;
            _baseScale = transform.localScale;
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
                    bobY = Mathf.Sin(t * 2.1f + PhaseOffset) * 0.24f;
                    rollDeg = -dir * 5.5f;
                    break;
                case AureaNexoAmbientMotionKind.GlideSkyManta:
                    radius = OrbitRadius + Mathf.Sin(_angle * 2f) * 8.5f;
                    bobY = Mathf.Sin(t * 0.85f + PhaseOffset) * 2.6f;
                    rollDeg = -dir * (12f + Mathf.Sin(t * 1.1f + PhaseOffset) * 6f);
                    pitchDeg = Mathf.Cos(t * 0.85f + PhaseOffset) * 7f;
                    // Sutil ondulação orgânica nas asas cristalinas
                    float wingFlex = 1f + Mathf.Sin(t * 2.4f + PhaseOffset) * 0.06f;
                    transform.localScale = new Vector3(_baseScale.x * wingFlex, _baseScale.y, _baseScale.z);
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

    /// <summary>Pulso suave de luz dourado-ciano nas entradas 3D [F] dos prédios funcionais.</summary>
    public sealed class AureaNexoEntrancePortalBeacon : MonoBehaviour
    {
        public Transform GlowRingTransform;
        public Light AccentLight;
        private float _phase;
        private float _baseIntensity;

        private void Awake()
        {
            _phase = (transform.position.x * 0.11f + transform.position.z * 0.19f);
            if (AccentLight != null) _baseIntensity = AccentLight.intensity;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.3f + _phase);
            if (GlowRingTransform != null)
            {
                float s = 0.96f + pulse * 0.08f;
                GlowRingTransform.localScale = new Vector3(s, 1f, s);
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

        public string BuildSummaryText()
        {
            var sb = new StringBuilder(512);
            sb.AppendLine($"Áurea-Nexo 3D Real: {CustomLoadedCount}/{Slots.Count} modelos reais carregados ({ProxyActiveCount} proxies).");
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
    /// - Vincula automaticamente todas as texturas PBR extraídas (_albedo, _normal, _emissive) e cores/metálico/emissão
    ///   dos 62 modelos 3D reais via <c>aurea_nexo_assets_materials.json</c> (com cache GPU instancing);
    /// - Anexa movimento vivo (Veículos Hover, Arraias-do-Éter, Carpas, Corujas) e auras de portal nas entradas [F].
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
        private bool _assetsManifestLoaded;
        private Shader _litShader;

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
            _matCache[key] = mat;
            _matCache[mat.name] = mat;
            return mat;
        }

        public void BindManifestMaterials(GameObject root, string manifestResourcePath)
        {
            if (root == null) return;
            EnsureShader();

            var manifestAsset = !string.IsNullOrEmpty(manifestResourcePath)
                ? Resources.Load<TextAsset>(manifestResourcePath)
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
                            if (it == null || string.IsNullOrEmpty(it.materialName)) continue;
                            if (_matCache.ContainsKey(it.materialName)) continue;

                            Color baseC = ParseColor(it.baseColor, Color.white);
                            Color emC = ParseColor(it.emissionColor, Color.black);
                            string texKey = ExtractFileName(it.albedo);
                            var mat = BuildUrpMat(it.materialName, texKey, baseC, it.metallic, it.smoothness, it.emissionStrength > 0.01f, emC, it.emissionStrength);
                            _matCache[it.materialName] = mat;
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

        private Material GetOrBuildAssetMaterial(MatManifestEntry it)
        {
            string key = !string.IsNullOrEmpty(it.materialName) ? it.materialName : $"{it.assetName}_mat";
            if (_assetMatCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            EnsureShader();
            var mat = new Material(_litShader) { name = key, enableInstancing = true };

            var albedo = !string.IsNullOrEmpty(it.albedo) ? Resources.Load<Texture2D>(it.albedo) : null;
            var normal = !string.IsNullOrEmpty(it.normal) ? Resources.Load<Texture2D>(it.normal) : null;
            var emTex = !string.IsNullOrEmpty(it.emissive) ? Resources.Load<Texture2D>(it.emissive) : null;

            // Se possui textura albedo real, usa branco puro para não escurecer o mapa difuso!
            Color rawBase = ParseColor(it.baseColor, new Color(0.85f, 0.85f, 0.88f, 1f));
            bool isEmissiveSlot = it.emissionStrength > 0.02f;
            float fallbackBumpScale = 0.85f;
            if (albedo == null)
            {
                if (isEmissiveSlot)
                {
                    albedo = Resources.Load<Texture2D>("Textures/AureaNexo/tex_energy_crystal_cyan_veins");
                    if (normal == null) normal = Resources.Load<Texture2D>("Textures/AureaNexo/tex_energy_crystal_cyan_veins_normal");
                    if (emTex == null) emTex = Resources.Load<Texture2D>("Textures/AureaNexo/tex_energy_crystal_cyan_veins_emissive") ?? albedo;
                }
                else if (rawBase.r > 0.24f && rawBase.r > rawBase.b * 1.35f)
                {
                    albedo = Resources.Load<Texture2D>("Textures/AureaNexo/tex_trim_antique_gold_filigree");
                    if (normal == null) normal = Resources.Load<Texture2D>("Textures/AureaNexo/tex_trim_antique_gold_filigree_normal");
                    fallbackBumpScale = 0.95f;
                }
                else if (it.metallic >= 0.4f)
                {
                    albedo = Resources.Load<Texture2D>("Textures/AureaNexo/tex_floor_dock_heavy_metal");
                    if (normal == null) normal = Resources.Load<Texture2D>("Textures/AureaNexo/tex_floor_dock_heavy_metal_normal");
                    fallbackBumpScale = 0.90f;
                }
                else
                {
                    albedo = Resources.Load<Texture2D>("Textures/AureaNexo/tex_wall_dark_imperial_stone");
                    if (normal == null) normal = Resources.Load<Texture2D>("Textures/AureaNexo/tex_wall_dark_imperial_stone_normal");
                    fallbackBumpScale = 1.05f;
                }
            }

            Color baseC;
            if (albedo != null && !string.IsNullOrEmpty(it.albedo))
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
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", fallbackBumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Clamp01(it.metallic));
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp(it.smoothness, 0.08f, 0.92f));

            if (isEmissiveSlot && mat.HasProperty("_EmissionColor"))
            {
                Color emC = !string.IsNullOrEmpty(it.emissive)
                    ? Color.white
                    : ParseColor(it.emissionColor, rawBase);
                if (emC.maxColorComponent < 0.05f) emC = new Color(0.15f, 0.85f, 1f);
                mat.EnableKeyword("_EMISSION");
                float maxStr = emTex != null && string.IsNullOrEmpty(it.emissive) ? 1.55f : 2.4f;
                mat.SetColor("_EmissionColor", emC * Mathf.Min(maxStr, it.emissionStrength));
                if (emTex != null && mat.HasProperty("_EmissionMap"))
                    mat.SetTexture("_EmissionMap", emTex);
            }

            _assetMatCache[key] = mat;
            return mat;
        }

        /// <summary>
        /// Aplica os materiais PBR URP oficiais de <c>aurea_nexo_assets_materials.json</c> (albedo, normal,
        /// emissive, metallic/smoothness) em qualquer modelo de Áurea-Nexo instanciado em outra cena.
        /// </summary>
        public bool ApplyAssetMaterials(GameObject inst, string assetFileName)
        {
            if (inst == null || string.IsNullOrEmpty(assetFileName)) return false;
            EnsureAssetsManifestLoaded();
            if (!_assetEntries.TryGetValue(assetFileName, out var entries) || entries.Count == 0)
                return false;
            BindAssetMaterials(inst, assetFileName);
            return true;
        }

        private void BindAssetMaterials(GameObject inst, string assetFileName)
        {
            if (inst == null || string.IsNullOrEmpty(assetFileName)) return;
            EnsureAssetsManifestLoaded();
            if (!_assetEntries.TryGetValue(assetFileName, out var entries) || entries.Count == 0)
                return;

            var byMatName = new Dictionary<string, MatManifestEntry>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (!string.IsNullOrEmpty(e.materialName)) byMatName[e.materialName] = e;
                if (!string.IsNullOrEmpty(e.originalName)) byMatName[e.originalName] = e;
            }

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;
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
                            if (dot > 0) byMatName.TryGetValue(clean.Substring(0, dot), out match);
                        }
                    }
                    if (match == null && i < entries.Count)
                        match = entries[i];
                    if (match == null)
                        match = entries[0];

                    shared[i] = GetOrBuildAssetMaterial(match);
                    changed = true;
                }
                if (changed)
                {
                    r.sharedMaterials = shared;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                }
            }
        }

        public AureaNexoAssetLoadReport PopulateSlots(
            Transform parent,
            IReadOnlyList<AureaNexoAssetSlotSpec> slots,
            bool addColliders = true)
        {
            var report = new AureaNexoAssetLoadReport();
            if (parent == null || slots == null) return report;

            for (int i = 0; i < slots.Count; i++)
            {
                var spec = slots[i];
                if (spec == null) continue;

                var slotRoot = new GameObject($"Slot_{spec.SlotId}");
                slotRoot.transform.SetParent(parent, false);
                slotRoot.transform.localPosition = new Vector3(spec.PosX, spec.PosY, spec.PosZ);
                slotRoot.transform.localRotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);
                slotRoot.transform.localScale = Vector3.one * Mathf.Max(0.05f, spec.Scale);

                var customPrefab = Resources.Load<GameObject>(spec.ResourcePath)
                                ?? Resources.Load<GameObject>(spec.FlatFallbackResourcePath);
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
                }

                // 3) Aura de portal luminosa nas Entradas 3D [F] dos prédios funcionais
                if (spec.MotionKind == AureaNexoAmbientMotionKind.EntrancePortalBeacon)
                {
                    AttachEntrancePortalVfx(slotRoot);
                }

                // 4) Colisor sólido para prédios e props estáticos
                if (addColliders && spec.SolidCollider && slotRoot.GetComponentInChildren<Collider>(true) == null)
                {
                    var box = slotRoot.AddComponent<BoxCollider>();
                    box.size = new Vector3(
                        Mathf.Max(0.5f, spec.ExpectedSizeX * 0.78f),
                        Mathf.Max(0.8f, spec.ExpectedSizeY * 0.88f),
                        Mathf.Max(0.5f, spec.ExpectedSizeZ * 0.78f));
                    box.center = new Vector3(0f, box.size.y * 0.5f, 0f);
                }

                report.Slots.Add(new AureaNexoPopulatedSlot
                {
                    Spec = spec,
                    RootObject = slotRoot,
                    IsCustomModelLoaded = loadedCustom
                });
            }

            return report;
        }

        private void AttachEntrancePortalVfx(GameObject slotRoot)
        {
            var cyan = GetOrCreateMasterMaterial("cyan_crystal");
            var gold = GetOrCreateMasterMaterial("gold_trim");

            var ring = Prim(PrimitiveType.Cylinder, "PortalThresholdRing", slotRoot.transform,
                new Vector3(0f, 0.06f, 0.65f), new Vector3(3.6f, 0.03f, 3.6f), cyan);
            Prim(PrimitiveType.Cylinder, "PortalGoldRim", slotRoot.transform,
                new Vector3(0f, 0.04f, 0.65f), new Vector3(4.1f, 0.025f, 4.1f), gold);

            var lightGo = new GameObject("PortalSoftBeaconLight");
            lightGo.transform.SetParent(slotRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.8f, 1.1f);
            var lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(0.32f, 0.90f, 1.00f);
            lt.range = 10f;
            lt.intensity = 1.6f;
            lt.shadows = LightShadows.None;

            var beacon = slotRoot.AddComponent<AureaNexoEntrancePortalBeacon>();
            beacon.GlowRingTransform = ring.transform;
            beacon.AccentLight = lt;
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
            if (_litShader == null)
                _litShader = Shader.Find("Universal Render Pipeline/Lit")
                          ?? Shader.Find("Standard")
                          ?? Shader.Find("Universal Render Pipeline/Unlit");
        }

        private Material BuildUrpMat(
            string matName, string texKey, Color baseColor, float metallic, float smoothness,
            bool emissive, Color emColor, float emStrength)
        {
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
