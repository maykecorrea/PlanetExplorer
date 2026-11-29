// Planet Discover · Khar-Dûn · ZONA A v2: vegetação seca instanciada (tufos de capim, arbustos secos, gravetos, pedrinhas).
// Desenhada por KharDunZoneAVegetation com Graphics.RenderMeshInstanced (GPU instancing), sem textura:
// a malha procedural traz a cor no vértice (RGB) e a rigidez ao vento no alfa (0 = base presa, 1 = ponta solta).
// Iluminação: Lambert com wrap + translucidez leve contra o sol, sombra recebida, SH ambiente, névoa. Cull Off (lâminas).
Shader "PlanetDiscover/KharDun/DryVegetation"
{
    Properties
    {
        _BaseColor("Tint", Color) = (1,1,1,1)
        _WindStrength("Vento: amplitude (m)", Float) = 0.12
        _WindSpeed("Vento: velocidade", Float) = 1.3
        _WindScale("Vento: escala das rajadas (m)", Float) = 9
        _Translucency("Translucidez contra o sol", Range(0,1)) = 0.35
        _Wrap("Wrap da luz", Range(0,1)) = 0.45
        _AOBase("Escurece a base", Range(0,1)) = 0.55
        _FadeStart("Some a partir de (m)", Float) = 60
        _FadeEnd("Sumiu em (m)", Float) = 75
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 200
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _WindStrength;
            float _WindSpeed;
            float _WindScale;
            half _Translucency;
            half _Wrap;
            half _AOBase;
            float _FadeStart;
            float _FadeEnd;
        CBUFFER_END

        float3 WindOffset(float3 posWS, half stiff)
        {
            float t = _Time.y * _WindSpeed;
            float gust = sin(posWS.x / _WindScale * 6.283 + t) * 0.6 + sin(posWS.z / (_WindScale * 1.7) * 6.283 + t * 1.37) * 0.4;
            float flutter = sin(t * 4.1 + posWS.x * 1.7 + posWS.z * 1.3) * 0.25;
            float a = (gust * 0.75 + flutter + 0.35) * _WindStrength * stiff * stiff;
            return float3(a * 0.8, -abs(a) * 0.25, a * 0.6);
        }

        // ruído de tela (dither) para sumir com a distância sem alpha blend
        half DitherFade(float4 positionCS, float3 posWS)
        {
            float d = distance(posWS, _WorldSpaceCameraPos);
            half f = saturate((_FadeEnd - d) / max(0.01, _FadeEnd - _FadeStart));
            float2 p = floor(positionCS.xy);
            half dither = frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715))));
            return f - dither;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  color      : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                ws += WindOffset(ws, v.color.a);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                clip(DitherFade(i.positionCS, i.positionWS));
                half3 N = normalize(i.normalWS) * (front ? 1.0h : -1.0h);
                half3 albedo = i.color.rgb * _BaseColor.rgb;
                half ao = lerp(1.0h - _AOBase, 1.0h, saturate(i.color.a * 1.6h));
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
            #else
                float4 sc = float4(0,0,0,0);
            #endif
                Light L = GetMainLight(sc);
                half ndl = saturate((dot(N, L.direction) + _Wrap) / (1.0h + _Wrap));
                half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half trans = pow(saturate(dot(V, -L.direction)), 3.0h) * _Translucency * i.color.a;
                half atten = L.shadowAttenuation * L.distanceAttenuation;
                half3 col = albedo * (L.color * (ndl + trans) * atten + SampleSH(half3(0,1,0)) * 1.1h) * ao;
            #if defined(_ADDITIONAL_LIGHTS)
                uint n = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #endif
                LIGHT_LOOP_BEGIN(n)
                    Light a = GetAdditionalLight(lightIndex, i.positionWS);
                    half w = saturate((dot(N, a.direction) + 0.6h) / 1.6h);
                    col += albedo * a.color * a.distanceAttenuation * w * ao;
                LIGHT_LOOP_END
            #endif
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SVert
            #pragma fragment SFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };
            V SVert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                ws += WindOffset(ws, v.color.a);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - ws);
            #else
                float3 ld = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, ld));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs; return o;
            }
            half4 SFrag(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DVert
            #pragma fragment DFrag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            V DVert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                ws += WindOffset(ws, v.color.a);
                o.positionWS = ws; o.positionCS = TransformWorldToHClip(ws); return o;
            }
            half DFrag(V i) : SV_Target { clip(DitherFade(i.positionCS, i.positionWS)); return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
