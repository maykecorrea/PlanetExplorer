using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador oficial do Mapa Base 3D da 1ª Fase ("Terra Nova — Colônia Soberana de ANU").
    /// Carrega `Resources/Models/Environment/stage01_terra_nova_base_map.fbx`, aplica materiais PBR URP Lit,
    /// indexa os 12 Sockets Arquitetônicos de Construção (`Socket_*`) e as 48 Âncoras de Cenário (`Anchor_*`),
    /// e popula automaticamente todas as 48 Âncoras de Cenário (Árvores, Cogumelos, Flores, Cristais Laranja e Pilares)
    /// + o Disco de Checkpoint de ANU em `Socket_Checkpoint_Anu`.
    /// </summary>
    public class Stage01TerraNovaMapController : MonoBehaviour
    {
        public const string Stage01MapResourcePath = "Models/Environment/stage01_terra_nova_base_map";
        public const string Stage01PropResourcePrefix = "Models/Stage01Props/";
        public const string FallbackCheckpointDiscResourcePath = "Models/Props/checkpoint_disc_anu";

        private static readonly string[] TreeCycle =
        {
            "prop_tree_lush_01", "prop_tree_lush_02", "prop_tree_lush_01", "prop_tree_ancient_dead"
        };

        private static readonly string[] RockCycle =
        {
            "prop_orange_crystal_01", "prop_orange_crystal_02", "prop_orange_crystal_03",
            "prop_orange_crystal_04", "prop_orange_crystal_05", "prop_orange_crystal_06",
            "prop_basalt_boulder"
        };

        private Transform _root;
        private GameObject _mapInstance;
        private GameObject _checkpointInstance;
        private bool _isActiveForCurrentPlanet;

        private readonly Dictionary<string, Transform> _socketsByName =
            new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Transform> _buildingSockets = new List<Transform>();
        private readonly List<Transform> _propAnchors = new List<Transform>();
        private readonly List<GameObject> _populatedPropInstances = new List<GameObject>();

        public bool IsLoaded => _mapInstance != null;
        public bool IsActiveForCurrentPlanet => _isActiveForCurrentPlanet && _mapInstance != null && _mapInstance.activeSelf;
        public int BuildingSocketCount => _buildingSockets.Count;
        public int PropAnchorCount => _propAnchors.Count;
        public int PopulatedPropCount => _populatedPropInstances.Count;
        public GameObject MapInstance => _mapInstance;

        public void EnsureRoot(Transform parent)
        {
            if (_root == null)
            {
                var existing = parent != null ? parent.Find("Stage01BaseMapRoot") : null;
                _root = existing != null ? existing : new GameObject("Stage01BaseMapRoot").transform;
                if (parent != null && _root.parent != parent)
                    _root.SetParent(parent, false);
            }
        }

        public bool EnsureLoaded()
        {
            if (_mapInstance != null)
                return true;

            EnsureRoot(transform);
            var prefab = Resources.Load<GameObject>(Stage01MapResourcePath);
            if (prefab == null)
                return false;

            _mapInstance = Instantiate(prefab, _root);
            _mapInstance.name = "Stage01_TerraNova_BaseMap_3D";
            _mapInstance.transform.localPosition = Vector3.zero;
            _mapInstance.transform.localRotation = Quaternion.identity;
            _mapInstance.transform.localScale = Vector3.one;

            // Remove colliders eventualmente gerados na malha base para não interferir nos TileColliderTags clicáveis
            foreach (var col in _mapInstance.GetComponentsInChildren<Collider>(true))
                SafeDestroy(col);

            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(_mapInstance, "stage01_terra_nova_base_map");
            IndexAllSocketsAndAnchors();
            EnsureCheckpointDiscOnSocket();
            PopulateAllScenarioAnchors();
            return true;
        }

        public void SetActiveForStage01(bool active)
        {
            _isActiveForCurrentPlanet = active;
            if (active)
                EnsureLoaded();

            if (_root != null)
                _root.gameObject.SetActive(active && _mapInstance != null);
        }

        public void SetVisible(bool visible)
        {
            if (_root != null)
                _root.gameObject.SetActive(visible && _isActiveForCurrentPlanet && _mapInstance != null);
        }

        public bool TryGetSocket(string socketName, out Transform socketTransform)
        {
            if (string.IsNullOrEmpty(socketName))
            {
                socketTransform = null;
                return false;
            }
            EnsureLoaded();
            return _socketsByName.TryGetValue(socketName, out socketTransform) && socketTransform != null;
        }

        public List<Transform> GetPropAnchorsByPrefix(string prefix)
        {
            EnsureLoaded();
            var result = new List<Transform>();
            if (string.IsNullOrEmpty(prefix))
                return result;

            for (int i = 0; i < _propAnchors.Count; i++)
            {
                var tr = _propAnchors[i];
                if (tr != null && tr.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    result.Add(tr);
            }
            return result;
        }

        public GameObject AttachAssetToSocket(string socketName, GameObject assetPrefab, float uniformScale = 1f, bool applyAAAMaterials = true)
        {
            if (assetPrefab == null || !TryGetSocket(socketName, out var socket))
                return null;

            var inst = Instantiate(assetPrefab, socket);
            inst.name = $"{assetPrefab.name}_At_{socketName}";
            inst.transform.localPosition = Vector3.zero;
            // Preserva a rotação nativa do Prefab FBX (evita derrubar árvores, cristais, cogumelos e checkpoint 90° de lado!)
            inst.transform.localRotation = assetPrefab.transform.localRotation;
            inst.transform.localScale = Vector3.Scale(assetPrefab.transform.localScale, Vector3.one * uniformScale);

            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                SafeDestroy(col);
            SolidWorldPropColliders.EnsureOnProp(inst);

            if (applyAAAMaterials)
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, assetPrefab.name);

            // Alinha a base do prop exatamente sobre a superfície do socket (zero flutuando/enterrado!)
            var rends = inst.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int r = 1; r < rends.Length; r++) b.Encapsulate(rends[r].bounds);
                float dy = socket.position.y - b.min.y;
                if (Mathf.Abs(dy) > 0.005f && Mathf.Abs(dy) < 10f)
                    inst.transform.position += new Vector3(0f, dy, 0f);
            }

            return inst;
        }

        public int PopulateAllScenarioAnchors()
        {
            if (_populatedPropInstances.Count > 0)
                return _populatedPropInstances.Count;

            // 1. 16 Árvores (Anchor_Tree_01..16)
            for (int i = 1; i <= 16; i++)
            {
                string propId = TreeCycle[(i - 1) % TreeCycle.Length];
                float scale = 0.88f + (i % 3) * 0.12f;
                TryMountStage01Prop($"Anchor_Tree_{i:D2}", propId, scale);
            }

            // 2. 8 Cogumelos Bioluminescentes (Anchor_Mushroom_01..08)
            for (int i = 1; i <= 8; i++)
            {
                string propId = (i % 2 == 1) ? "prop_mushroom_bio_01" : "prop_mushroom_bio_02";
                float scale = 0.95f + (i % 2) * 0.15f;
                TryMountStage01Prop($"Anchor_Mushroom_{i:D2}", propId, scale);
            }

            // 3. 10 Flores Alienígenas (Anchor_Flower_01..10)
            for (int i = 1; i <= 10; i++)
            {
                string propId = (i % 2 == 1) ? "prop_flower_alien_01" : "prop_flower_alien_02";
                TryMountStage01Prop($"Anchor_Flower_{i:D2}", propId, 1.0f);
            }

            // 4. 10 Pedras-Cristal Laranja & Basalto (Anchor_OrangeRock_01..10)
            for (int i = 1; i <= 10; i++)
            {
                string propId = RockCycle[(i - 1) % RockCycle.Length];
                TryMountStage01Prop($"Anchor_OrangeRock_{i:D2}", propId, 1.05f);
            }

            // 5. 4 Pilares de Cristal Laranja nos 4 Cantos (Anchor_CrystalPillar_01..04)
            for (int i = 1; i <= 4; i++)
            {
                TryMountStage01Prop($"Anchor_CrystalPillar_{i:D2}", "prop_orange_crystal_06", 1.45f);
            }

            return _populatedPropInstances.Count;
        }

        private void TryMountStage01Prop(string anchorName, string propId, float scale)
        {
            var prefab = Resources.Load<GameObject>(Stage01PropResourcePrefix + propId);
            if (prefab == null) return;
            var mounted = AttachAssetToSocket(anchorName, prefab, scale, applyAAAMaterials: true);
            if (mounted != null)
                _populatedPropInstances.Add(mounted);
        }

        private void IndexAllSocketsAndAnchors()
        {
            _socketsByName.Clear();
            _buildingSockets.Clear();
            _propAnchors.Clear();
            if (_mapInstance == null) return;

            var allTransforms = _mapInstance.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                if (tr == null || tr == _mapInstance.transform) continue;
                string n = tr.name;
                if (n.StartsWith("Socket_", StringComparison.OrdinalIgnoreCase))
                {
                    _socketsByName[n] = tr;
                    _buildingSockets.Add(tr);
                }
                else if (n.StartsWith("Anchor_", StringComparison.OrdinalIgnoreCase))
                {
                    _socketsByName[n] = tr;
                    _propAnchors.Add(tr);
                }
            }
        }

        private void EnsureCheckpointDiscOnSocket()
        {
            if (_checkpointInstance != null) return;
            if (!TryGetSocket("Socket_Checkpoint_Anu", out _)) return;

            var discPrefab = Resources.Load<GameObject>(Stage01PropResourcePrefix + "base_checkpoint_anu")
                             ?? Resources.Load<GameObject>(FallbackCheckpointDiscResourcePath);
            if (discPrefab == null)
            {
                Debug.LogError($"{InteractableVisualGuard.LogTag} Socket_Checkpoint_Anu sem modelo 3D: nenhum prefab de checkpoint encontrado em Resources.");
                return;
            }

            _checkpointInstance = AttachAssetToSocket("Socket_Checkpoint_Anu", discPrefab, uniformScale: 1.05f, applyAAAMaterials: true);
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
