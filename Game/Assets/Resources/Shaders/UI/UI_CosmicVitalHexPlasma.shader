Shader "UI/CosmicVitalHexPlasma"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _Fill ("Fill", Range(0,1)) = 1.0
        _GhostFill ("Ghost Trail Fill", Range(0,1)) = 1.0
        _Side ("Side (0=HP Left, 1=MP Right)", Float) = 0.0
        _LiquidColor ("Nebula Mid Color", Color) = (0.86, 0.07, 0.16, 1)
        _LiquidDeep ("Nebula Deep Color", Color) = (0.28, 0.01, 0.05, 1)
        _LiquidHi ("Nebula Highlight Color", Color) = (1.00, 0.48, 0.56, 1)
        _GhostColor ("Ghost Color", Color) = (1.00, 0.80, 0.56, 0.65)
        _HealColor ("Heal Preview Color", Color) = (0.55, 1.00, 0.72, 0.80)
        _EmptyBg ("Empty Obsidian Color", Color) = (0.04, 0.06, 0.10, 0.92)

        _SlashSkew ("Diagonal Seam Skew", Range(0,0.4)) = 0.09
        _Flash ("Impact Flash", Range(0,1)) = 0.0
        _HealShimmer ("Heal Shimmer", Range(0,1)) = 0.0
        _HealPreview ("Heal Preview", Range(0,1)) = 0.0
        _LowPulse ("Low Vital Pulse", Range(0,1)) = 0.0
        _AnimTime ("Anim Time", Float) = 0.0
        _RectAspect ("Rect Aspect", Float) = 5.27
        _Cheap ("Cheap Mode", Range(0,1)) = 0.0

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
            float _Side;
            fixed4 _LiquidColor;
            fixed4 _LiquidDeep;
            fixed4 _LiquidHi;
            fixed4 _GhostColor;
            fixed4 _HealColor;
            fixed4 _EmptyBg;
            float _SlashSkew;
            float _Flash;
            float _HealShimmer;
            float _HealPreview;
            float _LowPulse;
            float _AnimTime;
            float _RectAspect;
            float _Cheap;

            float Hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
            }

            float Noise(float2 p)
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
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 4; i++)
                {
                    v += a * Noise(p);
                    p = mul(rot, p) * 2.04 + float2(1.7, 9.2);
                    a *= 0.5;
                }
                return v;
            }

            float SparkMotes(float2 p, float cells, float speed, float t, float seed)
            {
                float2 g = p * cells;
                g.x -= t * speed;
                g.y -= t * speed * 0.25;
                float2 id = floor(g);
                float2 f = frac(g) - 0.5;
                float r = Hash21(id + seed * 13.7);
                float keep = step(0.68, r);
                float2 off = float2(Hash21(id + 2.3), Hash21(id + 7.9)) - 0.5;
                off *= 0.56;
                float d = length(f - off);
                float tw = 0.45 + 0.55 * sin(t * (2.6 + r * 3.8) + r * 31.4);
                return exp(-d * d * 120.0) * keep * tw;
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
                float t = _AnimTime;
                float aspect = max(_RectAspect, 2.0);
                float isRight = step(0.5, _Side);
                float cheap = saturate(_Cheap);

                // Exact interior polygon matching hud_vital_hex_{hp,mp}_frame.png (W=1392, H=264, padY=20, inset=32)
                float topY = 0.803;
                float botY = 0.197;
                float ny = saturate((uv.y - botY) / (topY - botY));
                float vMask = smoothstep(botY - 0.015, botY + 0.015, uv.y) * smoothstep(topY + 0.015, topY - 0.015, uv.y);

                // Outer pointed chevron edge + diagonal '/' seam edge
                float slashX_L = lerp(0.905, 0.960, ny); // HP right edge '/' (leans right at top)
                float slashX_R = lerp(0.040, 0.095, ny); // MP left edge '/'
                float tipDist = abs(ny - 0.5) * 2.0;
                float outerX_L = lerp(0.036, 0.112, tipDist); // HP left point '<'
                float outerX_R = lerp(0.964, 0.888, tipDist); // MP right point '>'

                float minX = lerp(outerX_L, slashX_R, isRight);
                float maxX = lerp(slashX_L, outerX_R, isRight);
                float hMask = smoothstep(minX - 0.004, minX + 0.005, uv.x) * smoothstep(maxX + 0.004, maxX - 0.005, uv.x);
                float cavity = vMask * hMask;
                if (cavity <= 0.001) discard;

                // Normalized fill progress: HP fills from RIGHT seam leftward (so depleted tip empties cleanly),
                // or from outer edge inward? Better RPG readability: HP anchors at CENTER SEAM (fills toward outer '<' tip)
                // so both bars radiate outward from the crackling lightning rift!
                float span = max(0.01, maxX - minX);
                float fromSeam = isRight < 0.5 ? saturate((maxX - uv.x) / span) : saturate((uv.x - minX) / span);

                float fill = saturate(_Fill);
                float ghost = saturate(max(_GhostFill, fill));

                float wave = (1.0 - cheap) * 0.008 * sin(ny * 8.0 - t * 4.5) * smoothstep(0.02, 0.12, fill) * smoothstep(0.99, 0.92, fill);
                float fillEdge = fill + wave;
                float fillMask = (1.0 - smoothstep(fillEdge - 0.008, fillEdge + 0.008, fromSeam)) * step(0.001, fill);
                float ghostMask = saturate((1.0 - smoothstep(ghost - 0.008, ghost + 0.008, fromSeam)) - fillMask);

                // Dark smoked obsidian glass empty background
                float3 emptyCol = _EmptyBg.rgb * lerp(0.68, 1.22, smoothstep(0.0, 0.82, ny));
                float emptyGloss = smoothstep(0.65, 0.88, ny) * smoothstep(1.0, 0.90, ny);
                emptyCol += float3(0.18, 0.28, 0.42) * emptyGloss * 0.14;

                // Rich swirling cosmic plasma nebula
                float2 q = float2(uv.x * aspect, ny);
                float dir = isRight < 0.5 ? -1.0 : 1.0;
                float n1 = Fbm(q * 1.45 + float2(dir * t * 0.28, t * 0.12));
                float n2 = Fbm(q * 2.55 + float2(-dir * t * 0.42, -t * 0.18) + n1 * 1.35);
                float n3 = Fbm(q * 4.20 + float2(dir * t * 0.65, n2 * 1.2));

                // Energy plasma veins (ridge noise)
                float veins = pow(1.0 - abs(n2 * 2.0 - 1.0), 3.6);
                float coreBand = exp(-pow((ny - 0.48) * 2.2, 2.0));

                float3 plasma = lerp(_LiquidDeep.rgb, _LiquidColor.rgb, smoothstep(0.18, 0.78, n1 * 0.55 + n2 * 0.45));
                plasma = lerp(plasma, _LiquidHi.rgb, saturate(veins * 0.78 + n3 * coreBand * 0.36));

                // Hotter luminous glow closer to the central lightning seam!
                float seamHeat = exp(-fromSeam * 5.2);
                float3 seamTint = isRight < 0.5
                    ? float3(1.0, 0.72, 0.42)  // warm golden-crimson spill from lightning
                    : float3(0.45, 0.92, 1.0); // electric cyan spill from lightning
                plasma += seamTint * seamHeat * 0.38;

                // Subtle rising ember / cosmic starlight motes
                if (cheap < 0.5)
                {
                    float motes = SparkMotes(q, 2.8, -dir * 0.48, t, isRight < 0.5 ? 3.1 : 7.4)
                                + SparkMotes(q + float2(3.1, 0.4), 4.6, -dir * 0.72, t, isRight < 0.5 ? 5.2 : 9.8) * 0.7;
                    plasma += lerp(_LiquidHi.rgb, float3(1.0, 0.98, 0.94), 0.72) * motes * 0.75;

                    // Traveling specular sheen sweep
                    float sweep = frac(t * 0.14 + isRight * 0.5) * 1.8 - 0.4;
                    float sheen = exp(-pow((fromSeam - ny * 0.18 - sweep) * 9.0, 2.0));
                    plasma += lerp(_LiquidHi.rgb, float3(1.0, 1.0, 1.0), 0.65) * sheen * 0.22;
                }

                // Curved glass reflection + subtle top edge rim
                float topGlass = smoothstep(0.56, 0.80, ny) * smoothstep(0.98, 0.86, ny);
                plasma += float3(1.0, 0.98, 1.0) * topGlass * 0.20;
                float innerEdgeShadow = smoothstep(0.0, 0.14, ny) * smoothstep(1.0, 0.86, ny);
                plasma *= lerp(0.68, 1.06, innerEdgeShadow);

                // Leading meniscus glow line
                float edgeGlow = fillMask * smoothstep(0.025, 0.0, abs(fromSeam - fillEdge)) * step(0.02, fill) * step(fill, 0.985);
                plasma += float3(1.0, 0.94, 0.90) * edgeGlow * 0.65;

                // Low vital heartbeat pulse
                float lowBeat = _LowPulse * (0.5 + 0.5 * sin(t * 7.5));
                plasma *= (1.0 + lowBeat * 0.42);
                plasma = lerp(plasma, float3(1.0, 0.92, 0.86), _Flash * 0.55);
                plasma = lerp(plasma, _HealColor.rgb, _HealShimmer * 0.45);

                // Composite empty + ghost/heal preview + plasma fill
                float3 ghostCol = _HealPreview > 0.5 ? _HealColor.rgb : _GhostColor.rgb;
                float3 rgb = lerp(emptyCol, ghostCol, ghostMask * 0.78);
                rgb = lerp(rgb, plasma, fillMask);

                float alpha = cavity * IN.color.a * max(_EmptyBg.a, fillMask);
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - 0.001);
                #endif

                return fixed4(rgb, alpha);
            }
            ENDCG
        }
    }
}
