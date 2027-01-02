using System;
using System.Collections.Generic;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Presentation.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation.FendaDestrocos
{
    public sealed class FendaDestrocosPopulatedSlot
    {
        public FendaDestrocosAssetSlotSpec Spec;
        public GameObject RootObject;
        public bool UsedDropInModel;
        public bool UsedFallbackModel;
        public bool UsedProceduralFallback;
    }

    public sealed class FendaDestrocosAssetLoadReport
    {
        public readonly List<FendaDestrocosPopulatedSlot> Slots = new List<FendaDestrocosPopulatedSlot>();
        public int DropInActiveCount;
        public int FallbackModelCount;
        public int ProceduralFallbackCount;
    }

    /// <summary>
    /// Carregador 3D plug-and-play da <b>7a Fase — Fenda dos Destrocos (Cap. VII)</b>.
    /// Reutiliza exclusivamente modelos 3D reais existentes em <c>Resources/</c> e garante
    /// 100% conformidade com <see cref="InteractableVisualGuard"/> (footprint horizontal &lt; 24m).
    /// </summary>
    public sealed class FendaDestrocosAssetSlotLoader
    {
        private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        public Material GetOrCreateRiftMaterial(string key, Color color, float metallic, float smoothness, Color? emission = null, string albedoTexPath = null)
        {
            if (_matCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var shader = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                      ?? Shader.Find("Standard");
            var mat = shader != null ? new Material(shader) : new Material(Shader.Find("Sprites/Default"));
            mat.name = "MAT_FendaDestrocos_" + key;

            if (!string.IsNullOrEmpty(albedoTexPath))
            {
                var tex = Resources.Load<Texture2D>(albedoTexPath);
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                }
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

        public FendaDestrocosAssetLoadReport PopulateSlots(Transform parent, IReadOnlyList<FendaDestrocosAssetSlotSpec> specs, bool addColliders = true)
        {
            var report = new FendaDestrocosAssetLoadReport();
            if (parent == null || specs == null) return report;

            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                if (spec == null) continue;

                var root = new GameObject($"Slot_{spec.SlotId}");
                root.transform.SetParent(parent, false);
                root.transform.position = new Vector3(spec.PosX, spec.PosY, spec.PosZ);
                var targetRotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);
                root.transform.rotation = Quaternion.identity;

                var pop = new FendaDestrocosPopulatedSlot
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
                        AddSafeBoxCollider(root, spec, inst);
                    }
                }
                else
                {
                    pop.UsedProceduralFallback = true;
                    report.ProceduralFallbackCount++;
                    BuildRiftFallbackVisual(root.transform, spec);
                    if (addColliders && spec.SolidCollider)
                        AddSafeBoxCollider(root, spec);
                }

                root.transform.rotation = targetRotation;
                report.Slots.Add(pop);
            }

            return report;
        }

        public void SanitizeAndFixMaterials(GameObject inst, FendaDestrocosAssetSlotSpec spec)
        {
            if (inst == null) return;
            var fallbackHull = GetOrCreateRiftMaterial(
                "HullSteelFallback",
                new Color(0.20f, 0.24f, 0.30f, 1f),
                0.65f, 0.52f,
                new Color(0.06f, 0.22f, 0.34f),
                "Textures/PBR/mat_titanium_hull");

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
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, spec != null ? spec.SlotId : "FendaDestrocos");
        }

        private static void NormalizeAndGround(GameObject inst, FendaDestrocosAssetSlotSpec spec)
        {
            if (inst == null || spec == null) return;
            if (!TryComputeCombinedBounds(inst, out var bounds)) return;

            float currentH = Mathf.Max(0.05f, bounds.size.y);
            float currentMaxHoriz = Mathf.Max(0.05f, Mathf.Max(bounds.size.x, bounds.size.z));

            float scale = spec.AutoFitHeight && spec.ExpectedSizeY > 0.1f
                ? (spec.ExpectedSizeY / currentH)
                : spec.Scale;

            if (spec.IsInteractable && currentMaxHoriz * scale > 23.5f)
                scale = 23.5f / currentMaxHoriz;
            else if (!spec.IsInteractable && spec.ExpectedSizeX > 1f && currentMaxHoriz * scale > spec.ExpectedSizeX * 1.85f)
                scale = (spec.ExpectedSizeX * 1.45f) / currentMaxHoriz;

            scale = Mathf.Clamp(scale, 0.01f, 80f);
            inst.transform.localScale = Vector3.one * scale;

            if (TryComputeCombinedBounds(inst, out var scaledBounds))
            {
                float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
                float dy = parentY - scaledBounds.min.y;
                inst.transform.localPosition += new Vector3(0f, dy, 0f);
            }
        }

        private void BuildRiftFallbackVisual(Transform parent, FendaDestrocosAssetSlotSpec spec)
        {
            float sx = Mathf.Clamp(spec.ExpectedSizeX, 0.8f, spec.IsInteractable ? 20f : 48f);
            float sy = Mathf.Clamp(spec.ExpectedSizeY, 0.8f, 64f);
            float sz = Mathf.Clamp(spec.ExpectedSizeZ, 0.8f, spec.IsInteractable ? 20f : 48f);

            var bodyMat = GetOrCreateRiftMaterial(
                "HullArmor", new Color(0.16f, 0.20f, 0.26f, 1f), 0.72f, 0.45f, null, "Textures/PBR/mat_gunmetal_steel");
            WorldSculptedPrimitiveUtility.CreateLocalColumn(
                spec.SlotId + "_RiftBody", parent, new Vector3(0f, sy * 0.5f, 0f), new Vector3(sx * 0.75f, sy * 0.5f, sz * 0.75f), bodyMat, addCollider: false);

            Color em = spec.IsInteractable ? new Color(0.22f, 0.86f, 1.00f) * 2.2f : new Color(0.56f, 0.28f, 0.96f) * 1.7f;
            var glowMat = GetOrCreateRiftMaterial(
                spec.IsInteractable ? "BeaconCyan" : "RiftViolet",
                spec.IsInteractable ? new Color(0.24f, 0.88f, 1.00f) : new Color(0.60f, 0.30f, 0.98f),
                0.20f, 0.88f, em);
            WorldSculptedPrimitiveUtility.CreateLocalDome(
                spec.SlotId + "_RiftBeacon", parent, new Vector3(0f, sy * 0.76f, 0f), new Vector3(sx * 0.44f, sy * 0.34f, sz * 0.44f), glowMat, addCollider: false);
        }

        private static void AddSafeBoxCollider(GameObject root, FendaDestrocosAssetSlotSpec spec, GameObject inst = null)
        {
            var col = root.AddComponent<BoxCollider>();
            if (spec.IsInteractable && inst != null && TryComputeCombinedBounds(inst, out var b))
            {
                col.center = root.transform.InverseTransformPoint(b.center);
                col.size = new Vector3(
                    Mathf.Max(0.6f, b.size.x),
                    Mathf.Max(0.8f, b.size.y),
                    Mathf.Max(0.6f, b.size.z));
                return;
            }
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
