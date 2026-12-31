Shader "PlanetDiscover/VFX/SpaceCosmicParticle"
{
    Properties
    {
        _MainTex ("Optional Mask (RGBA)", 2D) = "white" {}
        _NoiseTex ("Optional Ribbon Streak Noise (R/G)", 2D) = "gray" {}
        [HDR] _TintColor ("HDR Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _Mode ("0=Star/Glow  1=PlasmaNeedle  2=PlasmaRibbon  3=BokehRing", Float) = 0.0
        _UseTex ("Multiply MainTex (0=PureSDF 1=Tex 2=NoiseStreak)", Range(0.0, 2.0)) = 0.0
        _NoiseBlend ("Ribbon Noise Blend (0=Procedural)", Range(0.0, 1.0)) = 0.0
        _SpikeStrength ("Star Diffraction Spikes", Range(0.0, 1.5)) = 0.28
        _CoreBoost ("Core HDR Boost", Range(0.5, 6.0)) = 1.85
        _FlowSpeed ("Ribbon Flow Speed", Float) = 3.2
        _Softness ("Edge Falloff Power", Range(0.8, 5.0)) = 2.1
        _DepthFadeDistance ("Soft Particle Fade (m)", Range(0.02, 4.0)) = 0.35
        _SoftClipStrength ("ACES Soft Clip (0=HDR, 1=LDR)", Range(0.0, 1.0)) = 0.45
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
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float4 screenPos   : TEXCOORD1;
                float  eyeDepth    : TEXCOORD2;
                half4  color       : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                half4  _TintColor;
                half   _Mode;
                half   _UseTex;
                half   _NoiseBlend;
                half   _SpikeStrength;
                half   _CoreBoost;
                float  _FlowSpeed;
                half   _Softness;
                float  _DepthFadeDistance;
                half   _SoftClipStrength;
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

            half SampleSoftDepthFade(float4 screenPos, float eyeDepth)
            {
                half fade = 1.0h;
                if (max(_ScaledScreenParams.x, 1.0) > 8.0)
                {
                    float2 screenUV = clamp(screenPos.xy / max(0.0001, screenPos.w), 0.001, 0.999);
                    float rawDepth = SampleSceneDepth(screenUV);
                    if (rawDepth > 0.0 && rawDepth < 1.0)
                    {
                        float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                        fade = (half)saturate((sceneEye - eyeDepth) / max(0.02, _DepthFadeDistance));
                    }
                }
                return fade;
            }

            half3 ApplyAcesSoftClip(half3 hdrColor, half rollOff)
            {
                float3 x = max((float3)hdrColor, 0.0);
                float3 mapped = saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
                return (half3)lerp(x, mapped, saturate((float)rollOff));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float4 posHCS = TransformWorldToHClip(posWS);
                OUT.positionHCS = posHCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.screenPos = ComputeScreenPos(posHCS);
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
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
                    // Mode 2: Sleek aerodynamic ionized plasma ribbon (for ship engine TrailRenderers)
                    float edgeY = saturate(1.0 - smoothstep(0.16, 0.78, abs(p.y)));
                    float edgeX = smoothstep(0.0, 0.03, uv.x) * (1.0 - smoothstep(0.94, 1.0, uv.x));

                    // Counter-scrolling FBM energy filaments along ribbon
                    float f1 = Fbm(float2(uv.x * 3.8 - t * _FlowSpeed, p.y * 1.9 + 2.1));
                    float f2 = Fbm(float2(uv.x * 6.5 - t * (_FlowSpeed * 1.55), -p.y * 2.6 + 5.7));
                    float turb = saturate(f1 * 0.62 + f2 * 0.56);

                    // Optional anisotropic streak noise map when _UseTex > 1.5 or _NoiseBlend > 0
                    float streakWeight = (_UseTex > 1.5h) ? 1.0 : saturate((float)_NoiseBlend);
                    if (streakWeight > 0.001)
                    {
                        float2 nsUv1 = TRANSFORM_TEX(float2(uv.x * 0.85 - t * (_FlowSpeed * 0.38), uv.y * 2.2), _NoiseTex);
                        float2 nsUv2 = TRANSFORM_TEX(float2(uv.x * 1.45 - t * (_FlowSpeed * 0.62), 1.0 - uv.y * 2.8), _NoiseTex);
                        half4 ns1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nsUv1);
                        half4 ns2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nsUv2);
                        float texStreak = saturate((float)(ns1.g * 0.58h + ns2.g * 0.42h) * 0.72 + (float)(ns1.r * 0.5h + ns2.r * 0.5h) * 0.28);
                        turb = lerp(turb, saturate(turb * 0.35 + texStreak * 0.95), streakWeight);
                    }

                    // Tight organic plasma meander along Y
                    float wave = (f1 - 0.5) * 0.11 * (1.0 - abs(p.y));
                    float dy = abs(p.y + wave);

                    float coreLine = exp(-dy * dy * 42.0);
                    float midSheath = pow(max(saturate(1.0 - dy * 1.12), 0.0001), 3.1) * (0.34 + 0.68 * turb);
                    float filDist = (dy - 0.28) * 10.5;
                    float edgeFilament = exp(-filDist * filDist) * f2 * 0.24;

                    coreMask = (half)(coreLine * 0.92);
                    alpha = (half)saturate((coreLine * 0.94 + midSheath * 0.62 + edgeFilament) * edgeY * edgeX);
                    bodyScale = clamp(_CoreBoost * 0.52h, 0.45h, 1.05h);
                    coreScale = clamp(_CoreBoost * 0.68h, 0.65h, 1.32h);
                    coreMixFactor = 0.56h;
                    coreWhiteMix = 0.36h;
                }
                else
                {
                    // Mode 3: Razor-crisp supersonic Mach shockwave ring (thin peak + gentle exponential halo)
                    float r = length(p);
                    float edgeFade = saturate(1.0 - smoothstep(0.82, 0.99, r));
                    float ringDist = abs(r - 0.68);
                    float ringPeak = exp(-ringDist * ringDist * 420.0);
                    float innerDist = (r - 0.56) * 28.0;
                    float innerRing = exp(-innerDist * innerDist) * 0.28;
                    float haloDecay = (r < 0.68) ? 14.0 : 18.0;
                    float ringHalo = exp(-ringDist * haloDecay) * 0.34;
                    float innerMist = exp(-r * r * 9.5) * 0.08;
                    float ang = atan2(p.y, p.x);
                    float swirl = 0.86 + 0.14 * sin(ang * 6.0 - t * 11.0);

                    coreMask = (half)saturate(ringPeak * 1.10);
                    alpha = (half)saturate(((ringPeak + innerRing) * swirl + ringHalo + innerMist) * edgeFade);
                }

                if (_UseTex > 0.01h && _UseTex < 1.5h)
                {
                    half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                    alpha *= tex.a * max(tex.r, max(tex.g, tex.b));
                    rgb *= tex.rgb;
                }

                half finalAlpha = saturate(alpha * IN.color.a * _TintColor.a);
                if (finalAlpha <= 0.002h) discard;
                finalAlpha *= SampleSoftDepthFade(IN.screenPos, IN.eyeDepth);
                if (finalAlpha <= 0.002h) discard;

                // White-hot center shifts smoothly toward HDR white while ACES soft shoulder preserves vivid cosmic hue
                half3 hotCore = lerp(rgb, half3(1.0h, 0.98h, 1.0h), coreWhiteMix) * coreScale;
                half3 outRgb = lerp(rgb * bodyScale, hotCore, saturate(coreMask * coreMixFactor));
                outRgb = ApplyAcesSoftClip(outRgb, _SoftClipStrength);

                return half4(outRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
