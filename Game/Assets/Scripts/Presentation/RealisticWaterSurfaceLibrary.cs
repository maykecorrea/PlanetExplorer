using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Paletas de cor padronizadas do sistema global de água realista física de Planet Discover.
    /// REGRA DE PADRONIZAÇÃO GLOBAL: todas as águas do jogo compartilham EXATAMENTE o mesmo shader,
    /// as mesmas 4 ondas de Gerstner, refração de Snell, absorção Beer-Lambert, Fresnel, SSS,
    /// cáusticas e ripples interativos — variando EXCLUSIVAMENTE a paleta de cores!
    /// </summary>
    public enum RealisticWaterPreset
    {
        RiverCrystalBlue = 0,
        OceanCrystalBlue = 1,
        VaelMoraEmeraldGreen = 2,
        OasisTeal = 3,
        CrystallineAetherCyan = 4,
        DreamAstralBlue = 5,
        DreamLucidCyan = 6,
        DreamNightmareCrimson = 7,
        CavernDampEmerald = 8
    }

    public readonly struct RealisticWaterColorPalette
    {
        public readonly Color ShallowColor;
        public readonly Color DeepColor;
        public readonly Color FoamColor;
        public readonly Color FresnelColor;
        public readonly Color CausticColor;
        public readonly Color ScatterColor;

        public RealisticWaterColorPalette(
            Color shallowColor,
            Color deepColor,
            Color foamColor,
            Color fresnelColor,
            Color causticColor,
            Color scatterColor)
        {
            ShallowColor = shallowColor;
            DeepColor = deepColor;
            FoamColor = foamColor;
            FresnelColor = fresnelColor;
            CausticColor = causticColor;
            ScatterColor = scatterColor;
        }
    }

    /// <summary>
    /// Biblioteca central de água realista física padronizada para todo o jogo (URP 17 / Unity 6 / WebGL2 / PC):
    /// - Ondas Trochoidais de Gerstner (4 ondas, GPU Gems Ch.1 / BoatAttack MIT) em GPU + amostrador CPU idêntico;
    /// - Malhas procedurais subdivididas (retangular, disco radial, poça elíptica leve de caverna e malha filtrada de rio);
    /// - Paletas puramente cromáticas por planeta/caverna/dimensão (Vael-Mora ácido esmeralda realista, Cavernas úmidas
    ///   estilo dark-fantasy AAA, Terra Nova/Planetas azul cristalino, Mundo dos Sonhos astral/lúcido/pesadelo);
    /// - Habilitação automática de DepthTexture + OpaqueTexture na câmera URP e rastreador leve de ripples dinâmicos.
    /// </summary>
    public static class RealisticWaterSurfaceLibrary
    {
        public const string UnifiedWaterShaderName = "PlanetDiscover/Environment/RealisticWater";
        public const string UnifiedWaterShaderResourcePath = "Shaders/Environment/PD_RealisticWater";
        public const string WaterNormalResourcePath = "Textures/PBR/ground_water_normal";
        public const string WaterCausticsResourcePath = "Textures/VFX/vfx_02b_caustics_fine";
        public const string WaterCausticsFallbackPath = "Textures/VFX/vfx_02_voronoi_energy";

        // ------------------------------------------------------------------ Constantes Físicas Globais Padronizadas
        // Idênticas para TODAS as águas do jogo (só as 6 cores mudam por preset!).
        public const float StandardWaveAmp = 0.24f;
        public const float StandardDepthAbsorption = 0.72f;
        public const float StandardRefractionStrength = 0.042f;
        public const float StandardFoamDepth = 0.78f;
        public const float StandardNormalStrength = 0.85f;
        public const float StandardFresnelPower = 4.2f;
        public const float StandardSpecularIntensity = 1.0f;
        public const float StandardCausticScale = 0.34f;
        public static readonly Vector4 StandardFlowDir = new Vector4(0.45f, 0.89f, 0.55f, 0f);
        public static readonly Vector4 StandardWaveSpeed = new Vector4(0.045f, 0.032f, -0.036f, 0.048f);
        public static readonly Vector4 StandardTiling = new Vector4(0.28f, 0.28f, 0f, 0f);

        // Espectro de 4 Ondas de Gerstner (DirX, DirZ, Steepness, Wavelength) — soma de steepness = 0.41 (< 1.0, sem auto-interseção)
        public static readonly Vector4 StandardWave0 = new Vector4(0.94f, 0.34f, 0.14f, 11.5f);
        public static readonly Vector4 StandardWave1 = new Vector4(0.42f, 0.91f, 0.11f, 7.4f);
        public static readonly Vector4 StandardWave2 = new Vector4(-0.78f, 0.62f, 0.09f, 4.6f);
        public static readonly Vector4 StandardWave3 = new Vector4(0.25f, -0.97f, 0.07f, 2.9f);

        private const float WaterGravity = 9.81f;
        private const float TwoPi = 6.28318530718f;

        private static readonly int PropNormalMap = Shader.PropertyToID("_NormalMap");
        private static readonly int PropCausticsTex = Shader.PropertyToID("_CausticsTex");
        private static readonly int PropShallowColor = Shader.PropertyToID("_ShallowColor");
        private static readonly int PropDeepColor = Shader.PropertyToID("_DeepColor");
        private static readonly int PropFoamColor = Shader.PropertyToID("_FoamColor");
        private static readonly int PropFresnelColor = Shader.PropertyToID("_FresnelColor");
        private static readonly int PropCausticColor = Shader.PropertyToID("_CausticColor");
        private static readonly int PropScatterColor = Shader.PropertyToID("_ScatterColor");
        private static readonly int PropDepthAbsorption = Shader.PropertyToID("_DepthAbsorption");
        private static readonly int PropRefractionStrength = Shader.PropertyToID("_RefractionStrength");
        private static readonly int PropFoamDepth = Shader.PropertyToID("_FoamDepth");
        private static readonly int PropNormalStrength = Shader.PropertyToID("_NormalStrength");
        private static readonly int PropFresnelPower = Shader.PropertyToID("_FresnelPower");
        private static readonly int PropSpecularIntensity = Shader.PropertyToID("_SpecularIntensity");
        private static readonly int PropCausticScale = Shader.PropertyToID("_CausticScale");
        private static readonly int PropFlowDir = Shader.PropertyToID("_FlowDir");
        private static readonly int PropWaveSpeed = Shader.PropertyToID("_WaveSpeed");
        private static readonly int PropTiling = Shader.PropertyToID("_Tiling");
        private static readonly int PropWaveAmp = Shader.PropertyToID("_WaveAmp");
        private static readonly int PropUseEdgeMask = Shader.PropertyToID("_UseEdgeMask");
        private static readonly int PropWave0 = Shader.PropertyToID("_Wave0");
        private static readonly int PropWave1 = Shader.PropertyToID("_Wave1");
        private static readonly int PropWave2 = Shader.PropertyToID("_Wave2");
        private static readonly int PropWave3 = Shader.PropertyToID("_Wave3");
        public static readonly int PropRipple0 = Shader.PropertyToID("_Ripple0");
        public static readonly int PropRipple1 = Shader.PropertyToID("_Ripple1");
        public static readonly int PropRipple2 = Shader.PropertyToID("_Ripple2");
        public static readonly int PropRipple3 = Shader.PropertyToID("_Ripple3");

        private static Shader _cachedShader;
        private static Texture2D _cachedNormalMap;
        private static Texture2D _cachedCausticsTex;
        private static Texture2D _cachedWetStoneTex;
        private static Texture2D _cachedDripStreakTex;

        public static Shader LoadUnifiedShader()
        {
            if (_cachedShader != null) return _cachedShader;
            _cachedShader = Shader.Find(UnifiedWaterShaderName)
                ?? Resources.Load<Shader>(UnifiedWaterShaderResourcePath);
            return _cachedShader;
        }

        public static RealisticWaterColorPalette GetPalette(RealisticWaterPreset preset)
        {
            switch (preset)
            {
                case RealisticWaterPreset.VaelMoraEmeraldGreen:
                    // Água ácida esmeralda fotorealista (Vael-Mora): rasos translúcidos deixando ver rochas molhadas por refração,
                    // fundo esmeralda abissal rico, brilhos prateado-esmeralda nas micro-ondas, cáusticas vivas e espuma delicada.
                    return new RealisticWaterColorPalette(
                        shallowColor: new Color(0.11f, 0.54f, 0.34f, 0.48f),
                        deepColor: new Color(0.015f, 0.16f, 0.10f, 0.90f),
                        foamColor: new Color(0.62f, 0.88f, 0.72f, 0.76f),
                        fresnelColor: new Color(0.46f, 0.84f, 0.68f, 1.00f),
                        causticColor: new Color(0.36f, 1.18f, 0.64f, 1.00f),
                        scatterColor: new Color(0.16f, 0.88f, 0.44f, 1.00f));

                case RealisticWaterPreset.CavernDampEmerald:
                    // Água subterrânea de caverna estilo AAA dark-fantasy: bordas ultra-translúcidas sobre rocha úmida/musgosa,
                    // profundidade esmeralda-ardósia sombria, reflexos prateados de claraboia e anéis sutis de gotejamento.
                    return new RealisticWaterColorPalette(
                        shallowColor: new Color(0.10f, 0.25f, 0.21f, 0.44f),
                        deepColor: new Color(0.024f, 0.085f, 0.074f, 0.86f),
                        foamColor: new Color(0.58f, 0.74f, 0.68f, 0.62f),
                        fresnelColor: new Color(0.60f, 0.76f, 0.72f, 1.00f),
                        causticColor: new Color(0.34f, 0.70f, 0.58f, 1.00f),
                        scatterColor: new Color(0.14f, 0.44f, 0.35f, 1.00f));

                case RealisticWaterPreset.OceanCrystalBlue:
                    return new RealisticWaterColorPalette(
                        shallowColor: new Color(0.08f, 0.56f, 0.78f, 0.58f),
                        deepColor: new Color(0.01f, 0.12f, 0.28f, 0.88f),
                        foamColor: new Color(0.88f, 0.96f, 1.00f, 0.92f),
                        fresnelColor: new Color(0.42f, 0.76f, 0.98f, 1.00f),
                        causticColor: new Color(0.52f, 0.98f, 1.24f, 1.00f),
                        scatterColor: new Color(0.12f, 0.68f, 0.92f, 1.00f));

                case RealisticWaterPreset.OasisTeal:
                    return new RealisticWaterColorPalette(
                        shallowColor: new Color(0.14f, 0.68f, 0.62f, 0.56f),
                        deepColor: new Color(0.03f, 0.22f, 0.24f, 0.84f),
                        foamColor: new Color(0.86f, 0.97f, 0.94f, 0.90f),
                        fresnelColor: new Color(0.46f, 0.86f, 0.84f, 1.00f),
                        causticColor: new Color(0.56f, 1.12f, 1.02f, 1.00f),
                        scatterColor: new Color(0.18f, 0.82f, 0.76f, 1.00f));

                case RealisticWaterPreset.CrystallineAetherCyan:
                    return new RealisticWaterColorPalette(
                        shallowColor: new Color(0.16f, 0.72f, 0.94f, 0.58f),
                        deepColor: new Color(0.04f, 0.16f, 0.36f, 0.86f),
                        foamColor: new Color(0.82f, 0.96f, 1.00f, 0.92f),
                        fresnelColor: new Color(0.46f, 0.84f, 1.00f, 1.00f),
                        causticColor: new Color(0.56f, 1.16f, 1.38f, 1.00f),
                        scatterColor: new Color(0.22f, 0.82f, 1.00f, 1.00f));

                case RealisticWaterPreset.DreamAstralBlue:
                    return new RealisticWaterColorPalette(
                        shallowColor: new Color(0.22f, 0.52f, 0.94f, 0.58f),
                        deepColor: new Color(0.06f, 0.12f, 0.34f, 0.86f),
                        foamColor: new Color(0.84f, 0.92f, 1.00f, 0.92f),
                        fresnelColor: new Color(0.52f, 0.74f, 1.00f, 1.00f),
                        causticColor: new Color(0.62f, 0.96f, 1.35f, 1.00f),
                        scatterColor: new Color(0.30f, 0.64f, 1.00f, 1.00f));

                case RealisticWaterPreset.DreamLucidCyan:
                    return new RealisticWaterColorPalette(
                        shallowColor: new Color(0.16f, 0.78f, 0.88f, 0.56f),
                        deepColor: new Color(0.03f, 0.22f, 0.34f, 0.84f),
                        foamColor: new Color(0.86f, 1.00f, 1.00f, 0.92f),
                        fresnelColor: new Color(0.48f, 0.92f, 0.98f, 1.00f),
                        causticColor: new Color(0.58f, 1.20f, 1.32f, 1.00f),
                        scatterColor: new Color(0.22f, 0.88f, 0.96f, 1.00f));

                case RealisticWaterPreset.DreamNightmareCrimson:
                    return new RealisticWaterColorPalette(
                        shallowColor: new Color(0.58f, 0.14f, 0.18f, 0.62f),
                        deepColor: new Color(0.16f, 0.03f, 0.05f, 0.88f),
                        foamColor: new Color(0.95f, 0.68f, 0.64f, 0.90f),
                        fresnelColor: new Color(0.82f, 0.28f, 0.30f, 1.00f),
                        causticColor: new Color(1.18f, 0.36f, 0.28f, 1.00f),
                        scatterColor: new Color(0.85f, 0.22f, 0.20f, 1.00f));

                case RealisticWaterPreset.RiverCrystalBlue:
                default:
                    return new RealisticWaterColorPalette(
                        shallowColor: new Color(0.12f, 0.64f, 0.76f, 0.56f),
                        deepColor: new Color(0.02f, 0.18f, 0.30f, 0.84f),
                        foamColor: new Color(0.84f, 0.96f, 1.00f, 0.92f),
                        fresnelColor: new Color(0.48f, 0.82f, 0.98f, 1.00f),
                        causticColor: new Color(0.58f, 1.08f, 1.22f, 1.00f),
                        scatterColor: new Color(0.16f, 0.78f, 0.88f, 1.00f));
            }
        }

        public static RealisticWaterPreset PresetForBiome(PlanetBiome biome)
        {
            switch (biome)
            {
                case PlanetBiome.Oceanic: return RealisticWaterPreset.OceanCrystalBlue;
                case PlanetBiome.Arid: return RealisticWaterPreset.OasisTeal;
                case PlanetBiome.Crystalline: return RealisticWaterPreset.CrystallineAetherCyan;
                case PlanetBiome.Volcanic: return RealisticWaterPreset.VaelMoraEmeraldGreen;
                case PlanetBiome.Temperate:
                default: return RealisticWaterPreset.RiverCrystalBlue;
            }
        }

        /// <summary>
        /// Cria um material padronizado usando o shader unificado de água física e a paleta do preset informado.
        /// Toda a física/dinâmica de ondas, refração, Fresnel, SSS e espuma é 100% idêntica; apenas a cor varia.
        /// </summary>
        public static Material CreateWaterMaterial(
            RealisticWaterPreset preset,
            string materialName = null,
            bool useUvEdgeFallback = false)
        {
            Shader sh = LoadUnifiedShader()
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");

            var mat = new Material(sh)
            {
                name = string.IsNullOrEmpty(materialName) ? $"PD_Water_{preset}" : materialName
            };

            ApplyGlobalStandardPhysics(mat, useUvEdgeFallback);
            ApplyColorPalette(mat, preset);
            return mat;
        }

        /// <summary>Aplica a configuração física padronizada (ondas de Gerstner, ótica e texturas) a qualquer material de água.</summary>
        public static void ApplyGlobalStandardPhysics(Material mat, bool useUvEdgeFallback = false)
        {
            if (mat == null) return;

            if (_cachedNormalMap == null)
                _cachedNormalMap = Resources.Load<Texture2D>(WaterNormalResourcePath);
            if (_cachedCausticsTex == null)
                _cachedCausticsTex = Resources.Load<Texture2D>(WaterCausticsResourcePath)
                    ?? Resources.Load<Texture2D>(WaterCausticsFallbackPath);

            if (_cachedNormalMap != null && mat.HasProperty(PropNormalMap))
                mat.SetTexture(PropNormalMap, _cachedNormalMap);
            if (_cachedCausticsTex != null && mat.HasProperty(PropCausticsTex))
                mat.SetTexture(PropCausticsTex, _cachedCausticsTex);

            SetFloatIfPresent(mat, PropWaveAmp, StandardWaveAmp);
            SetFloatIfPresent(mat, PropDepthAbsorption, StandardDepthAbsorption);
            SetFloatIfPresent(mat, PropRefractionStrength, StandardRefractionStrength);
            SetFloatIfPresent(mat, PropFoamDepth, StandardFoamDepth);
            SetFloatIfPresent(mat, PropNormalStrength, StandardNormalStrength);
            SetFloatIfPresent(mat, PropFresnelPower, StandardFresnelPower);
            SetFloatIfPresent(mat, PropSpecularIntensity, StandardSpecularIntensity);
            SetFloatIfPresent(mat, PropCausticScale, StandardCausticScale);
            SetFloatIfPresent(mat, PropUseEdgeMask, useUvEdgeFallback ? 1f : 0f);

            SetVectorIfPresent(mat, PropFlowDir, StandardFlowDir);
            SetVectorIfPresent(mat, PropWaveSpeed, StandardWaveSpeed);
            SetVectorIfPresent(mat, PropTiling, StandardTiling);
            SetVectorIfPresent(mat, PropWave0, StandardWave0);
            SetVectorIfPresent(mat, PropWave1, StandardWave1);
            SetVectorIfPresent(mat, PropWave2, StandardWave2);
            SetVectorIfPresent(mat, PropWave3, StandardWave3);

            var inactiveRipple = new Vector4(0f, -999f, 0f, 10f);
            SetVectorIfPresent(mat, PropRipple0, inactiveRipple);
            SetVectorIfPresent(mat, PropRipple1, inactiveRipple);
            SetVectorIfPresent(mat, PropRipple2, inactiveRipple);
            SetVectorIfPresent(mat, PropRipple3, inactiveRipple);
        }

        /// <summary>Aplica EXCLUSIVAMENTE a paleta de cores do preset ao material sem alterar a física global.</summary>
        public static void ApplyColorPalette(Material mat, RealisticWaterPreset preset)
        {
            if (mat == null) return;
            var pal = GetPalette(preset);
            SetColorIfPresent(mat, PropShallowColor, pal.ShallowColor);
            SetColorIfPresent(mat, PropDeepColor, pal.DeepColor);
            SetColorIfPresent(mat, PropFoamColor, pal.FoamColor);
            SetColorIfPresent(mat, PropFresnelColor, pal.FresnelColor);
            SetColorIfPresent(mat, PropCausticColor, pal.CausticColor);
            SetColorIfPresent(mat, PropScatterColor, pal.ScatterColor);
        }

        /// <summary>
        /// Garante que a câmera URP gere DepthTexture e OpaqueTexture para refração de Snell e absorção por profundidade.
        /// </summary>
        public static void EnsureCameraWaterFeatures(Camera cam)
        {
            if (cam == null) return;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) return;
            data.requiresDepthTexture = true;
            data.requiresColorTexture = true;
        }

        // ------------------------------------------------------------------ Amostragem CPU Idêntica ao Shader Gerstner
        /// <summary>
        /// Calcula em CPU o deslocamento vertical Y das 4 ondas de Gerstner padronizadas no instante <paramref name="time"/>,
        /// espelhando exatamente <c>PD_EvaluateGerstnerSurface</c> no shader HLSL (para flutuabilidade, wakes e respingos).
        /// </summary>
        public static float SampleGerstnerWaveHeight(Vector3 worldPos, float time, float ampScale = StandardWaveAmp)
        {
            float y = 0f;
            y += EvalGerstnerY(StandardWave0, worldPos.x, worldPos.z, time, ampScale);
            y += EvalGerstnerY(StandardWave1, worldPos.x, worldPos.z, time, ampScale);
            y += EvalGerstnerY(StandardWave2, worldPos.x, worldPos.z, time, ampScale);
            y += EvalGerstnerY(StandardWave3, worldPos.x, worldPos.z, time, ampScale);
            return y;
        }

        private static float EvalGerstnerY(Vector4 wave, float wx, float wz, float t, float ampScale)
        {
            float wavelength = Mathf.Max(wave.w, 0.5f);
            float steepness = Mathf.Clamp(wave.z, 0f, 0.35f);
            float k = TwoPi / wavelength;
            float c = Mathf.Sqrt(WaterGravity / k);
            Vector2 d = new Vector2(wave.x, wave.y);
            float len = d.magnitude;
            d = len > 1e-4f ? d / len : Vector2.right;
            float phase = k * (d.x * wx + d.y * wz - c * t);
            return (steepness / k) * ampScale * Mathf.Sin(phase);
        }

        // ------------------------------------------------------------------ Malhas Subdivididas de Água 3D
        /// <summary>
        /// Cria uma malha horizontal XZ subdividida centrada na origem com normal +Y, permitindo
        /// deformação 3D suave pelas ondas de Gerstner (substitui Quads de 4 vértices e Planes 10x10!).
        /// </summary>
        public static Mesh CreateSubdividedWaterMesh(string meshName, float width, float length, int segX, int segZ)
        {
            segX = Mathf.Clamp(segX, 2, 256);
            segZ = Mathf.Clamp(segZ, 2, 256);
            width = Mathf.Max(0.25f, width);
            length = Mathf.Max(0.25f, length);

            int vx = segX + 1;
            int vz = segZ + 1;
            int vertCount = vx * vz;

            var verts = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segX * segZ * 6];

            float halfW = width * 0.5f;
            float halfL = length * 0.5f;

            for (int iz = 0; iz < vz; iz++)
            {
                float tz = iz / (float)segZ;
                float z = -halfL + tz * length;
                for (int ix = 0; ix < vx; ix++)
                {
                    float tx = ix / (float)segX;
                    float x = -halfW + tx * width;
                    int idx = iz * vx + ix;
                    verts[idx] = new Vector3(x, 0f, z);
                    normals[idx] = Vector3.up;
                    uvs[idx] = new Vector2(tx, tz);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int a = iz * vx + ix;
                    int b = a + 1;
                    int c = a + vx;
                    int d = c + 1;
                    tris[ti++] = a;
                    tris[ti++] = c;
                    tris[ti++] = b;
                    tris[ti++] = b;
                    tris[ti++] = c;
                    tris[ti++] = d;
                }
            }

            var mesh = new Mesh
            {
                name = string.IsNullOrEmpty(meshName) ? "PD_WaterGridMesh" : meshName,
                indexFormat = vertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            // Expande bounds em Y para acomodar deslocamento vertical das ondas de Gerstner sem culling prematuro
            var bnd = mesh.bounds;
            bnd.Expand(new Vector3(0.5f, 1.0f, 0.5f));
            mesh.bounds = bnd;
            return mesh;
        }

        /// <summary>
        /// Cria um disco horizontal XZ subdividido em anéis radiais concêntricos (+Y normal), ideal para lagos,
        /// poços e piscinas circulares com ondas de Gerstner reais (substitui discos planos de 1 vértice central).
        /// </summary>
        public static Mesh CreateSubdividedDiscMesh(string meshName, float radius, int rings, int sectors)
        {
            rings = Mathf.Clamp(rings, 2, 64);
            sectors = Mathf.Clamp(sectors, 12, 128);
            radius = Mathf.Max(0.25f, radius);

            int vertCount = 1 + rings * sectors;
            var verts = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new List<int>(sectors * 3 + (rings - 1) * sectors * 6);

            verts[0] = Vector3.zero;
            normals[0] = Vector3.up;
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int r = 1; r <= rings; r++)
            {
                float frac = r / (float)rings;
                float rad = radius * frac;
                int ringStart = 1 + (r - 1) * sectors;
                for (int s = 0; s < sectors; s++)
                {
                    float ang = s / (float)sectors * TwoPi;
                    float cs = Mathf.Cos(ang);
                    float sn = Mathf.Sin(ang);
                    int idx = ringStart + s;
                    verts[idx] = new Vector3(cs * rad, 0f, sn * rad);
                    normals[idx] = Vector3.up;
                    uvs[idx] = new Vector2(0.5f + cs * 0.5f * frac, 0.5f + sn * 0.5f * frac);
                }
            }

            // Anel interno (fan ao redor do centro) — winding CCW visto de +Y
            for (int s = 0; s < sectors; s++)
            {
                int next = (s + 1) % sectors;
                tris.Add(0);
                tris.Add(1 + next);
                tris.Add(1 + s);
            }

            // Anéis externos
            for (int r = 1; r < rings; r++)
            {
                int innerStart = 1 + (r - 1) * sectors;
                int outerStart = 1 + r * sectors;
                for (int s = 0; s < sectors; s++)
                {
                    int next = (s + 1) % sectors;
                    int i0 = innerStart + s;
                    int i1 = innerStart + next;
                    int o0 = outerStart + s;
                    int o1 = outerStart + next;
                    tris.Add(i0);
                    tris.Add(i1);
                    tris.Add(o1);
                    tris.Add(i0);
                    tris.Add(o1);
                    tris.Add(o0);
                }
            }

            var mesh = new Mesh
            {
                name = string.IsNullOrEmpty(meshName) ? "PD_WaterDiscMesh" : meshName,
                indexFormat = vertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateBounds();
            var bnd = mesh.bounds;
            bnd.Expand(new Vector3(0.5f, 1.0f, 0.5f));
            mesh.bounds = bnd;
            return mesh;
        }

        /// <summary>
        /// Constrói uma malha horizontal XZ de alta densidade (ex.: 2.0m/célula) emitindo triângulos APENAS nas
        /// regiões onde <paramref name="includeCell"/> retorna true (ex.: rios e margens), garantindo 25× mais resolução
        /// de onda 3D com overdraw zero sob terra seca! Coordenadas locais vão de [0..sizeX] × [0..sizeZ].
        /// </summary>
        public static Mesh CreateFilteredWaterGridMesh(
            string meshName,
            float sizeX,
            float sizeZ,
            float cellSize,
            Func<float, float, bool> includeCell)
        {
            cellSize = Mathf.Max(0.5f, cellSize);
            int cellsX = Mathf.Max(2, Mathf.CeilToInt(sizeX / cellSize));
            int cellsZ = Mathf.Max(2, Mathf.CeilToInt(sizeZ / cellSize));
            int stride = cellsX + 1;

            var vertexMap = new Dictionary<int, int>(4096);
            var verts = new List<Vector3>(4096);
            var normals = new List<Vector3>(4096);
            var uvs = new List<Vector2>(4096);
            var tris = new List<int>(16384);

            int GetOrAddVert(int ix, int iz)
            {
                int key = iz * stride + ix;
                if (vertexMap.TryGetValue(key, out int existing)) return existing;
                float x = Mathf.Min(sizeX, ix * cellSize);
                float z = Mathf.Min(sizeZ, iz * cellSize);
                int idx = verts.Count;
                verts.Add(new Vector3(x, 0f, z));
                normals.Add(Vector3.up);
                uvs.Add(new Vector2(x / Mathf.Max(1f, sizeX), z / Mathf.Max(1f, sizeZ)));
                vertexMap[key] = idx;
                return idx;
            }

            for (int iz = 0; iz < cellsZ; iz++)
            {
                float cz = (iz + 0.5f) * cellSize;
                for (int ix = 0; ix < cellsX; ix++)
                {
                    float cx = (ix + 0.5f) * cellSize;
                    if (includeCell != null && !includeCell(cx, cz)) continue;

                    int a = GetOrAddVert(ix, iz);
                    int b = GetOrAddVert(ix + 1, iz);
                    int c = GetOrAddVert(ix, iz + 1);
                    int d = GetOrAddVert(ix + 1, iz + 1);

                    tris.Add(a);
                    tris.Add(c);
                    tris.Add(b);
                    tris.Add(b);
                    tris.Add(c);
                    tris.Add(d);
                }
            }

            // Fallback seguro caso o filtro exclua todas as células em algum teste isolado
            if (verts.Count == 0)
                return CreateSubdividedWaterMesh(meshName, sizeX, sizeZ, 32, 32);

            var mesh = new Mesh
            {
                name = string.IsNullOrEmpty(meshName) ? "PD_FilteredWaterMesh" : meshName,
                indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var bnd = mesh.bounds;
            bnd.Expand(new Vector3(1.0f, 1.5f, 1.0f));
            mesh.bounds = bnd;
            return mesh;
        }

        // ------------------------------------------------------------------ Kit Ultra-Leve de Água em Cavernas
        /// <summary>
        /// Cria uma malha elíptica leve subdividida (padrão: 6 anéis × 24 setores = 145 vértices, 264 triângulos)
        /// com UVs centradas em (0.5, 0.5) para o contorno orgânico domain-warped de poças em cavernas — sem pesar!
        /// </summary>
        public static Mesh CreateCavernPuddleMesh(string meshName, float radiusX, float radiusZ, int rings = 6, int sectors = 24)
        {
            rings = Mathf.Clamp(rings, 3, 16);
            sectors = Mathf.Clamp(sectors, 12, 48);
            radiusX = Mathf.Max(0.5f, radiusX);
            radiusZ = Mathf.Max(0.5f, radiusZ);

            int vertCount = 1 + rings * sectors;
            var verts = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[sectors * 3 + (rings - 1) * sectors * 6];

            verts[0] = Vector3.zero;
            normals[0] = Vector3.up;
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int r = 1; r <= rings; r++)
            {
                float frac = r / (float)rings;
                int ringStart = 1 + (r - 1) * sectors;
                for (int s = 0; s < sectors; s++)
                {
                    float ang = s / (float)sectors * TwoPi;
                    float cs = Mathf.Cos(ang);
                    float sn = Mathf.Sin(ang);
                    int idx = ringStart + s;
                    verts[idx] = new Vector3(cs * radiusX * frac, 0f, sn * radiusZ * frac);
                    normals[idx] = Vector3.up;
                    uvs[idx] = new Vector2(0.5f + cs * 0.5f * frac, 0.5f + sn * 0.5f * frac);
                }
            }

            int ti = 0;
            for (int s = 0; s < sectors; s++)
            {
                int next = (s + 1) % sectors;
                tris[ti++] = 0;
                tris[ti++] = 1 + next;
                tris[ti++] = 1 + s;
            }
            for (int r = 1; r < rings; r++)
            {
                int innerStart = 1 + (r - 1) * sectors;
                int outerStart = 1 + r * sectors;
                for (int s = 0; s < sectors; s++)
                {
                    int next = (s + 1) % sectors;
                    int i0 = innerStart + s;
                    int i1 = innerStart + next;
                    int o0 = outerStart + s;
                    int o1 = outerStart + next;
                    tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = o1;
                    tris[ti++] = i0; tris[ti++] = o1; tris[ti++] = o0;
                }
            }

            var mesh = new Mesh
            {
                name = string.IsNullOrEmpty(meshName) ? "PD_CavernPuddleMesh" : meshName,
                indexFormat = IndexFormat.UInt16
            };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            var bnd = mesh.bounds;
            bnd.Expand(new Vector3(0.4f, 0.6f, 0.4f));
            mesh.bounds = bnd;
            return mesh;
        }

        private static Texture2D GetOrCreateWetStoneMaskTexture()
        {
            if (_cachedWetStoneTex != null) return _cachedWetStoneTex;
            const int n = 64;
            _cachedWetStoneTex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "PD_CavernWetStoneMask",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                float dy = (y + 0.5f) / n * 2f - 1f;
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float org = 0.08f * Mathf.Sin(ang * 3f + 0.6f) + 0.05f * Mathf.Cos(ang * 5f - 1.1f);
                    float a = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((d + org - 0.12f) / 0.80f));
                    px[y * n + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            _cachedWetStoneTex.SetPixels(px);
            _cachedWetStoneTex.Apply(false, false);
            return _cachedWetStoneTex;
        }

        private static Texture2D GetOrCreateDripStreakTexture()
        {
            if (_cachedDripStreakTex != null) return _cachedDripStreakTex;
            const int w = 16, h = 64;
            _cachedDripStreakTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "PD_CavernDripStreakTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ty = (y + 0.5f) / h; // 0 = base (gota), 1 = rastro superior
                float vFade = Mathf.Pow(1f - ty, 1.45f) * Mathf.SmoothStep(0f, 0.16f, ty);
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                    float hFade = Mathf.Clamp01(1f - dx);
                    px[y * w + x] = new Color(1f, 1f, 1f, hFade * hFade * vFade);
                }
            }
            _cachedDripStreakTex.SetPixels(px);
            _cachedDripStreakTex.Apply(false, false);
            return _cachedDripStreakTex;
        }

        /// <summary>Material leve de escurecimento de pedra molhada sob poças rasas de caverna (renderQueue 2985, sem collider).</summary>
        public static Material CreateCavernWetStoneUnderlayMaterial(string name = "PD_CavernWetStoneUnderlay")
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit")
                  ?? Shader.Find("Sprites/Default")
                  ?? Shader.Find("Unlit/Transparent");
            var mat = new Material(sh) { name = name };
            var tex = GetOrCreateWetStoneMaskTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            var tint = new Color(0.035f, 0.068f, 0.060f, 0.62f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.renderQueue = 2985;
            return mat;
        }

        /// <summary>
        /// Instancia uma poça de água realista ultra-leve de caverna (145 vértices, sem collider, sem sombra,
        /// material compartilhado com <c>useUvEdgeFallback = true</c> + contorno orgânico + borda de pedra úmida).
        /// </summary>
        public static GameObject SpawnCavernWaterPool(
            Transform parent,
            string name,
            Vector3 localPos,
            float yawDeg,
            float radiusX,
            float radiusZ,
            Material sharedWaterMat,
            Material sharedWetUnderlayMat = null)
        {
            var poolGo = new GameObject(name);
            poolGo.transform.SetParent(parent, false);
            poolGo.transform.localPosition = localPos;
            poolGo.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            poolGo.layer = 4; // Water

            var mf = poolGo.AddComponent<MeshFilter>();
            mf.sharedMesh = CreateCavernPuddleMesh(name + "_Mesh", radiusX, radiusZ, 6, 24);
            var mr = poolGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedWaterMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (sharedWetUnderlayMat != null)
            {
                var wet = GameObject.CreatePrimitive(PrimitiveType.Quad);
                wet.name = name + "_WetRockRim";
                wet.transform.SetParent(poolGo.transform, false);
                wet.transform.localPosition = new Vector3(0f, -0.022f, 0f);
                wet.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                wet.transform.localScale = new Vector3(radiusX * 2.28f, radiusZ * 2.28f, 1f);
                var col = wet.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                    else UnityEngine.Object.DestroyImmediate(col);
                }
                var wmr = wet.GetComponent<MeshRenderer>();
                wmr.sharedMaterial = sharedWetUnderlayMat;
                wmr.shadowCastingMode = ShadowCastingMode.Off;
                wmr.receiveShadows = false;
            }

            return poolGo;
        }

        /// <summary>
        /// Cria um sistema de partículas ultra-leve (máx. 10–14 gotas verticais simultâneas, &lt;0,01 ms)
        /// simulando gotejamento lento do teto da caverna caindo sobre as poças de água (fiel à estética AAA).
        /// </summary>
        public static ParticleSystem CreateCavernWaterDripFX(
            Transform parent,
            string name,
            Vector3 localCenter,
            Vector3 boxSize,
            Color dropColor,
            int maxParticles = 12)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = Mathf.Clamp(maxParticles, 4, 20);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(10.5f, 15.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.11f);
            main.startColor = dropColor;
            main.gravityModifier = 0.65f;

            var emit = ps.emission;
            emit.enabled = true;
            emit.rateOverTime = Mathf.Clamp(maxParticles * 0.42f, 2.5f, 7.0f);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(Mathf.Max(2f, boxSize.x), 0.5f, Mathf.Max(2f, boxSize.z));
            shape.rotation = new Vector3(90f, 0f, 0f); // Emite verticalmente para baixo (-Y)

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.085f;
            rend.lengthScale = 3.2f;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;

            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                  ?? Shader.Find("Universal Render Pipeline/Unlit")
                  ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = name + "_Mat" };
            var tex = GetOrCreateDripStreakTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", dropColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", dropColor);
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.renderQueue = 3035;
            rend.sharedMaterial = mat;

            return ps;
        }

        private static void SetFloatIfPresent(Material mat, int propId, float value)
        {
            if (mat.HasProperty(propId)) mat.SetFloat(propId, value);
        }

        private static void SetColorIfPresent(Material mat, int propId, Color value)
        {
            if (mat.HasProperty(propId)) mat.SetColor(propId, value);
        }

        private static void SetVectorIfPresent(Material mat, int propId, Vector4 value)
        {
            if (mat.HasProperty(propId)) mat.SetVector(propId, value);
        }
    }

    /// <summary>
    /// Rastreador leve de 4 ondas interativas (_Ripple0.._Ripple3) para qualquer superfície de água no jogo
    /// (Vael-Mora, Mundo dos Sonhos, Planetas/Base Terra Nova).
    /// </summary>
    public sealed class WaterSurfaceRippleTracker
    {
        private struct Slot
        {
            public Vector3 WorldPos;
            public float Age;
            public bool Active;
        }

        private readonly Slot[] _slots = new Slot[4];
        private int _cursor;
        private float _emitCooldown;
        private Vector3 _lastActorPos;
        private bool _hasLastActorPos;

        public WaterSurfaceRippleTracker()
        {
            Reset();
        }

        public void Reset()
        {
            for (int i = 0; i < _slots.Length; i++)
                _slots[i] = new Slot { WorldPos = new Vector3(0f, -999f, 0f), Age = 10f, Active = false };
            _cursor = 0;
            _emitCooldown = 0f;
            _hasLastActorPos = false;
        }

        public void Emit(Vector3 worldPos)
        {
            _slots[_cursor] = new Slot { WorldPos = worldPos, Age = 0f, Active = true };
            _cursor = (_cursor + 1) % _slots.Length;
        }

        public void TickAndPush(float dt, Material targetMaterial, Vector3 actorWorldPos, bool actorInWater, float waterSurfaceY)
        {
            if (dt < 0f) dt = 0f;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].Active) continue;
                _slots[i].Age += dt;
                if (_slots[i].Age > 2.45f) _slots[i].Active = false;
            }

            if (actorInWater)
            {
                float moved = _hasLastActorPos
                    ? Vector2.Distance(new Vector2(actorWorldPos.x, actorWorldPos.z), new Vector2(_lastActorPos.x, _lastActorPos.z))
                    : 0.5f;
                _emitCooldown -= dt;
                if (moved >= 0.30f || _emitCooldown <= 0f)
                {
                    Emit(new Vector3(actorWorldPos.x, waterSurfaceY, actorWorldPos.z));
                    _emitCooldown = moved >= 0.30f ? 0.22f : 0.85f;
                }
            }

            _lastActorPos = actorWorldPos;
            _hasLastActorPos = true;

            PushTo(targetMaterial);
        }

        public void PushTo(Material mat)
        {
            if (mat == null) return;
            if (mat.HasProperty(RealisticWaterSurfaceLibrary.PropRipple0))
                mat.SetVector(RealisticWaterSurfaceLibrary.PropRipple0, Pack(_slots[0]));
            if (mat.HasProperty(RealisticWaterSurfaceLibrary.PropRipple1))
                mat.SetVector(RealisticWaterSurfaceLibrary.PropRipple1, Pack(_slots[1]));
            if (mat.HasProperty(RealisticWaterSurfaceLibrary.PropRipple2))
                mat.SetVector(RealisticWaterSurfaceLibrary.PropRipple2, Pack(_slots[2]));
            if (mat.HasProperty(RealisticWaterSurfaceLibrary.PropRipple3))
                mat.SetVector(RealisticWaterSurfaceLibrary.PropRipple3, Pack(_slots[3]));
        }

        private static Vector4 Pack(Slot s)
        {
            return s.Active
                ? new Vector4(s.WorldPos.x, s.WorldPos.y, s.WorldPos.z, s.Age)
                : new Vector4(0f, -999f, 0f, 10f);
        }
    }
}
