using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Item 8 (Fase 2) — Espalhamento regrado e não-uniforme de props em Khar-Dûn Cenário A:
    /// - Clusters determinísticos de 3 a 7 peças (alvo ~255 peças, sempre entre 210 e 310)
    /// - Denso nas laterais rochosas e rigorosamente limpo no eixo central da trilha / arenas / sockets
    /// - Escala variando de 0,7× a 2,5× (âncora maior + satélites menores) com inclinação orgânica
    /// - `prop_stalagmite_a/b` restritos EXCLUSIVAMENTE à vizinhança da caverna.
    /// Renderização por GPU Instancing (`Graphics.RenderMeshInstanced`) em chunks de 24 m com culling
    /// de frustum/distância e materiais URP/Lit PBR texturizados (zero 255 GameObjects/shadow-storm).
    /// </summary>
    public sealed partial class KharDunZoneAPhase2StoryDresser
    {
        public const int MinScatteredPropCount = 210;
        public const int MaxScatteredPropCount = 310;
        private const int TargetScatteredPropCount = 255;
        private const float PropChunkSize = 24f;
        private const float PropDrawDistanceNormal = 72f;
        private const float PropDrawDistanceLowSpec = 46f;
        private const float MinPropSpacingMeters = 2.15f;
        private const float PropSpacingRadiusFactor = 0.50f;
        public const float MinRockMarginMeters = 1.4f;
        public const float RockMarginRadiusFactor = 0.72f;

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
            public Bounds CombinedLocalBounds;
            public bool HasCombinedBounds;
            public Mesh CollisionMesh;
            public bool UsesColMesh;
            public bool UsesNonConvexColMesh;
            public bool FallbackToYawAlignedBox;
            public Matrix4x4 Part0LocalMatrix = Matrix4x4.identity;
            public bool ColMeshMatchesRootSpace = true;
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
            public bool CastShadows;
            public readonly List<PropInstancedChunk> Chunks = new List<PropInstancedChunk>();
        }

        public const string InstancedCollidersRootName = "ZoneA_InstancedPropColliders";

        private readonly List<PropInstancedBatch> _propBatches = new List<PropInstancedBatch>();
        private readonly List<Material> _ownedPropMaterials = new List<Material>();
        private readonly Dictionary<string, Material> _propMaterialCache = new Dictionary<string, Material>(StringComparer.Ordinal);
        private readonly Plane[] _frustumPlanes = new Plane[6];
        private GameObject _propCollidersRoot;

        public int ActiveColliderCount { get; private set; }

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

        private static float GetCaveYawDegrees(KharDunCenarioAGridData grid)
        {
            if (grid?.Sockets != null)
            {
                for (int i = 0; i < grid.Sockets.Count; i++)
                    if (grid.Sockets[i].Category == KharDunSocketCategory.CaveEntrance)
                        return grid.Sockets[i].YawDegrees;
            }
            return 225f;
        }

        private static bool InValeriusApproachPad(float x, float z)
        {
            float x0 = KharDunCenarioAGridData.GridToWorldX(61.0f);
            float x1 = KharDunCenarioAGridData.GridToWorldX(64.5f);
            float z0 = KharDunCenarioAGridData.GridToWorldZ(34.5f);
            float z1 = KharDunCenarioAGridData.GridToWorldZ(31.0f);
            return x >= x0 && x <= x1 && z >= z0 && z <= z1;
        }

        private static float EstimatePropHorizontalRadius(string assetKey, float scale)
        {
            float baseRadius;
            switch (assetKey)
            {
                case "prop_basalt_boulder": baseRadius = 1.01f; break;
                case "prop_rock_cluster": baseRadius = 1.50f; break;
                case "prop_basalt_columns": baseRadius = 1.25f; break;
                case "prop_sword_rock_a": baseRadius = 0.75f; break;
                case "prop_sword_rock_b": baseRadius = 1.30f; break;
                case "prop_tree_ancient_dead": baseRadius = 0.74f; break;
                case "prop_orange_crystal_01": baseRadius = 0.36f; break;
                case "prop_orange_crystal_03": baseRadius = 0.66f; break;
                case "prop_stalagmite_a": baseRadius = 1.24f; break;
                case "prop_stalagmite_b": baseRadius = 0.95f; break;
                case "prop_crystal_cluster": baseRadius = 0.94f; break;
                default: baseRadius = 1.05f; break;
            }
            return baseRadius * scale;
        }

        private static bool OverlapsPlacedProp(Vector2 posXZ, float radius, List<(Vector2 pos, float radius)> placed)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                var other = placed[i];
                float minDist = Mathf.Max(MinPropSpacingMeters, (radius + other.radius) * PropSpacingRadiusFactor);
                if ((posXZ - other.pos).sqrMagnitude < minDist * minDist)
                    return true;
            }
            return false;
        }

        private static void PlanClusteredProps(KharDunCenarioAGridData grid, KharDunZoneAHeightField hf, ZoneAPhase2LayoutPlan plan)
        {
            var edgeCandidates = new List<Vector2>(768);
            var caveCandidates = new List<Vector2>(128);
            float caveYaw = GetCaveYawDegrees(grid);

            const float step = 3.5f;
            for (float x = 4f; x < hf.Wm - 4f; x += step)
            {
                for (float z = 4f; z < hf.Hm - 4f; z += step)
                {
                    if (KharDunZoneAHeightField.InHillRect(x, z)) continue;
                    if (InValeriusApproachPad(x, z)) continue;
                    if (KharDunPhase1BiomeEnvironmentBuilder.IsInCaveForecourtCorridor(
                        plan.CaveXZ, caveYaw, x, z, fwdMin: -3.0f, fwdMax: 29.0f, halfWidth: 10.5f, archRadius: 11.5f)) continue;

                    // SignedDistAt > 0 = dentro da rocha / não-andável (mantém pedras grandes fora das estradas e bordas!)
                    float sd = hf.SignedDistAt(x, z);
                    if (sd < MinRockMarginMeters || sd > 9.8f) continue;

                    if (IsNearAnySocket(grid, x, z, 5.2f)) continue;
                    if (IsNearAnyArenaCenter(grid, x, z, 2.2f)) continue;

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

            var placedClusterCenters = new List<Vector2>(140);
            var placedProps = new List<(Vector2 pos, float radius)>(MaxScatteredPropCount);
            int clusterId = 0;

            PlaceClustersFromPool(
                grid, hf, plan, caveCandidates, placedClusterCenters, placedProps, rng,
                ref clusterId, maxClusters: 16, isCaveZone: true, minCenterSpacing: 5.0f, caveYaw: caveYaw);

            PlaceClustersFromPool(
                grid, hf, plan, edgeCandidates, placedClusterCenters, placedProps, rng,
                ref clusterId, maxClusters: 120, isCaveZone: false, minCenterSpacing: 5.8f, caveYaw: caveYaw);
        }

        private static void PlaceClustersFromPool(
            KharDunCenarioAGridData grid,
            KharDunZoneAHeightField hf,
            ZoneAPhase2LayoutPlan plan,
            List<Vector2> candidates,
            List<Vector2> placedCenters,
            List<(Vector2 pos, float radius)> placedProps,
            System.Random rng,
            ref int clusterId,
            int maxClusters,
            bool isCaveZone,
            float minCenterSpacing,
            float caveYaw)
        {
            float minSpacingSq = minCenterSpacing * minCenterSpacing;
            int created = 0;
            bool guaranteedCaveStalagmite = false;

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
                var memberFootprints = new List<(Vector2 pos, float radius)>(desiredSize);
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
                    if (InValeriusApproachPad(posXZ.x, posXZ.y)) continue;
                    if (KharDunPhase1BiomeEnvironmentBuilder.IsInCaveForecourtCorridor(
                        plan.CaveXZ, caveYaw, posXZ.x, posXZ.y, fwdMin: -3.0f, fwdMax: 29.0f, halfWidth: 10.5f, archRadius: 11.5f)) continue;

                    float sd = hf.SignedDistAt(posXZ.x, posXZ.y);
                    if (sd < MinRockMarginMeters) continue;
                    if (IsNearAnySocket(grid, posXZ.x, posXZ.y, 4.8f)) continue;
                    if (IsNearAnyArenaCenter(grid, posXZ.x, posXZ.y, 2.2f)) continue;

                    PropCatalogEntry entry = (isCaveZone && isAnchor && !guaranteedCaveStalagmite)
                        ? CaveNeighborPool[0] // prop_stalagmite_a garantido nas encostas próximas da caverna
                        : pool[rng.Next(pool.Length)];
                    bool isStalagmite = string.Equals(entry.AssetKey, "prop_stalagmite_a", StringComparison.Ordinal)
                                     || string.Equals(entry.AssetKey, "prop_stalagmite_b", StringComparison.Ordinal);
                    if (isStalagmite && Vector2.Distance(posXZ, plan.CaveXZ) > CaveStalagmiteMaxRadiusMeters)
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

                    float propRadius = EstimatePropHorizontalRadius(entry.AssetKey, scale);
                    float minSd = Mathf.Max(MinRockMarginMeters, propRadius * RockMarginRadiusFactor);
                    if (sd < minSd) continue;

                    if (OverlapsPlacedProp(posXZ, propRadius, memberFootprints) ||
                        OverlapsPlacedProp(posXZ, propRadius, placedProps))
                    {
                        if (isAnchor) break;
                        continue;
                    }

                    if (isCaveZone && string.Equals(entry.AssetKey, "prop_stalagmite_a", StringComparison.Ordinal))
                        guaranteedCaveStalagmite = true;

                    float yaw = (float)(rng.NextDouble() * 360.0);
                    bool uprightProp = entry.AssetKey.IndexOf("stalagmite", StringComparison.OrdinalIgnoreCase) >= 0
                                    || entry.AssetKey.IndexOf("crystal", StringComparison.OrdinalIgnoreCase) >= 0
                                    || entry.AssetKey.IndexOf("basalt_columns", StringComparison.OrdinalIgnoreCase) >= 0;
                    float tiltSpan = uprightProp ? 6f : 12f;
                    float tiltX = ((float)rng.NextDouble() - 0.5f) * tiltSpan;
                    float tiltZ = ((float)rng.NextDouble() - 0.5f) * tiltSpan;
                    float baseSink = uprightProp ? 0.22f : 0.35f;
                    float tiltRad = Mathf.Sqrt(tiltX * tiltX + tiltZ * tiltZ) * Mathf.Deg2Rad;
                    float tiltSink = propRadius * Mathf.Sin(tiltRad) * 0.85f;
                    float sink = Mathf.Clamp(baseSink + tiltSink, baseSink, 0.95f);
                    float y = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, posXZ.x, posXZ.y) - sink;

                    memberFootprints.Add((posXZ, propRadius));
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
                    placedProps.AddRange(memberFootprints);
                    plan.ClusterSizes.Add(members.Count);
                    plan.ScatteredProps.AddRange(members);
                    clusterId++;
                    created++;
                }
            }
        }

        private void ClearInstancedPropColliders()
        {
            ActiveColliderCount = 0;
            if (_propCollidersRoot != null)
            {
                SafeDestroy(_propCollidersRoot);
                _propCollidersRoot = null;
            }
            Transform existing = transform.Find(InstancedCollidersRootName);
            if (existing != null)
                SafeDestroy(existing.gameObject);
        }

        private void BuildInstancedClusteredProps(ZoneAPhase2LayoutPlan plan)
        {
            _propBatches.Clear();
            ClearInstancedPropColliders();
            if (plan == null || plan.ScatteredProps.Count == 0) return;

            var colRoot = new GameObject(InstancedCollidersRootName);
            colRoot.transform.SetParent(transform, false);
            _propCollidersRoot = colRoot;
            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            int createdCols = 0;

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

                if (TryCreateInstancedPropCollider(colRoot.transform, spec.AssetKey, i, spec.Position, spec.YawDegrees, tpl, propRootM, obstacleLayer))
                    createdCols++;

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

            ActiveColliderCount = createdCols;

            foreach (var kv in chunked)
            {
                var tpl = templates[kv.Key.key];
                var part = tpl.Parts[kv.Key.partIdx];
                if (part.Mesh == null || part.Material == null) continue;

                var batch = new PropInstancedBatch
                {
                    Mesh = part.Mesh,
                    SubMeshIndex = part.SubMeshIndex,
                    Material = part.Material,
                    CastShadows = ShouldPropCastShadows(kv.Key.key)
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
                    b.SetMinMax(mn - new Vector3(4.5f, 2f, 4.5f), mx + new Vector3(4.5f, 8.5f, 4.5f));
                    batch.Chunks.Add(new PropInstancedChunk { Bounds = b, Matrices = mats });
                }

                if (batch.Chunks.Count > 0)
                    _propBatches.Add(batch);
            }
        }

        /// <summary>
        /// Cria o collider físico real 1:1 para cada prop espalhado por GPU Instancing (pedras, colunas,
        /// pedras com espadas, cristais, estalagmites e tronco de árvores), seguindo exatamente o estilo de
        /// <see cref="SolidWorldPropColliders"/> e a mesma matriz <paramref name="propRootM"/> do desenho.
        /// </summary>
        private static bool TryCreateInstancedPropCollider(
            Transform parent,
            string assetKey,
            int index,
            Vector3 rootBasePos,
            float yawDegrees,
            PropAssetTemplate tpl,
            Matrix4x4 propRootM,
            int obstacleLayer)
        {
            if (parent == null || tpl == null || !tpl.HasCombinedBounds) return false;
            Bounds wb = TransformBounds(propRootM, tpl.CombinedLocalBounds);
            var cat = SolidWorldPropColliders.CategoryFor(assetKey, wb.size);
            if (!SolidWorldPropColliders.IsSolidCategory(cat)) return false;

            var go = new GameObject($"Phase2Col_{assetKey}_{index}");
            go.transform.SetParent(parent, false);
            if (obstacleLayer > 0) go.layer = obstacleLayer;

            if (cat == SolidWorldPropColliders.PropCollisionCategory.SolidTree)
            {
                // Árvore: 1 cápsula ancorada na base do tronco e alinhada ao eixo inclinado do tronco.
                Bounds lbTree = tpl.CombinedLocalBounds;
                Vector3 worldUpCol = propRootM.GetColumn(1);
                float scaleY = worldUpCol.magnitude;
                Vector3 treeUp = scaleY > 1e-4f ? (worldUpCol / scaleY) : Vector3.up;
                Vector3 trunkBase = propRootM.MultiplyPoint3x4(new Vector3(lbTree.center.x, lbTree.min.y, lbTree.center.z));
                if (!IsFiniteVector(trunkBase)) trunkBase = new Vector3(rootBasePos.x, wb.min.y, rootBasePos.z);

                float foot = Mathf.Max(wb.size.x, wb.size.z);
                float radius = Mathf.Clamp(foot * 0.12f, 0.18f, 0.70f);
                float trunkLen = Mathf.Max(lbTree.size.y * Mathf.Max(scaleY, 1e-4f), wb.size.y);
                float height = Mathf.Max(trunkLen * 0.60f, radius * 2f + 0.10f);
                go.transform.position = trunkBase;
                go.transform.rotation = Quaternion.FromToRotation(Vector3.up, treeUp);
                go.transform.localScale = Vector3.one;
                var cap = go.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.radius = radius;
                cap.height = height;
                cap.center = new Vector3(0f, height * 0.5f, 0f);
                return true;
            }

            if (tpl.UsesColMesh && tpl.CollisionMesh != null)
            {
                Matrix4x4 colM = tpl.ColMeshMatchesRootSpace ? propRootM : (propRootM * tpl.Part0LocalMatrix);
                ApplyWorldMatrix(go.transform, colM);
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = tpl.CollisionMesh;
                // Aglomerados fechados (ex.: prop_basalt_columns) precisam ser convexos para bloquear também por dentro.
                mc.convex = !tpl.UsesNonConvexColMesh || IsSolidBasaltColumnAsset(assetKey);
                return true;
            }

            if (tpl.FallbackToYawAlignedBox)
            {
                Quaternion yawRot = Quaternion.Euler(0f, yawDegrees, 0f);
                Matrix4x4 yawSpaceM = Matrix4x4.Rotate(Quaternion.Euler(0f, -yawDegrees, 0f)) * propRootM;
                Bounds yb = TransformBounds(yawSpaceM, tpl.CombinedLocalBounds);
                float boxShrink = cat == SolidWorldPropColliders.PropCollisionCategory.SolidStructure
                    ? 1f
                    : (cat == SolidWorldPropColliders.PropCollisionCategory.SolidCrystal ? 0.78f : 0.85f);
                go.transform.position = yawRot * yb.center;
                go.transform.rotation = yawRot;
                go.transform.localScale = Vector3.one;
                var yawBox = go.AddComponent<BoxCollider>();
                yawBox.center = Vector3.zero;
                yawBox.size = new Vector3(yb.size.x * boxShrink, yb.size.y, yb.size.z * boxShrink);
                return true;
            }

            ApplyWorldMatrix(go.transform, propRootM);
            Bounds lb = tpl.CombinedLocalBounds;
            var style = SolidWorldPropColliders.StyleFor(assetKey);
            if (style == SolidWorldPropColliders.ColliderStyle.Capsule)
            {
                float radius = Mathf.Max(0.05f, Mathf.Max(lb.size.x, lb.size.z) * 0.34f);
                var cap = go.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.center = lb.center;
                cap.height = Mathf.Max(lb.size.y, radius * 2f);
                cap.radius = radius;
                return true;
            }

            float shrink = cat == SolidWorldPropColliders.PropCollisionCategory.SolidStructure
                ? 1f
                : (cat == SolidWorldPropColliders.PropCollisionCategory.SolidCrystal ? 0.78f : 0.85f);
            var box = go.AddComponent<BoxCollider>();
            box.center = lb.center;
            box.size = new Vector3(lb.size.x * shrink, lb.size.y, lb.size.z * shrink);
            return true;
        }

        private static bool IsSolidBasaltColumnAsset(string assetKey) =>
            !string.IsNullOrEmpty(assetKey) &&
            assetKey.IndexOf("column", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool ShouldPropCastShadows(string assetKey)
        {
            if (string.IsNullOrEmpty(assetKey)) return false;
            return string.Equals(assetKey, "prop_basalt_columns", StringComparison.Ordinal)
                || string.Equals(assetKey, "prop_basalt_boulder", StringComparison.Ordinal)
                || string.Equals(assetKey, "prop_rock_cluster", StringComparison.Ordinal)
                || string.Equals(assetKey, "prop_sword_rock_a", StringComparison.Ordinal)
                || string.Equals(assetKey, "prop_sword_rock_b", StringComparison.Ordinal)
                || string.Equals(assetKey, "prop_tree_ancient_dead", StringComparison.Ordinal)
                || string.Equals(assetKey, "prop_stalagmite_a", StringComparison.Ordinal)
                || string.Equals(assetKey, "prop_stalagmite_b", StringComparison.Ordinal);
        }

        private static bool IsFiniteVector(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
            !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        private static bool AxisSizesMatch(Vector3 colSize, Vector3 targetSize)
        {
            return AxisClose(colSize.x, targetSize.x)
                && AxisClose(colSize.y, targetSize.y)
                && AxisClose(colSize.z, targetSize.z);
        }

        private static bool AxisClose(float a, float b)
        {
            float diff = Mathf.Abs(a - b);
            float tol = Mathf.Max(0.08f, Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) * 0.08f);
            return diff <= tol;
        }

        private static void ApplyWorldMatrix(Transform tr, Matrix4x4 m)
        {
            Vector3 c0 = m.GetColumn(0);
            Vector3 c1 = m.GetColumn(1);
            Vector3 c2 = m.GetColumn(2);
            float sx = Mathf.Max(1e-4f, c0.magnitude);
            float sy = Mathf.Max(1e-4f, c1.magnitude);
            float sz = Mathf.Max(1e-4f, c2.magnitude);
            Vector3 up = c1.sqrMagnitude > 1e-8f ? c1 / sy : Vector3.up;
            Vector3 fwd = c2.sqrMagnitude > 1e-8f ? c2 / sz : Vector3.forward;
            if (Vector3.Cross(fwd, up).sqrMagnitude < 1e-8f)
            {
                if (fwd.sqrMagnitude < 1e-8f) fwd = Vector3.forward;
                else fwd.Normalize();
                up = Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) > 0.99f ? Vector3.right : Vector3.up;
                Vector3 orthoRight = Vector3.Cross(up, fwd).normalized;
                up = Vector3.Cross(fwd, orthoRight).normalized;
            }
            float det = Vector3.Dot(c0, Vector3.Cross(c1, c2));
            if (det < 0f)
                sx = -sx;
            tr.position = m.GetColumn(3);
            tr.rotation = Quaternion.LookRotation(fwd, up);
            tr.localScale = new Vector3(sx, sy, sz);
        }

        private static Bounds TransformBounds(Matrix4x4 m, Bounds lb)
        {
            Vector3 c = m.MultiplyPoint3x4(lb.center);
            Vector3 e = lb.extents;
            Vector3 ax = m.MultiplyVector(new Vector3(e.x, 0f, 0f));
            Vector3 ay = m.MultiplyVector(new Vector3(0f, e.y, 0f));
            Vector3 az = m.MultiplyVector(new Vector3(0f, 0f, e.z));
            Vector3 ext = new Vector3(
                Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
                Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
            return new Bounds(c, ext * 2f);
        }

        private PropAssetTemplate ExtractAssetTemplate(string resourcePath, string assetKey, float targetBaseHeight)
        {
            var prefab = LoadCachedModel(resourcePath);
            if (prefab == null) return null;

            var mfs = prefab.GetComponentsInChildren<MeshFilter>(true);
            if (mfs == null || mfs.Length == 0) return null;

            Material pbrMat = GetOrCreatePropPbrMaterial(assetKey, prefab);
            if (pbrMat == null) return null;

            Transform rootTr = prefab.transform;
            bool hasRootRot = Quaternion.Angle(rootTr.localRotation, Quaternion.identity) > 0.5f;
            bool hasRootScale = (rootTr.localScale - Vector3.one).sqrMagnitude > 1e-4f;
            Matrix4x4 rootLocalM = (hasRootRot || hasRootScale)
                ? Matrix4x4.TRS(Vector3.zero, rootTr.localRotation, rootTr.localScale)
                : Matrix4x4.identity;

            var tpl = new PropAssetTemplate();
            Bounds combined = default;
            bool anyBounds = false;
            bool capturedPart0 = false;

            for (int i = 0; i < mfs.Length; i++)
            {
                var mf = mfs[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Mesh mesh = mf.sharedMesh;
                Matrix4x4 localM = rootLocalM * ComputeRelativeMatrix(mf.transform, rootTr);

                if (!capturedPart0)
                {
                    tpl.Part0LocalMatrix = localM;
                    capturedPart0 = true;
                }

                Bounds rootPartBounds = TransformBounds(localM, mesh.bounds);
                if (!anyBounds) { combined = rootPartBounds; anyBounds = true; }
                else combined.Encapsulate(rootPartBounds);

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

            if (tpl.Parts.Count == 0 || !anyBounds) return null;
            tpl.CombinedLocalBounds = combined;
            tpl.HasCombinedBounds = true;
            float measuredH = combined.size.y > 0.05f ? combined.size.y : 1.5f;
            tpl.NormScale = measuredH > 0.05f ? (targetBaseHeight / measuredH) : 1f;
            tpl.MinLocalY = (!float.IsNaN(combined.min.y) && !float.IsInfinity(combined.min.y)) ? combined.min.y : 0f;

            var colStyle = SolidWorldPropColliders.StyleFor(assetKey);
            if (SolidWorldPropColliders.UsesColMesh(assetKey) &&
                SolidWorldPropColliders.TryLoadCollisionMesh(assetKey, out Mesh colMesh) &&
                colMesh != null)
            {
                Vector3 colSize = colMesh.bounds.size;
                Vector3 part0Size = tpl.Parts[0].Mesh.bounds.size;
                bool matchesRoot = AxisSizesMatch(colSize, combined.size);
                bool matchesPart0 = AxisSizesMatch(colSize, part0Size);
                if (matchesRoot || matchesPart0)
                {
                    tpl.CollisionMesh = colMesh;
                    tpl.UsesColMesh = true;
                    tpl.UsesNonConvexColMesh = colStyle == SolidWorldPropColliders.ColliderStyle.MeshAccurate
                        && !IsSolidBasaltColumnAsset(assetKey);
                    if (matchesRoot && matchesPart0)
                    {
                        float rootErr = (colSize - combined.size).sqrMagnitude;
                        float part0Err = (colSize - part0Size).sqrMagnitude;
                        tpl.ColMeshMatchesRootSpace = rootErr <= part0Err + 1e-4f;
                    }
                    else
                    {
                        tpl.ColMeshMatchesRootSpace = matchesRoot;
                    }
                }
                else
                {
                    tpl.FallbackToYawAlignedBox = true;
                }
            }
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
            bool isBasaltColumns = assetKey.IndexOf("basalt_columns", StringComparison.OrdinalIgnoreCase) >= 0;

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

            // Normalizado para conservação de energia PBR (canais <= 1.0 linear), mantendo o tom arenito-basalto quente.
            Color baseTint = isOrangeCrystal
                ? new Color(1.00f, 0.66f, 0.24f, 1f)
                : isCyanCrystal
                    ? new Color(0.84f, 0.96f, 1.00f, 1f)
                    : isTree
                        ? new Color(0.76f, 0.66f, 0.56f, 1f)
                        : isBasaltColumns && albedo != null
                            ? new Color(1.00f, 0.88f, 0.76f, 1f)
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
                    shadowCastingMode = (batch.CastShadows && !PerformanceProfile.IsLowSpec)
                        ? ShadowCastingMode.On
                        : ShadowCastingMode.Off,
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
