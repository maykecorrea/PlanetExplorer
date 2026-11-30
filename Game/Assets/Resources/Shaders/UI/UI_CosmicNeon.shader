// Planet Discover — moldura cósmica neon (uGUI). 100% procedural: SDF de retângulo chanfrado/arredondado,
// vidro escuro com nebulosa + estrelas, aresta neon ciano→violeta, bloom externo, ornamentos facetados
// nos cantos e um pulso de luz que percorre a borda (~6 s). Tudo por vértice (uv1/uv2) → um único material
// compartilhado, batching intacto, zero alocação por frame (a animação é só _Time no shader).
//
// uv0.xy = coordenada 0..1 no quad expandido (rect + glowPad)
// uv1    = (largura, altura, glowPad, raio/chanfro) em unidades de canvas
// uv2    = (estilo, estado 0 normal / 1 hover / 2 selecionado, fase/semente, intensidade)
// Estilos: 0 painel · 1 barra (hint/cabeçalho) · 2 tecla · 3 polegar de rolagem · 4 trilho · 5 bloco de ícone
//          6 botão (toggle) · 7 aba · 8 sublinhado de título · 9 cartão (detalhe/grade)
Shader "UI/PD/CosmicNeon"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _NeonA ("Neon A (ciano)", Color) = (0.212, 0.878, 1.0, 1)
        _NeonB ("Neon B (violeta)", Color) = (0.541, 0.361, 1.0, 1)
        _Glass ("Glass", Color) = (0.039, 0.059, 0.141, 0.92)
        _PulsePeriod ("Pulse Period (s)", Float) = 6
        _AnimSpeed ("Anim Speed (0 = estático)", Float) = 1

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
                float4 worldPosition : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            fixed4 _NeonA;
            fixed4 _NeonB;
            fixed4 _Glass;
            float _PulsePeriod;
            float _AnimSpeed;
            float4 _ClipRect;
            float _UIMaskSoftnessX;
            float _UIMaskSoftnessY;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv0 = v.uv0;
                o.uv1 = v.uv1;
                o.uv2 = v.uv2;
                o.color = v.color * _Color;
                return o;
            }

            // ---------- SDFs ----------
            float sdChamfer(float2 p, float2 b, float c)
            {
                float2 q = abs(p) - b;
                float box = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
                float2 a = abs(p);
                float diag = (a.x + a.y - (b.x + b.y - c)) * 0.70710678;
                return max(box, diag);
            }

            float sdRound(float2 p, float2 b, float r)
            {
                r = min(r, min(b.x, b.y));
                float2 q = abs(p) - b + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Nebulosa leve + estrelas (no espaço local em unidades de canvas → não estica com o tamanho).
            float3 cosmicGlass(float2 p, float2 hs, float seed, float t, float amount)
            {
                float v = saturate(0.5 - p.y / max(1.0, 2.0 * hs.y));          // 0 base → 1 topo
                float3 col = lerp(float3(0.022, 0.032, 0.085), float3(0.055, 0.075, 0.175), v);
                float2 np = p * 0.0065 + seed * 7.13;
                float n = vnoise(np) * 0.62 + vnoise(np * 2.3 + 3.1) * 0.38;
                float n2 = vnoise(np * 1.7 - 5.7);
                col += _NeonB.rgb * 0.085 * smoothstep(0.45, 0.95, n) * amount;
                col += _NeonA.rgb * 0.045 * smoothstep(0.55, 1.0, n2) * amount;
                // estrelas: célula de 22u, 1 estrela em ~9% das células, brilho com cintilar lento
                float2 cell = floor(p / 22.0);
                float2 fp = frac(p / 22.0) - 0.5;
                float h = hash21(cell + seed * 3.7);
                float2 off = float2(hash21(cell + 11.3), hash21(cell + 27.9)) - 0.5;
                float d = length((fp - off * 0.7) * 22.0);
                float tw = 0.55 + 0.45 * sin(t * (0.6 + h * 1.4) + h * 40.0);
                float star = step(0.91, h) * smoothstep(1.3, 0.0, d) * tw;
                col += float3(0.75, 0.88, 1.0) * star * 0.55 * amount;
                return col;
            }

            float3 neonGrad(float2 p, float2 hs)
            {
                // ciano no topo-esquerda → violeta na base-direita
                float g = saturate(0.5 + 0.38 * p.x / max(1.0, hs.x) - 0.22 * p.y / max(1.0, hs.y));
                return lerp(_NeonA.rgb, _NeonB.rgb, smoothstep(0.0, 1.0, g));
            }

            float perimeterPulse(float2 p, float2 hs, float t, float seed)
            {
                float a = atan2(p.y / max(1.0, hs.y), p.x / max(1.0, hs.x)) * 0.15915494 + 0.5;
                float pos = frac(-t / max(0.5, _PulsePeriod) + seed);
                float d = abs(frac(a - pos + 0.5) - 0.5);
                float d2 = abs(frac(a - pos) - 0.5);                           // pulso oposto, mais fraco
                return exp(-d * d * 700.0) + 0.35 * exp(-(0.5 - d2) * (0.5 - d2) * 700.0);
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 size = IN.uv1.xy;
                float pad = IN.uv1.z;
                float rad = IN.uv1.w;
                int style = (int)round(IN.uv2.x);
                float state = IN.uv2.y;
                float seed = IN.uv2.z;
                float inten = IN.uv2.w;
                float t = _Time.y * _AnimSpeed;

                float2 full = size + 2.0 * pad;
                float2 p = (IN.uv0.xy - 0.5) * full;
                p.y = -p.y;                                                     // +y para baixo (como layout)
                float2 hs = size * 0.5;
                float hover = saturate(state);
                float sel = saturate(state - 1.0);

                bool chamfered = (style == 0 || style == 5 || style == 6 || style == 9);
                float sd = chamfered ? sdChamfer(p, hs, rad) : sdRound(p, hs, rad);
                float aa = max(fwidth(sd), 1e-4);
                float inside = 1.0 - smoothstep(-aa, aa, sd);
                float outside = max(sd, 0.0);
                float3 ng = neonGrad(p, hs);

                float3 col = 0;
                float alpha = 0;

                // ---------------- PAINEL / CARTÃO ----------------
                if (style == 0 || style == 9)
                {
                    bool isCard = style == 9;
                    float pulse = isCard ? 0.0 : perimeterPulse(p, hs, t, seed);
                    float breathe = 0.92 + 0.08 * sin(t * 1.05 + seed * 6.0);
                    float3 glass = cosmicGlass(p, hs, seed, t, isCard ? 0.6 : 1.0);
                    float glassA = (isCard ? 0.72 : 0.90) * _Glass.a / 0.92;
                    // brilho interno junto à borda + reflexo no topo
                    float innerGlow = exp(sd / 10.0) * (isCard ? 0.10 : 0.16);
                    float sheen = smoothstep(-hs.y, -hs.y + 48.0, p.y) * smoothstep(-hs.y + 110.0, -hs.y + 8.0, p.y) * 0.05;
                    glass += ng * innerGlow + sheen;
                    // linha de bisel interna (vidro duplo)
                    float bevel = 1.0 - smoothstep(0.35, 0.35 + aa, abs(sd + 5.0));
                    glass += ng * bevel * (isCard ? 0.10 : 0.16);

                    col = glass;
                    alpha = inside * glassA;

                    // aresta neon nítida (~1.5u)
                    float edge = 1.0 - smoothstep(0.55, 0.55 + aa * 1.25, abs(sd + 0.8));
                    float edgeI = (isCard ? 0.55 + 0.45 * hover + 0.5 * sel : 0.85 * breathe) + pulse * 1.3;
                    float3 edgeCol = lerp(ng, float3(0.92, 0.98, 1.0), saturate(pulse * 0.65)) * edgeI;

                    // ornamentos facetados nos cantos (só no painel)
                    float orn = 0.0, facet = 0.0;
                    if (!isCard && rad > 1.0)
                    {
                        float2 a = abs(p);
                        float diagLine = a.x + a.y;
                        float cutAt = hs.x + hs.y - rad;
                        // faceta: faixa entre o chanfro e uma linha paralela 5u para dentro
                        float inner = cutAt - 7.0;
                        float near = step(hs.x - rad - 30.0, a.x) * step(hs.y - rad - 30.0, a.y);
                        facet = smoothstep(inner - aa, inner + aa, diagLine) * inside * near;
                        // linha paralela interna (dupla aresta facetada)
                        float par = 1.0 - smoothstep(0.4, 0.4 + aa * 1.4, abs((diagLine - inner) * 0.70710678));
                        par *= step(hs.x - rad - 6.0, a.x) * step(hs.y - rad - 6.0, a.y) * inside;
                        // losango cravado no meio do chanfro
                        float2 m = hs - rad * 0.5;                              // cravado sobre o próprio chanfro
                        float dia = (abs(a.x - m.x) + abs(a.y - m.y)) - 3.6;
                        float diamond = 1.0 - smoothstep(-aa, aa, dia);
                        float diaGlow = exp(-max(dia, 0.0) / 3.0) * 0.6;
                        // traços de acento seguindo as arestas a partir do chanfro
                        float tickX = (1.0 - smoothstep(0.45, 0.45 + aa, abs(a.y - (hs.y - 4.0)))) * step(hs.x - rad - 34.0, a.x) * step(a.x, hs.x - rad - 2.0);
                        float tickY = (1.0 - smoothstep(0.45, 0.45 + aa, abs(a.x - (hs.x - 4.0)))) * step(hs.y - rad - 34.0, a.y) * step(a.y, hs.y - rad - 2.0);
                        float tickFade = 1.0;
                        orn = saturate(par * 0.9 + diamond + diaGlow + (tickX + tickY) * 0.55 * tickFade);
                        // chanfro mais grosso e mais claro
                        float chamferEdge = (1.0 - smoothstep(1.1, 1.1 + aa * 1.2, abs(sd + 1.0))) * step(cutAt - 0.5, diagLine + 0.0001) * step(hs.x - rad - 1.0, a.x) * step(hs.y - rad - 1.0, a.y);
                        edge = max(edge, chamferEdge);
                    }
                    col = lerp(col, ng * 0.55 + 0.08, facet * 0.35);
                    alpha = max(alpha, facet * 0.35 * inside);
                    col += ng * orn * 1.15 + float3(0.9, 0.97, 1.0) * orn * 0.25;
                    alpha = max(alpha, saturate(orn));

                    col = lerp(col, edgeCol, saturate(edge));
                    alpha = max(alpha, edge * saturate(edgeI));

                    // bloom externo suave (+ realce onde o pulso passa)
                    float bloomR = max(2.0, pad * 0.38);
                    float bloom = exp(-outside / bloomR) * (1.0 - inside) * (isCard ? 0.22 * (0.4 + hover + sel) : 0.34 * breathe) * (1.0 + pulse * 2.2);
                    col = lerp(col, ng, saturate(bloom * (1.0 - alpha)));
                    alpha = max(alpha, bloom);
                }
                // ---------------- BARRA (hint) / CABEÇALHO / ABA / SUBLINHADO ----------------
                else if (style == 1 || style == 7 || style == 8)
                {
                    float u = saturate((p.x + hs.x) / max(1.0, size.x));
                    float ends = smoothstep(0.0, 0.10, u) * smoothstep(1.0, 0.90, u);
                    float3 lineCol = lerp(_NeonA.rgb, _NeonB.rgb, u);
                    float k = 1.0 + hover * 0.6 + sel * 1.1;
                    if (style == 8)
                    {
                        // sublinhado de título: linha 1.5u com núcleo claro no centro e glow
                        float core = 1.0 - smoothstep(0.6, 0.6 + aa, abs(p.y));
                        float glow = exp(-abs(p.y) / 3.2) * 0.55;
                        float center = exp(-pow((u - 0.5) * 3.2, 2.0));
                        float travel = exp(-pow((frac(u - t / max(0.5, _PulsePeriod)) - 0.5) * 9.0, 2.0)) * 0.6;
                        float3 c = lerp(lineCol, float3(0.95, 0.99, 1.0), center * 0.55 + travel * 0.4);
                        col = c;
                        alpha = saturate(core + glow * (0.6 + center * 0.8 + travel)) * ends;
                    }
                    else
                    {
                        float fillA = (style == 7 ? 0.50 + 0.18 * hover + 0.25 * sel : 0.40 + 0.15 * hover + 0.25 * sel);
                        float3 fill = lerp(float3(0.035, 0.055, 0.13), float3(0.06, 0.10, 0.22), saturate(0.5 - p.y / max(1.0, size.y)));
                        fill += lineCol * (0.05 + 0.10 * sel + 0.05 * hover);
                        float hEnds = style == 1 ? ends : 1.0;
                        col = fill;
                        alpha = inside * fillA * lerp(1.0, hEnds, style == 1 ? 1.0 : 0.0);
                        // linha inferior em gradiente com glow para cima
                        float by = p.y - (hs.y - 1.0);
                        float baseLine = (1.0 - smoothstep(0.55, 0.55 + aa, abs(by))) * inside;
                        float upGlow = exp(min(by, 0.0) / (style == 7 ? 7.0 : 5.0)) * inside * (0.25 + 0.35 * sel + 0.2 * hover);
                        float lineA = (style == 7 ? (0.35 + 0.35 * hover + 0.65 * sel) : 0.85) * (style == 1 ? ends : 1.0);
                        col = lerp(col, lineCol * k, saturate(baseLine * lineA + upGlow * 0.6));
                        alpha = max(alpha, baseLine * lineA);
                        alpha = max(alpha, upGlow * (style == 1 ? ends : 1.0));
                        if (style == 7)
                        {
                            // aba: aro fino que acende no hover/seleção + glow externo
                            float rim = 1.0 - smoothstep(0.45, 0.45 + aa, abs(sd + 0.6));
                            float rimA = 0.22 + 0.35 * hover + 0.7 * sel;
                            col = lerp(col, lerp(lineCol, float3(1, 1, 1), 0.15 * sel) * k, rim * rimA);
                            alpha = max(alpha, rim * rimA);
                            float og = exp(-outside / 4.0) * (1.0 - inside) * (0.10 * hover + 0.35 * sel);
                            col = lerp(col, lineCol, saturate(og));
                            alpha = max(alpha, og);
                        }
                    }
                }
                // ---------------- TECLA ----------------
                else if (style == 2)
                {
                    float v = saturate((p.y + hs.y) / max(1.0, size.y));           // 0 topo → 1 base
                    float3 fill = lerp(float3(0.075, 0.105, 0.22), float3(0.025, 0.035, 0.085), v);
                    fill += smoothstep(0.42, 0.0, v) * 0.06;                        // reflexo superior
                    float topHi = (1.0 - smoothstep(0.5, 0.5 + aa, abs(sd + 1.6))) * step(p.y, -hs.y + rad + 1.5);
                    float rim = 1.0 - smoothstep(0.5, 0.5 + aa, abs(sd + 0.6));
                    float rimA = 0.62 + 0.25 * hover + 0.38 * sel;
                    col = fill + float3(0.85, 0.95, 1.0) * topHi * 0.35;
                    alpha = inside * 0.94;
                    col = lerp(col, ng * (1.0 + 0.4 * sel), rim * saturate(rimA));
                    alpha = max(alpha, rim * saturate(rimA));
                    float og = exp(-outside / 3.0) * (1.0 - inside) * (0.10 + 0.20 * hover + 0.45 * sel);
                    col = lerp(col, ng, saturate(og));
                    alpha = max(alpha, og);
                }
                // ---------------- POLEGAR / TRILHO ----------------
                else if (style == 3)
                {
                    float v = saturate((p.y + hs.y) / max(1.0, size.y));
                    float3 c = lerp(_NeonA.rgb, _NeonB.rgb, v);
                    float core = inside;
                    float og = exp(-outside / 3.0) * (1.0 - inside) * (0.45 + 0.4 * hover);
                    col = c * (1.0 + 0.3 * hover) + inside * 0.10 * (1.0 - smoothstep(0.0, 2.0, abs(p.x)));
                    alpha = max(core * 0.95, og);
                }
                else if (style == 4)
                {
                    float rim = 1.0 - smoothstep(0.4, 0.4 + aa, abs(sd + 0.5));
                    col = lerp(float3(0.02, 0.03, 0.07), ng, rim * 0.5);
                    alpha = inside * 0.55 + rim * 0.15;
                }
                // ---------------- BLOCO DE ÍCONE / BOTÃO ----------------
                else
                {
                    bool isBtn = style == 6;
                    float breathe = isBtn ? (0.78 + 0.22 * sin(t * 2.2 + seed * 3.0)) : 1.0;
                    float pulse = isBtn ? perimeterPulse(p, hs, t * 1.6, seed) : 0.0;
                    float v = saturate((p.y + hs.y) / max(1.0, size.y));
                    float3 fill = lerp(float3(0.06, 0.09, 0.20), float3(0.02, 0.03, 0.08), v);
                    fill += ng * (0.06 * hover + 0.16 * sel);
                    float2 cp = p / max(hs, 1.0);
                    fill += ng * exp(-dot(cp, cp) * 1.8) * (0.05 + 0.10 * hover + 0.14 * sel); // halo atrás do ícone
                    float topHi = (1.0 - smoothstep(0.45, 0.45 + aa, abs(sd + 1.8))) * step(p.y, -hs.y + 3.0);
                    float rim = 1.0 - smoothstep(0.5, 0.5 + aa * 1.2, abs(sd + 0.7));
                    float rimA = isBtn ? (0.85 * breathe + pulse) : (0.34 + 0.40 * hover + 0.66 * sel);
                    col = fill + float3(0.85, 0.95, 1.0) * topHi * 0.22;
                    alpha = inside * (isBtn ? 0.92 : 0.80);
                    float3 rc = lerp(ng, float3(0.95, 1.0, 1.0), saturate(pulse * 0.6 + 0.2 * sel));
                    col = lerp(col, rc * (1.0 + 0.35 * sel), rim * saturate(rimA));
                    alpha = max(alpha, rim * saturate(rimA));
                    // canto facetado (chanfro) mais claro
                    float2 a = abs(p);
                    float chamferEdge = rim * step(hs.x + hs.y - rad - 0.8, a.x + a.y);
                    col = lerp(col, float3(0.9, 0.98, 1.0), chamferEdge * (0.35 + 0.4 * sel));
                    float ogK = isBtn ? (0.40 * breathe + 0.9 * pulse + 0.25 * hover) : (0.08 * hover + 0.42 * sel);
                    float og = exp(-outside / max(2.0, pad * 0.4)) * (1.0 - inside) * ogK;
                    col = lerp(col, ng, saturate(og));
                    alpha = max(alpha, og);
                }

                fixed4 outc = fixed4(col, saturate(alpha * inten));
                outc *= fixed4(1, 1, 1, IN.color.a);
                outc.rgb *= IN.color.rgb;

                #ifdef UNITY_UI_CLIP_RECT
                outc.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(outc.a - 0.001);
                #endif
                return outc;
            }
            ENDCG
        }
    }
}
