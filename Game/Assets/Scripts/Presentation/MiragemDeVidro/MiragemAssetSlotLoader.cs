using System;
using System.Collections.Generic;
using PlanetDiscover.Core.MiragemDeVidro;
using UnityEngine;

namespace PlanetDiscover.Presentation.MiragemDeVidro
{
    public sealed class MiragemPopulatedSlot
    {
        public MiragemAssetSlotSpec Spec;
        public GameObject RootObject;
        public bool UsedDropInModel;
        public bool UsedFallbackModel;
        public bool UsedProceduralFallback;
    }

    public sealed class MiragemAssetLoadReport
    {
        public readonly List<MiragemPopulatedSlot> Slots = new List<MiragemPopulatedSlot>();
        public int DropInActiveCount;
        public int FallbackModelCount;
        public int ProceduralFallbackCount;
    }

    /// <summary>
    /// Carregador 3D plug-and-play da <b>5ª Fase — Miragem de Vidro</b>:
    /// 1) Tenta primeiro o modelo 3D exclusivo em <c>Resources/Models/MiragemDeVidro/...</c>;
    /// 2) Se ainda não tiver sido depositado, carrega o modelo 3D real curado do repositório (AureaNexo/VaelMora/KharDûn/Crystals/Characters/Prefabs);
    /// 3) Garante 100% conformidade com <c>InteractableVisualGuard</c>: todo slot interativo recebe visual 3D válido,
    ///    zero materiais nulos/rosa e footprint horizontal estritamente &lt; 24 m.
    /// </summary>
    public sealed class MiragemAssetSlotLoader
    {
        private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        public Material GetOrCreateMirageMaterial(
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
            mat.name = "MAT_Miragem_" + key;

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
            if (!string.IsNullOrEmpty(resolvedNormalPath))
            {
                var normalTex = Resources.Load<Texture2D>(resolvedNormalPath);
                if (normalTex != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", normalTex);
                    mat.EnableKeyword("_NORMALMAP");
                    if (mat.HasProperty("_BumpScale"))
                        mat.SetFloat("_BumpScale", bumpScale);
                }
            }

            if (textureScale.HasValue)
            {
                Vector2 ts = textureScale.Value;
                if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", ts);
                if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", ts);
                if (mat.HasProperty("_BumpMap")) mat.SetTextureScale("_BumpMap", ts);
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

        public MiragemAssetLoadReport PopulateSlots(Transform parent, IReadOnlyList<MiragemAssetSlotSpec> specs, bool addColliders = true)
        {
            var report = new MiragemAssetLoadReport();
            if (parent == null || specs == null) return report;

            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                if (spec == null) continue;

                var root = new GameObject($"Slot_{spec.SlotId}");
                root.transform.SetParent(parent, false);
                root.transform.position = new Vector3(spec.PosX, spec.PosY, spec.PosZ);
                root.transform.rotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);

                var pop = new MiragemPopulatedSlot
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
                    string loadedPortalPath = pop.UsedDropInModel ? spec.DropInResourcePath : spec.FallbackResourcePath;
                    if (!string.IsNullOrEmpty(loadedPortalPath) &&
                        loadedPortalPath.IndexOf("door_cosmic_portal_arch", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        PlanetDiscover.Presentation.Vfx.CosmicPortalArchVfx.AttachIfNeeded(inst);
                    }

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
                    BuildMirageFallbackVisual(root.transform, spec);
                    if (addColliders && spec.SolidCollider)
                        AddSafeBoxCollider(root, spec);
                }

                report.Slots.Add(pop);
            }

            return report;
        }

        public void SanitizeAndFixMaterials(GameObject inst, MiragemAssetSlotSpec spec)
        {
            if (inst == null) return;
            var fallbackMarble = GetOrCreateMirageMaterial(
                "MarbleGoldFallback",
                new Color(0.86f, 0.89f, 0.92f, 1f),
                0.28f, 0.72f, null,
                "Textures/PBR/ground_pbr_01_sovereign_plaza");

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                var mats = ren.sharedMaterials;
                bool dirty = false;
                if (mats == null || mats.Length == 0)
                {
                    ren.sharedMaterial = fallbackMarble;
                    continue;
                }
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || mat.shader == null || !mat.shader.isSupported
                        || string.Equals(mat.shader.name, "Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase))
                    {
                        mats[m] = fallbackMarble;
                        dirty = true;
                    }
                }
                if (dirty) ren.sharedMaterials = mats;
            }
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, spec != null ? spec.SlotId : "MiragemDeVidro");
        }

        private static void NormalizeAndGround(GameObject inst, MiragemAssetSlotSpec spec)
        {
            if (inst == null || spec == null) return;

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

            if (TryComputeCombinedBounds(inst, out var scaledBounds))
            {
                float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
                float dy = parentY - scaledBounds.min.y;
                inst.transform.localPosition += new Vector3(0f, dy, 0f);
            }
        }

        private void BuildMirageFallbackVisual(Transform parent, MiragemAssetSlotSpec spec)
        {
            float sx = Mathf.Clamp(spec.ExpectedSizeX, 0.8f, spec.IsInteractable ? 20f : 48f);
            float sy = Mathf.Clamp(spec.ExpectedSizeY, 0.8f, 64f);
            float sz = Mathf.Clamp(spec.ExpectedSizeZ, 0.8f, spec.IsInteractable ? 20f : 48f);

            var bodyMat = GetOrCreateMirageMaterial(
                "WhiteMarbleFallback", new Color(0.90f, 0.92f, 0.95f, 1f), 0.25f, 0.78f, null, "Textures/PBR/ground_pbr_01_sovereign_plaza");
            PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateLocalBlock(
                spec.SlotId + "_MirageMarbleBody", parent, new Vector3(0f, sy * 0.5f, 0f), new Vector3(sx * 0.85f, sy, sz * 0.85f), bodyMat, addBoxCollider: false);

            Color em = spec.IsInteractable ? new Color(0.24f, 0.94f, 0.88f) * 2.1f : new Color(0.68f, 0.34f, 1.00f) * 1.8f;
            var glowMat = GetOrCreateMirageMaterial(
                spec.IsInteractable ? "BeaconTurquoise" : "AmethystPrism",
                spec.IsInteractable ? new Color(0.28f, 0.94f, 0.88f) : new Color(0.72f, 0.40f, 1.00f),
                0.2f, 0.88f, em);
            PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateLocalColumn(
                spec.SlotId + "_OraclePrismCore", parent, new Vector3(0f, sy * 0.62f, 0f), new Vector3(sx * 0.42f, sy * 0.25f, sz * 0.42f), glowMat, addCollider: false);
        }

        private static void AddSafeBoxCollider(GameObject root, MiragemAssetSlotSpec spec)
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
