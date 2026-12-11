using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Item 8 (Fase 2) — Espalhamento regrado e não-uniforme de props em Khar-Dûn Cenário A:
    /// - Clusters determinísticos de 3 a 7 peças (alvo ~425 peças, sempre entre 350 e 500)
    /// - Denso nas laterais rochosas e rigorosamente limpo no eixo central da trilha / arenas / sockets
    /// - Escala variando de 0,7× a 2,5× (âncora maior + satélites menores) com inclinação orgânica
    /// - `prop_stalagmite_a` restrito EXCLUSIVAMENTE à vizinhança da caverna.
    /// Renderização por GPU Instancing (`Graphics.RenderMeshInstanced`) em chunks de 24 m com culling
    /// de frustum/distância e materiais URP/Lit PBR texturizados (zero 425 GameObjects/shadow-storm).
    /// </summary>
    public sealed partial class KharDunZoneAPhase2StoryDresser
    {
        public const int MinScatteredPropCount = 350;
        public const int MaxScatteredPropCount = 500;
        private const int TargetScatteredPropCount = 425;
        private const float PropChunkSize = 24f;
        private const float PropDrawDistanceNormal = 72f;
        private const float PropDrawDistanceLowSpec = 46f;

        private readonly struct PropCatalogEntry
        {
            public readonly string AssetKey;
            public readonly string ResourcePath;
            public readonly float BaseHeight;

            public PropCatalogEntry(string key, string path, float baseHeight)
            {
                AssetKey = key;
                ResourcePath = path;
                BaseHeight = baseHeight;
            }
        }

        private sealed class PropMeshPart
        {
            public Mesh Mesh;
            public int SubMeshIndex;
            public Matrix4x4 LocalMatrix;
            public Material Material;
        }

        private sealed class PropAssetTemplate
        {
            public float NormScale;
            public float MinLocalY;
            public readonly List<PropMeshPart> Parts = new List<PropMeshPart>(2);
        }

        private sealed class PropInstancedChunk
        {
            public Bounds Bounds;
            public Matrix4x4[] Matrices;
        }

        private sealed class PropInstancedBatch
        {
            public Mesh Mesh;
            public int SubMeshIndex;
            public Material Material;
            public readonly List<PropInstancedChunk> Chunks = new List<PropInstancedChunk>();
        }

        private readonly List<PropInstancedBatch> _propBatches = new List<PropInstancedBatch>();
        private readonly List<Material> _ownedPropMaterials = new List<Material>();
        private readonly Dictionary<string, Material> _propMaterialCache = new Dictionary<string, Material>(StringComparer.Ordinal);
        private readonly Plane[] _frustumPlanes = new Plane[6];

        private static readonly PropCatalogEntry[] DesertLateralPool =
        {
            new PropCatalogEntry("prop_basalt_boulder", "Models/Stage01Props/prop_basalt_boulder", 1.35f),
            new PropCatalogEntry("prop_rock_cluster", "Models/KharDun/prop_rock_cluster", 1.45f),
            new PropCatalogEntry("prop_basalt_columns", "Models/KharDun/prop_basalt_columns", 2.25f),
            new PropCatalogEntry("prop_sword_rock_a", "Models/KharDun/prop_sword_rock_a", 1.85f),
            new PropCatalogEntry("prop_sword_rock_b", "Models/KharDun/prop_sword_rock_b", 1.75f),
            new PropCatalogEntry("prop_tree_ancient_dead", "Models/Stage01Props/prop_tree_ancient_dead", 2.90f),
            new PropCatalogEntry("prop_orange_crystal_01", "Models/Stage01Props/prop_orange_crystal_01", 1.15f),
            new PropCatalogEntry("prop_orange_crystal_03", "Models/Stage01Props/prop_orange_crystal_03", 1.25f)
        };

        private static readonly PropCatalogEntry[] CaveNeighborPool =
        {
            new PropCatalogEntry("prop_stalagmite_a", "Models/KharDun/prop_stalagmite_a", 2.40f),
            new PropCatalogEntry("prop_stalagmite_b", "Models/KharDun/prop_stalagmite_b", 2.10f),
            new PropCatalogEntry("prop_basalt_columns", "Models/KharDun/prop_basalt_columns", 2.45f),
            new PropCatalogEntry("prop_crystal_cluster", "Models/KharDun/prop_crystal_cluster", 1.55f),
            new PropCatalogEntry("prop_rock_cluster", "Models/KharDun/prop_rock_cluster", 1.50f)
        };

        private static readonly Dictionary<string, float> PropBaseHeights = BuildBaseHeightLookup();

        private static Dictionary<string, float> BuildBaseHeightLookup()
        {
            var d = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                ["wreckage_debris_03"] = 0.95f,
                ["wreckage_debris_04"] = 2.20f,
                ["camp_supplies_khardun"] = 1.25f,
                ["prop_crystal_cluster"] = 1.55f,
                ["vm_serpent_skull"] = 1.35f
            };
            foreach (var e in DesertLateralPool) d[e.AssetKey] = e.BaseHeight;
            foreach (var e in CaveNeighborPool) d[e.AssetKey] = e.BaseHeight;
            return d;
        }

        private static void PlanClusteredProps(KharDunCenarioAGridData grid, KharDunZoneAHeightField hf, ZoneAPhase2LayoutPlan plan)
        {
            var edgeCandidates = new List<Vector2>(512);
            var caveCandidates = new List<Vector2>(96);

            const float step = 4.2f;
            for (float x = 4f; x < hf.Wm - 4f; x += step)
            {
                for (float z = 4f; z < hf.Hm - 4f; z += step)
                {
                    if (KharDunZoneAHeightField.InHillRect(x, z)) continue;

                    float sd = hf.SignedDistAt(x, z);
                    if (sd < -1.15f || sd > 9.2f) continue;

                    if (IsNearAnySocket(grid, x, z, 4.6f)) continue;
                    if (IsNearAnyArenaCenter(grid, x, z, 0.8f)) continue;

                    var p = new Vector2(x, z);
                    if (Vector2.Distance(p, plan.CaveXZ) <= CaveStalagmiteMaxRadiusMeters - 4.5f)
                        caveCandidates.Add(p);
                    else
                        edgeCandidates.Add(p);
                }
            }

            var rng = new System.Random(Seed + 303);
            ShuffleDeterministic(edgeCandidates, rng);
            ShuffleDeterministic(caveCandidates, rng);

            var placedClusterCenters = new List<Vector2>(110);
            int clusterId = 0;

            PlaceClustersFromPool(
                grid, hf, plan, caveCandidates, placedClusterCenters, rng,
                ref clusterId, maxClusters: 14, isCaveZone: true, minCenterSpacing: 6.2f);

            PlaceClustersFromPool(
                grid, hf, plan, edgeCandidates, placedClusterCenters, rng,
                ref clusterId, maxClusters: 95, isCaveZone: false, minCenterSpacing: 7.4f);
        }

        private static void PlaceClustersFromPool(
            KharDunCenarioAGridData grid,
            KharDunZoneAHeightField hf,
            ZoneAPhase2LayoutPlan plan,
            List<Vector2> candidates,
            List<Vector2> placedCenters,
            System.Random rng,
            ref int clusterId,
            int maxClusters,
            bool isCaveZone,
            float minCenterSpacing)
        {
            float minSpacingSq = minCenterSpacing * minCenterSpacing;
            int created = 0;

            for (int c = 0; c < candidates.Count && created < maxClusters; c++)
            {
                if (plan.ScatteredProps.Count >= TargetScatteredPropCount) break;

                Vector2 center = candidates[c];
                bool tooClose = false;
                for (int k = 0; k < placedCenters.Count; k++)
                {
                    if ((placedCenters[k] - center).sqrMagnitude < minSpacingSq) { tooClose = true; break; }
                }
                if (tooClose) continue;

                int remainingBudget = MaxScatteredPropCount - plan.ScatteredProps.Count;
                if (remainingBudget < 3) break;

                int desiredSize = 3 + rng.Next(5); // 3..7 peças por cluster
                desiredSize = Mathf.Min(desiredSize, remainingBudget);
                if (desiredSize < 3) break;

                var members = new List<ZoneAPropPlacementSpec>(desiredSize);
                var pool = isCaveZone ? CaveNeighborPool : DesertLateralPool;

                for (int m = 0; m < desiredSize; m++)
                {
                    bool isAnchor = (m == 0);
                    Vector2 posXZ;
                    if (isAnchor)
                    {
                        posXZ = center;
                    }
                    else
                    {
                        float angle = (m / (float)(desiredSize - 1)) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.7f;
                        float radius = 1.45f + (float)rng.NextDouble() * 3.15f;
                        posXZ = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
                    }

                    if (KharDunZoneAHeightField.InHillRect(posXZ.x, posXZ.y)) continue;
                    float sd = hf.SignedDistAt(posXZ.x, posXZ.y);
                    if (sd < -1.4f) continue;
                    if (IsNearAnySocket(grid, posXZ.x, posXZ.y, 4.0f)) continue;

                    PropCatalogEntry entry = pool[rng.Next(pool.Length)];
                    if (string.Equals(entry.AssetKey, "prop_stalagmite_a", StringComparison.Ordinal) &&
                        Vector2.Distance(posXZ, plan.CaveXZ) > CaveStalagmiteMaxRadiusMeters)
                    {
                        entry = DesertLateralPool[0];
                    }
                    // Nunca espalha cristais (laranja ou ciano) ao redor da Nave Acidentada
                    if (entry.AssetKey.IndexOf("crystal", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        Vector2.Distance(posXZ, plan.ShipXZ) <= ShipCrystalExclusionRadiusMeters)
                    {
                        entry = DesertLateralPool[m % 2]; // prop_basalt_boulder / prop_rock_cluster
                    }

                    float scale = isAnchor
                        ? (1.50f + (float)rng.NextDouble() * 1.00f)
                        : (0.70f + (float)rng.NextDouble() * 1.05f);
                    scale = Mathf.Clamp(scale, 0.70f, 2.50f);

                    float yaw = (float)(rng.NextDouble() * 360.0);
                    float tiltX = ((float)rng.NextDouble() - 0.5f) * 26f;
                    float tiltZ = ((float)rng.NextDouble() - 0.5f) * 26f;
                    float y = hf.HeightAt(posXZ.x, posXZ.y) - 0.08f;

                    members.Add(new ZoneAPropPlacementSpec(
                        entry.ResourcePath,
                        entry.AssetKey,
                        clusterId,
                        new Vector3(posXZ.x, y, posXZ.y),
                        yaw,
                        scale,
                        tiltX,
                        tiltZ));
                }

                if (members.Count >= 3 && members.Count <= 7)
                {
                    placedCenters.Add(center);
                    plan.ClusterSizes.Add(members.Count);
                    plan.ScatteredProps.AddRange(members);
                    clusterId++;
                    created++;
                }
            }
        }

        private void BuildInstancedClusteredProps(ZoneAPhase2LayoutPlan plan)
        {
            _propBatches.Clear();
            if (plan == null || plan.ScatteredProps.Count == 0) return;

            var templates = new Dictionary<string, PropAssetTemplate>(StringComparer.Ordinal);
            // Agrupa matrizes por (AssetKey, partIndex, chunkKey)
            var chunked = new Dictionary<(string key, int partIdx), Dictionary<long, List<(Matrix4x4 m, Vector3 pos)>>>();

            for (int i = 0; i < plan.ScatteredProps.Count; i++)
            {
                var spec = plan.ScatteredProps[i];
                if (!templates.TryGetValue(spec.AssetKey, out var tpl))
                {
                    float baseH = PropBaseHeights.TryGetValue(spec.AssetKey, out float h) ? h : 1.5f;
                    tpl = ExtractAssetTemplate(spec.ResourcePath, spec.AssetKey, baseH);
                    templates[spec.AssetKey] = tpl;
                }
                if (tpl == null || tpl.Parts.Count == 0) continue;

                float finalScale = tpl.NormScale * spec.Scale;
                Matrix4x4 worldTrs = Matrix4x4.TRS(
                    spec.Position,
                    Quaternion.Euler(spec.TiltX, spec.YawDegrees, spec.TiltZ),
                    Vector3.one * finalScale);
                Matrix4x4 groundShift = Matrix4x4.Translate(new Vector3(0f, -tpl.MinLocalY, 0f));
                Matrix4x4 propRootM = worldTrs * groundShift;

                long chunkKey = ((long)Mathf.FloorToInt(spec.Position.x / PropChunkSize) << 32)
                              ^ (uint)Mathf.FloorToInt(spec.Position.z / PropChunkSize);

                for (int p = 0; p < tpl.Parts.Count; p++)
                {
                    var batchKey = (spec.AssetKey, p);
                    if (!chunked.TryGetValue(batchKey, out var byChunk))
                        chunked[batchKey] = byChunk = new Dictionary<long, List<(Matrix4x4, Vector3)>>();
                    if (!byChunk.TryGetValue(chunkKey, out var list))
                        byChunk[chunkKey] = list = new List<(Matrix4x4, Vector3)>(16);

                    list.Add((propRootM * tpl.Parts[p].LocalMatrix, spec.Position));
                }
            }

            foreach (var kv in chunked)
            {
                var tpl = templates[kv.Key.key];
                var part = tpl.Parts[kv.Key.partIdx];
                if (part.Mesh == null || part.Material == null) continue;

                var batch = new PropInstancedBatch
                {
                    Mesh = part.Mesh,
                    SubMeshIndex = part.SubMeshIndex,
                    Material = part.Material
                };

                foreach (var chKv in kv.Value)
                {
                    var items = chKv.Value;
                    var mats = new Matrix4x4[items.Count];
                    Vector3 mn = Vector3.positiveInfinity;
                    Vector3 mx = Vector3.negativeInfinity;
                    for (int i = 0; i < items.Count; i++)
                    {
                        mats[i] = items[i].m;
                        mn = Vector3.Min(mn, items[i].pos);
                        mx = Vector3.Max(mx, items[i].pos);
                    }
                    var b = new Bounds();
                    b.SetMinMax(mn - new Vector3(4.5f, 2f, 4.5f), mx + new Vector3(4.5f, 7f, 4.5f));
                    batch.Chunks.Add(new PropInstancedChunk { Bounds = b, Matrices = mats });
                }

                if (batch.Chunks.Count > 0)
                    _propBatches.Add(batch);
            }
        }

        private PropAssetTemplate ExtractAssetTemplate(string resourcePath, string assetKey, float targetBaseHeight)
        {
            var prefab = LoadCachedModel(resourcePath);
            if (prefab == null) return null;

            var mfs = prefab.GetComponentsInChildren<MeshFilter>(true);
            if (mfs == null || mfs.Length == 0) return null;

            Material pbrMat = GetOrCreatePropPbrMaterial(assetKey, prefab);
            if (pbrMat == null) return null;

            var tpl = new PropAssetTemplate();
            float minY = float.PositiveInfinity;
            float maxY = float.NegativeInfinity;

            for (int i = 0; i < mfs.Length; i++)
            {
                var mf = mfs[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Mesh mesh = mf.sharedMesh;
                Matrix4x4 localM = ComputeRelativeMatrix(mf.transform, prefab.transform);

                Bounds lb = mesh.bounds;
                Vector3 c = lb.center;
                Vector3 e = lb.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 p = localM.MultiplyPoint3x4(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz));
                            if (p.y < minY) minY = p.y;
                            if (p.y > maxY) maxY = p.y;
                        }

                int subCount = Mathf.Max(1, mesh.subMeshCount);
                for (int s = 0; s < subCount; s++)
                {
                    tpl.Parts.Add(new PropMeshPart
                    {
                        Mesh = mesh,
                        SubMeshIndex = s,
                        LocalMatrix = localM,
                        Material = pbrMat
                    });
                }
            }

            if (tpl.Parts.Count == 0) return null;
            float measuredH = (maxY > minY) ? (maxY - minY) : 1.5f;
            tpl.NormScale = measuredH > 0.05f ? (targetBaseHeight / measuredH) : 1f;
            tpl.MinLocalY = (!float.IsNaN(minY) && !float.IsInfinity(minY)) ? minY : 0f;
            return tpl;
        }

        private static Matrix4x4 ComputeRelativeMatrix(Transform child, Transform root)
        {
            Matrix4x4 m = Matrix4x4.identity;
            Transform cur = child;
            while (cur != null && cur != root)
            {
                m = Matrix4x4.TRS(cur.localPosition, cur.localRotation, cur.localScale) * m;
                cur = cur.parent;
            }
            return m;
        }

        /// <summary>
        /// Cria 1 material URP/Lit com GPU Instancing + texturas PBR reais (albedo + normal) por tipo de prop,
        /// eliminando colunas cinza sem textura e pedras pretas.
        /// </summary>
        private Material GetOrCreatePropPbrMaterial(string assetKey, GameObject prefab)
        {
            if (_propMaterialCache.TryGetValue(assetKey, out var cached) && cached != null)
                return cached;

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? (_fallbackLitMat != null ? _fallbackLitMat.shader : null)
                            ?? Shader.Find("Standard");
            if (litShader == null) return null;

            Texture2D albedo = Resources.Load<Texture2D>($"Textures/KharDun/{assetKey}_albedo")
                            ?? Resources.Load<Texture2D>($"Textures/Stage01Props/{assetKey}_albedo");
            Texture2D normal = Resources.Load<Texture2D>($"Textures/KharDun/{assetKey}_normal")
                            ?? Resources.Load<Texture2D>($"Textures/Stage01Props/{assetKey}_normal");

            // Fallback: reaproveita textura já embutida no prefab se existir
            if (albedo == null && prefab != null)
            {
                var r = prefab.GetComponentInChildren<MeshRenderer>(true);
                var sm = r != null ? r.sharedMaterial : null;
                if (sm != null)
                {
                    if (sm.HasProperty("_BaseMap")) albedo = sm.GetTexture("_BaseMap") as Texture2D;
                    if (albedo == null && sm.HasProperty("_MainTex")) albedo = sm.GetTexture("_MainTex") as Texture2D;
                }
            }

            bool isOrangeCrystal = assetKey.IndexOf("orange_crystal", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isCyanCrystal = assetKey.IndexOf("crystal_cluster", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isTree = assetKey.IndexOf("tree", StringComparison.OrdinalIgnoreCase) >= 0;

            Texture2D emissionMap = null;
            if (isOrangeCrystal)
            {
                // Os prop_orange_crystal_01..06 tinham albedo quase branco de 6 KB sem normal map:
                // aplica o set PBR cristalino facetado com veios internos, normal e emissivo HDR âmbar.
                albedo = Resources.Load<Texture2D>("Textures/KharDun/khardun_crystal_gem_albedo") ?? albedo;
                normal = Resources.Load<Texture2D>("Textures/KharDun/khardun_crystal_gem_normal") ?? normal;
                emissionMap = Resources.Load<Texture2D>("Textures/KharDun/khardun_crystal_gem_emissive");
            }
            else if (isCyanCrystal)
            {
                emissionMap = Resources.Load<Texture2D>("Textures/KharDun/prop_crystal_cluster_emissive") ?? albedo;
            }

            var mat = new Material(litShader)
            {
                name = $"Mat_ZoneA_Instanced_{assetKey}",
                enableInstancing = true
            };

            Color baseTint = isOrangeCrystal
                ? new Color(1.00f, 0.66f, 0.24f, 1f)
                : isCyanCrystal
                    ? new Color(0.84f, 0.96f, 1.00f, 1f)
                    : isTree
                        ? new Color(0.76f, 0.66f, 0.56f, 1f)
                        : albedo != null
                            ? new Color(0.88f, 0.80f, 0.72f, 1f)
                            : new Color(0.42f, 0.35f, 0.30f, 1f);

            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", (isOrangeCrystal || isCyanCrystal) ? 1.25f : 0.9f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseTint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseTint);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", (isOrangeCrystal || isCyanCrystal) ? 0.16f : 0.04f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", (isOrangeCrystal || isCyanCrystal) ? 0.88f : 0.20f);

            if (isOrangeCrystal || isCyanCrystal)
            {
                Color em = isOrangeCrystal ? new Color(1.85f, 0.78f, 0.16f) : new Color(0.32f, 1.48f, 1.98f);
                if (emissionMap != null && mat.HasProperty("_EmissionMap"))
                    mat.SetTexture("_EmissionMap", emissionMap);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", em);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.EnableKeyword("_EMISSION");
            }

            _propMaterialCache[assetKey] = mat;
            _ownedPropMaterials.Add(mat);
            return mat;
        }

        private void DrawInstancedProps(Camera cam)
        {
            if (_propBatches.Count == 0 || cam == null) return;

            GeometryUtility.CalculateFrustumPlanes(cam, _frustumPlanes);
            Vector3 cp = cam.transform.position;
            float maxDist = PerformanceProfile.IsLowSpec ? PropDrawDistanceLowSpec : PropDrawDistanceNormal;
            float maxDistSq = maxDist * maxDist;

            for (int b = 0; b < _propBatches.Count; b++)
            {
                var batch = _propBatches[b];
                if (batch.Mesh == null || batch.Material == null) continue;

                var rp = new RenderParams(batch.Material)
                {
                    camera = cam,
                    layer = gameObject.layer,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true
                };

                for (int c = 0; c < batch.Chunks.Count; c++)
                {
                    var ch = batch.Chunks[c];
                    if (ch.Bounds.SqrDistance(cp) > maxDistSq) continue;
                    if (!GeometryUtility.TestPlanesAABB(_frustumPlanes, ch.Bounds)) continue;

                    rp.worldBounds = ch.Bounds;
                    int total = ch.Matrices.Length;
                    for (int start = 0; start < total; start += 1023)
                        Graphics.RenderMeshInstanced(rp, batch.Mesh, batch.SubMeshIndex, ch.Matrices, Mathf.Min(1023, total - start), start);
                }
            }
        }

        private static void ShuffleDeterministic<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
