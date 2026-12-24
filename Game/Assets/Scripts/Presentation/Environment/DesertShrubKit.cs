using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Kit dos arbustos secos do deserto (Zona A) refeitos do zero: 3 variações de forma x 3 LODs, cada uma com
    /// galhos (tubos afilados e curvos, textura de casca) e folhagem (cartões com atlas alpha-cutout de folhinhas secas).
    /// As malhas são geradas no Blender/Python (BlenderSource/Scripts/desert_shrubs) e salvas num .bytes (formato "SZHM"):
    /// posição, normal (dobrada para fora da copa na folhagem), UV, cor de vértice (RGB = variação de tom, A = rigidez ao vento).
    /// Quem desenha é o KharDunZoneAVegetation (GPU instancing, LOD por instância, sombra recortada).
    /// </summary>
    public sealed class DesertShrubKit
    {
        public const string DataResource = "Meshes/KharDun/ZoneA/Shrubs/ZA_Shrubs";
        public const string LeafMaterialResource = "Materials/KharDun/ZoneA/Mat_ZoneA_Shrub_Leaf";
        public const string WoodMaterialResource = "Materials/KharDun/ZoneA/Mat_ZoneA_Shrub_Wood";
        public const int Variants = 3;
        public const int Lods = 3;
        public const int Magic = 0x4D485A53; // "SZHM"
        public const int Version = 1;
        private const string AlphaToCoverageKeyword = "_ALPHATOCOVERAGE";

        /// <summary>Malha crua lida do .bytes (separada de UnityEngine.Mesh para poder ser testada sem GPU).</summary>
        public sealed class MeshData
        {
            public string Name;
            public Vector3[] Positions, Normals;
            public Vector2[] Uvs;
            public Color32[] Colors;
            public int[] Indices;
        }

        private static DesertShrubKit _shared;
        private static bool _triedLoad;

        /// <summary>Índice = variante * 3 + lod.</summary>
        public readonly Mesh[] Wood = new Mesh[Variants * Lods];
        public readonly Mesh[] Leaf = new Mesh[Variants * Lods];
        /// <summary>Um material por LOD (cada um com a sua janela de cross-fade em _LodFade).</summary>
        public readonly Material[] WoodMaterials = new Material[Lods];
        public readonly Material[] LeafMaterials = new Material[Lods];
        public bool AlphaToCoverage { get; private set; }

        public static string MeshName(int variant, int lod, bool leaf) => $"S{variant + 1}_L{lod}_{(leaf ? "Leaf" : "Wood")}";

        /// <summary>Kit compartilhado (null se faltar asset/shader; o chamador cai no desenho antigo).</summary>
        public static DesertShrubKit Shared
        {
            get
            {
                if (_triedLoad) return _shared;
                _triedLoad = true;
                try { _shared = Load(); }
                catch (Exception e) { Debug.LogWarning("[DesertShrubKit] falhou ao carregar: " + e.Message); _shared = null; }
                return _shared;
            }
        }

        public static DesertShrubKit Load()
        {
            var data = Resources.Load<TextAsset>(DataResource);
            var leafSrc = Resources.Load<Material>(LeafMaterialResource);
            var woodSrc = Resources.Load<Material>(WoodMaterialResource);
            if (data == null || leafSrc == null || woodSrc == null) return null;
            if (leafSrc.shader == null || !leafSrc.shader.isSupported || woodSrc.shader == null || !woodSrc.shader.isSupported) return null;
            var parsed = Parse(data.bytes);
            if (parsed == null || parsed.Count < Variants * Lods * 2) return null;
            var kit = new DesertShrubKit();
            var byName = new Dictionary<string, MeshData>();
            foreach (var m in parsed) byName[m.Name] = m;
            for (int v = 0; v < Variants; v++)
                for (int l = 0; l < Lods; l++)
                {
                    if (!byName.TryGetValue(MeshName(v, l, false), out var w) || !byName.TryGetValue(MeshName(v, l, true), out var f)) return null;
                    kit.Wood[v * Lods + l] = ToMesh(w);
                    kit.Leaf[v * Lods + l] = ToMesh(f);
                }
            for (int l = 0; l < Lods; l++)
            {
                kit.WoodMaterials[l] = new Material(woodSrc) { name = $"{woodSrc.name} LOD{l} (runtime)", enableInstancing = true, hideFlags = HideFlags.DontSave };
                kit.LeafMaterials[l] = new Material(leafSrc) { name = $"{leafSrc.name} LOD{l} (runtime)", enableInstancing = true, hideFlags = HideFlags.DontSave };
            }
            return kit;
        }

        /// <summary>Liga/desliga alpha-to-coverage (borda suave com MSAA; sem MSAA o shader recorta duro).</summary>
        public void SetAlphaToCoverage(bool on)
        {
            AlphaToCoverage = on;
            foreach (var m in LeafMaterials)
            {
                if (m == null) continue;
                if (on) m.EnableKeyword(AlphaToCoverageKeyword); else m.DisableKeyword(AlphaToCoverageKeyword);
                if (m.HasProperty("_AlphaToMask")) m.SetFloat("_AlphaToMask", on ? 1f : 0f);
            }
        }

        // ------------------------------------------------------------------ cross-fade de LOD (dither)
        /// <summary>
        /// Janela de cross-fade: o LOD l entra em [in0, in1] e sai em [out0, out1] (distancia da origem da instancia, m).
        /// LOD0 nunca "entra" e LOD2 nunca "sai". O shader sorteia o dither com ruido invertido no que entra, entao os dois se completam.
        /// </summary>
        public static Vector4 LodFadeWindow(int lod, float l0, float l1, float half)
        {
            const float never = 100000f;
            float in0 = lod == 0 ? -100f : (lod == 1 ? l0 - half : l1 - half);
            float in1 = lod == 0 ? -99f : (lod == 1 ? l0 + half : l1 + half);
            float out0 = lod == 0 ? l0 - half : (lod == 1 ? l1 - half : never);
            float out1 = lod == 0 ? l0 + half : (lod == 1 ? l1 + half : never + 1f);
            return new Vector4(in0, in1, out0, out1);
        }

        /// <summary>Visibilidade (0..1) do LOD à distância d, igual ao que o shader calcula (usada pelo scatter e pelos testes).</summary>
        public static float LodVisibility(int lod, float d, float l0, float l1, float half)
        {
            var w = LodFadeWindow(lod, l0, l1, half);
            float vin = Mathf.Clamp01((d - w.x) / Mathf.Max(0.01f, w.y - w.x));
            float vout = 1f - Mathf.Clamp01((d - w.z) / Mathf.Max(0.01f, w.w - w.z));
            return vin * vout;
        }

        /// <summary>Aplica as janelas de cross-fade nos 6 materiais (chamado quando as distâncias mudam).</summary>
        public void SetLodFade(float l0, float l1, float half)
        {
            for (int l = 0; l < Lods; l++)
            {
                var w = LodFadeWindow(l, l0, l1, half);
                if (WoodMaterials[l] != null) WoodMaterials[l].SetVector(LodFadeId, w);
                if (LeafMaterials[l] != null) LeafMaterials[l].SetVector(LodFadeId, w);
            }
        }
        private static readonly int LodFadeId = Shader.PropertyToID("_LodFade");

        private static Mesh ToMesh(MeshData d)
        {
            var m = new Mesh { name = d.Name, hideFlags = HideFlags.DontSave };
            if (d.Positions.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = d.Positions;
            m.normals = d.Normals;
            m.uv = d.Uvs;
            m.colors32 = d.Colors;
            m.triangles = d.Indices;
            m.RecalculateBounds();
            m.UploadMeshData(true);
            return m;
        }

        /// <summary>Lê o .bytes (null se o cabeçalho estiver errado). Valida contagens para nunca estourar memória.</summary>
        public static List<MeshData> Parse(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 12) return null;
            var res = new List<MeshData>();
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms))
            {
                if (r.ReadInt32() != Magic || r.ReadInt32() != Version) return null;
                int count = r.ReadInt32();
                if (count < 0 || count > 256) return null;
                for (int k = 0; k < count; k++)
                {
                    var d = new MeshData { Name = r.ReadString() };
                    int nv = r.ReadInt32(), ni = r.ReadInt32();
                    if (nv <= 0 || nv > 1_000_000 || ni <= 0 || ni > 6_000_000 || ni % 3 != 0) return null;
                    d.Positions = new Vector3[nv]; d.Normals = new Vector3[nv]; d.Uvs = new Vector2[nv]; d.Colors = new Color32[nv]; d.Indices = new int[ni];
                    for (int i = 0; i < nv; i++) d.Positions[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < nv; i++) d.Normals[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < nv; i++) d.Uvs[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < nv; i++) d.Colors[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                    for (int i = 0; i < ni; i++) { int ix = r.ReadInt32(); if (ix < 0 || ix >= nv) return null; d.Indices[i] = ix; }
                    res.Add(d);
                }
            }
            return res;
        }

        /// <summary>Variação de forma (0..2) determinística pela posição: o mesmo arbusto é sempre o mesmo em qualquer sessão.</summary>
        public static int VariantFor(float x, float z)
        {
            unchecked
            {
                uint h = (uint)Mathf.FloorToInt(x * 13.37f) * 73856093u ^ (uint)Mathf.FloorToInt(z * 13.37f) * 19349663u;
                h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
                return (int)(h % (uint)Variants);
            }
        }
    }
}
