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
            inst.transform.localRotation = Quaternion.Euler(0f, YawOffsetDegrees, 0f);
            inst.transform.localScale = Vector3.one;

            ScaleAndGroundToHeight(inst, transform.position.y, TargetHeightMeters);
            MountedRealModel = inst;
            SolidWorldPropColliders.EnsureOnProp(inst);
            var khar = FindFirstObjectByType<KharDunSceneRuntimeController>();
            khar?.RefreshPropNavigationBlocks();

            if (PlaceholderVisual != null)
                PlaceholderVisual.SetActive(false);

            return true;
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
