// Tema cósmico (Planet Discover) — superfície procedural de UI: nada de caixa reta plana.
// Vidro escuro com nebulosa e estrelas, borda neon chanfrada com gradiente e cometas correndo,
// aura externa pulsante, gemas mágicas nos chanfros, botão de energia com faixa de brilho.
// Dados por vértice (CosmicAuraGraphic): uv0.xy = posição local (px, centro = 0), uv1.xy = meia-largura/altura,
// uv2.xy = (chanfro, raio da aura), uv3.xy = (superfície, hover 0..1). color = cor de destaque (a = opacidade).
Shader "UI/PD/CosmicAura"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Accent2 ("Accent 2 (violeta)", Color) = (0.541, 0.361, 1.0, 1)
        _Gold ("Ornamento (ouro)", Color) = (1.0, 0.827, 0.42, 1)
        _GlassTop ("Vidro topo", Color) = (0.075, 0.086, 0.196, 0.90)
        _GlassBottom ("Vidro base", Color) = (0.024, 0.031, 0.090, 0.94)
        _Cheap ("Modo leve", Range(0,1)) = 0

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
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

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
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 uv0      : TEXCOORD0;
                float2 uv1      : TEXCOORD1;
                float2 uv2      : TEXCOORD2;
                float2 uv3      : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 pos      : TEXCOORD0;
                float2 halfSize : TEXCOORD1;
                float4 params   : TEXCOORD2; // chanfro, aura, superfície, hover
                float4 worldPos : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            fixed4 _Accent2;
            fixed4 _Gold;
            fixed4 _GlassTop;
            fixed4 _GlassBottom;
            float _Cheap;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPos = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.pos = v.uv0;
                o.halfSize = max(v.uv1, float2(1, 1));
                o.params = float4(v.uv2.x, max(v.uv2.y, 0.5), v.uv3.x, v.uv3.y);
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float a = hash21(i), b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += a * vnoise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return v;
            }

            // Retângulo com os 4 cantos chanfrados (SDF em px).
            float sdChamfer(float2 p, float2 h, float c)
            {
                float2 q = abs(p) - h;
                float box = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
                float ch = (abs(p.x) + abs(p.y) - (h.x + h.y - c)) * 0.70710678;
                return max(box, ch);
            }

            float comet(float u, float head, float len)
            {
                float d = frac(head - u);          // 0 na cabeça, cresce para trás (cauda)
                float tail = saturate(1.0 - d / len);
                return tail * tail * tail;
            }

            // Mistura "over" em alfa pré-multiplicado.
            void over(inout float4 acc, float3 col, float a)
            {
                a = saturate(a);
                acc.rgb = acc.rgb * (1.0 - a) + col * a;
                acc.a = acc.a * (1.0 - a) + a;
            }

            void addLight(inout float4 acc, float3 col, float a)
            {
                a = saturate(a);
                acc.rgb += col * a;
                acc.a = saturate(acc.a + a * 0.6);
            }

            float stars(float2 p, float cell, float density, float seed, float t)
            {
                float2 g = p / cell;
                float2 id = floor(g);
                float r = hash21(id + seed);
                float2 sp = float2(hash21(id + seed + 3.1), hash21(id + seed + 7.7)) * 0.7 + 0.15;
                float d = length(frac(g) - sp) * cell;
                float tw = 0.55 + 0.45 * sin(t * (1.2 + r * 2.6) + r * 40.0);
                float core = smoothstep(1.35, 0.0, d);
                float flare = smoothstep(0.9, 0.0, abs((frac(g).x - sp.x) * cell)) * smoothstep(5.0, 0.0, d)
                            + smoothstep(0.9, 0.0, abs((frac(g).y - sp.y) * cell)) * smoothstep(5.0, 0.0, d);
                float big = step(0.96, r);
                return step(1.0 - density, r) * tw * (core + big * flare * 0.45);
            }

            float diamond(float2 p, float2 c, float r)
            {
                float2 q = abs(p - c);
                return (q.x + q.y) - r;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.pos;
                float2 h = i.halfSize;
                float cham = min(i.params.x, min(h.x, h.y) * 0.7);
                float glowR = i.params.y;
                int surf = (int)round(i.params.z);
                float hover = saturate(i.params.w);
                float t = _Time.y * (1.0 - _Cheap);
                float3 acc1 = i.color.rgb;
                float3 acc2 = _Accent2.rgb;
                float seed = frac(h.x * 0.0137 + h.y * 0.0291);

                float d = sdChamfer(p, h, cham);
                float aa = max(fwidth(d), 1e-4);
                float inside = 1.0 - smoothstep(-aa, aa, d);

                // Parâmetro ao longo do contorno (0..1) para gradiente e cometas.
                float u = atan2(p.y / h.y, p.x / h.x) / 6.2831853 + 0.5;
                float headA = frac(t * 0.12 + seed);
                float run = max(comet(u, headA, 0.16), comet(u, frac(headA + 0.5), 0.16));
                float pulse = 0.5 + 0.5 * sin(t * 1.7 + seed * 6.0);

                float bw = (surf == 0) ? 1.6 : ((surf == 4) ? 0.0 : 1.25);
                float3 rim = lerp(acc1, acc2, 0.5 + 0.5 * sin(u * 12.566 + t * 0.6));
                if (surf == 1 || surf == 3) rim = lerp(acc1, rim, 0.35);
                float3 hot = lerp(rim, float3(1, 1, 1), 0.7);

                float4 o = float4(0, 0, 0, 0);

                // 1) Aura externa (pulsa e acende onde o cometa passa).
                float outside = max(d, 0.0);
                float glowK = (surf == 2) ? 0.55 : ((surf == 1) ? 0.85 : 0.70);
                float glow = exp(-outside * 3.0 / glowR) * (1.0 - inside);
                float glowAmt = glowK * (0.45 + 0.25 * pulse + 0.55 * run + 0.45 * hover);
                over(o, lerp(rim, hot, run * 0.6), glow * glowAmt * 0.65);

                // 2) Preenchimento por superfície.
                float y01 = p.y / h.y * 0.5 + 0.5;
                if (surf == 4)
                {
                    // Filete: linha que some nas pontas + losango central.
                    float fade = pow(saturate(1.0 - abs(p.x) / h.x), 1.4);
                    float lineMask = smoothstep(1.2, 0.0, abs(p.y));
                    float cu = comet(p.x / h.x * 0.5 + 0.5, frac(t * 0.25), 0.25);
                    over(o, lerp(rim, hot, cu), lineMask * fade * (0.85 + cu));
                    over(o, rim, exp(-abs(p.y) * 0.6) * fade * 0.25);
                    float dm = diamond(p, float2(0, 0), 4.0);
                    over(o, _Gold.rgb, (1.0 - smoothstep(-aa, aa, dm)));
                    over(o, _Gold.rgb, exp(-max(dm, 0) * 0.5) * 0.35);
                }
                else
                {
                    float3 fill;
                    float fillA;
                    if (surf == 1)
                    {
                        // Energia: gradiente vertical da cor de destaque + fluxo + faixa de brilho correndo.
                        float3 lo = acc1 * 0.62;
                        float3 hi = lerp(acc1, float3(1, 1, 1), 0.28);
                        fill = lerp(lo, hi, smoothstep(0.0, 1.0, y01));
                        float flow = vnoise(p * float2(0.045, 0.09) + float2(-t * 1.6, 0.0));
                        fill += acc1 * (flow - 0.5) * 0.22;
                        float x = p.x + p.y * 0.55;
                        float span = h.x * 2.0 + 80.0;
                        float bandC = -span * 0.5 + frac(t * 0.33 + seed) * span;
                        float band = exp(-pow((x - bandC) / 14.0, 2.0));
                        fill += float3(1, 1, 1) * band * 0.45;
                        fill *= 1.0 + hover * 0.18;
                        fillA = 0.97;
                    }
                    else
                    {
                        fill = lerp(_GlassBottom.rgb, _GlassTop.rgb, y01);
                        fillA = lerp(_GlassBottom.a, _GlassTop.a, y01);
                        if (surf == 2)
                        {
                            fill = lerp(fill, acc1 * 0.30, 0.45);
                            fillA = 0.88;
                        }
                        // Nebulosa lenta.
                        float n = fbm(p / 150.0 + float2(t * 0.012, -t * 0.007) + seed * 9.0);
                        float n2 = fbm(p / 90.0 - float2(t * 0.01, t * 0.004) + 3.3);
                        float3 nebCol = lerp(acc2, acc1, n2);
                        float nebAmt = smoothstep(0.42, 0.85, n) * ((surf == 2) ? 0.10 : 0.26);
                        fill += nebCol * nebAmt;
                        // Estrelas.
                        if (surf != 2)
                        {
                            float s = stars(p, 22.0, 0.20, seed * 13.0, t) + stars(p + 7.0, 47.0, 0.35, seed * 5.0 + 1.0, t) * 1.2;
                            fill += float3(0.85, 0.93, 1.0) * s * 0.85;
                        }
                        // Slot: brilho radial da raridade.
                        if (surf == 3)
                        {
                            float r = length(p / h);
                            fill += acc1 * exp(-r * 2.1) * (0.42 + 0.18 * pulse + 0.2 * hover);
                            fillA = 0.95;
                        }
                        // Brilho interno junto da borda (rim light) + reflexo de vidro no topo.
                        fill += rim * exp(d / 7.0) * (0.22 + 0.25 * run + 0.15 * hover);
                        fill += float3(1, 1, 1) * smoothstep(0.55, 1.0, y01) * 0.035;
                        fill *= 1.0 + hover * 0.08;
                    }
                    over(o, fill, inside * fillA);

                    // 3) Borda neon (com cometa).
                    float bandD = abs(d + bw * 0.5) - bw * 0.5;
                    float border = 1.0 - smoothstep(-aa, aa, bandD);
                    float3 bcol = lerp(rim * 1.15, hot * 1.25, run);
                    if (surf == 1) bcol = lerp(lerp(acc1, float3(1, 1, 1), 0.45), float3(1, 1, 1), run);
                    over(o, bcol, border * (0.85 + 0.15 * pulse));
                    // Linha fina interna (filete duplo dos painéis).
                    if (surf == 0)
                    {
                        float d2 = abs(d + 5.0) - 0.5;
                        float inner = (1.0 - smoothstep(-aa, aa, d2)) * 0.28;
                        over(o, rim, inner * inside);
                    }

                    // 4) Gemas mágicas nos chanfros (painéis/slots) + gema no topo (painéis).
                    if ((surf == 0 || surf == 3) && cham > 5.0)
                    {
                        float gr = (surf == 0) ? 4.2 : 3.2;
                        float2 cc = h - cham * 0.5;
                        float2 cpts[4] = { float2(cc.x, cc.y), float2(-cc.x, cc.y), float2(cc.x, -cc.y), float2(-cc.x, -cc.y) };
                        for (int k = 0; k < 4; k++)
                        {
                            float dg = diamond(p, cpts[k], gr);
                            float gp = 0.6 + 0.4 * sin(t * 2.2 + k * 1.57);
                            over(o, _Gold.rgb, exp(-max(dg, 0.0) * 0.45) * 0.45 * gp);
                            over(o, lerp(_Gold.rgb, float3(1, 1, 1), 0.35 * gp), 1.0 - smoothstep(-aa, aa, dg));
                        }
                        if (surf == 0 && h.x > 60.0)
                        {
                            float dt = diamond(p, float2(0, h.y), 4.5);
                            over(o, acc1, exp(-max(dt, 0.0) * 0.4) * 0.55);
                            over(o, lerp(acc1, float3(1, 1, 1), 0.5), 1.0 - smoothstep(-aa, aa, dt));
                        }
                    }
                }

                float4 col = float4(o.a > 1e-4 ? o.rgb / o.a : o.rgb, o.a * i.color.a);

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.worldPos.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
