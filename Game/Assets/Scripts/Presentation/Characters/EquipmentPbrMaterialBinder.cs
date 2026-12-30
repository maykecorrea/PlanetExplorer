using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Characters;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Characters
{
    /// <summary>
    /// Vinculador central e cacheado de materiais URP Lit PBR (Albedo 1K + Normal 1K + Emissive 1K)
    /// para TODOS os equipamentos 3D (Armaduras, Capacetes/Coroas, Luvas, Calças, Botas) e itens no mundo.
    ///
    /// Usado por:
    /// - <see cref="ModularAvatarEquipmentAssembler"/> (peças 3D vestidas nos 14 Avatares M01..F07)
    /// - <see cref="PlanetDiscover.Presentation.WorldLootDrop3D"/> (drops 3D físicos no chão)
    /// - <see cref="PlanetDiscover.Presentation.UI.Item3DInspectionStage"/> (vitrine 3D na UI)
    ///
    /// Garantias:
    /// - Remove automaticamente sufixos de gênero (<c>_M</c> / <c>_F</c>) ao resolver texturas em
    ///   <c>Textures/Equipment/&lt;key&gt;_{albedo,normal,emissive}</c>, <c>Textures/Items/</c> e <c>Textures/Weapons/</c>.
    /// - Aplica calibração PBR AAA de armadura de guerra forjada via <see cref="ArmorPbrProfileCatalog"/>,
    ///   diferenciando placas metálicas (<c>*_ArmorPlate</c>), segunda pele tática fosca (<c>*_UnderSuit</c>)
    ///   e bordas chanfradas de aço/titânio (<c>*_ArmorTrim</c>) para acabar com o aspecto de "papelão opaco".
    /// - Preserva materiais multi-slot nativos (ex.: <c>elm_t3_diadema_astral</c> com 9 materiais PBR embutidos)
    ///   quando não existe textura externa para aquele asset — nunca sobrescreve arte válida por cinza/branco!
    /// - Cache estático compartilhado para ZERO vazamento de Material em trocas repetidas de equipamento ou drops.
    /// </summary>
    public static class EquipmentPbrMaterialBinder
    {
        private static readonly Dictionary<string, Material> MaterialCache =
            new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        public static void ClearCache()
        {
            MaterialCache.Clear();
        }

        /// <summary>
        /// Extrai a chave limpa do asset sem pastas, extensão ou sufixo de gênero (<c>_M</c>/<c>_F</c>).
        /// </summary>
        public static string ExtractBaseAssetKey(string resourcePathOrKey)
        {
            if (string.IsNullOrWhiteSpace(resourcePathOrKey)) return string.Empty;
            string s = resourcePathOrKey.Trim().Replace("\\", "/");
            int slash = s.LastIndexOf('/');
            if (slash >= 0 && slash + 1 < s.Length)
                s = s.Substring(slash + 1);
            if (s.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)
                || s.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)
                || s.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                int dot = s.LastIndexOf('.');
                if (dot > 0) s = s.Substring(0, dot);
            }
            if ((s.EndsWith("_M", StringComparison.OrdinalIgnoreCase)
                || s.EndsWith("_F", StringComparison.OrdinalIgnoreCase))
                && s.Length > 2)
            {
                s = s.Substring(0, s.Length - 2);
            }
            return s.Trim();
        }

        /// <summary>
        /// Resolve o atlas oficial de texturas dos Pets (<c>Textures/Pets/*_atlas</c>) a partir do
        /// <see cref="PetCompanionController.Roster"/> ou convenção de nome (<c>pet_&lt;id&gt;</c> / <c>&lt;id&gt;</c>),
        /// retornando também os valores corretos de Metallic e Smoothness (cães foscos vs. rover/nave metálicos).
        /// </summary>
        public static bool TryResolvePetAtlas(
            string resourcePathOrKey,
            out Texture2D atlas,
            out float metallic,
            out float smoothness)
        {
            atlas = null;
            metallic = 0.0f;
            smoothness = 0.24f;

            string key = ExtractBaseAssetKey(resourcePathOrKey);
            if (string.IsNullOrEmpty(key)) return false;

            string shortKey = key.StartsWith("pet_", StringComparison.OrdinalIgnoreCase) && key.Length > 4
                ? key.Substring(4)
                : key;

            var roster = PetCompanionController.Roster;
            if (roster != null)
            {
                for (int i = 0; i < roster.Length; i++)
                {
                    var pet = roster[i];
                    if (pet == null) continue;
                    string modelKey = ExtractBaseAssetKey(pet.ModelResourcePath);
                    if (string.Equals(pet.Id, shortKey, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(pet.Id, key, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(modelKey, key, StringComparison.OrdinalIgnoreCase))
                    {
                        atlas = Resources.Load<Texture2D>(pet.AtlasResourcePath);
                        if (atlas != null)
                        {
                            metallic = pet.Metallic;
                            smoothness = pet.Smoothness;
                            return true;
                        }
                    }
                }
            }

            bool looksLikePet = key.StartsWith("pet_", StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(resourcePathOrKey)
                    && resourcePathOrKey.IndexOf("Pets/", StringComparison.OrdinalIgnoreCase) >= 0);

            if (!looksLikePet) return false;

            atlas = LoadFirstTexture(
                $"Textures/Pets/{shortKey}_atlas",
                $"Textures/Pets/{key}_atlas",
                $"Textures/Pets/{shortKey}_albedo",
                $"Textures/Pets/{key}_albedo");

            if (atlas == null) return false;

            bool isMechanical = shortKey.IndexOf("rover", StringComparison.OrdinalIgnoreCase) >= 0
                || shortKey.IndexOf("space", StringComparison.OrdinalIgnoreCase) >= 0
                || shortKey.IndexOf("ship", StringComparison.OrdinalIgnoreCase) >= 0
                || shortKey.IndexOf("bot", StringComparison.OrdinalIgnoreCase) >= 0
                || shortKey.IndexOf("drone", StringComparison.OrdinalIgnoreCase) >= 0;
            metallic = isMechanical ? 0.42f : 0.0f;
            smoothness = isMechanical ? 0.60f : 0.22f;
            return true;
        }

        /// <summary>
        /// Obtém (ou cria e cacheia) o material URP Lit PBR completo para um asset em
        /// <c>Textures/{Pets,Currency,Equipment,Items,Weapons}/&lt;key&gt;_{atlas,albedo,normal,metallic,emissive}</c>,
        /// aplicando o perfil de superfície forjado (<paramref name="subRole"/>) para armaduras.
        /// Retorna <c>null</c> se não existir textura externa para o asset.
        /// </summary>
        public static Material TryGetSharedPbrMaterial(
            string resourcePathOrKey,
            float emissionIntensity = 1.45f,
            ArmorSurfaceSubRole subRole = ArmorSurfaceSubRole.ArmorPlate,
            bool doubleSided = false)
        {
            string key = ExtractBaseAssetKey(resourcePathOrKey);
            if (string.IsNullOrEmpty(key)) return null;

            if (TryResolvePetAtlas(resourcePathOrKey, out Texture2D petAtlas, out float petMetallic, out float petSmoothness))
            {
                return GetOrCreateCachedMaterial(
                    "pet_" + key,
                    petAtlas,
                    normal: null,
                    metallic: null,
                    emissive: null,
                    emissionIntensity: 0f,
                    defaultMetallic: petMetallic,
                    defaultSmoothness: petSmoothness,
                    bumpScale: 1.0f,
                    baseTint: Color.white,
                    doubleSided: doubleSided);
            }

            if (subRole == ArmorSurfaceSubRole.ArmorTrim && ArmorPbrProfileCatalog.IsWearableEquipmentKey(key))
            {
                var trimProf = ArmorPbrProfileCatalog.ResolveProfile(key, ArmorSurfaceSubRole.ArmorTrim, 0f);
                return GetOrCreateCachedMaterial(
                    key + "_trim",
                    albedo: null,
                    normal: null,
                    metallic: null,
                    emissive: null,
                    emissionIntensity: 0f,
                    defaultMetallic: trimProf.Metallic,
                    defaultSmoothness: trimProf.Smoothness,
                    bumpScale: trimProf.BumpScale,
                    baseTint: new Color(trimProf.TintR, trimProf.TintG, trimProf.TintB, 1f),
                    doubleSided: doubleSided);
            }

            Texture2D albedo = LoadFirstTexture(
                $"Textures/Pets/PBR/{key}_albedo",
                $"Textures/Currency/{key}_albedo",
                $"Textures/Equipment/{key}_albedo",
                $"Textures/Items/{key}_albedo",
                $"Textures/Items/{key}_diffuse",
                $"Textures/Weapons/{key}_albedo",
                $"Textures/Weapons/{key}_texture_diffuse");

            if (albedo == null) return null;

            Texture2D normal = LoadFirstTexture(
                $"Textures/Pets/PBR/{key}_normal",
                $"Textures/Currency/{key}_normal",
                $"Textures/Equipment/{key}_normal",
                $"Textures/Items/{key}_normal",
                $"Textures/Weapons/{key}_normal",
                $"Textures/Weapons/{key}_texture_normal");

            Texture2D metallic = LoadFirstTexture(
                $"Textures/Pets/PBR/{key}_metallic",
                $"Textures/Currency/{key}_metallic",
                $"Textures/Equipment/{key}_metallic",
                $"Textures/Items/{key}_metallic",
                $"Textures/Weapons/{key}_metallic");

            Texture2D emissive = LoadFirstTexture(
                $"Textures/Pets/PBR/{key}_emissive",
                $"Textures/Currency/{key}_emissive",
                $"Textures/Equipment/{key}_emissive",
                $"Textures/Items/{key}_emissive",
                $"Textures/Weapons/{key}_emissive");

            bool isWearable = ArmorPbrProfileCatalog.IsWearableEquipmentKey(key);
            if (isWearable)
            {
                var prof = ArmorPbrProfileCatalog.ResolveProfile(key, subRole, emissionIntensity);
                string roleTag = subRole == ArmorSurfaceSubRole.UnderSuit ? "_suit" : "_plate";
                return GetOrCreateCachedMaterial(
                    key + roleTag,
                    albedo,
                    normal,
                    metallic,
                    emissive,
                    prof.EmissionIntensity,
                    defaultMetallic: prof.Metallic,
                    defaultSmoothness: prof.Smoothness,
                    bumpScale: prof.BumpScale,
                    baseTint: new Color(prof.TintR, prof.TintG, prof.TintB, 1f),
                    doubleSided: doubleSided);
            }

            return GetOrCreateCachedMaterial(
                key,
                albedo,
                normal,
                metallic,
                emissive,
                emissionIntensity,
                defaultMetallic: 0.48f,
                defaultSmoothness: 0.58f,
                bumpScale: 1.08f,
                baseTint: Color.white,
                doubleSided: doubleSided);
        }

        /// <summary>
        /// Tenta localizar e aplicar texturas PBR externas (<c>albedo</c>/<c>normal</c>/<c>metallic</c>/<c>emissive</c>) em todos os
        /// <see cref="Renderer"/> de <paramref name="root"/>, preservando a separação multi-slot
        /// (<c>*_ArmorPlate</c>, <c>*_UnderSuit</c>, <c>*_ArmorTrim</c>) para aspecto metálico forjado AAA.
        /// Retorna <c>true</c> quando aplicou PBR externo OU quando o modelo já possui materiais URP válidos preservados;
        /// retorna <c>false</c> apenas quando o modelo está com material ausente/quebrado e precisa de fallback genérico.
        /// </summary>
        public static bool ApplyExternalPbrOrPreserveNative(
            GameObject root,
            string resourcePathOrKey,
            bool disableShadows = false,
            float emissionIntensity = 1.45f,
            bool doubleSided = false,
            bool forceUpdateWhenOffscreen = true)
        {
            if (root == null) return false;

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return false;

            Material plateMat = TryGetSharedPbrMaterial(resourcePathOrKey, emissionIntensity, ArmorSurfaceSubRole.ArmorPlate, doubleSided);
            if (plateMat != null)
            {
                Material suitMat = null;
                Material trimMat = null;

                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                    if (disableShadows)
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                    }
                    if (forceUpdateWhenOffscreen && r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                    var existing = r.sharedMaterials;
                    if (existing == null || existing.Length <= 1)
                    {
                        var singleRole = existing != null && existing.Length == 1 && existing[0] != null
                            ? ArmorPbrProfileCatalog.ResolveSurfaceRole(existing[0].name)
                            : ArmorSurfaceSubRole.ArmorPlate;
                        r.sharedMaterial = ResolveRoleMaterial(resourcePathOrKey, emissionIntensity, singleRole, doubleSided, plateMat, ref suitMat, ref trimMat);
                    }
                    else
                    {
                        var mats = new Material[existing.Length];
                        for (int m = 0; m < mats.Length; m++)
                        {
                            var role = existing[m] != null
                                ? ArmorPbrProfileCatalog.ResolveSurfaceRole(existing[m].name)
                                : ArmorSurfaceSubRole.ArmorPlate;
                            mats[m] = ResolveRoleMaterial(resourcePathOrKey, emissionIntensity, role, doubleSided, plateMat, ref suitMat, ref trimMat);
                        }
                        r.sharedMaterials = mats;
                    }
                }
                return true;
            }

            // Sem textura externa (ex.: modelos CAD multi-material como elm_t3_diadema_astral):
            // preserva todos os materiais URP/Standard válidos intactos e só sinaliza fallback se houver shader quebrado!
            bool anyBroken = false;
            int validNamedCount = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                if (disableShadows)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                if (forceUpdateWhenOffscreen && r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    anyBroken = true;
                    continue;
                }
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || mat.shader == null
                        || mat.shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        anyBroken = true;
                    }
                    else if (!string.Equals(mat.name, "No Name", StringComparison.OrdinalIgnoreCase)
                          && !string.Equals(mat.name, "Default-Material", StringComparison.OrdinalIgnoreCase))
                    {
                        validNamedCount++;
                    }
                }
            }

            return !anyBroken && validNamedCount > 0;
        }

        private static Material ResolveRoleMaterial(
            string resourcePathOrKey,
            float emissionIntensity,
            ArmorSurfaceSubRole role,
            bool doubleSided,
            Material plateMat,
            ref Material suitMat,
            ref Material trimMat)
        {
            if (role == ArmorSurfaceSubRole.UnderSuit)
            {
                suitMat ??= TryGetSharedPbrMaterial(resourcePathOrKey, emissionIntensity, ArmorSurfaceSubRole.UnderSuit, doubleSided) ?? plateMat;
                return suitMat;
            }
            if (role == ArmorSurfaceSubRole.ArmorTrim)
            {
                trimMat ??= TryGetSharedPbrMaterial(resourcePathOrKey, 0f, ArmorSurfaceSubRole.ArmorTrim, doubleSided) ?? plateMat;
                return trimMat;
            }
            return plateMat;
        }

        private static Material GetOrCreateCachedMaterial(
            string key,
            Texture2D albedo,
            Texture2D normal,
            Texture2D metallic,
            Texture2D emissive,
            float emissionIntensity,
            float defaultMetallic,
            float defaultSmoothness,
            float bumpScale,
            Color baseTint,
            bool doubleSided = false)
        {
            string cullTag = doubleSided ? "cull0" : "cull2";
            string cacheKey = $"{key}|{emissionIntensity:F2}|{defaultMetallic:F2}|{defaultSmoothness:F2}|{bumpScale:F2}|{baseTint.r:F2}{baseTint.g:F2}{baseTint.b:F2}|{cullTag}";
            if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Resources.Load<Material>("HD2D_LitTemplate")?.shader
                ?? Shader.Find("Standard");
            if (shader == null) return null;
            var mat = new Material(shader) { name = "Mat_EquipPBR_" + key, enableInstancing = true };

            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseTint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseTint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", doubleSided ? 0f : 2f);
            if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 1.0f);
            if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 1.0f);

            if (metallic != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", metallic);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
                float mapSmoothness = IsSpecularMetalWeaponOrGoldKey(key) ? 0.88f : 0.72f;
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", mapSmoothness);
            }
            else
            {
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", defaultMetallic);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", defaultSmoothness);
            }

            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (mat.HasProperty("_OcclusionStrength"))
            {
                mat.SetFloat("_OcclusionStrength", 0.90f);
            }

            if (emissive != null && emissionIntensity > 0.01f && mat.HasProperty("_EmissionMap"))
            {
                mat.SetTexture("_EmissionMap", emissive);
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", new Color(emissionIntensity, emissionIntensity, emissionIntensity, 1f));
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", null);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
            }

            MaterialCache[cacheKey] = mat;
            return mat;
        }

        private static bool IsSpecularMetalWeaponOrGoldKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            string low = key.ToLowerInvariant();
            // Mantém pets e malhas internas (UnderSuit) sob o limite fosco/acetinado.
            if (low.StartsWith("pet_", StringComparison.Ordinal)
                || low.EndsWith("_suit", StringComparison.Ordinal)
                || low.Contains("undersuit"))
                return false;

            if (low.StartsWith("w1m_", StringComparison.Ordinal)
                || low.StartsWith("w2m_", StringComparison.Ordinal)
                || low.StartsWith("wpn_", StringComparison.Ordinal)
                || low.StartsWith("weapon_", StringComparison.Ordinal)
                || low.Contains("sob_coin"))
                return true;

            string[] tokens = low.Split(new[] { '_', '-', ' ', '/', '\\', '.' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                switch (tokens[i])
                {
                    case "sword":
                    case "espada":
                    case "blade":
                    case "lamina":
                    case "katana":
                    case "sabre":
                    case "axe":
                    case "machado":
                    case "lance":
                    case "lanca":
                    case "spear":
                    case "dagger":
                    case "adaga":
                    case "mace":
                    case "maca":
                    case "hammer":
                    case "martelo":
                    case "halberd":
                    case "alabarda":
                    case "escudo":
                    case "shield":
                    case "egide":
                    case "aegis":
                    case "gold":
                    case "ouro":
                        return true;
                }
            }
            return false;
        }

        private static Texture2D LoadFirstTexture(params string[] paths)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                if (string.IsNullOrEmpty(paths[i])) continue;
                var tex = Resources.Load<Texture2D>(paths[i]);
                if (tex != null) return tex;
            }
            return null;
        }
    }
}
