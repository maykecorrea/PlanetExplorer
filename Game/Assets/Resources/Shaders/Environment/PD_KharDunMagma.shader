// Planet Discover · LUZ AAA · Lava da arena do boss (Khar-Dûn C, fenda de magma).
// Crosta de basalto escura e fosca + rachaduras derretidas (albedo escuro + ruído no mundo).
// Só o núcleo das rachaduras passa do limiar do bloom. Mesmo esqueleto do PD_KharDunCrystalFaceted
// (Forward+ / UniversalForward), que já roda neste renderer.
Shader "PlanetDiscover/KharDun/Magma"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo (rocha)", 2D) = "white" {}
        _CrustColor("Crosta (basalto)", Color) = (0.085,0.065,0.06,1)
        [HDR] _HotColor("Lava (núcleo)", Color) = (4.2,1.35,0.25,1)
        [HDR] _WarmColor("Borda morna", Color) = (0.9,0.18,0.03,1)
        _MoltenAmount("Quanto é lava (0-1)", Range(0,1)) = 0.55
        _EdgeWidth("Largura da borda morna", Range(0.01,0.5)) = 0.16
        _NoiseScale("Escala do ruído (1/m)", Range(0.02,2)) = 0.55
        _FlowSpeed("Velocidade do fluxo", Range(0,1)) = 0.06
        _PulseAmp("Pulso", Range(0,0.5)) = 0.12
        _LumWeight("Peso dos sulcos do albedo", Range(0,1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _CrustColor;
            half4 _HotColor;
            half4 _WarmColor;
            half _MoltenAmount;
            half _EdgeWidth;
            float _NoiseScale;
            float _FlowSpeed;
            half _PulseAmp;
            half _LumWeight;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex MagmaVert
            #pragma fragment MagmaFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // texturas e UnityPerMaterial: no HLSLINCLUDE do SubShader (iguais em todos os passes)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float PDM_Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float PDM_ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = PDM_Hash21(i);
                float b = PDM_Hash21(i + float2(1, 0));
                float c = PDM_Hash21(i + float2(0, 1));
                float d = PDM_Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            Varyings MagmaVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);
                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = normalInput.normalWS;
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                return output;
            }

            half4 MagmaFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                // Albedo da lava original é quase todo claro: usamos a variação (não o brilho absoluto)
                // para achar sulcos, senão a fenda inteira vira placa ou some.
                half lum = dot(baseTex.rgb, half3(0.299h, 0.587h, 0.114h));
                half lumVar = saturate((lum - 0.15h) / 0.7h);

                float t = _Time.y * _FlowSpeed;
                float2 w = input.positionWS.xz * _NoiseScale;
                float n = PDM_ValueNoise(w + float2(t, t * 0.6)) * 0.62 + PDM_ValueNoise(w * 2.7 - float2(t * 1.3, -t)) * 0.38;

                // Fendas = ruído dominante + sulcos mais escuros do albedo.
                half heat = saturate((half)n * (1.0h - _LumWeight * 0.5h) + (1.0h - lumVar) * _LumWeight);
                half thr = 1.0h - _MoltenAmount;
                half molten = smoothstep(thr, thr + 0.12h, heat);
                half edge = smoothstep(thr - _EdgeWidth, thr, heat) * (1.0h - molten);
                half pulse = 1.0h + _PulseAmp * (half)sin(_Time.y * 1.1 + n * 6.2831);

                half3 emission = (_HotColor.rgb * molten * lerp(0.75h, 1.15h, (half)n) + _WarmColor.rgb * edge) * pulse;
                half3 crust = saturate(_CrustColor.rgb * (0.45h + 0.35h * lumVar + 0.25h * (half)n));
                half3 albedo = lerp(crust, half3(0.03h, 0.01h, 0.0h), molten);

                SurfaceData sd = (SurfaceData)0;
                sd.albedo = albedo;
                sd.metallic = 0.0h;
                sd.smoothness = lerp(0.12h, 0.55h, molten);
                sd.normalTS = half3(0, 0, 1);
                sd.emission = emission;
                sd.occlusion = 1.0h;
                sd.alpha = 1.0h;

                InputData id = (InputData)0;
                id.positionWS = input.positionWS;
                id.positionCS = input.positionCS;
                id.normalWS = NormalizeNormalPerPixel(input.normalWS);
                id.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                id.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                id.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                id.bakedGI = SampleSH(id.normalWS);
                id.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                id.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(id, sd);
                half3 fogged = MixFog(color.rgb, id.fogCoord);
                color.rgb = lerp(fogged, color.rgb, molten * 0.4h);
                color.a = 1.0h;
                return color;
            }
            ENDHLSL
        }

        // Passes próprios com o MESMO UnityPerMaterial do ForwardLit. Antes eram UsePass do URP/Lit, cujo CBUFFER tem
        // outro layout: shader incompatível com o SRP Batcher e o 1º desenho lia constantes erradas (mesmo bug do chão roxo).
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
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
            #pragma target 3.0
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
            #pragma target 3.0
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
                float3 n = normalize(input.normalWS);
                float2 oct = PackNormalOctQuadEncode(n);
                float2 remapped = saturate(oct * 0.5 + 0.5);
                outNormalWS = half4(PackFloat2To888(remapped), 0.0);
            #else
                outNormalWS = half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
