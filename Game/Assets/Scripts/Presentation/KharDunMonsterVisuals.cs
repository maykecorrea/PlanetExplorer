using System;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Aplica as texturas já existentes de Resources/Textures/KharDun/{asset}_albedo|_normal em monstros de Khar-Dûn cujo FBX
    /// veio sem textura resolvida (evita inimigos brancos). Só atua em renderers SEM textura — não troca material texturizado.
    /// (Movido de ParallelCombatArenaController ao remover a Arena Paralela — 27/11/2026.)
    /// </summary>
    public static class KharDunMonsterVisuals
    {
        public static void ApplyKharDunMonsterTexturesIfUntextured(GameObject go, string resourcePath)
        {
            if (go == null || string.IsNullOrEmpty(resourcePath)) return;
            if (resourcePath.IndexOf("Models/KharDun/", StringComparison.OrdinalIgnoreCase) < 0) return;

            int slash = resourcePath.LastIndexOf('/');
            string assetKey = slash >= 0 ? resourcePath.Substring(slash + 1) : resourcePath;
            if (string.IsNullOrEmpty(assetKey)) return;

            // 1) Se já existe material PBR AAA dedicado em Resources/Materials/KharDun/ com textura, usa direto!
            // Preferir Prop_{assetKey} se tiver _MetallicGlossMap; senão preferir Mat_{assetKey} se tiver PBR completo.
            Material propMat = Resources.Load<Material>($"Materials/KharDun/Prop_{assetKey}");
            Material dedicatedMat = Resources.Load<Material>($"Materials/KharDun/Mat_{assetKey}");
            Material mat = null;
            if (HasBaseTexture(propMat) && HasMetallicGlossMap(propMat))
                mat = propMat;
            else if (HasBaseTexture(dedicatedMat) && HasMetallicGlossMap(dedicatedMat))
                mat = dedicatedMat;
            else if (HasBaseTexture(propMat))
                mat = propMat;
            else if (HasBaseTexture(dedicatedMat))
                mat = dedicatedMat;
            bool prebuiltHasTex = mat != null;

            if (!prebuiltHasTex)
            {
                var alb = Resources.Load<Texture2D>($"Textures/KharDun/{assetKey}_albedo");
                var nrm = Resources.Load<Texture2D>($"Textures/KharDun/{assetKey}_normal");
                var ms = Resources.Load<Texture2D>($"Textures/KharDun/{assetKey}_metallic_smoothness");
                var occ = Resources.Load<Texture2D>($"Textures/KharDun/{assetKey}_occlusion");
                var emi = Resources.Load<Texture2D>($"Textures/KharDun/{assetKey}_emissive");
                if (alb == null && nrm == null) return;

                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (urpLit == null) return;

                bool isStoneGeneral = assetKey.IndexOf("colosso_pedra", StringComparison.OrdinalIgnoreCase) >= 0;
                mat = new Material(urpLit) { name = $"Mat_ArenaEnemy_{assetKey}" };
                mat.enableInstancing = true;
                ForceOpaqueNoDither(mat);
                if (alb != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
                if (alb != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", alb);
                if (nrm != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", nrm);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.15f);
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
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", isStoneGeneral ? 0.14f : 0.28f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", isStoneGeneral ? 0.36f : 0.48f);
                }
                if (occ != null && mat.HasProperty("_OcclusionMap"))
                {
                    mat.SetTexture("_OcclusionMap", occ);
                    if (mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", 0.85f);
                }
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

                if (emi != null && mat.HasProperty("_EmissionColor"))
                {
                    bool isCosmicEye = assetKey.IndexOf("olho_cosmico", StringComparison.OrdinalIgnoreCase) >= 0;
                    float emiBoost = isCosmicEye ? 2.35f : 1.85f;
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", emi);
                    mat.SetColor("_EmissionColor", new Color(emiBoost, emiBoost, emiBoost, 1f));
                }
                else if (isStoneGeneral && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    if (alb != null && mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", alb);
                    mat.SetColor("_EmissionColor", new Color(1.0f, 0.28f, 0.22f) * 0.65f);
                }
            }
            else if (IsOpaqueMonsterSlot(null, mat))
            {
                SanitizeOpaqueMonsterSlot(mat);
            }

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var sharedArr = r.sharedMaterials;
                if (sharedArr == null || sharedArr.Length == 0)
                {
                    r.sharedMaterial = mat;
                }
                else
                {
                    bool changed = false;
                    for (int m = 0; m < sharedArr.Length; m++)
                    {
                        var slotMat = sharedArr[m];
                        // Preserva sub-materiais dedicados de lava/brasa (ex.: Magma Vent 1/2 da Besta da Crosta) com emissão HDR!
                        if (slotMat != null && sharedArr.Length > 1
                            && slotMat.name.IndexOf("magma vent", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            if (slotMat.HasProperty("_EmissionColor"))
                            {
                                var glowing = new Material(slotMat);
                                Color baseC = glowing.HasProperty("_BaseColor") ? glowing.GetColor("_BaseColor")
                                    : (glowing.HasProperty("_Color") ? glowing.GetColor("_Color") : new Color(1f, 0.38f, 0.08f));
                                glowing.EnableKeyword("_EMISSION");
                                glowing.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                                glowing.SetColor("_EmissionColor", baseC * 3.2f);
                                sharedArr[m] = glowing;
                                changed = true;
                            }
                            continue;
                        }
                        if (!HasBaseTexture(slotMat))
                        {
                            sharedArr[m] = mat;
                            changed = true;
                        }
                        else if (IsOpaqueMonsterSlot(r, slotMat))
                        {
                            SanitizeOpaqueMonsterSlot(slotMat);
                        }
                    }
                    if (changed)
                        r.sharedMaterials = sharedArr;
                }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        private static bool HasBaseTexture(Material m) => m != null &&
            ((m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) ||
             (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null));

        private static bool HasMetallicGlossMap(Material m) => m != null &&
            m.HasProperty("_MetallicGlossMap") && m.GetTexture("_MetallicGlossMap") != null;

        private static void ForceOpaqueNoDither(Material m)
        {
            if (m == null) return;
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 0f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 0f);
            if (m.HasProperty("_AlphaToMask")) m.SetFloat("_AlphaToMask", 0f);
            m.renderQueue = -1;
            m.SetOverrideTag("RenderType", "Opaque");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("LOD_FADE_CROSSFADE");
        }

        private static bool IsOpaqueMonsterSlot(Renderer r, Material slotMat)
        {
            if (slotMat == null) return false;
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) return false;
            string n = slotMat.name ?? string.Empty;
            if (n.IndexOf("magma vent", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("rimshell", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("herorim", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("vfx", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("flame", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("smoke", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("spark", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
            if (slotMat.shader != null && slotMat.shader.name.IndexOf("Particle", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
            if (slotMat.HasProperty("_Surface") && slotMat.GetFloat("_Surface") > 0.5f) return false;
            if (slotMat.renderQueue >= 2900) return false;
            return true;
        }

        private static void SanitizeOpaqueMonsterSlot(Material m)
        {
            if (m == null) return;
            if (m.IsKeywordEnabled("LOD_FADE_CROSSFADE")) m.DisableKeyword("LOD_FADE_CROSSFADE");
            if (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") != 0f) m.SetFloat("_AlphaClip", 0f);
            if (m.HasProperty("_AlphaToMask") && m.GetFloat("_AlphaToMask") != 0f) m.SetFloat("_AlphaToMask", 0f);
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") != 0f) m.SetFloat("_Surface", 0f);
            if (m.IsKeywordEnabled("_ALPHATEST_ON")) m.DisableKeyword("_ALPHATEST_ON");
        }
    }
}
