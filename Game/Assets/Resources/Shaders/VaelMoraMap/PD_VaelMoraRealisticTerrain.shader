// Planet Discover - Fase 2 (Vael-Mora 1000x1000m) - Terreno Realista AAA de 6 Camadas (SRP-Batcher-safe).
// Control maps:
//   _Control0 (RGBA): 0=Emerald Moss, 1=Wreckage Sand/Gravel, 2=Ancient Anu Flagstone, 3=Wet Dark Basalt (triplanar)
//   _Control1 (RG):   4=Iridescent Acid Mud/Wet Shore, 5=Bioluminescent Crystal Leaf Litter
// Features:
//   - Luminance height-blend with crisp crevice transitions.
//   - Dual-scale rotated anti-tiling + 2-frequency macro variation tint.
//   - Automatic triplanar rock projection on steep slopes (no stretched cliffs or chasm lips).
//   - Wet acid shoreline sheen, flat puddles, and subtle iridescent cyan/emerald specular at low Y.
//   - Single HLSLINCLUDE + identical CBUFFER_START(UnityPerMaterial) across all 4 passes (#pragma target 4.5, zero UsePass).
Shader "PlanetDiscover/VaelMora/PD_VaelMoraRealisticTerrain"
{
    Properties
    {
        [MainTexture] _BaseMap("Base (fallback shadow/depth)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)

        [Header(Splat Maps)]
        _Control0("Control 0 (R=Moss G=Sand B=Stone A=Basalt)", 2D) = "red" {}
        _Control1("Control 1 (R=AcidMud G=CrystalLeaf)", 2D) = "black" {}

        [Header(Layer 0 Emerald Moss)]
        _Layer0Map("Layer 0 Albedo", 2D) = "grey" {}
        [Normal] _Layer0Normal("Layer 0 Normal", 2D) = "bump" {}
        _Layer0Tint("Layer 0 Tint", Color) = (0.36, 0.52, 0.34, 1)
        _Layer0Scale("Layer 0 Meters/Tile", Float) = 5.5
        _Layer0Smoothness("Layer 0 Smoothness", Range(0, 1)) = 0.16

        [Header(Layer 1 Wreckage Sand Coastal Gravel)]
        _Layer1Map("Layer 1 Albedo", 2D) = "grey" {}
        [Normal] _Layer1Normal("Layer 1 Normal", 2D) = "bump" {}
        _Layer1Tint("Layer 1 Tint", Color) = (0.82, 0.72, 0.54, 1)
        _Layer1Scale("Layer 1 Meters/Tile", Float) = 5.0
        _Layer1Smoothness("Layer 1 Smoothness", Range(0, 1)) = 0.18

        [Header(Layer 2 Ancient Anu Flagstone)]
        _Layer2Map("Layer 2 Albedo", 2D) = "grey" {}
        [Normal] _Layer2Normal("Layer 2 Normal", 2D) = "bump" {}
        _Layer2Tint("Layer 2 Tint", Color) = (0.80, 0.75, 0.64, 1)
        _Layer2Scale("Layer 2 Meters/Tile", Float) = 4.6
        _Layer2Smoothness("Layer 2 Smoothness", Range(0, 1)) = 0.28

        [Header(Layer 3 Wet Dark Basalt Triplanar)]
        _Layer3Map("Layer 3 Albedo", 2D) = "grey" {}
        [Normal] _Layer3Normal("Layer 3 Normal", 2D) = "bump" {}
        _Layer3Tint("Layer 3 Tint", Color) = (0.30, 0.34, 0.36, 1)
        _Layer3Scale("Layer 3 Meters/Tile", Float) = 6.8
        _Layer3Smoothness("Layer 3 Smoothness", Range(0, 1)) = 0.36

        [Header(Layer 4 Iridescent Acid Mud Wet Shore)]
        _Layer4Map("Layer 4 Albedo", 2D) = "grey" {}
        [Normal] _Layer4Normal("Layer 4 Normal", 2D) = "bump" {}
        _Layer4Tint("Layer 4 Tint", Color) = (0.20, 0.36, 0.30, 1)
        _Layer4Scale("Layer 4 Meters/Tile", Float) = 4.8
        _Layer4Smoothness("Layer 4 Smoothness", Range(0, 1)) = 0.50

        [Header(Layer 5 Bioluminescent Crystal Leaf Litter)]
        _Layer5Map("Layer 5 Albedo", 2D) = "grey" {}
        [Normal] _Layer5Normal("Layer 5 Normal", 2D) = "bump" {}
        _Layer5Tint("Layer 5 Tint", Color) = (0.30, 0.66, 0.64, 1)
        _Layer5Scale("Layer 5 Meters/Tile", Float) = 4.2
        _Layer5Smoothness("Layer 5 Smoothness", Range(0, 1)) = 0.42

        [Header(Height Blend Anti Tiling Triplanar)]
        _NormalStrength("Normal Strength", Range(0, 2)) = 0.95
        _HeightBlend("Height Blend Contrast", Range(0.2, 4.0)) = 1.65
        _BlendDepth("Height Blend Depth", Range(0.03, 0.6)) = 0.18
        _AntiTileMix("Anti-Tiling Dual Scale Mix", Range(0, 1)) = 0.48
        _MacroScale("Macro Variation Scale (1/m)", Float) = 0.018
        _MacroStrength("Macro Variation Strength", Range(0, 0.6)) = 0.24
        _MacroWarmColor("Macro Warm Tint", Color) = (1.04, 1.00, 0.92, 1)
        _MacroCoolColor("Macro Cool Tint", Color) = (0.86, 0.96, 1.02, 1)
        _TriplanarSlopeStart("Slope Triplanar Start (1-up)", Range(0.05, 0.6)) = 0.18
        _TriplanarSlopeEnd("Slope Triplanar End (1-up)", Range(0.2, 0.95)) = 0.50

        [Header(Acid Shoreline Sheen And Iridescent Puddles)]
        _AcidLevelY("Acid Surface Level Y", Float) = -0.7
        _ShoreWetHeight("Shore Wet Band Height (m)", Range(0.1, 3.0)) = 0.85
        _WetnessDarken("Wetness Darken", Range(0, 0.6)) = 0.30
        _WetnessSmoothness("Wetness Smoothness Boost", Range(0, 0.6)) = 0.24
        _PuddleScale("Puddle Noise Scale (1/m)", Float) = 0.16
        _PuddleThreshold("Puddle Coverage Threshold", Range(0.2, 0.95)) = 0.58
        _AcidMudIridescence("Iridescent Cyan/Emerald Color", Color) = (0.16, 0.92, 0.68, 1)
        _IridescenceStrength("Iridescent Sheen Strength", Range(0, 1.2)) = 0.38
        _CrystalLeafGlow("Crystal Leaf Subtle Emission", Range(0, 0.8)) = 0.12
        _VertexTintStrength("Vertex Color Tint Strength", Range(0, 1)) = 0.18
        _AOStrength("Vertex Alpha AO Strength", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_Control0); SAMPLER(sampler_Control0);
        TEXTURE2D(_Control1);

        TEXTURE2D(_Layer0Map); SAMPLER(sampler_Layer0Map);
        TEXTURE2D(_Layer0Normal);
        TEXTURE2D(_Layer1Map);
        TEXTURE2D(_Layer1Normal);
        TEXTURE2D(_Layer2Map);
        TEXTURE2D(_Layer2Normal);
        TEXTURE2D(_Layer3Map);
        TEXTURE2D(_Layer3Normal);
        TEXTURE2D(_Layer4Map);
        TEXTURE2D(_Layer4Normal);
        TEXTURE2D(_Layer5Map);
        TEXTURE2D(_Layer5Normal);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float4 _Control0_ST;
            half4 _Layer0Tint;
            float _Layer0Scale;
            half _Layer0Smoothness;
            half4 _Layer1Tint;
            float _Layer1Scale;
            half _Layer1Smoothness;
            half4 _Layer2Tint;
            float _Layer2Scale;
            half _Layer2Smoothness;
            half4 _Layer3Tint;
            float _Layer3Scale;
            half _Layer3Smoothness;
            half4 _Layer4Tint;
            float _Layer4Scale;
            half _Layer4Smoothness;
            half4 _Layer5Tint;
            float _Layer5Scale;
            half _Layer5Smoothness;
            half _NormalStrength;
            half _HeightBlend;
            half _BlendDepth;
            half _AntiTileMix;
            float _MacroScale;
            half _MacroStrength;
            half4 _MacroWarmColor;
            half4 _MacroCoolColor;
            half _TriplanarSlopeStart;
            half _TriplanarSlopeEnd;
            float _AcidLevelY;
            half _ShoreWetHeight;
            half _WetnessDarken;
            half _WetnessSmoothness;
            float _PuddleScale;
            half _PuddleThreshold;
            half4 _AcidMudIridescence;
            half _IridescenceStrength;
            half _CrystalLeafGlow;
            half _VertexTintStrength;
            half _AOStrength;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VMTerrainVert
            #pragma fragment VMTerrainFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half4  tangentWS  : TEXCOORD3;
                half4  color      : TEXCOORD4;
                half   fogFactor  : TEXCOORD5;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD6;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half VMLuma(half3 c)
            {
                return dot(c, half3(0.299h, 0.587h, 0.114h));
            }

            float2 RotateUV(float2 uv, float cosA, float sinA)
            {
                return float2(cosA * uv.x - sinA * uv.y, sinA * uv.x + cosA * uv.y);
            }

            half HashVM(float2 p)
            {
                float h = dot(p, float2(127.1, 311.7));
                return frac(sin(h) * 43758.5453);
            }

            half ValueNoiseVM(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                half a = HashVM(i);
                half b = HashVM(i + float2(1.0, 0.0));
                half c = HashVM(i + float2(0.0, 1.0));
                half d = HashVM(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            void SampleAntiTiledLayer(
                TEXTURE2D_PARAM(albedoTex, smp),
                TEXTURE2D_PARAM(normalTex, nsmp),
                float2 worldXZ,
                float metersPerTile,
                half antiTileBlend,
                half normalScale,
                out half3 albedo,
                out half3 normalTS)
            {
                float invS = 1.0 / max(metersPerTile, 0.25);
                float2 uvA = worldXZ * invS;
                float2 uvB = RotateUV(uvA, 0.81915, 0.57358) * 0.47 + float2(0.37, 0.61);

                half3 a0 = SAMPLE_TEXTURE2D(albedoTex, smp, uvA).rgb;
                half3 a1 = SAMPLE_TEXTURE2D(albedoTex, smp, uvB).rgb;
                albedo = lerp(a0, a1, antiTileBlend);

                half3 n0 = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvA), normalScale);
                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvB), normalScale);
                normalTS = normalize(lerp(n0, n1, antiTileBlend) + half3(0.0h, 0.0h, 0.001h));
            }

            void SampleTriplanarLayer(
                TEXTURE2D_PARAM(albedoTex, smp),
                TEXTURE2D_PARAM(normalTex, nsmp),
                float3 posWS,
                half3 nWS,
                float metersPerTile,
                half antiTileBlend,
                half normalScale,
                out half3 albedo,
                out half3 normalTS)
            {
                float invS = 1.0 / max(metersPerTile, 0.25);
                half3 blend = abs(nWS);
                blend = pow(max(blend, half3(0.001h, 0.001h, 0.001h)), 4.0h);
                blend /= max(blend.x + blend.y + blend.z, 0.001h);

                float2 uvX = posWS.zy * invS;
                float2 uvY = posWS.xz * invS;
                float2 uvZ = posWS.xy * invS;
                float2 uvXB = RotateUV(uvX, 0.81915, 0.57358) * 0.43 + float2(0.29, 0.63);
                float2 uvYB = RotateUV(uvY, 0.81915, 0.57358) * 0.43 + float2(0.37, 0.61);
                float2 uvZB = RotateUV(uvZ, 0.81915, 0.57358) * 0.43 + float2(0.53, 0.19);

                half3 cx = lerp(SAMPLE_TEXTURE2D(albedoTex, smp, uvX).rgb, SAMPLE_TEXTURE2D(albedoTex, smp, uvXB).rgb, antiTileBlend);
                half3 cy = lerp(SAMPLE_TEXTURE2D(albedoTex, smp, uvY).rgb, SAMPLE_TEXTURE2D(albedoTex, smp, uvYB).rgb, antiTileBlend);
                half3 cz = lerp(SAMPLE_TEXTURE2D(albedoTex, smp, uvZ).rgb, SAMPLE_TEXTURE2D(albedoTex, smp, uvZB).rgb, antiTileBlend);
                albedo = cx * blend.x + cy * blend.y + cz * blend.z;

                half3 nx = lerp(UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvX), normalScale), UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvXB), normalScale), antiTileBlend);
                half3 ny = lerp(UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvY), normalScale), UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvYB), normalScale), antiTileBlend);
                half3 nz = lerp(UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvZ), normalScale), UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvZB), normalScale), antiTileBlend);
                normalTS = normalize(nx * blend.x + ny * blend.y + nz * blend.z + half3(0.0h, 0.0h, 0.001h));
            }

            half3x3 BuildSafeTBN(half3 nWS, half4 tangentWS)
            {
                float3 tRaw = tangentWS.xyz;
                float tLenSq = dot(tRaw, tRaw);
                float3 t;
                float3 b;
                if (tLenSq > 1e-4)
                {
                    t = normalize(tRaw - nWS * dot(nWS, tRaw));
                    b = tangentWS.w * cross(nWS, t);
                }
                else
                {
                    float3 upRef = abs(nWS.y) > 0.99h ? float3(1.0, 0.0, 0.0) : float3(0.0, 1.0, 0.0);
                    t = normalize(cross(upRef, nWS));
                    b = cross(nWS, t);
                }
                return half3x3(t, b, nWS);
            }

            Varyings VMTerrainVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vp.positionCS;
                output.positionWS = vp.positionWS;
                output.uv = input.uv;
                output.normalWS = NormalizeNormalPerPixel(vn.normalWS);
                real tangentSign = input.tangentOS.w * GetOddNegativeScale();
                output.tangentWS = half4(vn.tangentWS.xyz, tangentSign);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(vp.positionCS.z);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vp);
            #endif
                return output;
            }

            half4 VMTerrainFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 ctrlUV = TRANSFORM_TEX(input.uv, _Control0);
                half4 c0 = max(SAMPLE_TEXTURE2D(_Control0, sampler_Control0, ctrlUV), 0.0h);
                half2 c1 = max(SAMPLE_TEXTURE2D(_Control1, sampler_Control0, ctrlUV).rg, 0.0h);

                half totalW = c0.x + c0.y + c0.z + c0.w + c1.x + c1.y;
                if (totalW < 0.001h)
                {
                    // Clean fallback when _Control0/_Control1 are unbound
                    c0 = half4(1.0h, 0.0h, 0.0h, 0.0h);
                    c1 = half2(0.0h, 0.0h);
                    totalW = 1.0h;
                }
                half invTotalW = 1.0h / totalW;
                c0 *= invTotalW;
                c1 *= invTotalW;

                half3 nWS = NormalizeNormalPerPixel(input.normalWS);
                half slope = saturate(1.0h - max(dot(nWS, half3(0.0h, 1.0h, 0.0h)), 0.0h));
                half triFactor = smoothstep(_TriplanarSlopeStart, _TriplanarSlopeEnd, slope);

                // Steep slopes naturally reveal Layer 3 (wet dark basalt triplanar)
                c0.w = max(c0.w, triFactor * 0.88h);
                half reNorm = 1.0h / max(c0.x + c0.y + c0.z + c0.w + c1.x + c1.y, 0.001h);
                c0 *= reNorm;
                c1 *= reNorm;

                // Macro noise for anti-tiling and organic landscape tonal shifts
                float2 macroUV = input.positionWS.xz * _MacroScale;
                half macroA = ValueNoiseVM(macroUV);
                half macroB = ValueNoiseVM(RotateUV(macroUV * 2.13, 0.7071, 0.7071) + 7.3);
                half macroN = saturate(macroA * 0.65h + macroB * 0.35h);
                half antiTile = _AntiTileMix * smoothstep(0.20h, 0.80h, macroN);

                half3 alb[6];
                half3 nrm[6];
                half  lum[6];

                SampleAntiTiledLayer(TEXTURE2D_ARGS(_Layer0Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer0Normal, sampler_Layer0Map), input.positionWS.xz, _Layer0Scale, antiTile, _NormalStrength, alb[0], nrm[0]);
                SampleAntiTiledLayer(TEXTURE2D_ARGS(_Layer1Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer1Normal, sampler_Layer0Map), input.positionWS.xz, _Layer1Scale, antiTile, _NormalStrength, alb[1], nrm[1]);
                SampleAntiTiledLayer(TEXTURE2D_ARGS(_Layer2Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer2Normal, sampler_Layer0Map), input.positionWS.xz, _Layer2Scale, antiTile, _NormalStrength, alb[2], nrm[2]);
                SampleTriplanarLayer(TEXTURE2D_ARGS(_Layer3Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer3Normal, sampler_Layer0Map), input.positionWS, nWS, _Layer3Scale, antiTile, _NormalStrength * 1.12h, alb[3], nrm[3]);
                SampleAntiTiledLayer(TEXTURE2D_ARGS(_Layer4Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer4Normal, sampler_Layer0Map), input.positionWS.xz, _Layer4Scale, antiTile, _NormalStrength, alb[4], nrm[4]);
                SampleAntiTiledLayer(TEXTURE2D_ARGS(_Layer5Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer5Normal, sampler_Layer0Map), input.positionWS.xz, _Layer5Scale, antiTile, _NormalStrength, alb[5], nrm[5]);

                alb[0] *= _Layer0Tint.rgb;
                alb[1] *= _Layer1Tint.rgb;
                alb[2] *= _Layer2Tint.rgb;
                alb[3] *= _Layer3Tint.rgb;
                alb[4] *= _Layer4Tint.rgb;
                alb[5] *= _Layer5Tint.rgb;

                [unroll]
                for (int i = 0; i < 6; i++)
                    lum[i] = VMLuma(alb[i]);

                half h0 = lum[0] * _HeightBlend + c0.x * 2.0h;
                half h1 = lum[1] * _HeightBlend + c0.y * 2.0h;
                half h2 = lum[2] * _HeightBlend + c0.z * 2.0h;
                half h3 = lum[3] * _HeightBlend + c0.w * 2.0h;
                half h4 = lum[4] * _HeightBlend + c1.x * 2.0h;
                half h5 = lum[5] * _HeightBlend + c1.y * 2.0h;

                half hMax = max(max(max(h0, h1), max(h2, h3)), max(h4, h5)) - _BlendDepth;

                half4 b0 = half4(
                    max(h0 - hMax, 0.0h) * saturate(c0.x * 10.0h),
                    max(h1 - hMax, 0.0h) * saturate(c0.y * 10.0h),
                    max(h2 - hMax, 0.0h) * saturate(c0.z * 10.0h),
                    max(h3 - hMax, 0.0h) * saturate(c0.w * 10.0h));
                half2 b1 = half2(
                    max(h4 - hMax, 0.0h) * saturate(c1.x * 10.0h),
                    max(h5 - hMax, 0.0h) * saturate(c1.y * 10.0h));

                half bSum = b0.x + b0.y + b0.z + b0.w + b1.x + b1.y;
                half invB = 1.0h / max(bSum, 0.0001h);
                b0 *= invB;
                b1 *= invB;

                half3 albedo = alb[0] * b0.x + alb[1] * b0.y + alb[2] * b0.z + alb[3] * b0.w
                             + alb[4] * b1.x + alb[5] * b1.y;

                half3 normalTS = normalize(
                    nrm[0] * b0.x + nrm[1] * b0.y + nrm[2] * b0.z + nrm[3] * b0.w
                  + nrm[4] * b1.x + nrm[5] * b1.y
                  + half3(0.0h, 0.0h, 0.001h));

                half smoothness =
                    _Layer0Smoothness * b0.x + _Layer1Smoothness * b0.y + _Layer2Smoothness * b0.z + _Layer3Smoothness * b0.w
                  + _Layer4Smoothness * b1.x + _Layer5Smoothness * b1.y;

                // Subtle macro warm/cool variation + optional vertex color tint
                half3 macroTint = lerp(_MacroCoolColor.rgb, _MacroWarmColor.rgb, macroN);
                half macroVal = lerp(1.0h - _MacroStrength, 1.0h + _MacroStrength, macroN);
                half3 vTint = max(input.color.rgb * 2.2h, half3(0.45h, 0.50h, 0.46h));
                albedo *= macroTint * macroVal * lerp(half3(1.0h, 1.0h, 1.0h), vTint, _VertexTintStrength) * _BaseColor.rgb;

                // Wet acid shoreline band & iridescent cyan/emerald puddle sheen near low Y
                float heightAboveAcid = input.positionWS.y - _AcidLevelY;
                half shoreWet = saturate(1.0h - heightAboveAcid / max(_ShoreWetHeight, 0.1h));
                half mudWet = saturate(b1.x * 1.15h);
                half wetMask = saturate(max(shoreWet * 0.92h, mudWet * 0.85h));

                half puddleNoise = ValueNoiseVM(input.positionWS.xz * _PuddleScale) * 0.65h
                                 + ValueNoiseVM(input.positionWS.xz * (_PuddleScale * 2.37) + 4.1) * 0.35h;
                half flatMask = saturate(1.0h - slope * 4.5h);
                half puddleMask = smoothstep(_PuddleThreshold - 0.08h, _PuddleThreshold + 0.08h, puddleNoise) * wetMask * flatMask;

                albedo *= lerp(1.0h, 1.0h - _WetnessDarken, wetMask);
                normalTS = normalize(lerp(normalTS, half3(0.0h, 0.0h, 1.0h), puddleMask * 0.86h));
                smoothness = saturate(smoothness + wetMask * _WetnessSmoothness);
                smoothness = lerp(smoothness, 0.62h, puddleMask);
                smoothness = min(smoothness, lerp(1.0h, 0.62h, saturate(max(wetMask, puddleMask))));

                // Subtle Fresnel iridescent cyan/emerald sheen on acid mud & puddles
                half3x3 tangentToWorld = BuildSafeTBN(nWS, input.tangentWS);
                half3 worldNormal = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndotv = saturate(dot(worldNormal, viewDirWS));
                half fresnel = pow(1.0h - ndotv, 3.2h);
                half iridWave = 0.5h + 0.5h * sin(macroN * 6.28318h + _Time.y * 0.45h + puddleNoise * 4.0h);
                half3 iridColor = lerp(_AcidMudIridescence.rgb, half3(0.18h, 0.78h, 0.98h), iridWave * 0.55h);
                half iridMask = saturate(max(puddleMask, mudWet * shoreWet * 0.75h));
                half3 emission = iridColor * (fresnel * iridMask * _IridescenceStrength);

                // Subtle bioluminescent leaf glint on Layer 5
                half leafMask = b1.y;
                emission += _Layer5Tint.rgb * (leafMask * _CrystalLeafGlow * (0.72h + 0.28h * sin(_Time.y * 1.1h + macroN * 5.0h)));

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = saturate(albedo);
                surfaceData.metallic = iridMask * 0.04h;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = normalTS;
                surfaceData.emission = emission;
                surfaceData.occlusion = lerp(1.0h, saturate(input.color.a), _AOStrength);
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.tangentToWorld = tangentToWorld;
                inputData.normalWS = worldNormal;
                inputData.viewDirectionWS = viewDirWS;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                inputData.shadowCoord = input.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.vertexLighting = half3(0.0h, 0.0h, 0.0h);
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1.0h;
                return color;
            }
            ENDHLSL
        }

        // SRP-Batcher-safe ShadowCaster sharing identical UnityPerMaterial CBUFFER.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex PDShadowVert
            #pragma fragment PDShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct PDShadowAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PDShadowVaryings { float4 positionCS : SV_POSITION; };

            PDShadowVaryings PDShadowVert(PDShadowAttributes input)
            {
                PDShadowVaryings o = (PDShadowVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
                return o;
            }

            half4 PDShadowFrag(PDShadowVaryings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex PDDepthVert
            #pragma fragment PDDepthFrag
            #pragma multi_compile_instancing

            struct PDDepthAttributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PDDepthVaryings { float4 positionCS : SV_POSITION; };

            PDDepthVaryings PDDepthVert(PDDepthAttributes input)
            {
                PDDepthVaryings o = (PDDepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half PDDepthFrag(PDDepthVaryings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex PDDepthNormalsVert
            #pragma fragment PDDepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct PDDNAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PDDNVaryings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            PDDNVaryings PDDepthNormalsVert(PDDNAttributes input)
            {
                PDDNVaryings o = (PDDNVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            void PDDepthNormalsFrag(PDDNVaryings input, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
            #if defined(_GBUFFER_NORMALS_OCT)
                float3 n = normalize(input.normalWS + float3(0.0, 1e-5, 0.0));
                float2 oct = PackNormalOctQuadEncode(n);
                float2 remapped = saturate(oct * 0.5 + 0.5);
                outNormalWS = half4(PackFloat2To888(remapped), 0.0);
            #else
                outNormalWS = half4(NormalizeNormalPerPixel(input.normalWS + float3(0.0, 1e-5, 0.0)), 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
