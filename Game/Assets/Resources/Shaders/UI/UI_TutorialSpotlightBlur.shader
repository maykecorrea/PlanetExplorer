// Planet Discover — Shader GPU AAA de Backdrop Blur (Kawase/Gaussian Multi-Tap) + Recorte Spotlight Cósmico
// Compatível com Unity 6 URP, UI Toolkit (via RenderTexture + Graphics.Blit) e uGUI Canvas:
// - Pass 0 ("KawaseBlur"): blur multi-tap suave (9 taps circulares) para ping-pong em baixa resolução (1/4 -> 1/8 -> 1/4).
// - Pass 1 ("SpotlightComposite"): compõe o fundo desfocado + vinheta cósmica + recorte SDF arredondado 100% nítido
//   em _FocusRect (xMin, yMin, xMax, yMax em UV 0..1) com suavização _Feather e anel luminoso dourado-ciano pulsante.
// - Pass 2 ("CanvasSpotlightOverlay"): versão alpha-blended direta para RawImage/Canvas uGUI com blur inline.
Shader "UI/TutorialSpotlightBlur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Captured Backdrop Texture", 2D) = "black" {}
        _BlurRadius ("Blur Radius (Texels)", Range(0.5, 8.0)) = 2.5
        _FocusRect ("Focus Rect UV (xMin, yMin, xMax, yMax)", Vector) = (0.35, 0.35, 0.65, 0.65)
        _Feather ("Cutout Feather UV", Range(0.002, 0.08)) = 0.016
        _CornerRadius ("Cutout Corner Radius UV", Range(0.0, 0.06)) = 0.014
        _DimColor ("Backdrop Dim Tint", Color) = (0.010, 0.020, 0.048, 0.64)
        _VignetteStrength ("Edge Vignette Strength", Range(0.0, 1.0)) = 0.44
        _RingColor ("Primary Ring Color", Color) = (0.96, 0.80, 0.36, 1.0)
        _RingSecondaryColor ("Secondary Ring Color", Color) = (0.24, 0.88, 1.0, 1.0)
        _RingWidth ("Ring Width UV", Range(0.001, 0.025)) = 0.0032
        _AnimTime ("Unscaled Anim Time", Float) = 0.0
        _NudgeFlash ("Outside Nudge Flash", Range(0.0, 1.0)) = 0.0
        _SuccessFlash ("Success Pulse Flash", Range(0.0, 1.0)) = 0.0
        _HasSourceTex ("Has Captured Backdrop Texture", Range(0.0, 1.0)) = 1.0
        _HasFocusHole ("Has Active Spotlight Cutout", Range(0.0, 1.0)) = 1.0
        _Aspect ("Viewport Aspect Ratio", Float) = 1.777778
        _MaxOutsideAlpha ("Max Outside Translucent Alpha", Range(0.1, 0.92)) = 0.86
        _FlipFocusY ("Flip Spotlight Focus Y", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex;
        float4 _MainTex_ST;
        float4 _MainTex_TexelSize;

        float _BlurRadius;
        float4 _FocusRect;
        float _Feather;
        float _CornerRadius;
        float4 _DimColor;
        float _VignetteStrength;
        float4 _RingColor;
        float4 _RingSecondaryColor;
        float _RingWidth;
        float _AnimTime;
        float _NudgeFlash;
        float _SuccessFlash;
        float _HasSourceTex;
        float _HasFocusHole;
        float _Aspect;
        float _MaxOutsideAlpha;
        float _FlipFocusY;

        struct appdata_t
        {
            float4 vertex : POSITION;
            float2 uv : TEXCOORD0;
        };

        struct v2f
        {
            float4 pos : SV_POSITION;
            float2 uv : TEXCOORD0;
            float2 screenUv : TEXCOORD1;
        };

        v2f vertCommon(appdata_t v)
        {
            v2f o;
            o.pos = UnityObjectToClipPos(v.vertex);
            o.uv = TRANSFORM_TEX(v.uv, _MainTex);
            o.screenUv = v.uv;
            #if UNITY_UV_STARTS_AT_TOP
            if (_MainTex_TexelSize.y < 0.0)
            {
                o.screenUv.y = 1.0 - o.screenUv.y;
            }
            #endif
            if (_FlipFocusY > 0.5)
            {
                o.screenUv.y = 1.0 - o.screenUv.y;
            }
            return o;
        }

        // 9-tap circular Kawase / Gaussian approximation (smooth bokeh with zero banding)
        float4 SampleKawase9(float2 uv, float radiusTexels)
        {
            float2 texel = abs(_MainTex_TexelSize.xy) * radiusTexels;
            float2 d1 = texel * 1.0;
            float2 d2 = texel * 1.41421356;

            float4 sum = tex2D(_MainTex, uv) * 0.24;
            sum += tex2D(_MainTex, clamp(uv + float2( d1.x,  d1.y), 0.001, 0.999)) * 0.11;
            sum += tex2D(_MainTex, clamp(uv + float2(-d1.x,  d1.y), 0.001, 0.999)) * 0.11;
            sum += tex2D(_MainTex, clamp(uv + float2( d1.x, -d1.y), 0.001, 0.999)) * 0.11;
            sum += tex2D(_MainTex, clamp(uv + float2(-d1.x, -d1.y), 0.001, 0.999)) * 0.11;

            sum += tex2D(_MainTex, clamp(uv + float2( d2.x,  0.0 ), 0.001, 0.999)) * 0.08;
            sum += tex2D(_MainTex, clamp(uv + float2(-d2.x,  0.0 ), 0.001, 0.999)) * 0.08;
            sum += tex2D(_MainTex, clamp(uv + float2( 0.0 ,  d2.y), 0.001, 0.999)) * 0.08;
            sum += tex2D(_MainTex, clamp(uv + float2( 0.0 , -d2.y), 0.001, 0.999)) * 0.08;
            return sum;
        }

        // Aspect-corrected signed distance to rounded focus box (negative inside hole, positive outside)
        float SdRoundedFocusBox(float2 uv, float4 focusRect, float cornerRadius, float aspect)
        {
            float2 center = 0.5 * (focusRect.xy + focusRect.zw);
            float2 halfExt = max(float2(0.001, 0.001), 0.5 * (focusRect.zw - focusRect.xy));
            float2 p = uv - center;
            p.x *= aspect;
            halfExt.x *= aspect;
            float r = min(max(0.0, cornerRadius), min(halfExt.x, halfExt.y) * 0.45);
            float2 q = abs(p) - (halfExt - float2(r, r));
            return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
        }

        float4 EvaluateSpotlightComposite(float2 uv, float3 blurredRgb)
        {
            float aspect = max(0.5, _Aspect);
            float t = _AnimTime;
            float breathe = 0.5 + 0.5 * sin(t * 2.75);

            // Soft radial vignette centered on screen for dramatic depth-of-field framing
            float2 centered = (uv - 0.5) * float2(1.0, 1.0);
            float rad = saturate(length(centered) * 1.4142);
            float vignette = rad > 1e-5 ? saturate(pow(rad, 1.75) * _VignetteStrength) : 0.0;

            // Binary source gate matching fragComposite/fragCanvas (_HasSourceTex > 0.5) so non-binary inputs never diverge
            float hasSource = _HasSourceTex > 0.5 ? 1.0 : 0.0;

            // Strictly translucent frosted-glass alpha: NEVER reaches 1.0 so underlying HUD/UI panels remain readable
            float maxAllowed = clamp(_MaxOutsideAlpha, 0.10, 0.92);
            float safeDim = clamp(_DimColor.a, 0.0, maxAllowed);
            float dimPresence = saturate(safeDim * 2.5);
            float vignetteBoost = saturate(vignette) * 0.12 * dimPresence;
            float blurFrostBoost = 0.04 * hasSource * dimPresence;
            float baseOutsideAlpha = min(maxAllowed, safeDim + vignetteBoost + blurFrostBoost);

            // Desaturate & cool-tint the blurred backdrop slightly so the sharp focus area pops immediately
            float luma = dot(blurredRgb, float3(0.299, 0.587, 0.114));
            float3 cooledBlur = lerp(blurredRgb, float3(luma * 0.84, luma * 0.92, luma * 1.08), 0.26);
            float dimMix = saturate(safeDim * 0.62 + vignette * 0.42);
            float3 backdropWithSrc = lerp(cooledBlur, _DimColor.rgb, dimMix);

            // Graceful fallback cosmic frosted tint when no camera texture is available (EditMode / headless)
            float3 fallbackBackdrop = lerp(_DimColor.rgb * 1.15, _DimColor.rgb * 0.45, vignette);
            float3 outsideRgb = lerp(fallbackBackdrop, backdropWithSrc, hasSource);

            if (_HasFocusHole < 0.5)
            {
                return float4(outsideRgb, baseOutsideAlpha);
            }

            float sd = SdRoundedFocusBox(uv, _FocusRect, _CornerRadius, aspect);
            float feather = max(0.0025, _Feather);

            // Smooth cutout mask: 0.0 strictly inside hole (100% sharp live gameplay/HUD), 1.0 outside (frosted blur + dim)
            float outsideMask = smoothstep(-feather * 0.15, feather * 1.15, sd);

            // Subtle dark depth-shadow halo immediately outside the focus rim for studio separation
            float sdPos = max(sd, 0.0);
            float rimRatio = sdPos / (feather * 2.4);
            float rimShadow = rimRatio > 1e-6
                ? exp(-pow(rimRatio, 1.6)) * 0.28 * outsideMask
                : 0.28 * outsideMask;
            outsideRgb *= (1.0 - rimShadow);

            // Luminous pulsing Anunnaki gold-cyan energy ring tightly hugging the spotlight cutout
            float2 boxCenter = 0.5 * (_FocusRect.xy + _FocusRect.zw);
            float2 rel = (uv - boxCenter) * float2(aspect, 1.0);
            float angle = dot(rel, rel) > 1e-10 ? atan2(rel.y, rel.x) : 0.0;
            float flow = 0.5 + 0.5 * sin(angle * 2.0 - t * 2.4);
            float sparkle = 0.5 + 0.5 * sin(angle * 6.0 + t * 3.8);

            float3 ringTint = lerp(_RingColor.rgb, _RingSecondaryColor.rgb, flow * 0.65);
            ringTint = lerp(ringTint, float3(0.24, 0.96, 0.70), _SuccessFlash);
            ringTint = lerp(ringTint, float3(1.0, 0.94, 0.72), _NudgeFlash * 0.55);

            float ringW = max(0.0012, _RingWidth);
            float uCore = sd / ringW;
            float ringCore = exp(-(uCore * uCore));
            float outerHaloGate = smoothstep(-feather * 0.85, 0.0, sd);
            float uHalo = (sd - ringW * 0.8) / (ringW * 4.5);
            float ringHalo = exp(-(uHalo * uHalo)) * outerHaloGate * (0.36 + 0.22 * breathe + 0.30 * _NudgeFlash);
            float ringIntensity = saturate(ringCore * (0.90 + 0.18 * sparkle) + ringHalo);

            // Success expanding shockwave ring when player performs the tutorial action
            if (_SuccessFlash > 0.01)
            {
                float waveDist = (1.0 - _SuccessFlash) * 0.055;
                float uWave = (sd - waveDist) / (ringW * 2.2);
                float wave = exp(-(uWave * uWave)) * outerHaloGate * _SuccessFlash * 0.85;
                ringIntensity = saturate(ringIntensity + wave);
            }

            float outsideAlpha = baseOutsideAlpha * outsideMask;
            float ringAlpha = saturate(ringIntensity * 0.94);

            // Straight-alpha Porter-Duff (ring OVER translucent frosted outside): zero dark fringe on inner rim
            float3 ringRgb = ringTint * (1.12 + 0.16 * breathe);
            float finalAlpha = saturate(outsideAlpha + ringAlpha * (1.0 - outsideAlpha));
            float3 premulRgb = ringRgb * ringAlpha + outsideRgb * outsideAlpha * (1.0 - ringAlpha);
            float3 finalRgb = finalAlpha > 0.001 ? saturate(premulRgb / finalAlpha) : float3(0.0, 0.0, 0.0);
            return float4(finalRgb, finalAlpha);
        }
        ENDCG

        // Pass 0: Multi-tap Kawase/Gaussian blur (used in ping-pong RT passes)
        Pass
        {
            Name "KawaseBlur"
            Cull Off
            Lighting Off
            ZWrite Off
            ZTest Always
            Blend Off

            CGPROGRAM
            #pragma vertex vertCommon
            #pragma fragment fragBlur
            #pragma target 3.0

            float4 fragBlur(v2f i) : SV_Target
            {
                return SampleKawase9(i.uv, _BlurRadius);
            }
            ENDCG
        }

        // Pass 1: Composite blurred backdrop + spotlight cutout + pulsing gold-cyan ring to RGBA RT
        Pass
        {
            Name "SpotlightComposite"
            Cull Off
            Lighting Off
            ZWrite Off
            ZTest Always
            Blend Off

            CGPROGRAM
            #pragma vertex vertCommon
            #pragma fragment fragComposite
            #pragma target 3.0

            float4 fragComposite(v2f i) : SV_Target
            {
                float3 blurred = _HasSourceTex > 0.5 ? SampleKawase9(i.uv, max(1.0, _BlurRadius * 0.65)).rgb : float3(0.0, 0.0, 0.0);
                return EvaluateSpotlightComposite(i.screenUv, blurred);
            }
            ENDCG
        }

        // Pass 2: Direct alpha-blended overlay pass for uGUI RawImage / Canvas use
        Pass
        {
            Name "CanvasSpotlightOverlay"
            Cull Off
            Lighting Off
            ZWrite Off
            ZTest [unity_GUIZTestMode]
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vertCommon
            #pragma fragment fragCanvas
            #pragma target 3.0

            float4 fragCanvas(v2f i) : SV_Target
            {
                float3 blurred = _HasSourceTex > 0.5 ? SampleKawase9(i.uv, _BlurRadius).rgb : float3(0.0, 0.0, 0.0);
                return EvaluateSpotlightComposite(i.screenUv, blurred);
            }
            ENDCG
        }
    }

    Fallback Off
}
