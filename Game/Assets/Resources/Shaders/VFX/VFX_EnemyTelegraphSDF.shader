Shader "PlanetDiscover/VFX/EnemyTelegraphSDF"
{
    Properties
    {
        [HDR] _Color ("Primary Danger HDR Color", Color) = (2.4, 0.36, 0.16, 1.0)
        [HDR] _SecondaryColor ("Secondary Accent HDR Color", Color) = (3.2, 1.75, 0.35, 1.0)
        _NoiseTex ("Noise Pack A (R=fBM, G=Streak, B=Voronoi, A=Dissolve)", 2D) = "gray" {}
        _LutTex ("Optional Heat / Theme 1D LUT", 2D) = "white" {}
        [Enum(LineBeam,0,SafePocketRing,1,ClockRay360,2,ConeWedge,3,ExpandingShockRing,4)] _PatternMode ("Pattern Mode", Float) = 0.0
        _Progress ("Telegraph Progress (0..1)", Range(0.0, 1.0)) = 0.0
        _DangerPulse ("Danger Pulse Strength", Range(0.0, 2.0)) = 1.0
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
        _EdgeSharpness ("SDF Edge Sharpness", Range(1.0, 80.0)) = 28.0
        _ScrollSpeed ("Noise & Sweep Scroll Speed", Range(-6.0, 6.0)) = 1.6
        _ArcRadians ("Cone Arc Span (Radians)", Range(0.1, 6.283185)) = 1.047198
        _InnerRadius ("Inner / Safe Pocket Radius", Range(0.05, 0.85)) = 0.42
        _RayCount ("Clock Ray Count", Range(2, 16)) = 12
        _RayWidth ("Clock Ray Half-Width", Range(0.008, 0.12)) = 0.032
        _PhaseRad ("Clock Phase Offset (Rad)", Float) = 0.0
        [HDR] _SafeTint ("Safe Pocket Tint", Color) = (0.12, 0.95, 0.62, 0.45)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+25"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_EnemyTelegraphSDF"
            // Soft premultiplied additive: glowing HDR energy on dark space plus subtle contrast backing on bright desert.
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define PD_PI 3.14159265
            #define PD_TAU 6.28318531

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
                half fogFactor : TEXCOORD1;
                half4 color : COLOR;
            };

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_LutTex);
            SAMPLER(sampler_LutTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _Color;
                half4 _SecondaryColor;
                float _PatternMode;
                half _Progress;
                half _DangerPulse;
                half _Alpha;
                float _EdgeSharpness;
                float _ScrollSpeed;
                float _ArcRadians;
                float _InnerRadius;
                float _RayCount;
                float _RayWidth;
                float _PhaseRad;
                half4 _SafeTint;
            CBUFFER_END

            float SdBox(float2 p, float2 halfExtents)
            {
                float2 d = abs(p) - halfExtents;
                return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
            }

            float SdPie(float2 p, float halfArc, float radius)
            {
                float r = length(p);
                if (halfArc >= 3.141)
                {
                    return r - radius;
                }
                float2 q = float2(abs(p.x), p.y);
                float2 c = float2(sin(halfArc), cos(halfArc));
                float l = r - radius;
                float m = length(q - c * clamp(dot(q, c), 0.0, radius));
                float s = c.y * q.x - c.x * q.y;
                return max(l, m * (s >= 0.0 ? 1.0 : -1.0));
            }

            float EvalSharpLine(float dist, float halfWidth, float aa)
            {
                float inner = max(0.0005, halfWidth - aa);
                return 1.0 - smoothstep(inner, halfWidth + aa, abs(dist));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);

                // Full float precision for time and derivatives in uniform control flow.
                float t = _Time.y;
                float tScroll = t * _ScrollSpeed;
                float prog = saturate((float)_Progress);
                float urgencyF = smoothstep(0.75, 1.0, prog);

                float aaBase = clamp(0.55 / max(1.0, _EdgeSharpness), 0.003, 0.08);
                float dUv = max(fwidth(p.x), fwidth(p.y)) * 1.15;
                float aa = max(aaBase, dUv);

                // Cartesian dual-scroll noise samples (zero polar atan2 seam artifacts).
                float2 noiseUvBase = TRANSFORM_TEX(uv, _NoiseTex);
                float2 nUv1 = noiseUvBase * 1.65 + float2(tScroll * 0.14, -tScroll * 0.52);
                float2 nUv2 = noiseUvBase * 2.85 + float2(-tScroll * 0.22, -tScroll * 0.88);
                half4 n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv1);
                half4 n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv2);

                half fbm = saturate(n1.r * 0.62h + n2.r * 0.45h);
                half streak = saturate(n1.g * 0.58h + n2.g * 0.50h);
                half voronoi = saturate(1.0h - min(n1.b, n2.b));
                half dissolve = saturate(n1.a * 0.65h + n2.a * 0.35h);
                float edgeFbm = ((float)fbm - 0.5) * 0.045 + ((float)streak - 0.5) * 0.022;

                float baseFill = 0.0;
                float sweepFill = 0.0;
                float sweepFront = 0.0;
                float borderMask = 0.0;
                float detailMask = 0.0;
                float energyHalo = 0.0;
                float heatBias = 0.0;
                float quadMask = 1.0;
                float safeCueMask = 0.0;

                float2 pSafe = (abs(p.x) + abs(p.y) < 1e-5) ? float2(0.0, 1e-5) : p;

                if (_PatternMode < 0.5)
                {
                    // Mode 0: LineBeam (outer hazard rails + pinching charge rails + marching chevrons)
                    quadMask = smoothstep(0.0, 0.035, uv.x) * (1.0 - smoothstep(0.965, 1.0, uv.x))
                             * smoothstep(0.0, 0.025, uv.y) * (1.0 - smoothstep(0.975, 1.0, uv.y));

                    float beamHalfW = 0.72;
                    float beamHalfL = 0.94;
                    float sd = SdBox(p, float2(beamHalfW, beamHalfL));
                    float inside = 1.0 - smoothstep(-aa, aa, sd);

                    float outerFrame = EvalSharpLine(sd, 0.022 + urgencyF * 0.008, aa);
                    float railOffset = lerp(beamHalfW * 0.92, 0.032, prog);
                    float innerRails = EvalSharpLine(abs(p.x) - railOffset, 0.014 + urgencyF * 0.010, aa) * inside;
                    float centerAxis = EvalSharpLine(p.x, 0.008 + urgencyF * 0.012, aa) * inside * (0.35 + 0.65 * prog);
                    borderMask = saturate(max(outerFrame, innerRails * 0.95));

                    float chevPhase = frac((uv.y - abs(p.x) * 0.38) * 6.0 - tScroll * 0.72);
                    float chevBand = smoothstep(0.18, 0.45, chevPhase) * (1.0 - smoothstep(0.55, 0.82, chevPhase));
                    detailMask = saturate(chevBand * (0.28 + 0.55 * (float)streak) * inside + centerAxis);

                    float longSweep = 1.0 - smoothstep(prog - 0.08, prog + 0.015, uv.y);
                    float latCharge = smoothstep(railOffset - 0.04, railOffset + 0.02, abs(p.x));
                    sweepFill = saturate(max(longSweep * 0.78, latCharge * 0.92) * inside * step(0.002, prog));

                    float longFront = EvalSharpLine(uv.y - prog, 0.032, max(0.012, aa));
                    float latFront = EvalSharpLine(abs(p.x) - railOffset, 0.026, max(0.010, aa));
                    sweepFront = saturate(max(longFront, latFront * 0.90) * inside * step(0.005, prog));

                    baseFill = inside * (0.14 + 0.16 * (float)fbm);
                    float haloDist = abs(sd + edgeFbm * 1.15);
                    energyHalo = exp(-haloDist * haloDist * 520.0) * (0.45 + 0.95 * (float)fbm) * quadMask;
                    energyHalo = saturate(energyHalo + inside * sweepFill * (float)streak * (float)dissolve * 0.55);

                    float centerProximity = 1.0 - saturate(abs(p.x) / beamHalfW);
                    heatBias = saturate(sweepFill * 0.52 + sweepFront * 0.50 + borderMask * 0.38 + detailMask * 0.22 + centerProximity * 0.18 * prog);
                }
                else if (_PatternMode < 1.5)
                {
                    // Mode 1: SafePocketRing (safe inner eye + lethal annulus expanding outward)
                    quadMask = 1.0 - smoothstep(0.955, 0.995, r);
                    float ang = atan2(pSafe.y, pSafe.x);

                    float outerR = 0.90;
                    float innerR = clamp(_InnerRadius, 0.05, 0.85);
                    float sdOuter = r - outerR;
                    float sdInner = innerR - r;
                    float sd = max(sdOuter, sdInner);
                    float inside = 1.0 - smoothstep(-aa, aa, sd);

                    float outerLine = EvalSharpLine(sdOuter, 0.022 + urgencyF * 0.008, aa);
                    float innerLine = EvalSharpLine(sdInner, 0.024 + urgencyF * 0.008, aa);
                    float subRing = EvalSharpLine(r - (outerR - 0.055), 0.009, aa);
                    borderMask = saturate(max(outerLine, innerLine));

                    float dashSafe = smoothstep(0.15, 0.55, sin(ang * 16.0 + tScroll * 0.55));
                    float safeInnerHalo = EvalSharpLine(r - (innerR - 0.045), 0.011, aa) * dashSafe;
                    float ticks = smoothstep(0.90, 0.98, cos(ang * 24.0))
                                * smoothstep(outerR - 0.11, outerR - 0.09, r)
                                * (1.0 - smoothstep(outerR - 0.01, outerR + 0.005, r));
                    detailMask = saturate(subRing * 0.55 + safeInnerHalo * 0.68 + ticks * 0.85);

                    float fillR = lerp(innerR, outerR, prog);
                    float radialSweep = (1.0 - smoothstep(fillR - 0.04, fillR + 0.01, r)) * inside;
                    sweepFill = saturate(radialSweep * (0.68 + 0.42 * (float)voronoi) * step(0.002, prog));
                    sweepFront = EvalSharpLine(r - fillR, 0.026, max(0.010, aa)) * inside * step(0.005, prog);

                    baseFill = inside * (0.14 + 0.16 * (float)fbm);
                    float haloDist = abs(sd + edgeFbm * 1.15);
                    energyHalo = exp(-haloDist * haloDist * 480.0) * (0.45 + 0.95 * (float)fbm) * quadMask;
                    energyHalo = saturate(energyHalo + inside * sweepFill * (float)voronoi * 0.42);

                    float bandT = saturate((r - innerR) / max(outerR - innerR, 0.01));
                    heatBias = saturate(sweepFill * 0.50 + sweepFront * 0.55 + borderMask * 0.42 + bandT * 0.24);

                    // Subtle emerald safe-zone ring cue strictly inside r < innerR so players read "stand inside".
                    float safeEdge = 1.0 - smoothstep(innerR - aa, innerR + aa, r);
                    float safeCueOffset = min(0.075, innerR * 0.36);
                    float safeInnerRing = EvalSharpLine(r - (innerR - safeCueOffset), 0.014, aa);
                    float safeDashRing = EvalSharpLine(r - (innerR - safeCueOffset * 1.85), 0.009, aa) * dashSafe;
                    float safeSoftWash = smoothstep(innerR * 0.48, innerR, r) * safeEdge * 0.24;
                    safeCueMask = saturate(max(safeInnerRing * 0.85, safeDashRing * 0.62) * safeEdge + safeSoftWash);
                }
                else if (_PatternMode < 2.5)
                {
                    // Mode 2: ClockRay360 (configurable N-ray clock compass + clockwise sweep hand + radial pulse)
                    quadMask = 1.0 - smoothstep(0.955, 0.995, r);
                    float ang = atan2(pSafe.x, pSafe.y);
                    float rayCount = clamp(floor(_RayCount + 0.5), 2.0, 16.0);
                    float rayHalf = clamp(_RayWidth, 0.008, 0.12);
                    float rayCore = rayHalf * 0.375;
                    float minorCore = rayHalf * 0.3125;
                    float minorHalf = rayHalf * 0.8125;
                    float angPhased = ang - _PhaseRad;
                    float ang01 = frac(angPhased / PD_TAU);

                    float outerR = 0.90;
                    float sd = r - outerR;
                    float inside = 1.0 - smoothstep(-aa, aa, sd);

                    float outerLine = EvalSharpLine(sd, 0.022 + urgencyF * 0.008, aa);
                    float midRing = EvalSharpLine(r - 0.52, 0.010, aa);
                    float innerRing = EvalSharpLine(r - 0.18, 0.014, aa);
                    borderMask = outerLine;

                    float radialAng = max(r, 0.06);
                    float majorRay = 1.0 - smoothstep(rayCore / radialAng, rayHalf / radialAng, abs(sin(angPhased * (rayCount * 0.5))));
                    majorRay *= smoothstep(0.14, 0.20, r) * inside;
                    float minorTick = (1.0 - smoothstep(minorCore / radialAng, minorHalf / radialAng, abs(sin(angPhased * rayCount))))
                                    * smoothstep(0.75, 0.78, r) * inside;
                    detailMask = saturate(max(midRing * 0.65, max(innerRing * 0.85, max(majorRay * 0.78, minorTick * 0.90))));

                    float handDiff = abs(frac((ang01 - prog) + 1.5) - 0.5);
                    float handDist = handDiff * PD_TAU * max(r, 0.05);
                    float clockHand = (1.0 - smoothstep(0.012, 0.036, handDist)) * inside * step(0.005, prog);
                    float sectorSwept = (ang01 <= prog ? 1.0 : 0.0) * smoothstep(0.0, 0.02, prog);
                    float trailFalloff = 1.0 - saturate((prog - ang01) * 1.35);
                    float sectorGlow = sectorSwept * (0.45 + 0.55 * trailFalloff);

                    float fillR = lerp(0.18, outerR, prog);
                    float radWave = (1.0 - smoothstep(fillR - 0.03, fillR + 0.01, r)) * 0.30;
                    float radRing = EvalSharpLine(r - fillR, 0.020, max(0.010, aa)) * inside * step(0.005, prog);

                    sweepFill = saturate(max(sectorGlow * 0.86, radWave) * inside);
                    sweepFront = saturate(max(clockHand, radRing * 0.72));

                    baseFill = inside * (0.12 + 0.14 * (float)fbm);
                    float haloDist = abs(sd + edgeFbm * 1.15);
                    energyHalo = exp(-haloDist * haloDist * 480.0) * (0.45 + 0.95 * (float)fbm) * quadMask;
                    energyHalo = saturate(energyHalo + sweepFill * (float)voronoi * 0.45 * inside);

                    heatBias = saturate(sweepFill * 0.50 + sweepFront * 0.58 + borderMask * 0.36 + detailMask * 0.25);
                }
                else if (_PatternMode < 3.5)
                {
                    // Mode 3: ConeWedge (exact centered sector SDF anchored at apex (0,0) pointing +Y)
                    quadMask = 1.0 - smoothstep(0.955, 0.995, r);
                    float halfArc = clamp(_ArcRadians * 0.5, 0.05, PD_PI);
                    float outerR = 0.90;
                    float sd = SdPie(p, halfArc, outerR);
                    float inside = 1.0 - smoothstep(-aa, aa, sd);

                    borderMask = EvalSharpLine(sd, 0.022 + urgencyF * 0.008, aa);

                    float arc1 = EvalSharpLine(r - outerR * 0.34, 0.010, aa);
                    float arc2 = EvalSharpLine(r - outerR * 0.67, 0.011, aa);
                    float centerRay = EvalSharpLine(p.x, 0.008, aa) * step(0.0, p.y);
                    detailMask = saturate(max(max(arc1, arc2) * 0.65, centerRay * 0.55) * inside);

                    float fillR = outerR * prog;
                    float wave = 1.0 - smoothstep(fillR - 0.05, fillR + 0.01, r);
                    sweepFill = saturate(wave * inside * (0.72 + 0.35 * (float)streak) * step(0.002, prog));
                    sweepFront = EvalSharpLine(r - fillR, 0.028, max(0.010, aa)) * inside * step(0.005, prog);

                    baseFill = inside * (0.14 + 0.16 * (float)fbm);
                    float haloDist = abs(sd + edgeFbm * 1.15);
                    energyHalo = exp(-haloDist * haloDist * 480.0) * (0.45 + 0.95 * (float)fbm) * quadMask;
                    energyHalo = saturate(energyHalo + sweepFill * (float)fbm * 0.38 * inside);

                    heatBias = saturate(sweepFill * 0.48 + sweepFront * 0.58 + borderMask * 0.40 + saturate(r / outerR) * 0.22);
                }
                else
                {
                    // Mode 4: ExpandingShockRing (SDF shockwave ring expanding from _InnerRadius * 0.15 to 0.90)
                    quadMask = 1.0 - smoothstep(0.955, 0.995, r);
                    float ang = atan2(pSafe.y, pSafe.x);

                    float outerR = 0.90;
                    float startR = clamp(_InnerRadius, 0.05, 0.85) * 0.15;
                    float waveR = lerp(startR, outerR, prog);
                    float trailWidth = lerp(0.08, 0.22, prog);

                    float sdOuter = r - outerR;
                    float sdWave = r - waveR;
                    float inside = 1.0 - smoothstep(-aa, aa, sdOuter);

                    float outerLimitLine = EvalSharpLine(sdOuter, 0.015 + urgencyF * 0.007, aa);
                    float originLine = EvalSharpLine(r - startR, 0.010, aa);
                    borderMask = saturate(max(outerLimitLine * 0.88, originLine * 0.45));

                    float outerDash = smoothstep(-0.15, 0.25, sin(ang * 24.0 - tScroll * 0.80));
                    float outerDashRim = EvalSharpLine(r - (outerR - 0.045), 0.008, aa) * outerDash;
                    float midGuide = EvalSharpLine(r - lerp(startR, outerR, 0.5), 0.007, aa) * inside;

                    float leadingEdge = EvalSharpLine(sdWave, 0.026 + urgencyF * 0.012, max(0.008, aa)) * inside;
                    float echoR = max(0.0, waveR - trailWidth * 0.42);
                    float echoRing = EvalSharpLine(r - echoR, 0.012, max(0.009, aa)) * inside
                                   * smoothstep(0.05, 0.20, prog) * (0.45 + 0.55 * (float)streak);
                    sweepFront = saturate(max(leadingEdge, echoRing * 0.72));

                    float distBehind = waveR - r;
                    float behindMask = 1.0 - smoothstep(-aa, aa * 1.5, sdWave);
                    float trailFalloff = exp(-max(0.0, distBehind) / max(0.04, trailWidth * 0.55));
                    float trailNoise = 0.65 + 0.50 * (float)fbm * (0.75 + 0.45 * (float)voronoi);
                    float trailScale = 0.30 + 0.70 * smoothstep(0.0, 0.06, prog);
                    float trailingGlow = saturate(trailFalloff * behindMask * inside * trailNoise * trailScale);
                    sweepFill = saturate(trailingGlow * (0.85 + 0.25 * prog));

                    detailMask = saturate(max(midGuide * 0.45, max(echoRing * 0.65, outerDashRim * 0.50)));
                    baseFill = inside * (0.08 + 0.10 * (float)fbm);

                    float waveHaloDist = abs(sdWave + edgeFbm * 1.10);
                    float outerHaloDist = abs(sdOuter + edgeFbm * 0.90);
                    energyHalo = exp(-waveHaloDist * waveHaloDist * 320.0) * (0.55 + 0.95 * (float)fbm) * inside;
                    energyHalo = saturate(energyHalo
                                        + exp(-outerHaloDist * outerHaloDist * 520.0) * (0.28 + 0.45 * (float)fbm) * quadMask
                                        + trailingGlow * (float)dissolve * 0.45);

                    float trailHeat = (1.0 - saturate(distBehind / max(0.08, trailWidth))) * behindMask;
                    heatBias = saturate(sweepFill * 0.48 + sweepFront * 0.65 + borderMask * 0.30 + trailHeat * 0.22);
                }

                // Final 0.25 urgency pulse (sharp accelerating alert oscillation near impact)
                half urgency = (half)urgencyF;
                half pulseStrength = saturate(_DangerPulse);
                half ambientPulse = lerp(1.0h, (half)(0.86 + 0.14 * sin(t * 4.5)), pulseStrength);
                float uFreq = lerp(7.0, 24.0, urgencyF);
                half uWave = (half)(0.5 + 0.5 * sin(t * uFreq));
                half urgencyFlash = urgency * (0.45h + 0.95h * uWave * uWave) * pulseStrength;

                // Blend primary/secondary HDR tint with 1D LUT only when a non-flat LUT is bound.
                half3 gradColor = lerp(_Color.rgb, _SecondaryColor.rgb, (half)heatBias);
                half3 lutLo = SAMPLE_TEXTURE2D(_LutTex, sampler_LutTex, float2(0.06, 0.5)).rgb;
                half3 lutHi = SAMPLE_TEXTURE2D(_LutTex, sampler_LutTex, float2(0.88, 0.5)).rgb;
                half3 lutSample = SAMPLE_TEXTURE2D(_LutTex, sampler_LutTex, float2(saturate(heatBias), 0.5)).rgb;
                half lutRange = max(lutHi.r, max(lutHi.g, lutHi.b)) - min(lutLo.r, min(lutLo.g, lutLo.b));
                half lutActive = step(0.15h, lutRange);
                half targetPeak = max(max(_Color.r, max(_Color.g, _Color.b)), max(_SecondaryColor.r, max(_SecondaryColor.g, _SecondaryColor.b)));
                half3 lutTinted = lutSample * clamp(targetPeak * 0.95h, 1.0h, 3.6h);
                half3 energyColor = lerp(gradColor, lerp(gradColor, lutTinted, 0.48h), lutActive);

                half fillM = (half)baseFill;
                half sweepM = (half)sweepFill;
                half frontM = (half)sweepFront;
                half borderM = (half)borderMask;
                half detailM = (half)detailMask;
                half haloM = (half)energyHalo;
                half qMask = (half)quadMask;
                half masterAlpha = saturate(_Color.a * _Alpha * IN.color.a * qMask);

                // Premultiplied HDR layers (zero double-alpha attenuation on soft fills).
                half3 fillRgb = energyColor * (fillM * 0.65h + sweepM * 1.10h + detailM * 0.95h);
                half3 borderTint = lerp(_Color.rgb, _SecondaryColor.rgb, 0.60h + 0.40h * urgency);
                half3 borderRgb = borderTint * (borderM * (1.45h + urgencyFlash * 0.95h));
                half3 frontTint = lerp(_SecondaryColor.rgb, half3(1.8h, 1.8h, 1.8h), 0.35h + 0.35h * urgency);
                half3 frontRgb = frontTint * (frontM * (1.65h + urgencyFlash * 0.85h));
                half3 haloRgb = energyColor * (haloM * (0.75h + urgencyFlash * 0.50h));

                half safeM = (half)safeCueMask * saturate(_SafeTint.a);
                half3 safeRgb = _SafeTint.rgb * (safeM * 1.15h) * ambientPulse * IN.color.rgb * masterAlpha;
                half3 glowRgb = (fillRgb + borderRgb + frontRgb + haloRgb) * ambientPulse * IN.color.rgb * masterAlpha;
                glowRgb = min(glowRgb + safeRgb, half3(16.0h, 16.0h, 16.0h));

                // Subtle contrast backing strictly beneath borders, front wave, and dense fill for bright desert readability.
                half backingShape = saturate(borderM * 0.95h + frontM * 0.72h + sweepM * 0.36h + detailM * 0.32h + fillM * 0.25h);
                half dangerBackAlpha = saturate(backingShape * 0.42h * masterAlpha);
                half safeBackAlpha = saturate(safeM * 0.22h * masterAlpha);
                half backAlpha = saturate(dangerBackAlpha + safeBackAlpha);
                half glowAlpha = saturate((fillM * 0.35h + sweepM * 0.55h + frontM * 0.85h + borderM * 0.85h + detailM * 0.50h + haloM * 0.45h + safeM * 0.55h) * masterAlpha);

                half3 outRgb = (_Color.rgb * 0.08h) * dangerBackAlpha + (_SafeTint.rgb * 0.08h) * safeBackAlpha + glowRgb;
                half outAlpha = saturate(backAlpha + glowAlpha * 0.18h);

                outRgb = MixFogColor(outRgb, half3(0.0h, 0.0h, 0.0h), IN.fogFactor);
                half fogKeep = MixFogColor(half3(1.0h, 1.0h, 1.0h), half3(0.0h, 0.0h, 0.0h), IN.fogFactor).x;
                outAlpha *= fogKeep;

                clip(max(outAlpha, max(outRgb.r, max(outRgb.g, outRgb.b))) - 0.002h);
                return half4(outRgb, outAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
