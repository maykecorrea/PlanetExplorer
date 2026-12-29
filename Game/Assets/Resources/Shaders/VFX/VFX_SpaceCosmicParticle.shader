Shader "PlanetDiscover/VFX/SpaceCosmicParticle"
{
    Properties
    {
        _MainTex ("Optional Mask (RGBA)", 2D) = "white" {}
        [HDR] _TintColor ("HDR Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _Mode ("0=Star/Glow  1=PlasmaNeedle  2=PlasmaRibbon  3=BokehRing", Float) = 0.0
        _UseTex ("Multiply MainTex (0=PureSDF 1=Tex)", Range(0.0, 1.0)) = 0.0
        _SpikeStrength ("Star Diffraction Spikes", Range(0.0, 1.5)) = 0.28
        _CoreBoost ("Core HDR Boost", Range(0.5, 6.0)) = 1.85
        _FlowSpeed ("Ribbon Flow Speed", Float) = 3.2
        _Softness ("Edge Falloff Power", Range(0.8, 5.0)) = 2.1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "VFX_SpaceCosmicParticle"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _TintColor;
                half _Mode;
                half _UseTex;
                half _SpikeStrength;
                half _CoreBoost;
                float _FlowSpeed;
                half _Softness;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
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
                v += Noise2D(p) * 0.58;
                v += Noise2D(p * 2.07 + float2(13.1, 7.7)) * 0.28;
                v += Noise2D(p * 4.13 - float2(5.4, 11.2)) * 0.14;
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float2 p = uv * 2.0 - 1.0; // -1..+1
                float t = _Time.y;

                half3 rgb = IN.color.rgb * _TintColor.rgb;
                half alpha = 0.0h;
                half coreMask = 0.0h;
                half bodyScale = _CoreBoost * 0.78h;
                half coreScale = _CoreBoost;
                half coreMixFactor = 0.72h;
                half coreWhiteMix = 1.0h;

                if (_Mode < 0.5h)
                {
                    // Mode 0: Crisp round cosmic star / soft bokeh glow (ZERO square edges ever)
                    float r = length(p);
                    float edgeFade = saturate(1.0 - smoothstep(0.62, 0.96, r));
                    float core = exp(-r * r * 14.0);
                    float halo = pow(max(saturate(1.0 - r), 0.0001), _Softness * 1.15) * 0.62;

                    // Subtle 4-point optical diffraction flare
                    float spikeX = exp(-abs(p.y) * 26.0) * exp(-abs(p.x) * 3.8);
                    float spikeY = exp(-abs(p.x) * 26.0) * exp(-abs(p.y) * 3.8);
                    float spikes = (spikeX + spikeY) * _SpikeStrength * edgeFade;

                    coreMask = (half)core;
                    alpha = (half)saturate((core + halo + spikes) * edgeFade);
                }
                else if (_Mode < 1.5h)
                {
                    // Mode 1: Ionized thruster plasma needle / warp streak (silky elliptical taper)
                    float edgeCircle = saturate(1.0 - smoothstep(0.55, 0.98, max(abs(p.x), abs(p.y))));
                    float lengthEnvelope = pow(max(saturate(1.0 - p.x * p.x), 0.0001), 1.35);
                    float widthTight = lerp(22.0, 9.5, lengthEnvelope);
                    float core = exp(-p.y * p.y * widthTight) * exp(-p.x * p.x * 2.6);
                    float outerGlow = exp(-p.y * p.y * 5.2) * lengthEnvelope * 0.45;
                    float shimmer = 0.84 + 0.16 * sin(p.x * 16.0 - t * 28.0);
                    float wisp = 0.78 + 0.22 * Noise2D(float2(uv.x * 5.0 - t * 4.5, uv.y * 4.0));

                    coreMask = (half)core;
                    alpha = (half)saturate((core + outerGlow) * shimmer * wisp * edgeCircle);
                }
                else if (_Mode < 2.5h)
                {
                    // Mode 2: Flowing Dual-Core Cosmic Plasma Ribbon (for ship engine TrailRenderers)
                    float edgeY = saturate(1.0 - smoothstep(0.28, 0.94, abs(p.y)));
                    float edgeX = smoothstep(0.0, 0.03, uv.x) * (1.0 - smoothstep(0.96, 1.0, uv.x));

                    // Counter-scrolling FBM energy filaments along ribbon
                    float f1 = Fbm(float2(uv.x * 3.8 - t * _FlowSpeed, p.y * 1.9 + 2.1));
                    float f2 = Fbm(float2(uv.x * 6.5 - t * (_FlowSpeed * 1.55), -p.y * 2.6 + 5.7));
                    float turb = saturate(f1 * 0.62 + f2 * 0.56);

                    // Slight organic plasma meander along Y
                    float wave = (f1 - 0.5) * 0.16 * (1.0 - abs(p.y));
                    float dy = abs(p.y + wave);

                    float coreLine = exp(-dy * dy * 28.0);
                    float midSheath = pow(max(saturate(1.0 - dy), 0.0001), 2.55) * (0.38 + 0.66 * turb);
                    float edgeFilament = exp(-pow((dy - 0.36) * 7.5, 2.0)) * f2 * 0.26;

                    coreMask = (half)(coreLine * 0.88);
                    alpha = (half)saturate((coreLine * 0.90 + midSheath * 0.68 + edgeFilament) * edgeY * edgeX);
                    bodyScale = clamp(_CoreBoost * 0.52h, 0.45h, 1.05h);
                    coreScale = clamp(_CoreBoost * 0.65h, 0.65h, 1.28h);
                    coreMixFactor = 0.52h;
                    coreWhiteMix = 0.34h;
                }
                else
                {
                    // Mode 3: Soft Cosmic Shockwave / Mach Halo Ring
                    float r = length(p);
                    float edgeFade = saturate(1.0 - smoothstep(0.75, 0.99, r));
                    float ring = exp(-pow((r - 0.66) * 7.5, 2.0));
                    float innerHaze = exp(-r * r * 5.0) * 0.25;
                    float ang = atan2(p.y, p.x);
                    float swirl = 0.78 + 0.22 * sin(ang * 6.0 - t * 9.0);

                    coreMask = (half)(ring * 0.75);
                    alpha = (half)saturate((ring * swirl + innerHaze) * edgeFade);
                }

                if (_UseTex > 0.01h)
                {
                    half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                    alpha *= tex.a * max(tex.r, max(tex.g, tex.b));
                    rgb *= tex.rgb;
                }

                half finalAlpha = saturate(alpha * IN.color.a * _TintColor.a);
                // White-hot center shifts smoothly toward HDR white while outer aura preserves cosmic hue
                half3 hotCore = lerp(rgb, half3(1.0h, 0.98h, 1.0h), coreWhiteMix) * coreScale;
                half3 outRgb = lerp(rgb * bodyScale, hotCore, saturate(coreMask * coreMixFactor));

                return half4(outRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
