Shader "PlanetDiscover/VFX/CosmicLaserBeamHDR"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color (HDR White)", Color) = (5.2, 6.0, 6.8, 1.0)
        [HDR] _GlowColor ("Aura Color (HDR Cyan)", Color) = (0.08, 2.0, 4.4, 1.0)
        [HDR] _CritCoreColor ("Crit Core Color (HDR Solar Gold)", Color) = (6.4, 5.4, 2.4, 1.0)
        [HDR] _CritGlowColor ("Crit Aura Color (HDR Amber)", Color) = (4.2, 1.85, 0.25, 1.0)
        _MainTex ("Beam Core / Arc Art (RGB)", 2D) = "white" {}
        _NoiseTex ("Seamless Plasma Wave (RGB)", 2D) = "white" {}
        _BeamMode ("Beam Layer Mode (0=Core, 1=Sheath, 2=Arc)", Float) = 0.0
        _UseMainTex ("Blend Art Texture (0..1)", Range(0.0, 1.0)) = 0.72
        _CoreSharpness ("Lightsaber Core Sharpness", Range(2.0, 24.0)) = 8.5
        _AuraFalloff ("Outer Aura Falloff", Range(0.8, 6.0)) = 2.0
        _ScrollSpeed ("Plasma Scroll Speed", Float) = 14.0
        _Turbulence ("Plasma Edge Turbulence", Range(0.0, 0.45)) = 0.14
        _InternalArcIntensity ("Internal Lightning Intensity", Range(0.0, 4.0)) = 1.85
        _InternalArcFreq ("Internal Lightning Frequency", Float) = 9.0
        _CritBlend ("Critical Surge Blend", Range(0.0, 1.0)) = 0.0
        _ChargePulse ("Ignition Pulse Boost", Range(0.0, 1.5)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardUnlitHDR"
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                half4  color       : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _GlowColor;
                float4 _CritCoreColor;
                float4 _CritGlowColor;
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                float  _BeamMode;
                float  _UseMainTex;
                float  _CoreSharpness;
                float  _AuraFalloff;
                float  _ScrollSpeed;
                float  _Turbulence;
                float  _InternalArcIntensity;
                float  _InternalArcFreq;
                float  _CritBlend;
                float  _ChargePulse;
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
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm2D(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    v += amp * Noise2D(p);
                    p *= 2.07;
                    amp *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _ScrollSpeed;
                float centeredY = (IN.uv.y - 0.5) * 2.0;
                float3 coreCol = lerp(_CoreColor.rgb, _CritCoreColor.rgb, saturate(_CritBlend));
                float3 glowCol = lerp(_GlowColor.rgb, _CritGlowColor.rgb, saturate(_CritBlend));

                // Fluxo de plasma correndo em alta velocidade da boca (uv.x = 0) até o alvo (uv.x = 1)
                float2 flowUV = float2(IN.uv.x * 5.0 - t, centeredY * 2.0);
                float plasmaNoise = Fbm2D(flowUV) * 2.0 - 1.0;

                float2 noiseUV = TRANSFORM_TEX(float2(IN.uv.x * 2.4 - t * 0.22, IN.uv.y), _NoiseTex);
                float3 plasmaTex = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV).rgb;
                float texLum = max(plasmaTex.r, max(plasmaTex.g, plasmaTex.b));

                float2 mainUV = TRANSFORM_TEX(float2(IN.uv.x * 1.8 - t * 0.34, IN.uv.y), _MainTex);
                float3 mainArt = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, mainUV).rgb;
                float artLum = max(mainArt.r, max(mainArt.g, mainArt.b));

                // Suavização nas pontas para evitar corte seco no bocal ou impacto
                float capFade = smoothstep(0.0, 0.025, IN.uv.x) * smoothstep(1.0, 0.965, IN.uv.x);

                float3 hdrRgb = float3(0.0, 0.0, 0.0);

                if (_BeamMode > 1.5)
                {
                    // MODO 2 — FILAMENTO DE RAIO ELÉTRICO (Art + núcleo voltaico estalado 36 Hz)
                    float flicker = 0.78 + 0.35 * Hash21(float2(floor(_Time.y * 36.0), floor(IN.uv.x * 8.0)));
                    float radial = pow(saturate(1.0 - abs(centeredY)), 3.2);
                    float artMix = lerp(radial, max(radial * 0.55, artLum * 1.35), _UseMainTex);
                    float whiteCore = pow(saturate(artMix), 2.8);
                    hdrRgb = (whiteCore * coreCol * 1.15 + artMix * glowCol * 1.45) * flicker;
                }
                else if (_BeamMode > 0.5)
                {
                    // MODO 1 — BAINHA DE PLASMA VOLUMÉTRICA (Ondas turbulentas correndo sobre o sabre de luz)
                    float2 sheathUV1 = float2(IN.uv.x * 3.2 - t * 0.30, saturate(IN.uv.y + plasmaNoise * 0.08));
                    float2 sheathUV2 = float2(IN.uv.x * 5.0 - t * 0.52, saturate(1.0 - IN.uv.y + plasmaNoise * 0.06));
                    float3 waveA = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, sheathUV1).rgb;
                    float3 waveB = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, sheathUV2).rgb;
                    float edgeMask = pow(saturate(1.0 - abs(centeredY)), 1.35);
                    float sheathEnergy = max(max(waveA.g, waveA.b), max(waveB.g, waveB.b));
                    float combined = lerp(edgeMask * (0.45 + 0.55 * saturate(plasmaNoise * 0.5 + 0.5)), sheathEnergy * edgeMask * 1.55, _UseMainTex);
                    hdrRgb = combined * (glowCol * 0.85 + coreCol * 0.16);
                }
                else
                {
                    // MODO 0 — NÚCLEO SABRE DE LUZ HDR + ARCO ELÉTRICO INTERNO
                    float warpedDist = saturate(abs(centeredY + plasmaNoise * _Turbulence));
                    float coreMask = pow(saturate(1.0 - warpedDist), _CoreSharpness);
                    float auraMask = pow(saturate(1.0 - warpedDist), _AuraFalloff) * (0.72 + 0.35 * texLum);

                    // Filamento elétrico interno serpenteando por dentro do feixe em 24 Hz
                    float arcWave = (Noise2D(float2(IN.uv.x * _InternalArcFreq - t * 1.65, floor(_Time.y * 24.0))) - 0.5) * 0.72;
                    float internalArc = exp(-abs(centeredY - arcWave) * 20.0) * _InternalArcIntensity;

                    float3 procBeam = (coreMask * coreCol)
                                    + (auraMask * glowCol)
                                    + (internalArc * (coreCol * 0.72 + glowCol));

                    // Enriquecimento com a textura real de sabre de luz do pacote gráfico
                    float3 artBoost = (mainArt * (glowCol * 0.65 + coreCol * 0.28)) * saturate(1.0 - abs(centeredY) * 0.85);
                    hdrRgb = lerp(procBeam, procBeam * 0.78 + artBoost * 1.15, _UseMainTex * 0.65);
                }

                // Pulso de ignição do Estágio 2 + multiplicação pelo Vertex Color (RGB + Alpha) em Blend One One
                hdrRgb *= (1.0 + _ChargePulse * 0.55) * capFade * IN.color.rgb * IN.color.a;

                return half4(hdrRgb, 1.0);
            }
            ENDHLSL
        }
    }
}
