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

            // Amostragem gaussiana radial suave em anéis escalonados (sem max/dilatação dura).
            // Produz uma aura contínua e aveludada ao redor da silhueta, sem degraus ou "borrão de tinta".
            void SampleGaussianAura(float2 suv, float px, out float tightGlow, out float midGlow, out float wideGlow)
            {
                float c = SampSword(suv).a;

                // Anel 1 (r = 1.7 px) e Anel 2 (r = 3.8 px): halo interno sedoso colado na silhueta.
                float ring1 = 0.0;
                float ring2 = 0.0;
                float ring3 = 0.0;
                float ring4 = 0.0;

                const float TWO_PI = 6.2831853;
                [unroll]
                for (int k = 0; k < 12; k++)
                {
                    float fk = (float)k;
                    float a1 = (fk / 12.0) * TWO_PI;
                    float a2 = ((fk + 0.5) / 12.0) * TWO_PI;
                    float a3 = ((fk + 0.25) / 12.0) * TWO_PI;
                    float a4 = ((fk + 0.75) / 12.0) * TWO_PI;

                    float2 d1 = float2(cos(a1), sin(a1));
                    float2 d2 = float2(cos(a2), sin(a2));
                    float2 d3 = float2(cos(a3), sin(a3));
                    float2 d4 = float2(cos(a4), sin(a4));

                    ring1 += SampSword(suv + d1 * (1.7 * px)).a;
                    ring2 += SampSword(suv + d2 * (3.8 * px)).a;
                    ring3 += SampSword(suv + d3 * (7.2 * px)).a;
                    ring4 += SampSword(suv + d4 * (11.8 * px)).a;
                }

                ring1 *= (1.0 / 12.0);
                ring2 *= (1.0 / 12.0);
                ring3 *= (1.0 / 12.0);
                ring4 *= (1.0 / 12.0);

                tightGlow = c * 0.22 + ring1 * 0.50 + ring2 * 0.28;
                midGlow   = ring2 * 0.42 + ring3 * 0.43 + ring4 * 0.15;
                wideGlow  = ring3 * 0.45 + ring4 * 0.55;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float pad = saturate(_Pad);
                float2 uv = i.texcoord;
                float2 suv = OverlayToSword(uv, pad);

                float4 sword = SampSword(suv);
                // A arte do cursor fica original; o tint do canvas só vale no alpha.
                sword.a *= i.color.a;
                float a0 = sword.a;

                float aura = saturate(_Aura);
                float t = _AnimTime;
                float px = max(_Px, 1.0 / 64.0);
                float pulse = 0.90 + 0.10 * sin(t * 2.8);

                float3 core = _CoreColor.rgb;
                float3 accent = _AccentColor.rgb;
                if (_HoverKind > 1.5)
                {
                    // Interação: aura ciano celestial luminosa.
                    core = float3(0.45, 0.97, 1.0);
                    accent = float3(0.48, 0.68, 1.0);
                    pulse = 0.94 + 0.12 * sin(t * 3.14159265);
                }
                else if (_HoverKind > 0.5)
                {
                    // Ataque: aura quente em brasa / ouro suave.
                    core = float3(1.0, 0.42, 0.12);
                    accent = float3(1.0, 0.70, 0.18);
                }

                // 1) Aura gaussiana contínua (zero degraus, zero contorno pintado duro).
                // Curva exponencial suave (1 - exp(-k*g)) preserva o brilho etéreo tanto na lâmina fina quanto na luva.
                float tightG, midG, wideG;
                SampleGaussianAura(suv, px, tightG, midG, wideG);

                // Respiração orgânica sutil no véu externo para sensação de energia viva.
                float mistNoise = 0.88 + 0.12 * Fbm(suv * 4.2 + float2(-t * 0.42, t * 0.31));
                float tightSoft = 1.0 - exp(-saturate(tightG) * 2.35);
                float midSoft   = (1.0 - exp(-saturate(midG)   * 2.75)) * mistNoise;
                float wideSoft  = (1.0 - exp(-saturate(wideG)  * 2.20)) * smoothstep(0.0, 0.16, wideG) * mistNoise;

                // Névoa radial ultrassuave que dissolve a 0 bem antes da borda do quad (_Pad).
                float2 centerDist = (uv - 0.5) * 2.0;
                float edgeFade = smoothstep(0.96, 0.48, length(centerDist));

                float auraA = saturate(tightSoft * 0.42 + midSoft * 0.36 + wideSoft * 0.24) * pulse * aura * edgeFade;
                float coreMix = saturate(tightSoft * 1.05 + midSoft * 0.35);
                float3 innerTint = lerp(core, float3(0.90, 0.98, 1.0), tightSoft * 0.32);
                float3 auraRgb = lerp(accent, innerTint, coreMix);

                // Sombra sutil de contraste APENAS quando o jogador desliga a aura nas opções.
                float shadowA = pow(saturate(tightG), 1.3) * 0.30 * (1.0 - aura) * edgeFade;
                float3 shadowRgb = _OutlineColor.rgb;

                // Eixo diagonal (ponta -> base) para fios etéreos e brilhos estelares.
                float2 tipS = float2(4.0 / 128.0, 1.0 - 4.0 / 128.0);
                float2 hiltS = float2(0.93, 0.07);
                float2 axis = normalize(tipS - hiltS);
                float2 perp = float2(-axis.y, axis.x);
                float along = dot(suv - hiltS, axis);
                float side = dot(suv - hiltS, perp);

                // 2) Véu etéreo sutil que flui junto à aura (mascarado pela silhueta suavizada).
                float wisp = 0.0;
                [unroll]
                for (int w = 0; w < 3; w++)
                {
                    float fw = (float)w;
                    float side0 = (fw - 1.0) * 0.032;
                    float2 flow = float2(along * 4.8 - t * (0.75 + fw * 0.12), (side - side0) * 11.0 + fw * 2.1);
                    float n = Fbm(flow);
                    float dist = side - side0 - (n - 0.5) * 0.045;
                    float sigma = 3.2 * px;
                    float rib = exp(-dist * dist / max(1e-6, sigma * sigma));
                    float alongMask = smoothstep(-0.02, 0.18, along) * smoothstep(1.24, 0.88, along);
                    float wave = 0.50 + 0.50 * sin(along * 8.0 - t * 2.2 + fw * 1.6 + n * 3.0);
                    wisp += rib * alongMask * (0.40 + 0.60 * n) * wave;
                }
                float silhouetteEnvelope = saturate(midG * 1.45 + wideG * 1.20);
                float wispA = saturate(wisp) * silhouetteEnvelope * aura * pulse * 0.22 * edgeFade;
                float3 wispRgb = lerp(core, accent, 0.35);

                // 3) 5 micro-estrelinhas delicadas (pontinhos cintilantes finos, sem cruzes grossas).
                float spark = 0.0;
                [unroll]
                for (int k = 0; k < 5; k++)
                {
                    float seed = Hash21(float2(k, 17.3));
                    float per = 1.90 + 0.80 * Hash21(float2(k, 9.1));
                    float ph = frac(t / per + seed);
                    float spawnAlong = 0.26 + 0.66 * Hash21(float2(k, 3.7));
                    float spawnSide = (Hash21(float2(k, 5.2)) - 0.5) * 0.14;
                    float2 pos = hiltS + axis * spawnAlong + perp * spawnSide;
                    pos += (axis * 0.14 + float2(-0.012, 0.08)) * ph;
                    pos += perp * sin(ph * 6.2832 + seed * 8.0) * 0.014;
                    float life = smoothstep(0.0, 0.16, ph) * smoothstep(1.0, 0.58, ph);
                    float2 q = suv - pos;
                    float d = length(q);
                    float coreDot = exp(-(d * d) / max(1e-6, (0.95 * px) * (0.95 * px)));
                    float arm = 2.0 * px;
                    float thin = 0.42 * px;
                    float cross = max(0.0, 1.0 - abs(q.x) / thin) * max(0.0, 1.0 - abs(q.y) / arm)
                                + max(0.0, 1.0 - abs(q.y) / thin) * max(0.0, 1.0 - abs(q.x) / arm);
                    spark += (coreDot * 0.85 + cross * 0.25) * life;
                }
                spark *= aura * edgeFade;

                // 4) Fita curta e fluida a partir da ponta ao mover o mouse rapidamente.
                float sizePx = max(_SizePx, 1.0);
                float2 tipOv = pad + tipS * (1.0 - 2.0 * pad);
                float speed = length(_Velocity.xy);
                float trail = 0.0;
                if (speed > 80.0 && aura > 0.01)
                {
                    float2 dir = -_Velocity.xy / speed;
                    float2 d = (uv - tipOv) * sizePx;
                    float tAlong = dot(d, dir);
                    float tPerp = dot(d, float2(-dir.y, dir.x));
                    float maxLen = min(speed * 0.14, 44.0);
                    float width = lerp(3.8, 1.3, saturate(tAlong / max(maxLen, 1.0)));
                    float rib = exp(-(tPerp * tPerp) / (width * width));
                    float fade = smoothstep(-1.0, 2.5, tAlong) * smoothstep(maxLen, maxLen * 0.45, tAlong);
                    float speedK = saturate((speed - 80.0) / 640.0);
                    trail = rib * fade * lerp(0.16, 0.62, speedK);
                }
                float trailA = saturate(trail) * 0.72 * edgeFade;
                float3 trailRgb = lerp(core, accent, 0.30);

                // 5) Composição limpa em espaço pré-multiplicado (Porter-Duff "over")
                // e des-pré-multiplicação no final para Blend SrcAlpha OneMinusSrcAlpha sem borda cinza/leitosa.
                float3 pmRgb = shadowRgb * shadowA;
                float outA = shadowA;

                pmRgb = auraRgb * auraA + pmRgb * (1.0 - auraA);
                outA  = auraA + outA * (1.0 - auraA);

                pmRgb = wispRgb * wispA + pmRgb * (1.0 - wispA);
                outA  = wispA + outA * (1.0 - wispA);

                pmRgb = trailRgb * trailA + pmRgb * (1.0 - trailA);
                outA  = trailA + outA * (1.0 - trailA);

                // Cursor nítido na frente, com anti-aliasing perfeito sobre a aura.
                pmRgb = sword.rgb * a0 + pmRgb * (1.0 - a0);
                outA  = a0 + outA * (1.0 - a0);

                // Brilhos estelares sutis no halo (e quase imperceptíveis sobre a arte).
                float3 sparkRgb = lerp(core, float3(0.94, 0.98, 1.0), 0.55);
                float sparkVis = spark * (0.28 + 0.52 * (1.0 - a0));
                pmRgb += sparkRgb * sparkVis * 0.75;
                outA = saturate(outA + spark * 0.22 * (1.0 - a0));

                float3 finalRgb = (outA > 1e-4) ? (pmRgb / outA) : float3(0.0, 0.0, 0.0);
                float4 col = float4(saturate(finalRgb), saturate(outA));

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
