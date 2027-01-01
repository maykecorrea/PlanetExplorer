Shader "PlanetDiscover/VFX/HangarJetTurbineIdle"
{
    Properties
    {
        _NoiseTex ("Plasma Turbulence Pack (R=fBM G=Streak B=Fine)", 2D) = "white" {}
        _FlowTex ("Curl Flow Map (RG)", 2D) = "gray" {}
        [HDR] _CoreColor ("Ion Core HDR", Color) = (0.32, 1.58, 3.05, 1.0)
        [HDR] _OuterColor ("Primary Ion Plasma HDR", Color) = (0.05, 0.78, 2.42, 1.0)
        [HDR] _WakeColor ("Deep Sapphire Wake HDR", Color) = (0.02, 0.22, 1.28, 1.0)
        [HDR] _MachColor ("Mach Shock Diamond HDR", Color) = (0.26, 1.88, 3.25, 1.0)
        _LayerMode ("0=TurbineIris, 1=IdlePlume, 2=HeatHazeCone", Float) = 1.0
        _FlameStyle ("0=AfterburnerJet, 1=SolarPlasma, 2=IonCryo, 3=VoltaicStorm, 4=AbyssalVoid", Float) = 2.0
        _IdleIntensity ("Idle Breathing Intensity", Range(0.0, 2.8)) = 0.85
        _SpinSpeed ("Turbine Spin / Flow Speed", Float) = 3.8
        _BladeCount ("Turbine Fan Blades", Range(4.0, 24.0)) = 14.0
        _MachCount ("Standing Mach Diamonds", Range(1.0, 7.0)) = 3.2
        _FresnelPower ("Silhouette Edge Softness", Range(0.6, 5.0)) = 2.1
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 0.85
        _RecessDepth ("Cavity Parallax Depth", Range(0.0, 0.85)) = 0.42
        _Seed ("Per-Nozzle Phase Seed", Float) = 0.0
        _HasNoiseTex ("Has Real Noise Pack (0/1)", Float) = 1.0
        _Throttle ("Throttle (0..2)", Range(0.0, 2.0)) = 1.0
        _BoostBlend ("Afterburner Boost Blend", Range(0.0, 1.0)) = 0.0
        _DepthFadeDistance ("Nozzle Depth Fade (m)", Range(0.02, 2.5)) = 0.18
        _ToneMapRollOff ("ACES Soft Clip (0=HDR, 1=LDR Stage)", Range(0.0, 1.0)) = 0.0
        _RefractEnabled ("Heat Refraction Enabled (0/1)", Float) = 0.0
        _RefractStrength ("Heat Refraction Strength", Range(0.0, 0.025)) = 0.005
        [HideInInspector] _SrcBlend ("Src Blend", Float) = 5.0
        [HideInInspector] _DstBlend ("Dst Blend", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+18"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_HangarJetTurbineIdle"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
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
                float3 positionWS  : TEXCOORD3;
                float4 screenPos   : TEXCOORD4;
                float  eyeDepth    : TEXCOORD5;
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
                half4  _WakeColor;
                half4  _MachColor;
                float  _LayerMode;
                float  _FlameStyle;
                half   _IdleIntensity;
                float  _SpinSpeed;
                float  _BladeCount;
                float  _MachCount;
                half   _FresnelPower;
                half   _Alpha;
                float  _RecessDepth;
                float  _Seed;
                half   _HasNoiseTex;
                half   _Throttle;
                half   _BoostBlend;
                float  _DepthFadeDistance;
                half   _ToneMapRollOff;
                half   _RefractEnabled;
                float  _RefractStrength;
                float  _SrcBlend;
                float  _DstBlend;
            CBUFFER_END

            half3 ApplyAcesSoftClip(half3 hdr, half strength)
            {
                float3 x = max((float3)hdr, float3(0.0, 0.0, 0.0));
                float3 mapped = (x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14);
                return (half3)lerp(x, saturate(mapped), saturate((float)strength));
            }

            float3 SafeNormalize(float3 vec, float3 fallbackDir)
            {
                float lenSq = dot(vec, vec);
                return (lenSq > 1e-8) ? (vec * rsqrt(lenSq)) : fallbackDir;
            }

            half ComputeDepthFade(float4 screenPos, float eyeDepth, float fadeDist, out float sceneDiff)
            {
                sceneDiff = 999.0;
                if (max(_ScaledScreenParams.x, 1.0) <= 8.0)
                    return 1.0h;

                float2 screenUV = clamp(screenPos.xy / max(0.0001, screenPos.w), 0.001, 0.999);
                float rawDepth = SampleSceneDepth(screenUV);
                if (rawDepth > 0.0 && rawDepth < 1.0)
                {
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    sceneDiff = sceneEye - eyeDepth;
                    return (half)saturate(sceneDiff / max(0.02, fadeDist));
                }
                return 1.0h;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float t = _Time.y + _Seed;
                float throtScale = 0.70 + 0.30 * saturate((float)_Throttle) + 0.45 * saturate((float)_BoostBlend);

                // Plume mesh extends along -Z (radial in X and Y).
                if (_LayerMode > 0.5 && _LayerMode < 1.5)
                {
                    float axial = saturate(IN.uv.y);
                    float isJet = (_FlameStyle < 1.5 || _FlameStyle > 3.5) ? 1.0 : 0.65;
                    float amp = (0.032 + 0.020 * sin(t * 14.5)) * isJet * throtScale;
                    float flutter = (sin(t * (42.0 + (float)_BoostBlend * 18.0) + axial * 17.0) * amp
                                   + sin(t * (73.0 + (float)_BoostBlend * 28.0) - axial * 25.0) * (amp * 0.48)) * axial;
                    posOS.x *= (1.0 + flutter);
                    posOS.y *= (1.0 + flutter);
                }
                else if (_LayerMode >= 1.5)
                {
                    float axial = saturate(IN.uv.y);
                    float shimmer = (sin(t * 13.0 + axial * 11.0) * 0.044
                                   + cos(t * 21.5 - axial * 18.0) * 0.022) * axial * throtScale;
                    posOS.x *= (1.0 + shimmer);
                    posOS.y *= (1.0 + shimmer);
                }

                float3 posWS = TransformObjectToWorld(posOS);
                float4 posHCS = TransformWorldToHClip(posWS);
                OUT.positionHCS = posHCS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                OUT.positionWS = posWS;
                OUT.screenPos = ComputeScreenPos(posHCS);
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                OUT.color = IN.color;
                return OUT;
            }

            half4 fragTurbineIris(Varyings IN, float t)
            {
                // Dual-stage recessed carbon-titanium nozzle cavity with smooth feathered rim (zero hard discard aliasing).
                float2 p = IN.uv * 2.0 - 1.0;
                float rOuter = length(p);

                // Project onto orthonormalized object axes so non-uniform (r, r, 1) disc scale cannot distort parallax.
                float3 vWS = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS), float3(0.0, 0.0, -1.0));
                float3 axisX = TransformObjectToWorldDir(float3(1.0, 0.0, 0.0), true);
                float3 axisY = TransformObjectToWorldDir(float3(0.0, 1.0, 0.0), true);
                float3 axisZ = TransformObjectToWorldDir(float3(0.0, 0.0, 1.0), true);
                float3 vOS = float3(dot(vWS, axisX), dot(vWS, axisY), dot(vWS, axisZ));
                float vz = max(0.32, abs(vOS.z));
                float2 parallaxRay = clamp(vOS.xy / vz, -0.85, 0.85);
                float2 pInner = p - parallaxRay * (_RecessDepth * 0.52);
                float2 pDeep = p - parallaxRay * (_RecessDepth * 0.88);
                float r = length(pInner);
                float rDeep = length(pDeep);

                float ang = (dot(pInner, pInner) > 1e-8) ? atan2(pInner.y, pInner.x) : 0.0;
                float ang01 = ang * 0.15915494;
                float angDeep = (dot(pDeep, pDeep) > 1e-8) ? atan2(pDeep.y, pDeep.x) : 0.0;

                float throtF = max(0.0, (float)_Throttle);
                float boostF = saturate((float)_BoostBlend);
                float spinRate = _SpinSpeed * (0.85 + 0.42 * min(throtF, 2.0) + 0.65 * boostF);
                float breath = 0.88 + 0.08 * sin(t * 9.5) + 0.04 * sin(t * 23.0 + 1.1);

                // Seam-free analytic polar gradients derived from Cartesian pInner (prevents atan2 +/-PI mip seam).
                float2 dpDx = ddx(pInner);
                float2 dpDy = ddy(pInner);
                float invR2 = rcp(max(dot(pInner, pInner), 0.0064));
                float dAngDx = (-pInner.y * dpDx.x + pInner.x * dpDx.y) * invR2 * 0.15915494;
                float dAngDy = (-pInner.y * dpDy.x + pInner.x * dpDy.y) * invR2 * 0.15915494;
                float rSafe = max(r, 0.0001);
                float dRDx = dot(pInner, dpDx) / rSafe;
                float dRDy = dot(pInner, dpDy) / rSafe;

                // Continuous Cartesian flow warp from tex_vfx_noise_pack_b RG channels.
                float2 flowUv = TRANSFORM_TEX((pInner * 0.65 + float2(t * 0.09, -t * 0.07)), _FlowTex);
                float2 flowRaw = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, flowUv).rg * 2.0 - 1.0;
                float2 flowWarp = flowRaw * 0.048 * (float)_HasNoiseTex;

                float2 swirlUv1 = TRANSFORM_TEX((float2(ang01 * 2.0 + t * 0.28, r * 1.65 - t * 0.72) + flowWarp), _NoiseTex);
                float2 swirlUv2 = TRANSFORM_TEX((float2(ang01 * 3.0 - t * 0.21, r * 2.55 - t * 1.12) - flowWarp * 0.75), _NoiseTex);
                float2 grad1X = float2(dAngDx * 2.0, dRDx * 1.65) * _NoiseTex_ST.xy;
                float2 grad1Y = float2(dAngDy * 2.0, dRDy * 1.65) * _NoiseTex_ST.xy;
                float2 grad2X = float2(dAngDx * 3.0, dRDx * 2.55) * _NoiseTex_ST.xy;
                float2 grad2Y = float2(dAngDy * 3.0, dRDy * 2.55) * _NoiseTex_ST.xy;

                half nFbm;
                half nStreak;
                half nFine;
                if (_HasNoiseTex >= 0.5h)
                {
                    half3 p1 = SAMPLE_TEXTURE2D_GRAD(_NoiseTex, sampler_NoiseTex, swirlUv1, grad1X, grad1Y).rgb;
                    half3 p2 = SAMPLE_TEXTURE2D_GRAD(_NoiseTex, sampler_NoiseTex, swirlUv2, grad2X, grad2Y).rgb;
                    nFbm = saturate(p1.r * 0.56h + p2.r * 0.44h);
                    nStreak = pow(max(saturate(p1.g * 0.58h + p2.g * 0.52h), 0.0001h), 1.35h);
                    nFine = saturate(p1.b * 0.45h + p2.b * 0.55h);
                }
                else
                {
                    float trig1 = 0.5 + 0.28 * sin(ang * 4.0 + r * 7.5 - t * 2.8) + 0.22 * cos(ang * 7.0 - r * 11.0 + t * 2.1);
                    float trig2 = 0.5 + 0.30 * sin(ang * 9.0 - r * 5.0 - t * 3.4) + 0.20 * cos(ang * 5.0 + r * 9.0 - t * 2.5);
                    nFbm = (half)saturate(trig1);
                    nStreak = pow(max((half)saturate(trig2), 0.0001h), 1.35h);
                    nFine = (half)saturate(0.5 * (trig1 + trig2));
                }
                half swirl = saturate(nFbm * 0.46h + nStreak * 0.34h + nFine * 0.20h);

                // Multi-stage compressor blades, deeper counter-rotating stage, and counter-stator struts.
                float bladeInt = max(4.0, round(_BladeCount));
                float statorInt = max(4.0, round(bladeInt * 0.5));
                float rotorWave = sin(ang * bladeInt - t * spinRate * 1.45 + r * 4.2) * 0.5 + 0.5;
                float rotorDeepWave = sin(angDeep * (bladeInt * 0.75) + t * spinRate * 1.05 - rDeep * 3.6) * 0.5 + 0.5;
                float statorWave = sin(ang * statorInt + 0.25) * 0.5 + 0.5;
                float bladeZone = smoothstep(0.16, 0.28, r) * (1.0 - smoothstep(0.72, 0.90, r));
                float deepZone = smoothstep(0.10, 0.20, rDeep) * (1.0 - smoothstep(0.54, 0.68, rDeep));

                half rotorLit = (half)(0.05 + 0.95 * pow(max(rotorWave, 0.0001), 3.6));
                half rotorDeepLit = (half)(0.10 + 0.90 * pow(max(rotorDeepWave, 0.0001), 3.0));
                half bladesLit = lerp(1.0h, rotorLit, (half)bladeZone) * lerp(1.0h, rotorDeepLit, (half)(deepZone * 0.55));
                half statorStruts = lerp(1.0h, (half)(0.14 + 0.86 * pow(max(statorWave, 0.0001), 1.9)), (half)bladeZone);

                // Radial injector spray-bars recessed inside the afterburner ring.
                float sprayBar = pow(max(0.0001, sin(ang * 8.0 + 0.4)), 9.0)
                               * smoothstep(0.24, 0.36, r) * (1.0 - smoothstep(0.68, 0.82, r));

                // Inner barrel wall occlusion + smooth feathered outer lip (no discard aliasing).
                half wallMask = (half)(1.0 - smoothstep(0.66, 0.96, r));
                half outerClip = (half)(1.0 - smoothstep(0.92, 1.0, rOuter));
                half edgeFade = (half)(1.0 - smoothstep(0.76, 0.98, rOuter));
                half innerVis = wallMask * (half)smoothstep(0.0, 0.16, 1.0 - rOuter);
                half chamberMask = (half)(1.0 - smoothstep(0.64, 0.96, rOuter));

                // Deep carbon-titanium recessed barrel shadow with subtle liner ribs and warm/cool plasma wall bounce.
                float linerRib = 0.82 + 0.18 * sin(ang * 24.0 + r * 2.0);
                half3 carbonBase = half3(0.008h, 0.011h, 0.017h) * (half)linerRib;
                half3 deepChamber = carbonBase + _WakeColor.rgb * 0.032h;
                half barrelWall = (1.0h - wallMask) * (half)smoothstep(0.02, 0.24, 1.0 - rOuter);
                half wallBounce = barrelWall * (0.28h + 0.72h * swirl) * (half)linerRib;
                half3 bounceTint = lerp(_WakeColor.rgb, _OuterColor.rgb, 0.38h + 0.24h * nStreak);
                deepChamber += bounceTint * (wallBounce * (0.14h + 0.10h * (half)boostF));

                // Recessed annular plasma injector glow + deep central spinner core.
                half hubGlow = exp(-(half)(rDeep * rDeep) * 16.5h) * (0.76h + 0.24h * swirl) * innerVis;
                half dOuter = (half)(r - 0.64);
                half dInner = (half)(r - 0.41);
                half ringOuter = exp(-(dOuter * dOuter) * 115.0h) * (0.58h + 0.42h * swirl) * innerVis;
                half ringInner = exp(-(dInner * dInner) * 125.0h) * (0.48h + 0.40h * swirl) * innerVis;
                half outerBloom = (half)(1.0 - smoothstep(0.22, 0.86, r)) * (0.16h + 0.56h * swirl) * innerVis;

                // Ion ignition arcs dancing around the outer flameholder ring.
                float arcFreq = (_FlameStyle > 2.5 && _FlameStyle < 3.5) ? 5.0 : 3.0;
                float arcWave = sin(ang * arcFreq + t * (spinRate * 2.1) + (float)nFbm * 4.8) * 0.5 + 0.5;
                half sparkArc = pow(max((half)arcWave, 0.0001h), 11.0h) * ringOuter * (1.10h + 0.35h * (half)boostF);

                half throttleGain = lerp(0.55h, 1.0h, saturate((half)throtF))
                                  + max(0.0h, (half)(throtF - 1.0)) * 0.38h
                                  + (half)(boostF * 0.42);

                half3 fireGlow = _WakeColor.rgb * (outerBloom * 0.36h * (0.30h + 0.70h * bladesLit));
                fireGlow += _OuterColor.rgb * outerBloom * bladesLit * statorStruts * (0.72h + 0.32h * nStreak);
                fireGlow += lerp(_OuterColor.rgb, _CoreColor.rgb, 0.42h)
                          * (ringOuter * 0.70h * statorStruts + ringInner * bladesLit * 0.66h + (half)sprayBar * innerVis * 0.54h * statorStruts);
                fireGlow += _MachColor.rgb * sparkArc * 0.78h;
                fireGlow += _CoreColor.rgb * (hubGlow * 0.92h);
                fireGlow *= (half)(breath * (float)_IdleIntensity) * throttleGain;

                half glowMask = saturate(outerBloom * 0.46h + hubGlow * 0.94h + ringOuter * 0.84h + ringInner * 0.56h + (half)sprayBar * innerVis * 0.40h);
                half3 rgb = lerp(deepChamber, deepChamber + fireGlow, glowMask);
                rgb = ApplyAcesSoftClip(rgb * IN.color.rgb, _ToneMapRollOff);
                half alpha = saturate((chamberMask * 0.94h + ringOuter * 0.56h + hubGlow * 0.86h) * edgeFade * outerClip * _Alpha * IN.color.a);
                return half4(rgb, alpha);
            }

            half4 fragIdlePlume(Varyings IN, float t)
            {
                float3 n = SafeNormalize(IN.normalWS, float3(0.0, 0.0, 1.0));
                float3 v = SafeNormalize(IN.viewDirWS, float3(0.0, 0.0, -1.0));
                half facing = saturate((half)abs(dot(n, v)));
                // Exhaust axis is -Z in object space; non-uniform (r, r, plumeLen) scaling crushes inverse-transpose n.z near 0 deg aft.
                float3 axisWS = TransformObjectToWorldDir(float3(0.0, 0.0, -1.0), true);
                half axisAlign = saturate((half)abs(dot(axisWS, v)));
                half aftCone = (half)smoothstep(0.18, 0.92, axisAlign);
                half softFresnel = max(0.85h, _FresnelPower * 0.72h);
                half radialSoft = pow(max(facing, 0.0001h), softFresnel);

                float axial = saturate(IN.uv.y); // 0 = nozzle throat inside bell, 1 = exhaust tip
                float isCombustion = (_FlameStyle < 1.5 || _FlameStyle > 3.5) ? 1.0 : 0.35;
                float throtF = max(0.0, (float)_Throttle);
                float boostF = saturate((float)_BoostBlend);
                float breath = 0.86 + 0.09 * sin(t * 9.2) + 0.05 * sin(t * 24.5 + 0.9) + 0.03 * sin(t * 43.0);
                float flow = _SpinSpeed * (1.05 + 0.34 * min(throtF, 2.0) + 0.65 * boostF + 0.32 * isCombustion);

                // Curl-flow warp from tex_vfx_noise_pack_b RG (integer u frequency preserves 0/1 seam continuity).
                float2 flowUv = TRANSFORM_TEX((float2(IN.uv.x * 2.0 + t * 0.14, axial * 1.15 - t * flow * 0.42)), _FlowTex);
                float2 flowRaw = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, flowUv).rg * 2.0 - 1.0;
                float2 flowWarp = flowRaw * (0.042 + 0.052 * axial + 0.024 * boostF) * (float)_HasNoiseTex;

                // R=fBM volumetric density, B=fine micro-turbulence; G streaks run horizontally in texture space (|dy|/|dx|=6.52x),
                // so swap (axial -> X, integer-tiled u -> Y) for crisp axial supersonic plasma filaments with zero seam.
                float2 uvFbm = TRANSFORM_TEX((float2(IN.uv.x * 2.0 + t * 0.34, axial * 1.45 - t * flow * 0.88) + flowWarp), _NoiseTex);
                float2 uvFine = TRANSFORM_TEX((float2(IN.uv.x * 4.0 - t * 0.28, axial * 2.65 - t * flow * 1.48) - flowWarp * 0.72), _NoiseTex);
                float2 uvStreak1 = TRANSFORM_TEX((float2(axial * 0.92 - t * flow * 1.72, IN.uv.x * 2.0 + t * 0.10) + float2(flowWarp.y * 0.85, flowWarp.x * 0.35)), _NoiseTex);
                float2 uvStreak2 = TRANSFORM_TEX((float2(axial * 0.62 - t * flow * 1.18, IN.uv.x * 1.0 - t * 0.08) - float2(flowWarp.y * 0.60, flowWarp.x * 0.25)), _NoiseTex);

                half n1Eff;
                half n2Eff;
                half fineEff;
                half streakEff;
                if (_HasNoiseTex >= 0.5h)
                {
                    half3 pack1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvFbm).rgb;
                    half3 pack2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvFine).rgb;
                    half g1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvStreak1).g;
                    half g2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvStreak2).g;
                    n1Eff = pack1.r;
                    n2Eff = pack2.r;
                    fineEff = saturate(pack1.b * 0.48h + pack2.b * 0.52h);
                    streakEff = pow(max(saturate((g1 * 0.62h + g2 * 0.46h) * 1.12h), 0.0001h), 1.45h);
                }
                else
                {
                    float trigTurb = 0.5
                        + 0.28 * sin((IN.uv.x * 3.0 + axial * 2.2) * 6.2831853 - t * (flow * 2.2))
                        + 0.22 * cos((IN.uv.x * 5.0 - axial * 3.4) * 6.2831853 - t * (flow * 3.1));
                    float trigStreak = 0.5
                        + 0.30 * sin((IN.uv.x * 6.0 + axial * 0.9) * 6.2831853 - t * (flow * 2.8))
                        + 0.20 * cos((IN.uv.x * 4.0 - axial * 1.2) * 6.2831853 - t * (flow * 2.3));
                    n1Eff = (half)saturate(trigTurb);
                    n2Eff = (half)saturate(1.0 - trigTurb);
                    fineEff = (half)saturate(trigTurb * 0.5 + trigStreak * 0.5);
                    streakEff = pow(max((half)saturate(trigStreak), 0.0001h), 1.45h);
                }
                half turb = saturate(n1Eff * 0.38h + n2Eff * 0.34h + fineEff * 0.28h);

                half axialFill = aftCone * (half)(0.68 - 0.30 * axial) * (0.70h + 0.30h * turb);
                half radialSoftEff = saturate(radialSoft + axialFill * (1.0h - 0.45h * radialSoft));
                half facingEff = max(facing, aftCone * (half)(0.80 - 0.24 * axial));

                // Helical ion plasma ribbons sheared along the supersonic envelope.
                float tonguePhase = (IN.uv.x * 3.0 + axial * 1.65) * 6.2831853 - t * (7.5 + 4.0 * isCombustion + 3.5 * boostF) + ((float)n1Eff - 0.5) * 2.2;
                float tonguePhaseB = (IN.uv.x * 4.0 - axial * 2.45) * 6.2831853 - t * (10.5 + 5.0 * isCombustion + 4.5 * boostF) - ((float)n2Eff - 0.5) * 1.9;
                half tongue = pow(max((half)(sin(tonguePhase) * 0.5 + 0.5) * 0.58h + (half)(sin(tonguePhaseB) * 0.5 + 0.5) * 0.42h, 0.0001h), 2.2h);

                // Soft bell entry eliminates any hard ring cutting across the nozzle lip.
                half raggedCut = lerp(1.0h, saturate(0.45h + turb * 0.65h + streakEff * 0.32h + tongue * 0.36h - (half)(axial * 0.55)), (half)isCombustion);
                half nozzleEntry = (half)smoothstep(0.0, 0.14, axial);
                half tailFade = pow(max(saturate(1.0h - (half)axial), 0.0001h), lerp(1.68h, 1.32h, saturate((half)boostF + (half)isCombustion * 0.35h)));
                half axialMask = nozzleEntry * tailFade * raggedCut;

                float sceneDiff;
                half depthFade = ComputeDepthFade(IN.screenPos, IN.eyeDepth, _DepthFadeDistance, sceneDiff);

                // Prandtl-Meyer supersonic Mach shock diamond train (tight pow 7.0 compression nodes + oblique cone edge).
                float machFreq = _MachCount * (0.94 + 0.16 * min(throtF, 1.8) + 0.32 * boostF);
                float machCoord = pow(max(axial, 0.0001), 0.92);
                float machPhase = machCoord * machFreq * 6.2831853 - t * (6.2 + 5.5 * boostF);
                float machCusp = abs(cos(machPhase * 0.5));
                float machWaveSharp = cos(machPhase) * 0.5 + 0.5;
                float diamondCell = machWaveSharp * 0.72 + machCusp * machCusp * 0.28;
                half machEnvelope = (half)(smoothstep(0.06, 0.18, axial) * (1.0 - smoothstep(0.24, 0.88, axial)));
                half machNodeCore = pow(max((half)diamondCell, 0.0001h), 7.0h);
                half machOblique = pow(max((half)machWaveSharp, 0.0001h), 3.6h) * pow(max(1.0h - abs(facingEff - 0.55h) * 1.9h, 0.0001h), 2.5h) * 0.32h;
                half machThrottle = saturate(0.45h + 0.55h * (half)throtF + 0.50h * (half)boostF);
                half machDiamond = (machNodeCore + machOblique) * pow(max(facingEff, 0.0001h), 2.2h) * machEnvelope * machThrottle;
                float shockShift = sin(machPhase) * 0.5 + 0.5;
                half3 machTint = lerp(_MachColor.rgb, _CoreColor.rgb, saturate((half)axial * 0.42h + (half)shockShift * 0.28h + 0.08h));

                // Extra voltaic arc filaments for lightning-lance style (FlameStyle == 3).
                half voltaicCrack = 0.0h;
                if (_FlameStyle > 2.5 && _FlameStyle < 3.5)
                {
                    float bolt = abs(sin((IN.uv.x * 6.0 + (float)n1Eff * 3.2 + (float)streakEff * 0.9) * 3.1415926 - t * 18.0));
                    voltaicCrack = pow(max(1.0h - (half)bolt, 0.0001h), 9.5h) * (1.0h - (half)axial * 0.42h);
                }

                // Core spine + recessed throat bloom + stratified shear wake.
                half coreMask = pow(max(facingEff, 0.0001h), lerp(2.35h, 2.85h, (half)boostF)) * pow(max(saturate(1.0h - (half)axial * 1.15h), 0.0001h), 1.38h);
                half throatGlow = pow(max(facingEff, 0.0001h), 1.75h) * exp(-(half)axial * 4.4h) * nozzleEntry;
                half3 bodyHue = lerp(_OuterColor.rgb, _WakeColor.rgb, (half)smoothstep(0.14, 0.90, axial + (0.34 - (float)turb * 0.34)));

                half3 rgb = bodyHue * (0.34h + 0.64h * turb + 0.68h * streakEff + tongue * 0.54h);
                rgb += _CoreColor.rgb * (coreMask * 0.98h + throatGlow * 0.88h + voltaicCrack * 1.35h + streakEff * coreMask * 0.42h);
                rgb += machTint * (machDiamond * (1.62h + 0.45h * (half)boostF));
                half pwr = (half)(breath * (float)_IdleIntensity) * (0.58h + 0.42h * min((half)throtF, 1.8h) + 0.45h * (half)boostF);
                rgb = ApplyAcesSoftClip(rgb * pwr * IN.color.rgb, _ToneMapRollOff);

                half alpha = saturate((radialSoftEff * (0.34h + 0.46h * turb + 0.34h * streakEff + tongue * 0.24h) + machDiamond * 0.56h + throatGlow * 0.34h + voltaicCrack * 0.38h)
                                      * axialMask * depthFade * _Alpha * IN.color.a);
                return half4(rgb, alpha);
            }

            half4 fragHeatHaze(Varyings IN, float t)
            {
                float3 n = SafeNormalize(IN.normalWS, float3(0.0, 0.0, 1.0));
                float3 v = SafeNormalize(IN.viewDirWS, float3(0.0, 0.0, -1.0));
                half facing = saturate((half)abs(dot(n, v)));
                float3 axisWS = TransformObjectToWorldDir(float3(0.0, 0.0, -1.0), true);
                half axisAlign = saturate((half)abs(dot(axisWS, v)));
                half aftCone = (half)smoothstep(0.18, 0.92, axisAlign);
                half softFresnel = max(0.85h, _FresnelPower * 0.72h);
                half radialSoft = pow(max(facing, 0.0001h), softFresnel);

                float axial = saturate(IN.uv.y);
                float throtF = max(0.0, (float)_Throttle);
                float boostF = saturate((float)_BoostBlend);
                float flow = _SpinSpeed * (0.85 + 0.28 * min(throtF, 2.0) + 0.45 * boostF);

                half axialHaze = aftCone * (half)(0.66 - 0.24 * axial);
                half radialSoftEff = saturate(radialSoft + axialHaze * (1.0h - 0.45h * radialSoft));

                // Curl-flow driven shear shimmer using noise pack A (fallback trig only when _HasNoiseTex < 0.5).
                float2 flowUv = TRANSFORM_TEX((float2(IN.uv.x * 2.0 + t * 0.12, axial * 1.25 - t * flow * 0.55)), _FlowTex);
                float2 flowRaw = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, flowUv).rg * 2.0 - 1.0;
                float2 flowWarp = flowRaw * (0.045 + 0.040 * axial) * (float)_HasNoiseTex;

                float2 uv1 = TRANSFORM_TEX((float2(IN.uv.x * 2.0 + sin(t * 2.6 + axial * 4.8) * 0.06, axial * 1.85 - t * flow) + flowWarp), _NoiseTex);
                float2 uv2 = TRANSFORM_TEX((float2(IN.uv.x * 4.0 - cos(t * 2.1 + axial * 6.5) * 0.05, axial * 2.85 - t * flow * 1.45) - flowWarp * 0.70), _NoiseTex);

                half w1Eff;
                half w2Eff;
                half ripple;
                if (_HasNoiseTex >= 0.5h)
                {
                    half3 p1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1).rgb;
                    half3 p2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv2).rgb;
                    w1Eff = p1.r;
                    w2Eff = p2.r;
                    // Use isotropic R/B channels only (avoid un-transposed horizontal G cross-banding on axial haze cone).
                    half fineShear = saturate(abs(p1.b - p2.b) * 2.35h);
                    ripple = saturate(abs(w1Eff - w2Eff) * 1.85h + fineShear * 0.42h);
                }
                else
                {
                    float trigRipple = 0.5
                        + 0.30 * sin((IN.uv.x * 3.0 + axial * 2.8) * 6.2831853 - t * (_SpinSpeed * 2.1))
                        + 0.20 * cos((IN.uv.x * 4.0 - axial * 4.2) * 6.2831853 - t * (_SpinSpeed * 2.9));
                    w1Eff = (half)saturate(trigRipple);
                    w2Eff = (half)saturate(1.0 - trigRipple);
                    ripple = (half)(0.22 + 0.78 * saturate(trigRipple));
                }

                float sceneDiff;
                half depthFade = ComputeDepthFade(IN.screenPos, IN.eyeDepth, _DepthFadeDistance, sceneDiff);

                half band = (half)(sin(axial * 19.0 - t * (9.5 + 4.5 * boostF) + (float)w1Eff * 5.2) * 0.5 + 0.5);
                half entry = (half)smoothstep(0.0, 0.18, axial);
                half tail = pow(max(saturate(1.0h - (half)axial), 0.0001h), 1.55h);
                half mask = radialSoftEff * entry * tail * depthFade;

                half3 hazeTint = lerp(_WakeColor.rgb * 0.88h, lerp(_OuterColor.rgb, _CoreColor.rgb, 0.28h), band);
                half pwr = (half)_IdleIntensity * (0.62h + 0.38h * min((half)throtF, 1.8h) + 0.35h * (half)boostF);
                half3 rgb = hazeTint * (0.24h + 0.68h * ripple) * pwr;

                // Signed _CameraOpaqueTexture heat refraction shimmer (disabled cleanly on LDR UI stages where _RefractEnabled = 0).
                if (_RefractEnabled > 0.5h && _RefractStrength > 0.0001 && max(_ScaledScreenParams.x, 1.0) > 8.0 && sceneDiff > 0.04)
                {
                    float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                    float2 refractDir = flowRaw * (float)_HasNoiseTex
                                      + float2((float)w1Eff - 0.5, (float)w2Eff - 0.5) * 1.35;
                    float refractScale = _RefractStrength * (float)mask * (0.62 + 0.38 * (float)ripple)
                                       * (0.55 + 0.45 * min(throtF, 1.8));
                    float2 baseUv = clamp(screenUV, 0.002, 0.998);
                    float2 warpUv = clamp(screenUV + refractDir * refractScale, 0.002, 0.998);
                    half3 baseBg = SampleSceneColor(baseUv);
                    half3 warpBg = SampleSceneColor(warpUv);
                    half3 delta = clamp(warpBg - baseBg, half3(-0.45h, -0.45h, -0.45h), half3(0.85h, 0.85h, 0.85h));
                    rgb = max(rgb + delta * (half)(0.42 + 0.30 * (float)ripple), half3(0.0h, 0.0h, 0.0h));
                }

                rgb = ApplyAcesSoftClip(rgb * IN.color.rgb, _ToneMapRollOff);
                half alpha = saturate(mask * (0.30h + 0.38h * ripple) * _Alpha * IN.color.a);
                return half4(rgb, alpha);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y + _Seed;
                if (_LayerMode < 0.5) return fragTurbineIris(IN, t);
                if (_LayerMode < 1.5) return fragIdlePlume(IN, t);
                return fragHeatHaze(IN, t);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
