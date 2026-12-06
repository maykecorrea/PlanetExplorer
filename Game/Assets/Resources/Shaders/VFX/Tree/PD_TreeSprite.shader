// feat/phase3-tree-boss — VFX da Árvore Ancestral com a arte do Mayke (tree_zips). Mesmo cuidado de bloom do fx/colosso-power-aaa:
//  • textura com preto já convertido em alpha (import_tree_vfx.py) → saída PRÉ-MULTIPLICADA (Blend One OneMinusSrcAlpha + aditivo controlado);
//  • tonemap por matiz com teto (_Peak): o pico continua esmeralda/ouro/cristal, não estoura em branco com o bloom do URP;
//  • _Intensity vem do orçamento global (TreeVfx) — muitos efeitos somados são atenuados juntos.
Shader "PlanetDiscover/VFX/TreeSprite"
{
    Properties
    {
        _MainTex ("Arte (RGBA, preto→alpha)", 2D) = "black" {}
        [HDR] _TintColor ("Cor (HDR)", Color) = (1.6, 1.2, 0.5, 1)
        _Intensity ("Intensidade (orçamento)", Range(0, 4)) = 1
        _Peak ("Teto do tonemap", Range(0.5, 4)) = 1.4
        _Fade ("Fade", Range(0, 1)) = 1
        _UVScale ("Zoom UV (anel fechando >1 = encolhe)", Float) = 1
        _UVRot ("Giro UV (rad)", Float) = 0
        _Additive ("Aditivo (1) / alpha (0)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+40" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "TreeSprite"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; half4 _TintColor; float _Intensity; float _Peak; float _Fade; float _UVScale; float _UVRot; float _Additive;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; o.c = i.c; return o; }
            float3 TonemapHue(float3 c, float peak)
            {
                float m = max(c.r, max(c.g, c.b));
                float3 chroma = c / max(m, 1e-4);
                float mapped = peak * (m / (m + peak * 0.9));
                return chroma * mapped;
            }
            half4 frag(V i) : SV_Target
            {
                float2 q = i.uv - 0.5;
                float s = sin(_UVRot), co = cos(_UVRot);
                q = float2(q.x * co - q.y * s, q.x * s + q.y * co) * _UVScale;
                float2 uv = q + 0.5;
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float inside = step(abs(q.x), 0.5) * step(abs(q.y), 0.5);
                float a = t.a * _Fade * i.c.a * inside;
                float3 col = TonemapHue(t.rgb * _TintColor.rgb * i.c.rgb * _Intensity * (0.35 + 0.65 * t.a), _Peak);
                // pré-multiplicado: aditivo puro quando _Additive = 1 (alpha de saída 0)
                return half4(col * a, a * (1.0 - _Additive));
            }
            ENDHLSL
        }
    }
}
