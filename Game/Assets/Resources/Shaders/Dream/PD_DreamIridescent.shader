// Planet Discover · Mundo dos Sonhos · Superfície onírica (ilhas, objetos gigantes, escadas).
// Lit URP (luz principal + sombras + luzes extras + SH) com: gradiente de altura pastel, película fina iridescente
// no fresnel, veias emissivas que pulsam devagar e um "respirar" de cor. _Nightmare escurece e avermelha as veias.
Shader "PlanetDiscover/Dream/Iridescent"
{
    Properties
    {
        _BaseColor("Cor base", Color) = (0.82,0.78,0.95,1)
        _TopTint("Tinta do topo", Color) = (0.70,1.0,0.90,1)
        _HeightRange("Altura (min,max)", Vector) = (-10,10,0,0)
        _Iridescence("Iridescência", Range(0,2)) = 0.8
        [HDR] _VeinColor("Veias", Color) = (0.6,0.9,2.2,1)
        _VeinAmount("Quantidade de veias", Range(0,1)) = 0.35
        _VeinScale("Escala das veias", Float) = 0.12
        _Smoothness("Smoothness", Range(0,1)) = 0.45
        _Nightmare("Pesadelo", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _TopTint; float4 _HeightRange; half _Iridescence; half4 _VeinColor; half _VeinAmount; float _VeinScale; half _Smoothness; half _Nightmare;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 nWS : TEXCOORD1; half4 color : COLOR; float fog : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.posWS = TransformObjectToWorld(i.positionOS.xyz);
                o.nWS = TransformObjectToWorldNormal(i.normalOS);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.color = i.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float h31(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float n3(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(h31(i), h31(i + float3(1,0,0)), f.x), lerp(h31(i + float3(0,1,0)), h31(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(h31(i + float3(0,0,1)), h31(i + float3(1,0,1)), f.x), lerp(h31(i + float3(0,1,1)), h31(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float3 thinFilm(float x) { return 0.5 + 0.5 * cos(6.2831853 * (x + float3(0.0, 0.33, 0.67))); }

            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float t = _Time.y;
                float3 n = normalize(i.nWS);
                float3 vd = normalize(GetWorldSpaceViewDir(i.posWS));
                float hN = saturate((i.posWS.y - _HeightRange.x) / max(0.01, _HeightRange.y - _HeightRange.x));
                float topMask = saturate(n.y * 1.4 - 0.2);
                float3 albedo = lerp(_BaseColor.rgb, _TopTint.rgb, topMask * 0.85) * lerp(0.72, 1.12, hN) * i.color.rgb;
                float grain = n3(i.posWS * 1.7) * 0.5 + n3(i.posWS * 6.1) * 0.25;
                albedo *= 0.85 + 0.3 * grain;
                albedo = lerp(albedo, albedo * float3(0.35, 0.18, 0.28), _Nightmare);

                float4 sc = TransformWorldToShadowCoord(i.posWS);
                Light ml = GetMainLight(sc);
                float ndl = saturate(dot(n, ml.direction));
                float wrap = saturate((dot(n, ml.direction) + 0.35) / 1.35); // luz macia de sonho
                float3 diffuse = albedo * ml.color * lerp(wrap, ndl, 0.5) * ml.shadowAttenuation;
                float3 hv = normalize(ml.direction + vd);
                float spec = pow(saturate(dot(n, hv)), exp2(10.0 * _Smoothness + 1.0)) * _Smoothness * ml.shadowAttenuation;
                float3 ambient = SampleSH(n) * albedo;

                float3 addL = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.posWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint cnt = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(cnt)
                    Light l = GetAdditionalLight(lightIndex, i.posWS);
                    addL += albedo * l.color * saturate(dot(n, l.direction) * 0.7 + 0.3) * l.distanceAttenuation;
                LIGHT_LOOP_END
                #endif

                float fres = pow(1.0 - saturate(dot(n, vd)), 3.0);
                float3 irid = thinFilm(fres * 1.3 + grain * 0.6 + t * 0.03) * fres * _Iridescence;
                irid = lerp(irid, irid * float3(1.0, 0.2, 0.4), _Nightmare);

                // veias emissivas (linhas de nível de ruído) pulsando como respiração
                float vn = n3(i.posWS * _VeinScale) * 0.65 + n3(i.posWS * _VeinScale * 2.7) * 0.35;
                float vein = smoothstep(0.035, 0.0, abs(vn - 0.5)) * _VeinAmount;
                float breath = 0.65 + 0.35 * sin(t * 0.9 + i.posWS.x * 0.05 + i.posWS.z * 0.04);
                float3 veinCol = lerp(_VeinColor.rgb, float3(2.6, 0.15, 0.35), _Nightmare);

                float3 col = diffuse + ambient + addL + spec * ml.color + irid + veinCol * vein * breath;
                col = MixFog(col, i.fog);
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
            #pragma vertex sv
            #pragma fragment sf
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 sv(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                float3 nn = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 ld = normalize(_LightPosition - p);
                #else
                    float3 ld = _LightDirection;
                #endif
                float4 c = TransformWorldToHClip(ApplyShadowBias(p, nn, ld));
                #if UNITY_REVERSED_Z
                    c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return c;
            }
            half4 sf() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex dv
            #pragma fragment df
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 dv(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.positionOS.xyz); }
            half df() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
