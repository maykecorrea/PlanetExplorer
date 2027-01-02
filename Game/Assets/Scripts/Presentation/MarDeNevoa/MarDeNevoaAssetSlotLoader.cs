using System;
using System.Collections.Generic;
using PlanetDiscover.Core.MarDeNevoa;
using UnityEngine;

namespace PlanetDiscover.Presentation.MarDeNevoa
{
    public sealed class MarDeNevoaPopulatedSlot
    {
        public MarDeNevoaAssetSlotSpec Spec;
        public GameObject RootObject;
        public bool UsedDropInModel;
        public bool UsedFallbackModel;
        public bool UsedProceduralFallback;
    }

    public sealed class MarDeNevoaAssetLoadReport
    {
        public readonly List<MarDeNevoaPopulatedSlot> Slots = new List<MarDeNevoaPopulatedSlot>();
        public int DropInActiveCount;
        public int FallbackModelCount;
        public int ProceduralFallbackCount;
    }

    /// <summary>
    /// Carregador 3D plug-and-play do <b>Capitulo IX — Mar de Nevoa Omega</b>.
    /// Reutiliza modelos 3D reais existentes em <c>Resources/</c> (AureaNexo, Hangar, KharDun, Ships, Characters, Monsters, Crystals, Prefabs/World).
    /// Garante conformidade com <c>InteractableVisualGuard</c>: visual 3D valido, zero materiais nulos/rosa e footprint &lt; 24 m.
    /// </summary>
    public sealed class MarDeNevoaAssetSlotLoader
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
            Vector2? tiling = null,
            float bumpScale = 1.0f)
        {
            if (_matCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var shader = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                      ?? Shader.Find("Standard");
            var mat = shader != null ? new Material(shader) : new Material(Shader.Find("Sprites/Default"));
            mat.name = "MAT_MarDeNevoa_" + key;

            if (!string.IsNullOrEmpty(albedoTexPath))
            {
                var tex = Resources.Load<Texture2D>(albedoTexPath);
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                }
            }

            string resolvedNormalPath = !string.IsNullOrEmpty(normalTexPath)
                ? normalTexPath
                : (!string.IsNullOrEmpty(albedoTexPath) ? albedoTexPath + "_normal" : null);
            if (!string.IsNullOrEmpty(resolvedNormalPath) && mat.HasProperty("_BumpMap"))
            {
                var nrm = Resources.Load<Texture2D>(resolvedNormalPath);
                if (nrm != null)
                {
                    mat.SetTexture("_BumpMap", nrm);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }

            if (tiling.HasValue)
            {
                Vector2 sc = new Vector2(Mathf.Max(0.25f, tiling.Value.x), Mathf.Max(0.25f, tiling.Value.y));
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

        public MarDeNevoaAssetLoadReport PopulateSlots(Transform parent, IReadOnlyList<MarDeNevoaAssetSlotSpec> specs, bool addColliders = true)
        {
            var report = new MarDeNevoaAssetLoadReport();
            if (parent == null || specs == null) return report;

            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                if (spec == null) continue;

                var root = new GameObject($"Slot_{spec.SlotId}");
                root.transform.SetParent(parent, false);
                root.transform.position = new Vector3(spec.PosX, spec.PosY, spec.PosZ);
                root.transform.rotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);

                var pop = new MarDeNevoaPopulatedSlot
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

                    SanitizeAndFixMaterials(inst, spec);
                    NormalizeAndGround(inst, spec);

                    if (!addColliders)
                    {
                        foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                            DestroySafe(col);
                    }
                    else if (spec.SolidCollider && inst.GetComponentInChildren<Collider>(true) == null)
                    {
                        AddSafeBoxCollider(root, spec);
                    }
                }
                else
                {
                    pop.UsedProceduralFallback = true;
                    report.ProceduralFallbackCount++;
                    BuildNavalFallbackVisual(root.transform, spec);
                    if (addColliders && spec.SolidCollider)
                        AddSafeBoxCollider(root, spec);
                }

                report.Slots.Add(pop);
            }

            return report;
        }

        public void SanitizeAndFixMaterials(GameObject inst, MarDeNevoaAssetSlotSpec spec)
        {
            if (inst == null) return;
            var fallbackHull = GetOrCreateMaterial(
                "NavalSteelFallback",
                new Color(0.22f, 0.28f, 0.36f, 1f),
                0.55f, 0.50f,
                new Color(0.08f, 0.22f, 0.34f),
                "Textures/PBR/mat_gunmetal_steel");

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                var mats = ren.sharedMaterials;
                bool dirty = false;
                if (mats == null || mats.Length == 0)
                {
                    ren.sharedMaterial = fallbackHull;
                    continue;
                }
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || mat.shader == null || !mat.shader.isSupported
                        || string.Equals(mat.shader.name, "Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase))
                    {
                        mats[m] = fallbackHull;
                        dirty = true;
                    }
                }
                if (dirty) ren.sharedMaterials = mats;
            }
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, spec != null ? spec.SlotId : "MarDeNevoa");
        }

        private static void NormalizeAndGround(GameObject inst, MarDeNevoaAssetSlotSpec spec)
        {
            if (inst == null || spec == null) return;
            if (!TryComputeCombinedBounds(inst, out var bounds)) return;

            float currentH = Mathf.Max(0.05f, bounds.size.y);
            float currentMaxHoriz = Mathf.Max(0.05f, Mathf.Max(bounds.size.x, bounds.size.z));

            float scale = spec.AutoFitHeight && spec.ExpectedSizeY > 0.1f
                ? (spec.ExpectedSizeY / currentH)
                : spec.Scale;

            float expectedMaxHoriz = Mathf.Max(spec.ExpectedSizeX, spec.ExpectedSizeZ);
            if (spec.IsInteractable && currentMaxHoriz * scale > 23.5f)
                scale = 23.5f / currentMaxHoriz;
            else if (!spec.IsInteractable && expectedMaxHoriz > 1f && currentMaxHoriz * scale > expectedMaxHoriz * 1.85f)
                scale = (expectedMaxHoriz * 1.45f) / currentMaxHoriz;

            scale = Mathf.Clamp(scale, 0.01f, 80f);
            inst.transform.localScale = Vector3.one * scale;

            if (TryComputeCombinedBounds(inst, out var scaledBounds))
            {
                float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
                inst.transform.localPosition += new Vector3(0f, parentY - scaledBounds.min.y, 0f);
            }
        }

        private void BuildNavalFallbackVisual(Transform parent, MarDeNevoaAssetSlotSpec spec)
        {
            float sx = Mathf.Clamp(spec.ExpectedSizeX, 0.8f, spec.IsInteractable ? 18f : 48f);
            float sy = Mathf.Clamp(spec.ExpectedSizeY, 0.8f, 48f);
            float sz = Mathf.Clamp(spec.ExpectedSizeZ, 0.8f, spec.IsInteractable ? 18f : 48f);

            var hullMat = GetOrCreateMaterial(
                "HullSteel", new Color(0.20f, 0.27f, 0.36f, 1f), 0.65f, 0.45f, null, "Textures/PBR/mat_titanium_hull");
            PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateLocalColumn(
                spec.SlotId + "_HullBody", parent, new Vector3(0f, sy * 0.5f, 0f), new Vector3(sx * 0.72f, sy * 0.5f, sz * 0.72f), hullMat, addCollider: false);

            var glowMat = GetOrCreateMaterial(
                "StormCyan", new Color(0.24f, 0.86f, 1.00f), 0.15f, 0.88f, new Color(0.22f, 0.84f, 1.00f) * 2.0f);
            PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateLocalDome(
                spec.SlotId + "_Beacon", parent, new Vector3(0f, sy * 0.80f, 0f), new Vector3(sx * 0.42f, sy * 0.28f, sz * 0.42f), glowMat, addCollider: false);
        }

        private static void AddSafeBoxCollider(GameObject root, MarDeNevoaAssetSlotSpec spec)
        {
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, spec.ExpectedSizeY * 0.5f, 0f);
            col.size = new Vector3(
                Mathf.Max(0.8f, spec.ExpectedSizeX * 0.72f),
                Mathf.Max(1.0f, spec.ExpectedSizeY),
                Mathf.Max(0.8f, spec.ExpectedSizeZ * 0.72f));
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
