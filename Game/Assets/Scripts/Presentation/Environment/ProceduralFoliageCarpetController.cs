using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Tapete procedural AAA de <b>grama multi-lâmina 3D curva, samambaias silvestres, rochas esculpidas e seixos de margem</b>,
    /// desenhado por GPU instancing (<see cref="Graphics.RenderMeshInstanced"/>) em pedaços de 24 m com frustum culling e LOD suave.
    /// Elimina o aspecto de "chão reto com textura plana" em todas as fases (Khar-Dûn, Vael-Mora, Ferrum-IX, Nó-Zero, Miragem, Selva Vyr)
    /// mantendo custo de CPU/GPU mínimo (zero GameObject por tufo de grama).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProceduralFoliageCarpetController : MonoBehaviour
    {
        private sealed class PropBatchType
        {
            public string Name;
            public Mesh Mesh;
            public Material Material;
            public float DrawDistance;
            public float FullDensityDistance;
            public bool CastShadows;
            public readonly List<Chunk> Chunks = new List<Chunk>(64);
        }

        private sealed class Chunk
        {
            public Bounds Bounds;
            public Matrix4x4[] Matrices;
        }

        private readonly List<PropBatchType> _types = new List<PropBatchType>(4);
        private readonly List<Object> _ownedAssets = new List<Object>(16);
        private readonly Plane[] _frustumPlanes = new Plane[6];
        private Bounds _worldBounds = new Bounds(Vector3.zero, new Vector3(1000f, 100f, 1000f));
        private bool _isVisible = true;

        public GroundCarpetBiome Biome { get; private set; }
        public int TotalGrassInstances { get; private set; }
        public int TotalFernInstances { get; private set; }
        public int TotalRockInstances { get; private set; }
        public int TotalPebbleInstances { get; private set; }
        public int TotalInstances => TotalGrassInstances + TotalFernInstances + TotalRockInstances + TotalPebbleInstances;
        public int ChunkCount { get; private set; }
        public bool IsCarpetVisible => _isVisible;

        /// <summary>
        /// Anexa e popula o tapete 3D instanciado em GPU sobre a área definida por <paramref name="worldBounds"/>.
        /// </summary>
        public static ProceduralFoliageCarpetController AttachAndPopulate(
            Transform parent,
            GroundCarpetBiome biome,
            Bounds worldBounds,
            Func<float, float, float> sampleGroundY,
            Func<float, float, bool> isExcluded = null,
            Func<float, float, float> localDensityBoost = null,
            int maxTotalInstances = 18000)
        {
            string goName = "AAA_FoliageAndRocksCarpet_" + biome;
            if (parent != null)
            {
                var existing = parent.Find(goName);
                if (existing != null)
                {
                    var ctrl = existing.GetComponent<ProceduralFoliageCarpetController>();
                    if (ctrl != null) return ctrl;
                }
            }

            var go = new GameObject(goName);
            if (parent != null) go.transform.SetParent(parent, false);
            var carpet = go.AddComponent<ProceduralFoliageCarpetController>();
            carpet.Populate(biome, worldBounds, sampleGroundY, isExcluded, localDensityBoost, maxTotalInstances);
            return carpet;
        }

        public void SetCarpetVisible(bool visible) => _isVisible = visible;

        public void Populate(
            GroundCarpetBiome biome,
            Bounds worldBounds,
            Func<float, float, float> sampleGroundY,
            Func<float, float, bool> isExcluded = null,
            Func<float, float, float> localDensityBoost = null,
            int maxTotalInstances = 18000)
        {
            ClearOwned();
            Biome = biome;
            var pal = GroundFoliageAndRockRules.GetPalette(biome);

            // Coleta keep-outs automáticos de monólitos de checkpoint na cena (grama nunca atravessa plintos)
            var monolithKeepOut = new List<Vector3>(16);
            foreach (var mono in FindObjectsByType<CheckpointMonolithVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mono == null) continue;
                var p = mono.transform.position;
                float r = CheckpointMonolithVisual.VegetationKeepOutRadius;
                monolithKeepOut.Add(new Vector3(p.x, p.z, r * r));
            }

            var vegShader = Resources.Load<Shader>("Shaders/Environment/PD_KharDunDryVegetation")
                ?? Shader.Find("PlanetDiscover/KharDun/DryVegetation")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            var grassMesh = Own(BuildLushGrassTuftMesh(pal));
            var fernMesh = Own(BuildWildFernPlantMesh(pal));
            var rockMesh = Own(BuildSculptedGroundRockMesh(pal));
            var pebbleMesh = Own(BuildShorePebbleClusterMesh(pal));

            var grassMat = CreateInstancedMaterial("MAT_CarpetGrass_" + biome, vegShader, pal.WindStrength, pal.WindSpeed, pal.Translucency, 0.48f, pal.FullDensityDistanceMeters, pal.DrawDistanceMeters);
            var fernMat = CreateInstancedMaterial("MAT_CarpetFern_" + biome, vegShader, pal.WindStrength * 0.75f, pal.WindSpeed * 0.90f, pal.Translucency * 0.85f, 0.42f, pal.FullDensityDistanceMeters, pal.DrawDistanceMeters);
            var rockMat = CreateInstancedMaterial("MAT_CarpetRock_" + biome, vegShader, 0f, 0f, 0f, 0f, pal.FullDensityDistanceMeters + 16f, pal.DrawDistanceMeters + 22f);
            var pebbleMat = CreateInstancedMaterial("MAT_CarpetPebble_" + biome, vegShader, 0f, 0f, 0f, 0f, pal.FullDensityDistanceMeters, pal.DrawDistanceMeters - 8f);

            var grassType = new PropBatchType { Name = "LushGrass", Mesh = grassMesh, Material = grassMat, DrawDistance = pal.DrawDistanceMeters, FullDensityDistance = pal.FullDensityDistanceMeters, CastShadows = false };
            var fernType = new PropBatchType { Name = "WildFern", Mesh = fernMesh, Material = fernMat, DrawDistance = pal.DrawDistanceMeters, FullDensityDistance = pal.FullDensityDistanceMeters, CastShadows = false };
            var rockType = new PropBatchType { Name = "SculptedRock", Mesh = rockMesh, Material = rockMat, DrawDistance = pal.DrawDistanceMeters + 22f, FullDensityDistance = pal.FullDensityDistanceMeters + 16f, CastShadows = true };
            var pebbleType = new PropBatchType { Name = "ShorePebbles", Mesh = pebbleMesh, Material = pebbleMat, DrawDistance = pal.DrawDistanceMeters - 8f, FullDensityDistance = pal.FullDensityDistanceMeters, CastShadows = false };

            _types.Add(grassType);
            _types.Add(fernType);
            _types.Add(rockType);
            _types.Add(pebbleType);

            var buckets = new Dictionary<long, List<Matrix4x4>>[4];
            for (int i = 0; i < 4; i++) buckets[i] = new Dictionary<long, List<Matrix4x4>>(64);

            float step = Mathf.Max(1.25f, pal.GrassCellSpacingMeters);
            // Garante cobertura equilibrada sem estourar orçamento mesmo em mapas 1000x1000m
            float approxCells = (worldBounds.size.x / step) * (worldBounds.size.z / step);
            float expectedRatio = pal.GrassCoverageChance * 0.65f + pal.FernChance * 0.7f + pal.RockChance + pal.PebbleChance;
            if (approxCells * expectedRatio > maxTotalInstances * 1.15f)
            {
                float scaleStep = Mathf.Sqrt((approxCells * expectedRatio) / Mathf.Max(1000f, maxTotalInstances));
                step *= Mathf.Clamp(scaleStep, 1f, 3.0f);
            }
            float jitterStepScale = Mathf.Clamp(step / Mathf.Max(0.5f, pal.GrassCellSpacingMeters), 1f, 1.8f);

            int minCx = Mathf.FloorToInt(worldBounds.min.x / step);
            int maxCx = Mathf.CeilToInt(worldBounds.max.x / step);
            int minCz = Mathf.FloorToInt(worldBounds.min.z / step);
            int maxCz = Mathf.CeilToInt(worldBounds.max.z / step);
            int numX = Mathf.Max(1, maxCx - minCx + 1);
            int numZ = Mathf.Max(1, maxCz - minCz + 1);
            long totalGridCells = (long)numX * numZ;

            // Permutação determinística por passo áureo coprimo: distribui o orçamento uniformemente em X e Z
            // em vez de esgotar o limite em ordem linha-por-linha e deixar a faixa norte (+Z) vazia.
            long stride = Math.Max(1L, (long)(totalGridCells * 0.618033988749895));
            while (stride < totalGridCells && Gcd(stride, totalGridCells) != 1L)
                stride++;
            if (stride >= totalGridCells)
                stride = 1L;
            long startOffset = (totalGridCells > 1L) ? (Math.Abs((long)biome * 97L + 31L) % totalGridCells) : 0L;

            int grassCount = 0, fernCount = 0, rockCount = 0, pebbleCount = 0;
            int totalPlaced = 0;
            const float probe = 0.65f;

            for (long k = 0; k < totalGridCells && totalPlaced < maxTotalInstances; k++)
            {
                long flatIdx = (startOffset + ((k % totalGridCells) * stride) % totalGridCells) % totalGridCells;
                int cz = minCz + (int)(flatIdx / numX);
                int cx = minCx + (int)(flatIdx % numX);
                {
                    float wx = cx * step;
                    float wz = cz * step;

                    float boost = localDensityBoost != null ? localDensityBoost(wx, wz) : 1f;
                    if (boost <= 0.01f) continue;

                    // Pré-avalia inclinação só depois de checar exclusão rápida
                    if (isExcluded != null && isExcluded(wx, wz)) continue;

                    float gy = sampleGroundY != null ? sampleGroundY(wx, wz) : worldBounds.min.y;
                    float gyPx = sampleGroundY != null ? sampleGroundY(wx + probe, wz) : gy;
                    float gyNx = sampleGroundY != null ? sampleGroundY(wx - probe, wz) : gy;
                    float gyPz = sampleGroundY != null ? sampleGroundY(wx, wz + probe) : gy;
                    float gyNz = sampleGroundY != null ? sampleGroundY(wx, wz - probe) : gy;
                    Vector3 normal = new Vector3(-(gyPx - gyNx) / (2f * probe), 1f, -(gyPz - gyNz) / (2f * probe)).normalized;
                    float slopeDeg = Vector3.Angle(Vector3.up, normal);

                    var sample = GroundFoliageAndRockRules.EvaluateCell(biome, cx, cz, wx, wz, slopeDeg, boost);
                    if (sample.Kind == GroundDetailPropKind.None) continue;

                    float px = wx + sample.JitterX * jitterStepScale;
                    float pz = wz + sample.JitterZ * jitterStepScale;
                    if (isExcluded != null && isExcluded(px, pz)) continue;

                    bool nearMono = false;
                    for (int m = 0; m < monolithKeepOut.Count; m++)
                    {
                        float dx = px - monolithKeepOut[m].x;
                        float dz = pz - monolithKeepOut[m].y;
                        if (dx * dx + dz * dz < monolithKeepOut[m].z) { nearMono = true; break; }
                    }
                    if (nearMono) continue;

                    float py = sampleGroundY != null ? sampleGroundY(px, pz) : gy;
                    float sink = sample.Kind == GroundDetailPropKind.SculptedRock ? 0.06f : 0.025f;
                    Vector3 pos = new Vector3(px, py - sink, pz);

                    // Grama inclina parcialmente com o terreno (parece crescer em direção ao sol); rochas assentam na encosta
                    Vector3 alignUp = sample.Kind == GroundDetailPropKind.LushGrassTuft || sample.Kind == GroundDetailPropKind.WildFernPlant
                        ? Vector3.Slerp(Vector3.up, normal, 0.42f).normalized
                        : Vector3.Slerp(Vector3.up, normal, 0.78f).normalized;
                    Quaternion rot = Quaternion.FromToRotation(Vector3.up, alignUp) * Quaternion.Euler(0f, sample.YawDegrees, 0f);

                    Vector3 scl = sample.Kind == GroundDetailPropKind.SculptedRock
                        ? new Vector3(sample.Scale * 1.15f, sample.Scale * 0.78f, sample.Scale * 0.98f)
                        : Vector3.one * sample.Scale;

                    int typeIdx;
                    switch (sample.Kind)
                    {
                        case GroundDetailPropKind.LushGrassTuft: typeIdx = 0; grassCount++; break;
                        case GroundDetailPropKind.WildFernPlant: typeIdx = 1; fernCount++; break;
                        case GroundDetailPropKind.SculptedRock: typeIdx = 2; rockCount++; break;
                        default: typeIdx = 3; pebbleCount++; break;
                    }

                    long key = ((long)Mathf.FloorToInt(px / GroundFoliageAndRockRules.ChunkSizeMeters) << 32)
                             ^ (uint)Mathf.FloorToInt(pz / GroundFoliageAndRockRules.ChunkSizeMeters);
                    if (!buckets[typeIdx].TryGetValue(key, out var list))
                    {
                        list = new List<Matrix4x4>(32);
                        buckets[typeIdx][key] = list;
                    }
                    list.Add(Matrix4x4.TRS(pos, rot, scl));
                    totalPlaced++;
                }
            }

            int totalChunks = 0;
            bool hasWorldBounds = false;
            Bounds combinedWorldBounds = default;
            for (int t = 0; t < 4; t++)
            {
                var batch = _types[t];
                foreach (var kv in buckets[t])
                {
                    var list = kv.Value;
                    // Embaralha deterministicamente para que LOD por prefixo reduza densidade de forma uniforme!
                    var rng = new System.Random(list.Count * 7919 + (int)(kv.Key & 0xFFFF) + t * 313);
                    for (int i = list.Count - 1; i > 0; i--)
                    {
                        int j = rng.Next(i + 1);
                        var tmp = list[i];
                        list[i] = list[j];
                        list[j] = tmp;
                    }

                    var chunk = new Chunk { Matrices = list.ToArray() };
                    Vector3 mn = Vector3.positiveInfinity;
                    Vector3 mx = Vector3.negativeInfinity;
                    for (int i = 0; i < chunk.Matrices.Length; i++)
                    {
                        Vector3 p = chunk.Matrices[i].GetColumn(3);
                        mn = Vector3.Min(mn, p);
                        mx = Vector3.Max(mx, p);
                    }
                    var b = new Bounds();
                    b.SetMinMax(mn - Vector3.one * 1.8f, mx + Vector3.one * 1.8f);
                    chunk.Bounds = b;
                    if (!hasWorldBounds)
                    {
                        combinedWorldBounds = b;
                        hasWorldBounds = true;
                    }
                    else
                    {
                        combinedWorldBounds.Encapsulate(b);
                    }
                    batch.Chunks.Add(chunk);
                    totalChunks++;
                }
            }

            if (hasWorldBounds)
            {
                combinedWorldBounds.Expand(4f);
                _worldBounds = combinedWorldBounds;
            }
            else
            {
                _worldBounds = new Bounds(worldBounds.center, new Vector3(
                    Mathf.Max(1f, worldBounds.size.x),
                    Mathf.Max(4f, worldBounds.size.y),
                    Mathf.Max(1f, worldBounds.size.z)));
            }

            TotalGrassInstances = grassCount;
            TotalFernInstances = fernCount;
            TotalRockInstances = rockCount;
            TotalPebbleInstances = pebbleCount;
            ChunkCount = totalChunks;
        }

        private static long Gcd(long a, long b)
        {
            while (b != 0L)
            {
                long t = a % b;
                a = b;
                b = t;
            }
            return a < 0L ? -a : a;
        }

        // ------------------------------------------------------------------ Malhas 3D AAA (curvas, orgânicas, com AO na raiz)
        /// <summary>
        /// Tufo realista com 18 lâminas curvas de 3 segmentos (0,18–0,42 m), cor graduada da raiz escura ao topo ensolarado
        /// e alpha = rigidez de vento (0 base -> 1 ponta) compatível com <c>PD_KharDunDryVegetation</c>.
        /// </summary>
        public static Mesh BuildLushGrassTuftMesh(GroundCarpetPalette pal)
        {
            const int bladeCount = 18;
            const int segs = 3; // 4 rows -> 7 verts per blade (bottom 2, mid1 2, mid2 2, tip 1)
            var verts = new List<Vector3>(bladeCount * 7);
            var norms = new List<Vector3>(bladeCount * 7);
            var cols = new List<Color>(bladeCount * 7);
            var tris = new List<int>(bladeCount * 15);

            Color rootCol = ToColor(pal.GrassRootColor);
            Color tipCol = ToColor(pal.GrassTipColor);
            var rng = new System.Random(104729);

            for (int b = 0; b < bladeCount; b++)
            {
                bool innerAccent = b < 6;
                float azimuth = (b / (float)bladeCount) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.42f;
                float radius = innerAccent ? (float)rng.NextDouble() * 0.10f : 0.08f + (float)rng.NextDouble() * 0.24f;
                float height = innerAccent ? 0.17f + (float)rng.NextDouble() * 0.14f : 0.24f + (float)rng.NextDouble() * 0.21f;
                float baseWidth = 0.032f + (float)rng.NextDouble() * 0.022f;
                float leanOut = 0.10f + (float)rng.NextDouble() * 0.20f;
                float bladeYaw = azimuth + ((float)rng.NextDouble() - 0.5f) * 0.75f;
                float tintVar = 0.86f + (float)rng.NextDouble() * 0.28f;

                Vector3 rootPos = new Vector3(Mathf.Cos(azimuth) * radius, 0f, Mathf.Sin(azimuth) * radius);
                Vector3 dirOut = new Vector3(Mathf.Cos(bladeYaw), 0f, Mathf.Sin(bladeYaw));
                Vector3 right = new Vector3(-dirOut.z, 0f, dirOut.x);

                int baseIdx = verts.Count;
                for (int s = 0; s < segs; s++)
                {
                    float t = s / (float)segs;
                    float y = height * (t * (1.12f - 0.12f * t));
                    float arch = leanOut * (t * t);
                    float halfW = baseWidth * 0.5f * (1f - t * 0.65f);
                    Vector3 center = rootPos + dirOut * arch + Vector3.up * y;
                    Vector3 n = (Vector3.up * 0.72f + dirOut * (0.35f + 0.45f * t)).normalized;
                    Color c = Color.Lerp(rootCol, tipCol, Mathf.Pow(t, 0.85f)) * tintVar;
                    c.a = t * t; // 0 raiz presa, cresce suavemente até a ponta

                    verts.Add(center - right * halfW);
                    norms.Add((n - right * 0.18f).normalized);
                    cols.Add(c);

                    verts.Add(center + right * halfW);
                    norms.Add((n + right * 0.18f).normalized);
                    cols.Add(c);
                }

                // Ponta afilada da lâmina
                Vector3 tipPos = rootPos + dirOut * (leanOut * 1.18f) + Vector3.up * (height * 0.98f);
                Color tipC = tipCol * tintVar;
                tipC.a = 1f;
                verts.Add(tipPos);
                norms.Add((Vector3.up * 0.6f + dirOut * 0.8f).normalized);
                cols.Add(tipC);

                // Triângulos dos 2 quads inferiores + triângulo da ponta
                for (int s = 0; s < segs - 1; s++)
                {
                    int r0 = baseIdx + s * 2;
                    int r1 = r0 + 2;
                    tris.Add(r0); tris.Add(r1); tris.Add(r0 + 1);
                    tris.Add(r0 + 1); tris.Add(r1); tris.Add(r1 + 1);
                }
                int lastRow = baseIdx + (segs - 1) * 2;
                int tipIdx = baseIdx + segs * 2;
                tris.Add(lastRow); tris.Add(tipIdx); tris.Add(lastRow + 1);
            }

            var mesh = new Mesh { name = "Mesh_AAA_LushGrassTuft" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Samambaia/folhagem silvestre com 7 frondes botânicas arqueadas e vinco central 3D.</summary>
        public static Mesh BuildWildFernPlantMesh(GroundCarpetPalette pal)
        {
            const int frondCount = 7;
            var verts = new List<Vector3>(frondCount * 9);
            var norms = new List<Vector3>(frondCount * 9);
            var cols = new List<Color>(frondCount * 9);
            var tris = new List<int>(frondCount * 18);

            Color rootCol = ToColor(pal.FernRootColor);
            Color tipCol = ToColor(pal.FernTipColor);
            var rng = new System.Random(224737);

            for (int f = 0; f < frondCount; f++)
            {
                float az = (f / (float)frondCount) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.35f;
                float length = 0.42f + (float)rng.NextDouble() * 0.24f;
                float peakY = 0.24f + (float)rng.NextDouble() * 0.14f;
                float width = 0.14f + (float)rng.NextDouble() * 0.05f;
                float tintVar = 0.88f + (float)rng.NextDouble() * 0.24f;

                Vector3 outDir = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
                Vector3 right = new Vector3(-outDir.z, 0f, outDir.x);

                int b0 = verts.Count;
                float[] ts = { 0.0f, 0.32f, 0.68f };
                float[] ws = { 0.18f, 1.0f, 0.62f };
                for (int r = 0; r < 3; r++)
                {
                    float t = ts[r];
                    float archY = Mathf.Sin(t * Mathf.PI * 0.82f) * peakY + 0.03f;
                    Vector3 center = outDir * (length * t) + Vector3.up * archY;
                    float hw = width * ws[r];
                    Color cCenter = Color.Lerp(rootCol, tipCol, t) * tintVar;
                    cCenter.a = t * 0.85f;
                    Color cEdge = Color.Lerp(rootCol, tipCol, Mathf.Clamp01(t + 0.18f)) * tintVar;
                    cEdge.a = t * 0.90f;

                    // Vinco leve em V para capturar luz solar nos dois lados da fronde
                    verts.Add(center - right * hw + Vector3.up * 0.015f);
                    norms.Add((Vector3.up - right * 0.28f).normalized);
                    cols.Add(cEdge);

                    verts.Add(center);
                    norms.Add(Vector3.up);
                    cols.Add(cCenter);

                    verts.Add(center + right * hw + Vector3.up * 0.015f);
                    norms.Add((Vector3.up + right * 0.28f).normalized);
                    cols.Add(cEdge);
                }

                // Ponta da fronde caindo suavemente
                Vector3 tip = outDir * length + Vector3.up * (peakY * 0.36f);
                Color cTip = tipCol * tintVar;
                cTip.a = 0.95f;
                verts.Add(tip);
                norms.Add((Vector3.up + outDir * 0.35f).normalized);
                cols.Add(cTip);

                for (int r = 0; r < 2; r++)
                {
                    int rowA = b0 + r * 3;
                    int rowB = rowA + 3;
                    // Metade esquerda
                    tris.Add(rowA); tris.Add(rowB); tris.Add(rowA + 1);
                    tris.Add(rowA + 1); tris.Add(rowB); tris.Add(rowB + 1);
                    // Metade direita
                    tris.Add(rowA + 1); tris.Add(rowB + 1); tris.Add(rowA + 2);
                    tris.Add(rowA + 2); tris.Add(rowB + 1); tris.Add(rowB + 2);
                }
                int last = b0 + 6;
                int tipIdx = b0 + 9;
                tris.Add(last); tris.Add(tipIdx); tris.Add(last + 1);
                tris.Add(last + 1); tris.Add(tipIdx); tris.Add(last + 2);
            }

            var mesh = new Mesh { name = "Mesh_AAA_WildFernPlant" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Rocha/pedregulho orgânico facetado com topo musgoso/empoeirado e base enterrada no solo (rigidez = 0).</summary>
        public static Mesh BuildSculptedGroundRockMesh(GroundCarpetPalette pal)
        {
            return BuildOrganicBoulderMesh("Mesh_AAA_SculptedGroundRock", ToColor(pal.RockBaseColor), ToColor(pal.RockTopAccentColor), 0.36f, 0.24f, 419);
        }

        /// <summary>Conjunto de 5 seixos achatados variados para quebrar texturas retas de terra e margem.</summary>
        public static Mesh BuildShorePebbleClusterMesh(GroundCarpetPalette pal)
        {
            var verts = new List<Vector3>(140);
            var cols = new List<Color>(140);
            var tris = new List<int>(260);
            Color baseCol = ToColor(pal.PebbleColor);
            Color topCol = Color.Lerp(baseCol, ToColor(pal.RockTopAccentColor), 0.45f);

            Vector2[] offsets =
            {
                new Vector2(0.00f, 0.00f),
                new Vector2(0.22f, 0.14f),
                new Vector2(-0.19f, 0.16f),
                new Vector2(0.14f, -0.21f),
                new Vector2(-0.24f, -0.11f),
            };
            float[] radii = { 0.11f, 0.085f, 0.075f, 0.068f, 0.060f };

            for (int p = 0; p < offsets.Length; p++)
            {
                AppendRockUnit(verts, cols, tris, new Vector3(offsets[p].x, -0.01f, offsets[p].y), radii[p], radii[p] * 0.52f, baseCol * (0.85f + p * 0.06f), topCol, 701 + p * 97);
            }

            var mesh = new Mesh { name = "Mesh_AAA_ShorePebbleCluster" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildOrganicBoulderMesh(string name, Color baseCol, Color topCol, float radiusXZ, float heightY, int seed)
        {
            var verts = new List<Vector3>(64);
            var cols = new List<Color>(64);
            var tris = new List<int>(128);
            AppendRockUnit(verts, cols, tris, Vector3.zero, radiusXZ, heightY, baseCol, topCol, seed);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AppendRockUnit(List<Vector3> verts, List<Color> cols, List<int> tris, Vector3 center, float radiusXZ, float heightY, Color baseCol, Color topCol, int seed)
        {
            const int rings = 3;
            const int slices = 7;
            int baseIdx = verts.Count;

            // Vértice inferior enterrado
            verts.Add(center + Vector3.down * (heightY * 0.25f));
            Color darkBottom = baseCol * 0.45f; darkBottom.a = 0f;
            cols.Add(darkBottom);

            for (int r = 1; r <= rings; r++)
            {
                float lat = (r / (float)(rings + 1)) * Mathf.PI * 0.92f;
                float ringR = Mathf.Sin(lat) * radiusXZ;
                float y = (1f - Mathf.Cos(lat)) * 0.5f * heightY;
                for (int s = 0; s < slices; s++)
                {
                    float lon = (s / (float)slices) * Mathf.PI * 2f;
                    float n = EndlessHorizonVistaRules.Noise2(Mathf.Cos(lon) * 2.2f + seed * 0.13f + r, Mathf.Sin(lon) * 2.2f - seed * 0.07f);
                    float deform = 0.76f + 0.48f * n;
                    Vector3 v = center + new Vector3(Mathf.Cos(lon) * ringR * deform, y * (0.82f + 0.36f * n), Mathf.Sin(lon) * ringR * deform);
                    verts.Add(v);
                    float upFrac = Mathf.Clamp01(y / Mathf.Max(0.01f, heightY));
                    Color c = Color.Lerp(baseCol * 0.65f, topCol, upFrac * upFrac);
                    c.a = 0f; // rocha rígida: zero vento
                    cols.Add(c);
                }
            }

            // Vértice superior
            verts.Add(center + Vector3.up * heightY);
            Color topC = topCol; topC.a = 0f;
            cols.Add(topC);
            int topIdx = verts.Count - 1;

            // Calota inferior
            for (int s = 0; s < slices; s++)
            {
                int next = (s + 1) % slices;
                tris.Add(baseIdx);
                tris.Add(baseIdx + 1 + next);
                tris.Add(baseIdx + 1 + s);
            }
            // Faixas laterais
            for (int r = 0; r < rings - 1; r++)
            {
                int rowA = baseIdx + 1 + r * slices;
                int rowB = rowA + slices;
                for (int s = 0; s < slices; s++)
                {
                    int next = (s + 1) % slices;
                    tris.Add(rowA + s); tris.Add(rowA + next); tris.Add(rowB + s);
                    tris.Add(rowA + next); tris.Add(rowB + next); tris.Add(rowB + s);
                }
            }
            // Calota superior
            int lastRow = baseIdx + 1 + (rings - 1) * slices;
            for (int s = 0; s < slices; s++)
            {
                int next = (s + 1) % slices;
                tris.Add(lastRow + s);
                tris.Add(lastRow + next);
                tris.Add(topIdx);
            }
        }

        // ------------------------------------------------------------------ Renderização GPU Instanced
        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (!_isVisible || cam == null || !isActiveAndEnabled) return;
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if ((cam.cullingMask & (1 << gameObject.layer)) == 0) return;
            if (gameObject.scene.IsValid() && cam.scene.IsValid() && cam.scene != gameObject.scene) return;
            DrawForCamera(cam);
        }

        public void DrawForCamera(Camera cam)
        {
            if (cam == null || _types.Count == 0) return;
            var qp = GameSettingsManager.ActiveQualityProfile;
            float distScale = qp.FoliageDistanceScale;
            float densScale = qp.FoliageDensityScale;
            GeometryUtility.CalculateFrustumPlanes(cam, _frustumPlanes);
            Vector3 cp = cam.transform.position;

            for (int t = 0; t < _types.Count; t++)
            {
                var batch = _types[t];
                if (batch.Mesh == null || batch.Material == null || batch.Chunks.Count == 0) continue;

                var rp = new RenderParams(batch.Material)
                {
                    camera = cam,
                    layer = gameObject.layer,
                    shadowCastingMode = batch.CastShadows && qp.ShadowsEnabled ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    receiveShadows = true,
                    worldBounds = _worldBounds,
                };

                float far = batch.DrawDistance * distScale;
                float full = Mathf.Min(batch.FullDensityDistance * distScale, far * 0.68f);
                for (int c = 0; c < batch.Chunks.Count; c++)
                {
                    var chunk = batch.Chunks[c];
                    float d = Mathf.Sqrt(chunk.Bounds.SqrDistance(cp));
                    if (d > far) continue;
                    if (!GeometryUtility.TestPlanesAABB(_frustumPlanes, chunk.Bounds)) continue;

                    float frac = 1f;
                    if (d > full)
                    {
                        float tNorm = Mathf.Clamp01((d - full) / Mathf.Max(1f, far - full));
                        float smooth = tNorm * tNorm * (3f - 2f * tNorm);
                        frac = Mathf.Lerp(1f, 0.08f, smooth);
                    }
                    int count = Mathf.Clamp(Mathf.CeilToInt(chunk.Matrices.Length * frac * densScale), 1, chunk.Matrices.Length);
                    Graphics.RenderMeshInstanced(rp, batch.Mesh, 0, chunk.Matrices, count);
                }
            }
        }

        private Material CreateInstancedMaterial(string name, Shader shader, float windStrength, float windSpeed, float translucency, float aoBase, float fadeStart, float fadeEnd)
        {
            var mat = Own(new Material(shader) { name = name, enableInstancing = true });
            float safeEnd = Mathf.Max(fadeStart + 6f, fadeEnd);
            float safeStart = Mathf.Min(fadeStart, safeEnd * 0.72f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_WindStrength")) mat.SetFloat("_WindStrength", windStrength);
            if (mat.HasProperty("_WindSpeed")) mat.SetFloat("_WindSpeed", windSpeed);
            if (mat.HasProperty("_WindScale")) mat.SetFloat("_WindScale", 8.5f);
            if (mat.HasProperty("_Translucency")) mat.SetFloat("_Translucency", translucency);
            if (mat.HasProperty("_Wrap")) mat.SetFloat("_Wrap", 0.45f);
            if (mat.HasProperty("_AOBase")) mat.SetFloat("_AOBase", aoBase);
            if (mat.HasProperty("_FadeStart")) mat.SetFloat("_FadeStart", safeStart);
            if (mat.HasProperty("_FadeEnd")) mat.SetFloat("_FadeEnd", safeEnd);
            return mat;
        }

        private void ClearOwned()
        {
            _types.Clear();
            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] == null) continue;
                if (Application.isPlaying) Destroy(_ownedAssets[i]);
                else DestroyImmediate(_ownedAssets[i]);
            }
            _ownedAssets.Clear();
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            ClearOwned();
        }

        private T Own<T>(T obj) where T : Object
        {
            if (obj != null) _ownedAssets.Add(obj);
            return obj;
        }

        private static Color ToColor(VistaRgba c) => new Color(c.R, c.G, c.B, c.A);
    }
}
