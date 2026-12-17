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

                // Mode 1: Clean Living Molten-Light Cornea Glow (fills full eye cleanly without harsh pill core)
                if (_Mode >= 0.5)
                {
                    float2 c = (uv - 0.5) * 2.0;
                    // Almond-shaped horizontal envelope following natural eye fissure
                    c.x *= 0.88;
                    c.y *= 1.32;
                    float r2 = dot(c, c);
                    float edgeGuard = smoothstep(1.0, 0.18, r2);

                    // Subtle upward-flowing liquid fire ripple inside the iris
                    float irisFire = FlameFbm(float2(c.x * 2.8, c.y * 2.6 - t * (_Speed * 0.72)));
                    float shimmer = lerp(0.82, 1.18, irisFire);

                    float outerGlow = exp(-r2 * 2.95) * edgeGuard;
                    float midIris   = exp(-r2 * 7.60) * edgeGuard * shimmer;
                    float coreGlint = exp(-r2 * 18.5) * edgeGuard;

                    half3 col = _TipColor.rgb * (outerGlow * 0.48)
                              + _FlameColor.rgb * (outerGlow * 0.62 + midIris * 0.78)
                              + _CoreColor.rgb * (coreGlint * 0.52);
                    col *= (_Intensity * flicker);
                    col *= IN.color.rgb * IN.color.a;
                    return half4(col, 1.0);
                }

                // Mode 0: Ultra-Realistic Silky Ethereal Fire Wisp (continuous soft flame veil + gossamer filaments)
                float h = uv.y; // 0 = outer eye socket base, 1 = dissolving ethereal tip

                // Graceful curved heat-stream drift
                float curlSway = _DriftDir * (h * h * 0.30)
                               + sin(h * 4.2 - t * (_Speed * 1.35) + _PhaseOffset) * (0.075 * h * _Turbulence);
                float xCentered = (uv.x - 0.5) - curlSway;

                // Domain-warped 2-pass FBM producing soft curling tongues of ethereal fire
                float2 warpUv = float2(xCentered * 2.6 + 1.3, h * 2.2 - t * (_Speed * 0.78));
                float warp = (FlameFbm(warpUv) - 0.5) * 2.0;
                float2 fbmUv = float2(xCentered * 3.8 + warp * (0.58 * _Turbulence), h * 3.1 - t * (_Speed * 1.15));
                float nPrimary = FlameFbm(fbmUv);
                float nFine = FlameFbm(fbmUv * 1.85 + float2(-warp * 0.35, -t * (_Speed * 0.65)));

                // Soft, wide feathered envelope: blooms cleanly out of eye corner and dissolves into fine vapor
                float rootSoft = smoothstep(0.0, 0.24, h);
                float tipSoft  = pow(saturate(1.0 - h), 1.48);
                float halfWidth = lerp(0.40, 0.12, pow(h, 0.60));

                float lat = (xCentered + warp * (0.14 * _Turbulence * h)) / max(0.055, halfWidth);
                float radialSoft = exp(-lat * lat * 2.75);

                // Smooth volumetric vapor + delicate filament ribbons (ZERO harsh cartoon threshold cut!)
                float envelope = radialSoft * rootSoft * tipSoft;
                float vaporLayer = envelope * lerp(0.46, 1.28, nPrimary);
                float filament   = pow(saturate(envelope * (0.58 + 1.18 * nPrimary * nFine)), 1.32);
                float rootEmber  = exp(-lat * lat * 5.2) * smoothstep(0.02, 0.16, h) * smoothstep(0.50, 0.10, h) * lerp(0.60, 1.18, nFine);

                // Quad border safety fade (guarantees zero visible quad rectangle edges anywhere)
                float borderGuard = smoothstep(0.0, 0.14, uv.x) * smoothstep(1.0, 0.86, uv.x)
                                  * smoothstep(0.0, 0.08, uv.y) * smoothstep(1.0, 0.84, uv.y);

                half3 rgb = _TipColor.rgb * (vaporLayer * 0.76)
                          + _FlameColor.rgb * (vaporLayer * 0.66 + filament * 1.12)
                          + _CoreColor.rgb * (rootEmber * 0.50 + filament * smoothstep(0.62, 0.14, h) * 0.36);

                rgb *= (borderGuard * _Intensity * flicker);
                rgb *= IN.color.rgb * IN.color.a;
                return half4(rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
