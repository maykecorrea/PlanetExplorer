Shader "PlanetDiscover/ShipAlive/DataScreen"
{
    // Tela holográfica de console: colunas de "glifos" rolando, barras de status pulsando, gráfico de onda e moldura neon.
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.25, 1.3, 1.9, 1)
        [HDR] _Accent ("Accent (gold)", Color) = (2.2, 1.5, 0.45, 1)
        _Alpha ("Alpha", Range(0,2)) = 0.9
        _Cols ("Glyph columns", Float) = 14
        _Rows ("Glyph rows", Float) = 18
        _Speed ("Scroll speed", Float) = 0.8
        _Seed ("Seed", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ShipAliveDataScreen"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half4 _Accent; float _Alpha; float _Cols; float _Rows; float _Speed; float _Seed;
            CBUFFER_END
            float _PDShipTime;

            float hash21(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _PDShipTime;
                float2 uv = IN.uv;
                // moldura
                float2 e = min(uv, 1.0 - uv);
                float frame = saturate(1.0 - min(e.x, e.y) / 0.018);
                float corner = step(min(e.x, e.y), 0.03) * step(max(e.x, e.y), 0.12);
                half3 rgb = 0; half a = 0;
                // área de glifos (esquerda 60%)
                if (uv.x < 0.6 && uv.y < 0.82)
                {
                    float2 g = float2(uv.x / 0.6 * _Cols, uv.y / 0.82 * _Rows + t * _Speed * (1.0 + 0.5 * hash21(float2(floor(uv.x / 0.6 * _Cols), _Seed))));
                    float2 cell = floor(g); float2 f = frac(g);
                    float h = hash21(cell + _Seed * 17.0);
                    float on = step(0.35, h) * step(0.12, f.x) * step(f.x, 0.82) * step(0.25, f.y) * step(f.y, 0.75);
                    float sub = step(0.5, hash21(floor(f * 3.0) + cell * 3.1 + floor(t * 2.0 + h * 10.0)));
                    float glyph = on * (0.35 + 0.65 * sub);
                    rgb += _Color.rgb * glyph; a += glyph * 0.85;
                }
                // barras de status (direita)
                if (uv.x > 0.64 && uv.x < 0.96 && uv.y < 0.82)
                {
                    float row = floor(uv.y / 0.82 * 6.0);
                    float fy = frac(uv.y / 0.82 * 6.0);
                    float lvl = 0.35 + 0.6 * (0.5 + 0.5 * sin(t * (0.7 + row * 0.37) + row * 1.7 + _Seed));
                    float bx = (uv.x - 0.64) / 0.32;
                    float bar = step(bx, lvl) * step(0.3, fy) * step(fy, 0.7);
                    float seg = step(0.15, frac(bx * 16.0));
                    rgb += lerp(_Color.rgb, _Accent.rgb, step(0.8, lvl)) * bar * seg; a += bar * seg * 0.9;
                }
                // gráfico de onda (faixa do topo)
                if (uv.y > 0.86 && uv.y < 0.97)
                {
                    float yy = (uv.y - 0.86) / 0.11;
                    float w = 0.5 + 0.35 * sin(uv.x * 40.0 - t * 4.0) * sin(uv.x * 7.0 + t * 1.3 + _Seed);
                    float wline = saturate(1.0 - abs(yy - w) / 0.12);
                    rgb += _Accent.rgb * wline; a += wline;
                }
                rgb += _Color.rgb * frame * 1.4 + _Accent.rgb * corner;
                a += frame * 0.9 + corner;
                // fundo translúcido + varredura
                float scan = 0.8 + 0.2 * sin(uv.y * 220.0 - t * 8.0);
                a = saturate(a + 0.08) * scan;
                rgb += _Color.rgb * 0.08;
                return half4(rgb * IN.color.rgb, saturate(a * _Alpha * _Color.a * IN.color.a));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
