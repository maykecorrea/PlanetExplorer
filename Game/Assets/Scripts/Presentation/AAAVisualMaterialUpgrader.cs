using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Sistema central de Upgrade Gráfico AAA (URP Lit PBR + Normal Maps + Smoothness/Metallic +
    /// Escala Monumental) para WebGL e Unity Editor:
    /// 1) Carrega as texturas 1024x1024 + Normal Maps 512x512 gerados em Resources/Textures/PBR/.
    /// 2) Substitui automaticamente materiais brancos genéricos importados do FBX por materiais
    ///    URP Lit PBR ricos (Titânio-Pérola, Ouro Solar, Obsidiana/Gunmetal, Vidro Safira,
    ///    Tecno-Cristal com emissão calibrada sem estourar bloom, Madeira de Cedro, Casca/Folhagem
    ///    de Pinheiro Real, Rocha Basáltica com Veios e Telhado de Cobre).
    /// 3) Fornece materiais PBR contínuos sem emendas para TODOS os tipos de terreno (eliminando
    ///    os blocos pixelados 16x16 de chão).
    /// </summary>
    public static class AAAVisualMaterialUpgrader
    {
        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>();
        private static Material _litTemplate;

        private static Material GetLitTemplate()
        {
            if (_litTemplate != null) return _litTemplate;
            _litTemplate = Resources.Load<Material>("HD2D_PBRNormalTemplate")
                        ?? Resources.Load<Material>("HD2D_LitTemplate");
            if (_litTemplate == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _litTemplate = new Material(shader);
            }
            return _litTemplate;
        }

        public static Texture2D LoadPbrTexture(string resourceStem)
        {
            if (string.IsNullOrEmpty(resourceStem)) return null;
            if (TextureCache.TryGetValue(resourceStem, out var cached)) return cached;

            var tex = Resources.Load<Texture2D>($"Textures/PBR/{resourceStem}");
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = 16;
            }
            TextureCache[resourceStem] = tex;
            return tex;
        }

        public static Material GetOrCreatePbrMaterial(
            string cacheKey,
            string albedoStem,
            Color tintColor,
            float metallic,
            float smoothness,
            float bumpScale = 1.0f,
            Vector2? tiling = null,
            Color? emissionColor = null)
        {
            if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var mat = new Material(GetLitTemplate());
            mat.name = "AAA_PBR_" + cacheKey;

            var albedo = LoadPbrTexture(albedoStem);
            var normal = LoadPbrTexture(albedoStem + "_normal");

            if (albedo != null)
            {
                mat.SetTexture("_BaseMap", albedo);
                mat.mainTexture = albedo;
            }
            mat.SetColor("_BaseColor", tintColor);
            mat.color = tintColor;

            mat.SetFloat("_Surface", 0f); // Opaque padronizado (evita flickering/transparência acidental)
            mat.SetFloat("_Cull", 2f);    // Backface culling padrão
            mat.SetInt("_ZWrite", 1);
            mat.renderQueue = (int)RenderQueue.Geometry;

            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_EnvironmentReflections", 1.0f);
            mat.SetFloat("_SpecularHighlights", 1.0f);

            if (tiling.HasValue)
            {
                mat.SetTextureScale("_BaseMap", tiling.Value);
                mat.mainTextureScale = tiling.Value;
            }

            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                if (tiling.HasValue)
                    mat.SetTextureScale("_BumpMap", tiling.Value);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (emissionColor.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            MaterialCache[cacheKey] = mat;
            return mat;
        }

        /// <summary>
        /// Retorna o material PBR 1024x1024 + Normal Map para cada tipo de terreno do planeta.
        /// Retorna null apenas se a textura PBR não estiver disponível (mantendo fallback seguro).
        /// </summary>
        public static Material TryGetGroundPbrMaterial(GroundType ground)
        {
            string stem;
            Color tint;
            float metallic = 0.0f;
            float smoothness = 0.22f;
            float bump = 0.95f;
            Vector2 tiling = new Vector2(0.55f, 0.55f);
            Color? emission = null;

            switch (ground)
            {
                case GroundType.Grass:
                    // Grama removida completamente: usa textura única unificada (Basalto com Veios de Cristal Ciano-Ouro)
                    stem = LoadPbrTexture("ground_pbr_03_crystal_vein_bedrock") != null
                        ? "ground_pbr_03_crystal_vein_bedrock" : "ground_rock";
                    tint = new Color(0.94f, 0.97f, 1.00f);
                    metallic = 0.14f;
                    smoothness = 0.36f;
                    bump = 1.25f;
                    break;
                case GroundType.Soil:
                    stem = "ground_soil";
                    tint = new Color(0.92f, 0.86f, 0.80f);
                    smoothness = 0.18f;
                    bump = 1.05f;
                    break;
                case GroundType.IrrigatedSoil:
                    stem = "ground_irrigated";
                    tint = new Color(0.76f, 0.68f, 0.62f);
                    smoothness = 0.42f;
                    bump = 1.15f;
                    break;
                case GroundType.Sand:
                    stem = LoadPbrTexture("ground_pbr_04_quartz_singing_sand") != null
                        ? "ground_pbr_04_quartz_singing_sand" : "ground_sand";
                    tint = new Color(1.00f, 0.98f, 0.94f);
                    smoothness = 0.30f;
                    bump = 0.90f;
                    break;
                case GroundType.Water:
                    if (RealisticWaterSurfaceLibrary.LoadUnifiedShader() != null)
                    {
                        const string waterCacheKey = "Ground_Water_Unified";
                        if (MaterialCache.TryGetValue(waterCacheKey, out var cachedWaterMat) && cachedWaterMat != null)
                            return cachedWaterMat;
                        var unifiedWater = RealisticWaterSurfaceLibrary.CreateWaterMaterial(RealisticWaterPreset.RiverCrystalBlue, waterCacheKey);
                        MaterialCache[waterCacheKey] = unifiedWater;
                        return unifiedWater;
                    }
                    stem = LoadPbrTexture("ground_pbr_06_liquid_aether_shallows") != null
                        ? "ground_pbr_06_liquid_aether_shallows" : "ground_water";
                    tint = new Color(0.94f, 0.99f, 1.00f);
                    metallic = 0.10f;
                    smoothness = 0.92f;
                    bump = 0.65f;
                    emission = new Color(0.03f, 0.16f, 0.20f);
                    break;
                case GroundType.Stone:
                    stem = LoadPbrTexture("ground_pbr_03_crystal_vein_bedrock") != null
                        ? "ground_pbr_03_crystal_vein_bedrock" : "ground_rock";
                    tint = new Color(0.96f, 0.98f, 1.00f);
                    metallic = 0.14f;
                    smoothness = 0.36f;
                    bump = 1.25f;
                    break;
                case GroundType.CrystalFloor:
                    stem = LoadPbrTexture("ground_pbr_01_sovereign_plaza") != null
                        ? "ground_pbr_01_sovereign_plaza" : "ground_crystal";
                    tint = new Color(0.98f, 0.99f, 1.00f);
                    metallic = 0.32f;
                    smoothness = 0.72f;
                    bump = 1.10f;
                    emission = new Color(0.03f, 0.14f, 0.20f);
                    break;
                case GroundType.LavaCrust:
                    stem = "ground_rock";
                    tint = new Color(0.55f, 0.30f, 0.24f);
                    metallic = 0.18f;
                    smoothness = 0.38f;
                    bump = 1.35f;
                    emission = new Color(0.95f, 0.24f, 0.04f);
                    break;
                default:
                    stem = LoadPbrTexture("ground_pbr_05_collector_grav_road") != null
                        ? "ground_pbr_05_collector_grav_road" : "ground_asphalt";
                    tint = new Color(0.96f, 0.98f, 1.00f);
                    metallic = 0.28f;
                    smoothness = 0.44f;
                    bump = 1.05f;
                    break;
            }

            if (LoadPbrTexture(stem) == null) return null;
            return GetOrCreatePbrMaterial($"Ground_{ground}", stem, tint, metallic, smoothness, bump, tiling, emission);
        }

        public static Material GetWoodenBridgePbrMaterial()
        {
            if (LoadPbrTexture("ground_wood_path") == null) return null;
            return GetOrCreatePbrMaterial(
                "Bridge_CedarWood",
                "ground_wood_path",
                new Color(0.92f, 0.80f, 0.66f),
                metallic: 0.05f,
                smoothness: 0.32f,
                bumpScale: 1.15f,
                tiling: new Vector2(1.0f, 1.0f));
        }

        /// <summary>
        /// Retorna a escala monumental AAA ideal para cada construção ou prop do Blender
        /// para que fiquem proporcionais ao herói e preencham seus tiles com imponência!
        /// </summary>
        public static float GetRecommendedWorldScale(string objName, string resourceModelPath)
        {
            string key = ((objName ?? "") + " " + (resourceModelPath ?? "")).ToLowerInvariant();
            if (key.Contains("hero")) return 1.0f;
            // Novas Megaestruturas de BlenderSource/base (já exportadas na escala real 5.8m–6.6m)
            if (key.Contains("stage01props/base_") || key.Contains("base_sovereign_citadel")
                || key.Contains("base_hangar_crown") || key.Contains("base_singularity_")
                || key.Contains("base_cosmic_bonsai") || key.Contains("base_warp_crucible")
                || key.Contains("base_checkpoint_anu"))
                return 1.08f;
            if (key.Contains("prop_cyberpunk_platform")) return 1.25f;
            if (key.Contains("mothership_droplet")) return 1.85f;
            if (key.Contains("tree")) return 1.38f;
            if (key.Contains("crystalcluster")) return 1.25f;
            if (key.Contains("resource_source_")) return 1.35f;
            if (key.Contains("collector_")) return 1.08f;
            if (key.Contains("ore_pile_unit")) return 1.0f;
            return 1.0f;
        }

        /// <summary>
        /// Aplica materiais AAA PBR (Albedo 2K + Normal 1K + Metallic/Smoothness real + Cavity AO +
        /// Emissão HDR) em TODOS os personagens jogáveis (SkinnedMeshRenderer) e props/construções (MeshRenderer)!
        /// </summary>
        public static void UpgradeInstantiatedModel(GameObject root, string modelHint = "")
        {
            if (root == null) return;

            // Personagens jogáveis (2 Protagonistas V2 + 22 Classes + 10 Lendários) usam SkinnedMeshRenderer + PBR 2K dedicado
            if (UpgradeCharacterSkinnedRenderers(root, modelHint))
                return;

            string rootRaw = root.name + " " + (modelHint ?? "");
            string rootLower = rootRaw.ToLowerInvariant();
            if (rootLower.Contains("heroplayer") || rootLower.Contains("hero_male_base") || rootLower.Contains("hero_female_base"))
                return;

            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int rIdx = 0; rIdx < renderers.Length; rIdx++)
            {
                var mr = renderers[rIdx];
                if (mr == null) continue;

                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;

                var shared = mr.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;

                var upgraded = new Material[shared.Length];
                string meshNameRaw = mr.gameObject.name ?? "";

                for (int mIdx = 0; mIdx < shared.Length; mIdx++)
                {
                    string matNameRaw = shared[mIdx] != null ? (shared[mIdx].name ?? "") : "";
                    upgraded[mIdx] = ResolveAAAMaterialForSubmesh(rootRaw, meshNameRaw, matNameRaw);
                }
                mr.sharedMaterials = upgraded;
            }
        }

        /// <summary>
        /// Garante em runtime que TODOS os 34 personagens jogáveis (Hero_Male_Base, Hero_Female_Base,
        /// 22 Classes Arcanas e 10 Heróis Lendários) recebam o pacote PBR 2K completo (BaseMap 2K,
        /// NormalMap 1K, MetallicGlossMap real, Cavity OcclusionMap e EmissionMap HDR) no URP Lit.
        /// </summary>
        public static bool UpgradeCharacterSkinnedRenderers(GameObject root, string modelHint = "")
        {
            if (root == null) return false;
            var skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skinned == null || skinned.Length == 0) return false;

            if (!TryResolveCharacterPbrTextureBasePath(root, modelHint, out string charKey, out string resourceBasePath))
            {
                // Safety net for the 14 customizable avatars (Avatar_M01..F07) whose body materials aren't replaced here
                RepairExposedFaceMaterialSlots(root, modelHint, skinned);
                return false;
            }

            bool doubleSided = false;
            for (int i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null) continue;
                var existing = smr.sharedMaterials;
                var m0 = (existing != null && existing.Length > 0) ? existing[0] : smr.sharedMaterial;
                if (!ShouldPreserveCharacterMaterialSlot(m0)
                    && m0 != null
                    && m0.HasProperty("_Cull")
                    && m0.GetFloat("_Cull") < 0.5f)
                {
                    doubleSided = true;
                    break;
                }
            }

            Material charMat = GetOrCreateCharacterPbrMaterial(charKey, resourceBasePath, doubleSided);
            if (charMat == null) return false;

            string faceProbe = BuildFaceMaterialProbe(root, modelHint, skinned);
            Material fallbackFaceMat = null;
            bool triedLoadFaceMat = false;

            for (int i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null) continue;
                smr.shadowCastingMode = ShadowCastingMode.On;
                smr.receiveShadows = true;
                smr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;

                var existing = smr.sharedMaterials;
                if (existing == null || existing.Length <= 1)
                {
                    var m0 = (existing != null && existing.Length == 1) ? existing[0] : smr.sharedMaterial;
                    if (!ShouldPreserveCharacterMaterialSlot(m0))
                        smr.sharedMaterial = charMat;
                }
                else
                {
                    var mats = new Material[existing.Length];
                    for (int m = 0; m < existing.Length; m++)
                    {
                        if (ShouldPreserveCharacterMaterialSlot(existing[m]))
                        {
                            mats[m] = existing[m];
                        }
                        else if (m >= 1)
                        {
                            if (!triedLoadFaceMat)
                            {
                                triedLoadFaceMat = true;
                                fallbackFaceMat = LoadExposedFaceMaterial(faceProbe);
                            }
                            mats[m] = fallbackFaceMat != null ? fallbackFaceMat : charMat;
                        }
                        else
                        {
                            mats[m] = charMat;
                        }
                    }
                    smr.sharedMaterials = mats;
                }
            }
            PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.AttachIfEligible(
                root,
                !string.IsNullOrEmpty(modelHint) ? modelHint : charKey);
            return true;
        }

        private static bool ShouldPreserveCharacterMaterialSlot(Material mat)
        {
            if (mat == null) return false;
            if (mat.shader != null &&
                string.Equals(mat.shader.name, "PlanetDiscover/Characters/ModularBodyPBR", StringComparison.Ordinal))
                return true;
            if (!string.IsNullOrEmpty(mat.name))
            {
                string cleanName = StripInstanceSuffix(mat.name);
                if (cleanName.EndsWith("_Face", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static string StripInstanceSuffix(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            string clean = name;
            while (true)
            {
                int idx = clean.IndexOf("(Instance)", StringComparison.OrdinalIgnoreCase);
                if (idx < 0) break;
                clean = clean.Remove(idx, "(Instance)".Length);
            }
            return clean.TrimEnd();
        }

        private static string BuildFaceMaterialProbe(GameObject root, string modelHint, SkinnedMeshRenderer[] skinned)
        {
            string hint = (modelHint ?? string.Empty).Replace('\\', '/').Trim();
            string fileStem = ExtractLastPathSegment(hint);
            string smrName = string.Empty;
            string existingMatName = string.Empty;
            if (skinned != null && skinned.Length > 0 && skinned[0] != null)
            {
                smrName = skinned[0].name ?? string.Empty;
                if (skinned[0].sharedMaterial != null)
                    existingMatName = skinned[0].sharedMaterial.name ?? string.Empty;
            }
            return $"{fileStem}|{root.name}|{smrName}|{existingMatName}";
        }

        private static string ResolveExposedFaceMaterialResourcePath(string probe)
        {
            if (string.IsNullOrEmpty(probe)) return null;
            string lower = probe.ToLowerInvariant();
            if (lower.Contains("hero_female_base") || lower.Contains("hero_female_v2") || lower.Contains("hero_female_mesh") || lower.Contains("aelira"))
                return "Models/Characters/Materials/Mat_Hero_Female_Base_Face";
            if (lower.Contains("hero_male_base") || lower.Contains("hero_male_v2") || lower.Contains("hero_male_mesh") || lower.Contains("heroplayer"))
                return "Models/Characters/Materials/Mat_Hero_Male_Base_Face";
            if (lower.Contains("legendary_09_darianlocke"))
                return "Models/Characters/Legendaries/Materials/Mat_Legendary_09_DarianLocke_Face";
            if (lower.Contains("class_17_tecelaneon"))
                return "Models/Characters/Classes/Materials/Mat_Class_17_TecelaNeon_Face";
            if (TryExtractPrefixedToken(probe, "Avatar_", out string avatarToken) && avatarToken.Length >= 10)
            {
                char g = char.ToUpperInvariant(avatarToken[7]);
                if ((g == 'M' || g == 'F') && avatarToken[8] == '0' && avatarToken[9] >= '1' && avatarToken[9] <= '7')
                    return $"Models/Characters/Avatars/Materials/Mat_Avatar_{g}0{avatarToken[9]}_Face";
            }
            return null;
        }

        private static Material LoadExposedFaceMaterial(string probe)
        {
            string resPath = ResolveExposedFaceMaterialResourcePath(probe);
            if (string.IsNullOrEmpty(resPath)) return null;
            string cacheKey = "CHAR_FACE_MAT:" + resPath;
            if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;
            var faceMat = Resources.Load<Material>(resPath);
            if (faceMat != null)
                MaterialCache[cacheKey] = faceMat;
            return faceMat;
        }

        private static void RepairExposedFaceMaterialSlots(GameObject root, string modelHint, SkinnedMeshRenderer[] skinned)
        {
            string faceProbe = BuildFaceMaterialProbe(root, modelHint, skinned);
            Material fallbackFaceMat = null;
            bool triedLoad = false;

            for (int i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null) continue;
                var existing = smr.sharedMaterials;
                if (existing == null || existing.Length < 2) continue;

                bool changed = false;
                Material[] mats = null;
                for (int m = 1; m < existing.Length; m++)
                {
                    if (ShouldPreserveCharacterMaterialSlot(existing[m])) continue;
                    if (!triedLoad)
                    {
                        triedLoad = true;
                        fallbackFaceMat = LoadExposedFaceMaterial(faceProbe);
                    }
                    if (fallbackFaceMat == null) break;
                    if (mats == null)
                    {
                        mats = new Material[existing.Length];
                        Array.Copy(existing, mats, existing.Length);
                    }
                    mats[m] = fallbackFaceMat;
                    changed = true;
                }
                if (changed && mats != null)
                    smr.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// Texturas PBR 2K que <see cref="UpgradeCharacterSkinnedRenderers"/> vai carregar para este personagem (vazio se o
        /// material já está em cache). Usado pelo spawn fatiado para pré-carregar com LoadAsync antes do passo síncrono.
        /// </summary>
        public static List<string> PredictCharacterTexturePaths(GameObject root, string modelHint = "")
        {
            var list = new List<string>(5);
            if (root == null || root.GetComponentInChildren<SkinnedMeshRenderer>(true) == null) return list;
            if (!TryResolveCharacterPbrTextureBasePath(root, modelHint, out string charKey, out string basePath)) return list;
            if (MaterialCache.TryGetValue("CHAR_PBR_2K_" + charKey, out var cached) && cached != null) return list;
            foreach (var suf in new[] { "_albedo", "_normal", "_metallic_smoothness", "_occlusion", "_emissive" })
                if (!TextureCache.ContainsKey("CHAR_TEX:" + basePath + suf)) list.Add(basePath + suf);
            return list;
        }

        private static bool TryResolveCharacterPbrTextureBasePath(
            GameObject root,
            string modelHint,
            out string charKey,
            out string resourceBasePath)
        {
            charKey = null;
            resourceBasePath = null;

            string hint = (modelHint ?? string.Empty).Replace('\\', '/').Trim();
            string fileStem = ExtractLastPathSegment(hint);

            // Também inspeciona nomes de materiais existentes nos SkinnedMeshRenderers (ex.: Mat_Legendary_02_ValeriusKorr)
            string existingMatName = string.Empty;
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.sharedMaterial != null)
                existingMatName = smr.sharedMaterial.name ?? string.Empty;

            string probe = $"{fileStem}|{root.name}|{existingMatName}";

            // 1) Classes Arcanas (Class_XX_*)
            if (TryExtractPrefixedToken(probe, "Class_", out string classId))
            {
                charKey = classId;
                resourceBasePath = $"Models/Characters/Classes/Textures/{classId}";
                return true;
            }

            // 2) Heróis Lendários (Legendary_XX_*)
            if (TryExtractPrefixedToken(probe, "Legendary_", out string legendId))
            {
                charKey = legendId;
                resourceBasePath = $"Models/Characters/Legendaries/Textures/{legendId}";
                return true;
            }

            // 3) Protagonistas Principais V2 (Hero_Female_Base / Hero_Male_Base)
            string probeLower = probe.ToLowerInvariant();
            if (probeLower.Contains("hero_female_base") || probeLower.Contains("hero_female_v2") || probeLower.Contains("aelira"))
            {
                charKey = "hero_female_v2";
                resourceBasePath = "Textures/HeroPBR_V2/hero_female_v2";
                return true;
            }
            if (probeLower.Contains("hero_male_base") || probeLower.Contains("hero_male_v2") || probeLower.Contains("heroplayer"))
            {
                charKey = "hero_male_v2";
                resourceBasePath = "Textures/HeroPBR_V2/hero_male_v2";
                return true;
            }

            return false;
        }

        private static string ExtractLastPathSegment(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            int slash = path.LastIndexOf('/');
            string seg = slash >= 0 ? path.Substring(slash + 1) : path;
            int dot = seg.LastIndexOf('.');
            return dot > 0 ? seg.Substring(0, dot) : seg;
        }

        private static bool TryExtractPrefixedToken(string text, string prefix, out string token)
        {
            token = null;
            if (string.IsNullOrEmpty(text)) return false;
            int idx = text.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return false;
            int end = idx + prefix.Length;
            while (end < text.Length)
            {
                char c = text[end];
                if (char.IsLetterOrDigit(c) || c == '_') end++;
                else break;
            }
            if (end <= idx + prefix.Length) return false;
            token = text.Substring(idx, end - idx);
            // Remove sufixo "(Instance)" caso venha de material instanciado
            if (token.EndsWith("_Instance", StringComparison.OrdinalIgnoreCase))
                token = token.Substring(0, token.Length - "_Instance".Length);
            return token.Length > prefix.Length;
        }

        private static Texture2D LoadCharacterResourceTexture(string resourcePath, int aniso = 8)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            string cacheKey = "CHAR_TEX:" + resourcePath;
            if (TextureCache.TryGetValue(cacheKey, out var cached)) return cached;

            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = aniso;
            }
            TextureCache[cacheKey] = tex;
            return tex;
        }

        private static Material GetOrCreateCharacterPbrMaterial(string charKey, string resourceBasePath, bool doubleSided = false)
        {
            string cacheKey = "CHAR_PBR_2K_" + charKey + (doubleSided ? "_DS" : "");
            if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var albedo = LoadCharacterResourceTexture(resourceBasePath + "_albedo", aniso: 8);
            if (albedo == null) return null;

            var normal = LoadCharacterResourceTexture(resourceBasePath + "_normal", aniso: 4);
            var metallicSmoothness = LoadCharacterResourceTexture(resourceBasePath + "_metallic_smoothness", aniso: 4);
            var occlusion = LoadCharacterResourceTexture(resourceBasePath + "_occlusion", aniso: 4);
            var emissive = LoadCharacterResourceTexture(resourceBasePath + "_emissive", aniso: 4);

            var mat = new Material(GetLitTemplate());
            mat.name = "AAA_CharPBR_" + charKey;
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_Cull", doubleSided ? 0f : 2f);
            mat.SetInt("_ZWrite", 1);
            mat.renderQueue = (int)RenderQueue.Geometry;

            mat.SetTexture("_BaseMap", albedo);
            mat.mainTexture = albedo;
            mat.SetColor("_BaseColor", Color.white);
            mat.color = Color.white;

            mat.SetFloat("_EnvironmentReflections", 1.0f);
            mat.SetFloat("_SpecularHighlights", 1.0f);

            if (metallicSmoothness != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", metallicSmoothness);
                mat.SetFloat("_Metallic", 1.0f);
                mat.SetFloat("_Smoothness", 0.68f);
                if (mat.HasProperty("_SmoothnessTextureChannel"))
                    mat.SetFloat("_SmoothnessTextureChannel", 0f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Metallic", 0.34f);
                mat.SetFloat("_Smoothness", 0.56f);
            }

            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale"))
                    mat.SetFloat("_BumpScale", 1.15f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.DisableKeyword("_NORMALMAP");
            }

            if (occlusion != null && mat.HasProperty("_OcclusionMap"))
            {
                mat.SetTexture("_OcclusionMap", occlusion);
                if (mat.HasProperty("_OcclusionStrength"))
                    mat.SetFloat("_OcclusionStrength", 0.78f);
            }

            if (emissive != null && mat.HasProperty("_EmissionMap"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", emissive);
                float emGain = 1.25f;
                if (string.Equals(charKey, "hero_male_v2", StringComparison.OrdinalIgnoreCase))
                    emGain = 0.78f;
                else if (charKey.IndexOf("ValeriusKorr", StringComparison.OrdinalIgnoreCase) >= 0)
                    emGain = 0.88f;
                else if (charKey.IndexOf("Class_20_Holografico", StringComparison.OrdinalIgnoreCase) >= 0)
                    emGain = 0.72f;
                mat.SetColor("_EmissionColor", new Color(emGain, emGain, emGain, 1f));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            MaterialCache[cacheKey] = mat;
            return mat;
        }

        private static readonly string[] Stage01ExtractedAssetIds =
        {
            "base_checkpoint_anu", "base_singularity_mine", "base_warp_crucible", "base_singularity_pad",
            "base_hangar_crown", "base_cosmic_bonsai", "base_sovereign_citadel",
            "prop_tree_lush_01", "prop_tree_lush_02", "prop_tree_ancient_dead",
            "prop_mushroom_bio_01", "prop_mushroom_bio_02", "prop_flower_alien_01", "prop_flower_alien_02",
            "prop_orange_crystal_01", "prop_orange_crystal_02", "prop_orange_crystal_03",
            "prop_orange_crystal_04", "prop_orange_crystal_05", "prop_orange_crystal_06",
            "prop_basalt_boulder", "prop_cyberpunk_platform"
        };

        private static Material TryResolveStage01ExtractedAssetMaterial(string localKey, string rootKey)
        {
            string combined = $"{localKey} {rootKey}";
            for (int i = 0; i < Stage01ExtractedAssetIds.Length; i++)
            {
                string id = Stage01ExtractedAssetIds[i];
                if (!combined.Contains(id)) continue;

                string cacheKey = "Stage01Extracted_" + id;
                if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                    return cached;

                var tex = Resources.Load<Texture2D>($"Textures/Stage01Props/{id}_albedo");
                if (tex == null) return null;

                var mat = new Material(GetLitTemplate());
                mat.name = "AAA_" + cacheKey;
                mat.SetFloat("_Surface", 0f);
                mat.SetInt("_ZWrite", 1);
                mat.renderQueue = (int)RenderQueue.Geometry;
                mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
                mat.SetColor("_BaseColor", Color.white);
                mat.color = Color.white;
                bool isCrystalOrBio = id.Contains("orange_crystal") || id.Contains("mushroom") || id.Contains("checkpoint") || id.Contains("singularity");
                mat.SetFloat("_Metallic", id.StartsWith("base_", StringComparison.Ordinal) ? 0.38f : 0.08f);
                mat.SetFloat("_Smoothness", isCrystalOrBio ? 0.72f : 0.46f);
                if (isCrystalOrBio)
                {
                    mat.EnableKeyword("_EMISSION");
                    Color em = id.Contains("orange_crystal") ? new Color(0.32f, 0.14f, 0.02f) : new Color(0.05f, 0.22f, 0.28f);
                    mat.SetColor("_EmissionColor", em);
                }
                MaterialCache[cacheKey] = mat;
                return mat;
            }
            return null;
        }

        private static Material GetOrCreateNeonMaterial(string cacheKey, Color baseColor, float emissionIntensity = 2.0f)
        {
            if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var mat = new Material(GetLitTemplate());
            mat.name = "AAA_NEON_" + cacheKey;
            mat.SetFloat("_Surface", 0f);
            mat.SetInt("_ZWrite", 1);
            mat.renderQueue = (int)RenderQueue.Geometry;
            mat.SetColor("_BaseColor", baseColor);
            mat.color = baseColor;
            mat.SetFloat("_Metallic", 0.15f);
            mat.SetFloat("_Smoothness", 0.68f);
            mat.EnableKeyword("_EMISSION");
            // Emissão harmonizada (evita neons/estradas "estourando" branco na tela!)
            float harmonizedEmission = Mathf.Clamp(emissionIntensity * 0.52f, 0.15f, 1.18f);
            mat.SetColor("_EmissionColor", baseColor * harmonizedEmission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            MaterialCache[cacheKey] = mat;
            return mat;
        }

        private static Material TryResolveDestinyCrystalMaterial(string localKey, string rootKey)
        {
            string combined = $"{localKey} {rootKey}";
            if (!combined.Contains("cristal_destino_0")) return null;

            for (int n = 1; n <= 7; n++)
            {
                string id = $"cristal_destino_0{n}";
                if (!combined.Contains(id)) continue;

                // Cristais 02 (Chama Solar) e 07 (Polaridade) usam multi-material PBR nativo no FBX
                if (n == 2 || n == 7) return null;

                string cacheKey = "DestinyCrystal_" + id;
                if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                    return cached;

                var tex = Resources.Load<Texture2D>($"Textures/Crystals/{id}_albedo");
                if (tex == null) return null;

                var nrm = Resources.Load<Texture2D>($"Textures/Crystals/{id}_normal");
                var mat = new Material(GetLitTemplate());
                mat.name = "AAA_" + cacheKey;
                mat.SetFloat("_Surface", 0f);
                mat.SetInt("_ZWrite", 1);
                mat.renderQueue = (int)RenderQueue.Geometry;
                mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
                mat.SetColor("_BaseColor", Color.white);
                mat.color = Color.white;
                if (nrm != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", nrm);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.15f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                mat.SetFloat("_Metallic", 0.28f);
                mat.SetFloat("_Smoothness", 0.78f);
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
                mat.SetColor("_EmissionColor", new Color(0.45f, 0.45f, 0.50f));
                MaterialCache[cacheKey] = mat;
                return mat;
            }
            return null;
        }

        private static Material TryResolveSuperTreasureChestMaterial(string localKey, string rootKey)
        {
            string combined = $"{localKey} {rootKey}";
            if (!combined.Contains("super_treasure_chest") && !combined.Contains("supertreasurechest"))
                return null;

            const string cacheKey = "SuperTreasureChest_ANU_PBR";
            if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var albedo = Resources.Load<Texture2D>("Textures/Props/super_treasure_chest_albedo");
            if (albedo == null) return null;

            var normal = Resources.Load<Texture2D>("Textures/Props/super_treasure_chest_normal");
            var emissive = Resources.Load<Texture2D>("Textures/Props/super_treasure_chest_emissive");

            var mat = new Material(GetLitTemplate());
            mat.name = "AAA_" + cacheKey;
            mat.SetFloat("_Surface", 0f);
            mat.SetInt("_ZWrite", 1);
            mat.renderQueue = (int)RenderQueue.Geometry;
            mat.SetTexture("_BaseMap", albedo);
            mat.mainTexture = albedo;
            mat.SetColor("_BaseColor", Color.white);
            mat.color = Color.white;
            mat.SetFloat("_Metallic", 0.48f);
            mat.SetFloat("_Smoothness", 0.72f);

            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.15f);
                mat.EnableKeyword("_NORMALMAP");
            }

            mat.EnableKeyword("_EMISSION");
            if (emissive != null && mat.HasProperty("_EmissionMap"))
                mat.SetTexture("_EmissionMap", emissive);
            mat.SetColor("_EmissionColor", new Color(0.95f, 0.74f, 0.26f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            MaterialCache[cacheKey] = mat;
            return mat;
        }

        private static Material TryResolveCommonTreasureChestMaterial(string localKey, string rootKey)
        {
            string combined = $"{localKey} {rootKey}";
            bool isOpen = combined.Contains("treasure_chest_anu_open")
                          || combined.Contains("commonchestmeshopen");
            bool isClosed = !isOpen && (combined.Contains("treasure_chest_anu")
                                        || combined.Contains("commonchestmesh"));
            if (!isOpen && !isClosed) return null;

            string cacheKey = isOpen ? "CommonTreasureChest_ANU_Open_PBR" : "CommonTreasureChest_ANU_PBR";
            if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            Texture2D albedo = isOpen
                ? Resources.Load<Texture2D>("Textures/Props/treasure_chest_anu_open_albedo")
                : Resources.Load<Texture2D>("Textures/KharDun/treasure_chest_anu_albedo");
            if (albedo == null) return null;

            Texture2D normal = isOpen
                ? Resources.Load<Texture2D>("Textures/Props/treasure_chest_anu_open_normal")
                : Resources.Load<Texture2D>("Textures/KharDun/treasure_chest_anu_normal");
            Texture2D mask = isOpen
                ? Resources.Load<Texture2D>("Textures/Props/treasure_chest_anu_open_mask")
                : null;
            Texture2D emissive = isOpen
                ? Resources.Load<Texture2D>("Textures/Props/treasure_chest_anu_open_emissive")
                : null;

            var mat = new Material(GetLitTemplate());
            mat.name = "AAA_" + cacheKey;
            mat.SetFloat("_Surface", 0f);
            mat.SetInt("_ZWrite", 1);
            mat.renderQueue = (int)RenderQueue.Geometry;
            mat.SetTexture("_BaseMap", albedo);
            mat.mainTexture = albedo;
            mat.SetColor("_BaseColor", Color.white);
            mat.color = Color.white;
            mat.SetFloat("_Metallic", isOpen ? 0.22f : 0.35f);
            mat.SetFloat("_Smoothness", isOpen ? 0.48f : 0.55f);

            if (mask != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", mask);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1f);
            }

            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.10f);
                mat.EnableKeyword("_NORMALMAP");
            }

            // Emissive dedicado só com o recorte dourado (o atlas src é bake de luz e estouraria o baú).
            if (emissive != null && mat.HasProperty("_EmissionMap"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", emissive);
                mat.SetColor("_EmissionColor", new Color(0.55f, 0.38f, 0.12f));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else if (isClosed)
            {
                // Mantém _EMISSION ativo em tom âmbar bem baixo para ApplyEmissionBoost funcionar sem deixar a pedra neon.
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.08f, 0.05f, 0.02f));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            MaterialCache[cacheKey] = mat;
            return mat;
        }

        private static Material TryResolveCrashedShipMaterial(string localKey, string rootKey)
        {
            string combined = $"{localKey} {rootKey}";
            if (!combined.Contains("crashed_ship_anu") && !combined.Contains("crashedship_anu")
                && !combined.Contains("nave_exploracao_pousada"))
                return null;

            const string cacheKey = "CrashedShip_ANU_PBR";
            if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var prebuilt = Resources.Load<Material>("Materials/KharDun/Prop_crashed_ship_anu");
            if (prebuilt != null &&
                ((prebuilt.HasProperty("_BaseMap") && prebuilt.GetTexture("_BaseMap") != null) ||
                 (prebuilt.HasProperty("_MainTex") && prebuilt.GetTexture("_MainTex") != null)))
            {
                MaterialCache[cacheKey] = prebuilt;
                return prebuilt;
            }

            var albedo = Resources.Load<Texture2D>("Textures/KharDun/crashed_ship_anu_albedo");
            if (albedo == null) return null;

            var normal = Resources.Load<Texture2D>("Textures/KharDun/crashed_ship_anu_normal");
            var ms = Resources.Load<Texture2D>("Textures/KharDun/crashed_ship_anu_metallic_smoothness");

            var mat = new Material(GetLitTemplate());
            mat.name = "AAA_" + cacheKey;
            mat.SetFloat("_Surface", 0f);
            mat.SetInt("_ZWrite", 1);
            mat.renderQueue = (int)RenderQueue.Geometry;
            mat.SetTexture("_BaseMap", albedo);
            mat.mainTexture = albedo;
            mat.SetColor("_BaseColor", Color.white);
            mat.color = Color.white;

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
                mat.SetFloat("_Metallic", 1.0f);
                mat.SetFloat("_Smoothness", 0.86f);
            }
            else
            {
                mat.SetFloat("_Metallic", 0.35f);
                mat.SetFloat("_Smoothness", 0.54f);
            }

            MaterialCache[cacheKey] = mat;
            return mat;
        }

        private static bool HasAnyWordToken(string text, params string[] tokens)
        {
            if (string.IsNullOrEmpty(text) || tokens == null) return false;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (HasWordToken(text, tokens[i]))
                    return true;
            }
            return false;
        }

        private static bool HasWordToken(string text, string token)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(token)) return false;
            int tLen = token.Length;
            int searchFrom = 0;
            while (searchFrom <= text.Length - tLen)
            {
                int idx = text.IndexOf(token, searchFrom, StringComparison.OrdinalIgnoreCase);
                if (idx < 0) return false;

                int end = idx + tLen;
                bool startOk = idx == 0 || IsTokenBoundaryBefore(text[idx - 1], text[idx]);
                bool endOk = end == text.Length || IsTokenBoundaryAfter(text[end - 1], text[end]);
                if (startOk && endOk)
                    return true;

                searchFrom = idx + 1;
            }
            return false;
        }

        private static bool IsTokenBoundaryBefore(char prev, char cur)
        {
            if (!char.IsLetter(prev)) return true;
            return char.IsLower(prev) && char.IsUpper(cur);
        }

        private static bool IsTokenBoundaryAfter(char cur, char next)
        {
            if (!char.IsLetter(next)) return true;
            return char.IsLower(cur) && char.IsUpper(next);
        }

        private static Material ResolveAAAMaterialForSubmesh(string rootHint, string meshName, string matName)
        {
            // Prioridade 1 e 2 usam APENAS o material e sub-mesh (localKey/localRaw) para evitar que o nome do prédio
            // (rootHint) atropele neons, telhados, pisos ou janelas de outras construções!
            string localRaw = $"{matName} {meshName}";
            string rootRaw = rootHint ?? "";
            string localKey = localRaw.ToLowerInvariant();
            string rootKey = rootRaw.ToLowerInvariant();

            // --- NÍVEL 0A: NAVE ACIDENTADA ANU, OS 7 CRISTAIS DO DESTINO + BAÚS DO TESOURO (PBR DEDICADO) ---
            var crashedShipMat = TryResolveCrashedShipMaterial(localKey, rootKey);
            if (crashedShipMat != null)
                return crashedShipMat;

            var superChestMat = TryResolveSuperTreasureChestMaterial(localKey, rootKey);
            if (superChestMat != null)
                return superChestMat;

            var commonChestMat = TryResolveCommonTreasureChestMaterial(localKey, rootKey);
            if (commonChestMat != null)
                return commonChestMat;

            var destinyCrystalMat = TryResolveDestinyCrystalMaterial(localKey, rootKey);
            if (destinyCrystalMat != null)
                return destinyCrystalMat;

            // --- NÍVEL 0: MATERIAIS DEDICADOS DO MAPA BASE 3D DA 1ª FASE (STAGE01 TERRA NOVA) ---
            var customPropMat = TryResolveStage01ExtractedAssetMaterial(localKey, rootKey);
            if (customPropMat != null)
                return customPropMat;

            if (localKey.Contains("stage01_terrain_unifiedground") || localKey.Contains("stage01_terrain_grass"))
            {
                string stem = LoadPbrTexture("ground_pbr_03_crystal_vein_bedrock") != null
                    ? "ground_pbr_03_crystal_vein_bedrock" : "ground_rock";
                return GetOrCreatePbrMaterial(
                    "Stage01_Terrain_UnifiedGroundPBR",
                    stem,
                    new Color(0.94f, 0.97f, 1.00f),
                    metallic: 0.14f,
                    smoothness: 0.36f,
                    bumpScale: 1.28f,
                    tiling: new Vector2(1.0f, 1.0f));
            }
            if (localKey.Contains("stage01_terrain_farmsoil"))
            {
                return GetOrCreatePbrMaterial(
                    "Stage01_Terrain_FarmSoilPBR",
                    "ground_irrigated",
                    new Color(0.78f, 0.66f, 0.54f),
                    metallic: 0.0f,
                    smoothness: 0.16f,
                    bumpScale: 1.15f,
                    tiling: new Vector2(1.0f, 1.0f));
            }
            if (localKey.Contains("stage01_terrain_water"))
            {
                string stem = LoadPbrTexture("ground_pbr_06_liquid_aether_shallows") != null
                    ? "ground_pbr_06_liquid_aether_shallows" : "ground_water";
                return GetOrCreatePbrMaterial(
                    "Stage01_Terrain_WaterPBR",
                    stem,
                    new Color(0.94f, 0.99f, 1.00f),
                    metallic: 0.10f,
                    smoothness: 0.92f,
                    bumpScale: 0.70f,
                    tiling: new Vector2(1.0f, 1.0f),
                    emissionColor: new Color(0.04f, 0.18f, 0.22f));
            }
            if (localKey.Contains("stage01_terrain_rock") || localKey.Contains("stage01_rock_bedrock"))
            {
                string stem = LoadPbrTexture("ground_pbr_03_crystal_vein_bedrock") != null
                    ? "ground_pbr_03_crystal_vein_bedrock" : "ground_rock";
                return GetOrCreatePbrMaterial(
                    "Stage01_Terrain_RockBasaltPBR",
                    stem,
                    new Color(0.96f, 0.98f, 1.00f),
                    metallic: 0.16f,
                    smoothness: 0.36f,
                    bumpScale: 1.30f,
                    tiling: new Vector2(1.0f, 1.0f));
            }
            if (localKey.Contains("stage01_terrain_quartzsand"))
            {
                string stem = LoadPbrTexture("ground_pbr_04_quartz_singing_sand") != null
                    ? "ground_pbr_04_quartz_singing_sand" : "ground_sand";
                return GetOrCreatePbrMaterial(
                    "Stage01_Terrain_QuartzSandPBR",
                    stem,
                    new Color(1.00f, 0.98f, 0.94f),
                    metallic: 0.06f,
                    smoothness: 0.30f,
                    bumpScale: 0.95f,
                    tiling: new Vector2(1.0f, 1.0f));
            }
            if (localKey.Contains("stage01_sovereign_plaza") || localKey.Contains("stage01_landingpad_concrete"))
            {
                string stem = LoadPbrTexture("ground_pbr_01_sovereign_plaza") != null
                    ? "ground_pbr_01_sovereign_plaza" : "mat_concrete";
                return GetOrCreatePbrMaterial(
                    "Stage01_Sovereign_PlazaPBR",
                    stem,
                    new Color(0.98f, 0.99f, 1.00f),
                    metallic: 0.38f,
                    smoothness: 0.64f,
                    bumpScale: 1.05f,
                    tiling: new Vector2(1.0f, 1.0f));
            }
            if (localKey.Contains("stage01_road_asphalt"))
            {
                string stem = LoadPbrTexture("ground_pbr_05_collector_grav_road") != null
                    ? "ground_pbr_05_collector_grav_road" : "ground_asphalt";
                return GetOrCreatePbrMaterial(
                    "Stage01_Road_CollectorGravPBR",
                    stem,
                    new Color(0.98f, 0.99f, 1.00f),
                    metallic: 0.34f,
                    smoothness: 0.56f,
                    bumpScale: 1.05f,
                    tiling: new Vector2(1.0f, 1.0f),
                    emissionColor: new Color(0.02f, 0.14f, 0.18f));
            }

            // --- NÍVEL 1: EMISSIVOS E NEONS PADRONIZADOS (sempre preservados em todas as construções!) ---
            if (HasWordToken(localRaw, "amber") || localKey.Contains("orange") || localKey.Contains("furnace"))
            {
                return GetOrCreateNeonMaterial("Neon_Amber", new Color(1.00f, 0.50f, 0.06f), 2.2f);
            }
            if (localKey.Contains("magenta") || localKey.Contains("purple") || localKey.Contains("violet"))
            {
                return GetOrCreateNeonMaterial("Neon_Magenta", new Color(0.86f, 0.16f, 0.98f), 2.1f);
            }
            if (localKey.Contains("neoncyan") || localKey.Contains("cyneoncyan"))
            {
                return GetOrCreateNeonMaterial("Neon_Cyan", new Color(0.05f, 0.92f, 1.00f), 2.2f);
            }
            if (localKey.Contains("crystal") || localKey.Contains("quartz") || localKey.Contains("plasma")
                || localKey.Contains("cyan") || localKey.Contains("laser") || localKey.Contains("holo")
                || localKey.Contains("biocore") || HasAnyWordToken(localRaw, "sphere", "spheres") || localKey.Contains("welder")
                || localKey.Contains("aether") || HasWordToken(localRaw, "teal") || localKey.Contains("turquoise")
                || localKey.Contains("cerulean") || localKey.Contains("ion light") || localKey.Contains("star opal")
                || localKey.Contains("white fire"))
            {
                bool isBio = localKey.Contains("organic") || localKey.Contains("bio") || rootKey.Contains("organic");
                Color baseCol = isBio ? new Color(0.20f, 0.96f, 0.68f) : new Color(0.16f, 0.90f, 1.00f);
                Color emCol = isBio ? new Color(0.10f, 0.78f, 0.48f) : new Color(0.08f, 0.68f, 0.86f);
                return GetOrCreatePbrMaterial(
                    isBio ? "Tech_BioCrystal" : "Tech_TechnoCrystal",
                    "mat_crystal_energy",
                    baseCol,
                    metallic: 0.20f,
                    smoothness: 0.92f,
                    bumpScale: 1.15f,
                    tiling: new Vector2(1.2f, 1.2f),
                    emissionColor: emCol);
            }

            // --- NÍVEL 2: SUPERFÍCIES ARQUITETÔNICAS EXATAS DO SUB-MESH ---
            // 2.1 Árvores
            bool isNonFoliageGreen = HasAnyWordToken(
                localRaw,
                "armor", "armour", "suit", "cape", "cloth", "fabric", "pants", "shirt",
                "boot", "boots", "glove", "gloves", "helm", "helmet", "ring", "rings",
                "gem", "gems", "emerald", "crystal", "neon", "glow", "led", "glass",
                "metal", "steel", "gold", "screen", "panel", "hud", "ui");
            if (localKey.Contains("foliage") || localKey.Contains("needle") || localKey.Contains("canopy")
                || localKey.Contains("leaf") || localKey.Contains("moss")
                || (HasWordToken(localRaw, "green") && !isNonFoliageGreen))
            {
                return GetOrCreatePbrMaterial(
                    "Tree_LushNeedles",
                    "mat_tree_needles",
                    new Color(0.58f, 0.88f, 0.56f),
                    metallic: 0.0f,
                    smoothness: 0.24f,
                    bumpScale: 1.15f,
                    tiling: new Vector2(1.8f, 1.8f));
            }
            if (localKey.Contains("bark") || localKey.Contains("trunk"))
            {
                return GetOrCreatePbrMaterial(
                    "Tree_PineBark",
                    "mat_tree_bark",
                    new Color(0.86f, 0.72f, 0.60f),
                    metallic: 0.0f,
                    smoothness: 0.18f,
                    bumpScale: 1.35f,
                    tiling: new Vector2(1.4f, 1.4f));
            }

            // 2.2 Pisos / Asfalto / Pads de Pouso Cyberpunk
            if (localKey.Contains("asphalt") || localKey.Contains("floor"))
            {
                return GetOrCreatePbrMaterial(
                    "Arch_CyberAsphalt",
                    "ground_asphalt",
                    new Color(0.48f, 0.52f, 0.60f),
                    metallic: 0.18f,
                    smoothness: 0.28f,
                    bumpScale: 0.95f,
                    tiling: new Vector2(1.2f, 1.2f));
            }
            if (localKey.Contains("landingpad") || localKey.Contains("pad"))
            {
                return GetOrCreatePbrMaterial(
                    "Arch_LandingPadSteel",
                    "mat_concrete",
                    new Color(0.54f, 0.60f, 0.68f),
                    metallic: 0.45f,
                    smoothness: 0.48f,
                    bumpScale: 0.85f,
                    tiling: new Vector2(1.4f, 1.4f));
            }

            // 2.3 Telhado Metálico & Escotilha do Hangar (NUNCA cai em telhado de cobre!)
            if (localKey.Contains("metalroof") || localKey.Contains("hatch"))
            {
                return GetOrCreatePbrMaterial(
                    "Arch_TitaniumRoof",
                    "mat_gunmetal_steel",
                    new Color(0.38f, 0.44f, 0.54f),
                    metallic: 0.86f,
                    smoothness: 0.72f,
                    bumpScale: 0.95f,
                    tiling: new Vector2(1.5f, 1.5f));
            }
            if (localKey.Contains("armorwall") || localKey.Contains("cyberhull"))
            {
                return GetOrCreatePbrMaterial(
                    "Arch_CyberSlateArmor",
                    "mat_slate_armor",
                    new Color(0.56f, 0.64f, 0.76f),
                    metallic: 0.74f,
                    smoothness: 0.64f,
                    bumpScale: 1.05f,
                    tiling: new Vector2(1.4f, 1.4f));
            }
            if (localKey.Contains("scrap"))
            {
                return GetOrCreatePbrMaterial(
                    "Arch_ScrapSteel",
                    "mat_basalt_ore",
                    new Color(0.58f, 0.50f, 0.44f),
                    metallic: 0.60f,
                    smoothness: 0.32f,
                    bumpScale: 1.25f,
                    tiling: new Vector2(1.6f, 1.6f));
            }

            // 2.4 Ouro Solar / Anéis / Pistões / Minério Dourado
            bool isGemOrEnergyRing = HasAnyWordToken(
                localRaw,
                "emerald", "ruby", "sapphire", "amethyst", "opal", "jade", "diamond",
                "gem", "gems", "topaz", "quartz", "crystal", "bio", "energy", "holo");
            if (localKey.Contains("gold") || localKey.Contains("brass")
                || (HasAnyWordToken(localRaw, "ring", "rings") && !isGemOrEnergyRing)
                || localKey.Contains("piston") || localKey.Contains("ribs") || localKey.Contains("wreckagearmor")
                || localKey.Contains("ingot") || localKey.Contains("metals_vein")
                || localKey.Contains("electrum") || localKey.Contains("champagne") || localKey.Contains("sun script"))
            {
                return GetOrCreatePbrMaterial(
                    "Arch_SolarGold",
                    "mat_gunmetal_steel",
                    new Color(0.98f, 0.78f, 0.28f),
                    metallic: 0.92f,
                    smoothness: 0.82f,
                    bumpScale: 0.75f,
                    tiling: new Vector2(1.6f, 1.6f),
                    emissionColor: new Color(0.14f, 0.09f, 0.01f));
            }

            // 2.5 Vidro Blindado Safira
            if (localKey.Contains("glass") || localKey.Contains("visor") || localKey.Contains("cockpit")
                || localKey.Contains("skylight") || localKey.Contains("canopy_glass")
                || localKey.Contains("sapphire") || localKey.Contains("iolite") || localKey.Contains("lapis") || localKey.Contains("indigo"))
            {
                return GetOrCreatePbrMaterial(
                    "Arch_SapphireGlass",
                    "mat_crystal_energy",
                    new Color(0.10f, 0.42f, 0.78f),
                    metallic: 0.30f,
                    smoothness: 0.96f,
                    bumpScale: 0.35f,
                    tiling: new Vector2(1.0f, 1.0f),
                    emissionColor: new Color(0.04f, 0.22f, 0.42f));
            }

            // 2.6 Telhado de Cobre (somente construções rurais/coloniais, não hangar cyberpunk)
            if (localKey.Contains("roof") || localKey.Contains("copper") || localKey.Contains("chestnut"))
            {
                return GetOrCreatePbrMaterial(
                    "Arch_CopperRoof",
                    "mat_copper_roof",
                    new Color(0.94f, 0.76f, 0.62f),
                    metallic: 0.62f,
                    smoothness: 0.58f,
                    bumpScale: 1.20f,
                    tiling: new Vector2(1.5f, 1.5f));
            }

            // 2.7 Madeira de Cedro
            if (localKey.Contains("wood") || localKey.Contains("cedar") || localKey.Contains("timber")
                || localKey.Contains("beam") || localKey.Contains("plank") || localKey.Contains("crane"))
            {
                return GetOrCreatePbrMaterial(
                    "Arch_CedarWood",
                    "mat_wood_cedar",
                    new Color(0.92f, 0.76f, 0.58f),
                    metallic: 0.04f,
                    smoothness: 0.34f,
                    bumpScale: 1.15f,
                    tiling: new Vector2(1.4f, 1.4f));
            }

            // 2.8 Rocha Basáltica / Montanha / Minério
            if (localKey.Contains("rock") || localKey.Contains("mountain") || localKey.Contains("boulder")
                || localKey.Contains("basalt") || localKey.Contains("ore") || localKey.Contains("pile")
                || localKey.Contains("stone") || localKey.Contains("foundation"))
            {
                return GetOrCreatePbrMaterial(
                    "Env_BasaltOreRock",
                    "mat_basalt_ore",
                    new Color(0.76f, 0.80f, 0.86f),
                    metallic: 0.16f,
                    smoothness: 0.36f,
                    bumpScale: 1.40f,
                    tiling: new Vector2(1.25f, 1.25f));
            }

            // 2.9 Aço Gunmetal / Braços Mecânicos / Trilhos / Chassi Escuro
            if (localKey.Contains("obsidian") || localKey.Contains("gunmetal") || localKey.Contains("dark")
                || localKey.Contains("steel") || localKey.Contains("slate") || localKey.Contains("deck")
                || localKey.Contains("frame") || HasAnyWordToken(localRaw, "rail", "rails") || HasAnyWordToken(localRaw, "cart", "carts")
                || localKey.Contains("wheel") || HasAnyWordToken(localRaw, "leg", "legs") || localKey.Contains("exhaust")
                || localKey.Contains("nacelle") || localKey.Contains("mech")
                || localKey.Contains("onyx") || localKey.Contains("spinel") || localKey.Contains("zirconium")
                || localKey.Contains("graphite") || localKey.Contains("hematite") || localKey.Contains("shadow plane"))
            {
                return GetOrCreatePbrMaterial(
                    "Arch_GunmetalObsidian",
                    "mat_gunmetal_steel",
                    new Color(0.46f, 0.52f, 0.62f),
                    metallic: 0.80f,
                    smoothness: 0.64f,
                    bumpScale: 1.10f,
                    tiling: new Vector2(1.5f, 1.5f));
            }

            // --- NÍVEL 3: FALLBACK PADRONIZADO POR TIPO DE CONSTRUÇÃO ---
            if (rootKey.Contains("hangar_building"))
            {
                return GetOrCreatePbrMaterial(
                    "Arch_CyberSlateArmor",
                    "mat_slate_armor",
                    new Color(0.56f, 0.64f, 0.76f),
                    metallic: 0.74f,
                    smoothness: 0.64f,
                    bumpScale: 1.05f,
                    tiling: new Vector2(1.4f, 1.4f));
            }

            bool isMetalHullContext = HasAnyWordToken(
                rootRaw,
                "hull", "ship", "titanium", "titanio", "hangar", "station",
                "base", "citadel", "crucible", "pad", "mine", "tower");
            if (isMetalHullContext)
            {
                return GetOrCreatePbrMaterial(
                    "Arch_PearlTitaniumHull",
                    "mat_titanium_hull",
                    new Color(0.86f, 0.91f, 0.97f),
                    metallic: 0.68f,
                    smoothness: 0.72f,
                    bumpScale: 1.05f,
                    tiling: new Vector2(1.4f, 1.4f));
            }

            return GetOrCreatePbrMaterial(
                "Arch_SatinCompositeFallback",
                "mat_titanium_hull",
                new Color(0.82f, 0.85f, 0.89f),
                metallic: 0.30f,
                smoothness: 0.44f,
                bumpScale: 0.95f,
                tiling: new Vector2(1.4f, 1.4f));
        }
    }
}
