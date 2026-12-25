using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Resultado da construção de um terreno de mundo aberto dividido em chunks com frustum culling individual.
    /// </summary>
    public sealed class OpenWorldTerrainBuildResult
    {
        public GameObject Root;
        public readonly List<MeshRenderer> Chunks = new List<MeshRenderer>();
        public Material Material;
        public int ChunkCount => Chunks.Count;
        public int TotalVertices;
        public int TotalTriangles;
    }

    /// <summary>
    /// Construtor universal de terrenos contínuos para mundos abertos (ex.: 1000m x 1000m).
    /// Divide o terreno em uma grade de chunks (padrão 4x4 = 16 chunks de 250m x 250m com 48x48 quads = 2.401 vértices/chunk),
    /// garantindo índices 16-bit seguros, frustum culling por chunk e normais contínuas por diferenças finitas (zero costuras).
    /// </summary>
    public static class OpenWorldTerrainMeshBuilder
    {
        public const float DefaultSizeMeters = 1000f;
        public const int DefaultChunksPerSide = 4;
        public const int DefaultQuadsPerChunk = 48;

        public static OpenWorldTerrainBuildResult BuildChunkedTerrain(
            Transform parent,
            string namePrefix,
            float sizeMeters,
            Func<float, float, float> sampleVisualY,
            Func<float, float, Color> sampleVertexColor,
            float uvMetersPerTile = 8f,
            string albedoTexPath = null,
            string normalTexPath = null,
            float metallic = 0.05f,
            float smoothness = 0.25f,
            Color? tint = null,
            Func<float, float, float, float, bool> skipChunkPredicate = null,
            int chunksPerSide = DefaultChunksPerSide,
            int quadsPerChunk = DefaultQuadsPerChunk,
            bool addMeshColliders = false,
            float originOffsetX = 0f,
            float originOffsetZ = 0f,
            Material customMaterialOverride = null)
        {
            var result = new OpenWorldTerrainBuildResult();
            string prefix = string.IsNullOrWhiteSpace(namePrefix) ? "OpenWorldTerrain" : namePrefix.Trim();
            float safeSize = sizeMeters > 1f ? sizeMeters : DefaultSizeMeters;
            int safeChunks = Mathf.Max(1, chunksPerSide);
            int safeQuads = Mathf.Max(2, quadsPerChunk);
            float tileMeters = Mathf.Max(0.25f, uvMetersPerTile);
            float chunkSize = safeSize / safeChunks;
            float step = chunkSize / safeQuads;
            float normalEps = Mathf.Max(0.25f, step * 0.5f);
            float halfSize = safeSize * 0.5f;
            float minWorldX = originOffsetX - halfSize;
            float minWorldZ = originOffsetZ - halfSize;

            Func<float, float, float> heightFn = sampleVisualY ?? ((x, z) => 0f);
            Func<float, float, Color> colorFn = sampleVertexColor ?? ((x, z) => Color.white);

            var rootGo = new GameObject(prefix + "_ChunkedTerrain");
            if (parent != null)
                rootGo.transform.SetParent(parent, false);
            result.Root = rootGo;

            Material sharedMat = customMaterialOverride != null
                ? customMaterialOverride
                : CreateSafeTerrainMaterial(
                    prefix,
                    albedoTexPath,
                    normalTexPath,
                    metallic,
                    smoothness,
                    tint ?? Color.white);
            result.Material = sharedMat;

            int vertsPerSide = safeQuads + 1;
            int vertCount = vertsPerSide * vertsPerSide;
            int triIndexCount = safeQuads * safeQuads * 6;
            int triCount = safeQuads * safeQuads * 2;
            IndexFormat indexFormat = vertCount <= 65535 ? IndexFormat.UInt16 : IndexFormat.UInt32;

            // Índices idênticos para todos os chunks (reaproveitado sem alocações repetidas).
            var sharedTris = new int[triIndexCount];
            int ti = 0;
            for (int iz = 0; iz < safeQuads; iz++)
            {
                int rowA = iz * vertsPerSide;
                int rowC = (iz + 1) * vertsPerSide;
                for (int ix = 0; ix < safeQuads; ix++)
                {
                    int a = rowA + ix;
                    int b = a + 1;
                    int c = rowC + ix;
                    int d = c + 1;
                    sharedTris[ti++] = a;
                    sharedTris[ti++] = c;
                    sharedTris[ti++] = b;
                    sharedTris[ti++] = b;
                    sharedTris[ti++] = c;
                    sharedTris[ti++] = d;
                }
            }

            float invTile = 1f / tileMeters;
            float twoEps = normalEps * 2f;

            for (int cz = 0; cz < safeChunks; cz++)
            {
                float cMinZ = minWorldZ + cz * chunkSize;
                float cMaxZ = cMinZ + chunkSize;
                float centerZ = (cMinZ + cMaxZ) * 0.5f;

                for (int cx = 0; cx < safeChunks; cx++)
                {
                    float cMinX = minWorldX + cx * chunkSize;
                    float cMaxX = cMinX + chunkSize;
                    float centerX = (cMinX + cMaxX) * 0.5f;

                    if (skipChunkPredicate != null && skipChunkPredicate(cMinX, cMinZ, cMaxX, cMaxZ))
                        continue;

                    var verts = new Vector3[vertCount];
                    var norms = new Vector3[vertCount];
                    var uvs = new Vector2[vertCount];
                    var cols = new Color[vertCount];

                    for (int iz = 0; iz < vertsPerSide; iz++)
                    {
                        float wz = iz == safeQuads ? cMaxZ : cMinZ + iz * step;
                        float lz = wz - centerZ;
                        int rowOffset = iz * vertsPerSide;

                        for (int ix = 0; ix < vertsPerSide; ix++)
                        {
                            float wx = ix == safeQuads ? cMaxX : cMinX + ix * step;
                            float lx = wx - centerX;
                            int idx = rowOffset + ix;

                            float y = heightFn(wx, wz);
                            verts[idx] = new Vector3(lx, y, lz);

                            // Diferenças finitas contínuas em espaço mundial: elimina qualquer costura entre chunks.
                            float hL = heightFn(wx - normalEps, wz);
                            float hR = heightFn(wx + normalEps, wz);
                            float hD = heightFn(wx, wz - normalEps);
                            float hU = heightFn(wx, wz + normalEps);
                            Vector3 n = new Vector3(hL - hR, twoEps, hD - hU);
                            float magSq = n.sqrMagnitude;
                            norms[idx] = magSq > 1e-8f ? n / Mathf.Sqrt(magSq) : Vector3.up;

                            uvs[idx] = new Vector2(wx * invTile, wz * invTile);
                            cols[idx] = colorFn(wx, wz);
                        }
                    }

                    var mesh = new Mesh
                    {
                        name = $"{prefix}_Chunk_{cx}_{cz}",
                        indexFormat = indexFormat
                    };
                    mesh.vertices = verts;
                    mesh.normals = norms;
                    mesh.uv = uvs;
                    mesh.colors = cols;
                    mesh.triangles = sharedTris;
                    mesh.RecalculateBounds();

                    var chunkGo = new GameObject($"{prefix}_Chunk_{cx}_{cz}");
                    chunkGo.transform.SetParent(rootGo.transform, false);
                    chunkGo.transform.localPosition = new Vector3(centerX, 0f, centerZ);

                    var mf = chunkGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = mesh;

                    var mr = chunkGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = sharedMat;
                    mr.receiveShadows = true;
                    mr.shadowCastingMode = ShadowCastingMode.Off;

                    if (addMeshColliders)
                    {
                        var mc = chunkGo.AddComponent<MeshCollider>();
                        mc.sharedMesh = mesh;
                    }

                    result.Chunks.Add(mr);
                    result.TotalVertices += vertCount;
                    result.TotalTriangles += triCount;
                }
            }

            return result;
        }

        private static Material CreateSafeTerrainMaterial(
            string prefix,
            string albedoTexPath,
            string normalTexPath,
            float metallic,
            float smoothness,
            Color tint)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Standard")
                         ?? Shader.Find("Sprites/Default");

            var mat = shader != null ? new Material(shader) : new Material(Shader.Find("Hidden/Internal-Colored"));
            mat.name = $"MAT_{prefix}_Terrain";

            if (!string.IsNullOrEmpty(albedoTexPath))
            {
                var albedo = Resources.Load<Texture2D>(albedoTexPath);
                if (albedo != null)
                {
                    albedo.wrapMode = TextureWrapMode.Repeat;
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
                }
            }

            if (!string.IsNullOrEmpty(normalTexPath))
            {
                var normal = Resources.Load<Texture2D>(normalTexPath);
                if (normal != null && mat.HasProperty("_BumpMap"))
                {
                    normal.wrapMode = TextureWrapMode.Repeat;
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1f);
                }
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", Mathf.Clamp01(smoothness));
            if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 1f);

            return mat;
        }
    }
}
