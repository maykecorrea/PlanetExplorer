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
        _MenuElectric ("Menu Electric Arcs", Range(0,1)) = 0
        _ClickSurge ("Click Electric Surge", Range(0,1)) = 0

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
            float _MenuElectric;
            float _ClickSurge;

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

            float SegDist(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float h = saturate(dot(pa, ba) / max(1e-6, dot(ba, ba)));
                return length(pa - ba * h);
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
                float menuElec = saturate(_MenuElectric);
                float useElec = (menuElec > 0.01 && aura > 0.01) ? menuElec : 0.0;
                float clickSurge = saturate(_ClickSurge) * useElec;
                float origMask = 1.0 - useElec;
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
                float centerLen = length(centerDist);
                float origEdgeFade = smoothstep(0.96, 0.48, centerLen);
                float elecEdgeFade = smoothstep(0.98, 0.54, centerLen);
                float edgeFade = lerp(origEdgeFade, elecEdgeFade, useElec);

                float auraA = saturate(tightSoft * 0.42 + midSoft * 0.36 + wideSoft * 0.24) * pulse * aura * origEdgeFade;
                float coreMix = saturate(tightSoft * 1.05 + midSoft * 0.35);
                float3 innerTint = lerp(core, float3(0.90, 0.98, 1.0), tightSoft * 0.32);
                float3 auraRgb = lerp(accent, innerTint, coreMix);

                // Sombra sutil de contraste APENAS quando o jogador desliga a aura nas opções.
                float shadowA = pow(saturate(tightG), 1.3) * 0.30 * (1.0 - aura) * edgeFade;
                float3 shadowRgb = _OutlineColor.rgb;

                float sizePx = max(_SizePx, 1.0);
                float speed = length(_Velocity.xy);

                // Camadas originais da espada (preservadas integralmente quando _MenuElectric <= 0.001).
                float wispA = 0.0;
                float3 wispRgb = lerp(core, accent, 0.35);
                float spark = 0.0;
                float trailA = 0.0;
                float3 trailRgb = lerp(core, accent, 0.30);

                if (origMask > 0.001)
                {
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
                    wispA = saturate(wisp) * silhouetteEnvelope * aura * pulse * 0.22 * origEdgeFade * origMask;

                    // 3) 5 micro-estrelinhas delicadas (pontinhos cintilantes finos, sem cruzes grossas).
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
                    spark *= aura * origEdgeFade * origMask;

                    // 4) Fita curta e fluida a partir da ponta ao mover o mouse rapidamente.
                    float2 tipOv = pad + tipS * (1.0 - 2.0 * pad);
                    float trail = 0.0;
                    if (speed > 80.0 && aura > 0.01)
                    {
                        float2 dir = -_Velocity.xy / max(speed, 1e-4);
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
                    trailA = saturate(trail) * 0.72 * origEdgeFade * origMask;
                }

                // Energia elétrica radial para o cursor de manopla em menus (_MenuElectric > 0.01 && _Aura > 0.01).
                float eCoronaA = 0.0;
                float3 eCoronaRgb = float3(0.0, 0.0, 0.0);
                float eCoreSum = 0.0;
                float eSheathSum = 0.0;
                float eIonSum = 0.0;
                float eRimMask = 0.0;
                float3 elecCoreCol = float3(0.0, 0.0, 0.0);
                float3 elecCyanCol = float3(0.0, 0.0, 0.0);
                float3 elecIonCol  = float3(0.0, 0.0, 0.0);

                if (useElec > 0.0)
                {
                    elecCoreCol = SrgbToShaderRgb(float3(0.957, 0.996, 1.000));   // #F4FEFF
                    elecCyanCol = SrgbToShaderRgb(float3(0.220, 0.871, 0.988));   // #38DEFC
                    elecIonCol  = SrgbToShaderRgb(float3(0.420, 0.306, 1.000));   // #6B4EFF

                    const float TWO_PI = 6.2831853;
                    if (_HoverKind > 0.5)
                    {
                        elecCyanCol = lerp(elecCyanCol, SrgbToShaderRgb(core), 0.65);
                        elecIonCol  = lerp(elecIonCol, SrgbToShaderRgb(accent), 0.65);
                    }
                    else
                    {
                        elecCyanCol = lerp(elecCyanCol, core, 0.14);
                        elecIonCol  = lerp(elecIonCol, accent, 0.10);
                    }

                    // Corona elétrica nítida colada atrás do metal (substitui halo oval embaçado).
                    float coronaN = Fbm(suv * 9.5 + float2(-t * 2.8, t * 2.1));
                    float coronaEdge = smoothstep(0.22, 0.76, coronaN);
                    float coronaFast = 0.78 + 0.22 * sin(t * 17.0 + coronaN * 9.0);
                    float cTight = tightSoft * (0.68 + 0.32 * coronaEdge);
                    float cMid   = midSoft * (0.30 + 0.70 * coronaEdge) * coronaFast;
                    float cWide  = wideSoft * (0.14 + 0.54 * coronaEdge) * coronaFast;
                    eCoronaA = saturate(cTight * 0.58 + cMid * 0.34 + cWide * 0.14) * (1.0 + 0.28 * clickSurge) * aura * elecEdgeFade;
                    float cMix = saturate(cTight * 1.15 + cMid * 0.28);
                    eCoronaRgb = lerp(elecIonCol, lerp(elecCyanCol, elecCoreCol, cTight * 0.42), cMix);

                    // Centróide alfa medido de icon_cursor_hand.png (128x128: px 65.77, 65.29 -> Unity UV).
                    float2 palmS = float2(0.5177, 0.4860);
                    float2 palmOv = pad + palmS * (1.0 - 2.0 * pad);
                    float2 pPx = (uv - palmOv) * sizePx;
                    float rPx = length(pPx);

                    float reachBoost = 1.0 + 0.22 * clickSurge;
                    float invSigmaCore2   = 1.0 / (0.85 * 0.85);
                    float invSigmaSheath2 = 1.0 / (2.40 * 2.40);
                    float invSigmaIon2    = 1.0 / (6.00 * 6.00);

                    // A) 6 raios fractais radiais escalonados (3-5 ativos simultâneos) saindo da palma.
                    for (int b = 0; b < 6; b++)
                    {
                        float fb = (float)b;
                        float interval = 0.075 + 0.040 * Hash21(float2(fb, 3.17));
                        float phaseOff = Hash21(float2(fb, 11.43)) * interval;
                        float localT = (t + phaseOff) / interval;
                        float strikeId = fmod(floor(localT), 4096.0);
                        float strikePh = frac(localT);

                        float baseDuty = 0.74 + 0.22 * Hash21(float2(strikeId, fb * 13.7 + 1.9));
                        float duty = lerp(baseDuty, 0.98, saturate(clickSurge * 0.85));
                        float alive = smoothstep(0.0, 0.05, strikePh) * (1.0 - smoothstep(duty * 0.50, duty, strikePh));
                        alive *= (0.84 + 0.16 * sin(strikePh * 26.0 + fb * 2.1));
                        if (alive > 0.01)
                        {
                            float sSeed = strikeId * 1.37 + fb * 17.31;
                            float ang = (fb / 6.0) * TWO_PI + (Hash21(float2(sSeed, 4.1)) - 0.5) * 0.78;
                            float2 dir = float2(cos(ang), sin(ang));
                            float2 nrm = float2(-dir.y, dir.x);
                            float len = lerp(0.24, 0.44, Hash21(float2(sSeed, 8.7))) * sizePx * reachBoost;

                            float2 p0 = dir * (0.015 * sizePx);
                            float flip = (Hash21(float2(sSeed, 15.5)) > 0.5) ? 1.0 : -1.0;
                            float j1 =  (0.35 + 0.65 * Hash21(float2(sSeed, 11.1))) * 0.14 * len;
                            float j2 = -(0.35 + 0.65 * Hash21(float2(sSeed, 12.2))) * 0.18 * len;
                            float j3 =  (0.35 + 0.65 * Hash21(float2(sSeed, 13.3))) * 0.17 * len;
                            float j4 = -(0.35 + 0.65 * Hash21(float2(sSeed, 14.4))) * 0.13 * len;

                            float2 p1 = dir * (len * (0.20 + (Hash21(float2(sSeed, 21.1)) - 0.5) * 0.05)) + nrm * (j1 * flip);
                            float2 p2 = dir * (len * (0.41 + (Hash21(float2(sSeed, 22.2)) - 0.5) * 0.06)) + nrm * (j2 * flip);
                            float2 p3 = dir * (len * (0.62 + (Hash21(float2(sSeed, 23.3)) - 0.5) * 0.06)) + nrm * (j3 * flip);
                            float2 p4 = dir * (len * (0.81 + (Hash21(float2(sSeed, 24.4)) - 0.5) * 0.05)) + nrm * (j4 * flip);
                            float2 p5 = dir * len + nrm * ((Hash21(float2(sSeed, 25.5)) - 0.5) * 0.16 * len);

                            // Distância mínima entre segmentos conectados evita pontos duplos nas dobras.
                            float dTrunk = SegDist(pPx, p0, p1);
                            dTrunk = min(dTrunk, SegDist(pPx, p1, p2));
                            dTrunk = min(dTrunk, SegDist(pPx, p2, p3));
                            dTrunk = min(dTrunk, SegDist(pPx, p3, p4));
                            dTrunk = min(dTrunk, SegDist(pPx, p4, p5));

                            // Bifurcação saindo entre ~45% e 62% do tronco principal em +/-0.48..0.72 rad.
                            float forkT = 0.20 + 0.80 * Hash21(float2(sSeed, 31.1));
                            float2 f0 = lerp(p2, p3, forkT);
                            float forkSign = (Hash21(float2(sSeed, 32.2)) > 0.5) ? 1.0 : -1.0;
                            float forkAng = ang + forkSign * lerp(0.48, 0.72, Hash21(float2(sSeed, 33.3)));
                            float2 fDir = float2(cos(forkAng), sin(forkAng));
                            float2 fNrm = float2(-fDir.y, fDir.x);
                            float fLen = len * lerp(0.32, 0.48, Hash21(float2(sSeed, 34.4)));
                            float2 f1 = f0 + fDir * (fLen * 0.52) + fNrm * ((Hash21(float2(sSeed, 35.5)) - 0.5) * 0.28 * fLen);
                            float2 f2 = f0 + fDir * fLen + fNrm * ((Hash21(float2(sSeed, 36.6)) - 0.5) * 0.22 * fLen);
                            float dFork = min(SegDist(pPx, f0, f1), SegDist(pPx, f1, f2));

                            float rFrac = rPx / max(len, 1.0);
                            float trunkTip = smoothstep(1.12, 0.74, rFrac);
                            float forkEnv = smoothstep(1.18, 0.70, length(pPx - f0) / max(fLen, 1.0));
                            float gain = alive * (0.85 + 0.30 * Hash21(float2(sSeed, 40.0))) * (1.0 + 0.50 * clickSurge);

                            float tCore   = exp(-(dTrunk * dTrunk) * invSigmaCore2)   * trunkTip;
                            float tSheath = exp(-(dTrunk * dTrunk) * invSigmaSheath2) * trunkTip;
                            float tIon    = exp(-(dTrunk * dTrunk) * invSigmaIon2)    * trunkTip;

                            float fCore   = exp(-(dFork * dFork) * (invSigmaCore2 * 1.45))   * forkEnv * 0.78;
                            float fSheath = exp(-(dFork * dFork) * (invSigmaSheath2 * 1.25)) * forkEnv * 0.72;
                            float fIon    = exp(-(dFork * dFork) * (invSigmaIon2 * 1.15))    * forkEnv * 0.65;

                            eCoreSum   += max(tCore, fCore) * gain;
                            eSheathSum += max(tSheath, fSheath) * gain;
                            eIonSum    += max(tIon, fIon) * gain * 0.82;
                        }
                    }

                    // B) Rastro elétrico por velocidade saindo de trás da palma (speed > 40 px/s).
                    if (speed > 40.0)
                    {
                        float2 trDir = -_Velocity.xy / max(speed, 1e-4);
                        float2 trNrm = float2(-trDir.y, trDir.x);
                        float maxLen = min(speed * 0.16, 0.43 * sizePx);
                        float speedK = saturate((speed - 40.0) / 560.0);
                        float trTick = fmod(floor(t * 17.0), 4096.0);
                        float tAlong = dot(pPx, trDir);
                        float trFade = smoothstep(-2.0, 6.0, tAlong) * smoothstep(maxLen * 1.04, maxLen * 0.22, tAlong);
                        float trGain = lerp(0.32, 1.05, speedK) * trFade;

                        [unroll]
                        for (int tf = 0; tf < 2; tf++)
                        {
                            float ftf = (float)tf;
                            float sgn = (tf == 0) ? 1.0 : -1.0;
                            float trSeed = trTick * 3.1 + ftf * 29.7;
                            float2 q0 = trDir * 6.0 + trNrm * (sgn * 3.0);
                            float2 q1 = trDir * (maxLen * 0.26) + trNrm * (sgn * (5.0 + 6.0 * Hash21(float2(trSeed, 1.2))) + (Hash21(float2(trSeed, 2.3)) - 0.5) * 9.0);
                            float2 q2 = trDir * (maxLen * 0.54) + trNrm * (sgn * (3.0 + 5.0 * Hash21(float2(trSeed, 3.4))) - (0.35 + 0.65 * Hash21(float2(trSeed, 4.5))) * 10.0 * sgn);
                            float2 q3 = trDir * (maxLen * 0.79) + trNrm * (sgn * (6.0 + 6.5 * Hash21(float2(trSeed, 5.6))) + (Hash21(float2(trSeed, 6.7)) - 0.5) * 10.0);
                            float2 q4 = trDir * maxLen + trNrm * ((Hash21(float2(trSeed, 7.8)) - 0.5) * 11.0);

                            float dFil = SegDist(pPx, q0, q1);
                            dFil = min(dFil, SegDist(pPx, q1, q2));
                            dFil = min(dFil, SegDist(pPx, q2, q3));
                            dFil = min(dFil, SegDist(pPx, q3, q4));

                            eCoreSum   += exp(-(dFil * dFil) * (invSigmaCore2 * 1.35)) * trGain * 0.85;
                            eSheathSum += exp(-(dFil * dFil) * invSigmaSheath2) * trGain * 0.92;
                            eIonSum    += exp(-(dFil * dFil) * invSigmaIon2) * trGain * 0.78;
                        }

                        [unroll]
                        for (int ts = 0; ts < 4; ts++)
                        {
                            float fts = (float)ts;
                            float sRaw = t * (2.6 + 0.5 * fts) + Hash21(float2(fts, 61.3));
                            float sId = fmod(floor(sRaw), 4096.0);
                            float sPh = frac(sRaw);
                            float sAlong = lerp(8.0, maxLen * 0.96, sPh);
                            float sLat = (Hash21(float2(sId, fts * 7.7 + 5.1)) - 0.5) * lerp(8.0, 18.0, sPh);
                            float2 sPos = trDir * sAlong + trNrm * sLat;
                            float sLife = smoothstep(0.0, 0.14, sPh) * smoothstep(1.0, 0.30, sPh) * lerp(0.35, 1.0, speedK);
                            float dStr = SegDist(pPx, sPos, sPos - trDir * lerp(4.0, 9.0, speedK));
                            eCoreSum   += exp(-(dStr * dStr) / (0.68 * 0.68)) * sLife * 0.85;
                            eSheathSum += exp(-(dStr * dStr) / (2.00 * 2.00)) * sLife * 0.65;
                        }
                    }

                    // C) 8 centelhas ionizadas radiais (ponto nítido + risco radial curto, sem cruzes).
                    for (int e = 0; e < 8; e++)
                    {
                        float fe = (float)e;
                        float per = 0.52 + 0.48 * Hash21(float2(fe, 19.7));
                        float rawT = t / per + Hash21(float2(fe, 31.3));
                        float cyc = fmod(floor(rawT), 4096.0);
                        float ph = frac(rawT);
                        float eAng = Hash21(float2(cyc * 3.17 + fe * 5.1, 47.9)) * TWO_PI;
                        float2 eDir = float2(cos(eAng), sin(eAng));
                        float2 eNrm = float2(-eDir.y, eDir.x);

                        float travel = lerp(0.28, 0.45, Hash21(float2(cyc, fe * 11.3 + 2.1))) * sizePx * (1.0 + 0.14 * clickSurge);
                        float ease = 1.0 - (1.0 - ph) * (1.0 - ph);
                        float dist = lerp(0.08 * sizePx, travel, ease);
                        float curl = sin(ph * TWO_PI + fe * 1.9 + cyc) * 4.5 * ph;
                        float2 ePos = eDir * dist + eNrm * curl;

                        float life = smoothstep(0.0, 0.08, ph) * smoothstep(1.0, 0.28, ph);
                        life *= (0.72 + 0.28 * sin(t * 24.0 + fe * 3.7));
                        float2 q = pPx - ePos;
                        float dDot2 = dot(q, q);
                        float streakLen = lerp(4.0, 9.0, 1.0 - ph);
                        float dStr = SegDist(pPx, ePos, ePos - eDir * streakLen);

                        float dotCore = exp(-dDot2 / (1.00 * 1.00));
                        float strCore = exp(-(dStr * dStr) / (0.58 * 0.58)) * 0.72;
                        float eGlow   = exp(-dDot2 / (2.70 * 2.70)) * 0.60;

                        eCoreSum   += max(dotCore, strCore) * life * 0.90;
                        eSheathSum += eGlow * life;
                        eIonSum    += exp(-dDot2 / (5.20 * 5.20)) * life * 0.34;
                    }

                    // D) Onda de choque elétrica serrilhada em cliques transientes + pulso na palma (_ClickSurge).
                    if (clickSurge > 0.005)
                    {
                        float ringGate = smoothstep(0.42, 0.68, clickSurge);
                        if (ringGate > 0.001)
                        {
                            float waveProg = 1.0 - clickSurge;
                            float ringR = lerp(0.16, 0.42, waveProg) * sizePx;
                            float ang = (rPx > 1e-4) ? atan2(pPx.y, pPx.x) : 0.0;
                            float ringTick = fmod(floor(t * 18.0), 4096.0);
                            // Dentes triangulares agudos + harmônica de alta frequência criam descarga elétrica real (não círculo liso).
                            float tri1 = abs(frac((ang * 11.0 + ringTick * 2.13) / TWO_PI) - 0.5) * 4.0 - 1.0;
                            float tri2 = abs(frac((ang * 23.0 - ringTick * 3.71) / TWO_PI) - 0.5) * 4.0 - 1.0;
                            float jag = tri1 * 5.4 + tri2 * 3.1 + sin(ang * 11.0 + ringTick * 2.13) * 1.6;
                            float dRing = abs(rPx - (ringR + jag));
                            float arcBreak = smoothstep(0.32, 0.72, 0.5 + 0.5 * sin(ang * 5.0 + ringTick * 1.7 + sin(ang * 11.0) * 1.2));
                            float ringEnv = saturate(clickSurge * 1.40) * ringGate * (0.14 + 0.86 * arcBreak);

                            eCoreSum   += exp(-(dRing * dRing) / (0.85 * 0.85)) * ringEnv * 1.08;
                            eSheathSum += exp(-(dRing * dRing) / (2.50 * 2.50)) * ringEnv * 0.96;
                            eIonSum    += exp(-(dRing * dRing) / (6.20 * 6.20)) * ringEnv * 0.78;
                        }

                        // Pulso elétrico ciano-violeta atrás da palma (sem névoa branca opaca).
                        float burstR = 0.17 * sizePx;
                        float burst = exp(-(rPx * rPx) / max(1.0, burstR * burstR)) * clickSurge * clickSurge;
                        eCoreSum   += burst * 0.36;
                        eSheathSum += burst * 0.76;
                        eIonSum    += burst * 1.05;
                    }

                    float elecMask = elecEdgeFade * aura * useElec;
                    eCoreSum   *= elecMask;
                    eSheathSum *= elecMask;
                    eIonSum    *= elecMask;

                    // Reflexo ciano ionizado sutil (<18%) apenas na borda da silhueta da manopla.
                    eRimMask = a0 * saturate(1.0 - pow(max(saturate(tightG), 1e-4), 2.2)) * (0.14 + 0.03 * clickSurge) * (0.72 + 0.28 * coronaEdge) * useElec * aura;
                }

                float finalAuraA = lerp(auraA, eCoronaA, useElec);
                float3 finalAuraRgb = lerp(auraRgb, eCoronaRgb, useElec);

                // 5) Composição limpa em espaço pré-multiplicado (Porter-Duff "over")
                // e des-pré-multiplicação no final para Blend SrcAlpha OneMinusSrcAlpha sem borda cinza/leitosa.
                float3 pmRgb = shadowRgb * shadowA;
                float outA = shadowA;

                pmRgb = finalAuraRgb * finalAuraA + pmRgb * (1.0 - finalAuraA);
                outA  = finalAuraA + outA * (1.0 - finalAuraA);

                pmRgb = wispRgb * wispA + pmRgb * (1.0 - wispA);
                outA  = wispA + outA * (1.0 - wispA);

                pmRgb = trailRgb * trailA + pmRgb * (1.0 - trailA);
                outA  = trailA + outA * (1.0 - trailA);

                if (useElec > 0.0)
                {
                    // Todas as camadas elétricas ficam estritamente ATRÁS da silhueta da manopla.
                    float aIon    = saturate(1.0 - exp(-eIonSum * 1.15)) * 0.74;
                    float aSheath = saturate(1.0 - exp(-eSheathSum * 1.20)) * 0.88;
                    float aCore   = saturate(1.0 - exp(-eCoreSum * 2.20)) * 0.98;

                    pmRgb = elecIonCol * aIon + pmRgb * (1.0 - aIon);
                    outA  = aIon + outA * (1.0 - aIon);

                    pmRgb = elecCyanCol * aSheath + pmRgb * (1.0 - aSheath);
                    outA  = aSheath + outA * (1.0 - aSheath);

                    pmRgb = elecCoreCol * aCore + pmRgb * (1.0 - aCore);
                    outA  = aCore + outA * (1.0 - aCore);
                }

                // Cursor nítido na frente, com anti-aliasing perfeito sobre a aura/raios.
                pmRgb = sword.rgb * a0 + pmRgb * (1.0 - a0);
                outA  = a0 + outA * (1.0 - a0);

                if (eRimMask > 0.0)
                {
                    float3 rimCol = lerp(elecCyanCol, elecCoreCol, 0.25);
                    pmRgb = lerp(pmRgb, rimCol * outA, eRimMask);
                }

                // Brilhos estelares sutis no halo da espada (zero efeito em modo menu elétrico).
                if (origMask > 0.001)
                {
                    float3 sparkRgb = lerp(core, float3(0.94, 0.98, 1.0), 0.55);
                    float sparkVis = spark * (0.28 + 0.52 * (1.0 - a0));
                    pmRgb += sparkRgb * sparkVis * 0.75;
                    outA = saturate(outA + spark * 0.22 * (1.0 - a0));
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
