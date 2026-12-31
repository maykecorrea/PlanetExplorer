Shader "PlanetDiscover/VFX/SpaceThrusterPlume"
{
    // AAA URP 6000.7 volumetric supersonic thruster plume shader (SRP Batcher compatible).
    // Exhaust mesh convention: local -Y axis (uv.y = 0 at nozzle throat -> 1 at exhaust tip).
    // Outer/inner concentric plume layering uses additive SrcAlpha One, ZWrite Off, Cull Off.
    Properties
    {
        _NoiseTex ("Plasma Turbulence Noise (R=fBM, G=Streak, B=Shear)", 2D) = "white" {}
        _FlowTex ("Curl Flow Map (RG)", 2D) = "gray" {}
        [HDR] _CoreColor ("White-Hot Core HDR", Color) = (2.8, 3.4, 4.0, 1.0)
        [HDR] _OuterColor ("Outer Plasma HDR", Color) = (0.16, 1.85, 2.80, 1.0)
        [HDR] _BoostColor ("Boost / Warp Overdrive HDR", Color) = (2.80, 1.65, 0.35, 1.0)
        [HDR] _FuelColor ("Fuel Wake Tint HDR", Color) = (0.20, 0.42, 2.05, 1.0)
        [HDR] _BoostWakeColor ("Boost Wake HDR", Color) = (0.88, 0.24, 2.15, 1.0)
        [HDR] _BoostCoreColor ("Boost Core HDR", Color) = (2.25, 3.45, 4.15, 1.0)
        [HDR] _MachColor ("Mach Diamond Boost HDR", Color) = (3.40, 2.35, 0.85, 1.0)
        _FuelOverride ("Fuel Color Override Blend (0..1)", Range(0.0, 1.0)) = 0.0
        _Throttle ("Throttle (0..1.5)", Range(0.0, 1.6)) = 1.0
        _BoostBlend ("Boost / Warp Color Blend", Range(0.0, 1.0)) = 0.0
        _ScrollSpeed ("Plasma Flow Speed", Float) = 6.5
        _MachCount ("Mach Diamond Count", Range(1.0, 8.0)) = 4.0
        _FresnelPower ("Edge Softness (Fresnel)", Range(0.5, 5.0)) = 1.9
        _DepthFadeDistance ("Nozzle Depth Fade Distance (m)", Range(0.05, 6.0)) = 0.55
        _HeatHazeStrength ("Exhaust Heat-Haze Distortion", Range(0.0, 0.04)) = 0.010
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 1.0
        _SoftCap ("ACES HDR Soft Cap (0..1)", Range(0.0, 1.0)) = 0.62
        _HasNoiseTex ("Has Real Noise Pack (0/1)", Float) = 1.0
        _CoreClampRadius ("Throat Tightness", Range(1.2, 4.5)) = 2.4
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_SpaceThrusterPlume"
            Tags { "LightMode" = "UniversalForward" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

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
                float3 normalWS    : TEXCOORD0;
                float3 viewDirWS   : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float4 screenPos   : TEXCOORD3;
                float  eyeDepth    : TEXCOORD4;
                half4  color       : COLOR;
            };

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_FlowTex);
            SAMPLER(sampler_FlowTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                float4 _FlowTex_ST;
                half4  _CoreColor;
                half4  _OuterColor;
                half4  _BoostColor;
                half4  _FuelColor;
                half4  _BoostWakeColor;
                half4  _BoostCoreColor;
                half4  _MachColor;
                half   _FuelOverride;
                half   _Throttle;
                half   _BoostBlend;
                float  _ScrollSpeed;
                float  _MachCount;
                half   _FresnelPower;
                float  _DepthFadeDistance;
                float  _HeatHazeStrength;
                half   _Alpha;
                half   _SoftCap;
                half   _HasNoiseTex;
                half   _CoreClampRadius;
            CBUFFER_END

            float SoftAcesScalar(float x, float knee, float ceilVal)
            {
                if (x <= knee)
                {
                    return x;
                }
                float excess = x - knee;
                float head = max(ceilVal - knee, 0.05);
                float t = excess * (1.0 + 0.35 * excess / head);
                return knee + head * (t / (head + t));
            }

            // Hue-preserving ACES HDR shoulder rolloff: prevents 4-9 stacked nozzles + overdrive
            // from blowing out to flat white smears while retaining vivid saturation & crisp bloom cores.
            half3 ApplySoftAcesShoulder(half3 hdrRgb, half softCap)
            {
                float3 c = clamp((float3)hdrRgb, 0.0, 64.0);
                float sc = saturate((float)softCap);
                if (sc <= 0.001)
                {
                    return (half3)c;
                }

                float knee = lerp(1.50, 0.72, sc);
                float ceilVal = 12.0 / (1.0 + sc * 5.2);

                float peak = max(c.r, max(c.g, c.b));
                if (peak <= 0.0001)
                {
                    return half3(0.0h, 0.0h, 0.0h);
                }

                float mappedPeak = SoftAcesScalar(peak, knee, ceilVal);
                float3 huePure = c * (mappedPeak / peak);

                // Tiny incandescent per-channel shoulder kiss only on extreme shock-core spikes
                float3 perChannel = float3(
                    SoftAcesScalar(c.r, knee, ceilVal),
                    SoftAcesScalar(c.g, knee, ceilVal),
                    SoftAcesScalar(c.b, knee, ceilVal));
                float hotKiss = smoothstep(2.4, 6.5, peak) * 0.14;
                return (half3)max(lerp(huePure, perChannel, hotKiss), 0.0);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float axial = saturate(IN.uv.y); // 0 = nozzle throat, 1 = exhaust tip
                float throttle01 = saturate((float)_Throttle);
                float boost = saturate((float)_BoostBlend);

                // Acoustic plasma flutter anchored cleanly at the nozzle lip (zero rim wobble),
                // intensifying downstream during high throttle & warp overdrive.
                float t = _Time.y;
                float lipAnchor = smoothstep(0.0, 0.22, axial) * (0.45 + 0.55 * axial);
                float flutterAmp = 0.036 + boost * 0.034;
                float flutter = (sin(t * (48.0 + boost * 24.0) + axial * 16.0) * flutterAmp
                               + sin(t * (81.0 + boost * 36.0) - axial * 25.0) * (flutterAmp * 0.54))
                    * lipAnchor * throttle01;
                posOS.x *= (1.0 + flutter);
                posOS.z *= (1.0 + flutter);

                float3 posWS = TransformObjectToWorld(posOS);
                float4 posHCS = TransformWorldToHClip(posWS);
                OUT.positionHCS = posHCS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(posHCS);
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = (dot(IN.normalWS, IN.normalWS) > 1e-6) ? normalize(IN.normalWS) : float3(0.0, 0.0, 1.0);
                float3 v = (dot(IN.viewDirWS, IN.viewDirWS) > 1e-6) ? normalize(IN.viewDirWS) : float3(0.0, 0.0, 1.0);

                // Soft volumetric cylinder falloff + axial aft-cone so straight-behind (0-30 deg) view stays rich and luminous
                half facing = saturate((half)abs(dot(n, v)));
                float3 axisWS = TransformObjectToWorldDir(float3(0.0, -1.0, 0.0), true);
                half axisAlign = saturate((half)abs(dot(axisWS, v)));
                half aftCone = (half)smoothstep(0.18, 0.92, axisAlign);
                half softFresnel = max(0.5h, _FresnelPower * 0.72h);
                half radialSoft = pow(max(facing, 0.0001h), softFresnel);

                float axial = saturate(IN.uv.y); // 0 at nozzle -> 1 at tip
                float t = _Time.y;
                float throttleF = max(0.0, (float)_Throttle);
                float boostF = saturate((float)_BoostBlend);
                float fuelF = saturate((float)_FuelOverride);
                float hasRealNoise = saturate((float)_HasNoiseTex);
                float flow = _ScrollSpeed * (0.78 + throttleF * 0.65 + boostF * 0.85);

                // Curl flow advection from tex_vfx_noise_pack_b (RG centered at 0.5; gray fallback = zero warp)
                float2 flowUv = TRANSFORM_TEX(float2(IN.uv.x * 2.0, axial * 1.30 - t * flow * 0.60), _FlowTex);
                float2 curlVec = ((float2)SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, flowUv).rg * 2.0 - 1.0) * hasRealNoise;
                float warpFbm = 0.085 + 0.055 * axial + 0.030 * boostF;
                float warpShear = 0.070 + 0.050 * axial + 0.025 * boostF;
                float warpStreak = 0.055 + 0.060 * axial + 0.028 * boostF;

                // Noise Pack A sampling:
                // - R channel: volumetric isotropic fBM
                // - B channel: fine shear turbulence / cellular edge detail
                // - G channel: anisotropic supersonic plasma streaks (elongated along X in PNG, so swap axial->X, u->Y)
                float2 fbmUv = TRANSFORM_TEX(float2(IN.uv.x * 2.0 + t * (0.34 + boostF * 0.30) + curlVec.x * warpFbm,
                                                    axial * 1.45 - t * flow + curlVec.y * warpFbm), _NoiseTex);
                float2 shearUv = TRANSFORM_TEX(float2(IN.uv.x * 3.0 - t * (0.28 + boostF * 0.25) - curlVec.y * warpShear,
                                                      axial * 2.55 - t * flow * 1.62 + curlVec.x * warpShear), _NoiseTex);
                float2 streakUv1 = TRANSFORM_TEX(float2(axial * 0.85 - t * flow * 1.38 + curlVec.x * 0.040,
                                                        IN.uv.x * 3.0 + t * 0.14 + curlVec.y * warpStreak), _NoiseTex);
                float2 streakUv2 = TRANSFORM_TEX(float2(axial * 1.50 - t * flow * 2.10 - curlVec.x * 0.032,
                                                        IN.uv.x * 5.0 - t * 0.18 - curlVec.y * (warpStreak * 0.72)), _NoiseTex);

                half4 pack1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, fbmUv);
                half4 pack2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, shearUv);
                half nFbmA = pack1.r;
                half nFbmB = pack2.r;
                half nShearMix = pack1.b * 0.42h + pack2.b * 0.58h;
                half nStreakA = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, streakUv1).g;
                half nStreakB = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, streakUv2).g;

                // Seamless procedural fallback when _HasNoiseTex == 0 or default white texture is bound
                half isWhiteFallback = smoothstep(0.985h, 0.999h, min(min(nFbmA, nFbmB), min(nStreakA, pack2.b)));
                half useProcedural = max(1.0h - (half)hasRealNoise, isWhiteFallback);

                float pFbm = 0.5
                    + 0.28 * sin((IN.uv.x * 2.0 + axial * 1.8) * 6.2831853 - t * (flow * 1.9))
                    + 0.22 * cos((IN.uv.x * 3.0 - axial * 2.6) * 6.2831853 - t * (flow * 2.6));
                float pStreak = 0.5
                    + 0.30 * sin((IN.uv.x * 6.0 + axial * 0.65) * 6.2831853 - t * (flow * 1.4))
                    + 0.20 * cos((IN.uv.x * 10.0 - axial * 0.95) * 6.2831853 - t * (flow * 2.3));
                float pShear = 0.5
                    + 0.30 * sin((IN.uv.x * 5.0 - axial * 3.4) * 6.2831853 - t * (flow * 3.2))
                    + 0.20 * cos((IN.uv.x * 7.0 + axial * 4.2) * 6.2831853 - t * (flow * 4.1));

                half fbmTex = saturate(nFbmA * 0.56h + nFbmB * 0.44h);
                half streakContrast = pow(max(saturate(nStreakA * 0.58h + nStreakB * 0.42h), 0.0001h), 1.35h);
                half fbmMix = lerp(fbmTex, (half)saturate(pFbm), useProcedural);
                half streakMix = lerp(streakContrast, pow(max((half)saturate(pStreak), 0.0001h), 1.45h), useProcedural);
                half shearMix = lerp(saturate(nShearMix), (half)saturate(pShear), useProcedural);
                half turb = saturate(fbmMix * 0.42h + streakMix * 0.40h + shearMix * 0.24h);

                half axialFill = aftCone * (half)(0.66 - 0.28 * axial) * (0.70h + 0.30h * turb);
                half radialSoftEff = saturate(radialSoft + axialFill * (1.0h - 0.45h * radialSoft));
                half facingEff = max(facing, aftCone * (half)(0.80 - 0.22 * axial));

                // Magnetic-confinement helical plasma filaments warped gently by curl + fBM
                float swirlWarp = ((float)fbmMix - 0.5) * 0.32 + curlVec.y * 0.14;
                float helixA = sin((IN.uv.x * 2.0 + axial * 2.25 + swirlWarp) * 6.2831853 - t * (10.5 + boostF * 9.0)) * 0.5 + 0.5;
                float helixB = sin((IN.uv.x * 3.0 - axial * 2.85 - swirlWarp * 0.8) * 6.2831853 - t * (13.4 + boostF * 10.5)) * 0.5 + 0.5;
                half helix = pow(max(saturate((half)(helixA * 0.56 + helixB * 0.44)), 0.0001h), 2.8h)
                           * (0.65h + 0.35h * streakMix)
                           * (1.0h - (half)axial * 0.58h);

                // Smooth nozzle entry + ionized streak-eroded tail fade (no blunt cone cutoff)
                half nozzleEntry = (half)smoothstep(0.0, 0.048, axial);
                half tailFade = pow(max(saturate(1.0h - (half)axial), 0.0001h), lerp(1.58h, 1.24h, (half)boostF));
                half tailErosion = lerp(1.0h, saturate(0.45h + streakMix * 0.65h + fbmMix * 0.40h), (half)smoothstep(0.32, 0.96, axial));
                half axialMask = nozzleEntry * tailFade * tailErosion;

                // Soft _CameraDepthTexture nozzle fade where exhaust pierces thruster bell/hull geometry
                float2 screenUV = clamp(IN.screenPos.xy / max(0.0001, IN.screenPos.w), 0.001, 0.999);
                half depthFade = 1.0h;
                float sceneDiff = 999.0;
                if (max(_ScaledScreenParams.x, 1.0) > 8.0)
                {
                    float rawDepth = SampleSceneDepth(screenUV);
                    if (rawDepth > 0.0 && rawDepth < 1.0)
                    {
                        float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                        sceneDiff = sceneEye - IN.eyeDepth;
                        depthFade = (half)saturate(sceneDiff / max(0.05, _DepthFadeDistance));
                    }
                }

                // Prandtl-Meyer supersonic Mach shock diamonds:
                // Underexpanded high-throttle exhaust elongates cell spacing; oblique X-shocks intersect at
                // razor-crisp compression cusps along the centerline with subtle acoustic shimmer.
                float machFreq = max(1.2, _MachCount * lerp(1.18, 0.88, saturate(throttleF * 0.65)) + boostF * 0.85);
                float acousticJitter = sin(t * 34.0 + axial * 11.0) * 0.022 * saturate(throttleF);
                float cellCoord = axial * machFreq - t * (1.85 + boostF * 1.65) + acousticJitter;
                float ds = abs(frac(cellCoord) - 0.5) * 2.0;

                float radialOut = 1.0 - (float)facingEff;
                float obliqueOffset = radialOut * (0.28 + 0.08 * boostF);
                float dFwd = abs(frac(cellCoord - obliqueOffset) - 0.5) * 2.0;
                float dBwd = abs(frac(cellCoord + obliqueOffset) - 0.5) * 2.0;

                half machCore = exp(-(half)(ds * ds) * lerp(140.0h, 96.0h, (half)boostF))
                              * pow(max(facingEff, 0.0001h), lerp(3.4h, 2.8h, (half)boostF));
                half machBody = exp(-(half)(ds * ds) * lerp(30.0h, 21.0h, (half)boostF))
                              * pow(max(facingEff, 0.0001h), 2.3h);
                half obliqueGate = pow(max(facingEff, 0.0001h), 1.85h)
                                 * (1.0h - (half)smoothstep(0.0, 0.85, radialOut));
                half machOblique = (exp(-(half)(dFwd * dFwd) * 95.0h) + exp(-(half)(dBwd * dBwd) * 95.0h))
                                 * 0.42h * obliqueGate;

                half machDecay = exp(-(half)axial * lerp(2.10h, 1.42h, (half)boostF))
                               * (half)smoothstep(0.03, 0.11, axial);
                half machThrottle = (half)smoothstep(0.14, 0.52, throttleF);
                half machFlowShimmer = 0.78h + 0.30h * streakMix + 0.18h * fbmMix;
                half machCoreStr = machCore * 1.45h * machDecay * machThrottle * machFlowShimmer;
                half machFlankStr = (machBody * 0.48h + machOblique * 0.72h) * machDecay * machThrottle * machFlowShimmer;
                half machTotal = machCoreStr + machFlankStr;

                // Tightly clamped throat glow so combustion stays cleanly inside the nozzle lip
                half throatTightness = max(1.2h, _CoreClampRadius);
                half coreMask = pow(max(facingEff, 0.0001h), max(throatTightness, lerp(2.6h, 3.4h, (half)boostF)))
                              * pow(max(saturate(1.0h - (half)axial * 1.12h), 0.0001h), 1.48h)
                              * (0.76h + 0.34h * streakMix);
                half throatGlow = pow(max(facingEff, 0.0001h), throatTightness)
                                * exp(-(half)axial * 6.2h)
                                * (half)smoothstep(0.0, 0.032, axial);

                // Parameterized fuel/core/wake colors with cool/hot blackbody shift across shock cells
                half3 fuelOuter = lerp(_OuterColor.rgb, _FuelColor.rgb, (half)(fuelF * 0.82));
                half3 outerHue = lerp(fuelOuter, _BoostColor.rgb, (half)(boostF * 0.78));
                half3 deepWakeHue = lerp(_FuelColor.rgb, _BoostWakeColor.rgb, (half)boostF);
                half3 rimHue = lerp(outerHue, deepWakeHue, saturate((half)axial * 0.92h));
                half3 coreHue = lerp(_CoreColor.rgb, _BoostCoreColor.rgb, (half)(boostF * 0.45));
                half3 machTarget = lerp(_MachColor.rgb, _FuelColor.rgb * 1.35h, (half)(fuelF * 0.55));
                half3 machHotHue = lerp(coreHue, machTarget, saturate((half)(boostF * 0.58) * (0.72h + 0.28h * (half)axial)));
                half3 machCoolBase = lerp(outerHue, coreHue, 0.48h);
                half3 machCoolHue = lerp(machCoolBase, lerp(outerHue, machTarget, 0.72h), (half)boostF);

                half3 plasmaRgb = rimHue * (0.40h + 0.52h * fbmMix + 0.72h * streakMix + 0.24h * shearMix + helix * (0.58h + (half)(boostF * 0.42)));
                plasmaRgb += coreHue * (coreMask * 0.92h + throatGlow * 1.05h);
                plasmaRgb += machCoolHue * (machFlankStr * (1.20h + (half)(boostF * 0.50)));
                plasmaRgb += machHotHue * (machCoreStr * (1.45h + (half)(boostF * 0.65)));
                plasmaRgb *= (0.54h + 0.54h * saturate((half)(throttleF * 0.82)));

                // Safe signed luminance-preserving refractive heat-haze shimmer (never negative, skybox-safe)
                half3 hazeShimmer = half3(0.0h, 0.0h, 0.0h);
                if (max(_ScaledScreenParams.x, 1.0) > 8.0 && _HeatHazeStrength > 0.0002 && sceneDiff > 0.05)
                {
                    float2 edgeGuard = smoothstep(0.0, 0.04, screenUV) * smoothstep(0.0, 0.04, 1.0 - screenUV);
                    float2 rawDistort = curlVec * 0.85 + float2((float)fbmMix - 0.5, (float)shearMix - 0.5) * 0.42;
                    float2 hazeOff = rawDistort * (_HeatHazeStrength * (0.45 + axial * 0.75) * saturate(throttleF)) * edgeGuard;
                    half3 baseBg = SampleSceneColor(clamp(screenUV, 0.002, 0.998));
                    half3 warpBg = SampleSceneColor(clamp(screenUV + hazeOff, 0.002, 0.998));

                    half lumBase = max(dot(baseBg, half3(0.2126h, 0.7152h, 0.0722h)), 0.0h);
                    half lumWarp = max(dot(warpBg, half3(0.2126h, 0.7152h, 0.0722h)), 0.0h);
                    half3 refractDelta = warpBg - baseBg;
                    half3 signedSoft = refractDelta / (1.0h + abs(refractDelta) * 1.25h);
                    half symMag = abs(lumWarp - lumBase) / (1.0h + abs(lumWarp - lumBase) * 1.50h);
                    half3 chromaRef = (lumWarp > lumBase)
                        ? (warpBg / max(lumWarp, 0.05h))
                        : (baseBg / max(lumBase, 0.05h));
                    half3 refractTint = lerp(half3(symMag, symMag, symMag), clamp(chromaRef, 0.0h, 2.0h) * symMag, 0.35h);
                    half spaceFloor = smoothstep(0.004h, 0.07h, max(lumBase, lumWarp) + symMag * 2.0h);
                    half3 refractRgb = max(signedSoft * 0.40h + refractTint * 0.60h, half3(0.0h, 0.0h, 0.0h));
                    hazeShimmer = min(refractRgb, half3(0.75h, 0.75h, 0.75h))
                                * (half)(0.32 * (float)axialMask * (float)radialSoftEff * (float)depthFade)
                                * spaceFloor;
                }

                half3 finalRgb = ApplySoftAcesShoulder(max(plasmaRgb * IN.color.rgb + hazeShimmer, half3(0.0h, 0.0h, 0.0h)), _SoftCap);
                half alpha = saturate((radialSoftEff * (0.34h + 0.56h * turb + helix * 0.32h) + machTotal * 0.46h + throatGlow * 0.32h)
                                      * axialMask * depthFade * _Alpha * IN.color.a);
                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
