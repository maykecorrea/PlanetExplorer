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
        _BeamPattern ("Beam Style Pattern (0-6)", Float) = 0.0
        _SegmentFreq ("Pulse Segment Frequency (cycles/m)", Float) = 0.0
        _HelixFreq ("Helix Twist Frequency (cycles/m)", Float) = 0.0
        _PulseSpeed ("Pattern Pulse Speed", Float) = 4.8
        _MissTipFade ("Miss Tip Taper Factor (0=Hit, 1=OpenSpaceFade)", Float) = 0.0
        _DepthIntersectWidth ("Hull Intersection Flare Width (m)", Range(0.05, 8.0)) = 1.85
        _DepthIntersectFlare ("Hull Intersection Flare HDR", Range(0.0, 4.0)) = 1.35
        _VolumetricSoftness ("Grazing Fresnel Softness", Range(0.2, 4.0)) = 1.15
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
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float4 screenPos   : TEXCOORD1;
                float  eyeDepth    : TEXCOORD2;
                float  geomGrazing : TEXCOORD3;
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
                float  _BeamPattern;
                float  _SegmentFreq;
                float  _HelixFreq;
                float  _PulseSpeed;
                float  _MissTipFade;
                float  _DepthIntersectWidth;
                float  _DepthIntersectFlare;
                float  _VolumetricSoftness;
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
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float4 posHCS = TransformWorldToHClip(posWS);
                OUT.positionHCS = posHCS;
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(posHCS);
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                if (dot(IN.normalOS, IN.normalOS) > 0.01)
                {
                    float3 nWS = normalize(TransformObjectToWorldNormal(IN.normalOS) + float3(0.0, 1e-5, 0.0));
                    float3 vWS = GetWorldSpaceNormalizeViewDir(posWS);
                    OUT.geomGrazing = saturate(abs(dot(nWS, vWS)));
                }
                else
                {
                    OUT.geomGrazing = 1.0;
                }
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float crit = saturate(_CritBlend);
                float3 coreCol = lerp(_CoreColor.rgb, _CritCoreColor.rgb, crit);
                float3 glowCol = lerp(_GlowColor.rgb, _CritGlowColor.rgb, crit);
                float3 outerCol = lerp(_OuterColor.rgb, _CritOuterColor.rgb, crit);

                float lenM = max(_BeamLengthMeters, 4.0);
                // UV em metros reais: garante detalhe nitido de 4m ate 2400m sem borrão esticado
                float uMeters = IN.uv.x * lenM;
                float t = _Time.y;
                float scrollSpeed = _ScrollSpeed;
                float scroll = t * scrollSpeed;
                float pulseSpd = _PulseSpeed;
                float uCross = (IN.uv.y - 0.5) * 2.0;
                float absCross = abs(uCross);

                float sharp = max(_CoreSharpness, 1.0);
                float auraFalloff = max(_AuraFalloff, 0.25);
                float turb = max(_Turbulence, 0.0);
                float internalArcInt = max(_InternalArcIntensity, 0.0);
                float internalArcFreq = max(_InternalArcFreq, 0.05);

                int pattern = (int)round(_BeamPattern);

                // Suavizacao calibrada em metros reais para comportamento limpo de 4m ate 2400m
                float muzzleCapWidth = clamp(0.35 / lenM, 0.0001, 0.012);
                float endCapWidth = clamp(2.5 / lenM, 0.0002, 0.025);
                float capFade = smoothstep(0.0, muzzleCapWidth, IN.uv.x)
                              * (1.0 - smoothstep(1.0 - endCapWidth, 1.0, IN.uv.x));
                // Atenuacao suave da ponta distante no espaco aberto (sem cortar feixes proximos < 0.68)
                float missFade = (_MissTipFade > 0.01)
                    ? lerp(1.0, 1.0 - smoothstep(0.68, 1.0, IN.uv.x), saturate(_MissTipFade))
                    : 1.0;
                float beamFade = capFade * missFade;
                float edgeMask = 1.0 - smoothstep(0.72, 1.0, absCross);

                // Pulso Mach / contas de compressao viajando ao longo do feixe
                float pulseDir = scrollSpeed < -0.001 ? -1.0 : 1.0;
                float effPulseSpd = abs(pulseSpd) > 0.001 ? pulseSpd : (4.8 * pulseDir);
                float beadPhaseA = frac(uMeters * 0.036 - t * effPulseSpd);
                float beadA = exp(-pow(max(abs(beadPhaseA - 0.5) * 7.5, 0.0001), 2.0));
                float beadPhaseB = frac(uMeters * 0.068 - t * (effPulseSpd * 1.583333) + 0.41);
                float beadB = exp(-pow(max(abs(beadPhaseB - 0.5) * 8.5, 0.0001), 2.0)) * 0.65;
                float surgeBead = 1.0 + (beadA * 0.95 + beadB * 0.55);

                // Aquecimento extra na boca do canhao e no ponto de convergencia (apenas quando ha impacto)
                float muzzleHeat = exp(-uMeters * 0.16) * 0.75;
                float apexHeat = exp(-(1.0 - IN.uv.x) * lenM * 0.10) * 0.65 * (1.0 - saturate(_MissTipFade));

                // Sinais compartilhados por padrao (calculados sob demanda para manter Pattern 0 leve)
                float packetEnv = 1.0;
                float pktHead = 0.0;
                float pktTail = 1.0;
                float flameRibs = 0.0;
                float ribbon1 = 0.0;
                float ribbon2 = 0.0;
                float y1 = 0.0;
                float y2 = 0.0;
                float front1 = 1.0;
                float front2 = 1.0;
                float chevron = 0.0;
                float chevron2 = 0.0;
                float pockets = 0.5;
                float moltenSwell = 1.0;
                float lateralFork = 0.0;
                float stormWave = 0.0;
                float3 stormPrimary = glowCol;
                float3 stormSecondary = outerCol;

                if (pattern == 1)
                {
                    float sFreq = max(_SegmentFreq, 0.14);
                    float pktCoord = uMeters * sFreq - t * pulseSpd;
                    float pktPhase = frac(pktCoord);
                    pktHead = exp(-pow(max(abs(pktPhase - 0.74) * 5.2, 0.0001), 2.0));
                    pktTail = smoothstep(0.06, 0.74, pktPhase) * (1.0 - smoothstep(0.74, 0.96, pktPhase));
                    float subPhase = frac(pktCoord * 2.0 + 0.35);
                    float subStreak = exp(-pow(max(abs(subPhase - 0.68) * 6.4, 0.0001), 2.0)) * 0.42;
                    packetEnv = saturate(pktHead * 1.15 + pktTail * 0.65 + subStreak);
                }
                else if (pattern == 2)
                {
                    float flareSpd = abs(scrollSpeed) > 0.001 ? scrollSpeed : 48.0;
                    float flareScroll = t * flareSpd;
                    float ribNoise = Fbm2D(float2(uMeters * 0.24 - flareScroll * 0.18, uCross * 3.2));
                    float ribPhaseA = frac(uMeters * 0.0541 - flareScroll * 0.035 + absCross * 0.445 + ribNoise * 0.509) * 6.2831853;
                    float ribPhaseB = frac(uMeters * 0.0987 - flareScroll * 0.0557 - absCross * 0.541 - ribNoise * 0.414) * 6.2831853;
                    flameRibs = pow(max(0.5 + 0.5 * sin(ribPhaseA), 0.0001), 2.2) * 0.75
                              + pow(max(0.5 + 0.5 * cos(ribPhaseB), 0.0001), 2.6) * 0.50;
                }
                else if (pattern == 3)
                {
                    float hFreq = max(_HelixFreq, 0.18);
                    float uHelix = frac(uMeters * hFreq - scroll * 0.066845) * 6.2831853;
                    float ribbonAmp = 0.56;
                    y1 = sin(uHelix) * ribbonAmp;
                    y2 = cos(uHelix) * ribbonAmp;
                    front1 = 0.62 + 0.38 * cos(uHelix);
                    front2 = 0.62 + 0.38 * sin(uHelix);
                    ribbon1 = exp(-abs(uCross - y1) * 13.0) * front1;
                    ribbon2 = exp(-abs(uCross - y2) * 13.0) * front2;
                }
                else if (pattern == 4)
                {
                    float chevCoord = frac(uMeters * 0.14 + absCross * 1.15 - scroll * 0.16);
                    chevron = exp(-pow(max(abs(chevCoord - 0.5) * 9.5, 0.0001), 2.0));
                    float chevCoord2 = frac(uMeters * 0.28 + absCross * 1.45 - scroll * 0.24 + 0.37);
                    chevron2 = exp(-pow(max(abs(chevCoord2 - 0.5) * 11.0, 0.0001), 2.0)) * 0.55;
                }
                else if (pattern == 5)
                {
                    float swellFreq = _SegmentFreq > 0.001 ? _SegmentFreq : 0.06;
                    float swellPhase = frac(uMeters * swellFreq - t * pulseSpd * 0.10345) * 6.2831853;
                    moltenSwell = 0.74 + 0.48 * (0.5 + 0.5 * sin(swellPhase));
                    float coarseN = Fbm2D(float2(uMeters * 0.11 - scroll * 0.09, uCross * 1.45));
                    float fineN = Fbm2D(float2(uMeters * 0.29 - scroll * 0.19 + 4.3, uCross * 3.1 - coarseN * 1.2));
                    pockets = smoothstep(0.34, 0.78, coarseN * 0.68 + fineN * 0.48);
                }
                else if (pattern == 6)
                {
                    float boltStep = floor(t * 44.0);
                    float strikeCell = floor(uMeters * 0.38 - t * 8.5);
                    float strikeRnd = Hash21(float2(strikeCell, boltStep * 0.19));
                    float forkZig = (Noise2D(float2(absCross * 7.5 + boltStep * 0.37, strikeCell * 1.9)) - 0.5) * 0.35;
                    float spikeWave = abs(frac(uMeters * 0.38 - t * 8.5) - 0.5 + forkZig);
                    lateralFork = step(0.36, strikeRnd) * exp(-spikeWave * 14.0) * smoothstep(0.04, 0.24, absCross) * edgeMask;
                    stormWave = (Noise2D(float2(uMeters * 0.52 - t * 22.0, boltStep * 0.41)) - 0.5) * 1.35;
                    float colAltPhase = frac(uMeters * 0.0875 - t * 5.7296 + boltStep * 0.2705) * 6.2831853;
                    float colAlt = 0.5 + 0.5 * sin(colAltPhase);
                    stormPrimary = lerp(glowCol, outerCol, colAlt * 0.85);
                    stormSecondary = lerp(outerCol, glowCol, colAlt * 0.85);
                }

                float3 hdrRgb = float3(0.0, 0.0, 0.0);

                if (_BeamMode > 2.5)
                {
                    // MODO 3 — ARCO TESLA ENTRE OS DOIS CANHOES (fino, volatil, alta voltagem 42 Hz)
                    float flicker = 0.65 + 0.65 * Hash21(float2(floor(t * 42.0), floor(IN.uv.x * 10.0)));
                    float2 bUV = float2(IN.uv.x * 1.4 - t * 6.5, IN.uv.y);
                    float3 boltArt = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, bUV).rgb;
                    float artLum = max(boltArt.r, max(boltArt.g, boltArt.b));
                    float pinCore = pow(max(saturate(1.0 - absCross), 0.0001), 6.0);
                    float wisp = max(pinCore * 0.55, artLum * 1.85) * edgeMask;
                    hdrRgb = (pow(max(saturate(wisp), 0.0001), 2.2) * coreCol * 1.25
                            + wisp * glowCol * 1.35
                            + pow(max(saturate(wisp), 0.0001), 0.75) * outerCol * 0.55) * flicker;
                    beamFade = smoothstep(0.0, 0.04, IN.uv.x) * (1.0 - smoothstep(0.96, 1.0, IN.uv.x)) * missFade;
                }
                else if (_BeamMode > 1.5)
                {
                    // MODO 2 — FILAMENTOS DE RAIO FRACTAL / DESCARGA EXTERNA
                    float tileX = uMeters / 16.0;
                    float flickerFreq = (pattern == 6) ? 44.0 : 38.0;
                    float flicker = 0.62 + 0.68 * Hash21(float2(floor(t * flickerFreq), floor(tileX * 2.5)));
                    float arcSpd = abs(scrollSpeed) > 0.001 ? (scrollSpeed / 15.0) : 2.8;
                    float2 uvA = float2(tileX - t * arcSpd, IN.uv.y);
                    float2 uvB = float2(tileX * 1.65 - t * (arcSpd * 1.57), 1.0 - IN.uv.y);
                    float3 artA = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvA).rgb;
                    float3 artB = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvB).rgb;
                    float artLum = max(max(artA.r, max(artA.g, artA.b)), max(artB.r, max(artB.g, artB.b)) * 0.75);
                    float arcSharp = (pattern == 4) ? 14.0 : 10.0;
                    float thinCore = pow(max(saturate(1.0 - absCross), 0.0001), arcSharp) * 0.35;
                    float signal = lerp(thinCore, max(thinCore, artLum * 1.55), _UseMainTex) * edgeMask;

                    if (pattern == 1)
                    {
                        signal *= (0.38 + 1.15 * packetEnv);
                        float hot = pow(max(saturate(signal), 0.0001), 2.2);
                        hdrRgb = (hot * coreCol * 1.35 + signal * glowCol * 1.25 + pow(max(saturate(signal), 0.0001), 0.72) * outerCol * 0.72) * flicker;
                    }
                    else if (pattern == 2)
                    {
                        float solarFlicker = lerp(1.0, flicker, 0.55);
                        float hot = pow(max(saturate(signal), 0.0001), 2.1);
                        hdrRgb = (hot * coreCol * 1.25 + signal * (glowCol * 0.95 + outerCol * 0.75) * (0.78 + 0.58 * flameRibs)) * solarFlicker;
                    }
                    else if (pattern == 3)
                    {
                        float braid = max(ribbon1, ribbon2);
                        float hSig = signal * (0.58 + 0.85 * braid);
                        float3 hCol = lerp(glowCol, outerCol, saturate(ribbon2 / max(ribbon1 + ribbon2, 0.0001)));
                        hdrRgb = (pow(max(saturate(hSig), 0.0001), 2.2) * coreCol * 1.20 + hSig * hCol * 1.30) * flicker;
                    }
                    else if (pattern == 4)
                    {
                        float shock = 0.70 + 0.80 * (chevron + chevron2 * 0.6);
                        float hot = pow(max(saturate(signal), 0.0001), 2.5);
                        hdrRgb = (hot * coreCol * 1.40 + signal * glowCol * 1.05 + signal * chevron * outerCol * 1.15) * shock * flicker;
                    }
                    else if (pattern == 5)
                    {
                        float emberSig = signal * (0.72 + 0.62 * pockets) * moltenSwell;
                        hdrRgb = (pow(max(saturate(emberSig), 0.0001), 2.0) * coreCol * 1.15
                                + emberSig * glowCol * 1.05
                                + pow(max(saturate(emberSig), 0.0001), 0.70) * outerCol * 1.05) * flicker;
                    }
                    else if (pattern == 6)
                    {
                        float stormSig = max(signal, lateralFork * 0.88);
                        float hot = pow(max(saturate(stormSig), 0.0001), 2.2);
                        hdrRgb = (hot * coreCol * 1.42
                                + stormSig * stormPrimary * 1.32
                                + (pow(max(saturate(stormSig), 0.0001), 0.70) + lateralFork * 0.65) * stormSecondary * 0.95) * flicker;
                    }
                    else
                    {
                        float hot = pow(max(saturate(signal), 0.0001), 2.4);
                        hdrRgb = (hot * coreCol * 1.35 + signal * glowCol * 1.20 + pow(max(saturate(signal), 0.0001), 0.7) * outerCol * 0.65) * flicker * (0.9 + beadA * 0.65);
                    }
                }
                else if (_BeamMode > 0.5)
                {
                    // MODO 1 — BAINHA DE PLASMA VOLUMETRICA (7 Estilos por Nave)
                    float plasmaTile = uMeters / 13.0;
                    float turbN = Fbm2D(float2(uMeters * 0.18 - scroll * 0.12, uCross * 2.2)) * 2.0 - 1.0;
                    float2 uv1 = float2(plasmaTile - scroll * 0.11, saturate(IN.uv.y + turbN * 0.08));
                    float2 uv2 = float2(plasmaTile * 1.75 - scroll * 0.19, saturate(1.0 - IN.uv.y - turbN * 0.06));
                    float3 p1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1).rgb;
                    float3 p2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv2).rgb;
                    float pLum = saturate(max(max(p1.r, max(p1.g, p1.b)), max(p2.r, max(p2.g, p2.b)) * 0.85) * 1.35);

                    float oneMinusAbs = saturate(1.0 - absCross);
                    float bodyMask = pow(max(oneMinusAbs, 0.0001), 1.65) * edgeMask;
                    float outerMask = pow(max(oneMinusAbs, 0.0001), 0.95) * (1.0 - pow(max(oneMinusAbs, 0.0001), 2.4)) * edgeMask;
                    float combined = lerp(bodyMask * saturate(0.55 + turbN * 0.45), pLum * bodyMask * 1.65, _UseMainTex);

                    if (pattern == 1)
                    {
                        float pktGain = 0.16 + 1.48 * packetEnv;
                        float streakCore = pow(max(oneMinusAbs, 0.0001), 2.8) * edgeMask * pktHead;
                        hdrRgb = (combined * glowCol * 0.78 * pktGain)
                               + (outerMask * (0.35 + 0.85 * pLum) * outerCol * (0.28 + 1.25 * pktTail))
                               + (streakCore * coreCol * 0.68);
                    }
                    else if (pattern == 2)
                    {
                        float flareMask = pow(max(oneMinusAbs, 0.0001), 1.25) * edgeMask;
                        hdrRgb = (combined * glowCol * (0.68 + 0.65 * flameRibs))
                               + (flareMask * (0.52 + 1.05 * flameRibs) * outerCol * 1.18)
                               + (pow(max(saturate(combined * (0.75 + 0.55 * flameRibs)), 0.0001), 2.4) * coreCol * 0.40);
                        hdrRgb *= (0.85 + 0.45 * beadA);
                    }
                    else if (pattern == 3)
                    {
                        float helixSheath1 = ribbon1 * (0.65 + 0.65 * pLum) * edgeMask;
                        float helixSheath2 = ribbon2 * (0.65 + 0.65 * pLum) * edgeMask;
                        hdrRgb = (combined * glowCol * 0.36)
                               + (helixSheath1 * (glowCol * 1.15 + coreCol * 0.28))
                               + (helixSheath2 * (outerCol * 1.22 + glowCol * 0.22))
                               + (outerMask * outerCol * 0.38);
                        hdrRgb *= (0.90 + 0.35 * beadA);
                    }
                    else if (pattern == 4)
                    {
                        float chevFade = smoothstep(0.05, 0.22, absCross) * edgeMask;
                        float needleSheath = pow(max(oneMinusAbs, 0.0001), 4.2) * edgeMask;
                        hdrRgb = (needleSheath * glowCol * 0.85 * (0.85 + 0.35 * pLum))
                               + (chevron * chevFade * (outerCol * 1.45 + coreCol * 0.45))
                               + (chevron2 * chevFade * glowCol * 0.65);
                        hdrRgb *= surgeBead;
                    }
                    else if (pattern == 5)
                    {
                        float thickBody = pow(max(oneMinusAbs, 0.0001), 1.15) * edgeMask;
                        float moltenBody = thickBody * (0.45 + 1.10 * pockets) * moltenSwell;
                        hdrRgb = (moltenBody * glowCol * 0.92)
                               + (outerMask * (0.62 + 0.95 * pockets) * outerCol * 1.25 * moltenSwell)
                               + (pow(max(saturate(moltenBody), 0.0001), 2.2) * coreCol * 0.38);
                    }
                    else if (pattern == 6)
                    {
                        float stormFlicker = 0.68 + 0.62 * Hash21(float2(floor(t * 44.0), floor(uMeters * 0.45)));
                        float jaggedCross = saturate(1.0 - abs(uCross - stormWave * 0.45));
                        float boltBody = pow(max(jaggedCross, 0.0001), 2.8) * edgeMask;
                        hdrRgb = (boltBody * stormPrimary * (0.65 + 0.85 * pLum))
                               + (lateralFork * (stormSecondary * 1.35 + coreCol * 0.42))
                               + (outerMask * stormSecondary * 0.72);
                        hdrRgb *= stormFlicker;
                    }
                    else
                    {
                        hdrRgb = (combined * glowCol * 0.72)
                               + (outerMask * (0.45 + 0.85 * pLum) * outerCol * 0.95)
                               + (pow(max(saturate(combined), 0.0001), 2.6) * coreCol * 0.34);
                        hdrRgb *= surgeBead;
                    }
                }
                else
                {
                    // MODO 0 — NUCLEO PRINCIPAL (7 Estilos por Nave)
                    float coreTile = uMeters / 11.0;
                    float turbScale = (pattern == 4) ? 0.12 : ((pattern == 5) ? 0.72 : 0.45);
                    float turbN = Fbm2D(float2(uMeters * 0.24 - scroll * 0.16, uCross * 2.8)) * 2.0 - 1.0;
                    float warpedDist = saturate(abs(uCross + turbN * turb * turbScale));

                    float oneMinusWarp = saturate(1.0 - warpedDist);
                    float oneMinusAbs = saturate(1.0 - absCross);

                    float2 cUV = float2(coreTile - scroll * 0.14, IN.uv.y);
                    float3 cArt = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, cUV).rgb;
                    float2 nUV = float2(coreTile * 1.4 - scroll * 0.22, saturate(IN.uv.y + turbN * 0.05));
                    float3 nArt = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUV).rgb;
                    float nLum = max(nArt.r, max(nArt.g, nArt.b));

                    if (pattern == 1)
                    {
                        float corePin = pow(max(oneMinusWarp, 0.0001), sharp);
                        float innerAura = pow(max(oneMinusWarp, 0.0001), auraFalloff);
                        float outerHalo = pow(max(oneMinusAbs, 0.0001), 1.35) * edgeMask;
                        float pktGain = 0.20 + 1.50 * packetEnv;
                        float3 procBeam = (corePin * coreCol * (0.28 + 1.55 * packetEnv))
                                        + (innerAura * glowCol * (0.48 + 0.65 * nLum) * pktGain)
                                        + (outerHalo * outerCol * (0.24 + 0.90 * pktTail));
                        float3 artMix = (cArt * (coreCol * 0.45 + glowCol * 0.95)) * edgeMask * pktGain;
                        hdrRgb = lerp(procBeam, procBeam * 0.78 + artMix, _UseMainTex * 0.65);
                    }
                    else if (pattern == 2)
                    {
                        float corePin = pow(max(oneMinusWarp, 0.0001), max(sharp * 0.88, 2.0));
                        float innerAura = pow(max(oneMinusWarp, 0.0001), max(auraFalloff * 0.85, 0.5));
                        float outerHalo = pow(max(oneMinusAbs, 0.0001), 1.05) * edgeMask;
                        float3 procBeam = (corePin * coreCol * (0.95 + 0.55 * flameRibs) * surgeBead)
                                        + (innerAura * glowCol * (0.65 + 0.75 * flameRibs))
                                        + (outerHalo * outerCol * (0.58 + 0.95 * flameRibs));
                        float3 artMix = (cArt * (coreCol * 0.42 + outerCol * 0.88)) * edgeMask;
                        hdrRgb = lerp(procBeam, procBeam * 0.76 + artMix * (0.92 + beadA * 0.40), _UseMainTex * 0.62);
                    }
                    else if (pattern == 3)
                    {
                        float corePin = pow(max(oneMinusWarp, 0.0001), sharp);
                        float innerAura = pow(max(oneMinusWarp, 0.0001), auraFalloff);
                        float innerHelixA = exp(-abs(uCross - y1 * 0.62) * 20.0) * front1;
                        float innerHelixB = exp(-abs(uCross - y2 * 0.62) * 20.0) * front2;
                        float3 procBeam = (corePin * coreCol * (0.88 + 0.35 * beadA))
                                        + (innerAura * glowCol * (0.45 + 0.48 * nLum))
                                        + (innerHelixA * (glowCol * 1.15 + coreCol * 0.45))
                                        + (innerHelixB * (outerCol * 1.18 + glowCol * 0.35));
                        float3 artMix = (cArt * (coreCol * 0.38 + glowCol * 0.85)) * edgeMask;
                        hdrRgb = lerp(procBeam, procBeam * 0.80 + artMix * 0.85, _UseMainTex * 0.55);
                    }
                    else if (pattern == 4)
                    {
                        float needleDist = saturate(absCross * 1.16);
                        float corePin = pow(max(saturate(1.0 - needleDist), 0.0001), max(sharp * 1.35, 18.0));
                        float innerAura = pow(max(saturate(1.0 - needleDist), 0.0001), max(sharp * 0.42, 4.0));
                        float chevEdge = smoothstep(0.08, 0.32, absCross) * edgeMask;
                        float3 procBeam = (corePin * coreCol * (1.15 + 0.75 * beadA))
                                        + (innerAura * glowCol * (0.72 + 0.45 * nLum))
                                        + (chevron * chevEdge * (outerCol * 1.15 + coreCol * 0.32));
                        float3 artMix = (cArt * (coreCol * 0.50 + glowCol * 0.85)) * edgeMask;
                        hdrRgb = lerp(procBeam, procBeam * 0.82 + artMix * 0.75, _UseMainTex * 0.50);
                    }
                    else if (pattern == 5)
                    {
                        float corePin = pow(max(oneMinusWarp, 0.0001), max(sharp * 0.72, 3.5));
                        float innerAura = pow(max(oneMinusWarp, 0.0001), max(auraFalloff * 0.72, 0.45));
                        float outerHalo = pow(max(oneMinusAbs, 0.0001), 0.90) * edgeMask;
                        float3 procBeam = (corePin * coreCol * moltenSwell * (0.85 + 0.55 * pockets))
                                        + (innerAura * glowCol * (0.68 + 0.78 * pockets) * moltenSwell)
                                        + (outerHalo * outerCol * (0.55 + 0.88 * pockets));
                        float3 artMix = (cArt * (glowCol * 0.85 + outerCol * 0.65)) * edgeMask * moltenSwell;
                        hdrRgb = lerp(procBeam, procBeam * 0.76 + artMix, _UseMainTex * 0.58);
                    }
                    else if (pattern == 6)
                    {
                        float stormStep = floor(t * 44.0);
                        float v1 = (Noise2D(float2(uMeters * max(internalArcFreq, 0.45) - t * 22.0, stormStep * 0.37)) - 0.5) * 0.88;
                        float v2 = (Noise2D(float2(uMeters * max(internalArcFreq, 0.45) * 1.7 - t * 30.0, stormStep * 0.63 + 5.7)) - 0.5) * 1.08;
                        float arcGain = max(internalArcInt, 2.2) * 0.78;
                        float stormArc = (exp(-abs(uCross - v1) * 26.0) + exp(-abs(uCross - v2) * 32.0) * 0.82) * arcGain;
                        float spineDist = saturate(abs(uCross - v1 * 0.32));
                        float corePin = pow(max(saturate(1.0 - spineDist), 0.0001), max(sharp * 0.92, 4.0));
                        float innerAura = pow(max(oneMinusWarp, 0.0001), auraFalloff);
                        float3 procBeam = (corePin * coreCol * surgeBead)
                                        + (innerAura * stormPrimary * (0.62 + 0.58 * nLum))
                                        + (stormArc * (coreCol * 0.55 + stormSecondary * 0.95))
                                        + (lateralFork * (stormSecondary * 1.15 + coreCol * 0.35));
                        float3 artMix = (cArt * (coreCol * 0.42 + stormPrimary * 0.95)) * edgeMask;
                        hdrRgb = lerp(procBeam, procBeam * 0.78 + artMix * (0.92 + beadA * 0.48), _UseMainTex * 0.64);
                    }
                    else
                    {
                        // Pattern 0 — TwinIonSaber classico (100% retrocompativel)
                        float corePin = pow(max(oneMinusWarp, 0.0001), sharp);
                        float innerAura = pow(max(oneMinusWarp, 0.0001), auraFalloff);
                        float outerHalo = pow(max(oneMinusAbs, 0.0001), 1.25) * edgeMask;

                        float stepT = floor(t * 28.0);
                        float w1 = (Noise2D(float2(uMeters * internalArcFreq - t * 18.0, stepT * 0.31)) - 0.5) * 0.68;
                        float w2 = (Noise2D(float2(uMeters * internalArcFreq * 1.6 - t * 24.0, stepT * 0.57 + 7.1)) - 0.5) * 0.85;
                        float internalArc = (exp(-abs(uCross - w1) * 28.0) + exp(-abs(uCross - w2) * 34.0) * 0.72) * internalArcInt;

                        float3 procBeam = (corePin * coreCol * surgeBead)
                                        + (innerAura * glowCol * (0.58 + 0.65 * nLum))
                                        + (outerHalo * outerCol * (0.28 + 0.55 * nLum))
                                        + (internalArc * (coreCol * 0.68 + glowCol * 0.52));

                        float3 artMix = (cArt * (coreCol * 0.42 + glowCol * 0.92)) * edgeMask;
                        hdrRgb = lerp(procBeam, procBeam * 0.76 + artMix * (0.95 + beadA * 0.45), _UseMainTex * 0.68);
                    }
                }

                // Grazing-angle Fresnel volumetric softness (works on both billboarded LineRenderer ribbons and 3D beam cylinders)
                float softPow = max(_VolumetricSoftness, 0.2);
                float radialNdv = sqrt(saturate(1.0 - uCross * uCross));
                float volumetricSoft = lerp(1.0, pow(max(radialNdv, 0.0001), softPow * 0.52), 0.72)
                                     * lerp(0.32, 1.0, smoothstep(0.0, 0.42, saturate(IN.geomGrazing)));

                // Soft _CameraDepthTexture hull intersection flare + anti-clip edge fade (guarded off the cannon muzzle)
                float3 intersectGlow = float3(0.0, 0.0, 0.0);
                float depthSoftClip = 1.0;
                if (max(_ScaledScreenParams.x, 1.0) > 8.0)
                {
                    float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                    float rawDepth = SampleSceneDepth(screenUV);
                    if (rawDepth > 0.0 && rawDepth < 1.0)
                    {
                        float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                        float depthDiff = sceneEye - IN.eyeDepth;
                        float iWidth = max(_DepthIntersectWidth, 0.08);
                        float muzzleGuard = smoothstep(0.0, clamp(1.2 / lenM, 0.002, 0.045), IN.uv.x);
                        if (depthDiff > -0.25 && depthDiff < iWidth)
                        {
                            float dPos = max(depthDiff, 0.0);
                            float flare = exp(-pow(dPos / max(0.10, iWidth * 0.38), 2.0))
                                        * max(_DepthIntersectFlare, 0.0)
                                        * smoothstep(1.0, 0.0, absCross)
                                        * muzzleGuard;
                            intersectGlow = (coreCol * 1.45 + glowCol * 0.85) * flare;
                            depthSoftClip = lerp(1.0, smoothstep(-0.08, iWidth * 0.28, depthDiff), muzzleGuard * 0.65);
                        }
                    }
                }

                float boost = (1.0 + _ChargePulse * 0.65 + muzzleHeat + apexHeat);
                hdrRgb = (hdrRgb * volumetricSoft * depthSoftClip + intersectGlow) * boost * beamFade * IN.color.rgb * IN.color.a;
                hdrRgb = clamp(hdrRgb, 0.0, 48.0);
                return half4(hdrRgb, 1.0);
            }
            ENDHLSL
        }
    }
}
