// Barreira de energia cósmica do portão da câmara do Colosso (Cenário C).
// Aditiva e sem iluminação: trama hexagonal luminosa (só as linhas brilham; preenchimento quase invisível) com ondulação/pulso, fresnel e rim nas bordas,
// bordas laterais e topo suaves, faíscas subindo devagar, anel de brilho no chão (_Mode 1),
// frente luminosa ao fechar (_Fade 0→1 sobe do chão) e dissolução hexágono a hexágono ao abrir (_Dissolve 0→1).
Shader "PlanetDiscover/KharDun/BossForceField"
{
    Properties
    {
        _CoreColor ("Cor do preenchimento/halo (HDR)", Color) = (0.34, 0.12, 0.85, 1)
        _EdgeColor ("Cor da trama e das faíscas (HDR)", Color) = (1.1, 0.62, 2.4, 1)
        _Fade ("Fechamento 0..1", Range(0, 1)) = 1
        _Dissolve ("Dissolução 0..1", Range(0, 1)) = 0
        _Height ("Altura do campo (m)", Float) = 6.2
        _BaseY ("Y do chão (mundo)", Float) = 0
        _HexScale ("Tamanho do hexágono (m)", Float) = 0.9
        _Intensity ("Intensidade", Range(0, 4)) = 1
        _PlaneX ("X do plano (mundo)", Float) = 0
        _CenterZ ("Z do centro (mundo)", Float) = 0
        _HalfWidth ("Meia largura (m)", Float) = 3.2
        _Mode ("0 = parede, 1 = anel no chão", Float) = 0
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
            float _PlaneX;
            float _CenterZ;
            float _HalfWidth;
            float _Mode;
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

            // Faísca subindo devagar: grade de células que sobem; ~1 em 4 células tem um ponto que pisca.
            float Sparks(float2 p, float t, float seed, float speed)
            {
                float2 q = float2(p.x, p.y - t * speed);
                float2 cell = floor(q);
                float2 f = frac(q);
                float r1 = Hash21(cell + seed);
                float r2 = Hash21(cell + seed + 17.3);
                float r3 = Hash21(cell + seed + 41.7);
                float on = step(0.74, r2);
                float2 c = float2(0.2 + 0.6 * r1, 0.2 + 0.6 * r3);
                // deriva lateral suave
                c.x += 0.12 * sin(t * 0.9 + r1 * 6.2831);
                float d = length(f - c);
                float tw = 0.55 + 0.45 * sin(t * (2.0 + 3.0 * r3) + r1 * 20.0);
                return on * smoothstep(0.11, 0.0, d) * tw;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float lat = _HalfWidth - abs(i.positionWS.z - _CenterZ); // distância até a lateral (m)

                // ---------- anel de brilho no chão ----------
                if (_Mode > 0.5)
                {
                    float dx = abs(i.positionWS.x - _PlaneX);
                    float latF = smoothstep(0.0, 0.9, lat + 0.15) * saturate(_Fade * 1.6);
                    float core = exp(-dx * 24.0);
                    float halo = exp(-dx * 3.4) * 0.30;
                    float ring = exp(-abs(dx - 0.85) * 26.0) * 0.28 * (0.5 + 0.5 * sin(t * 2.0));
                    float travel = 0.78 + 0.22 * sin(i.positionWS.z * 2.4 - t * 3.0);
                    float3 colF = _EdgeColor.rgb * (core * 1.3 * travel + ring) + _CoreColor.rgb * halo * 1.4;
                    colF *= latF * (1.0 - smoothstep(0.0, 0.5, _Dissolve)) * _Intensity;
                    return half4(colF, 1.0);
                }

                float v = i.positionWS.y - _BaseY;
                float h01 = saturate(v / max(_Height, 0.01));
                float3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                float fres = pow(1.0 - saturate(abs(V.x)), 2.2); // plano em X constante: normal = +X

                // ondulação / calor leve: a trama balança como ar quente subindo
                float2 w = float2(i.positionWS.z, v);
                float2 warp = float2(sin(w.y * 2.1 - t * 1.3 + w.x * 0.7), cos(w.x * 1.6 + t * 1.1 + w.y * 0.9)) * 0.045;
                float2 uv = (w + warp) / max(_HexScale, 0.05);
                float4 hc = HexCell(uv);
                float rnd = hc.w;

                // bordas suaves: laterais e topo
                float latFade = smoothstep(0.0, 1.0, lat);                 // 0 na quina, 1 a 1 m para dentro
                float topFade = 1.0 - smoothstep(0.62, 1.0, h01);
                float edgeSoft = latFade * topFade;
                float rimBand = exp(-abs(lat - 0.55) * 4.5) * 0.35 + exp(-abs(h01 - 0.86) * 9.0) * 0.20; // halo suave ao longo da borda

                // fechamento (frente sobe do chão) e dissolução hexágono a hexágono
                float front = _Fade * 1.12;
                float formed = 1.0 - smoothstep(front - 0.08, front, h01);
                float frontGlow = exp(-abs(h01 - front) * 30.0) * step(0.001, _Fade) * (1.0 - step(0.999, _Fade));
                float dissolveT = _Dissolve * 1.25;
                float alive = step(dissolveT, rnd + h01 * 0.15);
                float ember = exp(-abs((rnd + h01 * 0.15) - dissolveT) * 22.0) * step(0.001, _Dissolve);

                // só as linhas dos hexágonos brilham
                float cellPulse = pow(0.5 + 0.5 * sin(t * 1.5 + rnd * 6.2831), 3.0);
                float wave = 0.5 + 0.5 * sin(w.x * 0.9 - t * 1.7 + v * 0.55);   // onda lenta atravessando a trama
                float crisp = smoothstep(0.06, 0.012, hc.z);
                float soft = exp(-hc.z * 16.0) * 0.30;
                float lineAmt = (crisp + soft) * (0.34 + 0.40 * cellPulse + 0.34 * wave);
                lineAmt *= 1.0 + 2.4 * fres;                                       // rim/fresnel mais forte em ângulo rasante

                // preenchimento quase invisível (só um sopro por célula e perto do chão)
                float fill = 0.012 + 0.030 * cellPulse * (1.0 - crisp) + 0.020 * fres;
                float contact = exp(-v * 7.0) * 0.55 + exp(-v * 28.0) * 1.1;         // linha de energia na base

                // faíscas subindo devagar (duas camadas), mais densas perto da base
                float sp = Sparks(float2(w.x / 0.55, v / 0.55), t, 3.1, 0.34) + 0.7 * Sparks(float2(w.x / 0.9 + 7.0, v / 0.9), t, 9.7, 0.22);
                sp *= (1.0 - h01 * 0.75) * smoothstep(-0.2, 0.6, lat);

                float3 col = _EdgeColor.rgb * (lineAmt * edgeSoft + frontGlow * 1.4 * latFade + ember * (0.22 + 1.1 * crisp) * latFade + sp * 1.6)
                           + _CoreColor.rgb * (fill * edgeSoft + rimBand * (0.4 + fres) * topFade * 0.5 + contact * latFade);
                col += _EdgeColor.rgb * contact * 0.5 * latFade;
                col *= formed * alive * _Intensity;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
