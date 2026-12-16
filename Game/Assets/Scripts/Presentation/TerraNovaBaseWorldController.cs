using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Mundo da base de Terra Nova (Parte B): terreno texturizado autoral (platô + terras selvagens + água),
    /// caminhos, falésias de rocha e cenário composto a partir dos assets do Drive do Mayke.
    /// Assets em Resources/Models/TerraNovaBase (tnb_terrain.fbx, tnb_props.fbx = biblioteca de props únicos,
    /// tnb_world.json = layout das instâncias + materiais) e Resources/Textures/TerraNovaBase.
    /// Gerado por BlenderSource/Scripts/build_terra_nova_base_world.py. Não ocupa tiles: as zonas construíveis
    /// continuam livres e as construções do Modo Construção são desenhadas por cima, como antes.
    /// </summary>
    public sealed class TerraNovaBaseWorldController : MonoBehaviour
    {
        public const string TerrainResourcePath = "Models/TerraNovaBase/tnb_terrain";
        public const string PropsResourcePath = "Models/TerraNovaBase/tnb_props";
        public const string WorldDataResourcePath = "Models/TerraNovaBase/tnb_world";
        public const string TextureResourceFolder = "Textures/TerraNovaBase/";
        private const float ChunkSize = 16f;
        private const float WaterSurfaceY = 0.18f;

        [Serializable] private class InstanceData { public string asset; public float x, y, z, yaw, s; }
        [Serializable] private class PropMapData { public string asset; public string @object; }
        [Serializable]
        private class MaterialData
        {
            public string name; public float r, g, b; public float metal, rough; public float er, eg, eb; public string albedo;
        }
        [Serializable]
        private class WorldData
        {
            public InstanceData[] instances; public PropMapData[] props; public MaterialData[] materials;
        }

        private GameObject _root;
        private bool _loadFailed;
        private readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();
        private Material _litTemplate;

        public bool IsLoaded => _root != null;
        public int PropInstanceCount { get; private set; }

        /// <summary>Mostra/oculta o mundo autoral. Retorna true quando o mundo está visível.</summary>
        public bool Sync(bool visible, Transform parent)
        {
            if (!visible)
            {
                if (_root != null && _root.activeSelf) _root.SetActive(false);
                return false;
            }
            if (_root == null && !_loadFailed) Build(parent);
            if (_root == null) return false;
            if (!_root.activeSelf) _root.SetActive(true);
            return true;
        }

        private Material LitTemplate()
        {
            if (_litTemplate != null) return _litTemplate;
            _litTemplate = Resources.Load<Material>("HD2D_PBRNormalTemplate") ?? Resources.Load<Material>("HD2D_LitTemplate");
            if (_litTemplate == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _litTemplate = new Material(sh);
            }
            return _litTemplate;
        }

        private static Texture2D LoadTex(string stem, bool normal)
        {
            if (string.IsNullOrEmpty(stem)) return null;
            var t = Resources.Load<Texture2D>(TextureResourceFolder + stem);
            if (t == null) return null;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            return t;
        }

        private Material BuildMaterial(MaterialData d)
        {
            var m = new Material(LitTemplate()) { name = "TNB_" + d.name };
            var baseCol = new Color(d.r, d.g, d.b, 1f);
            if (!string.IsNullOrEmpty(d.albedo))
            {
                var a = LoadTex(d.albedo, false);
                if (a != null) { m.SetTexture("_BaseMap", a); m.mainTexture = a; baseCol = Color.white; }
            }
            m.SetColor("_BaseColor", baseCol);
            m.color = baseCol;
            m.SetFloat("_Metallic", d.metal);
            m.SetFloat("_Smoothness", Mathf.Clamp01(1f - d.rough));
            m.SetFloat("_Surface", 0f);
            m.SetInt("_ZWrite", 1);
            m.renderQueue = (int)RenderQueue.Geometry;
            // só o arbusto tem normal map real; os demais props vieram com normal chapada e foram dispensados
            string nstem = d.name == "tnb_shrub_0" || d.name == "tnb_tuft_0" ? "tnb_shrub_0_n" : null;
            var n = nstem != null ? LoadTex(nstem, true) : null;
            if (n != null)
            {
                m.SetTexture("_BumpMap", n);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (d.er + d.eg + d.eb > 0.001f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(d.er, d.eg, d.eb, 1f));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            m.enableInstancing = true;
            return m;
        }

        private Material GroundMaterial(string name, string albedoStem, string normalStem)
        {
            var m = new Material(LitTemplate()) { name = "TNB_" + name };
            var a = LoadTex(albedoStem, false);
            if (a != null) { m.SetTexture("_BaseMap", a); m.mainTexture = a; }
            var n = LoadTex(normalStem, true);
            if (n != null) { m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.18f);
            foreach (var t in new[] { a, n }) if (t != null) t.wrapMode = TextureWrapMode.Clamp;
            return m;
        }

        private void ApplyMaterials(GameObject go, Dictionary<string, MaterialData> defs)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var src = r.sharedMaterials;
                var dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    string key = src[i] != null ? src[i].name.Replace(" (Instance)", "") : "";
                    if (!_materials.TryGetValue(key, out var mat))
                    {
                        if (key == "tnb_ground_plateau") mat = GroundMaterial(key, "tnb_ground_plateau_a", "tnb_ground_plateau_n");
                        else if (key == "tnb_ground_wilds") mat = GroundMaterial(key, "tnb_ground_wilds_a", "tnb_ground_wilds_n");
                        else if (key == "tnb_water") mat = RealisticWaterSurfaceLibrary.CreateWaterMaterial(RealisticWaterPreset.OceanCrystalBlue, "TNB_water");
                        else if (defs.TryGetValue(key, out var d)) mat = BuildMaterial(d);
                        else mat = BuildMaterial(new MaterialData { name = key, r = 0.5f, g = 0.5f, b = 0.5f, rough = 0.8f });
                        _materials[key] = mat;
                    }
                    dst[i] = mat;
                }
                r.sharedMaterials = dst;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        /// <summary>Rotação de correção de eixo do FBX (Blender costuma vir com -90° em X na raiz).</summary>
        private static Quaternion AxisFix(Transform prefabRoot, Transform meshNode)
        {
            var q = prefabRoot.localRotation;
            if (meshNode != null && meshNode != prefabRoot) q = q * meshNode.localRotation;
            return q;
        }

        private void Build(Transform parent)
        {
            var terrainPrefab = Resources.Load<GameObject>(TerrainResourcePath);
            var propsPrefab = Resources.Load<GameObject>(PropsResourcePath);
            var dataAsset = Resources.Load<TextAsset>(WorldDataResourcePath);
            if (terrainPrefab == null || propsPrefab == null || dataAsset == null)
            {
                _loadFailed = true;
                Debug.LogWarning("[TerraNovaBaseWorld] assets ausentes em Resources/Models/TerraNovaBase — mantendo o terreno em tiles.");
                return;
            }
            var data = JsonUtility.FromJson<WorldData>(dataAsset.text);
            var defs = new Dictionary<string, MaterialData>();
            if (data.materials != null) foreach (var m in data.materials) defs[m.name] = m;

            _root = new GameObject("TerraNovaBaseWorld");
            _root.transform.SetParent(parent != null ? parent : transform, false);

            var terrain = Instantiate(terrainPrefab, _root.transform);
            terrain.name = "TNB_Terrain";
            ApplyMaterials(terrain, defs);
            foreach (var r in terrain.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            var water = terrain.transform.Find("tnb_water_farfill");
            if (water != null)
            {
                var wp = water.position; wp.y = WaterSurfaceY; water.position = wp;
                var wr = water.GetComponent<Renderer>(); if (wr != null) wr.receiveShadows = false;
            }

            // Biblioteca de props: um mesh por tipo; instâncias posicionadas pelo layout.
            var lib = Instantiate(propsPrefab, _root.transform);
            lib.name = "TNB_PropLibrary";
            ApplyMaterials(lib, defs);
            var libMeshes = new Dictionary<string, MeshFilter>();
            foreach (var mf in lib.GetComponentsInChildren<MeshFilter>(true)) libMeshes[mf.gameObject.name] = mf;
            var propMap = new Dictionary<string, string>();
            if (data.props != null) foreach (var p in data.props) propMap[p.asset] = p.@object;

            var chunks = new Dictionary<long, Transform>();
            int count = 0;
            if (data.instances != null)
            {
                foreach (var inst in data.instances)
                {
                    if (!propMap.TryGetValue(inst.asset, out var objName) || !libMeshes.TryGetValue(objName, out var src)) continue;
                    int cx = Mathf.FloorToInt(inst.x / ChunkSize), cz = Mathf.FloorToInt(inst.z / ChunkSize);
                    long key = ((long)(cx + 4096) << 20) | (long)(cz + 4096);
                    if (!chunks.TryGetValue(key, out var chunk))
                    {
                        var cgo = new GameObject($"TNB_Chunk_{cx}_{cz}");
                        cgo.transform.SetParent(_root.transform, false);
                        chunk = cgo.transform;
                        chunks[key] = chunk;
                    }
                    var go = new GameObject("TNB_" + inst.asset);
                    go.transform.SetParent(chunk, false);
                    go.transform.localPosition = new Vector3(inst.x, inst.y, inst.z);
                    go.transform.localRotation = Quaternion.Euler(0f, inst.yaw, 0f) * AxisFix(lib.transform, src.transform);
                    float s = inst.s > 0f ? inst.s : 1f;
                    go.transform.localScale = Vector3.one * s;
                    go.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    var sr = src.GetComponent<MeshRenderer>();
                    if (sr != null) mr.sharedMaterials = sr.sharedMaterials;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    count++;
                }
            }
            PropInstanceCount = count;
            Destroy(lib);
            foreach (var kv in chunks) StaticBatchingUtility.Combine(kv.Value.gameObject);
        }
    }
}
