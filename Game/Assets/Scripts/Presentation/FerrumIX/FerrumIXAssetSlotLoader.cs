using System;
using System.Collections.Generic;
using PlanetDiscover.Core.FerrumIX;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.FerrumIX
{
    public sealed class FerrumIXPopulatedSlot
    {
        public FerrumIXAssetSlotSpec Spec;
        public GameObject RootObject;
        public bool UsedDropInModel;
        public bool UsedFallbackModel;
        public bool UsedProceduralFallback;
    }

    public sealed class FerrumIXAssetLoadReport
    {
        public readonly List<FerrumIXPopulatedSlot> Slots = new List<FerrumIXPopulatedSlot>();
        public int DropInActiveCount;
        public int FallbackModelCount;
        public int ProceduralFallbackCount;
    }

    /// <summary>
    /// Carregador 3D plug-and-play da <b>3ª Fase — Ferrum-IX</b>:
    /// 1) Tenta primeiro o modelo 3D exclusivo em <c>Resources/Models/FerrumIX/...</c>;
    /// 2) Se ainda não tiver sido depositado, carrega o modelo 3D real curado do repositório (Hangar/AureaNexo/KharDûn/Crystals/Characters);
    /// 3) Garante 100% conformidade com <c>InteractableVisualGuard</c>: todo slot interativo recebe visual 3D válido,
    ///    zero materiais nulos/rosa e footprint horizontal estritamente &lt; 28 m.
    /// </summary>
    public sealed class FerrumIXAssetSlotLoader
    {
        private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        public Material GetOrCreateIndustrialMaterial(
            string key,
            Color color,
            float metallic,
            float smoothness,
            Color? emission = null,
            string albedoTexPath = null,
            string normalTexPath = null,
            string metallicTexPath = null,
            string emissionTexPath = null,
            Vector2? textureScale = null,
            float bumpScale = 1.15f)
        {
            if (_matCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var shader = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                      ?? Shader.Find("Standard");
            var mat = shader != null ? new Material(shader) : new Material(Shader.Find("Sprites/Default"));
            mat.name = "MAT_FerrumIX_" + key;
            mat.enableInstancing = true;

            if (!string.IsNullOrEmpty(albedoTexPath))
            {
                var tex = Resources.Load<Texture2D>(albedoTexPath);
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                }
            }

            if (!string.IsNullOrEmpty(normalTexPath) && mat.HasProperty("_BumpMap"))
            {
                var norm = Resources.Load<Texture2D>(normalTexPath);
                if (norm != null)
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", norm);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                }
            }

            bool hasMetallicMap = false;
            if (!string.IsNullOrEmpty(metallicTexPath) && mat.HasProperty("_MetallicGlossMap"))
            {
                var met = Resources.Load<Texture2D>(metallicTexPath);
                if (met != null)
                {
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetTexture("_MetallicGlossMap", met);
                    hasMetallicMap = true;
                }
            }

            if (!string.IsNullOrEmpty(emissionTexPath) && mat.HasProperty("_EmissionMap"))
            {
                var emTex = Resources.Load<Texture2D>(emissionTexPath);
                if (emTex != null)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", emTex);
                }
            }

            if (textureScale.HasValue)
            {
                var scale = textureScale.Value;
                if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", scale);
                if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", scale);
                if (mat.HasProperty("_BumpMap")) mat.SetTextureScale("_BumpMap", scale);
                if (mat.HasProperty("_MetallicGlossMap")) mat.SetTextureScale("_MetallicGlossMap", scale);
                if (mat.HasProperty("_EmissionMap")) mat.SetTextureScale("_EmissionMap", scale);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", hasMetallicMap ? 1.0f : metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }

            _matCache[key] = mat;
            return mat;
        }

        public Material GetOrCreateWorldTiledIndustrialMaterial(
            string baseKey,
            Vector2 worldSizeMeters,
            float metersPerTile,
            Color color,
            float metallic,
            float smoothness,
            Color? emission = null,
            string albedoTexPath = null,
            string normalTexPath = null,
            string metallicTexPath = null,
            string emissionTexPath = null,
            float bumpScale = 1.2f)
        {
            float tileMeters = Mathf.Max(0.5f, metersPerTile);
            float tx = Mathf.Max(1f, Mathf.Round((worldSizeMeters.x / tileMeters) * 2f) * 0.5f);
            float ty = Mathf.Max(1f, Mathf.Round((worldSizeMeters.y / tileMeters) * 2f) * 0.5f);
            string key = $"{baseKey}_{tx:0.0}x{ty:0.0}";
            return GetOrCreateIndustrialMaterial(
                key, color, metallic, smoothness, emission,
                albedoTexPath, normalTexPath, metallicTexPath, emissionTexPath,
                new Vector2(tx, ty), bumpScale);
        }

        public FerrumIXAssetLoadReport PopulateSlots(Transform parent, IReadOnlyList<FerrumIXAssetSlotSpec> specs, bool addColliders = true)
        {
            var report = new FerrumIXAssetLoadReport();
            if (parent == null || specs == null) return report;

            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                if (spec == null) continue;

                var root = new GameObject($"Slot_{spec.SlotId}");
                root.transform.SetParent(parent, false);
                root.transform.position = new Vector3(spec.PosX, spec.PosY, spec.PosZ);
                root.transform.rotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);

                var pop = new FerrumIXPopulatedSlot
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
                    inst.transform.localRotation = Quaternion.identity;
                    inst.transform.localScale = Vector3.one;

                    SanitizeAndFixMaterials(inst, spec);
                    NormalizeAndGround(inst, spec);

                    if (!addColliders)
                    {
                        foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                            DestroySafe(c);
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
                    BuildIndustrialFallbackVisual(root.transform, spec);
                    if (addColliders && spec.SolidCollider)
                        AddSafeBoxCollider(root, spec);
                }

                report.Slots.Add(pop);
            }

            return report;
        }

        public void SanitizeAndFixMaterials(GameObject inst, FerrumIXAssetSlotSpec spec)
        {
            if (inst == null) return;
            var fallbackGunmetal = GetOrCreateIndustrialMaterial(
                "GunmetalFallback",
                new Color(0.24f, 0.23f, 0.25f, 1f),
                0.72f, 0.42f, null,
                "Textures/PBR/mat_gunmetal_steel",
                "Textures/PBR/mat_gunmetal_steel_normal");

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                var mats = ren.sharedMaterials;
                bool dirty = false;
                if (mats == null || mats.Length == 0)
                {
                    ren.sharedMaterial = fallbackGunmetal;
                    continue;
                }
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || mat.shader == null || !mat.shader.isSupported
                        || string.Equals(mat.shader.name, "Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase))
                    {
                        mats[m] = fallbackGunmetal;
                        dirty = true;
                    }
                }
                if (dirty) ren.sharedMaterials = mats;
            }
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, spec != null ? spec.SlotId : "FerrumIX");
        }

        private static void NormalizeAndGround(GameObject inst, FerrumIXAssetSlotSpec spec)
        {
            if (inst == null || spec == null) return;

            // Mede bounds reais antes da escala
            if (!TryComputeCombinedBounds(inst, out var bounds)) return;

            float currentH = Mathf.Max(0.05f, bounds.size.y);
            float currentMaxHoriz = Mathf.Max(0.05f, Mathf.Max(bounds.size.x, bounds.size.z));

            float scale = spec.AutoFitHeight && spec.ExpectedSizeY > 0.1f
                ? (spec.ExpectedSizeY / currentH)
                : spec.Scale;

            // Trava InteractableVisualGuard: nenhum interagível pode passar de 23.5m horizontais!
            if (spec.IsInteractable && currentMaxHoriz * scale > 23.5f)
                scale = 23.5f / currentMaxHoriz;
            else if (!spec.IsInteractable && spec.ExpectedSizeX > 1f && currentMaxHoriz * scale > spec.ExpectedSizeX * 1.85f)
                scale = (spec.ExpectedSizeX * 1.45f) / currentMaxHoriz;

            scale = Mathf.Clamp(scale, 0.01f, 80f);
            inst.transform.localScale = Vector3.one * scale;

            // Recalcula e assenta a base do modelo exatamente em localY = 0
            if (TryComputeCombinedBounds(inst, out var scaledBounds))
            {
                float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
                float dy = parentY - scaledBounds.min.y;
                inst.transform.localPosition += new Vector3(0f, dy, 0f);
            }
        }

        private void BuildIndustrialFallbackVisual(Transform parent, FerrumIXAssetSlotSpec spec)
        {
            float sx = Mathf.Clamp(spec.ExpectedSizeX, 0.8f, spec.IsInteractable ? 20f : 48f);
            float sy = Mathf.Clamp(spec.ExpectedSizeY, 0.8f, 64f);
            float sz = Mathf.Clamp(spec.ExpectedSizeZ, 0.8f, spec.IsInteractable ? 20f : 48f);

            var bodyMat = GetOrCreateIndustrialMaterial(
                "IronPlate", new Color(0.22f, 0.20f, 0.21f, 1f), 0.78f, 0.72f, null,
                "Textures/Hangar/hangar_armored_wall_albedo",
                "Textures/Hangar/hangar_armored_wall_normal",
                "Textures/Hangar/hangar_armored_wall_metallic");
            PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateLocalBlock(
                spec.SlotId + "_IndustrialBody", parent, new Vector3(0f, sy * 0.5f, 0f), new Vector3(sx * 0.85f, sy, sz * 0.85f), bodyMat, addBoxCollider: false);

            Color em = spec.IsInteractable ? new Color(0.18f, 0.90f, 1.00f) * 2.2f : new Color(1.00f, 0.44f, 0.10f) * 1.8f;
            var glowMat = GetOrCreateIndustrialMaterial(
                spec.IsInteractable ? "BeaconCyan" : "FurnaceAmber",
                spec.IsInteractable ? new Color(0.24f, 0.88f, 1.0f) : new Color(1.0f, 0.46f, 0.14f),
                0.2f, 0.8f, em);
            PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateLocalColumn(
                spec.SlotId + "_CoreBeacon", parent, new Vector3(0f, sy * 0.62f, 0f), new Vector3(sx * 0.42f, sy * 0.25f, sz * 0.42f), glowMat, addCollider: false);
        }

        private static void AddSafeBoxCollider(GameObject root, FerrumIXAssetSlotSpec spec)
        {
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, spec.ExpectedSizeY * 0.5f, 0f);
            col.size = new Vector3(Mathf.Max(0.8f, spec.ExpectedSizeX * 0.72f), Mathf.Max(1.0f, spec.ExpectedSizeY), Mathf.Max(0.8f, spec.ExpectedSizeZ * 0.72f));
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
