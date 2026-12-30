using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// F13 — Construtor de Limites Naturais Monumentais (Estilo Champions of Norrath):
    /// Cerca os mapas de monstros e exploração com floresta densa de árvores gigantes
    /// e paredões rochosos cuja altura (16m–26m) transcende a altura da câmera (~14.5m),
    /// transmitindo escala colossal e eliminando qualquer visão do "vazio" fora do mapa em 360°.
    /// </summary>
    public static class ScenarioMonumentalBoundaryBuilder
    {
        public sealed class BoundaryBuildReport
        {
            public int TreeCount;
            public int RockCount;
            public int TotalCount => TreeCount + RockCount;
            public float TallestPropTopY;
            public float BoundaryRadiusWorld;
            public Vector2 SafeFocusMinXZ;
            public Vector2 SafeFocusMaxXZ;
        }

        private static GameObject _cachedTreePrefab;
        private static bool _treePrefabSearched;
        private static Material _fallbackBarkMat;
        private static Material _fallbackFoliageMat;
        private static Material _rockWallMat;

        public static BoundaryBuildReport BuildPerimeter(
            Transform parentRoot,
            Vector3 centerWorld,
            float playableRadiusWorld,
            float groundY,
            float cameraWorldHeight,
            List<GameObject> trackIntoList = null,
            int seed = 1337)
        {
            var report = new BoundaryBuildReport
            {
                BoundaryRadiusWorld = Mathf.Max(8f, playableRadiusWorld)
            };

            if (parentRoot == null) return report;

            float safeInner = Mathf.Max(4f, playableRadiusWorld * 0.72f);
            report.SafeFocusMinXZ = new Vector2(centerWorld.x - safeInner, centerWorld.z - safeInner);
            report.SafeFocusMaxXZ = new Vector2(centerWorld.x + safeInner, centerWorld.z + safeInner);

            EnsureAssets();

            var holder = new GameObject("Scenario_MonumentalBoundaries");
            holder.transform.SetParent(parentRoot, false);
            holder.transform.position = Vector3.zero;
            trackIntoList?.Add(holder);

            var rng = new System.Random(seed);

            // Altura mínima garantida para transcender a câmera (~14.5m -> colocamos topos de 18m a 27m)
            float minTranscendentHeight = Mathf.Max(18.0f, cameraWorldHeight + 3.5f);

            // 1. Anel Externo de Árvores Colossais (28 árvores transcendendo a altura da câmera!)
            const int treeRingCount = 28;
            for (int i = 0; i < treeRingCount; i++)
            {
                float angle = (i / (float)treeRingCount) * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.14 - 0.07);
                float radialJitter = (float)(rng.NextDouble() * 4.5);
                float radius = playableRadiusWorld + 1.8f + radialJitter;

                Vector3 pos = new Vector3(
                    centerWorld.x + Mathf.Cos(angle) * radius,
                    groundY - 0.15f,
                    centerWorld.z + Mathf.Sin(angle) * radius);

                // A cada 2 árvores, uma é monumental transcendente (> cameraWorldHeight)
                bool isColossal = (i % 2 == 0);
                float targetHeight = isColossal
                    ? minTranscendentHeight + (float)(rng.NextDouble() * 7.5)
                    : Mathf.Max(11.5f, cameraWorldHeight * 0.85f) + (float)(rng.NextDouble() * 4.5);

                GameObject treeGo = SpawnGiantTree(holder.transform, $"MonumentalTree_{i}", pos, targetHeight, (float)(rng.NextDouble() * 360.0));
                if (treeGo != null)
                {
                    report.TreeCount++;
                    float topY = pos.y + targetHeight;
                    if (topY > report.TallestPropTopY)
                        report.TallestPropTopY = topY;
                }
            }

            // 2. Anel de Paredões Rochosos & Megálitos (20 formações fechando a linha de visão 360°)
            const int rockCount = 20;
            for (int i = 0; i < rockCount; i++)
            {
                float angle = ((i + 0.5f) / rockCount) * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.12 - 0.06);
                float radius = playableRadiusWorld + 0.9f + (float)(rng.NextDouble() * 3.0);

                Vector3 pos = new Vector3(
                    centerWorld.x + Mathf.Cos(angle) * radius,
                    groundY - 0.35f,
                    centerWorld.z + Mathf.Sin(angle) * radius);

                bool isToweringCliff = (i % 4 == 0);
                float rockHeight = isToweringCliff
                    ? minTranscendentHeight + (float)(rng.NextDouble() * 4.0)
                    : 5.5f + (float)(rng.NextDouble() * 6.5);
                float rockWidth = 4.2f + (float)(rng.NextDouble() * 4.2);
                float rockDepth = 3.5f + (float)(rng.NextDouble() * 3.5);

                GameObject rockGo = SpawnMegalithRock(holder.transform, $"MonumentalRock_{i}", pos, new Vector3(rockWidth, rockHeight, rockDepth), angle * Mathf.Rad2Deg);
                if (rockGo != null)
                {
                    report.RockCount++;
                    float topY = pos.y + rockHeight;
                    if (topY > report.TallestPropTopY)
                        report.TallestPropTopY = topY;
                }
            }

            return report;
        }

        private static GameObject SpawnGiantTree(Transform parent, string name, Vector3 pos, float targetHeight, float yawDeg)
        {
            if (_cachedTreePrefab != null)
            {
                var inst = Object.Instantiate(_cachedTreePrefab, parent);
                inst.name = name;
                inst.transform.position = pos;
                inst.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

                // Calcula bounds reais do prefab para escalar com precisão até targetHeight
                var renderers = inst.GetComponentsInChildren<Renderer>(true);
                float baseH = 4.5f;
                if (renderers != null && renderers.Length > 0)
                {
                    Bounds b = renderers[0].bounds;
                    for (int r = 1; r < renderers.Length; r++)
                        b.Encapsulate(renderers[r].bounds);
                    if (b.size.y > 0.25f)
                        baseH = b.size.y;
                }

                float scaleFactor = Mathf.Clamp(targetHeight / baseH, 1.8f, 9.5f);
                inst.transform.localScale = new Vector3(scaleFactor * 0.92f, scaleFactor, scaleFactor * 0.92f);

                // Remove colliders desnecessários de renderização visual
                var cols = inst.GetComponentsInChildren<Collider>(true);
                for (int c = 0; c < cols.Length; c++)
                    SafeDestroy(cols[c]);

                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, "Models/Props/tree");
                return inst;
            }

            // Fallback geométrico elegante (tronco robusto + 3 copas cônicas/esféricas sobrepostas)
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            SafeDestroy(trunk.GetComponent<Collider>());
            trunk.name = "Trunk";
            trunk.transform.SetParent(root.transform, false);
            trunk.transform.localPosition = new Vector3(0f, targetHeight * 0.36f, 0f);
            trunk.transform.localScale = new Vector3(targetHeight * 0.085f, targetHeight * 0.36f, targetHeight * 0.085f);
            trunk.GetComponent<MeshRenderer>().sharedMaterial = _fallbackBarkMat;

            for (int tier = 0; tier < 3; tier++)
            {
                var canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                SafeDestroy(canopy.GetComponent<Collider>());
                canopy.name = $"Canopy_{tier}";
                canopy.transform.SetParent(root.transform, false);
                float tierY = targetHeight * (0.56f + tier * 0.16f);
                float radius = targetHeight * (0.34f - tier * 0.075f);
                canopy.transform.localPosition = new Vector3(0f, tierY, 0f);
                canopy.transform.localScale = new Vector3(radius * 1.45f, radius * 0.95f, radius * 1.45f);
                canopy.GetComponent<MeshRenderer>().sharedMaterial = _fallbackFoliageMat;
            }

            return root;
        }

        private static GameObject SpawnMegalithRock(Transform parent, string name, Vector3 pos, Vector3 dims, float yawDeg)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SafeDestroy(core.GetComponent<Collider>());
            core.name = "MegalithCore";
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = new Vector3(0f, dims.y * 0.45f, 0f);
            core.transform.localRotation = Quaternion.Euler(6f, 18f, -5f);
            core.transform.localScale = new Vector3(dims.x, dims.y * 0.9f, dims.z);
            core.GetComponent<MeshRenderer>().sharedMaterial = _rockWallMat;

            var shoulder = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            SafeDestroy(shoulder.GetComponent<Collider>());
            shoulder.name = "MegalithCap";
            shoulder.transform.SetParent(root.transform, false);
            shoulder.transform.localPosition = new Vector3(dims.x * 0.18f, dims.y * 0.78f, -dims.z * 0.12f);
            shoulder.transform.localScale = new Vector3(dims.x * 0.95f, dims.y * 0.45f, dims.z * 0.92f);
            shoulder.GetComponent<MeshRenderer>().sharedMaterial = _rockWallMat;

            return root;
        }

        private static void EnsureAssets()
        {
            if (!_treePrefabSearched)
            {
                _treePrefabSearched = true;
                _cachedTreePrefab = Resources.Load<GameObject>("Models/Props/tree");
            }

            Shader lit = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Unlit/Color");

            if (_fallbackBarkMat == null)
            {
                _fallbackBarkMat = new Material(lit);
                _fallbackBarkMat.color = new Color(0.24f, 0.17f, 0.12f, 1f);
                if (_fallbackBarkMat.HasProperty("_BaseColor"))
                    _fallbackBarkMat.SetColor("_BaseColor", new Color(0.24f, 0.17f, 0.12f, 1f));
                if (_fallbackBarkMat.HasProperty("_Smoothness"))
                    _fallbackBarkMat.SetFloat("_Smoothness", 0.15f);
            }

            if (_fallbackFoliageMat == null)
            {
                _fallbackFoliageMat = new Material(lit);
                _fallbackFoliageMat.color = new Color(0.11f, 0.28f, 0.14f, 1f);
                if (_fallbackFoliageMat.HasProperty("_BaseColor"))
                    _fallbackFoliageMat.SetColor("_BaseColor", new Color(0.11f, 0.28f, 0.14f, 1f));
                if (_fallbackFoliageMat.HasProperty("_Smoothness"))
                    _fallbackFoliageMat.SetFloat("_Smoothness", 0.22f);
            }

            if (_rockWallMat == null)
            {
                _rockWallMat = new Material(lit);
                var stoneTex = Resources.Load<Texture2D>("Textures/EnvironmentKit/Phase1/kd_basalt_column_wall_albedo")
                    ?? Resources.Load<Texture2D>("Textures/EnvironmentKit/Phase1/kd_cliff_mountainside_albedo")
                    ?? Resources.Load<Texture2D>("Textures/PBR/ground_rock");
                if (stoneTex != null)
                {
                    if (_rockWallMat.HasProperty("_BaseMap")) _rockWallMat.SetTexture("_BaseMap", stoneTex);
                    else _rockWallMat.mainTexture = stoneTex;
                }
                Color rockTint = new Color(0.32f, 0.34f, 0.38f, 1f);
                _rockWallMat.color = rockTint;
                if (_rockWallMat.HasProperty("_BaseColor")) _rockWallMat.SetColor("_BaseColor", rockTint);
                if (_rockWallMat.HasProperty("_Smoothness")) _rockWallMat.SetFloat("_Smoothness", 0.20f);
            }
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
