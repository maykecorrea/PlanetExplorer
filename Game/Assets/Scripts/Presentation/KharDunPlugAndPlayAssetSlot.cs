using System;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Encaixe 3D Plug & Play colocado em cada socket que ainda aguarda modelo 3D final
    /// (ex: boss_colosso_subterraneo, treasure_chest_anu, cavern_stone_monster, camp_shelter_khardun,
    /// camp_supplies_khardun, korr_shelter_crias_feridos, wreckage_debris_01..05).
    /// - Enquanto o modelo .fbx não existir em Resources/Models/KharDun/{AssetKey}, mantém o cubo placeholder nomeado.
    /// - No segundo em que o modelo .fbx existir (em runtime OU via Menu 1-Clique no Editor),
    ///   instancia o modelo 3D real na escala e altura exatas no chão e desativa o cubo placeholder automaticamente!
    /// </summary>
    public sealed class KharDunPlugAndPlayAssetSlot : MonoBehaviour
    {
        [Header("Identificação do Encaixe Plug & Play")]
        public string AssetKey = "";
        public string ResourcesModelPath = "";
        public float TargetHeightMeters = 2.0f;
        public float YawOffsetDegrees = 0f;
        public bool IsStaticProp = true;

        [Header("Referências Automáticas")]
        public GameObject PlaceholderVisual;
        public GameObject MountedRealModel;

        public bool HasRealModelMounted => MountedRealModel != null;

        private void Start()
        {
            TryMountRealModelAtRuntime();
        }

        public bool TryMountRealModelAtRuntime()
        {
            if (MountedRealModel != null) return true;
            if (string.IsNullOrWhiteSpace(ResourcesModelPath)) return false;

            var prefab = Resources.Load<GameObject>(ResourcesModelPath);
            if (prefab == null) return false;

            return MountPrefabInstance(prefab);
        }

        public bool MountPrefabInstance(GameObject prefab)
        {
            if (prefab == null) return false;
            if (MountedRealModel != null)
            {
                if (Application.isPlaying) Destroy(MountedRealModel);
                else DestroyImmediate(MountedRealModel);
            }

            var inst = Instantiate(prefab, transform);
            inst.name = string.IsNullOrEmpty(AssetKey) ? prefab.name : AssetKey;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.Euler(0f, YawOffsetDegrees, 0f) * prefab.transform.localRotation;
            inst.transform.localScale = Vector3.one;

            ScaleAndGroundToHeight(inst, transform.position.y, TargetHeightMeters);
            MountedRealModel = inst;
            SolidWorldPropColliders.EnsureOnProp(inst);
            if (IsTreasureChestAsset(inst.name, prefab.name, ResourcesModelPath))
            {
                if (NeedsChestMaterialUpgrade(inst))
                {
                    string modelHint = string.IsNullOrWhiteSpace(AssetKey) ? prefab.name : AssetKey;
                    AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, modelHint);
                }
                EnsureSnugBoxCollider(inst);
            }
            var khar = FindFirstObjectByType<KharDunSceneRuntimeController>();
            khar?.RefreshPropNavigationBlocks();

            if (PlaceholderVisual != null)
                PlaceholderVisual.SetActive(false);

            return true;
        }

        private static bool IsTreasureChestAsset(string instanceName, string prefabName, string resourcesPath)
        {
            return ContainsChestToken(instanceName)
                || ContainsChestToken(prefabName)
                || ContainsChestToken(resourcesPath);
        }

        private static bool ContainsChestToken(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            return value.IndexOf("treasure_chest_anu", StringComparison.OrdinalIgnoreCase) >= 0
                || value.IndexOf("super_treasure_chest_anu", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool NeedsChestMaterialUpgrade(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var mats = renderers[i].sharedMaterials;
                if (mats == null || mats.Length == 0) return true;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null) return true;
                    bool hasTex = (mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null)
                        || (mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != null);
                    if (!hasTex || !mat.IsKeywordEnabled("_EMISSION"))
                        return true;
                }
            }
            return false;
        }

        private static void EnsureSnugBoxCollider(GameObject inst)
        {
            if (inst == null || inst.GetComponentInChildren<Collider>(true) != null)
                return;

            var t = inst.transform;
            bool hasBounds = false;
            Bounds localBounds = default;

            var filters = inst.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                EncapsulateTransformedBounds(ref localBounds, ref hasBounds, mf.sharedMesh.bounds, mf.transform, t);
            }

            if (!hasBounds)
            {
                var renderers = inst.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null) continue;
                    EncapsulateWorldBounds(ref localBounds, ref hasBounds, r.bounds, t);
                }
            }

            if (!hasBounds) return;
            var box = inst.AddComponent<BoxCollider>();
            box.center = localBounds.center;
            box.size = new Vector3(
                Mathf.Max(0.05f, localBounds.size.x),
                Mathf.Max(0.05f, localBounds.size.y),
                Mathf.Max(0.05f, localBounds.size.z));
        }

        private static void EncapsulateTransformedBounds(ref Bounds localBounds, ref bool hasBounds, Bounds meshBounds, Transform meshTransform, Transform root)
        {
            Vector3 c = meshBounds.center;
            Vector3 e = meshBounds.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 worldPt = meshTransform.TransformPoint(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                Vector3 localPt = root.InverseTransformPoint(worldPt);
                if (!hasBounds)
                {
                    localBounds = new Bounds(localPt, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    localBounds.Encapsulate(localPt);
                }
            }
        }

        private static void EncapsulateWorldBounds(ref Bounds localBounds, ref bool hasBounds, Bounds worldBounds, Transform root)
        {
            Vector3 c = worldBounds.center;
            Vector3 e = worldBounds.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 localPt = root.InverseTransformPoint(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                if (!hasBounds)
                {
                    localBounds = new Bounds(localPt, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    localBounds.Encapsulate(localPt);
                }
            }
        }

        private static void ScaleAndGroundToHeight(GameObject go, float groundY, float targetHeight)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            if (b.size.y > 0.001f && targetHeight > 0.01f)
            {
                float factor = targetHeight / b.size.y;
                go.transform.localScale *= factor;
            }

            b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            float dy = groundY - b.min.y;
            go.transform.position += new Vector3(0f, dy, 0f);
        }
    }
}
