Shader "UI/LiquidVitalBar"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _Fill ("Fill", Range(0,1)) = 1
        _GhostFill ("Ghost Fill", Range(0,1)) = 1
        _LiquidColor ("Liquid Color", Color) = (0.84, 0.16, 0.20, 1)
        _LiquidDeep ("Liquid Deep", Color) = (0.38, 0.03, 0.05, 1)
        _LiquidHi ("Liquid Highlight", Color) = (1, 0.55, 0.40, 1)
        _GhostColor ("Ghost Color", Color) = (0.42, 0.05, 0.10, 0.62)
        _HealColor ("Heal Color", Color) = (0.62, 1, 0.74, 0.8)

        _Slosh ("Slosh", Range(0,2)) = 0
        _SloshPhase ("Slosh Phase", Float) = 0
        _Flash ("Flash", Range(0,1)) = 0
        _HealShimmer ("Heal Shimmer", Range(0,1)) = 0
        _HealPreview ("Heal Preview", Range(0,1)) = 0
        _LowPulse ("Low Pulse", Range(0,1)) = 0
        _AnimTime ("Anim Time", Float) = 0
        _Cheap ("Cheap", Range(0,1)) = 0
        _SurfaceSoft ("Surface Soft", Range(0.001,0.08)) = 0.018
        _RectAspect ("Rect Aspect", Float) = 8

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

            float _Fill;
            float _GhostFill;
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
            float _SurfaceSoft;
            float _RectAspect;

            float Hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float VNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float SdRoundBox(float2 p, float2 b, float r)
            {
                float2 q = abs(p) - b + r;
                return min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - r;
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
                float aspect = max(_RectAspect, 0.01);
                float t = _AnimTime;
                float cheap = saturate(_Cheap);

                // Almost-rectangular cavity with softly rounded ends (tube interior).
                float2 p = float2((uv.x - 0.5) * aspect, uv.y - 0.5);
                float2 halfSize = float2(aspect * 0.5, 0.5);
                float rad = 0.22;
                float sdf = SdRoundBox(p, halfSize - 0.002, rad);
                float cavity = 1.0 - smoothstep(-0.02, 0.01, sdf);

                float slosh = _Slosh * (1.0 - cheap);
                // Menisco côncavo visível (sobe no vidro em cima e embaixo) + onda que viaja.
                // Amplitude grande o bastante para ler como líquido também em meia/baixa vida.
                float yC = uv.y * 2.0 - 1.0;
                float meniscusAmp = (0.040 + slosh * 0.050) * lerp(1.0, 0.7, cheap);
                float meniscus = (yC * yC - 0.20) * meniscusAmp;
                float mid = saturate(1.2 - abs(yC) * 0.7);
                float n1 = VNoise(float2(uv.x * 5.0 + _SloshPhase * 0.12, uv.y * 3.0 + t * 0.35));
                float wave = 0.0;
                if (cheap < 0.5)
                {
                    wave  = (0.018 + slosh * 0.060) * mid * sin(_SloshPhase + yC * 3.1 + n1 * 0.9 + t * 1.55);
                    wave += (0.008 + slosh * 0.028) * mid * sin(_SloshPhase * 1.73 + yC * 5.6 + t * 2.05);
                }
                float edgeDisp = meniscus + wave;
                // Barra cheia não "morde" a tampa direita com o menisco negativo.
                edgeDisp *= lerp(1.0, 0.10, smoothstep(0.93, 1.0, _Fill));
                float soft = max(_SurfaceSoft, 0.007);
                float surface = saturate(_Fill + edgeDisp);
                // A ponta do rastro segue uma curva bem mais calma; a costura com o líquido usa o menisco do fill.
                float ghostSurf = saturate(max(_GhostFill, _Fill) + meniscus * 0.25);

                float fillMask = 1.0 - smoothstep(surface - soft, surface + soft * 0.45, uv.x);
                float ghostRaw = 1.0 - smoothstep(ghostSurf - soft * 2.2, ghostSurf + soft * 1.1, uv.x);
                float ghostOnly = saturate(ghostRaw - fillMask);
                float ghostSpan = max(ghostSurf - surface, 1e-4);
                float ghostT = saturate((uv.x - surface) / ghostSpan); // 0 na costura, 1 na ponta
                // Erosão com ease-out: a ponta some em alfa, não como bloco recortado.
                float ghostBody = ghostOnly * (1.0 - smoothstep(0.52, 1.0, ghostT));

                // Cylindrical volume: darker floor, specular band near the glass ceiling.
                float y = uv.y;
                float shade = lerp(0.52, 1.0, smoothstep(0.0, 0.48, y));
                float specBand = smoothstep(0.58, 0.76, y) * smoothstep(0.96, 0.82, y);
                float waist = 0.86 + 0.14 * (1.0 - abs(y * 2.0 - 1.0));

                float3 col = lerp(_LiquidDeep.rgb, _LiquidColor.rgb, shade);
                col += _LiquidHi.rgb * specBand * 0.55;
                col *= waist;

                if (cheap < 0.5)
                {
                    float n = VNoise(float2(uv.x * 6.5 - t * 0.38, y * 3.2 + t * 0.09));
                    n += 0.5 * VNoise(float2(uv.x * 13.0 + t * 0.24, y * 8.0 - t * 0.16));
                    col += (n - 0.75) * 0.16 * _LiquidHi.rgb;

                    [unroll]
                    for (int i = 0; i < 6; i++)
                    {
                        float fi = (float)i;
                        float seed = fi * 1.748 + 0.13;
                        float speed = 0.10 + frac(seed * 3.2) * 0.16;
                        float bx = frac(seed * 1.17 + 0.07 * sin(t * 0.65 + seed));
                        // Keep bubbles inside the filled column (and a little away from the surface).
                        bx = bx * max(surface - 0.04, 0.0);
                        float by = frac(seed * 0.91 + t * speed);
                        float radb = 0.016 + frac(seed * 5.3) * 0.02;
                        float2 dlt = float2((uv.x - bx) * aspect, uv.y - by);
                        float d = length(dlt);
                        float bub = smoothstep(radb, radb * 0.35, d);
                        float hl = smoothstep(radb * 0.95, 0.0, length(dlt - float2(-radb, radb) * 0.32));
                        float vis = fillMask * smoothstep(0.0, 0.03, surface - uv.x) * (0.55 + 0.45 * (1.0 - by));
                        col += bub * vis * (0.45 * _LiquidHi.rgb + 0.55 * hl);
                    }
                }

                // Borda brilhante do menisco (faixa curvada, mais viva no slosh).
                float distSurf = surface - uv.x;
                float surfGlow = fillMask * smoothstep(0.055, 0.0, distSurf) * (0.55 + 0.55 * slosh);
                col += _LiquidHi.rgb * surfGlow * 1.15;
                float lip = fillMask * smoothstep(0.012, 0.0, abs(distSurf));
                col += lip * lerp(_LiquidHi.rgb, 1.0, 0.4) * 0.85;

                // Heal: upward shimmer bands.
                float band = frac(uv.y * 0.55 + t * 0.58);
                float shim = smoothstep(0.0, 0.12, band) * smoothstep(0.42, 0.18, band);
                col += _HealColor.rgb * shim * _HealShimmer * 0.5 * fillMask;

                // Low HP pulse already baked into _LowPulse (0..1 oscillating).
                col *= 1.0 + _LowPulse * 0.32;
                col += _LiquidColor.rgb * _LowPulse * 0.18 * fillMask;

                // Rastro: vinho/navy translúcido, gradiente suave, costura clara no encontro com o líquido.
                float3 gBase = lerp(_GhostColor.rgb, _HealColor.rgb, saturate(_HealPreview));
                float3 gcol = lerp(gBase * 0.62, gBase * 1.08, shade * (1.0 - ghostT * 0.45));
                float seam = ghostBody * smoothstep(0.028, 0.0, abs(uv.x - surface));
                gcol += seam * lerp(_LiquidHi.rgb, float3(1.0, 0.85, 0.8), 0.25) * 0.9;

                float3 rgb = gcol * ghostBody + col * fillMask;
                float ghostA = _GhostColor.a * (0.78 + 0.22 * (1.0 - ghostT));
                float alpha = saturate(ghostBody * ghostA + fillMask) * cavity * IN.color.a;

                // Flash curto e local: só o segmento perdido e a borda, pico 0,35, nunca lava o fill inteiro.
                float edgeBand = smoothstep(0.05, 0.0, abs(uv.x - surface));
                float flashMask = saturate(ghostBody + edgeBand * 0.9);
                rgb = lerp(rgb, float3(1.0, 0.94, 0.88), _Flash * 0.35 * flashMask);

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
