// Planet Discover · Khar-Dûn Fase 1 · Faixa de bruma entre as camadas do horizonte (transparente, deriva lenta).
// UV0.x = coordenada ao longo do anel, UV0.y = altura 0..1.
Shader "PlanetDiscover/KharDun/SkylineMist"
{
    Properties
    {
        _HazeColor("Bruma (lado oposto ao sol)", Color) = (0.66,0.72,0.82,1)
        _HazeSunColor("Bruma (lado do sol)", Color) = (1.18,0.90,0.66,1)
        _Opacity("Opacidade", Range(0,1)) = 0.5
        _Speed("Deriva", Float) = 0.015
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _HazeColor, _HazeSunColor;
                half _Opacity, _Speed;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };
            V vert(A i)
            {
                V o; VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.uv = i.uv; return o;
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
                float3 v = normalize(i.positionWS - _WorldSpaceCameraPos.xyz + float3(0.0, 1e-5, 0.0));
                float warm = pow(saturate(dot(normalize(v.xz + 1e-5), normalize(L.direction.xz + 1e-5)) * 0.5 + 0.5), 3.0);
                float3 haze = lerp(_HazeColor.rgb, _HazeSunColor.rgb, warm);
                float y = i.uv.y;
                float n = pdFbm(float2(i.uv.x + _Time.y * _Speed, y * 1.6 - _Time.y * _Speed * 0.3));
                float a = smoothstep(0.0, 0.15, y) * (1.0 - smoothstep(0.2, 1.0, y));
                a *= lerp(0.35, 1.0, n) * _Opacity;
                return half4(haze * (0.94 + 0.12 * n), a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
