Shader "PlanetDiscover/VFX/SpaceThrusterPlume"
{
    Properties
    {
        _NoiseTex ("Plasma Turbulence Noise", 2D) = "white" {}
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
            Blend SrcAlpha One
            Cull Off
            ZWrite Off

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

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _CoreColor;
                half4 _OuterColor;
                half4 _BoostColor;
                half4 _FuelColor;
                half4 _BoostWakeColor;
                half4 _BoostCoreColor;
                half4 _MachColor;
                half _FuelOverride;
                half _Throttle;
                half _BoostBlend;
                float _ScrollSpeed;
                float _MachCount;
                half _FresnelPower;
                float _DepthFadeDistance;
                float _HeatHazeStrength;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float axial = saturate(IN.uv.y); // 0 = nozzle throat, 1 = exhaust tip

                // High-frequency acoustic plasma flutter intensifying sharply during Turbo overdrive
                float t = _Time.y;
                float flutterAmp = 0.045 + _BoostBlend * 0.038;
                float flutter = (sin(t * (48.0 + _BoostBlend * 22.0) + axial * 16.0) * flutterAmp
                               + sin(t * (79.0 + _BoostBlend * 34.0) - axial * 24.0) * (flutterAmp * 0.56))
                    * axial * saturate(_Throttle);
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
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);

                // Soft volumetric cylinder falloff + axial aft-cone so straight-behind (0-30 deg) view stays rich and luminous
                half facing = saturate(abs(dot(n, v)));
                float3 axisWS = TransformObjectToWorldDir(float3(0.0, -1.0, 0.0), true);
                half axisAlign = saturate((half)abs(dot(axisWS, v)));
                half aftCone = (half)smoothstep(0.18, 0.92, axisAlign);
                half softFresnel = max(0.5h, _FresnelPower * 0.72h);
                half radialSoft = pow(max(facing, 0.0001h), softFresnel);

                float axial = saturate(IN.uv.y); // 0 at nozzle -> 1 at tip
                float t = _Time.y;
                float flow = _ScrollSpeed * (0.78 + _Throttle * 0.65 + _BoostBlend * 0.85);

                // Dual counter-scrolling plasma turbulence layers + helical cosmic filaments
                float2 uv1 = float2(IN.uv.x * 2.0 + t * (0.45 + _BoostBlend * 0.45), axial * 1.65 - t * flow);
                float2 uv2 = float2(IN.uv.x * 3.0 - t * (0.32 + _BoostBlend * 0.35), axial * 2.85 - t * flow * 1.56);
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv2).r;
                half turb = saturate(n1 * 0.58h + n2 * 0.56h);

                half axialFill = aftCone * (half)(0.68 - 0.28 * axial) * (0.72h + 0.28h * turb);
                half radialSoftEff = saturate(radialSoft + axialFill * (1.0h - 0.45h * radialSoft));
                half facingEff = max(facing, aftCone * (half)(0.80 - 0.22 * axial));

                float helixA = sin((IN.uv.x * 2.0 + axial * 2.1) * 6.2831853 - t * (9.5 + _BoostBlend * 8.0)) * 0.5 + 0.5;
                float helixB = sin((IN.uv.x * 3.0 - axial * 2.6) * 6.2831853 - t * (12.2 + _BoostBlend * 9.5)) * 0.5 + 0.5;
                half helix = pow(max(saturate((half)(helixA * 0.58 + helixB * 0.42)), 0.0001h), 2.3h) * (1.0h - (half)axial * 0.58h);

                // Smooth nozzle entry + longer roaring turbo tail fade
                half nozzleEntry = smoothstep(0.0h, 0.055h, (half)axial);
                half tailFade = pow(max(saturate(1.0h - (half)axial), 0.0001h), lerp(1.55h, 1.25h, _BoostBlend));
                half axialMask = nozzleEntry * tailFade;

                // Soft _CameraDepthTexture nozzle fade where exhaust pierces thruster bell/hull geometry
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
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

                // Crisp supersonic Mach shock diamonds with razor-focused luminous standing wave rings
                float machFreq = _MachCount + _BoostBlend * 1.8;
                float machPhase = axial * machFreq * 6.2831853 - t * (16.0 + _BoostBlend * 16.0);
                float machSin = sin(machPhase) * 0.5 + 0.5;
                half machWave = pow(max(saturate((half)machSin), 0.0001h), lerp(5.4h, 4.4h, _BoostBlend));
                half machPeak = pow(max(saturate((half)machSin), 0.0001h), 12.0h);
                half machGate = pow(max(facingEff, 0.0001h), 2.0h) * saturate((_Throttle - 0.16h) * 1.45h) * (1.0h - (half)axial * 0.58h);
                half machStrength = (machWave * 0.85h + machPeak * 0.68h) * machGate;

                // Parameterized fuel/core/wake colors (defaults match legacy cyan/gold/violet palette 1:1)
                half coreMask = pow(max(facingEff, 0.0001h), lerp(2.3h, 3.0h, _BoostBlend)) * pow(max(saturate(1.0h - (half)axial * 1.10h), 0.0001h), 1.35h);
                half throatGlow = pow(max(facingEff, 0.0001h), 1.65h) * exp(-(half)axial * 4.5h);
                half3 fuelOuter = lerp(_OuterColor.rgb, _FuelColor.rgb, _FuelOverride * 0.82h);
                half3 outerHue = lerp(fuelOuter, _BoostColor.rgb, _BoostBlend * 0.78h);
                half3 deepWakeHue = lerp(_FuelColor.rgb, _BoostWakeColor.rgb, _BoostBlend);
                half3 rimHue = lerp(outerHue, deepWakeHue, saturate((half)axial * 0.92h));
                half3 coreHue = lerp(_CoreColor.rgb, _BoostCoreColor.rgb, _BoostBlend * 0.45h);
                half3 machTarget = lerp(_MachColor.rgb, _FuelColor.rgb * 1.35h, _FuelOverride * 0.55h);
                half3 machHue = lerp(coreHue, machTarget, _BoostBlend * 0.62h);

                half3 plasmaRgb = rimHue * (0.48h + 0.85h * turb + helix * (0.65h + _BoostBlend * 0.45h));
                plasmaRgb += coreHue * (coreMask * 0.95h + throatGlow * 0.98h);
                plasmaRgb += machHue * (machStrength * (1.55h + _BoostBlend * 0.70h));
                plasmaRgb *= (0.56h + 0.56h * saturate(_Throttle * 0.82h));

                // Subtle additive-safe exhaust heat-haze refractive shimmer via _CameraOpaqueTexture
                half3 hazeShimmer = half3(0.0h, 0.0h, 0.0h);
                if (max(_ScaledScreenParams.x, 1.0) > 8.0 && _HeatHazeStrength > 0.0002 && sceneDiff > 0.05)
                {
                    float2 hazeOff = float2((float)n1 - 0.5, (float)n2 - 0.5) * (_HeatHazeStrength * (0.5 + axial * 0.8) * saturate(_Throttle));
                    half3 baseBg = SampleSceneColor(clamp(screenUV, 0.002, 0.998));
                    half3 warpBg = SampleSceneColor(clamp(screenUV + hazeOff, 0.002, 0.998));
                    hazeShimmer = clamp(max(warpBg - baseBg, half3(0.0h, 0.0h, 0.0h)), half3(0.0h, 0.0h, 0.0h), half3(2.0h, 2.0h, 2.0h))
                                * (half)(0.38 * axialMask * radialSoftEff * (float)depthFade);
                }

                half alpha = saturate((radialSoftEff * (0.38h + 0.58h * turb + helix * 0.34h) + machStrength * 0.50h + throatGlow * 0.34h) * axialMask * depthFade * _Alpha * IN.color.a);
                return half4(plasmaRgb * IN.color.rgb + hazeShimmer, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
