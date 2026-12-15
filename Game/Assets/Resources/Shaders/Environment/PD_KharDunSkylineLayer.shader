// Planet Discover · Khar-Dûn Fase 1 · Camada de horizonte (silhueta de montanha / planície distante).
// Luz real do sol (GetMainLight) + ambiente (SH), veios de erosão verticais, contraluz no cume, e perspectiva aérea:
// mistura com a cor do horizonte (quente do lado do sol, fria do lado oposto) — mais forte na base (bruma) e nas camadas distantes.
// Vértice: COLOR.rgb = albedo, COLOR.a = brasa (lava do vulcão); UV0.x = névoa da camada, UV0.y = altura 0..1; UV1.x = coordenada
// de erosão, UV1.y = cume (1 no topo).
Shader "PlanetDiscover/KharDun/SkylineLayer"
{
    Properties
    {
        _HazeColor("Bruma (lado oposto ao sol)", Color) = (0.66,0.72,0.82,1)
        _HazeSunColor("Bruma (lado do sol)", Color) = (1.18,0.90,0.66,1)
        _HazeScale("Escala da bruma", Range(0,1.5)) = 1
        _StreakAmount("Veios de erosão", Range(0,1)) = 0.35
        _RimStrength("Contraluz no cume", Range(0,2)) = 0.7
        _EmberColor("Brasa", Color) = (4.0,1.3,0.35,1)
        _FogMix("Névoa do Unity", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+40" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _HazeColor, _HazeSunColor, _EmberColor;
                half _HazeScale, _StreakAmount, _RimStrength, _FogMix;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float4 color : TEXCOORD2; float4 uvs : TEXCOORD3; float fogCoord : TEXCOORD4;
            };
            V vert(A i)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color; o.uvs = float4(i.uv, i.uv1);
                o.fogCoord = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float pdHash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float pdNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(pdHash(i), pdHash(i + float2(1, 0)), f.x), lerp(pdHash(i + float2(0, 1)), pdHash(i + float2(1, 1)), f.x), f.y);
            }
            float pdFbm(float2 p) { float v = 0, a = 0.5; [unroll] for (int k = 0; k < 5; k++) { v += a * pdNoise(p); p = p * 2.03 + 17.1; a *= 0.5; } return v; }

            half4 frag(V i) : SV_Target
            {
                Light L = GetMainLight();
                float3 n = normalize(i.normalWS);
                float ndl = saturate(dot(n, L.direction));
                float3 amb = SampleSH(n);
                float h01 = i.uvs.y;
                float streak = pdFbm(float2(i.uvs.z * 1.0, h01 * 2.5)) ;
                streak = smoothstep(0.35, 0.8, streak) * _StreakAmount * (1.0 - i.uvs.x * 0.7);
                float3 alb = i.color.rgb * (1.0 - streak * 0.45);
                float3 lit = alb * (amb * 0.85 + L.color * ndl * 0.6);   // silhueta: menos luz direta que o chão (lê como camada distante)

                float3 v = normalize(i.positionWS - _WorldSpaceCameraPos.xyz);
                float sunAlign = saturate(dot(normalize(v.xz + 1e-5), normalize(L.direction.xz + 1e-5)) * 0.5 + 0.5);
                float warm = pow(sunAlign, 3.0);
                float3 haze = lerp(_HazeColor.rgb, _HazeSunColor.rgb, warm);
                // contraluz: olhando para o sol, o cume ganha uma borda quente
                lit += L.color * pow(saturate(i.uvs.w), 3.0) * warm * _RimStrength * 0.35;

                float hz = saturate(i.uvs.x * _HazeScale);
                float baseMist = (1.0 - smoothstep(0.0, 0.45, h01)) * 0.35;                 // base some na bruma
                float k = saturate(hz + baseMist * (1.0 - hz));
                float3 col = lerp(lit, haze, k);
                col += _EmberColor.rgb * i.color.a * (0.8 + 0.2 * sin(_Time.y * 1.3)) * (1.0 - hz * 0.6);
                col = lerp(col, MixFog(col, i.fogCoord), _FogMix);
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _HazeColor, _HazeSunColor, _EmberColor;
                half _HazeScale, _StreakAmount, _RimStrength, _FogMix;
            CBUFFER_END
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _HazeColor, _HazeSunColor, _EmberColor;
                half _HazeScale, _StreakAmount, _RimStrength, _FogMix;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
