// Planet Discover · Teletransporte · Brilho de chão radial (queda suave, ondas de energia orgânicas, sem bordas duras).
Shader "PlanetDiscover/VFX/TransporterGroundGlow"
{
    Properties
    {
        [HDR] _Color ("Cor", Color) = (0.45, 0.95, 1, 1)
        [HDR] _AccentColor ("Cor de Acento (ouro)", Color) = (1, 0.8, 0.42, 1)
        _Intensity ("Intensidade", Range(0, 8)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _AccentColor;
                half _Intensity;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            float H21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float N2(float2 p)
            {
                float2 i = floor(p); float2 f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(H21(i), H21(i + float2(1, 0)), f.x), lerp(H21(i + float2(0, 1)), H21(i + float2(1, 1)), f.x), f.y);
            }
            V vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2.0;
                float r = length(p);
                float t = _Time.y;
                float s, c; sincos(t * 0.7 + r * 2.2, s, c);
                float2 q = float2(p.x * c - p.y * s, p.x * s + p.y * c);
                float n = N2(q * 3.2 + t * 0.4) * 0.6 + N2(q * 7.0 - t * 0.9) * 0.4;
                float base = exp(-r * r * 4.2);
                float ripple = 0.5 + 0.5 * sin(r * 13.0 - t * 4.5 + n * 3.0);
                float fade = saturate(1.0 - r);
                fade *= fade;
                float v = base * (0.55 + 0.45 * ripple) * (0.7 + 0.6 * n) * fade;
                half3 col = lerp(_Color.rgb, _AccentColor.rgb, saturate(n * n * 0.6) * (1.0 - base));
                col = lerp(col, half3(1, 1, 1), pow(base, 6.0) * 0.5);
                return half4(col * _Intensity, saturate(v));
            }
            ENDHLSL
        }
    }
}
