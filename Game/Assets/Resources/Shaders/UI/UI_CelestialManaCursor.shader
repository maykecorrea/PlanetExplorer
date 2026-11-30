Shader "UI/CelestialManaCursor"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _AnimTime ("Anim Time", Float) = 0
        _Aura ("Aura", Range(0,1)) = 1
        _Pad ("Texture Pad", Range(0,0.49)) = 0.314
        _Px ("Sword UV Per Pixel", Float) = 0.01923
        _SizePx ("Overlay Size Pixels", Float) = 140
        _CoreColor ("Core", Color) = (0.310, 0.765, 1.000, 1)
        _AccentColor ("Accent", Color) = (0.478, 0.361, 1.000, 1)
        _OutlineColor ("Outline", Color) = (0.02, 0.03, 0.07, 0.70)
        _Velocity ("Velocity", Vector) = (0,0,0,0)
        _HoverKind ("Hover Kind", Float) = 0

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
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            float _AnimTime;
            float _Aura;
            float _Pad;
            float _Px;
            float _SizePx;
            fixed4 _CoreColor;
            fixed4 _AccentColor;
            fixed4 _OutlineColor;
            float4 _Velocity;
            float _HoverKind;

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

            float Hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                return ValueNoise(p) * 0.65 + ValueNoise(p * 2.13 + 7.1) * 0.35;
            }

            float2 OverlayToSword(float2 uv, float pad)
            {
                return (uv - pad) / max(1e-4, 1.0 - 2.0 * pad);
            }

            float4 SampSword(float2 suv)
            {
                if (suv.x < 0.0 || suv.x > 1.0 || suv.y < 0.0 || suv.y > 1.0)
                    return 0;
                return tex2D(_MainTex, suv) + _TextureSampleAdd;
            }

            // Dilatação curta (2–6 px). Raios maiores carimbam cópias da sprite.
            float Dilate(float2 suv, float r)
            {
                float a = SampSword(suv).a;
                const float s = 0.70710678;
                a = max(a, SampSword(suv + float2(r, 0)).a);
                a = max(a, SampSword(suv + float2(-r, 0)).a);
                a = max(a, SampSword(suv + float2(0, r)).a);
                a = max(a, SampSword(suv + float2(0, -r)).a);
                a = max(a, SampSword(suv + float2(s, s) * r).a);
                a = max(a, SampSword(suv + float2(-s, s) * r).a);
                a = max(a, SampSword(suv + float2(s, -s) * r).a);
                a = max(a, SampSword(suv + float2(-s, -s) * r).a);
                return a;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float pad = saturate(_Pad);
                float2 uv = i.texcoord;
                float2 suv = OverlayToSword(uv, pad);

                float4 sword = SampSword(suv);
                // A arte da espada fica original; o tint do canvas só vale no alpha.
                sword.a *= i.color.a;
                float a0 = sword.a;

                float aura = saturate(_Aura);
                float t = _AnimTime;
                float px = max(_Px, 1.0 / 64.0);
                float pulse = 0.86 + 0.14 * sin(t * 3.14159265);

                float3 core = _CoreColor.rgb;
                float3 accent = _AccentColor.rgb;
                if (_HoverKind > 1.5)
                {
                    // Interação: o mesmo glow, ciano mais forte. A espada não muda.
                    core = float3(0.45, 0.97, 1.0);
                    accent = float3(0.55, 0.72, 1.0);
                    pulse = 0.92 + 0.16 * sin(t * 3.14159265);
                }
                else if (_HoverKind > 0.5)
                {
                    // Ataque: o mesmo glow em vermelho / ouro.
                    core = float3(1.0, 0.36, 0.08);
                    accent = float3(1.0, 0.72, 0.16);
                }

                // Glow de silhueta, 2 / 4 / 6 px (ciano no miolo, violeta na borda).
                float a2 = Dilate(suv, 2.0 * px);
                float a4 = Dilate(suv, 4.0 * px);
                float a6 = Dilate(suv, 6.0 * px);
                float inner = saturate(a2 - a0);
                float mid   = saturate(a4 - a2);
                float outer = saturate(a6 - a4);
                float3 glowRgb = core * (inner * 1.05 + mid * 0.55) * pulse
                               + accent * (outer * 0.90 + mid * 0.35);
                float glowA = saturate(inner * 0.72 + mid * 0.42 + outer * 0.26) * aura;

                // Halo escuro: anel curto da silhueta + disco radial bem suave.
                float darkRing = pow(saturate(Dilate(suv, 3.0 * px) - a0 * 0.8), 1.15) * 0.50;
                float2 tipS = float2(4.0 / 128.0, 1.0 - 4.0 / 128.0);
                float2 hiltS = float2(0.93, 0.07);
                float2 midS = lerp(hiltS, tipS, 0.42);
                float2 dn = (suv - midS) / float2(0.62, 0.70);
                float radial = saturate(1.0 - dot(dn, dn));
                radial = radial * radial * 0.30;
                float darkA = saturate(max(darkRing, radial)) * (0.80 + 0.20 * aura);
                float3 darkRgb = _OutlineColor.rgb;

                float2 axis = normalize(tipS - hiltS);
                float2 perp = float2(-axis.y, axis.x);
                float along = dot(suv - hiltS, axis);
                float side = dot(suv - hiltS, perp);

                // 4 filetes finos (~2 px) que sobem a lâmina e se desprendem um pouco da ponta.
                float wisp = 0;
                [unroll]
                for (int w = 0; w < 4; w++)
                {
                    float fw = (float)w;
                    float side0 = (fw - 1.5) * 0.020;
                    float2 flow = float2(along * 6.2 - t * (0.90 + fw * 0.11), (side - side0) * 16.0 + fw * 2.4);
                    float n = Fbm(flow);
                    float dist = side - side0 - (n - 0.5) * 0.028;
                    float sigma = 2.0 * px;
                    float rib = exp(-dist * dist / max(1e-6, sigma * sigma));
                    float alongMask = smoothstep(-0.04, 0.14, along) * smoothstep(1.45, 1.00, along);
                    float wave = 0.45 + 0.55 * sin(along * 11.0 - t * 2.7 + fw * 1.4 + n * 3.5);
                    wisp += rib * alongMask * (0.35 + 0.65 * n) * wave;
                }
                wisp = saturate(wisp) * aura * pulse * 0.88;
                float wispA = wisp * 0.70;
                float3 wispRgb = lerp(core, accent, 0.35);

                // No máximo 6 estrelinhas pequenas.
                float spark = 0;
                [unroll]
                for (int k = 0; k < 6; k++)
                {
                    float seed = Hash21(float2(k, 17.3));
                    float per = 1.70 + 0.70 * Hash21(float2(k, 9.1));
                    float ph = frac(t / per + seed);
                    float spawnAlong = 0.28 + 0.70 * Hash21(float2(k, 3.7));
                    float spawnSide = (Hash21(float2(k, 5.2)) - 0.5) * 0.045;
                    float2 pos = hiltS + axis * spawnAlong + perp * spawnSide;
                    pos += (axis * 0.18 + float2(-0.015, 0.10)) * ph;
                    pos += perp * sin(ph * 6.2832 + seed * 8.0) * 0.012;
                    float life = smoothstep(0.0, 0.12, ph) * smoothstep(1.0, 0.62, ph);
                    float2 q = suv - pos;
                    float d = length(q);
                    float coreDot = pow(saturate(1.0 - d / (1.2 * px)), 3.5);
                    float arm = 2.8 * px;
                    float thin = 0.55 * px;
                    float cross = max(0.0, 1.0 - abs(q.x) / thin) * max(0.0, 1.0 - abs(q.y) / arm)
                                + max(0.0, 1.0 - abs(q.y) / thin) * max(0.0, 1.0 - abs(q.x) / arm);
                    spark += (coreDot * 1.35 + cross * 0.55) * life;
                }
                spark *= aura;

                // Fita curta a partir da ponta, no sentido contrário da velocidade (~0,15 s).
                // Cabe no pad (sem cópia da sprite). Some quando o mouse para.
                float sizePx = max(_SizePx, 1.0);
                float2 tipOv = pad + tipS * (1.0 - 2.0 * pad);
                float speed = length(_Velocity.xy);
                float trail = 0;
                if (speed > 80.0 && aura > 0.01)
                {
                    float2 dir = -_Velocity.xy / speed; // origem da fita: para trás
                    float2 d = (uv - tipOv) * sizePx;   // em pixels do overlay
                    float along = dot(d, dir);
                    float perp = dot(d, float2(-dir.y, dir.x));
                    float maxLen = min(speed * 0.15, 48.0);
                    float width = lerp(4.6, 1.6, saturate(along / max(maxLen, 1.0)));
                    float rib = exp(- (perp * perp) / (width * width));
                    float fade = smoothstep(-1.2, 2.0, along) * smoothstep(maxLen, maxLen * 0.55, along);
                    float speedK = saturate((speed - 80.0) / 640.0);
                    trail = rib * fade * lerp(0.20, 0.80, speedK);
                }

                // Atrás: halo escuro → glow de silhueta → filetes → fita. Na frente: a espada original.
                float4 col = float4(darkRgb, darkA);
                col.rgb = col.rgb * (1.0 - glowA) + glowRgb;
                col.a = saturate(col.a * (1.0 - glowA) + glowA);

                col.rgb = col.rgb * (1.0 - wispA) + wispRgb * wisp;
                col.a = saturate(col.a + wispA * (1.0 - col.a) * 1.2);

                float trailA = saturate(trail) * 0.85;
                float3 trailRgb = lerp(core, accent, 0.28);
                col.rgb = col.rgb * (1.0 - trailA) + trailRgb;
                col.a = saturate(col.a + trailA * (1.0 - col.a));

                col.rgb = sword.rgb * a0 + col.rgb * (1.0 - a0);
                col.a = saturate(a0 + col.a * (1.0 - a0));

                float3 sparkRgb = lerp(core, float3(0.90, 0.97, 1.0), 0.5);
                // Faíscas no glow e bem leves sobre a lâmina, sem tapar a silhueta.
                float sparkVis = spark * (0.55 + 0.45 * (1.0 - a0));
                col.rgb += sparkRgb * sparkVis * 1.05;
                col.a = saturate(col.a + spark * 0.35 * (1.0 - a0));

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif
                return col;
            }
            ENDCG
        }
    }
    FallBack "UI/Default"
}
