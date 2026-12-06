// Cristal da Gênese Viva (feat/boss-genese): esmeralda translúcida facetada (pré-multiplicado, sem ZWrite).
// - Reflexo/especular PBR da cena (UniversalFragmentPBR, luz principal + pontuais + SH/reflection probe).
// - Rim de fresnel nas arestas; variação por faceta (normal plana por triângulo).
// - Profundidade interna: 3 camadas de "nuvem/veio" amostradas recuando pelo raio de visão (parallax em espaço de objeto)
//   + brilho volumétrico do núcleo calculado pela menor distância do raio ao centro (luz interna que pulsa).
// _Glow/_Pulse/_Open vêm do C# (telegraph, fase 2, núcleo exposto). Material por Boss/nódulo (poucos), SRP Batcher ok.
Shader "PlanetDiscover/VFX/GenesisCrystal"
{
    Properties
    {
        _Tint ("Esmeralda", Color) = (0.07, 0.62, 0.34, 1)
        _DeepTint ("Esmeralda funda", Color) = (0.01, 0.16, 0.09, 1)
        _RimColor ("Rim (HDR)", Color) = (0.35, 1.7, 0.9, 1)
        _RimPower ("Potência do rim", Range(0.5, 8)) = 2.6
        _Opacity ("Opacidade base", Range(0, 1)) = 0.34
        _CloudColor ("Veio interno (HDR)", Color) = (0.08, 0.85, 0.42, 1)
        _CloudScale ("Escala do veio", Float) = 2.4
        _LayerDepth ("Profundidade entre camadas (m)", Float) = 0.16
        _InnerColor ("Luz do núcleo (HDR)", Color) = (1.6, 1.35, 0.6, 1)
        _InnerCenter ("Centro do núcleo (objeto)", Vector) = (0, 0.5, 0, 0)
        _InnerRadius ("Raio da luz interna (m)", Float) = 0.35
        _Glow ("Brilho geral", Range(0, 6)) = 1
        _Pulse ("Pulso (telegraph)", Range(0, 1)) = 0
        _Facet ("Faceta", Range(0, 1)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half4 _DeepTint;
            half4 _RimColor;
            half _RimPower;
            half _Opacity;
            half4 _CloudColor;
            float _CloudScale;
            float _LayerDepth;
            half4 _InnerColor;
            float4 _InnerCenter;
            float _InnerRadius;
            half _Glow;
            half _Pulse;
            half _Facet;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CVert
            #pragma fragment CFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float GCHash(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
            float GCNoise(float3 p)
            {
                float3 i = floor(p), f = frac(p); float3 u = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(GCHash(i), GCHash(i + float3(1,0,0)), u.x), lerp(GCHash(i + float3(0,1,0)), GCHash(i + float3(1,1,0)), u.x), u.y);
                float b = lerp(lerp(GCHash(i + float3(0,0,1)), GCHash(i + float3(1,0,1)), u.x), lerp(GCHash(i + float3(0,1,1)), GCHash(i + float3(1,1,1)), u.x), u.y);
                return lerp(a, b, u.z);
            }

            Varyings CVert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionOS = input.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(vp.positionCS.z);
                return o;
            }

            half4 CFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 P = input.positionWS;
                half3 V = GetWorldSpaceNormalizeViewDir(P);
                float3 ng = normalize(cross(ddy(P), ddx(P)));
                if (dot(ng, V) < 0) ng = -ng;
                half3 N = normalize(lerp(normalize(input.normalWS), (half3)ng, _Facet));
                half fv = (half)GCHash(round(ng * 6.0) + 3.0);
                half NdotV = saturate(dot(N, V));
                half fres = pow(1.0h - NdotV, _RimPower);

                // raio de visão em espaço de objeto (entra no cristal)
                float3 Vos = normalize(TransformWorldToObjectDir(-V));
                float3 pos = input.positionOS;
                half3 inner = 0;
                [unroll] for (int k = 1; k <= 3; k++)
                {
                    float3 q = pos + Vos * (_LayerDepth * k);
                    float c = GCNoise(q * _CloudScale + k * 1.7);
                    float vein = 1.0 - saturate(abs(c - 0.5) * 7.0);       // filetes brilhantes dentro da pedra
                    inner += _CloudColor.rgb * (vein * 0.8 + c * 0.25) / (k * 1.2);
                }
                // luz do núcleo: menor distância do raio (pos + t·Vos) ao centro
                float3 toC = _InnerCenter.xyz - pos;
                float t = max(0.0, dot(toC, Vos));
                float d = length(pos + Vos * t - _InnerCenter.xyz);
                float r = max(0.02, _InnerRadius);
                half core = (half)(exp(-(d * d) / (r * r)) * 1.0 + exp(-(d * d) / (r * r * 6.0)) * 0.15);

                SurfaceData sd = (SurfaceData)0;
                sd.albedo = lerp(_DeepTint.rgb, _Tint.rgb, 0.35h + 0.65h * fv) * 0.35h;
                sd.metallic = 0.0h;
                sd.smoothness = 0.94h;
                sd.normalTS = half3(0, 0, 1);
                sd.occlusion = 1.0h;
                sd.alpha = 1.0h;
                sd.emission = 0;
                InputData id = (InputData)0;
                id.positionWS = P;
                id.positionCS = input.positionCS;
                id.normalWS = N;
                id.viewDirectionWS = V;
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                id.shadowCoord = TransformWorldToShadowCoord(P);
            #else
                id.shadowCoord = float4(0, 0, 0, 0);
            #endif
                id.fogCoord = InitializeInputDataFog(float4(P, 1.0), input.fogFactor);
                id.bakedGI = SampleSH(N);
                id.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                id.shadowMask = half4(1, 1, 1, 1);
                half3 surf = UniversalFragmentPBR(id, sd).rgb;

                half glow = _Glow * (1.0h + 1.6h * _Pulse);
                half3 emis = (inner * (0.55h + 0.45h * fv) * NdotV + _RimColor.rgb * fres * (0.6h + 0.8h * _Pulse)) * glow
                           + _InnerColor.rgb * core * glow;
                half alpha = saturate(_Opacity + fres * 0.55h + core * 0.25h);
                half3 rgb = surf * alpha + emis;
                rgb = MixFog(rgb, id.fogCoord);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
