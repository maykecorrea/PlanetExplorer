using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Aplica texturas PBR em modelos 3D de SquadBattle, ArchonBase, ConquestMonsters, VaelMora,
    /// KharDun, Ships/Enemies e fallbacks sem textura cujo FBX veio sem textura resolvida.
    /// Só substitui slots sem textura base ou com shader inválido; FBXs multi-material com cor sólida
    /// são preservados quando não há mapas PBR (exceto fallbacks brancos de coletor sem UV).
    /// </summary>
    public static class SquadBattleModelVisuals
    {
        public const string ModelsTexturesResourcePrefix = "Textures/SquadBattle/Models/";

        private const string VaelMoraBossesTexturesPrefix = "Textures/VaelMora/Bosses/";
        private const string VaelMoraMobsTexturesPrefix = "Textures/VaelMora/Mobs/";
        private const string KharDunTexturesPrefix = "Textures/KharDun/";
        private const string KharDunMaterialsPrefix = "Materials/KharDun/";
        private const string ShipsTexturesPrefix = "Textures/Ships/";

        private static readonly string[] DefaultAlbedoSuffixes = { "_albedo" };
        private static readonly string[] DefaultNormalSuffixes = { "_normal" };
        private static readonly string[] DefaultMsSuffixes = { "_metallic_smoothness" };
        private static readonly string[] DefaultEmissiveSuffixes = { "_emissive" };

        private static readonly string[] VaelMoraBossAlbedoSuffixes = { "_albedo", "_diffuse", "_diff" };
        private static readonly string[] VaelMoraBossMsSuffixes = { "_metalsmooth", "_metallic_smoothness", "_metallic", "_mask" };
        private static readonly string[] VaelMoraBossEmissiveSuffixes = { "_emission", "_emissive", "_emis" };

        private static readonly string[] VaelMoraMobAlbedoSuffixes = { "_albedo", "_diffuse", "_diff" };
        private static readonly string[] VaelMoraMobMsSuffixes = { "_mask", "_metallic_smoothness", "_metalsmooth", "_metallic" };
        private static readonly string[] VaelMoraMobEmissiveSuffixes = { "_emis", "_emissive", "_emission" };

        private static readonly string[] KharDunAlbedoSuffixes = { "_albedo", "_diffuse", "_diff" };
        private static readonly string[] KharDunMsSuffixes = { "_metallic_smoothness", "_metallic", "_metalsmooth", "_mask" };
        private static readonly string[] KharDunEmissiveSuffixes = { "_emissive", "_emission", "_emis" };

        private static readonly string[] EnemyShipAlbedoSuffixes = { "_albedo", "_basecolor", "_diffuse", "_diff" };
        private static readonly string[] EnemyShipMsSuffixes = { "_metallic", "_metallic_smoothness", "_metalsmooth" };
        private static readonly string[] EnemyShipEmissiveSuffixes = { "_emissive", "_emission" };

        private static readonly Color TamedEmissiveColor = new Color(1.18f, 1.18f, 1.18f, 1f);
        private static readonly Color CollectorFallbackColor = new Color(0.28f, 0.34f, 0.42f, 1f);

        private enum AssetFamily
        {
            None,
            SquadBattleOrArchon,
            ConquestMonsters,
            VaelMoraBosses,
            VaelMoraMobs,
            KharDun,
            EnemyShips,
            CollectorFallback
        }

        private readonly struct CachedMaterialEntry
        {
            public readonly Material Material;
            public readonly bool Owned;

            public CachedMaterialEntry(Material material, bool owned)
            {
                Material = material;
                Owned = owned;
            }
        }

        private static readonly Dictionary<string, CachedMaterialEntry> s_materialCache =
            new Dictionary<string, CachedMaterialEntry>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> s_missingKeys =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static void ClearStaticCaches()
        {
            foreach (var kv in s_materialCache)
            {
                if (kv.Value.Owned && kv.Value.Material != null)
                    SquadVisualKit.SafeDestroy(kv.Value.Material);
            }

            s_materialCache.Clear();
            s_missingKeys.Clear();
        }

        public static bool TryExtractAssetKey(string resourcePath, out string assetKey)
        {
            return TryExtractAssetInfo(resourcePath, out _, out assetKey);
        }

        private static bool TryExtractAssetInfo(string resourcePath, out AssetFamily family, out string assetKey)
        {
            family = AssetFamily.None;
            assetKey = null;
            if (string.IsNullOrEmpty(resourcePath))
                return false;

            string normalized = resourcePath.Replace('\\', '/');
            int slash = normalized.LastIndexOf('/');
            string fileName = slash >= 0 ? normalized.Substring(slash + 1) : normalized;
            if (string.IsNullOrEmpty(fileName))
                return false;

            int dot = fileName.LastIndexOf('.');
            string stem = dot > 0 ? fileName.Substring(0, dot) : fileName;
            if (string.IsNullOrEmpty(stem))
                return false;

            if (normalized.IndexOf("Models/SquadBattle/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                normalized.IndexOf("Models/ArchonBase/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                family = AssetFamily.SquadBattleOrArchon;
            }
            else if (normalized.IndexOf("Models/ConquestMonsters/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                family = AssetFamily.ConquestMonsters;
            }
            else if (normalized.IndexOf("Models/VaelMora/Bosses/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                family = AssetFamily.VaelMoraBosses;
            }
            else if (normalized.IndexOf("Models/VaelMora/Mobs/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                family = AssetFamily.VaelMoraMobs;
            }
            else if (normalized.IndexOf("Models/KharDun/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                family = AssetFamily.KharDun;
            }
            else if (normalized.IndexOf("Models/Ships/Enemies/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                family = AssetFamily.EnemyShips;
            }
            else if (normalized.IndexOf("Models/Props/", StringComparison.OrdinalIgnoreCase) >= 0 &&
                     (string.Equals(stem, "collector_concept_02_hover_drone", StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(stem, "collector_concept_03_indigenous_golem", StringComparison.OrdinalIgnoreCase)))
            {
                family = AssetFamily.CollectorFallback;
            }
            else
            {
                return false;
            }

            assetKey = stem;
            return true;
        }

        public static void ApplyTexturesIfUntextured(GameObject go, string resourcePath)
        {
            if (go == null || !TryExtractAssetInfo(resourcePath, out AssetFamily family, out string assetKey))
                return;

            string cacheKey = BuildCacheKey(family, assetKey);
            if (s_missingKeys.Contains(cacheKey))
                return;

            Material mat = null;
            if (s_materialCache.TryGetValue(cacheKey, out CachedMaterialEntry cached) &&
                cached.Material != null &&
                !InteractableVisualGuard.IsErrorShader(cached.Material.shader))
            {
                mat = cached.Material;
            }
            else
            {
                if (cached.Material == null || InteractableVisualGuard.IsErrorShader(cached.Material.shader))
                    s_materialCache.Remove(cacheKey);

                bool owned;
                mat = ResolveOrCreateMaterial(family, assetKey, out owned);
                if (mat == null)
                {
                    s_missingKeys.Add(cacheKey);
                    return;
                }

                s_materialCache[cacheKey] = new CachedMaterialEntry(mat, owned);
            }

            bool activeShaderIsUrp = IsUrpShader(mat.shader);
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
                        if (!HasBaseTexture(sharedArr[m], activeShaderIsUrp))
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

        private static string BuildCacheKey(AssetFamily family, string assetKey) =>
            ((int)family).ToString() + ":" + assetKey;

        private static Shader ResolveLitShader()
        {
            Material tpl = Resources.Load<Material>("HD2D_PBRNormalTemplate")
                ?? Resources.Load<Material>("HD2D_LitTemplate");
            if (tpl != null && tpl.shader != null && tpl.shader.isSupported &&
                !InteractableVisualGuard.IsErrorShader(tpl.shader))
            {
                return tpl.shader;
            }

            return Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        }

        private static Material ResolveOrCreateMaterial(AssetFamily family, string assetKey, out bool owned)
        {
            owned = false;

            if (family == AssetFamily.KharDun)
            {
                Shader targetShader = ResolveLitShader();
                Material prebuilt = TryLoadKharDunPrebuiltMaterial(assetKey, IsUrpShader(targetShader));
                if (prebuilt != null)
                    return prebuilt;
            }

            Texture2D albedo;
            Texture2D normal;
            Texture2D ms;
            Texture2D emissive;
            LoadTexturesForFamily(family, assetKey, out albedo, out normal, out ms, out emissive);

            bool useCollectorTitaniumFallback = false;
            if (albedo == null && normal == null)
            {
                if (family == AssetFamily.CollectorFallback)
                {
                    useCollectorTitaniumFallback = true;
                }
                else
                {
                    return null;
                }
            }

            Shader shader = ResolveLitShader();
            if (shader == null || InteractableVisualGuard.IsErrorShader(shader))
                return null;

            Material mat = new Material(shader) { name = "Mat_SquadPBR_" + assetKey };
            mat.enableInstancing = true;
            ForceOpaqueNoDither(mat);

            Color baseColor = useCollectorTitaniumFallback ? CollectorFallbackColor : Color.white;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);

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
                if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.88f);
            }
            else if (useCollectorTitaniumFallback)
            {
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.65f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.55f);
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
                mat.SetColor("_EmissionColor", TamedEmissiveColor);
            }

            owned = true;
            return mat;
        }

        private static void LoadTexturesForFamily(
            AssetFamily family,
            string assetKey,
            out Texture2D albedo,
            out Texture2D normal,
            out Texture2D ms,
            out Texture2D emissive)
        {
            albedo = null;
            normal = null;
            ms = null;
            emissive = null;

            switch (family)
            {
                case AssetFamily.SquadBattleOrArchon:
                case AssetFamily.ConquestMonsters:
                case AssetFamily.CollectorFallback:
                    LoadFromPrefix(
                        ModelsTexturesResourcePrefix + assetKey,
                        DefaultAlbedoSuffixes,
                        DefaultNormalSuffixes,
                        DefaultMsSuffixes,
                        DefaultEmissiveSuffixes,
                        out albedo,
                        out normal,
                        out ms,
                        out emissive);
                    break;

                case AssetFamily.VaelMoraBosses:
                    LoadFromPrefix(
                        VaelMoraBossesTexturesPrefix + assetKey,
                        VaelMoraBossAlbedoSuffixes,
                        DefaultNormalSuffixes,
                        VaelMoraBossMsSuffixes,
                        VaelMoraBossEmissiveSuffixes,
                        out albedo,
                        out normal,
                        out ms,
                        out emissive);
                    break;

                case AssetFamily.VaelMoraMobs:
                    LoadFromPrefix(
                        VaelMoraMobsTexturesPrefix + assetKey,
                        VaelMoraMobAlbedoSuffixes,
                        DefaultNormalSuffixes,
                        VaelMoraMobMsSuffixes,
                        VaelMoraMobEmissiveSuffixes,
                        out albedo,
                        out normal,
                        out ms,
                        out emissive);
                    if (albedo == null && normal == null &&
                        !assetKey.StartsWith("vm_", StringComparison.OrdinalIgnoreCase))
                    {
                        LoadFromPrefix(
                            VaelMoraMobsTexturesPrefix + "vm_" + assetKey,
                            VaelMoraMobAlbedoSuffixes,
                            DefaultNormalSuffixes,
                            VaelMoraMobMsSuffixes,
                            VaelMoraMobEmissiveSuffixes,
                            out albedo,
                            out normal,
                            out ms,
                            out emissive);
                    }
                    break;

                case AssetFamily.KharDun:
                    LoadFromPrefix(
                        KharDunTexturesPrefix + assetKey,
                        KharDunAlbedoSuffixes,
                        DefaultNormalSuffixes,
                        KharDunMsSuffixes,
                        KharDunEmissiveSuffixes,
                        out albedo,
                        out normal,
                        out ms,
                        out emissive);
                    break;

                case AssetFamily.EnemyShips:
                    LoadFromPrefix(
                        ShipsTexturesPrefix + assetKey,
                        EnemyShipAlbedoSuffixes,
                        DefaultNormalSuffixes,
                        EnemyShipMsSuffixes,
                        EnemyShipEmissiveSuffixes,
                        out albedo,
                        out normal,
                        out ms,
                        out emissive);
                    break;
            }
        }

        private static void LoadFromPrefix(
            string prefix,
            string[] albedoSuffixes,
            string[] normalSuffixes,
            string[] msSuffixes,
            string[] emissiveSuffixes,
            out Texture2D albedo,
            out Texture2D normal,
            out Texture2D ms,
            out Texture2D emissive)
        {
            albedo = LoadFirstTexture(prefix, albedoSuffixes);
            normal = LoadFirstTexture(prefix, normalSuffixes);
            ms = LoadFirstTexture(prefix, msSuffixes);
            emissive = LoadFirstTexture(prefix, emissiveSuffixes);
        }

        private static Texture2D LoadFirstTexture(string prefix, string[] suffixes)
        {
            if (string.IsNullOrEmpty(prefix) || suffixes == null)
                return null;

            for (int i = 0; i < suffixes.Length; i++)
            {
                Texture2D tex = Resources.Load<Texture2D>(prefix + suffixes[i]);
                if (tex != null)
                    return tex;
            }

            return null;
        }

        private static Material TryLoadKharDunPrebuiltMaterial(string assetKey, bool activeShaderIsUrp)
        {
            Material propMat = Resources.Load<Material>(KharDunMaterialsPrefix + "Prop_" + assetKey);
            Material dedicatedMat = Resources.Load<Material>(KharDunMaterialsPrefix + "Mat_" + assetKey);

            bool propHasBase = HasBaseTexture(propMat, activeShaderIsUrp);
            bool dedicatedHasBase = HasBaseTexture(dedicatedMat, activeShaderIsUrp);

            if (propHasBase && HasMetallicGlossMap(propMat))
                return propMat;
            if (dedicatedHasBase && HasMetallicGlossMap(dedicatedMat))
                return dedicatedMat;
            if (propHasBase)
                return propMat;
            if (dedicatedHasBase)
                return dedicatedMat;

            return null;
        }

        private static bool HasMetallicGlossMap(Material m) =>
            m != null &&
            m.HasProperty("_MetallicGlossMap") &&
            m.GetTexture("_MetallicGlossMap") != null;

        private static bool IsUrpShader(Shader shader) =>
            shader != null &&
            !string.IsNullOrEmpty(shader.name) &&
            shader.name.IndexOf("Universal Render Pipeline/", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool HasBaseTexture(Material m, bool activeShaderIsUrp)
        {
            if (m == null || m.shader == null)
                return false;

            if (InteractableVisualGuard.IsErrorShader(m.shader))
                return false;

            string shaderName = m.shader.name ?? string.Empty;
            if (string.Equals(shaderName, "Hidden/InternalErrorShader", StringComparison.Ordinal))
                return false;

            if (activeShaderIsUrp && string.Equals(shaderName, "Standard", StringComparison.OrdinalIgnoreCase))
                return false;

            return (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) ||
                   (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null);
        }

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
