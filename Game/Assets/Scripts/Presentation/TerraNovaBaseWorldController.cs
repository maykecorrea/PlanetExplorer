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
        public const string AmbientLoopResourcePath = "Audio/SFX/world/sfx_world_amb_terranova_base_loop_01";
        public const string ExternalPropPrefix = "res:";
        private const float ChunkSize = 16f;
        private const float WaterSurfaceY = 0.18f;
        private const float AmbientBaseVolume = 0.22f;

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

        private readonly struct HideableDoodad
        {
            public readonly GameObject Go;
            public readonly int TileX;
            public readonly int TileZ;

            public HideableDoodad(GameObject go, int tx, int tz)
            {
                Go = go;
                TileX = tx;
                TileZ = tz;
            }
        }

        private GameObject _root;
        private bool _loadFailed;
        private readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();
        private readonly List<HideableDoodad> _hideableDoodads = new List<HideableDoodad>();
        private Material _litTemplate;
        private bool _ownsLitTemplate;
        private Material _amberCrystalMat;
        private AudioSource _ambientSource;
        private bool _visible;

        public bool IsLoaded => _root != null;
        public bool IsVisible => _visible;
        public int PropInstanceCount { get; private set; }
        public int HideableDoodadCount => _hideableDoodads.Count;

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        /// <summary>Indica se o prop é vegetação rasteira do platô que se oculta automaticamente sob construções/plantios.</summary>
        public static bool IsHideablePlateauDoodad(string asset)
        {
            if (string.IsNullOrEmpty(asset)) return false;
            return string.Equals(asset, "tuft", StringComparison.OrdinalIgnoreCase)
                || string.Equals(asset, "sprout", StringComparison.OrdinalIgnoreCase)
                || string.Equals(asset, "flower_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(asset, "flower_02", StringComparison.OrdinalIgnoreCase)
                || string.Equals(asset, "mushroom_01", StringComparison.OrdinalIgnoreCase)
                || string.Equals(asset, "mushroom_02", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Mostra/oculta o mundo autoral. Retorna true quando o mundo está visível.</summary>
        public bool Sync(bool visible, Transform parent)
        {
            _visible = visible;
            if (!visible)
            {
                if (_root != null && _root.activeSelf) _root.SetActive(false);
                SyncAmbientAudio(false);
                return false;
            }
            if (_root == null && !_loadFailed) Build(parent);
            if (_root == null)
            {
                SyncAmbientAudio(false);
                return false;
            }
            if (!_root.activeSelf) _root.SetActive(true);
            SyncAmbientAudio(true);
            return true;
        }

        /// <summary>Oculta tufos/flores/cogumelos do platô nos tiles ocupados por construções, plantações ou fazenda.</summary>
        public void SyncOccupiedTiles(WorldGrid3D grid)
        {
            if (grid == null || _hideableDoodads.Count == 0) return;
            for (int i = 0; i < _hideableDoodads.Count; i++)
            {
                var d = _hideableDoodads[i];
                if (d.Go == null) continue;
                bool hidden = ShouldHideDoodadAtTile(grid, d.TileX, d.TileZ);
                if (d.Go.activeSelf == hidden) d.Go.SetActive(!hidden);
            }
        }

        /// <summary>Regra pura: retorna true quando o tile está ocupado por prédio, plantação, fazenda ou água.</summary>
        public static bool ShouldHideDoodadAtTile(WorldGrid3D grid, int tx, int tz)
        {
            if (grid == null) return false;
            var cell = grid.PeekTile(tx, tz);
            if (cell == null) return false;
            if (cell.Structure != null) return true;
            if (cell.IsFarmZone) return true;
            if (cell.Crop != null && (cell.Crop.IsTilled || !string.IsNullOrEmpty(cell.Crop.CropId))) return true;
            if (cell.Ground == GroundType.Water || cell.Ground == GroundType.LavaCrust) return true;
            return false;
        }

        private void Update()
        {
            if (_ambientSource != null && _ambientSource.isPlaying)
                _ambientSource.volume = Mathf.Clamp01(GameSettingsManager.AmbientVolume * AmbientBaseVolume);
        }

        private void OnDisable() => SyncAmbientAudio(false);

        private void OnDestroy()
        {
            SyncAmbientAudio(false);
            if (_ambientSource != null)
            {
                GameSettingsManager.UnregisterAmbientSource(_ambientSource);
                _ambientSource = null;
            }
            foreach (var kv in _materials)
                SafeDestroy(kv.Value);
            _materials.Clear();
            SafeDestroy(_amberCrystalMat);
            _amberCrystalMat = null;
            if (_ownsLitTemplate && _litTemplate != null)
                SafeDestroy(_litTemplate);
            _litTemplate = null;
            _ownsLitTemplate = false;
        }

        private void SyncAmbientAudio(bool play)
        {
            if (!Application.isPlaying) return;
            if (!play)
            {
                if (_ambientSource != null && _ambientSource.isPlaying) _ambientSource.Stop();
                return;
            }
            if (_ambientSource == null)
            {
                var clip = Resources.Load<AudioClip>(AmbientLoopResourcePath);
                if (clip == null) return;
                var go = new GameObject("TNB_AmbientAudio");
                go.transform.SetParent(_root != null ? _root.transform : transform, false);
                _ambientSource = go.AddComponent<AudioSource>();
                _ambientSource.clip = clip;
                _ambientSource.loop = true;
                _ambientSource.spatialBlend = 0f;
                _ambientSource.playOnAwake = false;
                GameSettingsManager.RegisterAmbientSource(_ambientSource);
            }
            _ambientSource.volume = Mathf.Clamp01(GameSettingsManager.AmbientVolume * AmbientBaseVolume);
            if (!_ambientSource.isPlaying) _ambientSource.Play();
        }

        private Material LitTemplate()
        {
            if (_litTemplate != null) return _litTemplate;
            _litTemplate = Resources.Load<Material>("HD2D_PBRNormalTemplate") ?? Resources.Load<Material>("HD2D_LitTemplate");
            if (_litTemplate == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Universal Render Pipeline/Unlit")
                      ?? Shader.Find("Sprites/Default");
                _litTemplate = new Material(sh);
                _ownsLitTemplate = true;
            }
            return _litTemplate;
        }

        private static Texture2D LoadTex(string stem, bool normal)
        {
            if (string.IsNullOrEmpty(stem)) return null;
            return Resources.Load<Texture2D>(TextureResourceFolder + stem);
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

            string nstem = d.name == "tnb_tuft_0" ? "tnb_shrub_0_n" : (!string.IsNullOrEmpty(d.name) ? d.name + "_n" : null);
            var n = nstem != null ? LoadTex(nstem, true) : null;
            if (n != null)
            {
                m.SetTexture("_BumpMap", n);
                m.SetFloat("_BumpScale", d.name == "tnb_shrub_0" || d.name == "tnb_tuft_0" ? 1f : 0.85f);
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

        private Material GetAmberCrystalMaterial()
        {
            if (_amberCrystalMat != null) return _amberCrystalMat;
            var m = new Material(LitTemplate()) { name = "TNB_AmberCrystal" };
            var albedo = Resources.Load<Texture2D>("Textures/KharDun/khardun_crystal_gem_albedo");
            var normal = Resources.Load<Texture2D>("Textures/KharDun/khardun_crystal_gem_normal");
            var emissive = Resources.Load<Texture2D>("Textures/KharDun/khardun_crystal_gem_emissive");
            if (albedo != null) { m.SetTexture("_BaseMap", albedo); m.mainTexture = albedo; }
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", 1.0f); m.EnableKeyword("_NORMALMAP"); }
            m.SetColor("_BaseColor", new Color(1.0f, 0.68f, 0.24f, 1f));
            m.color = new Color(1.0f, 0.68f, 0.24f, 1f);
            m.SetFloat("_Metallic", 0.15f);
            m.SetFloat("_Smoothness", 0.82f);
            m.EnableKeyword("_EMISSION");
            if (emissive != null) m.SetTexture("_EmissionMap", emissive);
            m.SetColor("_EmissionColor", new Color(1.15f, 0.52f, 0.12f, 1f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.enableInstancing = true;
            _amberCrystalMat = m;
            return _amberCrystalMat;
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
            return m;
        }

        private void ApplyMaterials(GameObject go, Dictionary<string, MaterialData> defs)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var src = r.sharedMaterials;
                if (src == null || src.Length == 0) continue;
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

        private void PrepareExternalPropInstance(GameObject go, string assetKey, string resPath, bool hideable)
        {
            if (hideable)
            {
                foreach (var col in go.GetComponentsInChildren<Collider>(true))
                    SafeDestroy(col);
            }

            if (assetKey.IndexOf("orange_crystal", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var crystalMat = GetAmberCrystalMaterial();
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var srcMats = r.sharedMaterials;
                    int matCount = srcMats != null ? srcMats.Length : 0;
                    if (matCount == 0) continue;
                    var mats = new Material[matCount];
                    for (int i = 0; i < mats.Length; i++) mats[i] = crystalMat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                }
                return;
            }

            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(go, resPath);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = hideable ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.receiveShadows = true;
                var sm = r.sharedMaterials;
                if (sm == null) continue;
                for (int i = 0; i < sm.Length; i++)
                    if (sm[i] != null) sm[i].enableInstancing = true;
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
            _hideableDoodads.Clear();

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

            // Biblioteca de props: meshes internos de tnb_props.fbx + prefabs externos via prefixo "res:".
            var lib = Instantiate(propsPrefab, _root.transform);
            lib.name = "TNB_PropLibrary";
            ApplyMaterials(lib, defs);
            var libMeshes = new Dictionary<string, MeshFilter>();
            foreach (var mf in lib.GetComponentsInChildren<MeshFilter>(true)) libMeshes[mf.gameObject.name] = mf;
            var propMap = new Dictionary<string, string>();
            if (data.props != null) foreach (var p in data.props) propMap[p.asset] = p.@object;

            var extPrefabs = new Dictionary<string, GameObject>();
            var chunks = new Dictionary<long, Transform>();
            var extRoot = new GameObject("TNB_ExternalProps").transform;
            extRoot.SetParent(_root.transform, false);
            var doodadsRoot = new GameObject("TNB_PlateauDoodads").transform;
            doodadsRoot.SetParent(_root.transform, false);

            float tileScale = PlanetSurfaceRenderer.TileScale;
            int count = 0;
            if (data.instances != null)
            {
                foreach (var inst in data.instances)
                {
                    if (!propMap.TryGetValue(inst.asset, out var objName) || string.IsNullOrEmpty(objName)) continue;
                    bool hideable = IsHideablePlateauDoodad(inst.asset);
                    float s = inst.s > 0f ? inst.s : 1f;

                    if (objName.StartsWith(ExternalPropPrefix, StringComparison.Ordinal))
                    {
                        string resPath = objName.Substring(ExternalPropPrefix.Length);
                        if (!extPrefabs.TryGetValue(resPath, out var extPrefab))
                        {
                            extPrefab = Resources.Load<GameObject>(resPath);
                            extPrefabs[resPath] = extPrefab;
                        }
                        if (extPrefab == null) continue;

                        var go = Instantiate(extPrefab, hideable ? doodadsRoot : extRoot);
                        go.name = "TNB_" + inst.asset;
                        go.transform.localPosition = new Vector3(inst.x, inst.y, inst.z);
                        go.transform.localRotation = Quaternion.Euler(0f, inst.yaw, 0f) * extPrefab.transform.localRotation;
                        go.transform.localScale = extPrefab.transform.localScale * s;
                        PrepareExternalPropInstance(go, inst.asset, resPath, hideable);
                        if (hideable)
                            _hideableDoodads.Add(new HideableDoodad(go, Mathf.RoundToInt(inst.x / tileScale), Mathf.RoundToInt(inst.z / tileScale)));
                        count++;
                        continue;
                    }

                    if (!libMeshes.TryGetValue(objName, out var src)) continue;
                    Transform targetParent;
                    if (hideable)
                    {
                        targetParent = doodadsRoot;
                    }
                    else
                    {
                        int cx = Mathf.FloorToInt(inst.x / ChunkSize), cz = Mathf.FloorToInt(inst.z / ChunkSize);
                        long key = ((long)(cx + 4096) << 20) | (long)(cz + 4096);
                        if (!chunks.TryGetValue(key, out targetParent))
                        {
                            var cgo = new GameObject($"TNB_Chunk_{cx}_{cz}");
                            cgo.transform.SetParent(_root.transform, false);
                            targetParent = cgo.transform;
                            chunks[key] = targetParent;
                        }
                    }

                    var mgo = new GameObject("TNB_" + inst.asset);
                    mgo.transform.SetParent(targetParent, false);
                    mgo.transform.localPosition = new Vector3(inst.x, inst.y, inst.z);
                    mgo.transform.localRotation = Quaternion.Euler(0f, inst.yaw, 0f) * AxisFix(lib.transform, src.transform);
                    mgo.transform.localScale = Vector3.one * s;
                    mgo.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
                    var mr = mgo.AddComponent<MeshRenderer>();
                    var sr = src.GetComponent<MeshRenderer>();
                    if (sr != null) mr.sharedMaterials = sr.sharedMaterials;
                    mr.shadowCastingMode = hideable ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    if (hideable)
                        _hideableDoodads.Add(new HideableDoodad(mgo, Mathf.RoundToInt(inst.x / tileScale), Mathf.RoundToInt(inst.z / tileScale)));
                    count++;
                }
            }
            PropInstanceCount = count;
            SafeDestroy(lib);
            foreach (var kv in chunks) StaticBatchingUtility.Combine(kv.Value.gameObject);
        }
    }
}
