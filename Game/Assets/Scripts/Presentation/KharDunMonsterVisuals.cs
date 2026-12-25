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

            // 1) Se já existe material PBR AAA dedicado em Resources/Materials/KharDun/Prop_{assetKey}.mat com textura, usa direto!
            Material mat = Resources.Load<Material>($"Materials/KharDun/Prop_{assetKey}");
            bool prebuiltHasTex = mat != null &&
                ((mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null) ||
                 (mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != null));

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
                        bool hasTex = slotMat != null &&
                            ((slotMat.HasProperty("_BaseMap") && slotMat.GetTexture("_BaseMap") != null) ||
                             (slotMat.HasProperty("_MainTex") && slotMat.GetTexture("_MainTex") != null));
                        if (!hasTex)
                        {
                            sharedArr[m] = mat;
                            changed = true;
                        }
                    }
                    if (changed)
                        r.sharedMaterials = sharedArr;
                }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }
    }
}
