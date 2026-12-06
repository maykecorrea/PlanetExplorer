// Planet Discover · Mundo dos Sonhos · Véu (paredes falsas, portais, pontes invisíveis, fissuras).
// Transparente aditivo-suave, fresnel + ruído rolando + linhas de varredura. _Reveal 0..1 materializa (pontes lúcidas).
Shader "PlanetDiscover/Dream/Veil"
{
    Properties
    {
        [HDR] _Color("Cor", Color) = (0.7,0.5,1.4,1)
        [HDR] _RimColor("Borda", Color) = (1.4,1.1,2.0,1)
        _Alpha("Alfa base", Range(0,1)) = 0.35
        _Reveal("Revelar", Range(0,1)) = 1
        _Scroll("Rolagem", Float) = 0.25
        _NoiseScale("Escala do ruído", Float) = 1.6
        _Swirl("Redemoinho (portais)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _RimColor; half _Alpha, _Reveal, _Scroll, _NoiseScale, _Swirl;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 nWS : TEXCOORD2; float fog : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                float3 p = i.positionOS.xyz;
                o.posWS = TransformObjectToWorld(p);
                o.nWS = TransformObjectToWorldNormal(i.normalOS);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.uv = i.uv; o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float h21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float n2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h21(i), h21(i + float2(1,0)), f.x), lerp(h21(i + float2(0,1)), h21(i + float2(1,1)), f.x), f.y); }
            float fbm(float2 p) { float v = 0, a = 0.5; [unroll] for (int k = 0; k < 4; k++) { v += a * n2(p); p *= 2.07; a *= 0.5; } return v; }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float t = _Time.y;
                float3 vd = normalize(GetWorldSpaceViewDir(i.posWS));
                float3 n = normalize(i.nWS);
                float fres = pow(1.0 - saturate(abs(dot(n, vd))), 2.2);
                float2 uv = i.uv;
                if (_Swirl > 0.001)
                {
                    float2 c = uv - 0.5; float r = length(c); float a = atan2(c.y, c.x) + _Swirl * (3.0 / (r + 0.15)) + t * 0.8 * _Swirl;
                    uv = float2(a / 6.2831853, r * 2.0);
                }
                float nz = fbm(uv * _NoiseScale * float2(3, 3) + float2(0, t * _Scroll) + i.posWS.xz * 0.05);
                float scan = 0.5 + 0.5 * sin((i.posWS.y + t * 0.6) * 9.0);
                // materializa de baixo pra cima com franja brilhante
                float edge = smoothstep(_Reveal - 0.08, _Reveal, nz * 0.9 + 0.05);
                float vis = 1.0 - edge;
                float fringe = smoothstep(0.08, 0.0, abs(nz * 0.9 + 0.05 - _Reveal)) * step(0.001, _Reveal) * step(_Reveal, 0.999);
                float3 col = _Color.rgb * (0.45 + 0.75 * nz) * (0.75 + 0.25 * scan) + _RimColor.rgb * fres + _RimColor.rgb * fringe * 2.0;
                float alpha = saturate((_Alpha * (0.6 + 0.6 * nz) + fres * 0.6) * vis + fringe);
                col = MixFogColor(col, half3(0,0,0), i.fog);
                return half4(col, alpha * _Color.a);
            }
            ENDHLSL
        }
    }
}
