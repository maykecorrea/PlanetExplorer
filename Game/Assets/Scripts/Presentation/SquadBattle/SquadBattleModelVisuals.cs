using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Aplica texturas PBR de Resources/Textures/SquadBattle/Models/{asset}_{albedo|normal|metallic_smoothness|emissive}
    /// em modelos 3D de SquadBattle e ArchonBase cujo FBX veio sem textura resolvida.
    /// Só substitui slots sem textura base; FBXs multi-material com cor sólida são preservados quando não há mapas PBR.
    /// </summary>
    public static class SquadBattleModelVisuals
    {
        public const string ModelsTexturesResourcePrefix = "Textures/SquadBattle/Models/";

        private static readonly Dictionary<string, Material> s_materialCache =
            new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> s_missingKeys =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static void ClearStaticCaches()
        {
            foreach (var kv in s_materialCache)
            {
                if (kv.Value != null)
                    SquadVisualKit.SafeDestroy(kv.Value);
            }

            s_materialCache.Clear();
            s_missingKeys.Clear();
        }

        public static bool TryExtractAssetKey(string resourcePath, out string assetKey)
        {
            assetKey = null;
            if (string.IsNullOrEmpty(resourcePath))
                return false;

            string normalized = resourcePath.Replace('\\', '/');
            if (normalized.IndexOf("Models/SquadBattle/", StringComparison.OrdinalIgnoreCase) < 0 &&
                normalized.IndexOf("Models/ArchonBase/", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }

            int slash = normalized.LastIndexOf('/');
            string fileName = slash >= 0 ? normalized.Substring(slash + 1) : normalized;
            if (string.IsNullOrEmpty(fileName))
                return false;

            int dot = fileName.LastIndexOf('.');
            string stem = dot > 0 ? fileName.Substring(0, dot) : fileName;
            if (string.IsNullOrEmpty(stem))
                return false;

            assetKey = stem;
            return true;
        }

        public static void ApplyTexturesIfUntextured(GameObject go, string resourcePath)
        {
            if (go == null || !TryExtractAssetKey(resourcePath, out string assetKey))
                return;

            if (s_missingKeys.Contains(assetKey))
                return;

            if (!s_materialCache.TryGetValue(assetKey, out Material mat) || mat == null)
            {
                if (mat == null)
                    s_materialCache.Remove(assetKey);

                Texture2D albedo = Resources.Load<Texture2D>(ModelsTexturesResourcePrefix + assetKey + "_albedo");
                Texture2D normal = Resources.Load<Texture2D>(ModelsTexturesResourcePrefix + assetKey + "_normal");
                Texture2D ms = Resources.Load<Texture2D>(ModelsTexturesResourcePrefix + assetKey + "_metallic_smoothness");
                Texture2D emissive = Resources.Load<Texture2D>(ModelsTexturesResourcePrefix + assetKey + "_emissive");

                if (albedo == null && normal == null)
                {
                    s_missingKeys.Add(assetKey);
                    return;
                }

                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader == null)
                    return;

                mat = new Material(shader) { name = "Mat_SquadPBR_" + assetKey };
                mat.enableInstancing = true;
                ForceOpaqueNoDither(mat);

                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

                if (albedo != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
                }

                if (normal != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", normal);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.05f);
                    mat.EnableKeyword("_NORMALMAP");
                }

                if (ms != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.SetTexture("_MetallicGlossMap", ms);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.88f);
                }
                else
                {
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.28f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.48f);
                }

                if (emissive != null && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", emissive);
                    mat.SetColor("_EmissionColor", new Color(1.65f, 1.65f, 1.65f, 1f));
                }

                s_materialCache[assetKey] = mat;
            }

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !(r is MeshRenderer || r is SkinnedMeshRenderer))
                    continue;

                Material[] sharedArr = r.sharedMaterials;
                if (sharedArr == null || sharedArr.Length == 0)
                {
                    r.sharedMaterial = mat;
                }
                else
                {
                    bool changed = false;
                    for (int m = 0; m < sharedArr.Length; m++)
                    {
                        if (!HasBaseTexture(sharedArr[m]))
                        {
                            sharedArr[m] = mat;
                            changed = true;
                        }
                    }

                    if (changed)
                        r.sharedMaterials = sharedArr;
                }

                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        private static bool HasBaseTexture(Material m) =>
            m != null &&
            ((m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) ||
             (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null));

        private static void ForceOpaqueNoDither(Material m)
        {
            if (m == null) return;
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 0f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 0f);
            if (m.HasProperty("_AlphaToMask")) m.SetFloat("_AlphaToMask", 0f);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.One);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Back);
            m.SetOverrideTag("RenderType", "Opaque");
            m.renderQueue = 2000;
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("LOD_FADE_CROSSFADE");
        }
    }
}
