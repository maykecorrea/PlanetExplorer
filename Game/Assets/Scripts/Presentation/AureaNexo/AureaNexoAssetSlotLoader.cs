using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.AureaNexo
{
    /// <summary>Rotação suave para Astrolábio, Esfera Celeste, Obeliscos e Faróis Astrais (funciona em proxies e modelos 3D finais).</summary>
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
            sb.AppendLine($"Áurea-Nexo Drop-In 3D: {CustomLoadedCount}/{Slots.Count} modelos reais carregados ({ProxyActiveCount} slots prontos aguardando 3D).");
            var uniqueMissing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Slots.Count; i++)
            {
                if (!Slots[i].IsCustomModelLoaded)
                    uniqueMissing.Add($"{Slots[i].Spec.ResourcePath} ({Slots[i].Spec.ExpectedSizeX:0.#}×{Slots[i].Spec.ExpectedSizeY:0.#}×{Slots[i].Spec.ExpectedSizeZ:0.#}m)");
            }
            foreach (string m in uniqueMissing)
                sb.AppendLine("  • [Aguardando 3D] " + m);
            return sb.ToString();
        }
    }

    /// <summary>
    /// Motor Plug-and-Play de Carregamento 3D e Materiais PBR URP de <b>Áurea-Nexo</b>.
    /// - Vincula automaticamente as 6 texturas mestras PBR (<c>Resources/Textures/AureaNexo/</c>) nos FBXs base;
    /// - Para cada slot de Prédio, Nave, Tecnologia, NPC, Prop ou Macro Orbital:
    ///   carrega o <c>.fbx</c>/<c>.glb</c> real do usuário se existir em <c>Resources/Models/AureaNexo/{SubFolder}/{AssetFileName}</c>
    ///   (ou fallback na raiz <c>Models/AureaNexo/{AssetFileName}</c>);
    /// - Caso o modelo ainda não exista, cria um proxy arquitetônico obsidiana/ouro/ciano com a Bounding Box exata,
    ///   garantindo visual 3D imediato e 100% conformidade com <see cref="InteractableVisualGuard"/>.
    /// </summary>
    public sealed class AureaNexoAssetSlotLoader
    {
        [Serializable]
        private sealed class MatManifestEntry
        {
            public string name;
            public string materialName;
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
            public int materialCount;
            public MatManifestEntry[] items;
        }

        private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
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

                            Color baseC = (it.baseColor != null && it.baseColor.Length >= 3)
                                ? new Color(it.baseColor[0], it.baseColor[1], it.baseColor[2], it.baseColor.Length > 3 ? it.baseColor[3] : 1f)
                                : Color.white;
                            Color emC = (it.emissionColor != null && it.emissionColor.Length >= 3)
                                ? new Color(it.emissionColor[0], it.emissionColor[1], it.emissionColor[2], 1f)
                                : Color.black;
                            string texKey = ExtractFileName(it.albedo);
                            var mat = BuildUrpMat(it.materialName, texKey, baseC, it.metallic, it.smoothness, it.emissionStrength > 0.01f, emC, it.emissionStrength);
                            _matCache[it.materialName] = mat;
                        }
                    }
                }
                catch { /* fallback para materiais mestres */ }
            }

            // Garante todos os 6 materiais mestres carregados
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
                    string clean = shared[i].name.Replace(" (Instance)", "").Trim();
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
                    loadedCustom = true;
                    report.CustomLoadedCount++;
                }
                else
                {
                    visualRoot = BuildArchitecturalProxy(slotRoot.transform, spec);
                    report.ProxyActiveCount++;
                }

                if (Mathf.Abs(spec.AmbientSpinDegPerSec) > 0.05f && visualRoot != null)
                {
                    var sp = visualRoot.AddComponent<AureaNexoAmbientSpinner>();
                    sp.DegreesPerSecond = spec.AmbientSpinDegPerSec;
                    sp.BobVertically = spec.AssetFileName.IndexOf("obelisk", StringComparison.OrdinalIgnoreCase) >= 0
                                    || spec.AssetFileName.IndexOf("sphere", StringComparison.OrdinalIgnoreCase) >= 0;
                }

                if (addColliders && spec.SolidCollider && slotRoot.GetComponentInChildren<Collider>(true) == null)
                {
                    var box = slotRoot.AddComponent<BoxCollider>();
                    box.size = new Vector3(
                        Mathf.Max(0.5f, spec.ExpectedSizeX * 0.85f),
                        Mathf.Max(0.8f, spec.ExpectedSizeY * 0.90f),
                        Mathf.Max(0.5f, spec.ExpectedSizeZ * 0.85f));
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

        private void NormalizeLoadedModel(GameObject inst, AureaNexoAssetSlotSpec spec)
        {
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

            // Garante pivô assentado exatamente na base (minY = slotRoot.y)
            float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
            float dy = parentY - b.min.y;
            if (Mathf.Abs(dy) > 0.005f && Mathf.Abs(dy) < 50f)
                inst.transform.position += new Vector3(0f, dy, 0f);
        }

        // ==================== PROXIES ARQUITETÔNICOS AAA (SUBSTITUÍDOS AUTOMATICAMENTE PELOS 3D REAIS) ====================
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

            if (n.Contains("citadel"))
            {
                Prim(PrimitiveType.Cylinder, "BaseTower", root.transform, new Vector3(0, sy * 0.22f, 0), new Vector3(sx * 0.85f, sy * 0.22f, sz * 0.85f), stone);
                Prim(PrimitiveType.Cylinder, "UpperHall", root.transform, new Vector3(0, sy * 0.48f, 0), new Vector3(sx * 0.56f, sy * 0.16f, sz * 0.56f), gold);
                Prim(PrimitiveType.Cylinder, "CrystalSpire", root.transform, new Vector3(0, sy * 0.78f, 0), new Vector3(sx * 0.22f, sy * 0.22f, sz * 0.22f), cyan);
            }
            else if (n.Contains("lyceum_rotunda_dome") || (n.Contains("lyceum") && spec.Category == AureaNexoAssetCategory.Building))
            {
                // Rotunda aberta por dentro com 8 colunas góticas + cúpula elevada de vitral cósmico (caminhável!)
                float rad = sx * 0.46f;
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI * 0.25f;
                    Prim(PrimitiveType.Cylinder, $"Col_{k}", root.transform,
                        new Vector3(Mathf.Cos(a) * rad, sy * 0.34f, Mathf.Sin(a) * rad),
                        new Vector3(2.2f, sy * 0.34f, 2.2f), stone);
                    Prim(PrimitiveType.Cylinder, $"Cap_{k}", root.transform,
                        new Vector3(Mathf.Cos(a) * rad, sy * 0.68f, Mathf.Sin(a) * rad),
                        new Vector3(2.8f, 0.9f, 2.8f), gold);
                }
                Prim(PrimitiveType.Sphere, "CosmicGlassDome", root.transform,
                    new Vector3(0, sy * 0.76f, 0), new Vector3(sx * 0.92f, sy * 0.46f, sz * 0.92f), glass);
            }
            else if (n.Contains("lyceum"))
            {
                Prim(PrimitiveType.Cylinder, "MacroRotunda", root.transform, new Vector3(0, sy * 0.26f, 0), new Vector3(sx * 0.92f, sy * 0.26f, sz * 0.92f), stone);
                Prim(PrimitiveType.Sphere, "MacroGlassDome", root.transform, new Vector3(0, sy * 0.56f, 0), new Vector3(sx * 0.84f, sy * 0.72f, sz * 0.84f), glass);
            }
            else if (n.Contains("gateway_arch"))
            {
                float halfSpan = sx * 0.40f;
                Prim(PrimitiveType.Cube, "PillarL", root.transform, new Vector3(-halfSpan, sy * 0.44f, 0), new Vector3(2.8f, sy * 0.88f, sz), stone);
                Prim(PrimitiveType.Cube, "PillarR", root.transform, new Vector3(halfSpan, sy * 0.44f, 0), new Vector3(2.8f, sy * 0.88f, sz), stone);
                Prim(PrimitiveType.Cube, "ArchCrown", root.transform, new Vector3(0, sy * 0.90f, 0), new Vector3(sx, sy * 0.18f, sz * 1.1f), gold);
                Prim(PrimitiveType.Cube, "ArchGem", root.transform, new Vector3(0, sy * 0.90f, 0), new Vector3(2.2f, 2.2f, sz * 1.25f), cyan);
            }
            else if (n.Contains("astrolabe") || n.Contains("celestial_armillary"))
            {
                Material coreMat = n.Contains("celestial") ? glass : cyan;
                Prim(PrimitiveType.Sphere, "AstralCore", root.transform, new Vector3(0, sy * 0.50f, 0), Vector3.one * (sx * 0.34f), coreMat);
                Prim(PrimitiveType.Cylinder, "RingA", root.transform, new Vector3(0, sy * 0.50f, 0), new Vector3(sx * 0.88f, 0.18f, sx * 0.88f), gold, Quaternion.Euler(26f, 0f, 18f));
                Prim(PrimitiveType.Cylinder, "RingB", root.transform, new Vector3(0, sy * 0.50f, 0), new Vector3(sx * 0.74f, 0.16f, sx * 0.74f), gold, Quaternion.Euler(-48f, 35f, 12f));
                Prim(PrimitiveType.Cylinder, "RingC", root.transform, new Vector3(0, sy * 0.50f, 0), new Vector3(sx * 0.60f, 0.14f, sx * 0.60f), cyan, Quaternion.Euler(64f, -20f, 40f));
            }
            else if (n.Contains("ship_") || n.Contains("frigate") || n.Contains("freighter"))
            {
                Prim(PrimitiveType.Cube, "HullMain", root.transform, new Vector3(0, sy * 0.48f, 0), new Vector3(sx * 0.55f, sy * 0.50f, sz * 0.92f), dock);
                Prim(PrimitiveType.Cube, "HullGoldTrim", root.transform, new Vector3(0, sy * 0.66f, sz * 0.05f), new Vector3(sx * 0.60f, sy * 0.14f, sz * 0.68f), gold);
                Prim(PrimitiveType.Cube, "Wings", root.transform, new Vector3(0, sy * 0.42f, -sz * 0.14f), new Vector3(sx * 0.98f, sy * 0.18f, sz * 0.34f), dock);
                Prim(PrimitiveType.Cylinder, "ThrusterL", root.transform, new Vector3(-sx * 0.24f, sy * 0.44f, -sz * 0.46f), new Vector3(sx * 0.18f, sz * 0.07f, sx * 0.18f), cyan, Quaternion.Euler(90f, 0f, 0f));
                Prim(PrimitiveType.Cylinder, "ThrusterR", root.transform, new Vector3(sx * 0.24f, sy * 0.44f, -sz * 0.46f), new Vector3(sx * 0.18f, sz * 0.07f, sx * 0.18f), cyan, Quaternion.Euler(90f, 0f, 0f));
            }
            else if (n.Contains("obelisk") || n.Contains("beacon"))
            {
                Prim(PrimitiveType.Cylinder, "Plinth", root.transform, new Vector3(0, sy * 0.16f, 0), new Vector3(sx * 0.72f, sy * 0.16f, sz * 0.72f), stone);
                Prim(PrimitiveType.Cube, "CrystalSpire", root.transform, new Vector3(0, sy * 0.62f, 0), new Vector3(sx * 0.38f, sy * 0.64f, sz * 0.38f), cyan, Quaternion.Euler(0f, 45f, 0f));
                Prim(PrimitiveType.Cylinder, "GoldRing", root.transform, new Vector3(0, sy * 0.42f, 0), new Vector3(sx * 0.82f, 0.35f, sz * 0.82f), gold);
            }
            else if (n.Contains("holo_pillar"))
            {
                Prim(PrimitiveType.Cylinder, "Pedestal", root.transform, new Vector3(0, sy * 0.14f, 0), new Vector3(sx * 0.90f, sy * 0.14f, sz * 0.90f), gold);
                Prim(PrimitiveType.Cube, "HoloCore", root.transform, new Vector3(0, sy * 0.56f, 0), new Vector3(sx * 0.55f, sy * 0.66f, sz * 0.55f), cyan);
            }
            else if (n.Contains("telescope"))
            {
                Prim(PrimitiveType.Cylinder, "Tripod", root.transform, new Vector3(0, sy * 0.30f, 0), new Vector3(sx * 0.42f, sy * 0.30f, sx * 0.42f), stone);
                Prim(PrimitiveType.Cylinder, "Tube", root.transform, new Vector3(0, sy * 0.68f, 0), new Vector3(0.55f, sz * 0.45f, 0.55f), gold, Quaternion.Euler(65f, 0f, 0f));
                Prim(PrimitiveType.Sphere, "Lens", root.transform, new Vector3(0, sy * 0.85f, sz * 0.34f), Vector3.one * 0.62f, cyan);
            }
            else if (spec.Category == AureaNexoAssetCategory.Npc)
            {
                // Proxy digno de NPC (manto imperial + cabeça + halo dourado) — pronto para trocar pelo FBX real!
                Prim(PrimitiveType.Capsule, "NpcBody", root.transform, new Vector3(0, sy * 0.44f, 0), new Vector3(0.54f, sy * 0.38f, 0.46f), stone);
                Prim(PrimitiveType.Cube, "NpcMantle", root.transform, new Vector3(0, sy * 0.58f, 0), new Vector3(0.68f, 0.24f, 0.52f), gold);
                Prim(PrimitiveType.Sphere, "NpcHead", root.transform, new Vector3(0, sy * 0.84f, 0), Vector3.one * 0.34f, gold);
                Prim(PrimitiveType.Cylinder, "NpcMarkerBase", root.transform, new Vector3(0, 0.04f, 0), new Vector3(1.1f, 0.03f, 1.1f), cyan);
            }
            else if (n.Contains("market_stall"))
            {
                Prim(PrimitiveType.Cube, "Counter", root.transform, new Vector3(0, 0.55f, 0), new Vector3(sx * 0.90f, 1.1f, sz * 0.55f), stone);
                Prim(PrimitiveType.Cube, "Canopy", root.transform, new Vector3(0, sy * 0.85f, 0), new Vector3(sx, 0.32f, sz), gold, Quaternion.Euler(8f, 0f, 0f));
            }
            else if (n.Contains("lamp"))
            {
                Prim(PrimitiveType.Cylinder, "Post", root.transform, new Vector3(0, sy * 0.46f, 0), new Vector3(0.24f, sy * 0.46f, 0.24f), gold);
                Prim(PrimitiveType.Sphere, "Lantern", root.transform, new Vector3(0, sy * 0.92f, 0), Vector3.one * 0.55f, cyan);
            }
            else if (n.Contains("container"))
            {
                Prim(PrimitiveType.Cube, "Frame", root.transform, new Vector3(0, sy * 0.50f, 0), new Vector3(sx, sy, sz), dock);
                Prim(PrimitiveType.Cube, "CrystalCore", root.transform, new Vector3(0, sy * 0.50f, 0), new Vector3(sx * 0.72f, sy * 0.68f, sz * 1.04f), cyan);
            }
            else
            {
                // Prédio / Pavilhão genérico imperial obsidiana + teto dourado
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
            var mat = new Material(_litShader) { name = matName };
            mat.enableInstancing = true;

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

        private static string ExtractFileName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            int slash = path.LastIndexOf('/');
            return slash >= 0 ? path.Substring(slash + 1) : path;
        }
    }
}
