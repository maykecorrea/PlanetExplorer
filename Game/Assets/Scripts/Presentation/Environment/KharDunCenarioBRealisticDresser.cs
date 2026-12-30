using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Dressing realista AAA para <c>Scene_KharDun_CenarioB</c> ("A Caverna dos 4 Pilares"):
    /// 1) Constrói piso contínuo esculpido em sub-grid de <c>0.8 m</c> (2×2 por tile de 1.6 m) via
    ///    <see cref="KharDunTerrainSculptRules.SampleCavernBSculptedFloorY"/> e
    ///    <see cref="KharDunTerrainSculptRules.ComputeCavernFloorWeights"/>, com borda chanfrada/bevel
    ///    ao redor do precipício e shader <c>PlanetDiscover/KharDun/CavernFloorAAA</c> (fallback seguro).
    /// 2) Atribui <see cref="MeshCollider"/> na layer 0 (Default) e SOMENTE DEPOIS desativa os meshes
    ///    planos legados de chão <c>CavB_*</c> (preservando paredes, abismo, pilares, ponte, portal,
    ///    sockets, placas e triggers).
    /// 3) Compõe a caverna com assets do kit Fase 1 (<see cref="KharDunPhase1DriveAssetCatalog"/>) com
    ///    fallback gracioso e zero monstros (invariante obrigatória do Cenário B).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KharDunCenarioBRealisticDresser : MonoBehaviour
    {
        public const string RootName = "KharDun_CenarioB_RealisticDressing";
        public const string FloorObjectName = "CavB_SculptedFloor_Continuous";
        public const string VisualOnlyPropsRootName = "CavB_DriveProps_CavernVisualOnly";
        public const string SolidPropCollidersRootName = "CavB_DrivePropColliders";
        public const string CavernFloorShaderName = "PlanetDiscover/KharDun/CavernFloorAAA";

        public const int SubCellsPerTile = 2;
        public const float SubGridStepMeters = KharDunCenarioBGridData.TileSizeMeters / SubCellsPerTile; // 0.8m
        public const float AbyssBevelDropMeters = 0.24f;
        public const float AbyssBevelInsetMeters = 0.08f; // Ligeiramente recuado: nunca amplia a colisão sobre o abismo!
        public const float AbyssSkirtBottomY = -4.8f;
        public const float WallSkirtBottomY = -1.8f;

        private static readonly string[] LegacyFloorPrefixes =
        {
            "CavB_OuterRing_",
            "CavB_CentralIsland_",
            "CavB_PillarPad_",
            "CavB_TabletPlaza_",
            "CavB_PortalAlcove_",
            "CavB_EntryStairs_"
        };

        // Mesmas coordenadas de poças d'água de KharDunCavernEnclosureController para aplicar umidade/musgo natural no piso
        private static readonly Vector2[] WaterPoolGridCenters =
        {
            new Vector2(20.5f,  5.3f),
            new Vector2(20.5f, 25.7f),
            new Vector2(32.4f, 11.0f),
            new Vector2(32.4f, 20.0f),
            new Vector2(24.0f, 15.5f),
            new Vector2( 8.5f, 10.5f),
            new Vector2( 8.5f, 20.5f)
        };

        private struct DrivePropPlacement
        {
            public string InstanceId;
            public string AssetId;
            public float GridX;
            public float GridY;
            public float YawDeg;
            public float TargetHeightMeters;
            public float VerticalOffsetMeters;
            public bool SkipSocketClearance;
            public bool AddWarmLight;
            public Color LightColor;
            public float LightIntensity;
            public float LightRange;
        }

        public int BuiltFloorMeshCount { get; private set; }
        public int DeactivatedLegacyFloorCount { get; private set; }
        public int SpawnedPropCount { get; private set; }
        public int DistinctPropCount { get; private set; }
        public int SolidPropObjectCount { get; private set; }
        public int SolidPropColliderCount { get; private set; }
        public bool UsingCavernFloorShader { get; private set; }
        public MeshCollider FloorMeshCollider { get; private set; }

        public static KharDunCenarioBRealisticDresser EnsureBuilt(
            KharDunCavernEnclosureController owner,
            KharDunCenarioBGridData grid,
            Material fallbackStoneMat = null)
        {
            var existing = FindFirstObjectByType<KharDunCenarioBRealisticDresser>();
            if (existing != null) return existing;

            var go = new GameObject(RootName);
            if (owner != null)
                go.transform.SetParent(owner.transform, false);

            var dresser = go.AddComponent<KharDunCenarioBRealisticDresser>();
            dresser.Build(grid ?? KharDunCenarioBGridData.Build(), fallbackStoneMat);
            return dresser;
        }

        public void Build(KharDunCenarioBGridData grid, Material fallbackStoneMat = null)
        {
            if (grid == null) grid = KharDunCenarioBGridData.Build();

            Material floorMat = CreateSculptedCavernFloorMaterial(fallbackStoneMat, out bool usedCustomShader);
            UsingCavernFloorShader = usedCustomShader;

            // 1. Constrói o piso contínuo esculpido (0.8m sub-grid) e atribui MeshCollider na layer 0
            bool floorReady = BuildSculptedFloor(grid, floorMat);

            // 2. SOMENTE DEPOIS do novo MeshCollider pronto e sincronizado, desativa os meshes planos legados de chão CavB_*
            if (floorReady)
            {
                Physics.SyncTransforms();
                DeactivateLegacyCavBFloorMeshes();
            }

            // 3. Compõe a cena com assets Drive da Fase 1 (fallback gracioso, zero monstros!)
            DressWithDriveAssets(grid);
        }

        private bool BuildSculptedFloor(KharDunCenarioBGridData grid, Material floorMat)
        {
            const int w = KharDunCenarioBGridData.Width;
            const int h = KharDunCenarioBGridData.Height;
            const float ts = KharDunCenarioBGridData.TileSizeMeters;
            const float subStep = SubGridStepMeters;
            const float elevStep = KharDunCenarioBGridData.HeightStepMeters;

            int latW = w * SubCellsPerTile + 1;
            int latZ = h * SubCellsPerTile + 1;
            var sumY = new float[latW, latZ];
            var countY = new int[latW, latZ];
            var hasAbyss = new bool[latW, latZ];
            var hasWall = new bool[latW, latZ];

            // Acumula alturas esculpidas por sub-vértice (suaviza costuras entre tiles caminháveis com |Δelev| <= 1)
            for (int gx = 0; gx < w; gx++)
            for (int gy = 0; gy < h; gy++)
            {
                if (!grid.WalkableBase[gx, gy]) continue;

                int elev = grid.ElevationSteps[gx, gy];
                bool nearAbyss = HasNeighborMatching(grid, gx, gy, k => k == KharDunCenarioBTileKind.AbyssPrecipice || k == KharDunCenarioBTileKind.CrystalBridge);
                bool nearWall = HasNeighborMatching(grid, gx, gy, k => k == KharDunCenarioBTileKind.CavernWall);

                int izBase = (h - 1 - gy) * SubCellsPerTile;
                int ixBase = gx * SubCellsPerTile;

                for (int dz = 0; dz <= SubCellsPerTile; dz++)
                for (int dx = 0; dx <= SubCellsPerTile; dx++)
                {
                    int ix = ixBase + dx;
                    int iz = izBase + dz;
                    float wx = ix * subStep;
                    float wz = iz * subStep;

                    float sy = KharDunTerrainSculptRules.SampleCavernBSculptedFloorY(
                        gx, gy, elev, elevStep, wx, wz, nearAbyss, nearWall);

                    // Suaviza micro-ondulação junto a sockets interativos para placas, pilares e trigger assentarem sem flutuar
                    float baseY = elev * elevStep;
                    float socketDamp = ComputeSocketFlattenFactor(grid, wx, wz);
                    sy = Mathf.Lerp(baseY, sy, socketDamp);

                    sumY[ix, iz] += sy;
                    countY[ix, iz]++;
                    if (nearAbyss) hasAbyss[ix, iz] = true;
                    if (nearWall) hasWall[ix, iz] = true;
                }
            }

            var latticeY = new float[latW, latZ];
            for (int ix = 0; ix < latW; ix++)
            for (int iz = 0; iz < latZ; iz++)
            {
                if (countY[ix, iz] > 0)
                    latticeY[ix, iz] = sumY[ix, iz] / countY[ix, iz];
            }

            var verts = new List<Vector3>(8192);
            var uvs = new List<Vector2>(8192);
            var colors = new List<Color>(8192);
            var tris = new List<int>(16384);
            const float uvScale = 0.26f;

            for (int gx = 0; gx < w; gx++)
            for (int gy = 0; gy < h; gy++)
            {
                if (!grid.WalkableBase[gx, gy]) continue;

                var kind = grid.Kinds[gx, gy];
                byte kindByte = MapCenarioBKindForFloorWeights(kind);
                int ixBase = gx * SubCellsPerTile;
                int izBase = (h - 1 - gy) * SubCellsPerTile;
                bool tileNearWater = IsNearWaterPool(gx + 0.5f, gy + 0.5f, 3.6f);

                // Face superior subdividida em sub-grid 0.8m (2×2 por tile)
                for (int dz = 0; dz < SubCellsPerTile; dz++)
                for (int dx = 0; dx < SubCellsPerTile; dx++)
                {
                    int ix0 = ixBase + dx;
                    int iz0 = izBase + dz;
                    int ix1 = ix0 + 1;
                    int iz1 = iz0 + 1;

                    float wx0 = ix0 * subStep;
                    float wx1 = ix1 * subStep;
                    float wz0 = iz0 * subStep;
                    float wz1 = iz1 * subStep;

                    var v0 = new Vector3(wx0, latticeY[ix0, iz0], wz0);
                    var v1 = new Vector3(wx0, latticeY[ix0, iz1], wz1);
                    var v2 = new Vector3(wx1, latticeY[ix1, iz1], wz1);
                    var v3 = new Vector3(wx1, latticeY[ix1, iz0], wz0);

                    Color c0 = SampleFloorVertexColor(latticeY, countY, latW, latZ, ix0, iz0, kindByte, wx0, wz0, tileNearWater, subStep);
                    Color c1 = SampleFloorVertexColor(latticeY, countY, latW, latZ, ix0, iz1, kindByte, wx0, wz1, tileNearWater, subStep);
                    Color c2 = SampleFloorVertexColor(latticeY, countY, latW, latZ, ix1, iz1, kindByte, wx1, wz1, tileNearWater, subStep);
                    Color c3 = SampleFloorVertexColor(latticeY, countY, latW, latZ, ix1, iz0, kindByte, wx1, wz0, tileNearWater, subStep);

                    AddQuadWithColors(verts, uvs, colors, tris, v0, v1, v2, v3, c0, c1, c2, c3, uvScale, horizontal: true);
                }

                // Saias e bordas chanfradas/bevel nas arestas externas do tile (abismo, ponte oculta, paredão)
                EmitEdgeBevelOrSkirt(verts, uvs, colors, tris, grid, gx, gy, gx, gy + 1,
                    ixBase, izBase, 1, 0, Vector3.back, latticeY, uvScale, kindByte, tileNearWater);
                EmitEdgeBevelOrSkirt(verts, uvs, colors, tris, grid, gx, gy, gx, gy - 1,
                    ixBase + SubCellsPerTile, izBase + SubCellsPerTile, -1, 0, Vector3.forward, latticeY, uvScale, kindByte, tileNearWater);
                EmitEdgeBevelOrSkirt(verts, uvs, colors, tris, grid, gx, gy, gx - 1, gy,
                    ixBase, izBase + SubCellsPerTile, 0, -1, Vector3.left, latticeY, uvScale, kindByte, tileNearWater);
                EmitEdgeBevelOrSkirt(verts, uvs, colors, tris, grid, gx, gy, gx + 1, gy,
                    ixBase + SubCellsPerTile, izBase, 0, 1, Vector3.right, latticeY, uvScale, kindByte, tileNearWater);
            }

            if (verts.Count == 0) return false;

            var mesh = new Mesh
            {
                name = FloorObjectName + "_Mesh",
                indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var floorGo = new GameObject(FloorObjectName);
            floorGo.layer = 0; // Layer Default (colisão caminhável principal)
            floorGo.transform.SetParent(transform, false);
            floorGo.AddComponent<MeshFilter>().sharedMesh = mesh;

            var mr = floorGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = floorMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;

            var mc = floorGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = false;
            FloorMeshCollider = mc;

            BuiltFloorMeshCount = 1;
            return mc != null && mc.sharedMesh != null && mc.sharedMesh.vertexCount > 0;
        }

        private static void EmitEdgeBevelOrSkirt(
            List<Vector3> verts,
            List<Vector2> uvs,
            List<Color> colors,
            List<int> tris,
            KharDunCenarioBGridData grid,
            int gx, int gy,
            int nx, int ny,
            int ixStart, int izStart,
            int dix, int diz,
            Vector3 outwardDir,
            float[,] latticeY,
            float uvScale,
            byte kindByte,
            bool tileNearWater)
        {
            bool inBounds = nx >= 0 && nx < KharDunCenarioBGridData.Width && ny >= 0 && ny < KharDunCenarioBGridData.Height;
            bool neighborWalkable = inBounds && grid.WalkableBase[nx, ny];
            if (neighborWalkable) return;

            bool isAbyssFace = inBounds &&
                (grid.Kinds[nx, ny] == KharDunCenarioBTileKind.AbyssPrecipice
                 || grid.Kinds[nx, ny] == KharDunCenarioBTileKind.CrystalBridge);

            float dropY = isAbyssFace ? AbyssSkirtBottomY : WallSkirtBottomY;
            Vector3 insetDir = -outwardDir * AbyssBevelInsetMeters;

            for (int s = 0; s < SubCellsPerTile; s++)
            {
                int ixA = ixStart + s * dix;
                int izA = izStart + s * diz;
                int ixB = ixA + dix;
                int izB = izA + diz;

                var topA = new Vector3(ixA * SubGridStepMeters, latticeY[ixA, izA], izA * SubGridStepMeters);
                var topB = new Vector3(ixB * SubGridStepMeters, latticeY[ixB, izB], izB * SubGridStepMeters);

                Color cTop = ComputeSlopeColor(kindByte, (topA.x + topB.x) * 0.5f, (topA.z + topB.z) * 0.5f, isAbyssFace ? 0.65f : 0.78f, tileNearWater);
                Color cBot = ComputeSlopeColor(kindByte, (topA.x + topB.x) * 0.5f, (topA.z + topB.z) * 0.5f, 0.96f, tileNearWater);

                if (isAbyssFace)
                {
                    // Borda chanfrada/bevel recuada levemente para dentro: visual de laje esculpida sem invadir o abismo!
                    var bevA = new Vector3(topA.x + insetDir.x, topA.y - AbyssBevelDropMeters, topA.z + insetDir.z);
                    var bevB = new Vector3(topB.x + insetDir.x, topB.y - AbyssBevelDropMeters, topB.z + insetDir.z);
                    var botA = new Vector3(bevA.x, dropY, bevA.z);
                    var botB = new Vector3(bevB.x, dropY, bevB.z);

                    AddQuadWithColors(verts, uvs, colors, tris, bevA, topA, topB, bevB, cTop, cTop, cTop, cTop, uvScale, horizontal: false);
                    AddQuadWithColors(verts, uvs, colors, tris, botA, bevA, bevB, botB, cBot, cTop, cTop, cBot, uvScale, horizontal: false);
                }
                else
                {
                    var botA = new Vector3(topA.x, dropY, topA.z);
                    var botB = new Vector3(topB.x, dropY, topB.z);
                    AddQuadWithColors(verts, uvs, colors, tris, botA, topA, topB, botB, cBot, cTop, cTop, cBot, uvScale, horizontal: false);
                }
            }
        }

        private static Color SampleFloorVertexColor(
            float[,] latticeY, int[,] countY, int latW, int latZ,
            int ix, int iz, byte kindByte, float wx, float wz, bool nearWater, float subStep)
        {
            float hc = latticeY[ix, iz];
            float hL = (ix > 0 && countY[ix - 1, iz] > 0) ? latticeY[ix - 1, iz] : hc;
            float hR = (ix < latW - 1 && countY[ix + 1, iz] > 0) ? latticeY[ix + 1, iz] : hc;
            float hD = (iz > 0 && countY[ix, iz - 1] > 0) ? latticeY[ix, iz - 1] : hc;
            float hU = (iz < latZ - 1 && countY[ix, iz + 1] > 0) ? latticeY[ix, iz + 1] : hc;

            float dx = (hR - hL) / (2f * subStep);
            float dz = (hU - hD) / (2f * subStep);
            float slope01 = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) * 1.15f);
            return ComputeSlopeColor(kindByte, wx, wz, slope01, nearWater);
        }

        private static Color ComputeSlopeColor(byte kindByte, float wx, float wz, float slope01, bool nearWater)
        {
            KharDunTerrainSculptRules.ComputeCavernFloorWeights(
                kindByte, wx, wz, slope01, nearWater,
                out float wDry, out float wWet, out float wRubble, out float wScorch);

            float sum = wDry + wWet + wRubble + wScorch;
            if (sum <= 1e-4f) return new Color(1f, 0f, 0f, 0f);
            return new Color(wDry / sum, wWet / sum, wRubble / sum, wScorch / sum);
        }

        private static byte MapCenarioBKindForFloorWeights(KharDunCenarioBTileKind kind)
        {
            switch (kind)
            {
                case KharDunCenarioBTileKind.EntryStairs:
                    return (byte)KharDunCenarioCTileKind.EntryPortal;
                case KharDunCenarioBTileKind.PillarPad:
                case KharDunCenarioBTileKind.CentralIsland:
                case KharDunCenarioBTileKind.PortalAlcove:
                    return (byte)KharDunCenarioCTileKind.EncounterArena;
                case KharDunCenarioBTileKind.TabletPlaza:
                    return (byte)KharDunCenarioCTileKind.CidadeDoKoor;
                default:
                    return (byte)KharDunCenarioCTileKind.Corridor;
            }
        }

        private static float ComputeSocketFlattenFactor(KharDunCenarioBGridData grid, float wx, float wz)
        {
            float minDist = float.MaxValue;
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var s = grid.Sockets[i];
                if (s == null) continue;
                float sx = KharDunCenarioBGridData.GridToWorldX(s.GridX);
                float sz = KharDunCenarioBGridData.GridToWorldZ(s.GridY);
                float d = Vector2.Distance(new Vector2(wx, wz), new Vector2(sx, sz));
                if (d < minDist) minDist = d;
            }
            if (minDist >= 2.8f) return 1f;
            if (minDist <= 0.9f) return 0.15f;
            return Mathf.Lerp(0.15f, 1f, (minDist - 0.9f) / 1.9f);
        }

        private static bool HasNeighborMatching(KharDunCenarioBGridData grid, int gx, int gy, Func<KharDunCenarioBTileKind, bool> pred)
        {
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = gx + dx;
                int ny = gy + dy;
                if (nx < 0 || nx >= KharDunCenarioBGridData.Width || ny < 0 || ny >= KharDunCenarioBGridData.Height)
                    continue;
                if (pred(grid.Kinds[nx, ny])) return true;
            }
            return false;
        }

        private static bool IsNearWaterPool(float gx, float gy, float maxTiles)
        {
            float maxSq = maxTiles * maxTiles;
            for (int i = 0; i < WaterPoolGridCenters.Length; i++)
            {
                float dx = gx - WaterPoolGridCenters[i].x;
                float dy = gy - WaterPoolGridCenters[i].y;
                if (dx * dx + dy * dy <= maxSq) return true;
            }
            return false;
        }

        private void DeactivateLegacyCavBFloorMeshes()
        {
            if (FloorMeshCollider == null || FloorMeshCollider.sharedMesh == null || FloorMeshCollider.sharedMesh.vertexCount == 0)
                return;

            var all = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int deactivated = 0;
            for (int i = 0; i < all.Length; i++)
            {
                var tr = all[i];
                if (tr == null || tr.IsChildOf(transform)) continue;
                if (!IsLegacyWalkableFloorMeshName(tr.name)) continue;

                // Segurança extra: só desativa objetos com MeshFilter/MeshRenderer de chão (nunca sockets/triggers/pilares)
                if (tr.GetComponent<MeshRenderer>() == null) continue;
                tr.gameObject.SetActive(false);
                deactivated++;
            }
            DeactivatedLegacyFloorCount = deactivated;
        }

        public static bool IsLegacyWalkableFloorMeshName(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            for (int i = 0; i < LegacyFloorPrefixes.Length; i++)
            {
                if (objectName.StartsWith(LegacyFloorPrefixes[i], StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private void DressWithDriveAssets(KharDunCenarioBGridData grid)
        {
            DestroyChildByNameSafe(transform, VisualOnlyPropsRootName);
            DestroyChildByNameSafe(transform, SolidPropCollidersRootName);

            var propsRoot = new GameObject(VisualOnlyPropsRootName).transform;
            propsRoot.SetParent(transform, false);

            var collidersRoot = new GameObject(SolidPropCollidersRootName).transform;
            collidersRoot.SetParent(transform, false);
            collidersRoot.localPosition = Vector3.zero;
            collidersRoot.localRotation = Quaternion.identity;
            collidersRoot.localScale = Vector3.one;

            SpawnedPropCount = 0;
            DistinctPropCount = 0;
            SolidPropObjectCount = 0;
            SolidPropColliderCount = 0;

            var placements = BuildCenarioBDrivePlacements();
            var prefabCache = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            var distinctIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < placements.Length; i++)
            {
                var p = placements[i];
                int gx = Mathf.Clamp(Mathf.RoundToInt(p.GridX), 0, KharDunCenarioBGridData.Width - 1);
                int gy = Mathf.Clamp(Mathf.RoundToInt(p.GridY), 0, KharDunCenarioBGridData.Height - 1);

                // Jamais bloqueia a ponte oculta ou posiciona props sobre o topo de paredes ou abismo
                if (grid.Kinds[gx, gy] == KharDunCenarioBTileKind.CrystalBridge) continue;
                if (grid.Kinds[gx, gy] == KharDunCenarioBTileKind.AbyssPrecipice) continue;
                if (grid.Kinds[gx, gy] == KharDunCenarioBTileKind.CavernWall) continue;

                if (!p.SkipSocketClearance && IsTooCloseToAnySocket(grid, p.GridX, p.GridY, 2.0f))
                    continue;

                GameObject prefab = ResolveDrivePrefabWithFallback(p.AssetId, prefabCache, out string resolvedPath);
                if (prefab == null) continue;

                float wx = KharDunCenarioBGridData.GridToWorldX(p.GridX);
                float wz = KharDunCenarioBGridData.GridToWorldZ(p.GridY);
                bool lockTransform = IsSymmetryLockedProp(p.AssetId);
                bool organicTilt = IsOrganicTiltProp(p.AssetId);

                int h = ComputeDeterministicPropHash(p.InstanceId, i);
                float u0 = (h & 0xFF) / 255f;
                float u1 = ((h >> 8) & 0xFF) / 255f;
                float u2 = ((h >> 16) & 0xFF) / 255f;
                float u3 = ((h >> 24) & 0x7F) / 127f;

                float scaleJitter = lockTransform ? 1f : Mathf.Lerp(0.84f, 1.16f, u0); // ±16%
                float yawJitter = lockTransform ? 0f : Mathf.Lerp(-12f, 12f, u1);
                float tiltMax = lockTransform ? 0f : (organicTilt ? 6f : 2f); // ±6° em orgânicos/rochas/cristais
                float pitch = Mathf.Lerp(-tiltMax, tiltMax, u2);
                float roll = Mathf.Lerp(-tiltMax, tiltMax, u3);

                if (!lockTransform)
                {
                    float jx = Mathf.Lerp(-0.28f, 0.28f, ((h >> 4) & 0xFF) / 255f);
                    float jz = Mathf.Lerp(-0.28f, 0.28f, ((h >> 12) & 0xFF) / 255f);
                    float candX = wx + jx;
                    float candZ = wz + jz;
                    float candGx = candX / KharDunCenarioBGridData.TileSizeMeters - 0.5f;
                    float candGy = (KharDunCenarioBGridData.Height - 1) - (candZ / KharDunCenarioBGridData.TileSizeMeters - 0.5f);
                    int cgx = Mathf.Clamp(Mathf.RoundToInt(candGx), 0, KharDunCenarioBGridData.Width - 1);
                    int cgy = Mathf.Clamp(Mathf.RoundToInt(candGy), 0, KharDunCenarioBGridData.Height - 1);
                    var ck = grid.Kinds[cgx, cgy];
                    bool tileValid = ck != KharDunCenarioBTileKind.CrystalBridge
                        && ck != KharDunCenarioBTileKind.AbyssPrecipice
                        && ck != KharDunCenarioBTileKind.CavernWall;
                    if (tileValid && (p.SkipSocketClearance || !IsTooCloseToAnySocket(grid, candGx, candGy, 1.85f)))
                    {
                        wx = candX;
                        wz = candZ;
                        gx = cgx;
                        gy = cgy;
                    }
                }

                float floorY = SampleSculptedFloorY(wx, wz, grid.GetWorldYAt(gx, gy));
                var pos = new Vector3(wx, floorY + p.VerticalOffsetMeters, wz);

                var inst = Instantiate(prefab, pos, Quaternion.Euler(pitch, p.YawDeg + yawJitter, roll), propsRoot);
                inst.name = p.InstanceId;

                // Remove colisores importados do FBX visual; colisores fisicos reais ficam em CavB_DrivePropColliders (Layer 6).
                StripCollidersSafe(inst);
                UpgradeMaterialsIfNeeded(inst, resolvedPath);
                ScaleAndGround(inst.transform, floorY + p.VerticalOffsetMeters, p.TargetHeightMeters * scaleJitter);

                bool isSolid = KharDunPhase1DriveAssetCatalog.TryGet(p.AssetId, out var entry)
                               && entry != null && entry.IsSolidProp;
                if (isSolid)
                {
                    int addedCols = AddSolidPropColliders(collidersRoot, inst, p.InstanceId, p.AssetId);
                    if (addedCols > 0)
                    {
                        SolidPropObjectCount++;
                        SolidPropColliderCount += addedCols;
                    }
                }

                if (p.AddWarmLight && !PerformanceProfile.IsLowSpec)
                {
                    var lg = new GameObject($"Light_{p.InstanceId}");
                    lg.transform.SetParent(inst.transform, true);
                    lg.transform.position = new Vector3(wx, floorY + Mathf.Min(2.4f, p.TargetHeightMeters * scaleJitter * 0.9f), wz);
                    var l = lg.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = p.LightColor;
                    l.intensity = p.LightIntensity;
                    l.range = p.LightRange;
                    l.shadows = LightShadows.None;
                    var env = lg.AddComponent<KharDunEnvLight>();
                    env.LightMode = KharDunEnvLight.Mode.Torch;
                    env.BaseIntensity = p.LightIntensity;
                    env.BaseRange = p.LightRange;
                    env.PulseAmount = 0.08f;
                    env.Priority = 1.6f;
                }

                distinctIds.Add(p.AssetId);
                SpawnedPropCount++;
            }

            DistinctPropCount = distinctIds.Count;
            Physics.SyncTransforms();
        }

        private static bool IsSymmetryLockedProp(string assetId)
        {
            return string.Equals(assetId, "eg_cave_sanctuary_arch", StringComparison.OrdinalIgnoreCase)
                || string.Equals(assetId, "int_ritual_altar_dais", StringComparison.OrdinalIgnoreCase)
                || string.Equals(assetId, "int_wall_carved_4m", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsOrganicTiltProp(string assetId)
        {
            if (string.IsNullOrEmpty(assetId)) return false;
            return assetId.IndexOf("rubble", StringComparison.OrdinalIgnoreCase) >= 0
                || assetId.IndexOf("boulder", StringComparison.OrdinalIgnoreCase) >= 0
                || assetId.IndexOf("stalactite", StringComparison.OrdinalIgnoreCase) >= 0
                || assetId.IndexOf("crystal", StringComparison.OrdinalIgnoreCase) >= 0
                || assetId.IndexOf("mushroom", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int ComputeDeterministicPropHash(string id, int index)
        {
            unchecked
            {
                int hash = 23 + index * 37;
                if (!string.IsNullOrEmpty(id))
                {
                    for (int i = 0; i < id.Length; i++)
                        hash = hash * 31 + id[i];
                }
                hash ^= hash << 13;
                hash ^= hash >> 17;
                hash ^= hash << 5;
                return hash & 0x7FFFFFFF;
            }
        }

        /// <summary>Snapshot somente-leitura das posições Drive planejadas (usado pelos testes EditMode de integridade).</summary>
        public static (string InstanceId, string AssetId, float GridX, float GridY, float TargetHeightMeters)[] GetPlannedPlacementsForAudit()
        {
            var src = BuildCenarioBDrivePlacements();
            var result = new (string, string, float, float, float)[src.Length];
            for (int i = 0; i < src.Length; i++)
                result[i] = (src[i].InstanceId, src[i].AssetId, src[i].GridX, src[i].GridY, src[i].TargetHeightMeters);
            return result;
        }

        private static DrivePropPlacement[] BuildCenarioBDrivePlacements()
        {
            var warmFlame = new Color(1.00f, 0.68f, 0.30f);
            var mysticViolet = new Color(0.74f, 0.44f, 1.00f);

            return new[]
            {
                // --- Arcos de Santuário (Entrada Leste e Alcova do Portal Oculto Oeste) ---
                new DrivePropPlacement { InstanceId = "CavB_Arch_PortalWest", AssetId = "eg_cave_sanctuary_arch", GridX = 6.2f, GridY = 15.0f, YawDeg = 90f, TargetHeightMeters = 6.2f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_Arch_EntryEast", AssetId = "eg_cave_sanctuary_arch", GridX = 38.0f, GridY = 15.0f, YawDeg = -90f, TargetHeightMeters = 5.8f, VerticalOffsetMeters = -0.10f },

                // --- Altar/Dais ritual centralizado sob Socket_CrystalPedestal (16, 15) na Ilha Central ---
                new DrivePropPlacement { InstanceId = "CavB_Altar_CentralIsland", AssetId = "int_ritual_altar_dais", GridX = 16.0f, GridY = 15.0f, YawDeg = 90f, TargetHeightMeters = 0.56f, VerticalOffsetMeters = -0.16f, SkipSocketClearance = true },

                // --- Braseiros rituais em pé (Entrada, Praça da Placa e Alcova do Portal; calibrados para não estourar a pedra da Placa) ---
                new DrivePropPlacement { InstanceId = "CavB_Brazier_TabletN", AssetId = "int_standing_brazier_fire", GridX = 34.0f, GridY = 12.6f, YawDeg = 0f, TargetHeightMeters = 1.95f, VerticalOffsetMeters = -0.04f, AddWarmLight = true, LightColor = warmFlame, LightIntensity = 3.6f, LightRange = 9.0f },
                new DrivePropPlacement { InstanceId = "CavB_Brazier_TabletS", AssetId = "int_standing_brazier_fire", GridX = 34.0f, GridY = 18.4f, YawDeg = 180f, TargetHeightMeters = 1.95f, VerticalOffsetMeters = -0.04f, AddWarmLight = true, LightColor = warmFlame, LightIntensity = 3.6f, LightRange = 9.0f },
                new DrivePropPlacement { InstanceId = "CavB_Brazier_PortalN", AssetId = "int_standing_brazier_fire", GridX = 6.6f, GridY = 12.2f, YawDeg = 45f, TargetHeightMeters = 1.95f, VerticalOffsetMeters = -0.04f, AddWarmLight = true, LightColor = mysticViolet, LightIntensity = 4.2f, LightRange = 9.5f },
                new DrivePropPlacement { InstanceId = "CavB_Brazier_PortalS", AssetId = "int_standing_brazier_fire", GridX = 6.6f, GridY = 17.8f, YawDeg = 135f, TargetHeightMeters = 1.95f, VerticalOffsetMeters = -0.04f, AddWarmLight = true, LightColor = mysticViolet, LightIntensity = 4.2f, LightRange = 9.5f },

                // --- Arandelas com correntes em colunas nas extremidades ---
                new DrivePropPlacement { InstanceId = "CavB_Sconce_EntryN", AssetId = "int_chained_column_sconce", GridX = 41.2f, GridY = 13.1f, YawDeg = -90f, TargetHeightMeters = 3.2f, VerticalOffsetMeters = -0.05f },
                new DrivePropPlacement { InstanceId = "CavB_Sconce_EntryS", AssetId = "int_chained_column_sconce", GridX = 41.2f, GridY = 17.9f, YawDeg = -90f, TargetHeightMeters = 3.2f, VerticalOffsetMeters = -0.05f },
                new DrivePropPlacement { InstanceId = "CavB_Sconce_PortalNW", AssetId = "int_chained_column_sconce", GridX = 3.2f, GridY = 12.3f, YawDeg = 90f, TargetHeightMeters = 3.2f, VerticalOffsetMeters = -0.05f },
                new DrivePropPlacement { InstanceId = "CavB_Sconce_PortalSW", AssetId = "int_chained_column_sconce", GridX = 3.2f, GridY = 17.7f, YawDeg = 90f, TargetHeightMeters = 3.2f, VerticalOffsetMeters = -0.05f },

                // --- Braseiros de pedra santuário ladeando os 4 Pilares do Enigma e a Ilha Central ---
                new DrivePropPlacement { InstanceId = "CavB_SanctBrazier_NE", AssetId = "kd_sanctuary_braziers", GridX = 27.8f, GridY = 5.4f, YawDeg = 210f, TargetHeightMeters = 1.65f, VerticalOffsetMeters = -0.04f, AddWarmLight = true, LightColor = warmFlame, LightIntensity = 3.8f, LightRange = 8.5f },
                new DrivePropPlacement { InstanceId = "CavB_SanctBrazier_SE", AssetId = "kd_sanctuary_braziers", GridX = 27.8f, GridY = 25.6f, YawDeg = 330f, TargetHeightMeters = 1.65f, VerticalOffsetMeters = -0.04f, AddWarmLight = true, LightColor = warmFlame, LightIntensity = 3.8f, LightRange = 8.5f },
                new DrivePropPlacement { InstanceId = "CavB_SanctBrazier_NW", AssetId = "kd_sanctuary_braziers", GridX = 12.6f, GridY = 6.0f, YawDeg = 140f, TargetHeightMeters = 1.65f, VerticalOffsetMeters = -0.04f, AddWarmLight = true, LightColor = warmFlame, LightIntensity = 3.8f, LightRange = 8.5f },
                new DrivePropPlacement { InstanceId = "CavB_SanctBrazier_SW", AssetId = "kd_sanctuary_braziers", GridX = 12.6f, GridY = 25.0f, YawDeg = 40f, TargetHeightMeters = 1.65f, VerticalOffsetMeters = -0.04f, AddWarmLight = true, LightColor = warmFlame, LightIntensity = 3.8f, LightRange = 8.5f },
                new DrivePropPlacement { InstanceId = "CavB_SanctBrazier_IslandE1", AssetId = "kd_sanctuary_braziers", GridX = 22.8f, GridY = 12.6f, YawDeg = -90f, TargetHeightMeters = 1.55f, VerticalOffsetMeters = -0.04f },
                new DrivePropPlacement { InstanceId = "CavB_SanctBrazier_IslandE2", AssetId = "kd_sanctuary_braziers", GridX = 22.8f, GridY = 18.4f, YawDeg = -90f, TargetHeightMeters = 1.55f, VerticalOffsetMeters = -0.04f },

                // --- Veios de cristal em piso seco (fora das poças e sem invadir os paredões) ---
                new DrivePropPlacement { InstanceId = "CavB_WallVein_North1", AssetId = "cav_crystal_wall_vein", GridX = 19.3f, GridY = 6.8f, YawDeg = 180f, TargetHeightMeters = 3.8f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallVein_South1", AssetId = "cav_crystal_wall_vein", GridX = 19.3f, GridY = 24.2f, YawDeg = 0f, TargetHeightMeters = 3.8f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallVein_EastN", AssetId = "cav_crystal_wall_vein", GridX = 30.8f, GridY = 9.8f, YawDeg = -135f, TargetHeightMeters = 3.5f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallVein_EastS", AssetId = "cav_crystal_wall_vein", GridX = 30.8f, GridY = 21.2f, YawDeg = -45f, TargetHeightMeters = 3.5f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallVein_WestN", AssetId = "cav_crystal_wall_vein", GridX = 6.2f, GridY = 10.2f, YawDeg = 135f, TargetHeightMeters = 3.6f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallVein_WestS", AssetId = "cav_crystal_wall_vein", GridX = 6.2f, GridY = 20.8f, YawDeg = 45f, TargetHeightMeters = 3.6f, VerticalOffsetMeters = -0.10f },

                // --- Saias de desabamento/rocha assentadas no piso andável junto aos paredões externos ---
                new DrivePropPlacement { InstanceId = "CavB_RubbleSkirt_N", AssetId = "cav_rubble_cavein_skirt", GridX = 25.2f, GridY = 4.4f, YawDeg = 175f, TargetHeightMeters = 2.1f, VerticalOffsetMeters = -0.12f },
                new DrivePropPlacement { InstanceId = "CavB_RubbleSkirt_S", AssetId = "cav_rubble_cavein_skirt", GridX = 16.5f, GridY = 26.8f, YawDeg = 5f, TargetHeightMeters = 2.1f, VerticalOffsetMeters = -0.12f },
                new DrivePropPlacement { InstanceId = "CavB_RubbleSkirt_NE", AssetId = "cav_rubble_cavein_skirt", GridX = 30.9f, GridY = 6.6f, YawDeg = -140f, TargetHeightMeters = 1.9f, VerticalOffsetMeters = -0.12f },
                new DrivePropPlacement { InstanceId = "CavB_RubbleSkirt_SE", AssetId = "cav_rubble_cavein_skirt", GridX = 30.9f, GridY = 24.4f, YawDeg = -40f, TargetHeightMeters = 1.9f, VerticalOffsetMeters = -0.12f },
                new DrivePropPlacement { InstanceId = "CavB_RubbleSkirt_NW", AssetId = "cav_rubble_cavein_skirt", GridX = 9.0f, GridY = 8.0f, YawDeg = 125f, TargetHeightMeters = 2.0f, VerticalOffsetMeters = -0.12f },
                new DrivePropPlacement { InstanceId = "CavB_RubbleSkirt_SW", AssetId = "cav_rubble_cavein_skirt", GridX = 9.0f, GridY = 23.0f, YawDeg = 55f, TargetHeightMeters = 2.0f, VerticalOffsetMeters = -0.12f },

                // --- Colunas de estalactites nos cantos externos do anel (fora da linha de visão da Praça da Placa) ---
                new DrivePropPlacement { InstanceId = "CavB_StalactiteCol_N", AssetId = "cav_pillar_stalactite_col", GridX = 16.0f, GridY = 4.3f, YawDeg = 18f, TargetHeightMeters = 7.8f, VerticalOffsetMeters = -0.16f },
                new DrivePropPlacement { InstanceId = "CavB_StalactiteCol_S", AssetId = "cav_pillar_stalactite_col", GridX = 25.0f, GridY = 26.8f, YawDeg = -22f, TargetHeightMeters = 7.8f, VerticalOffsetMeters = -0.16f },
                new DrivePropPlacement { InstanceId = "CavB_StalactiteCol_ENE", AssetId = "cav_pillar_stalactite_col", GridX = 31.2f, GridY = 8.2f, YawDeg = 64f, TargetHeightMeters = 6.2f, VerticalOffsetMeters = -0.14f },
                new DrivePropPlacement { InstanceId = "CavB_StalactiteCol_ESE", AssetId = "cav_pillar_stalactite_col", GridX = 31.2f, GridY = 22.8f, YawDeg = -54f, TargetHeightMeters = 6.2f, VerticalOffsetMeters = -0.14f },

                // --- Cristais iridescentes & violetas (PortalN/S simétricos em relação a Socket_Portal_ToCenarioC (4, 15)) ---
                new DrivePropPlacement { InstanceId = "CavB_CrystalIrid_IslandN", AssetId = "kd_crystal_iridescent", GridX = 19.4f, GridY = 11.4f, YawDeg = 35f, TargetHeightMeters = 2.4f, VerticalOffsetMeters = -0.08f },
                new DrivePropPlacement { InstanceId = "CavB_CrystalIrid_IslandS", AssetId = "kd_crystal_iridescent", GridX = 19.4f, GridY = 19.6f, YawDeg = -140f, TargetHeightMeters = 2.4f, VerticalOffsetMeters = -0.08f },
                new DrivePropPlacement { InstanceId = "CavB_CrystalIrid_OuterN", AssetId = "kd_crystal_iridescent", GridX = 22.8f, GridY = 6.8f, YawDeg = 15f, TargetHeightMeters = 2.6f, VerticalOffsetMeters = -0.08f },
                new DrivePropPlacement { InstanceId = "CavB_CrystalIrid_OuterS", AssetId = "kd_crystal_iridescent", GridX = 22.8f, GridY = 24.2f, YawDeg = 165f, TargetHeightMeters = 2.6f, VerticalOffsetMeters = -0.08f },
                new DrivePropPlacement { InstanceId = "CavB_CrystalViolet_PortalN", AssetId = "kd_crystal_violet", GridX = 4.8f, GridY = 13.5f, YawDeg = 85f, TargetHeightMeters = 2.5f, VerticalOffsetMeters = -0.08f },
                new DrivePropPlacement { InstanceId = "CavB_CrystalViolet_PortalS", AssetId = "kd_crystal_violet", GridX = 4.8f, GridY = 16.5f, YawDeg = 95f, TargetHeightMeters = 2.5f, VerticalOffsetMeters = -0.08f },
                new DrivePropPlacement { InstanceId = "CavB_CrystalViolet_NW", AssetId = "kd_crystal_violet", GridX = 9.6f, GridY = 9.2f, YawDeg = 120f, TargetHeightMeters = 2.3f, VerticalOffsetMeters = -0.08f },
                new DrivePropPlacement { InstanceId = "CavB_CrystalViolet_SW", AssetId = "kd_crystal_violet", GridX = 9.6f, GridY = 21.8f, YawDeg = 60f, TargetHeightMeters = 2.3f, VerticalOffsetMeters = -0.08f },

                // --- Ânforas místicas com velas ---
                new DrivePropPlacement { InstanceId = "CavB_Amphora_TabletNE", AssetId = "clt_mystic_amphora_candles", GridX = 35.2f, GridY = 13.8f, YawDeg = 20f, TargetHeightMeters = 1.05f, VerticalOffsetMeters = -0.03f },
                new DrivePropPlacement { InstanceId = "CavB_Amphora_TabletSE", AssetId = "clt_mystic_amphora_candles", GridX = 35.6f, GridY = 17.4f, YawDeg = -35f, TargetHeightMeters = 1.05f, VerticalOffsetMeters = -0.03f },
                new DrivePropPlacement { InstanceId = "CavB_Amphora_IslandNW", AssetId = "clt_mystic_amphora_candles", GridX = 14.2f, GridY = 13.6f, YawDeg = 50f, TargetHeightMeters = 1.05f, VerticalOffsetMeters = -0.03f },
                new DrivePropPlacement { InstanceId = "CavB_Amphora_IslandSW", AssetId = "clt_mystic_amphora_candles", GridX = 14.2f, GridY = 17.4f, YawDeg = -50f, TargetHeightMeters = 1.05f, VerticalOffsetMeters = -0.03f },

                // --- Cogumelos bioluminescentes nas margens úmidas das 7 poças ---
                new DrivePropPlacement { InstanceId = "CavB_Mushroom_N1", AssetId = "kd_mushroom_cluster", GridX = 18.2f, GridY = 4.2f, YawDeg = 25f, TargetHeightMeters = 0.85f, VerticalOffsetMeters = -0.04f },
                new DrivePropPlacement { InstanceId = "CavB_Mushroom_N2", AssetId = "kd_mushroom_cluster", GridX = 23.2f, GridY = 5.2f, YawDeg = 115f, TargetHeightMeters = 0.78f, VerticalOffsetMeters = -0.04f },
                new DrivePropPlacement { InstanceId = "CavB_Mushroom_S1", AssetId = "kd_mushroom_cluster", GridX = 17.8f, GridY = 25.6f, YawDeg = -45f, TargetHeightMeters = 0.86f, VerticalOffsetMeters = -0.04f },
                new DrivePropPlacement { InstanceId = "CavB_Mushroom_S2", AssetId = "kd_mushroom_cluster", GridX = 22.8f, GridY = 26.4f, YawDeg = 160f, TargetHeightMeters = 0.75f, VerticalOffsetMeters = -0.04f },
                new DrivePropPlacement { InstanceId = "CavB_Mushroom_IslandE", AssetId = "kd_mushroom_cluster", GridX = 25.4f, GridY = 14.2f, YawDeg = 80f, TargetHeightMeters = 0.82f, VerticalOffsetMeters = -0.04f },
                new DrivePropPlacement { InstanceId = "CavB_Mushroom_NW", AssetId = "kd_mushroom_cluster", GridX = 9.6f, GridY = 10.6f, YawDeg = 15f, TargetHeightMeters = 0.82f, VerticalOffsetMeters = -0.04f },
                new DrivePropPlacement { InstanceId = "CavB_Mushroom_SW", AssetId = "kd_mushroom_cluster", GridX = 9.6f, GridY = 20.4f, YawDeg = -70f, TargetHeightMeters = 0.82f, VerticalOffsetMeters = -0.04f },
                new DrivePropPlacement { InstanceId = "CavB_Mushroom_EN", AssetId = "kd_mushroom_cluster", GridX = 34.4f, GridY = 10.2f, YawDeg = 195f, TargetHeightMeters = 0.76f, VerticalOffsetMeters = -0.04f },
                new DrivePropPlacement { InstanceId = "CavB_Mushroom_ES", AssetId = "kd_mushroom_cluster", GridX = 34.4f, GridY = 20.8f, YawDeg = 55f, TargetHeightMeters = 0.76f, VerticalOffsetMeters = -0.04f },

                // --- Acabamento rochoso orgânico na borda andável do precipício (sem flutuar sobre o abismo) ---
                new DrivePropPlacement { InstanceId = "CavB_AbyssRimRock_NE1", AssetId = "kd_boulder_namaq_02", GridX = 24.2f, GridY = 11.4f, YawDeg = 32f, TargetHeightMeters = 0.78f, VerticalOffsetMeters = -0.22f },
                new DrivePropPlacement { InstanceId = "CavB_AbyssRimRock_SE1", AssetId = "kd_boulder_namaq_05", GridX = 24.2f, GridY = 19.6f, YawDeg = 148f, TargetHeightMeters = 0.72f, VerticalOffsetMeters = -0.20f },
                new DrivePropPlacement { InstanceId = "CavB_AbyssRimRock_NW1", AssetId = "kd_boulder_namaq_05", GridX = 12.8f, GridY = 8.0f, YawDeg = 74f, TargetHeightMeters = 0.82f, VerticalOffsetMeters = -0.24f },
                new DrivePropPlacement { InstanceId = "CavB_AbyssRimRock_SW1", AssetId = "kd_boulder_namaq_02", GridX = 12.8f, GridY = 23.0f, YawDeg = 212f, TargetHeightMeters = 0.80f, VerticalOffsetMeters = -0.24f },
                new DrivePropPlacement { InstanceId = "CavB_AbyssRimRock_OuterN", AssetId = "kd_boulder_namaq_02", GridX = 26.8f, GridY = 7.4f, YawDeg = 118f, TargetHeightMeters = 0.88f, VerticalOffsetMeters = -0.28f },
                new DrivePropPlacement { InstanceId = "CavB_AbyssRimRock_OuterS", AssetId = "kd_boulder_namaq_05", GridX = 26.6f, GridY = 23.6f, YawDeg = 265f, TargetHeightMeters = 0.86f, VerticalOffsetMeters = -0.28f },

                // --- Painéis esculpidos (int_wall_carved_4m, antes não usado) emoldurando entradas e arcos internos ---
                new DrivePropPlacement { InstanceId = "CavB_CarvedWall_North", AssetId = "int_wall_carved_4m", GridX = 20.2f, GridY = 3.2f, YawDeg = 180f, TargetHeightMeters = 4.2f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_CarvedWall_South", AssetId = "int_wall_carved_4m", GridX = 20.8f, GridY = 27.8f, YawDeg = 0f, TargetHeightMeters = 4.2f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_CarvedWall_EntryN", AssetId = "int_wall_carved_4m", GridX = 40.3f, GridY = 13.0f, YawDeg = 180f, TargetHeightMeters = 3.9f, VerticalOffsetMeters = -0.08f },
                new DrivePropPlacement { InstanceId = "CavB_CarvedWall_EntryS", AssetId = "int_wall_carved_4m", GridX = 40.7f, GridY = 18.0f, YawDeg = 0f, TargetHeightMeters = 3.9f, VerticalOffsetMeters = -0.08f },
                new DrivePropPlacement { InstanceId = "CavB_CarvedWall_PortalN", AssetId = "int_wall_carved_4m", GridX = 4.6f, GridY = 12.1f, YawDeg = 180f, TargetHeightMeters = 4.0f, VerticalOffsetMeters = -0.08f },
                new DrivePropPlacement { InstanceId = "CavB_CarvedWall_PortalS", AssetId = "int_wall_carved_4m", GridX = 4.8f, GridY = 18.9f, YawDeg = 0f, TargetHeightMeters = 4.0f, VerticalOffsetMeters = -0.08f },

                // --- Transição parede→piso extra com clt_wall_rubble_skirt_4m ---
                new DrivePropPlacement { InstanceId = "CavB_WallRubble_N1", AssetId = "clt_wall_rubble_skirt_4m", GridX = 14.0f, GridY = 4.4f, YawDeg = 172f, TargetHeightMeters = 1.65f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallRubble_N2", AssetId = "clt_wall_rubble_skirt_4m", GridX = 23.0f, GridY = 3.5f, YawDeg = 186f, TargetHeightMeters = 1.55f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallRubble_S1", AssetId = "clt_wall_rubble_skirt_4m", GridX = 14.0f, GridY = 26.6f, YawDeg = 8f, TargetHeightMeters = 1.70f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallRubble_S2", AssetId = "clt_wall_rubble_skirt_4m", GridX = 27.0f, GridY = 26.4f, YawDeg = -10f, TargetHeightMeters = 1.60f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallRubble_E1", AssetId = "clt_wall_rubble_skirt_4m", GridX = 35.8f, GridY = 12.2f, YawDeg = -125f, TargetHeightMeters = 1.50f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallRubble_E2", AssetId = "clt_wall_rubble_skirt_4m", GridX = 35.8f, GridY = 18.8f, YawDeg = -55f, TargetHeightMeters = 1.55f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallRubble_W1", AssetId = "clt_wall_rubble_skirt_4m", GridX = 7.8f, GridY = 10.6f, YawDeg = 128f, TargetHeightMeters = 1.65f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallRubble_W2", AssetId = "clt_wall_rubble_skirt_4m", GridX = 7.8f, GridY = 20.4f, YawDeg = 52f, TargetHeightMeters = 1.60f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallRubble_NE", AssetId = "clt_wall_rubble_skirt_4m", GridX = 32.4f, GridY = 7.6f, YawDeg = -148f, TargetHeightMeters = 1.55f, VerticalOffsetMeters = -0.10f },
                new DrivePropPlacement { InstanceId = "CavB_WallRubble_SE", AssetId = "clt_wall_rubble_skirt_4m", GridX = 32.4f, GridY = 23.4f, YawDeg = -32f, TargetHeightMeters = 1.60f, VerticalOffsetMeters = -0.10f }
            };
        }

        private static GameObject ResolveDrivePrefabWithFallback(
            string assetId,
            Dictionary<string, GameObject> cache,
            out string resolvedPath)
        {
            resolvedPath = null;
            if (string.IsNullOrEmpty(assetId)) return null;

            string primaryPath = null;
            string fallbackPath = null;
            if (KharDunPhase1DriveAssetCatalog.TryGet(assetId, out var entry) && entry != null)
            {
                primaryPath = entry.ResourcesModelPath;
                fallbackPath = entry.FallbackResourcesPath;
            }
            else
            {
                primaryPath = KharDunPhase1DriveAssetCatalog.GetResourcesPath(assetId);
                fallbackPath = KharDunPhase1DriveAssetCatalog.GetFallbackResourcesPath(assetId);
            }

            if (!string.IsNullOrEmpty(primaryPath))
            {
                if (!cache.TryGetValue(primaryPath, out var prefab))
                {
                    prefab = Resources.Load<GameObject>(primaryPath);
                    cache[primaryPath] = prefab;
                }
                if (prefab != null)
                {
                    resolvedPath = primaryPath;
                    return prefab;
                }
            }

            if (!string.IsNullOrEmpty(fallbackPath))
            {
                if (!cache.TryGetValue(fallbackPath, out var fbPrefab))
                {
                    fbPrefab = Resources.Load<GameObject>(fallbackPath);
                    cache[fallbackPath] = fbPrefab;
                }
                if (fbPrefab != null)
                {
                    resolvedPath = fallbackPath;
                    return fbPrefab;
                }
            }

            return null;
        }

        private static bool IsTooCloseToAnySocket(KharDunCenarioBGridData grid, float gx, float gy, float minMeters)
        {
            float wx = KharDunCenarioBGridData.GridToWorldX(gx);
            float wz = KharDunCenarioBGridData.GridToWorldZ(gy);
            float minSq = minMeters * minMeters;
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var s = grid.Sockets[i];
                if (s == null) continue;
                float sx = KharDunCenarioBGridData.GridToWorldX(s.GridX);
                float sz = KharDunCenarioBGridData.GridToWorldZ(s.GridY);
                float dx = wx - sx;
                float dz = wz - sz;
                if (dx * dx + dz * dz < minSq) return true;
            }
            return false;
        }

        private static float SampleSculptedFloorY(float wx, float wz, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(wx, fallbackY + 3.2f, wz), Vector3.down, out var hit, 6.4f, 1, QueryTriggerInteraction.Ignore)
                && hit.normal.y > 0.6f
                && Mathf.Abs(hit.point.y - fallbackY) < 1.25f)
            {
                return hit.point.y;
            }
            return fallbackY;
        }

        private static void ScaleAndGround(Transform tr, float targetBottomY, float targetHeightMeters)
        {
            if (tr == null) return;
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(tr, targetHeightMeters);
            Physics.SyncTransforms();

            var rends = tr.GetComponentsInChildren<Renderer>(true);
            bool any = false;
            Bounds bounds = default;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (!any) { bounds = rends[i].bounds; any = true; }
                else bounds.Encapsulate(rends[i].bounds);
            }
            if (any)
                tr.position += new Vector3(0f, targetBottomY - bounds.min.y, 0f);
        }

        private static void StripCollidersSafe(GameObject go)
        {
            if (go == null) return;
            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null) continue;
                c.enabled = false;
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
        }

        private static void DestroyChildByNameSafe(Transform parent, string childName)
        {
            if (parent == null || string.IsNullOrEmpty(childName)) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child == null || !string.Equals(child.name, childName, StringComparison.Ordinal))
                    continue;
                DestroyObjectSafe(child.gameObject);
            }
        }

        private static void DestroyObjectSafe(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private static string SanitizeColliderHostName(string instanceId)
        {
            string safe = string.IsNullOrEmpty(instanceId) ? "SolidProp" : instanceId;
            // Evita o token "skirt" de SolidWorldPropColliders.StrongGroundTokens para que
            // CharacterCollisionSweep nao trate as saias de desabamento como piso caminhavel.
            safe = safe.Replace("Skirt", "CaveIn").Replace("skirt", "cavein");
            return "CavBCol_" + safe;
        }

        private static bool IsCapsuleSolidAsset(string assetId)
        {
            if (string.IsNullOrEmpty(assetId)) return false;
            return string.Equals(assetId, "int_standing_brazier_fire", StringComparison.OrdinalIgnoreCase)
                || string.Equals(assetId, "int_chained_column_sconce", StringComparison.OrdinalIgnoreCase)
                || string.Equals(assetId, "cav_pillar_stalactite_col", StringComparison.OrdinalIgnoreCase)
                || string.Equals(assetId, "kd_crystal_iridescent", StringComparison.OrdinalIgnoreCase)
                || string.Equals(assetId, "kd_crystal_violet", StringComparison.OrdinalIgnoreCase)
                || string.Equals(assetId, "clt_mystic_amphora_candles", StringComparison.OrdinalIgnoreCase);
        }

        private static int AddSolidPropColliders(Transform collidersRoot, GameObject inst, string instanceId, string assetId)
        {
            if (collidersRoot == null || inst == null) return 0;

            if (!TryComputeLocalMeshBounds(inst.transform, out Bounds lb)
                && !TryComputeLocalRendererBounds(inst.transform, out lb))
            {
                return 0;
            }

            Vector3 ls = inst.transform.lossyScale;
            float sx = Mathf.Max(1e-4f, Mathf.Abs(ls.x));
            float sy = Mathf.Max(1e-4f, Mathf.Abs(ls.y));
            float sz = Mathf.Max(1e-4f, Mathf.Abs(ls.z));
            float wx = lb.size.x * sx;
            float wy = lb.size.y * sy;
            float wz = lb.size.z * sz;
            if (wx < 0.08f && wz < 0.08f) return 0;

            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            Vector3 worldBottomCenter = inst.transform.TransformPoint(new Vector3(lb.center.x, lb.min.y, lb.center.z));

            var host = new GameObject(SanitizeColliderHostName(instanceId));
            host.layer = obstacleLayer;
            host.transform.SetParent(collidersRoot, false);
            host.transform.SetPositionAndRotation(worldBottomCenter, inst.transform.rotation);
            host.transform.localScale = Vector3.one;

            // Arcos de santuario (oeste e leste): 2 BoxColliders apenas nas colunas laterais, mantendo o vao central livre.
            if (string.Equals(assetId, "eg_cave_sanctuary_arch", StringComparison.OrdinalIgnoreCase))
            {
                bool wideAlongX = wx >= wz;
                float spanW = wideAlongX ? wx : wz;
                float depthW = wideAlongX ? wz : wx;
                if (spanW < 1.85f)
                {
                    DestroyObjectSafe(host);
                    return 0;
                }

                float jambWorldW = Mathf.Clamp(spanW * 0.20f, 0.32f, 1.45f);
                float jambWorldD = Mathf.Clamp(depthW * 0.65f, 0.32f, 1.50f);
                float jambWorldH = Mathf.Max(2.2f, wy);

                for (int side = -1; side <= 1; side += 2)
                {
                    var box = host.AddComponent<BoxCollider>();
                    if (wideAlongX)
                    {
                        box.size = new Vector3(jambWorldW, jambWorldH, jambWorldD);
                        box.center = new Vector3(side * (wx * 0.5f - jambWorldW * 0.5f), jambWorldH * 0.5f, 0f);
                    }
                    else
                    {
                        box.size = new Vector3(jambWorldD, jambWorldH, jambWorldW);
                        box.center = new Vector3(0f, jambWorldH * 0.5f, side * (wz * 0.5f - jambWorldW * 0.5f));
                    }
                }
                return 2;
            }

            float effectiveWorldH = Mathf.Max(1.45f, wy);

            if (IsCapsuleSolidAsset(assetId))
            {
                float footprintFactor = (string.Equals(assetId, "cav_pillar_stalactite_col", StringComparison.OrdinalIgnoreCase)
                                         || (!string.IsNullOrEmpty(assetId) && assetId.StartsWith("kd_crystal_", StringComparison.OrdinalIgnoreCase)))
                    ? 0.36f
                    : 0.34f;
                float worldRadius = Mathf.Clamp(Mathf.Min(wx, wz) * footprintFactor, 0.24f, 1.65f);
                float worldCapH = Mathf.Max(effectiveWorldH, worldRadius * 2f + 0.08f);
                var cap = host.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.radius = worldRadius;
                cap.height = worldCapH;
                cap.center = new Vector3(0f, worldCapH * 0.5f, 0f);
                return 1;
            }

            float inset = (string.Equals(assetId, "cav_rubble_cavein_skirt", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(assetId, "clt_wall_rubble_skirt_4m", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(assetId, "cav_crystal_wall_vein", StringComparison.OrdinalIgnoreCase))
                ? 0.82f
                : 0.86f;
            var solidBox = host.AddComponent<BoxCollider>();
            solidBox.size = new Vector3(
                Mathf.Max(0.32f, wx * inset),
                effectiveWorldH,
                Mathf.Max(0.32f, wz * inset));
            solidBox.center = new Vector3(0f, effectiveWorldH * 0.5f, 0f);
            return 1;
        }

        private static bool TryComputeLocalMeshBounds(Transform root, out Bounds localBounds)
        {
            localBounds = default;
            if (root == null) return false;
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            bool any = false;
            Matrix4x4 invRoot = root.worldToLocalMatrix;
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 toRoot = invRoot * mf.transform.localToWorldMatrix;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                for (int ix = -1; ix <= 1; ix += 2)
                for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 p = toRoot.MultiplyPoint3x4(new Vector3(c.x + ix * e.x, c.y + iy * e.y, c.z + iz * e.z));
                    if (!any) { localBounds = new Bounds(p, Vector3.zero); any = true; }
                    else localBounds.Encapsulate(p);
                }
            }
            return any && localBounds.size.sqrMagnitude > 1e-6f;
        }

        private static bool TryComputeLocalRendererBounds(Transform root, out Bounds localBounds)
        {
            localBounds = default;
            if (root == null) return false;
            var rends = root.GetComponentsInChildren<Renderer>(true);
            bool any = false;
            Matrix4x4 invRoot = root.worldToLocalMatrix;
            for (int i = 0; i < rends.Length; i++)
            {
                var r = rends[i];
                if (r == null) continue;
                Bounds wb = r.bounds;
                Vector3 c = wb.center;
                Vector3 e = wb.extents;
                for (int ix = -1; ix <= 1; ix += 2)
                for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 p = invRoot.MultiplyPoint3x4(new Vector3(c.x + ix * e.x, c.y + iy * e.y, c.z + iz * e.z));
                    if (!any) { localBounds = new Bounds(p, Vector3.zero); any = true; }
                    else localBounds.Encapsulate(p);
                }
            }
            return any && localBounds.size.sqrMagnitude > 1e-6f;
        }

        private static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");

        private static bool IsUntexturedWhiteMaterial(Material sm)
        {
            if (sm == null) return false;
            Texture baseTex = sm.HasProperty(PropBaseMap) ? sm.GetTexture(PropBaseMap) : null;
            Texture mainTex = sm.HasProperty(PropMainTex) ? sm.GetTexture(PropMainTex) : null;
            if (baseTex != null || mainTex != null) return false;

            Color c = sm.HasProperty(PropBaseColor)
                ? sm.GetColor(PropBaseColor)
                : (sm.HasProperty(PropColor) ? sm.GetColor(PropColor) : Color.white);
            return c.r >= 0.80f && c.g >= 0.80f && c.b >= 0.80f;
        }

        private static void UpgradeMaterialsIfNeeded(GameObject go, string resolvedPath)
        {
            if (go == null) return;

            // Primeiro vincula os .mat URP/Lit pré-configurados do EnvironmentKit (quando o path for Models/EnvironmentKit/...)
            PlanetDiscover.Presentation.Environment.PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(go, resolvedPath);

            // Safety net para EnvironmentKit sem match e para os fallbacks (ScenarioPhase1/Props/Crystals/Stage01Props) com externalObjects: {}
            bool needsUpgrade = false;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) { needsUpgrade = true; break; }
                for (int m = 0; m < mats.Length; m++)
                {
                    Material sm = mats[m];
                    bool missingShader = sm == null || sm.shader == null
                        || sm.shader.name.Contains("Error")
                        || !sm.shader.isSupported;
                    if (missingShader || IsUntexturedWhiteMaterial(sm))
                    {
                        needsUpgrade = true;
                        break;
                    }
                }
                if (needsUpgrade) break;
            }
            if (needsUpgrade)
            {
                string stem = string.IsNullOrEmpty(resolvedPath) ? go.name : Path.GetFileNameWithoutExtension(resolvedPath);
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(go, stem);
            }
        }

        private static Material CreateSculptedCavernFloorMaterial(Material fallbackStoneMat, out bool usedCustomShader)
        {
            Shader custom = Resources.Load<Shader>("Shaders/Environment/PD_KharDunCavernFloorAAA") ?? Shader.Find(CavernFloorShaderName);
            usedCustomShader = custom != null;

            Material mat;
            if (custom != null)
            {
                mat = new Material(custom) { name = "Mat_CavB_SculptedFloor_AAA", enableInstancing = true };
            }
            else if (fallbackStoneMat != null)
            {
                mat = new Material(fallbackStoneMat) { name = "Mat_CavB_SculptedFloor_Fallback", enableInstancing = true };
            }
            else
            {
                Shader fallback = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(fallback) { name = "Mat_CavB_SculptedFloor_Fallback", enableInstancing = true };
            }

            var stoneAlb = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_floor_stone_albedo");
            var stoneNrm = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_floor_stone_normal");
            var strataAlb = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_wall_strata_albedo");
            var strataNrm = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_wall_strata_normal");

            // Texturas PBR distintas verificadas em Resources/Textures/ (fallback seguro para stone/strata se ausentes)
            var mossAlb = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_moss") ?? stoneAlb ?? strataAlb;
            var mossNrm = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_moss_N") ?? stoneNrm ?? strataNrm;
            var rubbleAlb = Resources.Load<Texture2D>("Textures/ScenarioPhase1/sand_rocks_small_01_diff_2k") ?? strataAlb;
            var rubbleNrm = Resources.Load<Texture2D>("Textures/ScenarioPhase1/sand_rocks_small_01_nor_gl_2k") ?? strataNrm;
            var scorchAlb = Resources.Load<Texture2D>("Textures/KharDun/ZoneA/zoneA_ash_albedo") ?? strataAlb;
            var scorchNrm = Resources.Load<Texture2D>("Textures/KharDun/ZoneA/zoneA_ash_normal") ?? strataNrm;

            if (stoneAlb != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", stoneAlb);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", stoneAlb);
                if (mat.HasProperty("_DryStoneMap")) mat.SetTexture("_DryStoneMap", stoneAlb);
            }
            if (stoneNrm != null)
            {
                if (mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", stoneNrm);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.35f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (mat.HasProperty("_DryStoneNormal")) mat.SetTexture("_DryStoneNormal", stoneNrm);
            }
            if (rubbleAlb != null && mat.HasProperty("_RubbleMap"))
                mat.SetTexture("_RubbleMap", rubbleAlb);
            if (mossAlb != null && mat.HasProperty("_WetMossMap"))
                mat.SetTexture("_WetMossMap", mossAlb);
            if (scorchAlb != null && mat.HasProperty("_ScorchMap"))
                mat.SetTexture("_ScorchMap", scorchAlb);
            if (rubbleNrm != null && mat.HasProperty("_RubbleNormal"))
                mat.SetTexture("_RubbleNormal", rubbleNrm);
            if (mossNrm != null && mat.HasProperty("_WetMossNormal"))
                mat.SetTexture("_WetMossNormal", mossNrm);
            if (scorchNrm != null && mat.HasProperty("_ScorchNormal"))
                mat.SetTexture("_ScorchNormal", scorchNrm);

            Color tint = new Color(0.84f, 0.88f, 0.96f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_CavernTint")) mat.SetColor("_CavernTint", tint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.36f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.08f);
            return mat;
        }

        private static void AddQuadWithColors(
            List<Vector3> verts,
            List<Vector2> uvs,
            List<Color> colors,
            List<int> tris,
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
            Color c0, Color c1, Color c2, Color c3,
            float uvScale,
            bool horizontal)
        {
            int i0 = verts.Count;
            verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
            colors.Add(c0); colors.Add(c1); colors.Add(c2); colors.Add(c3);

            if (horizontal)
            {
                uvs.Add(new Vector2(v0.x * uvScale, v0.z * uvScale));
                uvs.Add(new Vector2(v1.x * uvScale, v1.z * uvScale));
                uvs.Add(new Vector2(v2.x * uvScale, v2.z * uvScale));
                uvs.Add(new Vector2(v3.x * uvScale, v3.z * uvScale));
            }
            else
            {
                float u0 = (v0.x + v0.z) * uvScale;
                float u1 = (v3.x + v3.z) * uvScale;
                uvs.Add(new Vector2(u0, v0.y * uvScale));
                uvs.Add(new Vector2(u0, v1.y * uvScale));
                uvs.Add(new Vector2(u1, v2.y * uvScale));
                uvs.Add(new Vector2(u1, v3.y * uvScale));
            }

            tris.Add(i0 + 0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            tris.Add(i0 + 0); tris.Add(i0 + 2); tris.Add(i0 + 3);
        }
    }
}
