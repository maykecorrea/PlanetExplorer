// Planet Discover · LUZ AAA · Lava da arena do boss (Khar-Dûn C, fenda de magma).
// Antes: URP/Lit laranja com emissão = albedo × 2,65 no chão inteiro (placa laranja chapada, estoura o bloom).
// Agora: crosta de basalto escura e fosca + rachaduras derretidas que "correm" devagar (ruído no mundo animado),
// borda morna em volta das rachaduras e pulso lento. Só o núcleo das rachaduras passa do limiar do bloom.
// Sem textura nova: a luminância do albedo do próprio chão vira o "relevo" que decide onde a lava aparece.
Shader "PlanetDiscover/KharDun/Magma"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo (rocha)", 2D) = "white" {}
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Força do normal", Range(0,2)) = 1.0
        _CrustColor("Crosta (basalto)", Color) = (0.085,0.065,0.06,1)
        [HDR] _HotColor("Lava (núcleo)", Color) = (4.2,1.35,0.25,1)
        [HDR] _WarmColor("Borda morna", Color) = (0.9,0.18,0.03,1)
        _MoltenAmount("Quanto é lava (0-1)", Range(0,1)) = 0.42
        _EdgeWidth("Largura da borda morna", Range(0.01,0.5)) = 0.16
        _NoiseScale("Escala do ruído (1/m)", Range(0.02,2)) = 0.32
        _FlowSpeed("Velocidade do fluxo", Range(0,1)) = 0.06
        _PulseAmp("Pulso", Range(0,0.5)) = 0.12
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _BumpScale;
                half4 _CrustColor;
                half4 _HotColor;
                half4 _WarmColor;
                half _MoltenAmount;
                half _EdgeWidth;
                float _NoiseScale;
                float _FlowSpeed;
                half _PulseAmp;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half4  tangentWS  : TEXCOORD3;
                half   fogFactor  : TEXCOORD5;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD6;
            #endif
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
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = normalInput.normalWS;
                real tangentSign = input.tangentOS.w * GetOddNegativeScale();
                output.tangentWS = half4(normalInput.tangentWS.xyz, tangentSign);
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vertexInput);
            #endif
                return output;
            }

            half4 MagmaFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half lum = dot(baseTex.rgb, half3(0.299h, 0.587h, 0.114h));

                // Fluxo: 2 oitavas de ruído no mundo, deslizando em direções diferentes (lava "respira" e corre).
                float t = _Time.y * _FlowSpeed;
                float2 w = input.positionWS.xz * _NoiseScale;
                float n = PDM_ValueNoise(w + float2(t, t * 0.6)) * 0.65 + PDM_ValueNoise(w * 2.7 - float2(t * 1.3, -t)) * 0.35;

                // Fendas = partes escuras do albedo (sulcos) + ruído. Quanto maior o valor, mais "derretido".
                half heat = saturate((1.0h - lum) * 0.55h + (half)n * 0.65h - 0.1h);
                half thr = 1.0h - _MoltenAmount;
                half molten = smoothstep(thr, thr + 0.08h, heat);
                half edge = smoothstep(thr - _EdgeWidth, thr, heat) * (1.0h - molten);
                half pulse = 1.0h + _PulseAmp * (half)sin(_Time.y * 1.1 + n * 6.2831);

                half3 emission = (_HotColor.rgb * molten * lerp(0.75h, 1.15h, (half)n) + _WarmColor.rgb * edge) * pulse;

                float tangentSignF = input.tangentWS.w;
                float3 bitangentWS = tangentSignF * cross(input.normalWS.xyz, input.tangentWS.xyz);
                half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangentWS.xyz, input.normalWS.xyz);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, input.uv), _BumpScale * (1.0h - molten));

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = lerp(saturate(_CrustColor.rgb * (0.6h + 0.8h * baseTex.rgb)), half3(0.02h, 0.01h, 0.0h), molten);
                surfaceData.metallic = 0.0h;
                surfaceData.smoothness = lerp(0.18h, 0.55h, molten);
                surfaceData.normalTS = normalTS;
                surfaceData.emission = emission;
                surfaceData.occlusion = 1.0h;
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.tangentToWorld = tangentToWorld;
                inputData.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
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
                // Neblina come menos a lava (ela é fonte de luz): mistura só 60% da neblina.
                half3 fogged = MixFog(color.rgb, inputData.fogCoord);
                color.rgb = lerp(fogged, color.rgb, molten * 0.4h);
                color.a = 1.0h;
                return color;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }

    FallBack "Universal Render Pipeline/Lit"
}
