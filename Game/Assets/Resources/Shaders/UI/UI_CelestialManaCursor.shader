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
        _MenuParticles ("Menu Rising Blue Particles", Range(0,1)) = 0
        _ClickPulse ("Soft Click Mana Pulse", Range(0,1)) = 0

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
            float _MenuParticles;
            float _ClickPulse;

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
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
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
                return tex2Dlod(_MainTex, float4(suv, 0.0, 0.0)) + _TextureSampleAdd;
            }

            float3 SrgbToShaderRgb(float3 c)
            {
                #ifndef UNITY_COLORSPACE_GAMMA
                return GammaToLinearSpace(c);
                #else
                return c;
                #endif
            }

            // Amostragem gaussiana radial suave em quatro aneis (zero degraus ou borda dura).
            void SampleGaussianAura(float2 suv, float px, out float tightGlow, out float midGlow, out float wideGlow)
            {
                float c = SampSword(suv).a;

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

                    ring1 += SampSword(suv + d1 * (1.5 * px)).a;
                    ring2 += SampSword(suv + d2 * (3.2 * px)).a;
                    ring3 += SampSword(suv + d3 * (5.6 * px)).a;
                    ring4 += SampSword(suv + d4 * (8.6 * px)).a;
                }

                ring1 *= (1.0 / 12.0);
                ring2 *= (1.0 / 12.0);
                ring3 *= (1.0 / 12.0);
                ring4 *= (1.0 / 12.0);

                tightGlow = c * 0.24 + ring1 * 0.48 + ring2 * 0.28;
                midGlow   = ring2 * 0.46 + ring3 * 0.40 + ring4 * 0.14;
                wideGlow  = ring3 * 0.50 + ring4 * 0.50;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                const float TWO_PI = 6.2831853;

                float pad = saturate(_Pad);
                float2 uv = i.texcoord;
                float2 suv = OverlayToSword(uv, pad);

                float4 sword = SampSword(suv);
                // A arte do cursor fica original; o tint do canvas atua somente no alpha.
                sword.a *= i.color.a;
                float a0 = sword.a;

                float aura = saturate(_Aura);
                float menuPart = saturate(_MenuParticles);
                float useMenu = (menuPart > 0.01 && aura > 0.01) ? menuPart : 0.0;
                float origMask = 1.0 - useMenu;
                float clickPulse = saturate(_ClickPulse) * aura;

                // Mantem precisao FP32 estavel mesmo apos horas de jogo.
                float t = fmod(max(_AnimTime, 0.0), 4096.0);
                float px = max(_Px, 1.0 / 64.0);
                float sizePx = max(_SizePx, 1.0);
                float pulse = 0.91 + 0.09 * sin(t * 2.4);

                // _CoreColor e _AccentColor ja chegam em espaco linear quando Linear esta ativo.
                // SrgbToShaderRgb e aplicado apenas a literais sRGB fixos.
                float3 core = _CoreColor.rgb;
                float3 accent = _AccentColor.rgb;
                float3 sapphireCol = lerp(SrgbToShaderRgb(float3(0.173, 0.420, 1.000)), accent, lerp(0.28, 0.14, useMenu));
                float3 azureCol    = lerp(SrgbToShaderRgb(float3(0.282, 0.808, 1.000)), core,   lerp(0.30, 0.18, useMenu));
                float3 iceCol      = SrgbToShaderRgb(float3(0.925, 0.976, 1.000));

                if (_HoverKind > 1.5)
                {
                    // Interacao: ciano celestial / perola luminosa.
                    core        = SrgbToShaderRgb(float3(0.450, 0.970, 1.000));
                    accent      = SrgbToShaderRgb(float3(0.380, 0.680, 1.000));
                    sapphireCol = SrgbToShaderRgb(float3(0.260, 0.640, 1.000));
                    azureCol    = SrgbToShaderRgb(float3(0.500, 0.980, 1.000));
                    iceCol      = SrgbToShaderRgb(float3(0.950, 0.996, 1.000));
                    pulse = 0.93 + 0.09 * sin(t * 2.8);
                }
                else if (_HoverKind > 0.5)
                {
                    // Ataque: ambar / ouro quente sedoso.
                    core        = SrgbToShaderRgb(float3(1.000, 0.480, 0.140));
                    accent      = SrgbToShaderRgb(float3(1.000, 0.720, 0.220));
                    sapphireCol = SrgbToShaderRgb(float3(0.940, 0.380, 0.090));
                    azureCol    = SrgbToShaderRgb(float3(1.000, 0.760, 0.280));
                    iceCol      = SrgbToShaderRgb(float3(1.000, 0.955, 0.835));
                }

                // 1) Aura gaussiana continua e sedosa colada na silhueta (zero borrao escuro).
                float tightG, midG, wideG;
                SampleGaussianAura(suv, px, tightG, midG, wideG);

                // Fluxo ascendente sutil no veu (-Y no ruido produz subida suave em +Y na UV).
                float mistNoise = 0.91 + 0.09 * Fbm(suv * 3.8 + float2(-t * 0.16, -t * 0.42));
                float tightSoft = 1.0 - exp(-saturate(tightG) * lerp(2.35, 2.65, useMenu));
                float midSoft   = (1.0 - exp(-saturate(midG)   * lerp(2.55, 2.25, useMenu))) * mistNoise;
                float wideSoft  = (1.0 - exp(-saturate(wideG)  * lerp(1.75, 1.35, useMenu))) * smoothstep(0.0, 0.24, wideG) * mistNoise;

                // Dissolve radial suave garantindo alpha 0.000 na borda inteira do quad.
                float2 centerDist = (uv - 0.5) * 2.0;
                float centerLen = length(centerDist);
                float auraEdgeFade = 1.0 - smoothstep(0.48, 0.94, centerLen);
                float partEdgeFade = 1.0 - smoothstep(0.60, 0.95, centerLen);

                float lift = 1.0 + 0.25 * clickPulse;
                float gameAuraA = saturate(tightSoft * 0.44 + midSoft * 0.32 + wideSoft * 0.10);
                float menuAuraA = saturate(tightSoft * 0.52 + midSoft * 0.28 + wideSoft * 0.10);
                float auraA = lerp(gameAuraA, menuAuraA, useMenu) * pulse * lift * aura * auraEdgeFade;

                float coreMix = saturate(tightSoft * 1.08 + midSoft * 0.32);
                float3 gameInner = lerp(core, iceCol, tightSoft * 0.30);
                float3 menuInner = lerp(azureCol, iceCol, tightSoft * 0.42);
                float3 auraRgb = lerp(lerp(accent, sapphireCol, useMenu), lerp(gameInner, menuInner, useMenu), coreMix);

                // Sombra sutil de contraste APENAS quando a aura esta desligada nas opcoes.
                float shadowA = pow(max(saturate(tightG), 1e-4), 1.3) * 0.30 * (1.0 - aura) * auraEdgeFade;
                float3 shadowRgb = _OutlineColor.rgb;

                // Centro optico do sprite e palma da manopla em pixels do quad.
                float2 spriteCenterS = float2(0.506, 0.494);
                float2 centerOv = pad + spriteCenterS * (1.0 - 2.0 * pad);
                float2 palmS = float2(0.514, 0.490);
                float2 palmOv = pad + palmS * (1.0 - 2.0 * pad);
                float2 pPx = (uv - centerOv) * sizePx;
                float2 pulseCenterOv = lerp(centerOv, palmOv, useMenu);
                float2 cPx = (uv - pulseCenterOv) * sizePx;
                float rPulsePx = length(cPx);

                // Parallax sutil oposto ao movimento (com teto suave para nunca cortar na borda).
                float speed = length(_Velocity.xy);
                float2 rawLag = -_Velocity.xy * 0.014;
                float lagLen = length(rawLag);
                float maxLag = lerp(8.0, 13.0, useMenu);
                float2 velLag = rawLag * (maxLag / max(lagLen, maxLag));

                // 2) Veu etereo e fita curta de velocidade preservados no gameplay (origMask).
                float wispA = 0.0;
                float3 wispRgb = lerp(core, accent, 0.35);
                float trailA = 0.0;
                float3 trailRgb = lerp(core, accent, 0.30);

                if (origMask > 0.001 && aura > 0.01)
                {
                    float2 tipS = float2(4.0 / 128.0, 1.0 - 4.0 / 128.0);
                    float2 hiltS = float2(0.93, 0.07);
                    float2 axis = normalize(tipS - hiltS);
                    float2 perp = float2(-axis.y, axis.x);
                    float along = dot(suv - hiltS, axis);
                    float side = dot(suv - hiltS, perp);

                    float wisp = 0.0;
                    [unroll]
                    for (int w = 0; w < 3; w++)
                    {
                        float fw = (float)w;
                        float side0 = (fw - 1.0) * 0.036;
                        float2 flow = float2(along * 4.4 - t * (0.72 + fw * 0.12), (side - side0) * 9.5 + fw * 2.1);
                        float n = Fbm(flow);
                        float dist = side - side0 - (n - 0.5) * 0.055;
                        float sigma = 5.2 * px;
                        float rib = exp(-(dist * dist) / max(1e-6, sigma * sigma));
                        float alongMask = smoothstep(-0.02, 0.20, along) * (1.0 - smoothstep(0.84, 1.22, along));
                        float wave = 0.50 + 0.50 * sin(along * 6.5 - t * 2.1 + fw * 1.6 + n * 2.8);
                        wisp += rib * alongMask * (0.45 + 0.55 * n) * wave;
                    }
                    float silhouetteEnvelope = saturate(midG * 1.40 + wideG * 1.15);
                    wispA = saturate(wisp) * silhouetteEnvelope * aura * pulse * 0.11 * auraEdgeFade * origMask;

                    float2 tipOv = pad + tipS * (1.0 - 2.0 * pad);
                    float trail = 0.0;
                    if (speed > 80.0)
                    {
                        float2 dir = -_Velocity.xy / max(speed, 1e-4);
                        float2 d = (uv - tipOv) * sizePx;
                        float tAlong = dot(d, dir);
                        float tPerp = dot(d, float2(-dir.y, dir.x));
                        float maxLen = min(speed * 0.14, 44.0);
                        float width = lerp(3.6, 1.2, saturate(tAlong / max(maxLen, 1.0)));
                        float rib = exp(-(tPerp * tPerp) / max(1.0, width * width));
                        float fade = smoothstep(-1.0, 2.5, tAlong) * (1.0 - smoothstep(maxLen * 0.45, maxLen, tAlong));
                        float speedK = saturate((speed - 80.0) / 640.0);
                        trail = rib * fade * lerp(0.16, 0.58, speedK);
                    }
                    trailA = saturate(trail) * 0.68 * auraEdgeFade * origMask;
                }

                // 3) Particulas limpas de luz azul subindo (+Y) e orbitando suavemente ao redor do cursor.
                float pBloomSum = 0.0;
                float pHaloSum  = 0.0;
                float pCoreSum  = 0.0;

                if (aura > 0.01)
                {
                    float modeScale = lerp(0.76, 1.00, useMenu);
                    float spreadX   = lerp(24.0, 38.0, useMenu);
                    float riseBase  = lerp(36.0, 62.0, useMenu);
                    float riseSpan  = lerp(16.0, 24.0, useMenu);
                    float birthY    = lerp(-12.0, -24.0, useMenu);
                    float pGainMode = lerp(0.74, 1.00, useMenu) * lift;

                    // A) 16 motes ascendentes em 3 profundidades (poeira estelar -> orbes -> bokeh principal).
                    for (int k = 0; k < 16; k++)
                    {
                        float fk = (float)k;
                        float per = lerp(1.65, 3.10, Hash21(float2(fk, 9.7)));
                        float rawT = t / per + frac(fk * 0.61803399 + Hash21(float2(fk, 17.3)) * 0.24);
                        float cyc = fmod(floor(rawT), 4096.0);
                        float ph = frac(rawT);

                        float seed = cyc * 1.13 + fk * 7.31;
                        // Distribuicao horizontal estratificada (proporcao aurea) evita agrupamentos.
                        float baseSlot = frac(fk * 0.61803399) - 0.5;
                        float xJitter = (Hash21(float2(seed, 3.1)) - 0.5) * 0.26;
                        float startX = (baseSlot * 1.70 + xJitter) * spreadX * lerp(0.80, 1.10, ph);

                        float swayFreq = lerp(1.0, 1.85, Hash21(float2(seed, 5.4)));
                        float swayAmp  = lerp(3.2, 8.5, Hash21(float2(seed, 7.9))) * modeScale;
                        float sway = sin(ph * TWO_PI * swayFreq + seed * 4.1) * swayAmp;

                        float startY = birthY + Hash21(float2(seed, 11.2)) * lerp(15.0, 22.0, useMenu);
                        float travelY = riseBase + Hash21(float2(seed, 13.8)) * riseSpan;
                        float riseEase = ph * (0.82 + 0.18 * ph);

                        float depthK = (k < 4) ? 1.00 : ((k < 10) ? 0.72 : 0.45);
                        float2 motePos = float2(startX + sway, startY + travelY * riseEase) + velLag * (ph * depthK);

                        // Curva de vida sedosa: nasce suave atras do cursor e dissolve no topo antes da borda.
                        float life = smoothstep(0.0, 0.16, ph) * (1.0 - smoothstep(0.45, 1.0, ph));
                        float twFreq = lerp(2.2, 5.0, Hash21(float2(fk, 23.1)));
                        float twinkle = (k < 10)
                            ? (0.84 + 0.16 * sin(t * twFreq + seed * 5.7))
                            : (0.64 + 0.36 * sin(t * twFreq + seed * 9.3));

                        // Tamanhos refinados em pixels: poeira fina (0.7-1.1 px) ate bokeh sedoso (1.8-2.9 px).
                        float sizeSeed = Hash21(float2(seed, 29.4));
                        float coreR = (k < 4)
                            ? lerp(1.18, 1.66, sizeSeed)
                            : ((k < 10) ? lerp(0.84, 1.24, sizeSeed) : lerp(0.56, 0.88, sizeSeed));
                        coreR *= modeScale * lerp(0.84, 1.12, life);

                        float haloR  = coreR * 2.55;
                        float bloomR = coreR * 4.70;

                        float2 q = pPx - motePos;
                        float d2 = dot(q, q);
                        float w = life * twinkle * pGainMode * lerp(0.60, 1.0, depthK);

                        pCoreSum  += exp(-d2 / max(0.08, coreR  * coreR))  * w * lerp(0.70, 1.05, depthK);
                        pHaloSum  += exp(-d2 / max(0.25, haloR  * haloR))  * w * lerp(0.42, 0.68, depthK);
                        pBloomSum += exp(-d2 / max(0.80, bloomR * bloomR)) * w * lerp(0.18, 0.34, depthK);
                    }

                    // B) 6 brilhos bokeh ambientes orbitando suavemente ao redor da silhueta.
                    float orbRxBase = lerp(21.0, 30.0, useMenu);
                    float orbRyBase = lerp(22.0, 31.0, useMenu);
                    for (int g = 0; g < 6; g++)
                    {
                        float fg = (float)g;
                        float dirSign = (g == 1 || g == 3 || g == 5) ? -1.0 : 1.0;
                        float orbSpeed = lerp(0.48, 0.96, Hash21(float2(fg, 41.7))) * dirSign;
                        float ang0 = (fg / 6.0) * TWO_PI + Hash21(float2(fg, 43.3)) * 0.55;
                        float ang = ang0 + t * orbSpeed;

                        float radMul = lerp(0.82, 1.24, Hash21(float2(fg, 47.9))) * (0.94 + 0.06 * sin(t * 1.1 + fg * 1.9));
                        float bob = sin(t * 1.65 + fg * 2.3) * 4.5 * modeScale;
                        float2 gPos = float2(cos(ang) * orbRxBase * radMul, sin(ang) * orbRyBase * radMul + bob + 2.5 * useMenu)
                                    + velLag * 0.42;

                        float shimmerRaw = 0.5 + 0.5 * sin(t * lerp(1.6, 2.8, Hash21(float2(fg, 53.1))) + fg * 2.61);
                        float gLife = 0.34 + 0.66 * pow(max(shimmerRaw, 1e-4), 1.45);
                        float gCoreR = lerp(0.82, 1.36, Hash21(float2(fg, 59.3))) * modeScale;
                        float gHaloR = gCoreR * 2.75;
                        float gBloomR = gCoreR * 5.00;

                        float2 q = pPx - gPos;
                        float d2 = dot(q, q);
                        float w = gLife * pGainMode * lerp(0.64, 0.90, useMenu);

                        pCoreSum  += exp(-d2 / max(0.08, gCoreR  * gCoreR))  * w * 0.85;
                        pHaloSum  += exp(-d2 / max(0.25, gHaloR  * gHaloR))  * w * 0.55;
                        pBloomSum += exp(-d2 / max(0.80, gBloomR * gBloomR)) * w * 0.24;
                    }

                    // C) Onda de luz circular ultrafina e eterea no clique transiente (zero circulo travado ao segurar drag).
                    float rippleGate = smoothstep(0.36, 0.56, clickPulse);
                    if (rippleGate > 0.002)
                    {
                        float waveProg = saturate((1.0 - clickPulse) / 0.64);
                        float easeOut = 1.0 - (1.0 - waveProg) * (1.0 - waveProg);
                        float maxRippleR = lerp(40.0, 62.0, useMenu);

                        float ringR1 = lerp(9.0, maxRippleR, easeOut);
                        float d1 = abs(rPulsePx - ringR1);
                        float env1 = smoothstep(0.0, 0.10, waveProg) * (1.0 - smoothstep(0.28, 1.0, waveProg)) * rippleGate * clickPulse;

                        pCoreSum  += exp(-(d1 * d1) / (0.78 * 0.78)) * env1 * 0.34;
                        pHaloSum  += exp(-(d1 * d1) / (2.50 * 2.50)) * env1 * 0.36;
                        pBloomSum += exp(-(d1 * d1) / (5.80 * 5.80)) * env1 * 0.26;

                        // Eco interno sutil dando fluidez de gota de luz em agua calma.
                        float ringR2 = lerp(6.0, maxRippleR * 0.68, waveProg);
                        float d2 = abs(rPulsePx - ringR2);
                        float env2 = smoothstep(0.08, 0.22, waveProg) * (1.0 - smoothstep(0.34, 1.0, waveProg)) * rippleGate * clickPulse * 0.38;

                        pCoreSum  += exp(-(d2 * d2) / (0.72 * 0.72)) * env2 * 0.22;
                        pHaloSum  += exp(-(d2 * d2) / (2.20 * 2.20)) * env2 * 0.28;
                    }

                    // Levantamento luminoso suave na palma/centro durante clique ou arraste.
                    if (clickPulse > 0.005)
                    {
                        float glowR = lerp(14.0, 21.0, useMenu);
                        float palmLift = exp(-(rPulsePx * rPulsePx) / max(1.0, glowR * glowR)) * clickPulse;
                        pHaloSum  += palmLift * 0.22;
                        pBloomSum += palmLift * 0.38;
                    }

                    float pMask = aura * partEdgeFade;
                    pBloomSum *= pMask;
                    pHaloSum  *= pMask;
                    pCoreSum  *= pMask;
                }

                // 4) Composicao limpa em espaco pre-multiplicado (Porter-Duff "over"),
                // mantendo todas as particulas estritamente ATRAS do sprite nitido do cursor.
                float3 pmRgb = shadowRgb * shadowA;
                float outA = shadowA;

                pmRgb = auraRgb * auraA + pmRgb * (1.0 - auraA);
                outA  = auraA + outA * (1.0 - auraA);

                pmRgb = wispRgb * wispA + pmRgb * (1.0 - wispA);
                outA  = wispA + outA * (1.0 - wispA);

                pmRgb = trailRgb * trailA + pmRgb * (1.0 - trailA);
                outA  = trailA + outA * (1.0 - trailA);

                if (aura > 0.01)
                {
                    float aBloom = saturate(1.0 - exp(-pBloomSum * 0.78)) * 0.52;
                    float aHalo  = saturate(1.0 - exp(-pHaloSum  * 1.12)) * 0.76;
                    float aCore  = saturate(1.0 - exp(-pCoreSum  * 1.65)) * 0.95;

                    pmRgb = sapphireCol * aBloom + pmRgb * (1.0 - aBloom);
                    outA  = aBloom + outA * (1.0 - aBloom);

                    pmRgb = azureCol * aHalo + pmRgb * (1.0 - aHalo);
                    outA  = aHalo + outA * (1.0 - aHalo);

                    pmRgb = iceCol * aCore + pmRgb * (1.0 - aCore);
                    outA  = aCore + outA * (1.0 - aCore);
                }

                // Cursor nitido na frente, sem nada borrando a arte da manopla/espada.
                pmRgb = sword.rgb * a0 + pmRgb * (1.0 - a0);
                outA  = a0 + outA * (1.0 - a0);

                // Reflexo delicado (<14%) de luz azul nas bordas da silhueta iluminada pela propria aura.
                float rimBreath = 0.86 + 0.14 * sin(t * 2.4);
                float rimMask = a0 * saturate(1.0 - pow(max(saturate(tightG), 1e-4), 2.4))
                              * (0.095 + 0.032 * clickPulse) * rimBreath * aura;
                if (rimMask > 0.001)
                {
                    float3 rimCol = lerp(azureCol, iceCol, 0.28);
                    pmRgb = lerp(pmRgb, rimCol * outA, rimMask);
                }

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
