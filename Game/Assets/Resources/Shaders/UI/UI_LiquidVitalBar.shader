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
        _TipGradient ("Tip Gradient", Range(0,1)) = 0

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
            float _TipGradient;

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

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float Fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                [unroll] for (int k = 0; k < 4; k++) { v += a * VNoise(p); p = p * 2.03 + float2(17.1, 9.2); a *= 0.5; }
                return v;
            }

            // Camada de partículas de cristal: um cristal (losango facetado + brilho em cruz) por célula,
            // à deriva no fluxo, balançando e cintilando. q em unidades da altura da barra.
            float3 CrystalLayer(float2 q, float cells, float flow, float t, float seed, float3 tint)
            {
                float2 g = q * cells;
                g.x -= t * flow;
                g.y += sin(t * 0.55 + g.x * 0.45 + seed) * 0.20;
                float2 cell = floor(g);
                float2 f = frac(g) - 0.5;
                float2 r = Hash22(cell + seed * 13.7);
                float present = step(0.58, Hash21(cell + seed * 5.1));
                float2 pos = (r - 0.5) * 0.56;
                pos.y += sin(t * (0.9 + r.x) + r.y * 6.2831) * 0.16;
                pos.x += cos(t * (0.7 + r.y) + r.x * 6.2831) * 0.10;
                float2 d = f - pos;
                float tw = 0.45 + 0.55 * pow(0.5 + 0.5 * sin(t * (1.6 + r.x * 2.4) + r.y * 40.0), 2.0);
                float size = 0.10 + r.y * 0.08;
                float dia = abs(d.x) * 1.25 + abs(d.y);
                float body = smoothstep(size, size * 0.55, dia);
                float facet = body * (0.55 + 0.45 * step(0.0, d.x * d.y));          // faces claras/escuras
                float core = exp(-dot(d, d) / (size * size * 0.10));
                float spark = pow(saturate(sin(t * (0.8 + r.x * 1.3) + r.y * 31.0)), 12.0);            // brilho raro, um a um
                float glint = (exp(-abs(d.y) * 80.0) * exp(-abs(d.x) * 12.0) + exp(-abs(d.x) * 80.0) * exp(-abs(d.y) * 12.0)) * spark;
                float halo = exp(-dot(d, d) / (size * size * 2.2)) * 0.35;
                float3 c = tint * (facet * 0.95 + halo) + float3(1.0, 1.0, 1.0) * (core * 0.55 + glint * 1.1);
                return c * present * tw;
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
                // ===== Superfície / menisco ondulando na ponta =====
                float yC = uv.y * 2.0 - 1.0;
                // frente arredondada (o centro avança, as bordas ficam presas ao vidro) + ondas lentas
                float meniscusAmp = (0.022 + slosh * 0.030) * lerp(1.0, 0.7, cheap);
                float meniscus = -(yC * yC) * meniscusAmp;
                float mid = saturate(1.15 - abs(yC) * 0.5);
                float wave = (0.009 + slosh * 0.040) * mid * sin(yC * 2.6 - t * 1.9 + _SloshPhase);
                wave += 0.004 * mid * sin(yC * 5.1 + t * 2.7 + 1.7);
                wave += 0.005 * sin(t * 1.1);                                         // respiração lenta do nível
                float edgeDisp = (meniscus + wave) / max(aspect * 0.11, 0.35);       // ~igual em px em qualquer largura
                edgeDisp *= lerp(1.0, 0.12, smoothstep(0.94, 1.0, _Fill));
                edgeDisp *= smoothstep(0.0, 0.04, _Fill);                             // 0%: nada aparece
                float soft = max(_SurfaceSoft, 0.007);
                float surface = saturate(_Fill + edgeDisp);
                float ghostSurf = saturate(max(_GhostFill, _Fill) + meniscus * 0.25);

                float fillMask = (1.0 - smoothstep(surface - soft, surface + soft * 0.45, uv.x)) * step(0.002, _Fill);
                float ghostRaw = 1.0 - smoothstep(ghostSurf - soft * 2.2, ghostSurf + soft * 1.1, uv.x);
                float ghostOnly = saturate(ghostRaw - fillMask);
                float ghostSpan = max(ghostSurf - surface, 1e-4);
                float ghostT = saturate((uv.x - surface) / ghostSpan);
                float ghostBody = ghostOnly * (1.0 - smoothstep(0.52, 1.0, ghostT));

                // ===== Poeira líquida cósmica =====
                float y = uv.y;
                float2 q = float2(uv.x * aspect, y);                 // unidades = altura da barra
                float shade = lerp(0.55, 1.0, smoothstep(0.0, 0.55, y));
                float along = saturate(uv.x / max(surface, 0.001));
                float tipGrad = saturate(_TipGradient);
                float3 deepTint = lerp(_LiquidDeep.rgb, _LiquidDeep.rgb * 0.48, tipGrad * (1.0 - along));
                float3 bodyTint = lerp(_LiquidColor.rgb, lerp(_LiquidDeep.rgb * 1.15, _LiquidColor.rgb, smoothstep(0.0, 0.72, along)), tipGrad);
                float3 col = lerp(deepTint, bodyTint, shade);

                // nebulosa rolando: fbm com domínio torcido, fluxo lento porém sempre visível
                float2 w = float2(Fbm(q * 0.9 + float2(-t * 0.26, t * 0.10)), Fbm(q * 0.9 + float2(5.2 + t * 0.08, 1.3 - t * 0.16)));
                float neb = Fbm(q * float2(1.15, 1.9) + w * 1.7 + float2(-t * 0.55, 0.0));
                float veins = smoothstep(0.50, 0.78, neb);
                float dark = smoothstep(0.42, 0.20, neb);
                col *= 0.70 + 0.62 * neb;
                col = lerp(col, _LiquidDeep.rgb * 0.45, dark * 0.62);
                col += _LiquidHi.rgb * veins * lerp(0.30, 0.18 + 0.36 * along, tipGrad);
                // correntes: faixas suaves que viajam ao longo da barra
                float current = sin(q.x * 1.7 - t * 1.9 + neb * 4.0 + y * 2.0);
                col += _LiquidHi.rgb * smoothstep(0.55, 1.0, current) * lerp(0.16, 0.08 + 0.24 * along, tipGrad);

                // Degradê direcional (ponta avançando mais clara -> cauda azul escuro profundo)
                if (tipGrad > 0.001)
                {
                    float tailDarken = lerp(0.38, 1.0, smoothstep(0.0, 0.68, along));
                    float tipLift = pow(smoothstep(0.30, 1.0, along), 1.55);
                    float leadingHalo = pow(smoothstep(0.72, 1.0, along), 1.85);
                    col *= lerp(1.0, tailDarken, tipGrad);
                    col = lerp(col, lerp(_LiquidColor.rgb * 1.35, _LiquidHi.rgb, 0.66), tipLift * 0.65 * tipGrad);
                    col += _LiquidHi.rgb * leadingHalo * 0.58 * tipGrad;
                }

                // partículas de cristal / pó de estrela flutuando dentro do líquido
                float3 crystals = CrystalLayer(q + float2(0.0, 0.0), 2.2, 0.85, t, 1.0, _LiquidHi.rgb);
                if (cheap < 0.5)
                {
                    crystals += CrystalLayer(q + float2(3.1, 0.37), 3.6, 1.30, t, 2.0, lerp(_LiquidHi.rgb, 1.0, 0.3)) * 0.75;
                    crystals += CrystalLayer(q + float2(7.7, 0.61), 5.5, 1.70, t, 3.0, _LiquidHi.rgb) * 0.30;
                }
                float depthFade = 0.65 + 0.35 * smoothstep(0.05, 0.6, y);
                float dustBoost = lerp(1.0, 0.65 + 1.05 * pow(along, 1.3), tipGrad);
                col += crystals * depthFade * dustBoost;

                // vidro: faixa especular no topo e vinheta no fundo do tubo
                float specBand = smoothstep(0.62, 0.78, y) * smoothstep(0.97, 0.84, y);
                col += lerp(_LiquidHi.rgb, 1.0, 0.35) * specBand * 0.30;
                col *= 0.84 + 0.16 * (1.0 - abs(y * 2.0 - 1.0));

                // borda viva do menisco: lábio brilhante + espuma de cristal na ponta
                float distSurf = surface - uv.x;
                float surfGlow = fillMask * smoothstep(0.028, 0.0, distSurf) * (0.55 + 0.50 * slosh);
                col += _LiquidHi.rgb * surfGlow * 0.95;
                float lip = fillMask * smoothstep(0.010, 0.0, abs(distSurf));
                col += lip * lerp(_LiquidHi.rgb, 1.0, 0.5) * 0.95;
                float foam = fillMask * smoothstep(0.020, 0.0, distSurf) * (0.5 + 0.5 * sin(y * 31.0 - t * 5.0)) * 0.35;
                col += foam * lerp(_LiquidHi.rgb, 1.0, 0.6);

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
