Shader "UI/CosmicLightningRift"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _AnimTime ("Anim Time", Float) = 0.0
        _Surge ("Impact Surge", Range(0,2)) = 0.0
        _GoldColor ("Warm Gold Bolt", Color) = (1.00, 0.82, 0.34, 1.0)
        _CyanColor ("Electric Cyan Bolt", Color) = (0.28, 0.88, 1.00, 1.0)
        _CoreColor ("White Hot Core", Color) = (1.00, 0.99, 0.96, 1.0)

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
        Blend SrcAlpha One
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
            float _AnimTime;
            float _Surge;
            fixed4 _GoldColor;
            fixed4 _CyanColor;
            fixed4 _CoreColor;

            float Hash11(float n)
            {
                return frac(sin(n * 127.1 + 311.7) * 43758.5453123);
            }

            float Jagged1D(float y, float timeStep, float freq, float seed)
            {
                float s = y * freq;
                float i = floor(s);
                float f = frac(s);
                float a = Hash11(i + seed + timeStep * 17.3) - 0.5;
                float b = Hash11(i + 1.0 + seed + timeStep * 17.3) - 0.5;
                return lerp(a, b, f);
            }

            float BoltLine(float x, float y, float seamX, float t, float freq, float amp, float seed, float thickness)
            {
                float stepA = floor(t * 14.0);
                float stepB = floor(t * 23.0);
                float j = Jagged1D(y, stepA, freq, seed) * 0.65
                        + Jagged1D(y, stepB, freq * 2.1, seed + 41.7) * 0.35;
                // Anchor near top/bottom tips so bolt converges cleanly along the rift
                float env = smoothstep(0.0, 0.22, y) * smoothstep(1.0, 0.78, y);
                float bx = seamX + j * amp * env;
                float d = abs(x - bx);
                return thickness / max(d, 0.0018);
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
                float surge = saturate(_Surge);

                // Diagonal '/' rift center (bottom-left -> top-right matching HP/MP seam!)
                float seamX = lerp(0.28, 0.72, uv.y);

                // Vertical taper so lightning bursts cleanly beyond the HP/MP frame and forks downward into the potion gap
                float vFade = smoothstep(0.02, 0.16, uv.y) * smoothstep(0.98, 0.84, uv.y);
                float crackle = 0.78 + 0.22 * sin(t * 31.0 + sin(t * 13.0) * 3.0) + surge * 0.65;

                // 1. Primary blinding white-hot central rift bolt
                float core = BoltLine(uv.x, uv.y, seamX, t, 11.0, 0.095, 1.3, 0.0095);
                core = min(core, 3.2) * vFade;
                float coreLine = smoothstep(0.75, 2.2, core);

                // 2. Warm golden fork arcing slightly LEFT toward HP crimson bar
                float goldOff = -0.028 * sin(uv.y * 9.0 - t * 6.0);
                float goldBolt = BoltLine(uv.x, uv.y, seamX + goldOff, t * 1.15, 15.0, 0.16, 19.7, 0.0075);
                goldBolt = min(goldBolt, 2.2) * vFade * smoothstep(0.14, 0.36, uv.y) * smoothstep(0.92, 0.68, uv.y);

                // 3. Electric cyan fork arcing slightly RIGHT toward MP cobalt bar
                float cyanOff = 0.028 * sin(uv.y * 10.5 + t * 7.2);
                float cyanBolt = BoltLine(uv.x, uv.y, seamX + cyanOff, t * 1.25, 16.0, 0.16, 53.2, 0.0082);
                cyanBolt = min(cyanBolt, 2.2) * vFade * smoothstep(0.10, 0.34, uv.y) * smoothstep(0.95, 0.72, uv.y);

                // Soft chromatic rift aura hugging the seam (gold left / cyan right)
                float sideT = smoothstep(seamX - 0.14, seamX + 0.14, uv.x);
                float dist = abs(uv.x - seamX);
                float halo = exp(-dist * dist * 95.0) * vFade * (0.42 + 0.32 * surge);

                // Bright starburst flares at the top and bottom seam vertices
                float topFlare = exp(-dot((uv - float2(0.68, 0.79)) * float2(1.0, 2.2), (uv - float2(0.68, 0.79)) * float2(1.0, 2.2)) * 90.0);
                float botFlare = exp(-dot((uv - float2(0.32, 0.25)) * float2(1.0, 2.2), (uv - float2(0.32, 0.25)) * float2(1.0, 2.2)) * 95.0);
                float flares = (topFlare * 0.9 + botFlare * 0.75) * (0.75 + 0.25 * sin(t * 21.0));

                float3 rgb = float3(0, 0, 0);
                rgb += lerp(_GoldColor.rgb, _CyanColor.rgb, sideT) * halo * 0.95;
                rgb += _GoldColor.rgb * goldBolt * 0.62;
                rgb += _CyanColor.rgb * cyanBolt * 0.68;
                rgb += lerp(_CyanColor.rgb, _GoldColor.rgb, 0.35) * core * 0.34;
                rgb += _CoreColor.rgb * (coreLine * 1.15 + flares * 0.95);
                rgb *= crackle;

                // Additive blend: alpha modulates brightness cleanly
                float alpha = saturate(max(max(rgb.r, rgb.g), rgb.b) * 0.92) * IN.color.a;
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
