using System;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Presentation.Environment
{
    /// <summary>
    /// Configuration for the shared 6-layer AAA planetary biome terrain shader
    /// (<c>PlanetDiscover/Environment/PlanetaryBiomeTerrainAAA</c>).
    /// </summary>
    public sealed class BiomeTerrainMaterialConfig
    {
        public string MaterialName = "Mat_PlanetaryBiome_AAA";
        public string[] LayerAlbedoPaths = new string[6];
        public string[] LayerNormalPaths = new string[6];
        public Color[] LayerTints = new Color[6];
        public float[] LayerScales = new float[6];
        public float[] LayerSmoothness = new float[6];
        public Color EmissiveColor = Color.black;
        public float EmissiveIntensity = 0f;
        public float EmissivePulseSpeed = 1.6f;
        public float WetSmoothness = 0.88f;
        public float WetDarken = 0.30f;
        public float MacroStrength = 0.24f;
        public float MacroNoiseScale = 0.018f;
        public float HeightBlendContrast = 1.65f;
        public float TriplanarStartSlope = 0.35f;
        public float TriplanarSharpness = 4.0f;
        public float NormalStrength = 1.0f;
        public int SplatResolution = 512;
        public float WorldSizeMeters = 1000f;
        public float OriginOffsetX = 0f;
        public float OriginOffsetZ = 0f;

        public BiomeTerrainMaterialConfig()
        {
            for (int i = 0; i < 6; i++)
            {
                LayerTints[i] = Color.white;
                LayerScales[i] = 6.0f;
                LayerSmoothness[i] = 0.25f;
            }
        }
    }

    /// <summary>
    /// Shared builder for AAA sculpted chunked planetary terrains (Fases 3-10 + Epilogue).
    /// Bakes linear RGBA32 splat maps (<c>_Control0</c>, <c>_Control1</c>) from a pure-C#
    /// <see cref="PlanetarySoilSample"/> sampler, binds all 6 PBR texture pairs safely,
    /// and aligns chunk UVs to normalized [0..1] splat coordinates.
    /// </summary>
    public static class PlanetaryRealisticTerrainHelper
    {
        public const string TerrainShaderResourcePath = "Shaders/Environment/PD_PlanetaryBiomeTerrainAAA";
        public const string TerrainShaderName = "PlanetDiscover/Environment/PlanetaryBiomeTerrainAAA";

        public static Material BuildBiomeTerrainMaterial(
            BiomeTerrainMaterialConfig cfg,
            Func<float, float, float> sampleHeightY,
            Func<float, float, float, float, PlanetarySoilSample> sampleSoil)
        {
            BiomeTerrainMaterialConfig effective = cfg ?? new BiomeTerrainMaterialConfig();

            Shader shader = Resources.Load<Shader>(TerrainShaderResourcePath)
                         ?? Shader.Find(TerrainShaderName)
                         ?? Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Standard")
                         ?? Shader.Find("Hidden/Internal-Colored");

            string matName = string.IsNullOrWhiteSpace(effective.MaterialName)
                ? "Mat_PlanetaryBiome_AAA"
                : effective.MaterialName.Trim();

            var mat = shader != null ? new Material(shader) { name = matName } : new Material(Shader.Find("Sprites/Default")) { name = matName };

            float worldSize = IsFinitePositive(effective.WorldSizeMeters) && effective.WorldSizeMeters > 1f
                ? effective.WorldSizeMeters
                : 1000f;
            int res = Mathf.Clamp(effective.SplatResolution, 16, 1024);

            BuildSplatTextures(
                matName,
                res,
                worldSize,
                effective.OriginOffsetX,
                effective.OriginOffsetZ,
                sampleHeightY,
                sampleSoil,
                out Texture2D control0,
                out Texture2D control1);

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Control0")) mat.SetTexture("_Control0", control0);
            if (mat.HasProperty("_Control1")) mat.SetTexture("_Control1", control1);

            Texture2D firstValidAlbedo = null;

            for (int i = 0; i < 6; i++)
            {
                string layerPrefix = "_Layer" + i;

                string albedoPath = GetArrayValue(effective.LayerAlbedoPaths, i);
                if (!string.IsNullOrEmpty(albedoPath))
                {
                    var albedo = Resources.Load<Texture2D>(albedoPath);
                    if (albedo != null)
                    {
                        albedo.wrapMode = TextureWrapMode.Repeat;
                        if (mat.HasProperty(layerPrefix)) mat.SetTexture(layerPrefix, albedo);
                        if (firstValidAlbedo == null) firstValidAlbedo = albedo;
                    }
                }

                string normalPath = GetArrayValue(effective.LayerNormalPaths, i);
                if (!string.IsNullOrEmpty(normalPath))
                {
                    var normal = Resources.Load<Texture2D>(normalPath);
                    if (normal != null)
                    {
                        normal.wrapMode = TextureWrapMode.Repeat;
                        if (mat.HasProperty(layerPrefix + "Normal")) mat.SetTexture(layerPrefix + "Normal", normal);
                    }
                }

                Color tint = effective.LayerTints != null && i < effective.LayerTints.Length
                    ? effective.LayerTints[i]
                    : Color.white;
                float scale = effective.LayerScales != null && i < effective.LayerScales.Length
                    ? effective.LayerScales[i]
                    : 6.0f;
                float smoothness = effective.LayerSmoothness != null && i < effective.LayerSmoothness.Length
                    ? effective.LayerSmoothness[i]
                    : 0.25f;

                if (mat.HasProperty(layerPrefix + "Tint")) mat.SetColor(layerPrefix + "Tint", tint);
                if (mat.HasProperty(layerPrefix + "Scale")) mat.SetFloat(layerPrefix + "Scale", Mathf.Max(0.25f, IsFinite(scale) ? scale : 6.0f));
                if (mat.HasProperty(layerPrefix + "Smoothness")) mat.SetFloat(layerPrefix + "Smoothness", Mathf.Clamp01(IsFinite(smoothness) ? smoothness : 0.25f));
            }

            if (firstValidAlbedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", firstValidAlbedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", firstValidAlbedo);
            }

            if (mat.HasProperty("_EmissiveColor")) mat.SetColor("_EmissiveColor", effective.EmissiveColor);
            if (mat.HasProperty("_EmissiveIntensity")) mat.SetFloat("_EmissiveIntensity", Mathf.Max(0f, effective.EmissiveIntensity));
            if (mat.HasProperty("_EmissivePulseSpeed")) mat.SetFloat("_EmissivePulseSpeed", Mathf.Max(0f, effective.EmissivePulseSpeed));
            if (mat.HasProperty("_WetSmoothness")) mat.SetFloat("_WetSmoothness", Mathf.Clamp01(effective.WetSmoothness));
            if (mat.HasProperty("_WetDarken")) mat.SetFloat("_WetDarken", Mathf.Clamp01(effective.WetDarken));
            if (mat.HasProperty("_MacroStrength")) mat.SetFloat("_MacroStrength", Mathf.Clamp(effective.MacroStrength, 0f, 0.6f));
            if (mat.HasProperty("_MacroNoiseScale")) mat.SetFloat("_MacroNoiseScale", Mathf.Max(0.0005f, effective.MacroNoiseScale));
            if (mat.HasProperty("_HeightBlendContrast")) mat.SetFloat("_HeightBlendContrast", Mathf.Clamp(effective.HeightBlendContrast, 0.2f, 4.0f));
            if (mat.HasProperty("_TriplanarStartSlope")) mat.SetFloat("_TriplanarStartSlope", Mathf.Clamp(effective.TriplanarStartSlope, 0.05f, 0.85f));
            if (mat.HasProperty("_TriplanarSharpness")) mat.SetFloat("_TriplanarSharpness", Mathf.Clamp(effective.TriplanarSharpness, 1.0f, 12.0f));
            if (mat.HasProperty("_NormalStrength")) mat.SetFloat("_NormalStrength", Mathf.Clamp(effective.NormalStrength, 0f, 2.0f));

            return mat;
        }

        public static OpenWorldTerrainBuildResult BuildSculptedChunkedTerrain(
            Transform parent,
            string namePrefix,
            float sizeMeters,
            Func<float, float, float> sampleVisualY,
            Func<float, float, float, float, PlanetarySoilSample> sampleSoil,
            BiomeTerrainMaterialConfig cfg,
            int chunksPerSide = 6,
            int quadsPerChunk = 48,
            bool addMeshColliders = false,
            float originOffsetX = 0f,
            float originOffsetZ = 0f)
        {
            float safeSize = IsFinitePositive(sizeMeters) && sizeMeters > 1f
                ? sizeMeters
                : OpenWorldTerrainMeshBuilder.DefaultSizeMeters;

            BiomeTerrainMaterialConfig source = cfg ?? new BiomeTerrainMaterialConfig();
            var effectiveCfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = source.MaterialName,
                LayerAlbedoPaths = source.LayerAlbedoPaths,
                LayerNormalPaths = source.LayerNormalPaths,
                LayerTints = source.LayerTints,
                LayerScales = source.LayerScales,
                LayerSmoothness = source.LayerSmoothness,
                EmissiveColor = source.EmissiveColor,
                EmissiveIntensity = source.EmissiveIntensity,
                EmissivePulseSpeed = source.EmissivePulseSpeed,
                WetSmoothness = source.WetSmoothness,
                WetDarken = source.WetDarken,
                MacroStrength = source.MacroStrength,
                MacroNoiseScale = source.MacroNoiseScale,
                HeightBlendContrast = source.HeightBlendContrast,
                TriplanarStartSlope = source.TriplanarStartSlope,
                TriplanarSharpness = source.TriplanarSharpness,
                NormalStrength = source.NormalStrength,
                SplatResolution = source.SplatResolution,
                WorldSizeMeters = safeSize,
                OriginOffsetX = originOffsetX,
                OriginOffsetZ = originOffsetZ
            };

            Material mat = BuildBiomeTerrainMaterial(effectiveCfg, sampleVisualY, sampleSoil);

            OpenWorldTerrainBuildResult result = OpenWorldTerrainMeshBuilder.BuildChunkedTerrain(
                parent: parent,
                namePrefix: namePrefix,
                sizeMeters: safeSize,
                sampleVisualY: sampleVisualY,
                sampleVertexColor: null,
                uvMetersPerTile: safeSize,
                albedoTexPath: null,
                normalTexPath: null,
                metallic: 0f,
                smoothness: 0.25f,
                tint: Color.white,
                skipChunkPredicate: null,
                chunksPerSide: chunksPerSide,
                quadsPerChunk: quadsPerChunk,
                addMeshColliders: addMeshColliders,
                originOffsetX: originOffsetX,
                originOffsetZ: originOffsetZ,
                customMaterialOverride: mat);

            if (result != null && result.Chunks != null)
            {
                float halfSize = safeSize * 0.5f;
                float minWorldX = originOffsetX - halfSize;
                float minWorldZ = originOffsetZ - halfSize;
                float invSize = 1f / safeSize;

                for (int i = 0; i < result.Chunks.Count; i++)
                {
                    var mr = result.Chunks[i];
                    if (mr == null) continue;
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;

                    Mesh mesh = mf.sharedMesh;
                    Vector3[] verts = mesh.vertices;
                    Vector3 localOrigin = mr.transform.localPosition;
                    var normalizedUvs = new Vector2[verts.Length];

                    for (int vi = 0; vi < verts.Length; vi++)
                    {
                        float wx = localOrigin.x + verts[vi].x;
                        float wz = localOrigin.z + verts[vi].z;
                        normalizedUvs[vi] = new Vector2(
                            Mathf.Clamp01((wx - minWorldX) * invSize),
                            Mathf.Clamp01((wz - minWorldZ) * invSize));
                    }

                    mesh.uv = normalizedUvs;
                    mesh.RecalculateTangents();
                }
            }

            return result;
        }

        private static void BuildSplatTextures(
            string matName,
            int res,
            float worldSize,
            float originOffsetX,
            float originOffsetZ,
            Func<float, float, float> sampleHeightY,
            Func<float, float, float, float, PlanetarySoilSample> sampleSoil,
            out Texture2D control0,
            out Texture2D control1)
        {
            control0 = new Texture2D(res, res, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = matName + "_Control0",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            control1 = new Texture2D(res, res, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = matName + "_Control1",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var p0 = new Color32[res * res];
            var p1 = new Color32[res * res];

            float halfSize = worldSize * 0.5f;
            float minX = originOffsetX - halfSize;
            float maxX = originOffsetX + halfSize;
            float minZ = originOffsetZ - halfSize;
            float maxZ = originOffsetZ + halfSize;
            float inv = 1f / (res - 1);
            float step = Mathf.Clamp(worldSize * inv, 0.5f, 4.0f);
            float twoStep = step * 2f;

            Func<float, float, float> heightFn = sampleHeightY ?? ((x, z) => 0f);

            for (int iz = 0; iz < res; iz++)
            {
                float wz = minZ + iz * inv * worldSize;
                float zD = Mathf.Max(minZ, wz - step);
                float zU = Mathf.Min(maxZ, wz + step);
                float dzSpan = Mathf.Max(0.001f, zU - zD);
                int row = iz * res;

                for (int ix = 0; ix < res; ix++)
                {
                    float wx = minX + ix * inv * worldSize;
                    float xL = Mathf.Max(minX, wx - step);
                    float xR = Mathf.Min(maxX, wx + step);
                    float dxSpan = Mathf.Max(0.001f, xR - xL);

                    float h = SafeFloat(heightFn(wx, wz));
                    float hL = SafeFloat(heightFn(xL, wz));
                    float hR = SafeFloat(heightFn(xR, wz));
                    float hD = SafeFloat(heightFn(wx, zD));
                    float hU = SafeFloat(heightFn(wx, zU));

                    float dhdx = (hR - hL) / (dxSpan > 0.001f ? dxSpan : twoStep);
                    float dhdz = (hU - hD) / (dzSpan > 0.001f ? dzSpan : twoStep);
                    float gradSq = dhdx * dhdx + dhdz * dhdz;
                    float slope01 = Mathf.Clamp01(1f - 1f / Mathf.Sqrt(1f + gradSq));

                    PlanetarySoilSample s = sampleSoil != null
                        ? sampleSoil(wx, wz, h, slope01)
                        : new PlanetarySoilSample { W0 = 1f };

                    float w0 = Mathf.Max(0f, SafeFloat(s.W0));
                    float w1 = Mathf.Max(0f, SafeFloat(s.W1));
                    float w2 = Mathf.Max(0f, SafeFloat(s.W2));
                    float w3 = Mathf.Max(0f, SafeFloat(s.W3));
                    float w4 = Mathf.Max(0f, SafeFloat(s.W4));
                    float w5 = Mathf.Max(0f, SafeFloat(s.W5));
                    float sum = w0 + w1 + w2 + w3 + w4 + w5;
                    if (sum <= 1e-6f)
                    {
                        w0 = 1f;
                        w1 = w2 = w3 = w4 = w5 = 0f;
                    }
                    else
                    {
                        float invSum = 1f / sum;
                        w0 *= invSum;
                        w1 *= invSum;
                        w2 *= invSum;
                        w3 *= invSum;
                        w4 *= invSum;
                        w5 *= invSum;
                    }

                    float wet = Mathf.Clamp01(SafeFloat(s.Wetness01));
                    float em = Mathf.Clamp01(SafeFloat(s.Emissive01));

                    int idx = row + ix;
                    p0[idx] = new Color32(ToByte(w0), ToByte(w1), ToByte(w2), ToByte(w3));
                    p1[idx] = new Color32(ToByte(w4), ToByte(w5), ToByte(wet), ToByte(em));
                }
            }

            control0.SetPixels32(p0);
            control0.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            control1.SetPixels32(p1);
            control1.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        private static byte ToByte(float v01)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(v01 * 255f), 0, 255);
        }

        private static float SafeFloat(float v)
        {
            return IsFinite(v) ? v : 0f;
        }

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        private static bool IsFinitePositive(float v)
        {
            return IsFinite(v) && v > 0f;
        }

        private static string GetArrayValue(string[] arr, int index)
        {
            if (arr == null || index < 0 || index >= arr.Length)
                return null;
            return arr[index];
        }
    }
}
