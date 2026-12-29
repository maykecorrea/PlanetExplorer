Shader "PlanetDiscover/VFX/CosmicLaserBeamHDR"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color (HDR White-Cyan)", Color) = (6.2, 7.0, 8.2, 1.0)
        [HDR] _GlowColor ("Inner Plasma Color (HDR Cyan)", Color) = (0.10, 2.05, 4.40, 1.0)
        [HDR] _OuterColor ("Outer Corona Color (HDR Sapphire-Violet)", Color) = (0.34, 0.16, 1.85, 1.0)
        [HDR] _CritCoreColor ("Crit Core Color (HDR Solar White)", Color) = (7.4, 6.2, 3.0, 1.0)
        [HDR] _CritGlowColor ("Crit Plasma Color (HDR Molten Gold)", Color) = (4.8, 1.95, 0.22, 1.0)
        [HDR] _CritOuterColor ("Crit Corona Color (HDR Deep Crimson)", Color) = (2.6, 0.32, 0.18, 1.0)
        _MainTex ("Beam Core / Arc Art (RGBA Dark-Field)", 2D) = "black" {}
        _NoiseTex ("Seamless Plasma Stream (RGBA Dark-Field)", 2D) = "black" {}
        _BeamMode ("Beam Layer Mode (0=Core, 1=Sheath, 2=Arc, 3=Bridge)", Float) = 0.0
        _BeamLengthMeters ("Beam World Length (Meters)", Float) = 120.0
        _UseMainTex ("Blend Art Texture (0..1)", Range(0.0, 1.0)) = 0.85
        _CoreSharpness ("Core Filament Sharpness", Range(4.0, 32.0)) = 16.0
        _AuraFalloff ("Outer Corona Falloff", Range(0.8, 6.0)) = 2.6
        _ScrollSpeed ("Plasma Scroll Speed (m/s)", Float) = 42.0
        _Turbulence ("Plasma Edge Turbulence", Range(0.0, 0.50)) = 0.22
        _InternalArcIntensity ("Internal Lightning Intensity", Range(0.0, 5.0)) = 2.85
        _InternalArcFreq ("Internal Lightning Frequency", Float) = 0.42
        _CritBlend ("Critical Surge Blend", Range(0.0, 1.0)) = 0.0
        _ChargePulse ("Ignition Pulse Boost", Range(0.0, 1.8)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+22"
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
                float4 _OuterColor;
                float4 _CritCoreColor;
                float4 _CritGlowColor;
                float4 _CritOuterColor;
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                float  _BeamMode;
                float  _BeamLengthMeters;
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
                    p *= 2.09;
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
                float crit = saturate(_CritBlend);
                float3 coreCol = lerp(_CoreColor.rgb, _CritCoreColor.rgb, crit);
                float3 glowCol = lerp(_GlowColor.rgb, _CritGlowColor.rgb, crit);
                float3 outerCol = lerp(_OuterColor.rgb, _CritOuterColor.rgb, crit);

                float lenM = max(_BeamLengthMeters, 6.0);
                // UV em metros reais: garante detalhe cinematográfico nítido de 2m até 420m (zero borrão esticado!)
                float worldX = IN.uv.x * lenM;
                float t = _Time.y;
                float scroll = t * _ScrollSpeed;
                float centeredY = (IN.uv.y - 0.5) * 2.0;
                float absY = abs(centeredY);

                // Suavização precisa nas pontas (saída nítida no anel magnético + entrada quente no ápice)
                float capFade = smoothstep(0.0, 0.012, IN.uv.x) * (1.0 - smoothstep(0.975, 1.0, IN.uv.x));
                float edgeV = (1.0 - smoothstep(0.72, 1.0, absY));

                // Pulso Mach / contas de compressão viajando do bocal até o foco em alta velocidade
                float beadPhaseA = frac(worldX * 0.036 - t * 4.8);
                float beadA = exp(-pow((beadPhaseA - 0.5) * 7.5, 2.0));
                float beadPhaseB = frac(worldX * 0.068 - t * 7.6 + 0.41);
                float beadB = exp(-pow((beadPhaseB - 0.5) * 8.5, 2.0)) * 0.65;
                float surgeBead = 1.0 + (beadA * 0.95 + beadB * 0.55);

                // Aquecimento extra na boca do canhão e no ponto de convergência
                float muzzleHeat = exp(-worldX * 0.16) * 0.75;
                float apexHeat = exp(-(1.0 - IN.uv.x) * lenM * 0.10) * 0.65;

                float3 hdrRgb = float3(0.0, 0.0, 0.0);

                if (_BeamMode > 2.5)
                {
                    // MODO 3 — ARCO TESLA ENTRE OS DOIS CANHÕES (fino, volátil, alta voltagem 42 Hz)
                    float flicker = 0.65 + 0.65 * Hash21(float2(floor(t * 42.0), floor(IN.uv.x * 10.0)));
                    float2 bUV = float2(IN.uv.x * 1.4 - t * 6.5, IN.uv.y);
                    float3 boltArt = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, bUV).rgb;
                    float artLum = max(boltArt.r, max(boltArt.g, boltArt.b));
                    float pinCore = pow(saturate(1.0 - absY), 6.0);
                    float wisp = max(pinCore * 0.55, artLum * 1.85) * edgeV;
                    hdrRgb = (pow(saturate(wisp), 2.2) * coreCol * 1.25 + wisp * glowCol * 1.35 + pow(wisp, 0.75) * outerCol * 0.55) * flicker;
                    capFade = smoothstep(0.0, 0.04, IN.uv.x) * (1.0 - smoothstep(0.96, 1.0, IN.uv.x));
                }
                else if (_BeamMode > 1.5)
                {
                    // MODO 2 — FILAMENTOS DE RAIO FRACTAL (38 Hz estalado, dark-field zero neblina cinza)
                    float tileX = worldX / 16.0;
                    float flicker = 0.62 + 0.68 * Hash21(float2(floor(t * 38.0), floor(tileX * 2.5)));
                    float2 uvA = float2(tileX - t * 2.8, IN.uv.y);
                    float2 uvB = float2(tileX * 1.65 - t * 4.4, 1.0 - IN.uv.y);
                    float3 artA = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvA).rgb;
                    float3 artB = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvB).rgb;
                    float artLum = max(max(artA.r, max(artA.g, artA.b)), max(artB.r, max(artB.g, artB.b)) * 0.75);
                    float thinCore = pow(saturate(1.0 - absY), 10.0) * 0.35;
                    float signal = lerp(thinCore, max(thinCore, artLum * 1.55), _UseMainTex) * edgeV;
                    float hot = pow(saturate(signal), 2.4);
                    hdrRgb = (hot * coreCol * 1.35 + signal * glowCol * 1.20 + pow(saturate(signal), 0.7) * outerCol * 0.65) * flicker * (0.9 + beadA * 0.65);
                }
                else if (_BeamMode > 0.5)
                {
                    // MODO 1 — BAINHA DE PLASMA TURBULENTO (Ciano -> Safira -> Violeta profundo)
                    float plasmaTile = worldX / 13.0;
                    float turbN = Fbm2D(float2(worldX * 0.18 - scroll * 0.12, centeredY * 2.2)) * 2.0 - 1.0;
                    float2 uv1 = float2(plasmaTile - scroll * 0.11, saturate(IN.uv.y + turbN * 0.08));
                    float2 uv2 = float2(plasmaTile * 1.75 - scroll * 0.19, saturate(1.0 - IN.uv.y - turbN * 0.06));
                    float3 p1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1).rgb;
                    float3 p2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv2).rgb;
                    float pLum = saturate(max(max(p1.r, max(p1.g, p1.b)), max(p2.r, max(p2.g, p2.b)) * 0.85) * 1.35);

                    float bodyMask = pow(saturate(1.0 - absY), 1.65) * edgeV;
                    float outerMask = pow(saturate(1.0 - absY), 0.95) * (1.0 - pow(saturate(1.0 - absY), 2.4)) * edgeV;
                    float combined = lerp(bodyMask * saturate(0.55 + turbN * 0.45), pLum * bodyMask * 1.65, _UseMainTex);

                    hdrRgb = (combined * glowCol * 0.72)
                           + (outerMask * (0.45 + 0.85 * pLum) * outerCol * 0.95)
                           + (pow(saturate(combined), 2.6) * coreCol * 0.34);
                    hdrRgb *= surgeBead;
                }
                else
                {
                    // MODO 0 — NÚCLEO SABRE DE LUZ HIPER-NÍTIDO + VEIO ELÉTRICO INTERNO
                    float coreTile = worldX / 11.0;
                    float turbN = Fbm2D(float2(worldX * 0.24 - scroll * 0.16, centeredY * 2.8)) * 2.0 - 1.0;
                    float warpedDist = saturate(abs(centeredY + turbN * _Turbulence * 0.45));

                    float corePin = pow(saturate(1.0 - warpedDist), _CoreSharpness);
                    float innerAura = pow(saturate(1.0 - warpedDist), _AuraFalloff);
                    float outerHalo = pow(saturate(1.0 - absY), 1.25) * edgeV;

                    // Duas camadas de textura dark-field em contra-velocidade (zero haze branco!)
                    float2 cUV = float2(coreTile - scroll * 0.14, IN.uv.y);
                    float3 cArt = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, cUV).rgb;
                    float cLum = max(cArt.r, max(cArt.g, cArt.b));

                    float2 nUV = float2(coreTile * 1.4 - scroll * 0.22, saturate(IN.uv.y + turbN * 0.05));
                    float3 nArt = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUV).rgb;
                    float nLum = max(nArt.r, max(nArt.g, nArt.b));

                    // Dois filamentos elétricos internos serpenteando em 28 Hz dentro do núcleo
                    float stepT = floor(t * 28.0);
                    float w1 = (Noise2D(float2(worldX * _InternalArcFreq - t * 18.0, stepT * 0.31)) - 0.5) * 0.68;
                    float w2 = (Noise2D(float2(worldX * _InternalArcFreq * 1.6 - t * 24.0, stepT * 0.57 + 7.1)) - 0.5) * 0.85;
                    float internalArc = (exp(-abs(centeredY - w1) * 28.0) + exp(-abs(centeredY - w2) * 34.0) * 0.72) * _InternalArcIntensity;

                    float3 procBeam = (corePin * coreCol * surgeBead)
                                    + (innerAura * glowCol * (0.58 + 0.65 * nLum))
                                    + (outerHalo * outerCol * (0.28 + 0.55 * nLum))
                                    + (internalArc * (coreCol * 0.68 + glowCol * 0.52));

                    float3 artMix = (cArt * (coreCol * 0.42 + glowCol * 0.92)) * edgeV;
                    hdrRgb = lerp(procBeam, procBeam * 0.76 + artMix * (0.95 + beadA * 0.45), _UseMainTex * 0.68);
                }

                float boost = (1.0 + _ChargePulse * 0.65 + muzzleHeat + apexHeat);
                hdrRgb *= boost * capFade * IN.color.rgb * IN.color.a;
                return half4(hdrRgb, 1.0);
            }
            ENDHLSL
        }
    }
}
