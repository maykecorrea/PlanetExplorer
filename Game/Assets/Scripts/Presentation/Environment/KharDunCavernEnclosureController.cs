using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Enclausuramento subterrâneo AAA para as cavernas de Khar-Dûn (Cenário B — Caverna dos 4 Pilares
    /// e Cenário C — Cidade do Koor &amp; Covil do Colosso):
    /// 1) Ergue todas as paredes internas e perimetrais bem ACIMA da câmera tática (19–28 m),
    ///    bloqueando a visão sobre corredores futuros, baús, monstros e a câmara do Boss;
    /// 2) Divide as paredes altas em chunks espaciais (~9,6 m) ligados ao <see cref="KharDunEdgeOccluderFader"/>
    ///    na layer IgnoreRaycast (2), de modo que apenas o paredão que realmente ficar entre câmera e herói
    ///    vire ShadowsOnly — o resto permanece sólido e alto como uma caverna fechada real;
    /// 3) Posiciona formações rochosas de obsidiana com veios cristalinos (<c>cavern_obsidian_cliff_a</c>)
    ///    ao longo dos paredões e cantos estratégicos;
    /// 4) Elimina o horizonte chapado/aberto com um anel perimetral contínuo de 46 m, fundo abissal escuro
    ///    e neblina subterrânea calibrada.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KharDunCavernEnclosureController : MonoBehaviour
    {
        public const string RootName = "KharDun_CavernEnclosure_HighWalls";
        public const string ObsidianCliffResourcePath = "Models/KharDun/cavern_obsidian_cliff_a";

        public const float InteriorWallMinHeightMeters = 19.5f;
        public const float InteriorWallMaxHeightMeters = 24.5f;
        public const float PerimeterWallHeightMeters = 28.5f;
        public const float OuterHorizonRingHeightMeters = 46.0f;
        public const int ChunkSizeCells = 6;

        public int BuiltWallChunkCount { get; private set; }
        public int SpawnedObsidianCliffCount { get; private set; }
        public float MaxBuiltWallTopY { get; private set; }
        public bool HasOuterHorizonRing { get; private set; }

        public static KharDunCavernEnclosureController EnsureInScene(KharDunSceneRuntimeController runtime)
        {
            if (runtime == null) return null;
            if (runtime.SceneKind != KharDunSceneKind.CenarioB_CavernaDos4Pilares
                && runtime.SceneKind != KharDunSceneKind.CenarioC_CidadeDoKoorEColosso)
                return null;

            var existing = FindFirstObjectByType<KharDunCavernEnclosureController>();
            if (existing != null) return existing;

            var go = new GameObject(RootName);
            var ctrl = go.AddComponent<KharDunCavernEnclosureController>();
            ctrl.BuildForScene(runtime);
            return ctrl;
        }

        public void BuildForScene(KharDunSceneRuntimeController runtime)
        {
            if (runtime == null) return;
            bool isCenarioB = runtime.SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares;

            int width, height;
            float tileSize;
            bool[,] isWall;
            bool[,] isWalkable;

            if (isCenarioB)
            {
                var gridB = runtime.GridB ?? KharDunCenarioBGridData.Build();
                width = KharDunCenarioBGridData.Width;
                height = KharDunCenarioBGridData.Height;
                tileSize = KharDunCenarioBGridData.TileSizeMeters;
                isWall = new bool[width, height];
                isWalkable = new bool[width, height];
                for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    isWall[x, y] = gridB.Kinds[x, y] == KharDunCenarioBTileKind.CavernWall;
                    isWalkable[x, y] = gridB.WalkableBase[x, y] || gridB.Kinds[x, y] == KharDunCenarioBTileKind.CrystalBridge;
                }
            }
            else
            {
                var gridC = runtime.GridC ?? KharDunCenarioCGridData.Build();
                width = KharDunCenarioCGridData.Width;
                height = KharDunCenarioCGridData.Height;
                tileSize = KharDunCenarioCGridData.TileSizeMeters;
                isWall = new bool[width, height];
                isWalkable = new bool[width, height];
                for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    isWall[x, y] = gridC.Kinds[x, y] == KharDunCenarioCTileKind.CavernRock;
                    isWalkable[x, y] = gridC.Walkable[x, y];
                }
            }

            Material wallMat = CreateCavernCliffMaterial(isCenarioB);
            Material darkVoidMat = CreateAbyssVoidMaterial(isCenarioB);
            var faderRenderers = new List<Renderer>(128);

            // 1. Paredões esculpidos de 19,5–28,5 m divididos em chunks 6×6 tiles (acima do nível da câmera!)
            BuildChunkedCavernCliffs(width, height, tileSize, isWall, wallMat, faderRenderers);

            // 2. Formações de obsidiana com veios cristalinos (pack1 -> cavern_obsidian_cliff_a) quebrando a silhueta reta
            SpawnObsidianCliffAccents(width, height, tileSize, isWall, isWalkable, isCenarioB, faderRenderers);

            // 3. Anel perimetral monumental de 46 m + abismo escuro (elimina completamente horizontes abertos/chapados)
            BuildOuterCavernHorizonEnclosure(width, height, tileSize, wallMat, darkVoidMat);
            DarkenLegacyHorizonSkirt(darkVoidMat);
            ApplyClosedCavernFogAndCamera(runtime, isCenarioB);

            // 4. Registra chunks e rochas altas no KharDunEdgeOccluderFader (layer 2 IgnoreRaycast) para nunca tampar o herói
            RegisterWithOccluderFader(faderRenderers);
        }

        private void BuildChunkedCavernCliffs(
            int width,
            int height,
            float tileSize,
            bool[,] isWall,
            Material wallMat,
            List<Renderer> faderRenderers)
        {
            var chunksParent = new GameObject("CavernHighWallChunks").transform;
            chunksParent.SetParent(transform, false);

            int chunksX = Mathf.CeilToInt(width / (float)ChunkSizeCells);
            int chunksY = Mathf.CeilToInt(height / (float)ChunkSizeCells);

            for (int cy = 0; cy < chunksY; cy++)
            for (int cx = 0; cx < chunksX; cx++)
            {
                int x0 = cx * ChunkSizeCells;
                int x1 = Mathf.Min(width - 1, x0 + ChunkSizeCells - 1);
                int y0 = cy * ChunkSizeCells;
                int y1 = Mathf.Min(height - 1, y0 + ChunkSizeCells - 1);

                var mesh = BuildCliffChunkMesh(width, height, tileSize, isWall, x0, x1, y0, y1, out float maxTopY);
                if (mesh == null) continue;

                if (maxTopY > MaxBuiltWallTopY) MaxBuiltWallTopY = maxTopY;

                var chunkGo = new GameObject($"CavernWallChunk_{cx:00}_{cy:00}");
                chunkGo.layer = KharDunEdgeOccluderFader.OccluderLayer;
                chunkGo.transform.SetParent(chunksParent, false);

                var mf = chunkGo.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;

                var mr = chunkGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = wallMat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;

                // Collider na layer 2 (IgnoreRaycast) usado exclusivamente pelo KharDunEdgeOccluderFader
                var mc = chunkGo.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;

                faderRenderers.Add(mr);
                BuiltWallChunkCount++;
            }
        }

        private static Mesh BuildCliffChunkMesh(
            int width,
            int height,
            float tileSize,
            bool[,] isWall,
            int x0,
            int x1,
            int y0,
            int y1,
            out float chunkMaxTopY)
        {
            chunkMaxTopY = 0f;
            var verts = new List<Vector3>(1024);
            var uvs = new List<Vector2>(1024);
            var tris = new List<int>(2048);

            const float baseY = -4.2f;
            const float uvScale = 0.14f;

            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            {
                if (!isWall[x, y]) continue;

                float wx0 = x * tileSize;
                float wx1 = (x + 1) * tileSize;
                // Grid Y cresce para o sul; mundo Z cresce para o norte: ((Height - 1) - y) * tileSize
                float wz0 = (height - 1 - y) * tileSize;
                float wz1 = (height - y) * tileSize;

                float topY = ComputeCellCliffTopY(x, y, width, height);
                if (topY > chunkMaxTopY) chunkMaxTopY = topY;

                // Topo rochoso levemente irregular (picos determinísticos por vértice de grade, sem frestas!)
                float h00 = VertexTopY(x, y, width, height, topY);
                float h10 = VertexTopY(x + 1, y, width, height, topY);
                float h11 = VertexTopY(x + 1, y + 1, width, height, topY);
                float h01 = VertexTopY(x, y + 1, width, height, topY);

                // Face superior (escura, lá em cima acima da câmera)
                AddQuad(verts, uvs, tris,
                    new Vector3(wx0, h01, wz0),
                    new Vector3(wx0, h00, wz1),
                    new Vector3(wx1, h10, wz1),
                    new Vector3(wx1, h11, wz0),
                    uvScale, isHorizontal: true);

                // Emite paredes verticais APENAS nas faces expostas (vizinho não-parede ou borda do mapa)
                bool solidWest = x > 0 && isWall[x - 1, y];
                bool solidEast = x < width - 1 && isWall[x + 1, y];
                bool solidNorth = y > 0 && isWall[x, y - 1];   // y-1 = +Z (norte)
                bool solidSouth = y < height - 1 && isWall[x, y + 1]; // y+1 = -Z (sul)

                // Cada paredão exposto usa 2 lances verticais com leve ressalto rochoso (estratos naturais de caverna)
                float midY = Mathf.Lerp(baseY, topY, 0.42f);

                if (!solidSouth) // Face virada para -Z (sul)
                {
                    float jut = FaceStrataJitter(x, y, 1) * 0.22f;
                    AddCliffFaceTwoTier(verts, uvs, tris,
                        new Vector3(wx0, baseY, wz0), new Vector3(wx1, baseY, wz0),
                        new Vector3(wx0, midY, wz0 - jut), new Vector3(wx1, midY, wz0 - jut),
                        new Vector3(wx0, h01, wz0), new Vector3(wx1, h11, wz0), uvScale);
                }
                if (!solidNorth) // Face virada para +Z (norte)
                {
                    float jut = FaceStrataJitter(x, y, 2) * 0.22f;
                    AddCliffFaceTwoTier(verts, uvs, tris,
                        new Vector3(wx1, baseY, wz1), new Vector3(wx0, baseY, wz1),
                        new Vector3(wx1, midY, wz1 + jut), new Vector3(wx0, midY, wz1 + jut),
                        new Vector3(wx1, h10, wz1), new Vector3(wx0, h00, wz1), uvScale);
                }
                if (!solidWest) // Face virada para -X (oeste)
                {
                    float jut = FaceStrataJitter(x, y, 3) * 0.22f;
                    AddCliffFaceTwoTier(verts, uvs, tris,
                        new Vector3(wx0, baseY, wz1), new Vector3(wx0, baseY, wz0),
                        new Vector3(wx0 - jut, midY, wz1), new Vector3(wx0 - jut, midY, wz0),
                        new Vector3(wx0, h00, wz1), new Vector3(wx0, h01, wz0), uvScale);
                }
                if (!solidEast) // Face virada para +X (leste)
                {
                    float jut = FaceStrataJitter(x, y, 4) * 0.22f;
                    AddCliffFaceTwoTier(verts, uvs, tris,
                        new Vector3(wx1, baseY, wz0), new Vector3(wx1, baseY, wz1),
                        new Vector3(wx1 + jut, midY, wz0), new Vector3(wx1 + jut, midY, wz1),
                        new Vector3(wx1, h11, wz0), new Vector3(wx1, h10, wz1), uvScale);
                }
            }

            if (verts.Count == 0) return null;

            var mesh = new Mesh
            {
                name = $"PD_CavernHighCliff_{x0}_{y0}",
                indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float ComputeCellCliffTopY(int x, int y, int width, int height)
        {
            bool perimeter = x <= 2 || x >= width - 3 || y <= 2 || y >= height - 3;
            float n = Hash01(x, y, 17);
            if (perimeter)
                return PerimeterWallHeightMeters + n * 4.5f;
            return Mathf.Lerp(InteriorWallMinHeightMeters, InteriorWallMaxHeightMeters, n);
        }

        private static float VertexTopY(int vx, int vy, int width, int height, float fallback)
        {
            bool perimeter = vx <= 2 || vx >= width - 2 || vy <= 2 || vy >= height - 2;
            float baseH = perimeter ? PerimeterWallHeightMeters : (InteriorWallMinHeightMeters + InteriorWallMaxHeightMeters) * 0.5f;
            return Mathf.Max(fallback * 0.92f, baseH + (Hash01(vx, vy, 73) - 0.35f) * 3.8f);
        }

        private static float FaceStrataJitter(int x, int y, int salt)
            => (Hash01(x, y, salt * 31) - 0.25f);

        private static float Hash01(int x, int y, int salt)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + salt * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFu) / 65535f;
        }

        private static void AddCliffFaceTwoTier(
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 b0,
            Vector3 b1,
            Vector3 m0,
            Vector3 m1,
            Vector3 t0,
            Vector3 t1,
            float uvScale)
        {
            AddQuad(verts, uvs, tris, b0, m0, m1, b1, uvScale, isHorizontal: false);
            AddQuad(verts, uvs, tris, m0, t0, t1, m1, uvScale, isHorizontal: false);
        }

        private static void AddQuad(
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 v0,
            Vector3 v1,
            Vector3 v2,
            Vector3 v3,
            float uvScale,
            bool isHorizontal)
        {
            int i0 = verts.Count;
            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);
            verts.Add(v3);

            if (isHorizontal)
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

        private void SpawnObsidianCliffAccents(
            int width,
            int height,
            float tileSize,
            bool[,] isWall,
            bool[,] isWalkable,
            bool isCenarioB,
            List<Renderer> faderRenderers)
        {
            var cliffPrefab = Resources.Load<GameObject>(ObsidianCliffResourcePath);
            if (cliffPrefab == null) return;

            var parent = new GameObject("CavernObsidianCliffAccents").transform;
            parent.SetParent(transform, false);

            Material obsidianMat = CreateObsidianCrystalCliffMaterial(isCenarioB);

            // Espaça as formações de obsidiana com veios ciano ao longo dos paredões internos e cantos
            for (int x = 2; x < width - 2; x += 4)
            for (int y = 2; y < height - 2; y += 4)
            {
                if (!isWall[x, y]) continue;
                // Apenas onde o paredão margeia corredores/arenas (onde o jogador realmente vê!)
                bool nearWalkable = false;
                for (int dx = -2; dx <= 2 && !nearWalkable; dx++)
                for (int dy = -2; dy <= 2 && !nearWalkable; dy++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < width && ny < height && isWalkable[nx, ny])
                        nearWalkable = true;
                }
                if (!nearWalkable) continue;
                if (Hash01(x, y, 503) > 0.58f) continue;

                // Garante que a célula imediatamente vizinha também seja parede (para a rocha nunca invadir o piso andável!)
                bool solidCore = isWall[x - 1, y] && isWall[x + 1, y] && isWall[x, y - 1] && isWall[x, y + 1];
                if (!solidCore) continue;

                float wx = (x + 0.5f) * tileSize;
                float wz = ((height - 1) - y + 0.5f) * tileSize;
                float hScale = Mathf.Lerp(5.5f, 10.5f, Hash01(x, y, 809)); // base 2m -> 11m..21m de altura!
                float xzScale = hScale * Mathf.Lerp(0.42f, 0.58f, Hash01(x, y, 911));
                float yaw = Hash01(x, y, 613) * 360f;

                var inst = Instantiate(cliffPrefab, parent);
                inst.name = $"ObsidianCliff_{x}_{y}";
                inst.layer = KharDunEdgeOccluderFader.OccluderLayer;
                inst.transform.position = new Vector3(wx, -1.2f, wz);
                inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                inst.transform.localScale = new Vector3(xzScale, hScale, xzScale);

                foreach (var tr in inst.GetComponentsInChildren<Transform>(true))
                    tr.gameObject.layer = KharDunEdgeOccluderFader.OccluderLayer;

                foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }

                var renderers = inst.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null) continue;
                    if (obsidianMat != null) r.sharedMaterial = obsidianMat;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                    if (r.GetComponent<Collider>() == null)
                    {
                        var bc = r.gameObject.AddComponent<BoxCollider>();
                        bc.isTrigger = false;
                    }
                    faderRenderers.Add(r);
                }

                SpawnedObsidianCliffCount++;
            }
        }

        private void BuildOuterCavernHorizonEnclosure(
            int width,
            int height,
            float tileSize,
            Material wallMat,
            Material darkVoidMat)
        {
            var ringRoot = new GameObject("CavernOuterHorizonEnclosure").transform;
            ringRoot.SetParent(transform, false);

            float mapW = width * tileSize;
            float mapH = height * tileSize;
            float cx = mapW * 0.5f;
            float cz = mapH * 0.5f;
            float pad = 4.0f;
            float thick = 14.0f;
            float wallH = OuterHorizonRingHeightMeters;
            float centerY = wallH * 0.5f - 6.0f;

            // 4 paredões externos monumentais (46 m) fechando 360° o horizonte da caverna
            CreateStaticWallSlab(ringRoot, "OuterCliff_North",
                new Vector3(cx, centerY, mapH + pad + thick * 0.5f),
                new Vector3(mapW + pad * 2f + thick * 2f, wallH, thick), wallMat);
            CreateStaticWallSlab(ringRoot, "OuterCliff_South",
                new Vector3(cx, centerY, -pad - thick * 0.5f),
                new Vector3(mapW + pad * 2f + thick * 2f, wallH, thick), wallMat);
            CreateStaticWallSlab(ringRoot, "OuterCliff_West",
                new Vector3(-pad - thick * 0.5f, centerY, cz),
                new Vector3(thick, wallH, mapH + pad * 2f), wallMat);
            CreateStaticWallSlab(ringRoot, "OuterCliff_East",
                new Vector3(mapW + pad + thick * 0.5f, centerY, cz),
                new Vector3(thick, wallH, mapH + pad * 2f), wallMat);

            // Chão abissal escuro profundo (substitui qualquer vazio ou horizonte azulado repetido)
            CreateStaticWallSlab(ringRoot, "OuterAbyss_FloorMask",
                new Vector3(cx, -5.8f, cz),
                new Vector3(mapW + 280f, 0.5f, mapH + 280f), darkVoidMat);

            HasOuterHorizonRing = true;
        }

        private static void CreateStaticWallSlab(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = KharDunEdgeOccluderFader.OccluderLayer;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
        }

        private static void DarkenLegacyHorizonSkirt(Material darkVoidMat)
        {
            if (darkVoidMat == null) return;
            string[] legacyNames = { "KharDun_CenB_AbyssBedrock_Skirt", "KharDun_CenC_DeepBedrock_Skirt" };
            for (int i = 0; i < legacyNames.Length; i++)
            {
                var skirt = GameObject.Find(legacyNames[i]);
                if (skirt == null) continue;
                var mr = skirt.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = darkVoidMat;
            }
        }

        private static void ApplyClosedCavernFogAndCamera(KharDunSceneRuntimeController runtime, bool isCenarioB)
        {
            Color deepVoid = isCenarioB
                ? new Color(0.014f, 0.020f, 0.038f, 1f)
                : new Color(0.018f, 0.014f, 0.028f, 1f);

            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = deepVoid;
            RenderSettings.fogDensity = 0.0115f;

            Camera cam = runtime.TacticalCamera != null ? runtime.TacticalCamera : Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = deepVoid;
            }
        }

        private void RegisterWithOccluderFader(List<Renderer> newRenderers)
        {
            if (newRenderers == null || newRenderers.Count == 0) return;
            var fader = FindFirstObjectByType<KharDunEdgeOccluderFader>();
            if (fader == null)
            {
                fader = gameObject.AddComponent<KharDunEdgeOccluderFader>();
                fader.CastRadius = 0.75f;
                fader.IntervalSeconds = 0.06f;
                fader.HeroAimHeight = 1.25f;
            }
            else
            {
                fader.CastRadius = Mathf.Max(fader.CastRadius, 0.75f);
                fader.IntervalSeconds = Mathf.Min(fader.IntervalSeconds, 0.06f);
            }

            var merged = new List<Renderer>(newRenderers.Count + (fader.EdgeRenderers != null ? fader.EdgeRenderers.Length : 0));
            if (fader.EdgeRenderers != null)
            {
                for (int i = 0; i < fader.EdgeRenderers.Length; i++)
                    if (fader.EdgeRenderers[i] != null) merged.Add(fader.EdgeRenderers[i]);
            }
            for (int i = 0; i < newRenderers.Count; i++)
                if (newRenderers[i] != null) merged.Add(newRenderers[i]);

            fader.EdgeRenderers = merged.ToArray();
            fader.RebuildCache();
        }

        private static Material CreateCavernCliffMaterial(bool isCenarioB)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = isCenarioB ? "Mat_CavernHighCliff_B" : "Mat_CavernHighCliff_C" };
            mat.enableInstancing = true;

            var albedo = Resources.Load<Texture2D>("Textures/KharDun/cave_wall_straight_01_albedo")
                         ?? Resources.Load<Texture2D>("Textures/KharDun/cave_wall_corner_01_albedo");
            var normal = Resources.Load<Texture2D>("Textures/KharDun/cave_wall_straight_01_normal")
                         ?? Resources.Load<Texture2D>("Textures/KharDun/cave_wall_corner_01_normal");

            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.35f);
                mat.EnableKeyword("_NORMALMAP");
            }

            Color tint = isCenarioB
                ? new Color(0.24f, 0.30f, 0.44f, 1f)
                : new Color(0.25f, 0.21f, 0.32f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.16f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.06f);
            return mat;
        }

        private static Material CreateObsidianCrystalCliffMaterial(bool isCenarioB)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = "Mat_CavernObsidianCliff_A" };
            mat.enableInstancing = true;

            var alb = Resources.Load<Texture2D>("Textures/KharDun/cavern_obsidian_cliff_a_albedo");
            var nrm = Resources.Load<Texture2D>("Textures/KharDun/cavern_obsidian_cliff_a_normal");
            var ms = Resources.Load<Texture2D>("Textures/KharDun/cavern_obsidian_cliff_a_metallic_smoothness");
            var emi = Resources.Load<Texture2D>("Textures/KharDun/cavern_obsidian_cliff_a_emissive");

            if (alb != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", alb);
            }
            if (nrm != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", nrm);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.2f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (ms != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", ms);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.78f);
            }
            else
            {
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.15f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.34f);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (emi != null && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", emi);
                Color emTint = isCenarioB
                    ? new Color(0.45f, 1.35f, 1.55f, 1f)
                    : new Color(0.55f, 1.15f, 1.45f, 1f);
                mat.SetColor("_EmissionColor", emTint);
            }
            return mat;
        }

        private static Material CreateAbyssVoidMaterial(bool isCenarioB)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = "Mat_CavernAbyssVoid" };
            Color col = isCenarioB
                ? new Color(0.012f, 0.017f, 0.032f, 1f)
                : new Color(0.015f, 0.012f, 0.024f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.02f);
            return mat;
        }
    }
}
