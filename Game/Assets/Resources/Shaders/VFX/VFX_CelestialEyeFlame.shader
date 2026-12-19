Shader "PlanetDiscover/VFX/CelestialEyeFlame"
{
    Properties
    {
        [HDR] _CoreColor ("Inner Hot Core Color", Color) = (1.0, 0.97, 0.84, 1.0)
        [HDR] _FlameColor ("Mid Flame Color", Color) = (1.0, 0.72, 0.16, 1.0)
        [HDR] _TipColor ("Outer Wisp Tip Color", Color) = (0.85, 0.34, 0.04, 1.0)
        _Intensity ("Global Subtle Intensity", Range(0.05, 3.0)) = 0.85
        _Mode ("Mode (0=FlameWisp, 1=CorneaGlow)", Float) = 0.0
        _Speed ("Flame Rise Speed", Float) = 2.40
        _Turbulence ("Curl Turbulence", Range(0.0, 1.0)) = 0.52
        _DriftDir ("Outward Curl Bias (-1..1)", Range(-1.0, 1.0)) = 0.24
        _PhaseOffset ("Per-Eye Phase Offset", Float) = 0.0
        _CustomTime ("Unscaled Time Driver", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+25"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "CelestialEyeFlameForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _FlameColor;
                half4 _TipColor;
                float _Intensity;
                float _Mode;
                float _Speed;
                float _Turbulence;
                float _DriftDir;
                float _PhaseOffset;
                float _CustomTime;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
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

            // 3-octave silky domain-warped FBM for gossamer realistic fire filaments
            float FlameFbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.54;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                v += amp * ValueNoise(p);
                p = mul(rot, p) * 2.03 + float2(1.7, 9.2);
                amp *= 0.50;
                v += amp * ValueNoise(p);
                p = mul(rot, p) * 2.07 + float2(8.3, 2.8);
                amp *= 0.48;
                v += amp * ValueNoise(p);
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = (_CustomTime > 0.0001 ? _CustomTime : _Time.y) + _PhaseOffset;
                float2 uv = IN.uv;

                // Ultra-subtle organic flame breathing (±8%, completely smooth and clean)
                float flicker = 0.93
                    + 0.045 * sin(t * 6.4 + _PhaseOffset * 2.1)
                    + 0.028 * sin(t * 12.1 + _PhaseOffset * 4.7);

                // Mode 1: Subtle Crystalline Eye-Socket Energy (tightly hugs iris, zero face-wash / zero Bloom blowout)
                if (_Mode >= 0.5)
                {
                    float2 c = (uv - 0.5) * 2.0;
                    // Almond-shaped horizontal envelope following natural eye fissure tightly
                    c.x *= 1.05;
                    c.y *= 1.55;
                    float r2 = dot(c, c);
                    float edgeGuard = smoothstep(1.0, 0.28, r2);

                    // Delicate upward-flowing energy shimmer inside the iris
                    float irisFire = FlameFbm(float2(c.x * 3.0, c.y * 2.8 - t * (_Speed * 0.65)));
                    float shimmer = lerp(0.84, 1.14, irisFire);

                    float outerGlow = exp(-r2 * 4.60) * edgeGuard;
                    float midIris   = exp(-r2 * 10.5) * edgeGuard * shimmer;
                    float coreGlint = exp(-r2 * 24.0) * edgeGuard;

                    half3 col = _TipColor.rgb * (outerGlow * 0.28)
                              + _FlameColor.rgb * (outerGlow * 0.42 + midIris * 0.54)
                              + _CoreColor.rgb * (coreGlint * 0.34);
                    col *= (_Intensity * flicker);
                    col *= IN.color.rgb * IN.color.a;
                    // Hard anti-headlight ceiling: keeps eye energy rich in color and below URP Bloom white-clip
                    col = min(col, half3(0.42, 0.42, 0.42));
                    return half4(col, 1.0);
                }

                // Mode 0: Whisper-Thin Ethereal Energy Filament drifting off outer eye corner
                float h = uv.y; // 0 = outer eye socket base, 1 = dissolving airy tip

                // Graceful curved upward-outward energy drift
                float curlSway = _DriftDir * (h * h * 0.34)
                               + sin(h * 4.6 - t * (_Speed * 1.25) + _PhaseOffset) * (0.08 * h * _Turbulence);
                float xCentered = (uv.x - 0.5) - curlSway;

                // Domain-warped 2-pass FBM producing delicate wisps of light energy
                float2 warpUv = float2(xCentered * 2.8 + 1.3, h * 2.4 - t * (_Speed * 0.72));
                float warp = (FlameFbm(warpUv) - 0.5) * 2.0;
                float2 fbmUv = float2(xCentered * 4.2 + warp * (0.55 * _Turbulence), h * 3.3 - t * (_Speed * 1.08));
                float nPrimary = FlameFbm(fbmUv);
                float nFine = FlameFbm(fbmUv * 1.90 + float2(-warp * 0.35, -t * (_Speed * 0.62)));

                // Narrow, delicate tapered veil that dissolves smoothly into the air
                float rootSoft = smoothstep(0.0, 0.26, h);
                float tipSoft  = pow(saturate(1.0 - h), 1.65);
                float halfWidth = lerp(0.28, 0.08, pow(h, 0.65));

                float lat = (xCentered + warp * (0.12 * _Turbulence * h)) / max(0.045, halfWidth);
                float radialSoft = exp(-lat * lat * 3.40);

                float envelope = radialSoft * rootSoft * tipSoft;
                float vaporLayer = envelope * lerp(0.36, 1.05, nPrimary);
                float filament   = pow(saturate(envelope * (0.50 + 1.02 * nPrimary * nFine)), 1.42);
                float rootEmber  = exp(-lat * lat * 6.4) * smoothstep(0.02, 0.16, h) * smoothstep(0.46, 0.10, h) * lerp(0.55, 1.05, nFine);

                // Quad border safety fade (guarantees zero visible quad rectangle edges anywhere)
                float borderGuard = smoothstep(0.0, 0.16, uv.x) * smoothstep(1.0, 0.84, uv.x)
                                  * smoothstep(0.0, 0.10, uv.y) * smoothstep(1.0, 0.82, uv.y);

                half3 rgb = _TipColor.rgb * (vaporLayer * 0.52)
                          + _FlameColor.rgb * (vaporLayer * 0.46 + filament * 0.80)
                          + _CoreColor.rgb * (rootEmber * 0.30 + filament * smoothstep(0.58, 0.14, h) * 0.22);

                rgb *= (borderGuard * _Intensity * flicker);
                rgb *= IN.color.rgb * IN.color.a;
                // Hard anti-headlight ceiling for wispy filaments
                rgb = min(rgb, half3(0.32, 0.32, 0.32));
                return half4(rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
