using System;
using System.Collections.Generic;
using PlanetDiscover.Core.CoracaoAnu;
using UnityEngine;

namespace PlanetDiscover.Presentation.CoracaoAnu
{
    public sealed class CoracaoAnuPopulatedSlot
    {
        public CoracaoAnuAssetSlotSpec Spec;
        public GameObject RootObject;
        public bool UsedDropInModel;
        public bool UsedFallbackModel;
        public bool UsedProceduralFallback;
    }

    public sealed class CoracaoAnuAssetLoadReport
    {
        public readonly List<CoracaoAnuPopulatedSlot> Slots = new List<CoracaoAnuPopulatedSlot>();
        public int DropInActiveCount;
        public int FallbackModelCount;
        public int ProceduralFallbackCount;
    }

    /// <summary>
    /// Carregador 3D plug-and-play do <b>Capitulo X — Coracao Estilhacado de ANU</b> e <b>Epilogo — Porto Livre</b>.
    /// Reutiliza exclusivamente modelos 3D reais existentes em <c>Resources/</c> e garante conformidade com
    /// <c>InteractableVisualGuard</c> (visual 3D valido, zero materiais nulos/rosa e footprint &lt; 24 m).
    /// </summary>
    public sealed class CoracaoAnuAssetSlotLoader
    {
        private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        public Material GetOrCreateMaterial(
            string key,
            Color color,
            float metallic,
            float smoothness,
            Color? emission = null,
            string albedoTexPath = null,
            string normalTexPath = null,
            Vector2? textureScale = null,
            float bumpScale = 1.0f)
        {
            if (_matCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var shader = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                      ?? Shader.Find("Standard");
            var mat = shader != null ? new Material(shader) : new Material(Shader.Find("Sprites/Default"));
            mat.name = "MAT_CoracaoAnu_" + key;

            if (!string.IsNullOrEmpty(albedoTexPath))
            {
                var tex = Resources.Load<Texture2D>(albedoTexPath);
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                }

                string resolvedNormalPath = !string.IsNullOrEmpty(normalTexPath)
                    ? normalTexPath
                    : albedoTexPath + "_normal";
                var normTex = Resources.Load<Texture2D>(resolvedNormalPath);
                if (normTex != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", normTex);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }
            else if (!string.IsNullOrEmpty(normalTexPath))
            {
                var normTex = Resources.Load<Texture2D>(normalTexPath);
                if (normTex != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", normTex);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }

            if (textureScale.HasValue)
            {
                Vector2 sc = textureScale.Value;
                if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", sc);
                if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", sc);
                if (mat.HasProperty("_BumpMap")) mat.SetTextureScale("_BumpMap", sc);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }

            _matCache[key] = mat;
            return mat;
        }

        public CoracaoAnuAssetLoadReport PopulateSlots(Transform parent, IReadOnlyList<CoracaoAnuAssetSlotSpec> specs, bool addColliders = true)
        {
            var report = new CoracaoAnuAssetLoadReport();
            if (parent == null || specs == null) return report;

            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                if (spec == null) continue;

                var root = new GameObject($"Slot_{spec.SlotId}");
                root.transform.SetParent(parent, false);
                root.transform.position = new Vector3(spec.PosX, spec.PosY, spec.PosZ);
                root.transform.rotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);

                var pop = new CoracaoAnuPopulatedSlot
                {
                    Spec = spec,
                    RootObject = root
                };

                GameObject prefab = !string.IsNullOrEmpty(spec.DropInResourcePath)
                    ? Resources.Load<GameObject>(spec.DropInResourcePath)
                    : null;

                if (prefab != null)
                {
                    pop.UsedDropInModel = true;
                    report.DropInActiveCount++;
                }
                else if (!string.IsNullOrEmpty(spec.FallbackResourcePath))
                {
                    prefab = Resources.Load<GameObject>(spec.FallbackResourcePath);
                    if (prefab != null)
                    {
                        pop.UsedFallbackModel = true;
                        report.FallbackModelCount++;
                    }
                }

                if (prefab != null)
                {
                    var inst = UnityEngine.Object.Instantiate(prefab, root.transform);
                    inst.name = spec.SlotId + "_Model";
                    inst.transform.localPosition = Vector3.zero;
                    inst.transform.localRotation = prefab.transform.localRotation;
                    inst.transform.localScale = Vector3.one;

                    SanitizeAndFixMaterials(inst, spec.SlotId);
                    NormalizeAndGround(inst, spec.ExpectedSizeX, spec.ExpectedSizeY, spec.AutoFitHeight, spec.Scale, spec.IsInteractable);

                    if (!addColliders)
                    {
                        foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                            DestroySafe(col);
                    }
                    else if (spec.SolidCollider && inst.GetComponentInChildren<Collider>(true) == null)
                    {
                        AddSafeBoxCollider(root, spec.ExpectedSizeX, spec.ExpectedSizeY, spec.ExpectedSizeZ);
                    }
                }
                else
                {
                    pop.UsedProceduralFallback = true;
                    report.ProceduralFallbackCount++;
                    BuildGoldenFallbackVisual(root.transform, spec.SlotId, spec.ExpectedSizeX, spec.ExpectedSizeY, spec.ExpectedSizeZ, spec.IsInteractable);
                    if (addColliders && spec.SolidCollider)
                        AddSafeBoxCollider(root, spec.ExpectedSizeX, spec.ExpectedSizeY, spec.ExpectedSizeZ);
                }

                report.Slots.Add(pop);
            }

            return report;
        }

        public GameObject SpawnStandaloneModel(Transform parent, string name, string resourcePath, Vector3 pos, float yaw, float targetHeight, bool solidCollider = false, bool isInteractable = false)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var prefab = !string.IsNullOrEmpty(resourcePath) ? Resources.Load<GameObject>(resourcePath) : null;
            if (prefab != null)
            {
                var inst = UnityEngine.Object.Instantiate(prefab, root.transform);
                inst.name = name + "_Model";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = prefab.transform.localRotation;
                inst.transform.localScale = Vector3.one;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                SanitizeAndFixMaterials(inst, name);
                NormalizeAndGround(inst, targetHeight * 1.15f, targetHeight, true, 1f, isInteractable);
            }
            else
            {
                BuildGoldenFallbackVisual(root.transform, name, targetHeight * 0.6f, targetHeight, targetHeight * 0.6f, isInteractable);
            }

            if (solidCollider)
                AddSafeBoxCollider(root, Mathf.Max(1.0f, targetHeight * 0.6f), Mathf.Max(1.2f, targetHeight), Mathf.Max(1.0f, targetHeight * 0.6f));
            return root;
        }

        public void SanitizeAndFixMaterials(GameObject inst, string label)
        {
            if (inst == null) return;
            var fallbackGold = GetOrCreateMaterial(
                "AnuGoldFallback",
                new Color(0.92f, 0.78f, 0.42f, 1f),
                0.72f, 0.65f,
                new Color(0.32f, 0.24f, 0.08f));

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                var mats = ren.sharedMaterials;
                bool dirty = false;
                if (mats == null || mats.Length == 0)
                {
                    ren.sharedMaterial = fallbackGold;
                    continue;
                }
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || mat.shader == null || !mat.shader.isSupported
                        || string.Equals(mat.shader.name, "Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase))
                    {
                        mats[m] = fallbackGold;
                        dirty = true;
                    }
                }
                if (dirty) ren.sharedMaterials = mats;
            }
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, string.IsNullOrEmpty(label) ? "CoracaoAnu" : label);
        }

        private static void NormalizeAndGround(GameObject inst, float expectedX, float expectedY, bool autoFitHeight, float defaultScale, bool isInteractable)
        {
            if (inst == null || !TryComputeCombinedBounds(inst, out var bounds)) return;
            float currentH = Mathf.Max(0.05f, bounds.size.y);
            float currentMaxHoriz = Mathf.Max(0.05f, Mathf.Max(bounds.size.x, bounds.size.z));
            float scale = autoFitHeight && expectedY > 0.1f ? (expectedY / currentH) : defaultScale;

            if (isInteractable && currentMaxHoriz * scale > 23.5f)
                scale = 23.5f / currentMaxHoriz;
            else if (!isInteractable && expectedX > 1f && currentMaxHoriz * scale > expectedX * 1.85f)
                scale = (expectedX * 1.45f) / currentMaxHoriz;

            scale = Mathf.Clamp(scale, 0.01f, 80f);
            inst.transform.localScale = Vector3.one * scale;

            if (TryComputeCombinedBounds(inst, out var scaledBounds))
            {
                float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
                inst.transform.localPosition += new Vector3(0f, parentY - scaledBounds.min.y, 0f);
            }
        }

        private void BuildGoldenFallbackVisual(Transform parent, string name, float sx, float sy, float sz, bool isInteractable)
        {
            float cx = Mathf.Clamp(sx, 0.8f, isInteractable ? 18f : 48f);
            float cy = Mathf.Clamp(sy, 0.8f, 48f);
            float cz = Mathf.Clamp(sz, 0.8f, isInteractable ? 18f : 48f);
            var stoneMat = GetOrCreateMaterial("AnuMarble", new Color(0.82f, 0.78f, 0.68f), 0.3f, 0.55f, null, "Textures/PBR/ground_pbr_01_sovereign_plaza");
            PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateLocalColumn(
                name + "_Body", parent, new Vector3(0f, cy * 0.5f, 0f), new Vector3(cx * 0.7f, cy * 0.5f, cz * 0.7f), stoneMat, addCollider: false);
            var goldMat = GetOrCreateMaterial("AnuGlow", new Color(1.00f, 0.86f, 0.38f), 0.6f, 0.85f, new Color(1.00f, 0.82f, 0.28f) * 2.0f);
            PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateLocalDome(
                name + "_Crown", parent, new Vector3(0f, cy * 0.82f, 0f), new Vector3(cx * 0.4f, cy * 0.25f, cz * 0.4f), goldMat, addCollider: false);
        }

        private static void AddSafeBoxCollider(GameObject root, float sx, float sy, float sz)
        {
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, sy * 0.5f, 0f);
            col.size = new Vector3(Mathf.Max(0.8f, sx * 0.72f), Mathf.Max(1.0f, sy), Mathf.Max(0.8f, sz * 0.72f));
        }

        private static bool TryComputeCombinedBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            bool has = false;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
                var b = r.bounds;
                if (b.size.sqrMagnitude < 1e-6f) continue;
                if (!has) { bounds = b; has = true; }
                else bounds.Encapsulate(b);
            }
            return has;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
