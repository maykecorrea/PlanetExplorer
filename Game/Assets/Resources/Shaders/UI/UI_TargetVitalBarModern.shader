Shader "UI/TargetVitalBarModern"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _Fill ("Fill", Range(0,1)) = 1
        _GhostFill ("Ghost Fill", Range(0,1)) = 1
        _BgColor ("Trough Background", Color) = (0.055, 0.032, 0.048, 0.94)
        _LiquidColor ("Liquid Primary", Color) = (0.86, 0.14, 0.22, 1)
        _LiquidDeep ("Liquid Deep", Color) = (0.34, 0.03, 0.08, 1)
        _LiquidHi ("Liquid Specular", Color) = (1.00, 0.52, 0.44, 1)
        _GhostColor ("Damage Trail Color", Color) = (0.98, 0.72, 0.30, 0.88)
        _HealColor ("Heal Preview Color", Color) = (0.45, 0.96, 0.72, 0.82)

        _Slosh ("Slosh Velocity", Range(0,2)) = 0
        _SloshPhase ("Slosh Phase", Float) = 0
        _Flash ("Impact Flash", Range(0,1)) = 0
        _HealShimmer ("Heal Shimmer", Range(0,1)) = 0
        _HealPreview ("Heal Preview", Range(0,1)) = 0
        _LowPulse ("Low HP Pulse", Range(0,1)) = 0
        _AnimTime ("Anim Time", Float) = 0
        _Cheap ("Cheap Mode", Range(0,1)) = 0
        _RectAspect ("Rect Aspect", Float) = 14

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
            float _GhostFill;
            fixed4 _BgColor;
            fixed4 _LiquidColor;
            fixed4 _LiquidDeep;
            fixed4 _LiquidHi;
            fixed4 _GhostColor;
            fixed4 _HealColor;
            float _Slosh;
            float _SloshPhase;
            float _Flash;
            float _HealShimmer;
            float _HealPreview;
            float _LowPulse;
            float _AnimTime;
            float _Cheap;
            float _RectAspect;

            // Signed distance to a clean chamfered octagonal cavity matching hud_target_hp_frame_modern.png
            float SdChamferBox(float2 p, float2 b, float chamfer)
            {
                float2 d = abs(p) - b;
                float boxDist = max(d.x, d.y);
                float diagDist = (d.x + d.y + chamfer) * 0.70710678;
                return max(boxDist, diagDist);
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
                float cheap = saturate(_Cheap);

                // 1. Clean chamfered glass cavity mask
                float2 p = float2((uv.x - 0.5) * aspect, uv.y - 0.5);
                float2 halfSize = float2(aspect * 0.5, 0.5);
                float sdf = SdChamferBox(p, halfSize - 0.004, 0.24);
                float cavity = 1.0 - smoothstep(-0.025, 0.012, sdf);
                if (cavity <= 0.001) discard;

                // 2. Recessed dark obsidian glass trough (empty region)
                float y = uv.y;
                float yC = y * 2.0 - 1.0;
                float troughDepth = lerp(0.76, 1.12, smoothstep(0.0, 0.85, y));
                float3 troughCol = _BgColor.rgb * troughDepth;
                // Subtle top/bottom recessed inner bevel shadow
                float innerShadow = smoothstep(0.0, 0.22, y) * smoothstep(1.0, 0.78, y);
                troughCol *= lerp(0.55, 1.0, innerShadow);
                // Delicate top glass reflection along empty tube
                float emptySpec = smoothstep(0.68, 0.84, y) * smoothstep(0.98, 0.88, y);
                troughCol += float3(0.28, 0.34, 0.44) * emptySpec * 0.14;

                // 3. Smooth organic fluid meniscus & inertial wave reacting realistically as HP falls
                float slosh = _Slosh * (1.0 - cheap);
                float midWeight = saturate(1.12 - abs(yC) * 0.48);
                // Curved rounded liquid front + gentle breathing + velocity-driven inertial ripple
                float meniscus = -(yC * yC) * (0.016 + slosh * 0.028);
                float tilt = yC * slosh * 0.022 * sin(_SloshPhase * 0.9);
                float ripple = (0.004 + slosh * 0.032) * midWeight * sin(yC * 3.1 - t * 2.4 + _SloshPhase);
                ripple += (0.002 + slosh * 0.012) * midWeight * sin(yC * 5.8 + t * 3.2 + 1.4);
                float edgeDisp = (meniscus + tilt + ripple) / max(aspect * 0.095, 0.55);
                // Smoothly flatten near 0% and 100% so full/empty bounds stay razor-clean
                edgeDisp *= lerp(1.0, 0.08, smoothstep(0.955, 1.0, _Fill));
                edgeDisp *= smoothstep(0.0, 0.035, _Fill);

                float soft = 0.0065 / max(aspect * 0.075, 0.5);
                float surface = saturate(_Fill + edgeDisp);
                float ghostSurf = saturate(max(_GhostFill, _Fill) + meniscus * 0.22 / max(aspect * 0.095, 0.55));

                float fillMask = (1.0 - smoothstep(surface - soft, surface + soft * 0.55, uv.x)) * step(0.0015, _Fill);
                float ghostRaw = 1.0 - smoothstep(ghostSurf - soft * 1.8, ghostSurf + soft * 0.9, uv.x);
                float ghostOnly = saturate(ghostRaw - fillMask);
                float ghostSpan = max(ghostSurf - surface, 1e-4);
                float ghostT = saturate((uv.x - surface) / ghostSpan);

                // 4. Clean modern silky plasma-vital fill shading (zero pixelated noise)
                float along = saturate(uv.x / max(surface, 0.001));
                float vertGrad = smoothstep(0.0, 0.62, y);
                float3 baseCol = lerp(_LiquidDeep.rgb, _LiquidColor.rgb, vertGrad);
                // Longitudinal warmth: deeper at the left anchor, brighter luminous energy near the active right edge
                float tipLift = pow(smoothstep(0.18, 1.0, along), 1.35);
                baseCol = lerp(baseCol * 0.86, lerp(_LiquidColor.rgb * 1.18, _LiquidHi.rgb, 0.34), tipLift * 0.65);

                // Silky low-frequency flowing energy current (modern CSS/glass feel)
                if (cheap < 0.5)
                {
                    float flow1 = 0.5 + 0.5 * sin(uv.x * aspect * 0.65 - t * 1.65 + sin(y * 3.1 + t * 0.8) * 0.75);
                    float flow2 = 0.5 + 0.5 * sin(uv.x * aspect * 1.25 - t * 2.35 - y * 2.2);
                    float silk = smoothstep(0.32, 0.96, flow1 * 0.65 + flow2 * 0.35);
                    baseCol += _LiquidHi.rgb * silk * 0.16;

                    // Periodic subtle sleek glass specular sweep gliding across the bar
                    float sweepCenter = frac(t * 0.19) * 1.75 - 0.35;
                    float sweepCoord = uv.x - y * 0.08;
                    float sweep = exp(-pow((sweepCoord - sweepCenter) * 9.5, 2.0));
                    baseCol += lerp(_LiquidHi.rgb, float3(1.0, 0.96, 0.94), 0.55) * sweep * 0.18;
                }

                // Clean frosted glass top highlight & gentle bottom inner bevel depth
                float topGloss = smoothstep(0.56, 0.78, y) * smoothstep(0.98, 0.84, y);
                baseCol += lerp(_LiquidHi.rgb, float3(1.0, 1.0, 1.0), 0.48) * topGloss * 0.30;
                float topRim = smoothstep(0.86, 0.96, y) * smoothstep(1.0, 0.95, y);
                baseCol += float3(1.0, 0.96, 0.95) * topRim * 0.22;
                baseCol *= lerp(0.76, 1.0, smoothstep(0.0, 0.24, y));

                // Luminous live meniscus lip along the retreating/advancing HP frontier
                float distSurf = max(0.0, surface - uv.x);
                float edgeGlow = fillMask * smoothstep(0.032, 0.0, distSurf) * (0.48 + 0.55 * slosh);
                float edgeLip = fillMask * smoothstep(0.0085, 0.0, abs(surface - uv.x));
                baseCol += _LiquidHi.rgb * edgeGlow * 0.78;
                baseCol += lerp(_LiquidHi.rgb, float3(1.0, 0.98, 0.94), 0.65) * edgeLip * (0.75 + 0.45 * slosh);

                // Heal shimmer & critical low-HP pulse
                if (_HealShimmer > 0.001)
                {
                    float hBand = frac(uv.y * 0.75 + t * 0.85);
                    float hMask = smoothstep(0.0, 0.15, hBand) * smoothstep(0.45, 0.20, hBand);
                    baseCol += _HealColor.rgb * hMask * _HealShimmer * 0.45 * fillMask;
                }
                baseCol *= 1.0 + _LowPulse * 0.28;
                baseCol += _LiquidHi.rgb * _LowPulse * 0.14 * fillMask;

                // 5. Smooth luminous delayed damage trail (gold-amber kinetic ghost)
                float3 ghostBase = lerp(_GhostColor.rgb, _HealColor.rgb, saturate(_HealPreview));
                float3 ghostCol = lerp(ghostBase * 0.74, ghostBase * 1.15, vertGrad);
                ghostCol += float3(1.0, 0.96, 0.86) * topGloss * 0.20;
                // Soft tail fade + glowing seam at live frontier
                float ghostFade = 1.0 - smoothstep(0.55, 1.0, ghostT) * 0.30;
                float seam = ghostOnly * smoothstep(0.022, 0.0, abs(uv.x - surface));
                ghostCol += float3(1.0, 0.95, 0.85) * seam * 0.55;

                // 6. Composite trough + delayed trail + live liquid fill
                float ghostAlpha = ghostOnly * _GhostColor.a * ghostFade;
                float3 rgb = lerp(troughCol, ghostCol, ghostAlpha);
                rgb = lerp(rgb, baseCol, fillMask);

                // 7. Ultra-clean etched glass 25% / 50% / 75% phase ticks
                float tickW = 0.0022;
                float t25 = smoothstep(tickW, 0.0, abs(uv.x - 0.25));
                float t50 = smoothstep(tickW * 1.25, 0.0, abs(uv.x - 0.50));
                float t75 = smoothstep(tickW, 0.0, abs(uv.x - 0.75));
                float tickMask = saturate(t25 + t50 + t75) * smoothstep(0.12, 0.28, y) * smoothstep(0.88, 0.72, y);
                rgb = lerp(rgb, rgb * 0.42, tickMask * 0.42);
                rgb += float3(1.0, 0.96, 0.92) * smoothstep(tickW, 0.0, abs(uv.x - 0.502)) * smoothstep(0.18, 0.35, y) * smoothstep(0.82, 0.65, y) * 0.12;

                // 8. Clean local impact flash concentrated on the damaged frontier
                float impactBand = smoothstep(0.065, 0.0, abs(uv.x - surface));
                float localFlash = saturate(ghostOnly * 0.85 + impactBand * 0.95);
                rgb = lerp(rgb, float3(1.0, 0.95, 0.86), _Flash * 0.42 * localFlash);

                float finalA = saturate(max(_BgColor.a, max(ghostAlpha, fillMask))) * cavity * IN.color.a;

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
