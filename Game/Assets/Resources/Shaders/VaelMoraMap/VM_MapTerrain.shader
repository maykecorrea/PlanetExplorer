Shader "PlanetDiscover/VaelMora/MapTerrain"
{
    // Terreno de Vael-Mora: 3 camadas (musgo/pedra/areia) misturadas pela altura de cada textura + dica por região (uv2: x=areia, y=musgo),
    // inclinação (pedra nas encostas), variação macro/micro procedural e borda úmida perto do ácido (cor do vértice: rgb=tom da região, a=seco).
    Properties
    {
        _Moss ("Musgo (RGB, A=altura)", 2D) = "gray" {}
        _MossN ("Musgo normal", 2D) = "bump" {}
        _Stone ("Pedra (RGB, A=altura)", 2D) = "gray" {}
        _StoneN ("Pedra normal", 2D) = "bump" {}
        _Sand ("Areia (RGB, A=altura)", 2D) = "gray" {}
        _SandN ("Areia normal", 2D) = "bump" {}
        _Tile ("Tamanho do tile (m)", Float) = 5
        _TintAmount ("Quanto o tom da região pesa", Range(0, 1)) = 0.45
        _BlendSharp ("Contraste da mistura por altura", Range(0.02, 1)) = 0.22
        _MacroScale ("Escala macro (m)", Float) = 70
        _NormalStrength ("Força da normal", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Moss_ST; float _Tile, _TintAmount, _BlendSharp, _MacroScale, _NormalStrength;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Moss); SAMPLER(sampler_Moss); TEXTURE2D(_MossN);
            TEXTURE2D(_Stone); TEXTURE2D(_StoneN); TEXTURE2D(_Sand); TEXTURE2D(_SandN);
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv2 : TEXCOORD1; };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 nWS : TEXCOORD1; float4 color : TEXCOORD2; float2 hint : TEXCOORD3; float fog : TEXCOORD4; };
            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p) { float2 i = floor(p), f = frac(p); float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + 1), u.x), u.y); }
            float fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 4; k++) { s += a * vnoise(p); p = p * 2.07 + 5.3; a *= 0.5; } return s; }
            V vert(A i)
            {
                V o; o.posWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.nWS = TransformObjectToWorldNormal(i.normalOS); o.color = i.color; o.hint = i.uv2; o.fog = ComputeFogFactor(o.positionCS.z); return o;
            }
            // amostra em 2 escalas/rotações e mistura por ruído: quebra a repetição do tile
            half4 S2(TEXTURE2D_PARAM(t, s), float2 p, float m) { float2 q = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) * 0.43 + 0.37;
                return lerp(SAMPLE_TEXTURE2D(t, s, p), SAMPLE_TEXTURE2D(t, s, q), m); }
            half4 frag(V i) : SV_Target
            {
                float2 wp = i.posWS.xz; float2 uv = wp / _Tile;
                float macro = fbm(wp / _MacroScale), mid = fbm(wp / (_MacroScale * 0.22) + 9.1), micro = vnoise(wp * 1.7);
                float mix2 = smoothstep(0.35, 0.65, fbm(wp / 23.0 + 3.3));
                half4 moss = S2(TEXTURE2D_ARGS(_Moss, sampler_Moss), uv, mix2), stone = S2(TEXTURE2D_ARGS(_Stone, sampler_Moss), uv * 0.8, mix2), sand = S2(TEXTURE2D_ARGS(_Sand, sampler_Moss), uv * 1.1, mix2);
                float3 n0 = normalize(i.nWS); float slope = 1 - saturate(n0.y);
                float sandH = saturate(i.hint.x + (mid - 0.5) * 0.5), mossH = saturate(i.hint.y + (macro - 0.5) * 0.7);
                float stoneH = saturate(1 - sandH - mossH + slope * 3);
                float3 w = float3(mossH + moss.a * 0.55, stoneH + stone.a * 0.55, sandH + sand.a * 0.55);
                float mx = max(w.x, max(w.y, w.z)); w = max(w - (mx - _BlendSharp), 0); w /= (w.x + w.y + w.z + 1e-4);
                half3 alb = moss.rgb * w.x + stone.rgb * w.y + sand.rgb * w.z;
                half3 tint = max(i.color.rgb * 2.2, half3(0.42, 0.52, 0.44));
                alb *= lerp(1, tint, _TintAmount);
                alb *= 0.78 + 0.34 * macro + 0.12 * (micro - 0.5);                // variação macro/micro
                alb = lerp(alb, alb * half3(0.86, 0.9, 1.08), saturate(mid * 1.6 - 0.7)); // véus frios
                float wet = 1 - i.color.a; alb *= lerp(1, 0.55, wet);
                half3 nm = UnpackNormal(S2(TEXTURE2D_ARGS(_MossN, sampler_Moss), uv, mix2)) * w.x + UnpackNormal(S2(TEXTURE2D_ARGS(_StoneN, sampler_Moss), uv * 0.8, mix2)) * w.y
                         + UnpackNormal(S2(TEXTURE2D_ARGS(_SandN, sampler_Moss), uv * 1.1, mix2)) * w.z;
                float3 n = normalize(n0 + float3(nm.x, 0, nm.y) * _NormalStrength);
                InputData d = (InputData)0; d.positionCS = i.positionCS; d.positionWS = i.posWS; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.posWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.posWS); d.fogCoord = i.fog; d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS); d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0; s.albedo = alb; s.metallic = 0; s.smoothness = lerp(0.12, 0.62, wet) + w.y * 0.06; s.occlusion = lerp(0.7, 1, saturate(moss.a * w.x + stone.a * w.y + sand.a * w.z + 0.3));
                s.alpha = 1; s.normalTS = half3(0, 0, 1);
                half4 c = UniversalFragmentPBR(d, s); c.rgb = MixFog(c.rgb, i.fog); return c;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            float3 _LightDirection;
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 v(A i) : SV_POSITION { float3 p = TransformObjectToWorld(i.positionOS.xyz); float3 n = TransformObjectToWorldNormal(i.normalOS);
                float4 c = TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection));
                #if UNITY_REVERSED_Z
                c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return c; }
            half4 f() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            float4 v(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half f() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; };
            V v(A i) { V o; o.cs = TransformObjectToHClip(i.positionOS.xyz); o.n = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 f(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
