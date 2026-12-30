// Planet Discover - Fase 2 (Aquatic Mode 2.5D) - Rocha Abissal AAA de 4 Camadas (SRP-Batcher-safe).
// Layers:
//   _Control0 (RGBA): 0=Flooded Anu Stone/Basalt, 1=Calcified Coral/Reef, 2=Abyssal Silt/Sediment, 3=Bioluminescent Algae
// Features:
//   - Full triplanar albedo + normal projection (tangent-free, crisp on vertical 2.5D walls and arches).
//   - Procedural triplanar height/normal fallback when _Control0 is unbound/black.
//   - Animated dual-wave underwater caustics projected onto upward-facing normals.
//   - Soft bioluminescent teal/emerald Fresnel rim glow + subtle pulsing algae veins.
//   - Wet low-roughness rock specular + depth-tinted underwater absorption & fog friendliness.
//   - Single HLSLINCLUDE + identical CBUFFER_START(UnityPerMaterial) across all 4 passes (#pragma target 4.5, zero UsePass).
Shader "PlanetDiscover/VaelMora/PD_VaelMoraAbyssRockAAA"
{
    Properties
    {
        [MainTexture] _BaseMap("Base (fallback shadow/depth)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)

        [Header(Optional Splat Map)]
        _Control0("Control 0 (R=Stone G=Coral B=Sediment A=BioAlgae)", 2D) = "black" {}

        [Header(Layer 0 Flooded Anu Stone Basalt)]
        _Layer0Map("Layer 0 Albedo", 2D) = "grey" {}
        [Normal] _Layer0Normal("Layer 0 Normal", 2D) = "bump" {}
        _Layer0Tint("Layer 0 Tint", Color) = (0.20, 0.28, 0.30, 1)
        _Layer0Scale("Layer 0 Meters/Tile", Float) = 4.4
        _Layer0Smoothness("Layer 0 Smoothness", Range(0, 1)) = 0.62

        [Header(Layer 1 Calcified Coral Reef)]
        _Layer1Map("Layer 1 Albedo", 2D) = "grey" {}
        [Normal] _Layer1Normal("Layer 1 Normal", 2D) = "bump" {}
        _Layer1Tint("Layer 1 Tint", Color) = (0.34, 0.56, 0.52, 1)
        _Layer1Scale("Layer 1 Meters/Tile", Float) = 3.6
        _Layer1Smoothness("Layer 1 Smoothness", Range(0, 1)) = 0.48

        [Header(Layer 2 Abyssal Silt Sediment)]
        _Layer2Map("Layer 2 Albedo", 2D) = "grey" {}
        [Normal] _Layer2Normal("Layer 2 Normal", 2D) = "bump" {}
        _Layer2Tint("Layer 2 Tint", Color) = (0.26, 0.34, 0.32, 1)
        _Layer2Scale("Layer 2 Meters/Tile", Float) = 5.2
        _Layer2Smoothness("Layer 2 Smoothness", Range(0, 1)) = 0.30

        [Header(Layer 3 Bioluminescent Algae Film)]
        _Layer3Map("Layer 3 Albedo", 2D) = "grey" {}
        [Normal] _Layer3Normal("Layer 3 Normal", 2D) = "bump" {}
        _Layer3Tint("Layer 3 Tint", Color) = (0.14, 0.62, 0.52, 1)
        _Layer3Scale("Layer 3 Meters/Tile", Float) = 4.0
        _Layer3Smoothness("Layer 3 Smoothness", Range(0, 1)) = 0.72

        [Header(Triplanar Blending)]
        _NormalStrength("Normal Strength", Range(0, 2)) = 1.05
        _HeightBlend("Height Blend Contrast", Range(0.2, 4.0)) = 1.45
        _BlendDepth("Height Blend Depth", Range(0.03, 0.6)) = 0.22
        _TriplanarSharpness("Triplanar Sharpness", Range(1.0, 8.0)) = 4.0
        _WetSmoothnessBoost("Wet Specular Smoothness Boost", Range(0, 0.4)) = 0.14

        [Header(Animated Underwater Caustics)]
        _CausticsColor("Caustics Color", Color) = (0.42, 0.98, 0.88, 1)
        _CausticsScale("Caustics Scale (1/m)", Float) = 0.24
        _CausticsSpeed("Caustics Speed", Float) = 0.55
        _CausticsIntensity("Caustics Intensity", Range(0, 2.5)) = 0.85
        _CausticsSharpness("Caustics Sharpness", Range(1.0, 8.0)) = 3.6

        [Header(Bioluminescent Rim And Depth Tint)]
        _BioRimColor("Bio Rim Glow Color", Color) = (0.12, 0.88, 0.76, 1)
        _BioRimPower("Bio Rim Fresnel Power", Range(1.0, 6.0)) = 2.8
        _BioRimIntensity("Bio Rim Intensity", Range(0, 2.0)) = 0.48
        _BioVeinIntensity("Bio Algae Vein Emission", Range(0, 2.0)) = 0.36
        _BioPulseSpeed("Bio Pulse Speed", Float) = 1.15
        _DepthRefY("Depth Tint Reference Y", Float) = -400.0
        _DepthFadeDistance("Depth Fade Distance (m)", Float) = 72.0
        _DeepTintColor("Deep Abyss Tint Color", Color) = (0.06, 0.18, 0.22, 1)
        _DepthTintStrength("Depth Tint Strength", Range(0, 0.85)) = 0.42
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_Control0); SAMPLER(sampler_Control0);

        TEXTURE2D(_Layer0Map); SAMPLER(sampler_Layer0Map);
        TEXTURE2D(_Layer0Normal);
        TEXTURE2D(_Layer1Map);
        TEXTURE2D(_Layer1Normal);
        TEXTURE2D(_Layer2Map);
        TEXTURE2D(_Layer2Normal);
        TEXTURE2D(_Layer3Map);
        TEXTURE2D(_Layer3Normal);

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
            half _NormalStrength;
            half _HeightBlend;
            half _BlendDepth;
            half _TriplanarSharpness;
            half _WetSmoothnessBoost;
            half4 _CausticsColor;
            float _CausticsScale;
            float _CausticsSpeed;
            half _CausticsIntensity;
            half _CausticsSharpness;
            half4 _BioRimColor;
            half _BioRimPower;
            half _BioRimIntensity;
            half _BioVeinIntensity;
            float _BioPulseSpeed;
            float _DepthRefY;
            float _DepthFadeDistance;
            half4 _DeepTintColor;
            half _DepthTintStrength;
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
            #pragma vertex AbyssVert
            #pragma fragment AbyssFrag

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
                half4  color      : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD5;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half AbyssLuma(half3 c)
            {
                return dot(c, half3(0.299h, 0.587h, 0.114h));
            }

            half HashAbyss(float2 p)
            {
                float h = dot(p, float2(127.1, 311.7));
                return frac(sin(h) * 43758.5453);
            }

            half NoiseAbyss(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                half a = HashAbyss(i);
                half b = HashAbyss(i + float2(1.0, 0.0));
                half c = HashAbyss(i + float2(0.0, 1.0));
                half d = HashAbyss(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Dual-wave animated underwater caustics lattice projected in world XZ.
            half SampleDualWaveCaustics(float2 worldXZ, float timeVal)
            {
                float2 uvA = worldXZ * _CausticsScale + float2(timeVal * 0.37, -timeVal * 0.24);
                float2 uvB = float2(worldXZ.x * 0.80 - worldXZ.y * 0.60, worldXZ.x * 0.60 + worldXZ.y * 0.80)
                           * (_CausticsScale * 1.29) + float2(-timeVal * 0.29, timeVal * 0.41);

                float wA = sin(uvA.x * 6.28318 + cos(uvA.y * 4.71238 + timeVal * 0.9))
                         + cos(uvA.y * 6.28318 + sin(uvA.x * 5.02655 - timeVal * 0.7));
                float wB = sin(uvB.x * 6.28318 - cos(uvB.y * 4.39823 - timeVal * 0.8))
                         + cos(uvB.y * 6.28318 + sin(uvB.x * 5.34071 + timeVal * 0.6));

                half ridgeA = 1.0h - saturate(abs((half)(wA * 0.5)));
                half ridgeB = 1.0h - saturate(abs((half)(wB * 0.5)));
                half pattern = ridgeA * ridgeB;
                return pow(saturate(pattern * 1.18h), _CausticsSharpness);
            }

            void SampleTriplanarAbyssLayer(
                TEXTURE2D_PARAM(albedoTex, smp),
                TEXTURE2D_PARAM(normalTex, nsmp),
                float3 posWS,
                half3 triWeights,
                float metersPerTile,
                half antiTileBlend,
                half normalScale,
                out half3 albedo,
                out half3 normalWSOffset)
            {
                float invS = 1.0 / max(metersPerTile, 0.25);
                float2 uvX = posWS.zy * invS;
                float2 uvY = posWS.xz * invS;
                float2 uvZ = posWS.xy * invS;
                float2 uvXB = float2(uvX.x * 0.81915 - uvX.y * 0.57358, uvX.x * 0.57358 + uvX.y * 0.81915) * 0.43 + float2(0.29, 0.63);
                float2 uvYB = float2(uvY.x * 0.81915 - uvY.y * 0.57358, uvY.x * 0.57358 + uvY.y * 0.81915) * 0.43 + float2(0.37, 0.61);
                float2 uvZB = float2(uvZ.x * 0.81915 - uvZ.y * 0.57358, uvZ.x * 0.57358 + uvZ.y * 0.81915) * 0.43 + float2(0.53, 0.19);

                half3 cx = lerp(SAMPLE_TEXTURE2D(albedoTex, smp, uvX).rgb, SAMPLE_TEXTURE2D(albedoTex, smp, uvXB).rgb, antiTileBlend);
                half3 cy = lerp(SAMPLE_TEXTURE2D(albedoTex, smp, uvY).rgb, SAMPLE_TEXTURE2D(albedoTex, smp, uvYB).rgb, antiTileBlend);
                half3 cz = lerp(SAMPLE_TEXTURE2D(albedoTex, smp, uvZ).rgb, SAMPLE_TEXTURE2D(albedoTex, smp, uvZB).rgb, antiTileBlend);
                albedo = cx * triWeights.x + cy * triWeights.y + cz * triWeights.z;

                half3 nx = lerp(UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvX), normalScale), UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvXB), normalScale), antiTileBlend);
                half3 ny = lerp(UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvY), normalScale), UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvYB), normalScale), antiTileBlend);
                half3 nz = lerp(UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvZ), normalScale), UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvZB), normalScale), antiTileBlend);

                // Tangent-free world-space normal perturbation blended by triplanar weights
                half3 offX = half3(0.0h, nx.y, nx.x);
                half3 offY = half3(ny.x, 0.0h, ny.y);
                half3 offZ = half3(nz.x, nz.y, 0.0h);
                normalWSOffset = offX * triWeights.x + offY * triWeights.y + offZ * triWeights.z;
            }

            Varyings AbyssVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(input.normalOS);

                output.positionCS = vp.positionCS;
                output.positionWS = vp.positionWS;
                output.uv = input.uv;
                output.normalWS = NormalizeNormalPerPixel(vn.normalWS);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(vp.positionCS.z);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vp);
            #endif
                return output;
            }

            half4 AbyssFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 nGeo = NormalizeNormalPerPixel(input.normalWS);
                half3 triW = pow(max(abs(nGeo), half3(0.001h, 0.001h, 0.001h)), _TriplanarSharpness);
                triW /= max(triW.x + triW.y + triW.z, 0.001h);

                float2 ctrlUV = TRANSFORM_TEX(input.uv, _Control0);
                half4 ctrl = max(SAMPLE_TEXTURE2D(_Control0, sampler_Control0, ctrlUV), 0.0h);
                half ctrlSum = ctrl.x + ctrl.y + ctrl.z + ctrl.w;

                // Depth below reference plane (supports labyrinth rooted at Y=-400)
                float depthMeters = max(0.0, _DepthRefY - input.positionWS.y);
                half depth01 = saturate(depthMeters / max(_DepthFadeDistance, 1.0));

                if (ctrlSum < 0.01h)
                {
                    // Procedural triplanar height/normal-based 4-layer blend fallback
                    half macroA = NoiseAbyss(input.positionWS.xy * 0.11 + input.positionWS.z * 0.07);
                    half macroB = NoiseAbyss(input.positionWS.xz * 0.09 + 7.4);
                    half ridge = 1.0h - abs(NoiseAbyss(input.positionWS.xy * 0.16 - 3.1) * 2.0h - 1.0h);

                    half upMask = saturate(nGeo.y * 0.5h + 0.5h);
                    half wStone = 0.52h + (1.0h - upMask) * 0.35h;
                    half wCoral = smoothstep(0.38h, 0.85h, nGeo.y + 0.25h) * (1.0h - depth01 * 0.65h) * (0.45h + 0.55h * macroA);
                    half wSediment = smoothstep(0.55h, 0.96h, nGeo.y) * (0.28h + 0.72h * depth01) * (0.40h + 0.60h * macroB);
                    half wBio = smoothstep(0.58h, 0.92h, ridge) * (0.35h + 0.65h * depth01);

                    ctrl = half4(wStone, wCoral, wSediment, wBio);
                    ctrlSum = max(ctrl.x + ctrl.y + ctrl.z + ctrl.w, 0.001h);
                }
                ctrl /= ctrlSum;

                half3 alb[4];
                half3 off[4];
                half  lum[4];

                half macroAntiA = NoiseAbyss(input.positionWS.xy * 0.065 + input.positionWS.z * 0.045);
                half macroAntiB = NoiseAbyss(input.positionWS.xz * 0.052 + 11.7);
                half antiTile = 0.42h * smoothstep(0.20h, 0.80h, saturate(macroAntiA * 0.6h + macroAntiB * 0.4h));

                SampleTriplanarAbyssLayer(TEXTURE2D_ARGS(_Layer0Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer0Normal, sampler_Layer0Map), input.positionWS, triW, _Layer0Scale, antiTile, _NormalStrength, alb[0], off[0]);
                SampleTriplanarAbyssLayer(TEXTURE2D_ARGS(_Layer1Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer1Normal, sampler_Layer0Map), input.positionWS, triW, _Layer1Scale, antiTile, _NormalStrength, alb[1], off[1]);
                SampleTriplanarAbyssLayer(TEXTURE2D_ARGS(_Layer2Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer2Normal, sampler_Layer0Map), input.positionWS, triW, _Layer2Scale, antiTile, _NormalStrength, alb[2], off[2]);
                SampleTriplanarAbyssLayer(TEXTURE2D_ARGS(_Layer3Map, sampler_Layer0Map), TEXTURE2D_ARGS(_Layer3Normal, sampler_Layer0Map), input.positionWS, triW, _Layer3Scale, antiTile, _NormalStrength, alb[3], off[3]);

                alb[0] *= _Layer0Tint.rgb;
                alb[1] *= _Layer1Tint.rgb;
                alb[2] *= _Layer2Tint.rgb;
                alb[3] *= _Layer3Tint.rgb;

                [unroll]
                for (int i = 0; i < 4; i++)
                    lum[i] = AbyssLuma(alb[i]);

                half h0 = lum[0] * _HeightBlend + ctrl.x * 2.0h;
                half h1 = lum[1] * _HeightBlend + ctrl.y * 2.0h;
                half h2 = lum[2] * _HeightBlend + ctrl.z * 2.0h;
                half h3 = lum[3] * _HeightBlend + ctrl.w * 2.0h;
                half hMax = max(max(h0, h1), max(h2, h3)) - _BlendDepth;

                half4 b = half4(
                    max(h0 - hMax, 0.0h) * saturate(ctrl.x * 10.0h),
                    max(h1 - hMax, 0.0h) * saturate(ctrl.y * 10.0h),
                    max(h2 - hMax, 0.0h) * saturate(ctrl.z * 10.0h),
                    max(h3 - hMax, 0.0h) * saturate(ctrl.w * 10.0h));
                b /= max(b.x + b.y + b.z + b.w, 0.0001h);

                half3 albedo = alb[0] * b.x + alb[1] * b.y + alb[2] * b.z + alb[3] * b.w;
                half3 worldOffset = off[0] * b.x + off[1] * b.y + off[2] * b.z + off[3] * b.w;
                half3 worldNormal = NormalizeNormalPerPixel(nGeo + worldOffset);

                // Depth-tinted underwater absorption keeping carved relief legible
                albedo = lerp(albedo, albedo * (_DeepTintColor.rgb * 2.2h), depth01 * _DepthTintStrength);
                albedo *= _BaseColor.rgb;

                // Wet low-roughness rock specular
                half smoothness =
                    _Layer0Smoothness * b.x + _Layer1Smoothness * b.y + _Layer2Smoothness * b.z + _Layer3Smoothness * b.w;
                smoothness = saturate(smoothness + _WetSmoothnessBoost * (1.0h - b.z * 0.6h));

                // Animated dual-wave caustics projected across ledges and steep 2.5D vertical walls
                half wallWrap = saturate(abs(worldNormal.y) + 0.35h * abs(worldNormal.x) + 0.22h * abs(worldNormal.z));
                half topBias = lerp(0.58h, 1.0h, saturate(worldNormal.y * 0.5h + 0.5h));
                half upFacing = smoothstep(0.05h, 0.85h, wallWrap) * topBias;
                half causticsDepthAtten = lerp(1.0h, 0.35h, depth01);
                float2 causticsProj = input.positionWS.xz + input.positionWS.y * (0.18 + 0.42 * abs(worldNormal.x) + 0.32 * abs(worldNormal.z));
                half caustics = SampleDualWaveCaustics(causticsProj, _Time.y * _CausticsSpeed);
                half3 causticsLight = _CausticsColor.rgb * (caustics * upFacing * causticsDepthAtten * _CausticsIntensity);

                // Bioluminescent teal/emerald Fresnel rim glow + pulsing algae veins
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndotv = saturate(dot(worldNormal, viewDirWS));
                half fresnel = pow(1.0h - ndotv, _BioRimPower);
                half pulse = 0.72h + 0.28h * sin(_Time.y * _BioPulseSpeed + input.positionWS.x * 0.12 + input.positionWS.y * 0.08);
                half3 rimGlow = _BioRimColor.rgb * (fresnel * _BioRimIntensity * pulse);
                half3 bioVein = _Layer3Tint.rgb * (b.w * _BioVeinIntensity * pulse * (0.55h + 0.45h * lum[3]));

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = saturate(albedo);
                surfaceData.metallic = 0.08h;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.emission = causticsLight + rimGlow + bioVein;
                surfaceData.occlusion = lerp(0.72h, 1.0h, saturate(input.color.a));
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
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
