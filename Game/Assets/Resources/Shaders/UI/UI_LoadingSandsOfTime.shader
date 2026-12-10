Shader "UI/LoadingSandsOfTime"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _Fill ("Fill", Range(0,1)) = 0.5
        _AnimTime ("Anim Time", Float) = 0
        _RectAspect ("Rect Aspect", Float) = 15

        _SandDeep ("Sand Deep Bronze", Color) = (0.34, 0.19, 0.03, 1)
        _SandMid ("Sand Warm Amber", Color) = (0.82, 0.56, 0.12, 1)
        _SandBright ("Sand Radiant Gold", Color) = (0.98, 0.80, 0.34, 1)
        _SandTip ("Sand Champagne Tip", Color) = (1.00, 0.96, 0.78, 1)
        _TrackColor ("Empty Track Glass", Color) = (0.035, 0.048, 0.095, 0.94)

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
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float4 _ClipRect;

            float _Fill;
            float _AnimTime;
            float _RectAspect;
            fixed4 _SandDeep;
            fixed4 _SandMid;
            fixed4 _SandBright;
            fixed4 _SandTip;
            fixed4 _TrackColor;

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float VNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    v += a * VNoise(p);
                    p = p * 2.04 + float2(13.7, 7.9);
                    a *= 0.5;
                }
                return v;
            }

            // Camada de grãos finos de Areia do Tempo fluindo em paralaxe (brilho sutil estilo glassmorphic)
            float SandGrains(float2 q, float density, float speedX, float speedY, float t, float seed)
            {
                float2 g = q * density;
                g.x -= t * speedX;
                g.y += t * speedY + sin(g.x * 0.55 + t * 0.9 + seed) * 0.22;
                float2 cell = floor(g);
                float2 f = frac(g) - 0.5;
                float2 r = Hash22(cell + seed * 19.3);
                float exists = step(0.42, Hash21(cell + seed * 7.1));
                float2 pos = (r - 0.5) * 0.62;
                float2 d = f - pos;
                float grainR = 0.08 + r.x * 0.07;
                float grain = smoothstep(grainR, grainR * 0.25, length(d));
                float sparkle = 0.42 + 0.58 * pow(0.5 + 0.5 * sin(t * (2.2 + r.y * 4.5) + r.x * 42.0), 2.5);
                return grain * sparkle * exists;
            }

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                float aspect = max(_RectAspect, 1.0);
                float t = _AnimTime;
                float fill = saturate(_Fill);
                float2 q = float2(uv.x * aspect, uv.y);

                // ===== 1. Trilho vazio (vidro fumê escuro estilo Tailwind + marcações finas de ampulheta) =====
                float3 trackCol = _TrackColor.rgb;
                float trackVert = lerp(0.76, 1.18, smoothstep(0.0, 0.85, uv.y));
                trackCol *= trackVert;

                // Marcações sutis de tempo (ticks limpos ao longo do vidro)
                float tickWave = smoothstep(0.955, 1.0, cos(q.x * 3.14159 * 2.0));
                float tickMask = smoothstep(0.05, 0.22, uv.y) * smoothstep(0.45, 0.20, uv.y);
                trackCol += float3(0.55, 0.72, 0.88) * tickWave * tickMask * 0.09;

                // Reflexo diagonal suave no vidro vazio (clean sheen)
                float glassSweep = smoothstep(0.18, 0.0, abs(frac((uv.x * 0.65 - uv.y * 0.12) - t * 0.14) - 0.5));
                trackCol += float3(0.45, 0.75, 0.95) * glassSweep * 0.045;

                // ===== 2. Frente inclinada da Areia do Tempo (talude natural da ampulheta) =====
                // A base da areia avança levemente à frente do topo + micro ondulação contínua de grãos caindo
                float slopeOffset = (0.5 - uv.y) * (0.28 / max(aspect * 0.25, 1.0));
                float grainRip = (Fbm(float2(uv.y * 5.0 - t * 1.4, t * 0.7)) - 0.5) * (0.14 / max(aspect * 0.25, 1.0));
                float edgeMaskScale = smoothstep(0.0, 0.05, fill) * lerp(1.0, 0.15, smoothstep(0.94, 1.0, fill));
                float sandFront = saturate(fill + (slopeOffset + grainRip) * edgeMaskScale);
                float softEdge = 0.0085;
                float fillMask = (1.0 - smoothstep(sandFront - softEdge, sandFront + softEdge * 0.65, uv.x)) * step(0.002, fill);

                // Aura dourada quente vazando levemente na frente da areia sobre o vidro escuro
                float distAhead = max(0.0, uv.x - sandFront);
                float aheadGlow = exp(-distAhead * aspect * 2.6) * step(0.002, fill) * (1.0 - fillMask);
                trackCol += _SandBright.rgb * aheadGlow * 0.28;

                // Grãos soltos caindo/soprando à frente da ponta de areia (cascata sutil de ampulheta)
                float frontSprinkleZone = exp(-distAhead * aspect * 3.8) * step(0.01, fill) * (1.0 - fillMask);
                float fallingDust = SandGrains(q, 5.5, 2.4, -1.6, t, 4.1) * frontSprinkleZone;
                trackCol += _SandTip.rgb * fallingDust * 0.72;

                // ===== 3. Corpo da Areia do Tempo (gradiente bronze -> âmbar -> ouro -> champagne + dunas) =====
                float along = saturate(uv.x / max(sandFront, 0.001));
                float3 sandCol = lerp(_SandDeep.rgb, _SandMid.rgb, smoothstep(0.0, 0.52, along));
                sandCol = lerp(sandCol, _SandBright.rgb, smoothstep(0.45, 0.88, along));
                sandCol = lerp(sandCol, _SandTip.rgb, pow(smoothstep(0.76, 1.0, along), 1.6) * 0.82);

                // Profundidade vertical (base levemente mais densa, topo iluminado)
                float vShade = lerp(0.76, 1.08, smoothstep(0.0, 0.72, uv.y));
                sandCol *= vShade;

                // Estratos suaves de areia fluindo (dunas diagonais sedosas, estilo ampulheta)
                float2 flowUv = float2(q.x * 0.85 - t * 0.72, q.y * 2.4 + uv.x * 1.6);
                float warp = Fbm(flowUv * 0.75 + float2(-t * 0.35, t * 0.18));
                float strata = 0.5 + 0.5 * sin(q.x * 2.6 - q.y * 3.8 - t * 2.4 + warp * 5.2);
                float fineStrata = Fbm(float2(q.x * 2.2 - t * 1.15, q.y * 4.2 - t * 0.22));
                sandCol *= 0.86 + 0.24 * fineStrata;
                sandCol = lerp(sandCol, _SandBright.rgb * 1.14, smoothstep(0.58, 0.96, strata) * (0.16 + 0.22 * along));

                // Shimmer diagonal limpo (estilo Tailwind animate-shimmer em ouro suave)
                float shimmerBand = smoothstep(0.14, 0.0, abs(frac((uv.x * 0.9 - uv.y * 0.18) - t * 0.42) - 0.5));
                sandCol += _SandTip.rgb * shimmerBand * (0.14 + 0.18 * along);

                // 3 camadas de grãos cintilantes de areia dourada em paralaxe
                float g1 = SandGrains(q, 3.2, 1.05, -0.18, t, 1.0);
                float g2 = SandGrains(q, 5.4, 1.65, -0.32, t, 2.3);
                float g3 = SandGrains(q, 8.2, 2.35, -0.45, t, 3.7);
                float grainSpark = g1 * 0.45 + g2 * 0.38 + g3 * 0.28;
                sandCol += lerp(_SandBright.rgb, float3(1.0, 0.99, 0.90), 0.65) * grainSpark * (0.42 + 0.55 * along);

                // Lábio luminoso na ponta da areia (glow quente estilo cristal/ampulheta)
                float distToEdge = max(0.0, sandFront - uv.x);
                float tipRim = smoothstep(0.030, 0.0, distToEdge) * (0.65 + 0.35 * sin(uv.y * 12.0 - t * 4.2));
                float crispEdge = smoothstep(0.009, 0.0, distToEdge);
                sandCol += _SandTip.rgb * tipRim * 0.48 + float3(1.0, 0.98, 0.90) * crispEdge * 0.55;

                // ===== 4. Acabamento de vidro limpo (specular superior + sombra sutil inferior) =====
                float topSpec = smoothstep(0.66, 0.82, uv.y) * smoothstep(0.98, 0.86, uv.y);
                float bottomRim = smoothstep(0.18, 0.0, uv.y);
                float3 finalRgb = lerp(trackCol, sandCol, fillMask);
                finalRgb += lerp(float3(0.85, 0.94, 1.0), _SandTip.rgb, fillMask * 0.65) * topSpec * (0.12 + 0.18 * fillMask);
                finalRgb *= 1.0 - bottomRim * 0.24;

                float alpha = lerp(_TrackColor.a, 1.0, saturate(fillMask + aheadGlow * 0.6)) * IN.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - 0.001);
                #endif

                return fixed4(finalRgb, alpha);
            }
            ENDCG
        }
    }
}
