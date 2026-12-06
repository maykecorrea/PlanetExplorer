// Barreira de energia cósmica do portão da câmara do Colosso (Cenário C).
// Aditiva e sem iluminação: véu violeta com trama hexagonal que pulsa por célula, faixas de energia subindo, brilho de contato no chão,
// frente luminosa ao fechar (_Fade 0→1 sobe do chão) e dissolução hexágono a hexágono ao abrir (_Dissolve 0→1).
Shader "PlanetDiscover/KharDun/BossForceField"
{
    Properties
    {
        _CoreColor ("Cor do véu (HDR)", Color) = (0.42, 0.16, 0.95, 1)
        _EdgeColor ("Cor da trama e da frente (HDR)", Color) = (1.1, 0.62, 2.4, 1)
        _Fade ("Fechamento 0..1", Range(0, 1)) = 1
        _Dissolve ("Dissolução 0..1", Range(0, 1)) = 0
        _Height ("Altura do campo (m)", Float) = 6.2
        _BaseY ("Y do chão (mundo)", Float) = 0
        _HexScale ("Tamanho do hexágono (m)", Float) = 0.9
        _Intensity ("Intensidade", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _CoreColor;
            half4 _EdgeColor;
            half _Fade;
            half _Dissolve;
            float _Height;
            float _BaseY;
            float _HexScale;
            half _Intensity;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float2 Mod2(float2 a, float2 b) { return a - b * floor(a / b); }

            float HexDist(float2 p)
            {
                p = abs(p);
                return max(dot(p, normalize(float2(1.0, 1.7320508))), p.x);
            }

            // xy = vetor até o centro da célula, z = distância à aresta (0 na aresta), w = id da célula
            float4 HexCell(float2 uv)
            {
                const float2 r = float2(1.0, 1.7320508);
                const float2 h = r * 0.5;
                float2 a = Mod2(uv, r) - h;
                float2 b = Mod2(uv - h, r) - h;
                float2 gv = dot(a, a) < dot(b, b) ? a : b;
                float2 id = uv - gv;
                return float4(gv, 0.5 - HexDist(gv), Hash21(id));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float v = i.positionWS.y - _BaseY;
                float h01 = saturate(v / max(_Height, 0.01));
                // o campo é um plano em X constante: as coordenadas da trama são (Z, altura)
                float2 uv = float2(i.positionWS.z, v) / max(_HexScale, 0.05);
                float4 hc = HexCell(uv);
                float rnd = hc.w;

                // Fechamento: a frente sobe do chão; atrás dela o campo está formado.
                float front = _Fade * 1.12;
                float formed = 1.0 - smoothstep(front - 0.07, front, h01);
                float frontGlow = exp(-abs(h01 - front) * 38.0) * step(0.001, _Fade) * (1.0 - step(0.999, _Fade));

                // Dissolução: cada hexágono some em um instante próprio, com brasa na borda do que ainda resta.
                float dissolveT = _Dissolve * 1.25;
                float alive = step(dissolveT, rnd + h01 * 0.15);
                float ember = exp(-abs((rnd + h01 * 0.15) - dissolveT) * 22.0) * step(0.001, _Dissolve);

                float edgeLine = smoothstep(0.075, 0.0, hc.z);
                float cellPulse = pow(0.5 + 0.5 * sin(_Time.y * 1.7 + rnd * 6.2831), 4.0);
                float bands = 0.5 + 0.5 * sin(v * 3.2 - _Time.y * 2.4 + rnd);
                float veil = 0.10 + 0.22 * pow(1.0 - h01, 3.0) + 0.16 * pow(h01, 4.0) + 0.05 * bands;
                float floorGlow = exp(-v * 5.0);
                float cellFill = cellPulse * 0.22 * (1.0 - edgeLine);

                float3 col = _CoreColor.rgb * (veil + cellFill + floorGlow * 0.9);
                col += _EdgeColor.rgb * (edgeLine * (0.55 + 0.9 * cellPulse) + frontGlow * 1.6 + ember * 1.4);
                col *= formed * alive * _Intensity;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
