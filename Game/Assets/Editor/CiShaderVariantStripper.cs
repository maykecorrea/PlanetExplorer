using System;
using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Remove exclusivamente shaders e variantes comprovadamente sem uso em todas as 13 cenas do Planet Discover
    /// (zero lightmaps baked/mixed, zero XR/VR, zero Probe Volumes/APV, zero DOTS/BRG, zero DBuffer/DecalProjector,
    /// zero FogMode.Exponential, zero ScreenSpaceShadows renderer feature), reduzindo o tempo e pico de RAM de
    /// compilação do UnityShaderCompiler em builds Windows/Linux sem qualquer perda visual.
    /// Mantém 100% intactos: _NORMALMAP, _METALLICSPECGLOSSMAP, _EMISSION, sombras principais/adicionais,
    /// _SHADOWS_SOFT, _SCREEN_SPACE_OCCLUSION, _CLUSTER_LIGHT_LOOP, _LIGHT_COOKIES, _LIGHT_LAYERS,
    /// _REFLECTION_PROBE_*, FOG_LINEAR, FOG_EXP2 e GPU Instancing.
    /// </summary>
    public sealed class CiShaderVariantStripper : IPreprocessShaders, IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private static readonly string[] UnusedShaderPrefixes =
        {
            "Hidden/Universal Render Pipeline/XR/",
            "Hidden/Universal Render Pipeline/XRInsetOccluder",
        };

        private static readonly HashSet<string> UnusedKeywords = new HashSet<string>(StringComparer.Ordinal)
        {
            // Lightmaps (0 arquivos Lightmap*/LightingData* e 0 luzes baked/mixed nas 13 cenas)
            "LIGHTMAP_ON",
            "DIRLIGHTMAP_COMBINED",
            "DYNAMICLIGHTMAP_ON",
            "LIGHTMAP_SHADOW_MIXING",
            "SHADOWS_SHADOWMASK",
            "LIGHTMAP_BICUBIC_SAMPLING",

            // XR / VR estereoscópico (jogo 100% desktop não-VR)
            "STEREO_INSTANCING_ON",
            "STEREO_MULTIVIEW_ON",
            "STEREO_CUBEMAP_RENDER_ON",
            "UNITY_SINGLE_PASS_STEREO",

            // Debug de runtime / Adaptive Probe Volumes (m_LightProbeSystem = 0)
            "DEBUG_DISPLAY",
            "_DEBUG_DISPLAY",
            "PROBE_VOLUMES_L1",
            "PROBE_VOLUMES_L2",

            // DOTS / BatchRendererGroup (m_GPUResidentDrawerMode = 0)
            "DOTS_INSTANCING_ON",
            "UNITY_DOTS_INSTANCING_ENABLED",

            // Decals URP DBuffer (projeto usa meshes/shaders próprios, zero DecalProjector)
            "_DBUFFER_MRT1",
            "_DBUFFER_MRT2",
            "_DBUFFER_MRT3",
            "DBUFFER_MRT1",
            "DBUFFER_MRT2",
            "DBUFFER_MRT3",

            // FogMode.Exponential (cenas/scripts usam apenas Linear e ExponentialSquared)
            "FOG_EXP",

            // ScreenSpaceShadows (PC_Renderer possui apenas ScreenSpaceAmbientOcclusion)
            "_MAIN_LIGHT_SHADOWS_SCREEN",
        };

        private static long s_TotalIn;
        private static long s_TotalStripped;
        private static long s_StrippedShaders;

        // Roda após o stripper padrão do URP (callbackOrder = 0).
        public int callbackOrder => 1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            s_TotalIn = 0;
            s_TotalStripped = 0;
            s_StrippedShaders = 0;
        }

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (shader == null || data == null || data.Count == 0)
                return;

            string shaderName = shader.name ?? string.Empty;
            int initialCount = data.Count;
            s_TotalIn += initialCount;

            for (int p = 0; p < UnusedShaderPrefixes.Length; p++)
            {
                if (shaderName.StartsWith(UnusedShaderPrefixes[p], StringComparison.Ordinal))
                {
                    data.Clear();
                    s_TotalStripped += initialCount;
                    s_StrippedShaders++;
                    return;
                }
            }

            for (int i = data.Count - 1; i >= 0; i--)
            {
                ShaderKeyword[] keywords = data[i].shaderKeywordSet.GetShaderKeywords();
                for (int k = 0; k < keywords.Length; k++)
                {
                    string kwName = ShaderKeyword.GetKeywordName(shader, keywords[k]);
                    if (!string.IsNullOrEmpty(kwName) && UnusedKeywords.Contains(kwName))
                    {
                        data.RemoveAt(i);
                        s_TotalStripped++;
                        break;
                    }
                }
            }
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            long kept = Math.Max(0, s_TotalIn - s_TotalStripped);
            Debug.Log($"[CiShaderVariantStripper] Variantes avaliadas={s_TotalIn}, removidas={s_TotalStripped}, mantidas={kept}, shaders_xr_removidos={s_StrippedShaders}.");
        }
    }
}
