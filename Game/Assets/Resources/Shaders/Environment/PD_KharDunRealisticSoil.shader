// Planet Discover · Fase 1 (Khar-Dûn) · Solo Realista AAA de 8 Camadas (SRP-Batcher-safe).
// Control maps:
//   _Control0 (RGBA): 0=Areia/Duna seca, 1=Terra rachada/deserto, 2=Cascalho/rocha fragmentada, 3=Rocha/falésia (triplanar)
//   _Control1 (RGBA): 4=Areia úmida/margem Oásis, 5=Grama/musgo árido orgânico, 6=Húmus/cinza de esporos, 7=Rocha escura/vulcânica/escombros
// Recursos:
//   - Height-blend nítido pelas luminâncias (sem cortes retos nem misturas lavadas).
//   - Anti-tiling macro com dupla escala rotacionada e variação tonal de baixa frequência.
//   - Projeção triplanar automática para encostas íngremes (dot(normalWS, up)).
//   - Molhamento/smoothness físico nas bordas do Oásis (camada 4).
//   - Único HLSLINCLUDE + CBUFFER_START(UnityPerMaterial) compartilhado em ForwardLit, ShadowCaster, DepthOnly e DepthNormals.
Shader "PlanetDiscover/KharDun/RealisticSoil"
{
    Properties
    {
        [MainTexture] _BaseMap("Base (fallback sombra/profundidade)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)

        [Header(Splat Maps)]
        _Control0("Control 0 (R=Sand G=Cracked B=Gravel A=Cliff)", 2D) = "red" {}
        _Control1("Control 1 (R=WetSand G=Grass B=SporeAsh A=Volcanic)", 2D) = "black" {}

        [Header(Layer 0 Areia Duna Seca)]
        _Layer0Map("Layer 0 Albedo", 2D) = "grey" {}
        [Normal] _Layer0Normal("Layer 0 Normal", 2D) = "bump" {}
        _Layer0Tint("Layer 0 Tint", Color) = (1.00, 0.90, 0.74, 1)
        _Layer0Scale("Layer 0 Meters/Tile", Float) = 6.5
        _Layer0Smoothness("Layer 0 Smoothness", Range(0,1)) = 0.14

        [Header(Layer 1 Terra Rachada)]
        _Layer1Map("Layer 1 Albedo", 2D) = "grey" {}
        [Normal] _Layer1Normal("Layer 1 Normal", 2D) = "bump" {}
        _Layer1Tint("Layer 1 Tint", Color) = (0.98, 0.88, 0.78, 1)
        _Layer1Scale("Layer 1 Meters/Tile", Float) = 6.0
        _Layer1Smoothness("Layer 1 Smoothness", Range(0,1)) = 0.12

        [Header(Layer 2 Cascalho Fragmentado)]
        _Layer2Map("Layer 2 Albedo", 2D) = "grey" {}
        [Normal] _Layer2Normal("Layer 2 Normal", 2D) = "bump" {}
        _Layer2Tint("Layer 2 Tint", Color) = (0.92, 0.85, 0.76, 1)
        _Layer2Scale("Layer 2 Meters/Tile", Float) = 4.6
        _Layer2Smoothness("Layer 2 Smoothness", Range(0,1)) = 0.18

        [Header(Layer 3 Rocha Falesia Triplanar)]
        _Layer3Map("Layer 3 Albedo", 2D) = "grey" {}
        [Normal] _Layer3Normal("Layer 3 Normal", 2D) = "bump" {}
        _Layer3Tint("Layer 3 Tint", Color) = (0.86, 0.78, 0.70, 1)
        _Layer3Scale("Layer 3 Meters/Tile", Float) = 7.4
        _Layer3Smoothness("Layer 3 Smoothness", Range(0,1)) = 0.24

        [Header(Layer 4 Areia Umida Oasis)]
        _Layer4Map("Layer 4 Albedo", 2D) = "grey" {}
        [Normal] _Layer4Normal("Layer 4 Normal", 2D) = "bump" {}
        _Layer4Tint("Layer 4 Tint", Color) = (0.82, 0.78, 0.68, 1)
        _Layer4Scale("Layer 4 Meters/Tile", Float) = 5.2
        _Layer4Smoothness("Layer 4 Smoothness", Range(0,1)) = 0.62

        [Header(Layer 5 Grama Musgo Arido)]
        _Layer5Map("Layer 5 Albedo", 2D) = "grey" {}
        [Normal] _Layer5Normal("Layer 5 Normal", 2D) = "bump" {}
        _Layer5Tint("Layer 5 Tint", Color) = (0.58, 0.78, 0.44, 1)
        _Layer5Scale("Layer 5 Meters/Tile", Float) = 3.8
        _Layer5Smoothness("Layer 5 Smoothness", Range(0,1)) = 0.16

        [Header(Layer 6 Humus Cinza Esporos)]
        _Layer6Map("Layer 6 Albedo", 2D) = "grey" {}
        [Normal] _Layer6Normal("Layer 6 Normal", 2D) = "bump" {}
        _Layer6Tint("Layer 6 Tint", Color) = (0.56, 0.50, 0.64, 1)
        _Layer6Scale("Layer 6 Meters/Tile", Float) = 5.0
        _Layer6Smoothness("Layer 6 Smoothness", Range(0,1)) = 0.14

        [Header(Layer 7 Rocha Escura Vulcanica)]
        _Layer7Map("Layer 7 Albedo", 2D) = "grey" {}
        [Normal] _Layer7Normal("Layer 7 Normal", 2D) = "bump" {}
        _Layer7Tint("Layer 7 Tint", Color) = (0.34, 0.32, 0.36, 1)
        _Layer7Scale("Layer 7 Meters/Tile", Float) = 5.8
        _Layer7Smoothness("Layer 7 Smoothness", Range(0,1)) = 0.28

        [Header(Height Blend Anti Tiling Triplanar Wetness)]
        _NormalStrength("Normal Strength", Range(0,2)) = 0.92
        _HeightBlend("Height Blend Contrast", Range(0.2,4.0)) = 1.65
        _BlendDepth("Height Blend Depth", Range(0.03,0.6)) = 0.18
        _AntiTileMix("Anti-Tiling Dual Scale Mix", Range(0,1)) = 0.48
        _MacroScale("Macro Variation Scale (1/m)", Float) = 0.024
        _MacroStrength("Macro Variation Strength", Range(0,0.6)) = 0.28
        _MacroWarmColor("Macro Warm Tint", Color) = (1.06, 0.98, 0.90, 1)
        _MacroCoolColor("Macro Cool Tint", Color) = (0.90, 0.93, 1.02, 1)
        _TriplanarSlopeStart("Slope Triplanar Start (1-up)", Range(0.05,0.6)) = 0.18
        _TriplanarSlopeEnd("Slope Triplanar End (1-up)", Range(0.2,0.95)) = 0.52
        _WetnessDarken("Oasis Wetness Darken", Range(0,0.6)) = 0.28
        _WetnessSmoothness("Oasis Wetness Smoothness Boost", Range(0,0.5)) = 0.28
        _AOStrength("Vertex Alpha AO Strength", Range(0,1)) = 0.72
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
        TEXTURE2D(_Layer6Map);
        TEXTURE2D(_Layer6Normal);
        TEXTURE2D(_Layer7Map);
        TEXTURE2D(_Layer7Normal);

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
            half4 _Layer6Tint;
            float _Layer6Scale;
            half _Layer6Smoothness;
            half4 _Layer7Tint;
            float _Layer7Scale;
            half _Layer7Smoothness;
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
            half _WetnessDarken;
            half _WetnessSmoothness;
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
            #pragma vertex SoilVert
            #pragma fragment SoilFrag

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

            half SoilLuma(half3 c)
            {
                return dot(c, half3(0.299h, 0.587h, 0.114h));
            }

            float2 RotateUV(float2 uv, float cosA, float sinA)
            {
                return float2(cosA * uv.x - sinA * uv.y, sinA * uv.x + cosA * uv.y);
            }

            half HashSoil(float2 p)
            {
                float h = dot(p, float2(127.1, 311.7));
                return frac(sin(h) * 43758.5453);
            }

            half ValueNoiseSoil(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                half a = HashSoil(i);
                half b = HashSoil(i + float2(1.0, 0.0));
                half c = HashSoil(i + float2(0.0, 1.0));
                half d = HashSoil(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            void SampleAntiTiledLayer(
                TEXTURE2D_PARAM(albedoTex, smp),
                TEXTURE2D_PARAM(normalTex, nsmp),
                float2 worldXZ,
                float2 ddxXZ,
                float2 ddyXZ,
                float metersPerTile,
                half antiTileBlend,
                half normalScale,
                out half3 albedo,
                out half3 normalTS)
            {
                float invS = 1.0 / max(metersPerTile, 0.25);
                float2 uvA = worldXZ * invS;
                float2 uvB = RotateUV(uvA, 0.81915, 0.57358) * 0.47 + float2(0.37, 0.61);

                float2 ddxA = ddxXZ * invS;
                float2 ddyA = ddyXZ * invS;
                float2 ddxB = RotateUV(ddxA, 0.81915, 0.57358) * 0.47;
                float2 ddyB = RotateUV(ddyA, 0.81915, 0.57358) * 0.47;

                half3 a0 = SAMPLE_TEXTURE2D_GRAD(albedoTex, smp, uvA, ddxA, ddyA).rgb;
                half3 a1 = SAMPLE_TEXTURE2D_GRAD(albedoTex, smp, uvB, ddxB, ddyB).rgb;
                albedo = lerp(a0, a1, antiTileBlend);

                half3 n0 = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normalTex, nsmp, uvA, ddxA, ddyA), normalScale);
                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normalTex, nsmp, uvB, ddxB, ddyB), normalScale);
                normalTS = normalize(lerp(n0, n1, antiTileBlend) + half3(0.0h, 0.0h, 0.001h));
            }

            void SampleTriplanarLayer(
                TEXTURE2D_PARAM(albedoTex, smp),
                TEXTURE2D_PARAM(normalTex, nsmp),
                float3 posWS,
                float3 ddxPos,
                float3 ddyPos,
                half3 nWS,
                float metersPerTile,
                half normalScale,
                out half3 albedo,
                out half3 worldNormalOut)
            {
                float invS = 1.0 / max(metersPerTile, 0.25);
                half3 blend = abs(nWS);
                blend = pow(max(blend, half3(0.001h, 0.001h, 0.001h)), 4.0h);
                blend /= max(blend.x + blend.y + blend.z, 0.001h);

                float2 uvX = posWS.zy * invS;
                float2 uvY = posWS.xz * invS;
                float2 uvZ = posWS.xy * invS;

                float2 ddxX = ddxPos.zy * invS; float2 ddyX = ddyPos.zy * invS;
                float2 ddxY = ddxPos.xz * invS; float2 ddyY = ddyPos.xz * invS;
                float2 ddxZ = ddxPos.xy * invS; float2 ddyZ = ddyPos.xy * invS;

                half3 cx = SAMPLE_TEXTURE2D_GRAD(albedoTex, smp, uvX, ddxX, ddyX).rgb;
                half3 cy = SAMPLE_TEXTURE2D_GRAD(albedoTex, smp, uvY, ddxY, ddyY).rgb;
                half3 cz = SAMPLE_TEXTURE2D_GRAD(albedoTex, smp, uvZ, ddxZ, ddyZ).rgb;
                albedo = cx * blend.x + cy * blend.y + cz * blend.z;

                half3 tnX = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normalTex, nsmp, uvX, ddxX, ddyX), normalScale);
                half3 tnY = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normalTex, nsmp, uvY, ddxY, ddyY), normalScale);
                half3 tnZ = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normalTex, nsmp, uvZ, ddxZ, ddyZ), normalScale);

                // Whiteout world-space triplanar normal blending (sign-safe on vertical cliffs).
                tnX = half3(tnX.xy + nWS.zy, abs(tnX.z) * nWS.x);
                tnY = half3(tnY.xy + nWS.xz, abs(tnY.z) * nWS.y);
                tnZ = half3(tnZ.xy + nWS.xy, abs(tnZ.z) * nWS.z);

                worldNormalOut = normalize(
                    tnX.zyx * blend.x + tnY.xzy * blend.y + tnZ.xyz * blend.z + half3(0.0h, 0.0001h, 0.0h));
            }

            Varyings SoilVert(Attributes input)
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

            half4 SoilFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 ctrlUV = TRANSFORM_TEX(input.uv, _Control0);
                half4 c0 = max(SAMPLE_TEXTURE2D(_Control0, sampler_Control0, ctrlUV), 0.0h);
                half4 c1 = max(SAMPLE_TEXTURE2D(_Control1, sampler_Control0, ctrlUV), 0.0h);

                half totalW = c0.x + c0.y + c0.z + c0.w + c1.x + c1.y + c1.z + c1.w;
                if (totalW < 0.001h)
                {
                    c0 = half4(1.0h, 0.0h, 0.0h, 0.0h);
                    c1 = half4(0.0h, 0.0h, 0.0h, 0.0h);
                    totalW = 1.0h;
                }
                half invTotalW = 1.0h / totalW;
                c0 *= invTotalW;
                c1 *= invTotalW;

                half3 nWS = NormalizeNormalPerPixel(input.normalWS);
                half slope = saturate(1.0h - max(dot(nWS, half3(0.0h, 1.0h, 0.0h)), 0.0h));
                half triFactor = smoothstep(_TriplanarSlopeStart, _TriplanarSlopeEnd, slope);

                // Encostas íngremes naturalmente reforçam a camada 3 (rocha/falésia triplanar)
                c0.w = max(c0.w, triFactor * 0.85h);
                half reNorm = 1.0h / max(c0.x + c0.y + c0.z + c0.w + c1.x + c1.y + c1.z + c1.w, 0.001h);
                c0 *= reNorm;
                c1 *= reNorm;

                // Ruído macro para anti-tiling e variação geológica de baixa frequência
                float2 macroUV = input.positionWS.xz * _MacroScale;
                half macroA = ValueNoiseSoil(macroUV);
                half macroB = ValueNoiseSoil(RotateUV(macroUV * 2.13, 0.7071, 0.7071) + 7.3);
                half macroN = saturate(macroA * 0.65h + macroB * 0.35h);
                half antiTile = _AntiTileMix * smoothstep(0.20h, 0.80h, macroN);

                // Precompute world-space derivatives outside dynamic branches so mip selection stays exact.
                float2 ddxXZ = ddx(input.positionWS.xz);
                float2 ddyXZ = ddy(input.positionWS.xz);
                float3 ddxPos = ddx(input.positionWS);
                float3 ddyPos = ddy(input.positionWS);

                half3 alb[8];
                half3 nrm[8];
                half  lum[8];
                [unroll]
                for (int initIdx = 0; initIdx < 8; initIdx++)
                {
                    alb[initIdx] = half3(0.0h, 0.0h, 0.0h);
                    nrm[initIdx] = half3(0.0h, 0.0h, 1.0h);
                }
                half3 layer3WorldN = nWS;
                half3 layer7WorldN = nWS;
                half layer7TriW = 0.0h;

                UNITY_BRANCH if (c0.x > 0.002h)
                    SampleAntiTiledLayer(TEXTURE2D_ARGS(_Layer0Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer0Normal, sampler_Layer0Map), input.positionWS.xz, ddxXZ, ddyXZ, _Layer0Scale, antiTile, _NormalStrength, alb[0], nrm[0]);
                UNITY_BRANCH if (c0.y > 0.002h)
                    SampleAntiTiledLayer(TEXTURE2D_ARGS(_Layer1Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer1Normal, sampler_Layer0Map), input.positionWS.xz, ddxXZ, ddyXZ, _Layer1Scale, antiTile, _NormalStrength, alb[1], nrm[1]);
                UNITY_BRANCH if (c0.z > 0.002h)
                    SampleAntiTiledLayer(TEXTURE2D_ARGS(_Layer2Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer2Normal, sampler_Layer0Map), input.positionWS.xz, ddxXZ, ddyXZ, _Layer2Scale, antiTile, _NormalStrength, alb[2], nrm[2]);

                // Layer 3 (rocha/falésia): triplanar contínuo Whiteout WS para zero estiramento em encostas
                UNITY_BRANCH if (c0.w > 0.002h)
                    SampleTriplanarLayer(TEXTURE2D_ARGS(_Layer3Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer3Normal, sampler_Layer0Map), input.positionWS, ddxPos, ddyPos, nWS, _Layer3Scale, _NormalStrength * 1.1h, alb[3], layer3WorldN);

                UNITY_BRANCH if (c1.x > 0.002h)
                    SampleAntiTiledLayer(TEXTURE2D_ARGS(_Layer4Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer4Normal, sampler_Layer0Map), input.positionWS.xz, ddxXZ, ddyXZ, _Layer4Scale, antiTile, _NormalStrength, alb[4], nrm[4]);
                UNITY_BRANCH if (c1.y > 0.002h)
                    SampleAntiTiledLayer(TEXTURE2D_ARGS(_Layer5Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer5Normal, sampler_Layer0Map), input.positionWS.xz, ddxXZ, ddyXZ, _Layer5Scale, antiTile, _NormalStrength, alb[5], nrm[5]);
                UNITY_BRANCH if (c1.z > 0.002h)
                    SampleAntiTiledLayer(TEXTURE2D_ARGS(_Layer6Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer6Normal, sampler_Layer0Map), input.positionWS.xz, ddxXZ, ddyXZ, _Layer6Scale, antiTile, _NormalStrength, alb[6], nrm[6]);

                // Layer 7 (vulcânica/escombros): reforçada com triplanar Whiteout WS em inclinações
                UNITY_BRANCH if (c1.w > 0.002h)
                {
                    half3 alb7P = half3(0.0h, 0.0h, 0.0h);
                    half3 nrm7P = half3(0.0h, 0.0h, 1.0h);
                    half3 alb7T = half3(0.0h, 0.0h, 0.0h);
                    half3 nrm7TWS = nWS;
                    UNITY_BRANCH if (triFactor < 0.998h)
                        SampleAntiTiledLayer(TEXTURE2D_ARGS(_Layer7Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer7Normal, sampler_Layer0Map), input.positionWS.xz, ddxXZ, ddyXZ, _Layer7Scale, antiTile, _NormalStrength, alb7P, nrm7P);
                    UNITY_BRANCH if (triFactor > 0.002h)
                        SampleTriplanarLayer(TEXTURE2D_ARGS(_Layer7Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer7Normal, sampler_Layer0Map), input.positionWS, ddxPos, ddyPos, nWS, _Layer7Scale, _NormalStrength, alb7T, nrm7TWS);
                    alb[7] = lerp(alb7P, alb7T, triFactor);
                    nrm[7] = nrm7P;
                    layer7WorldN = nrm7TWS;
                    layer7TriW = triFactor;
                }

                alb[0] *= _Layer0Tint.rgb;
                alb[1] *= _Layer1Tint.rgb;
                alb[2] *= _Layer2Tint.rgb;
                alb[3] *= _Layer3Tint.rgb;
                alb[4] *= _Layer4Tint.rgb;
                alb[5] *= _Layer5Tint.rgb;
                alb[6] *= _Layer6Tint.rgb;
                alb[7] *= _Layer7Tint.rgb;

                [unroll]
                for (int i = 0; i < 8; i++)
                    lum[i] = SoilLuma(alb[i]);

                // Height-blend suave e nítido nas frestas (evita transições lineares)
                half h0 = lum[0] * _HeightBlend + c0.x * 2.0h;
                half h1 = lum[1] * _HeightBlend + c0.y * 2.0h;
                half h2 = lum[2] * _HeightBlend + c0.z * 2.0h;
                half h3 = lum[3] * _HeightBlend + c0.w * 2.0h;
                half h4 = lum[4] * _HeightBlend + c1.x * 2.0h;
                half h5 = lum[5] * _HeightBlend + c1.y * 2.0h;
                half h6 = lum[6] * _HeightBlend + c1.z * 2.0h;
                half h7 = lum[7] * _HeightBlend + c1.w * 2.0h;

                half hMax = max(max(max(h0, h1), max(h2, h3)), max(max(h4, h5), max(h6, h7))) - _BlendDepth;

                half4 b0 = half4(
                    max(h0 - hMax, 0.0h) * saturate(c0.x * 10.0h) * (c0.x > 0.002h ? 1.0h : 0.0h),
                    max(h1 - hMax, 0.0h) * saturate(c0.y * 10.0h) * (c0.y > 0.002h ? 1.0h : 0.0h),
                    max(h2 - hMax, 0.0h) * saturate(c0.z * 10.0h) * (c0.z > 0.002h ? 1.0h : 0.0h),
                    max(h3 - hMax, 0.0h) * saturate(c0.w * 10.0h) * (c0.w > 0.002h ? 1.0h : 0.0h));
                half4 b1 = half4(
                    max(h4 - hMax, 0.0h) * saturate(c1.x * 10.0h) * (c1.x > 0.002h ? 1.0h : 0.0h),
                    max(h5 - hMax, 0.0h) * saturate(c1.y * 10.0h) * (c1.y > 0.002h ? 1.0h : 0.0h),
                    max(h6 - hMax, 0.0h) * saturate(c1.z * 10.0h) * (c1.z > 0.002h ? 1.0h : 0.0h),
                    max(h7 - hMax, 0.0h) * saturate(c1.w * 10.0h) * (c1.w > 0.002h ? 1.0h : 0.0h));

                half bSum = b0.x + b0.y + b0.z + b0.w + b1.x + b1.y + b1.z + b1.w;
                half invB = 1.0h / max(bSum, 0.0001h);
                b0 *= invB;
                b1 *= invB;

                half3 albedo = alb[0] * b0.x + alb[1] * b0.y + alb[2] * b0.z + alb[3] * b0.w
                             + alb[4] * b1.x + alb[5] * b1.y + alb[6] * b1.z + alb[7] * b1.w;

                half w7Planar = b1.w * (1.0h - layer7TriW);
                half w7Tri    = b1.w * layer7TriW;
                half planarWeightSum = max(b0.x + b0.y + b0.z + b1.x + b1.y + b1.z + w7Planar, 0.0001h);
                half3 planarNormalTS = normalize(
                    (nrm[0] * b0.x + nrm[1] * b0.y + nrm[2] * b0.z
                   + nrm[4] * b1.x + nrm[5] * b1.y + nrm[6] * b1.z + nrm[7] * w7Planar) / planarWeightSum
                   + half3(0.0h, 0.0h, 0.001h));

                half smoothness =
                    _Layer0Smoothness * b0.x + _Layer1Smoothness * b0.y + _Layer2Smoothness * b0.z + _Layer3Smoothness * b0.w
                  + _Layer4Smoothness * b1.x + _Layer5Smoothness * b1.y + _Layer6Smoothness * b1.z + _Layer7Smoothness * b1.w;

                // Variação macro quente/fria para escala cinematográfica
                half3 macroTint = lerp(_MacroCoolColor.rgb, _MacroWarmColor.rgb, macroN);
                half macroVal = lerp(1.0h - _MacroStrength, 1.0h + _MacroStrength, macroN);
                albedo *= macroTint * macroVal * _BaseColor.rgb;

                // Molhamento realista nas margens do Oásis (camada 4)
                half wetMask = saturate(b1.x * 1.15h);
                albedo *= lerp(1.0h, 1.0h - _WetnessDarken, wetMask);
                smoothness = saturate(smoothness + wetMask * _WetnessSmoothness);

                float tangentSignF = input.tangentWS.w;
                float3 bitangentWS = tangentSignF * cross(nWS, input.tangentWS.xyz);
                half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangentWS, nWS);
                half3 planarWorldN = NormalizeNormalPerPixel(TransformTangentToWorld(planarNormalTS, tangentToWorld));
                half triWeightSum = b0.w + w7Tri;
                half3 triWorldN = normalize(layer3WorldN * b0.w + layer7WorldN * w7Tri + nWS * 0.0001h);
                half3 worldNormal = NormalizeNormalPerPixel(lerp(planarWorldN, triWorldN, saturate(triWeightSum)));

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = saturate(albedo);
                surfaceData.metallic = 0.0h;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.emission = half3(0.0h, 0.0h, 0.0h);
                surfaceData.occlusion = lerp(1.0h, saturate(input.color.a), _AOStrength);
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.tangentToWorld = tangentToWorld;
                inputData.normalWS = worldNormal;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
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

        // Passes próprios SRP-Batcher-safe compartilhando o mesmo UnityPerMaterial do ForwardLit.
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
            #pragma fragment PDDepthFragEmpty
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
            half4 PDDepthFragEmpty(PDShadowVaryings input) : SV_Target { return 0; }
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
