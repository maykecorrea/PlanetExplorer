Shader "UI/CelestialManaCursor"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _AnimTime ("Anim Time", Float) = 0
        _Aura ("Aura", Range(0,1)) = 1
        _Pad ("Texture Pad", Range(0,0.49)) = 0.314
        _CoreColor ("Core", Color) = (0.310, 0.765, 1.000, 1)
        _AccentColor ("Accent", Color) = (0.478, 0.361, 1.000, 1)
        _OutlineColor ("Outline", Color) = (0.015, 0.030, 0.080, 0.94)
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
                sword.rgb *= i.color.rgb;
                sword.a *= i.color.a;

                // Raio em UV da espada: o pad do overlay vira o alcance do halo.
                float unit = 1.0 / max(1e-4, 1.0 - 2.0 * pad);
                float rClose = 0.055 * unit;
                float rMid = 0.115 * unit;
                float rFar = 0.210 * unit;

                float a0 = sword.a;
                float aClose = Dilate(suv, rClose);
                float aMid = Dilate(suv, rMid);
                float aFar = Dilate(suv, rFar);

                // Halo escuro macio por baixo — lê em areia clara e em caverna escura.
                float outlineMask = saturate(aFar * 1.35 - a0 * 0.35);
                outlineMask = pow(outlineMask, 0.55);
                float4 outline = _OutlineColor;
                outline.a *= outlineMask * (0.92 + 0.20 * _Aura);

                float t = _AnimTime;
                float aura = saturate(_Aura);

                // Pulso lento da mana (ciclo ~2,0 s).
                float pulse = 0.78 + 0.22 * sin(t * 3.14159265);

                float3 core = _CoreColor.rgb;
                float3 accent = _AccentColor.rgb;
                if (_HoverKind > 1.5)
                {
                    // Interagível: ciano mais forte, mais brilho.
                    core = lerp(core, float3(0.55, 1.0, 1.0), 0.55);
                    accent = lerp(accent, float3(0.35, 0.80, 1.0), 0.40);
                    pulse = 0.92 + 0.28 * sin(t * 3.14159265);
                }
                else if (_HoverKind > 0.5)
                {
                    // Inimigo: vermelho / ouro.
                    core = float3(1.0, 0.28, 0.08);
                    accent = float3(1.0, 0.72, 0.16);
                }

                float glowClose = saturate(aClose - a0 * 0.35);
                float glowMid = saturate(aMid - a0 * 0.15) * (1.0 - a0 * 0.4);
                float glowFar = saturate(aFar - aMid * 0.55);

                float3 glowRgb = core * (glowClose * 1.45 * pulse + glowMid * 1.05)
                               + accent * (glowFar * 0.85 + glowMid * 0.40);
                float glowA = saturate(glowClose * 1.05 + glowMid * 0.75 + glowFar * 0.48) * aura;

                // Eixo da lâmina: punho (baixo-direita) → ponta (alto-esquerda).
                float2 tipS = float2(4.0 / 128.0, 1.0 - 4.0 / 128.0);
                float2 hiltS = float2(0.93, 0.07);
                float2 axis = normalize(tipS - hiltS);
                float2 perp = float2(-axis.y, axis.x);
                float along = dot(suv - hiltS, axis);
                float side = dot(suv - hiltS, perp);

                float2 flowUv = float2(along * 5.4 - t * 1.05, side * 9.0 + t * 0.18);
                float n = Fbm(flowUv);
                float n2 = Fbm(flowUv * 1.7 + 11.3);

                float rib = exp(-side * side * 70.0);
                float alongMask = smoothstep(-0.08, 0.18, along) * smoothstep(1.45, 0.42, along);
                float filament = rib * alongMask * saturate(0.25 + 0.85 * n);
                filament *= 0.45 + 0.55 * sin(along * 14.0 - t * 3.2 + n * 6.28);
                // Fios extras que sobem e se desprendem da ponta.
                float offTip = exp(-length(suv - (tipS + axis * 0.12 + float2(0, 0.06))) * 9.0);
                float lift = saturate(0.15 + n2) * smoothstep(0.55, 1.15, along) * exp(-abs(side) * 7.0);
                float wisp = saturate(filament * 1.55 + offTip * 0.95 + lift * 0.85) * aura * pulse;

                // Estrelinhas que nascem na lâmina e sobem (~1,6–2,4 s).
                float spark = 0;
                [unroll]
                for (int k = 0; k < 7; k++)
                {
                    float seed = Hash21(float2(k, 17.3));
                    float per = 1.65 + 0.75 * Hash21(float2(k, 9.1));
                    float ph = frac(t / per + seed);
                    float spawnAlong = 0.22 + 0.75 * Hash21(float2(k, 3.7));
                    float spawnSide = (Hash21(float2(k, 5.2)) - 0.5) * 0.055;
                    float2 pos = hiltS + axis * spawnAlong + perp * spawnSide;
                    pos += (axis * 0.26 + float2(-0.02, 0.13)) * ph;
                    pos += perp * sin(ph * 6.2832 + seed * 8.0) * 0.018;
                    float life = smoothstep(0.0, 0.14, ph) * smoothstep(1.0, 0.58, ph);
                    float2 q = suv - pos;
                    float d = length(q);
                    float coreDot = pow(saturate(1.0 - d / 0.022), 3.0);
                    float cross = max(0.0, 1.0 - abs(q.x) * 70.0) * max(0.0, 1.0 - abs(q.y) * 13.0)
                                + max(0.0, 1.0 - abs(q.y) * 70.0) * max(0.0, 1.0 - abs(q.x) * 13.0);
                    spark += (coreDot * 2.10 + cross * 1.15) * life;
                }
                spark *= aura;

                // Composição: outline → glow/wisps → espada → sparkles.
                float4 col = outline;
                float3 addRgb = glowRgb * glowA + (core * 0.90 + accent * 0.55) * wisp * 1.15;
                float addA = saturate(glowA + wisp * 0.88);
                col.rgb = col.rgb * (1.0 - addA) + addRgb;
                col.a = saturate(col.a + addA);

                // A lâmina ganha um véu de mana sem perder o metal.
                if (a0 > 0.01)
                {
                    float edge = saturate(1.0 - a0 * 0.55) + 0.15;
                    sword.rgb = lerp(sword.rgb, sword.rgb + core * 0.28 * pulse, aura * edge * a0);
                }

                col.rgb = sword.rgb * sword.a + col.rgb * (1.0 - sword.a);
                col.a = saturate(col.a + sword.a);

                float3 sparkRgb = lerp(core, float3(0.85, 0.95, 1.0), 0.45) * spark;
                col.rgb += sparkRgb * 1.25;
                col.a = saturate(col.a + spark * 0.75);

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
