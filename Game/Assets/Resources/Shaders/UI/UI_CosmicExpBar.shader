Shader "UI/CosmicExpBar"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _Fill ("Fill", Range(0,1)) = 0.75
        _GainFill ("Gain Preview Fill", Range(0,1)) = 0.75
        _ConsolidatedFill ("Consolidated Safe Fill", Range(0,1)) = 1.0
        _BgColor ("Trough Background", Color) = (0.024, 0.048, 0.088, 0.94)
        _ColorTail ("Cosmic Tail Color", Color) = (0.04, 0.24, 0.56, 1)
        _ColorMid ("Cosmic Mid Color", Color) = (0.08, 0.66, 0.98, 1)
        _ColorTip ("Cosmic Tip Color", Color) = (0.62, 0.96, 1.00, 1)
        _ColorGold ("Starlight Gold Accent", Color) = (1.00, 0.86, 0.48, 1)

        _Surge ("Gain Surge", Range(0,1.5)) = 0
        _LevelUpBurst ("Level Up Burst", Range(0,1)) = 0
        _AnimTime ("Anim Time", Float) = 0
        _Cheap ("Cheap Mode", Range(0,1)) = 0
        _RectAspect ("Rect Aspect", Float) = 24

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
            float _GainFill;
            float _ConsolidatedFill;
            fixed4 _BgColor;
            fixed4 _ColorTail;
            fixed4 _ColorMid;
            fixed4 _ColorTip;
            fixed4 _ColorGold;
            float _Surge;
            float _LevelUpBurst;
            float _AnimTime;
            float _Cheap;
            float _RectAspect;

            float Hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
            }

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // Hexagonal pointed chevron bar SDF matching hud_cosmic_exp_bar_frame.png cavity (<   >)
            float SdHexBar(float2 p, float2 halfSize, float chevron)
            {
                float2 q = abs(p);
                float yDist = q.y - halfSize.y;
                // Angled side tip: at y=0 reaches x = halfSize.x; at y=halfSize.y tapers inward by chevron
                float xAllowed = halfSize.x - (q.y / max(halfSize.y, 0.01)) * chevron;
                float xDist = (q.x - xAllowed) * 0.82;
                return max(yDist, xDist);
            }

            // Crisp micro-starlight motes drifting smoothly through the cosmic EXP stream
            float StarMotes(float2 q, float cells, float speed, float t, float seed)
            {
                float2 g = q * cells;
                g.x -= t * speed;
                float2 cell = floor(g);
                float2 f = frac(g) - 0.5;
                float2 rnd = Hash22(cell + seed * 19.3);
                float keep = step(0.68, Hash21(cell + seed * 7.1));
                float2 pos = (rnd - 0.5) * 0.58;
                pos.y += sin(t * (1.2 + rnd.x * 1.4) + rnd.y * 6.2831) * 0.14;
                float2 d = f - pos;
                float r2 = dot(d, d);
                float core = exp(-r2 * 135.0);
                float twinkle = 0.45 + 0.55 * sin(t * (2.4 + rnd.y * 3.0) + rnd.x * 29.0);
                return core * keep * twinkle;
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
                float aspect = max(_RectAspect, 2.0);
                float t = _AnimTime;
                float cheap = saturate(_Cheap);

                // 1. Clean hexagonal pointed cavity mask
                float2 p = float2((uv.x - 0.5) * aspect, uv.y - 0.5);
                float2 halfSize = float2(aspect * 0.5, 0.5);
                float sdf = SdHexBar(p, halfSize - 0.004, 0.42);
                float cavity = 1.0 - smoothstep(-0.025, 0.015, sdf);
                if (cavity <= 0.001) discard;

                float y = uv.y;
                float yC = y * 2.0 - 1.0;
                float2 q = float2(uv.x * aspect, y);

                // 2. Recessed cosmic obsidian glass trough (empty track)
                float3 trough = _BgColor.rgb * lerp(0.72, 1.18, smoothstep(0.0, 0.85, y));
                float innerShade = smoothstep(0.0, 0.24, y) * smoothstep(1.0, 0.78, y);
                trough *= lerp(0.58, 1.0, innerShade);
                float emptyGloss = smoothstep(0.66, 0.84, y) * smoothstep(0.98, 0.88, y);
                trough += float3(0.24, 0.34, 0.58) * emptyGloss * 0.14;
                if (cheap < 0.5)
                {
                    float bgStars = StarMotes(q, 2.6, 0.14, t, 4.0);
                    trough += float3(0.55, 0.78, 1.0) * bgStars * 0.26;
                }

                // 3. Smooth living EXP frontier with subtle astral wave reacting to gain surge
                float surge = saturate(_Surge) * (1.0 - cheap);
                float meniscus = -(yC * yC) * (0.014 + surge * 0.024);
                float wave = (0.003 + surge * 0.020) * (1.0 - abs(yC) * 0.45) * sin(yC * 3.4 - t * 3.2);
                float edgeDisp = (meniscus + wave) / max(aspect * 0.08, 0.65);
                edgeDisp *= lerp(1.0, 0.05, smoothstep(0.96, 1.0, _Fill));
                edgeDisp *= smoothstep(0.0, 0.025, _Fill);

                float soft = 0.0045 / max(aspect * 0.06, 0.6);
                float surface = saturate(_Fill + edgeDisp);
                float gainSurf = saturate(max(_GainFill, _Fill));

                float fillMask = (1.0 - smoothstep(surface - soft, surface + soft * 0.6, uv.x)) * step(0.001, _Fill);
                float gainRaw = 1.0 - smoothstep(gainSurf - soft * 1.4, gainSurf + soft, uv.x);
                float gainOnly = saturate(gainRaw - fillMask);

                // 4. Multi-stop deep sapphire -> electric cerulean -> ice-cyan crystal energy beam
                float along = saturate(uv.x / max(surface, 0.001));
                float3 grad = lerp(_ColorTail.rgb, _ColorMid.rgb, smoothstep(0.0, 0.55, along));
                grad = lerp(grad, _ColorTip.rgb, pow(smoothstep(0.45, 1.0, along), 1.25) * 0.88);
                // Vertical cylinder volume + radiant central crystal energy beam
                grad *= lerp(0.58, 1.12, smoothstep(0.0, 0.58, y));
                float crystalBeam = exp(-pow((y - 0.50) * 4.4, 2.0));
                grad += lerp(_ColorMid.rgb, _ColorTip.rgb, 0.72) * crystalBeam * (0.42 + 0.28 * along);

                // Silky flowing astral aurora ribbons + crystal facets + starlight motes + glass sheen
                if (cheap < 0.5)
                {
                    float r1 = 0.5 + 0.5 * sin(q.x * 0.52 - t * 1.75 + sin(y * 3.4 + t * 0.9) * 0.85);
                    float r2 = 0.5 + 0.5 * sin(q.x * 1.08 - t * 2.55 - y * 2.5);
                    float aurora = smoothstep(0.28, 0.96, r1 * 0.62 + r2 * 0.38);
                    grad += lerp(_ColorTip.rgb, _ColorGold.rgb, along * 0.25) * aurora * 0.28;

                    // Subtle diagonal crystalline facet glint
                    float facet = 0.5 + 0.5 * sin((q.x * 1.85 + y * 3.6) - t * 0.95);
                    grad += _ColorTip.rgb * smoothstep(0.80, 0.99, facet) * 0.22;

                    float stars = StarMotes(q, 2.2, 0.75, t, 1.0) + StarMotes(q + float2(4.3, 0.27), 3.4, 1.15, t, 2.0) * 0.65;
                    grad += lerp(_ColorTip.rgb, float3(1.0, 0.98, 0.94), 0.70) * stars * (0.60 + 0.65 * along);

                    float sweepPos = frac(t * 0.16) * 1.85 - 0.40;
                    float sweep = exp(-pow(((uv.x - y * 0.04) - sweepPos) * 10.0, 2.0));
                    grad += lerp(_ColorTip.rgb, float3(1.0, 0.99, 0.96), 0.65) * sweep * 0.28;
                }

                // Frosted glass upper reflection + subtle rim polish
                float topGloss = smoothstep(0.56, 0.78, y) * smoothstep(0.98, 0.84, y);
                grad += lerp(_ColorTip.rgb, float3(1.0, 1.0, 1.0), 0.62) * topGloss * 0.30;
                float topRim = smoothstep(0.86, 0.96, y) * smoothstep(1.0, 0.95, y);
                grad += float3(0.90, 0.98, 1.0) * topRim * 0.26;

                // Radiant starlight comet tip along the live EXP edge
                float distSurf = max(0.0, surface - uv.x);
                float tipHalo = fillMask * smoothstep(0.036, 0.0, distSurf) * (0.58 + 0.60 * surge);
                float tipCore = fillMask * smoothstep(0.007, 0.0, abs(surface - uv.x));
                grad += lerp(_ColorTip.rgb, _ColorGold.rgb, 0.58) * tipHalo * 0.82;
                grad += lerp(_ColorGold.rgb, float3(1.0, 1.0, 1.0), 0.55) * tipCore * (0.85 + 0.55 * surge);

                // 4B. Slightly darkened smoky shade over unconsolidated session XP (beyond _ConsolidatedFill)
                float consSurf = saturate(min(_ConsolidatedFill, surface));
                float unconsolidatedMask = fillMask * smoothstep(consSurf - soft, consSurf + soft, uv.x) * step(0.002, surface - consSurf);
                if (unconsolidatedMask > 0.001)
                {
                    float diagHatch = 0.5 + 0.5 * sin((q.x * 2.4 - uv.y * 3.8) * 6.2831 - t * 1.35 * (1.0 - cheap));
                    float hatchShade = lerp(0.84, 1.0, smoothstep(0.25, 0.78, diagHatch));
                    float3 darkBand = lerp(grad * 0.52, float3(0.06, 0.11, 0.20), 0.28) * hatchShade;
                    grad = lerp(grad, darkBand, unconsolidatedMask);
                }

                // Crisp golden-cyan checkpoint seam at the consolidated boundary
                float seamMask = fillMask * step(0.004, consSurf) * step(0.004, surface - consSurf)
                               * smoothstep(0.006, 0.0, abs(uv.x - consSurf));
                grad = lerp(grad, lerp(_ColorGold.rgb, float3(1.0, 0.96, 0.86), 0.45), seamMask * 0.92);

                // 5. Luminous golden-cyan EXP gain preview band ahead of smooth fill
                float3 gainCol = lerp(_ColorTip.rgb, _ColorGold.rgb, 0.62) * (0.95 + 0.20 * sin(t * 10.0));
                gainCol += float3(1.0, 0.98, 0.90) * topGloss * 0.25;

                // Composite trough + gain preview + living fill
                float3 rgb = lerp(trough, gainCol, gainOnly * 0.78);
                rgb = lerp(rgb, grad, fillMask);

                // 6. Clean 10-segment etched glass RPG ticks (10%..90%, stronger at 50%)
                float seg = frac(uv.x * 10.0);
                float distTick = min(seg, 1.0 - seg);
                float edgeKeep = step(0.04, uv.x) * step(uv.x, 0.96);
                float isMid = smoothstep(0.015, 0.0, abs(uv.x - 0.50));
                float tickWidth = lerp(0.014, 0.022, isMid);
                float tickMask = smoothstep(tickWidth, 0.0, distTick) * edgeKeep
                               * smoothstep(0.10, 0.28, y) * smoothstep(0.90, 0.72, y);
                rgb = lerp(rgb, rgb * 0.35, tickMask * lerp(0.36, 0.52, isMid));

                // 7. Celebratory golden-cyan supernova sweep on Level Up!
                if (_LevelUpBurst > 0.001)
                {
                    float waveX = 1.0 - _LevelUpBurst;
                    float ring = exp(-pow((uv.x - waveX) * 7.5, 2.0));
                    rgb = lerp(rgb, lerp(_ColorGold.rgb, float3(1.0, 1.0, 0.94), 0.55), saturate(_LevelUpBurst * 0.45 + ring * _LevelUpBurst * 0.85));
                }

                float finalA = saturate(max(_BgColor.a, max(gainOnly * 0.82, fillMask))) * cavity * IN.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                finalA *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(finalA - 0.001);
                #endif

                return fixed4(rgb, finalA);
            }
            ENDCG
        }
    }
}
