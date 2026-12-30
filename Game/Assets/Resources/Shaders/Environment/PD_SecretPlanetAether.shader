Shader "PlanetDiscover/Environment/SecretPlanetAether"
{
    Properties
    {
        [Header(Shared Exterior and Interior Crust Textures)]
        _BaseMap ("Crust Albedo (RGB) + Smoothness (A)", 2D) = "white" {}
        _BaseColor ("Crust Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _BumpMap ("Crust Fracture Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0.0, 3.0)) = 1.35
        _CrustMaskMap ("Crust Mask (R=Cracks G=SearedRim B=Noise)", 2D) = "black" {}

        [Header(Shared Exterior and Interior Cosmic Plasma Textures)]
        _PlasmaMap ("Cosmic Plasma Core Map", 2D) = "black" {}
        _FlowMap ("VFX Flow Energy Streaks Map", 2D) = "black" {}
        _CavityMaskMap ("Exterior Baked Cavity (R=RadialHeight G=AO B=Wall)", 2D) = "white" {}

        [Header(Exterior vs Interior Mode)]
        _UseWorldSpaceTriplanar ("0=Exterior Planet OS | 1=Interior Terrain WS", Range(0.0, 1.0)) = 0.0
        _CrustTiling ("Crust Triplanar Tiling", Range(0.1, 8.0)) = 1.45
        _PlasmaTiling ("Plasma Triplanar Tiling", Range(0.1, 6.0)) = 1.10
        _PlasmaFlowSpeed ("Plasma Flow Speed", Range(0.0, 1.0)) = 0.085
        _FlowStreakSpeed ("Flow Streak Speed", Range(0.0, 1.0)) = 0.140

        [Header(Core and Fracture Emission HDR)]
        [HDR] _PlasmaEmissionTint ("Plasma Emission Tint HDR", Color) = (1.35, 0.92, 1.15, 1.0)
        _CoreEmissionStrength ("Deep Rift / Core Emission", Range(0.0, 6.0)) = 2.85
        _CrackEmissionStrength ("Surface Crack Emission", Range(0.0, 4.0)) = 1.65
        _PulseAmplitude ("Energy Pulse Amplitude", Range(0.0, 0.5)) = 0.16
        _PulseFrequency ("Energy Pulse Frequency", Range(0.1, 6.0)) = 1.45

        [Header(Lighting and Cosmic Fresnel)]
        _Metallic ("Crust Metallic", Range(0.0, 1.0)) = 0.18
        _SmoothnessScale ("Smoothness Scale", Range(0.1, 1.5)) = 0.88
        [HDR] _AtmosphereColor ("Cosmic Rim Color", Color) = (0.76, 0.42, 1.0, 1.0)
        _AtmospherePower ("Rim Fresnel Power", Range(1.2, 8.0)) = 3.1
        _AtmosphereIntensity ("Rim Intensity", Range(0.0, 3.0)) = 1.25
        _AmbientSpace ("Deep Space Ambient", Range(0.02, 0.45)) = 0.12
        _SunWorldPos ("Sun World Position (XYZ)", Vector) = (0.0, 0.0, 0.0, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);        SAMPLER(sampler_BumpMap);
        TEXTURE2D(_CrustMaskMap);   SAMPLER(sampler_CrustMaskMap);
        TEXTURE2D(_PlasmaMap);      SAMPLER(sampler_PlasmaMap);
        TEXTURE2D(_FlowMap);        SAMPLER(sampler_FlowMap);
        TEXTURE2D(_CavityMaskMap);  SAMPLER(sampler_CavityMaskMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _UseWorldSpaceTriplanar;
            half _CrustTiling;
            half _PlasmaTiling;
            half _PlasmaFlowSpeed;
            half _FlowStreakSpeed;
            half4 _PlasmaEmissionTint;
            half _CoreEmissionStrength;
            half _CrackEmissionStrength;
            half _PulseAmplitude;
            half _PulseFrequency;
            half _Metallic;
            half _SmoothnessScale;
            half4 _AtmosphereColor;
            half _AtmospherePower;
            half _AtmosphereIntensity;
            half _AmbientSpace;
            float4 _SunWorldPos;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "PD_SecretPlanetAether_Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 posOS : TEXCOORD1;
                float3 normalOS : TEXCOORD2;
                float3 posWS : TEXCOORD3;
                float3 normalWS : TEXCOORD4;
                float3 viewDirWS : TEXCOORD5;
            };

            half4 SampleTriplanar(TEXTURE2D_PARAM(tex, samp), float3 pos, float3 nrm, float tiling, float2 uvOffset)
            {
                float3 an = abs(nrm);
                float3 blend = an * an;
                blend *= blend;
                blend /= max(blend.x + blend.y + blend.z, 1e-5);
                half4 cx = SAMPLE_TEXTURE2D(tex, samp, pos.zy * tiling + uvOffset);
                half4 cy = SAMPLE_TEXTURE2D(tex, samp, pos.xz * tiling + uvOffset);
                half4 cz = SAMPLE_TEXTURE2D(tex, samp, pos.xy * tiling + uvOffset);
                return cx * blend.x + cy * blend.y + cz * blend.z;
            }

            float3 SampleTriplanarNormal(float3 pos, float3 nrm, float tiling, half scale)
            {
                float3 an = abs(nrm);
                float3 blend = an * an;
                blend *= blend;
                blend /= max(blend.x + blend.y + blend.z, 1e-5);
                half3 tx = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, pos.zy * tiling), scale);
                half3 ty = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, pos.xz * tiling), scale);
                half3 tz = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, pos.xy * tiling), scale);
                float3 nx = float3(nrm.x, tx.y + nrm.y, tx.x + nrm.z);
                float3 ny = float3(ty.x + nrm.x, nrm.y, ty.y + nrm.z);
                float3 nz = float3(tz.x + nrm.x, tz.y + nrm.y, nrm.z);
                float3 normSum = nx * blend.x + ny * blend.y + nz * blend.z;
                float normLen = length(normSum);
                return normLen > 1e-4 ? (normSum / normLen) : nrm;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.posOS = IN.positionOS.xyz;
                float nOSLen = length(IN.normalOS);
                OUT.normalOS = nOSLen > 1e-4 ? (IN.normalOS / nOSLen) : float3(0.0, 1.0, 0.0);
                OUT.posWS = posWS;
                float3 rawNormalWS = TransformObjectToWorldNormal(IN.normalOS);
                float nWSLen = length(rawNormalWS);
                OUT.normalWS = nWSLen > 1e-4 ? (rawNormalWS / nWSLen) : float3(0.0, 1.0, 0.0);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 samplePos = lerp(IN.posOS, IN.posWS * 0.12, _UseWorldSpaceTriplanar);
                float3 rawSampleNrm = lerp(IN.normalOS, IN.normalWS, _UseWorldSpaceTriplanar);
                float sampleNrmLen = length(rawSampleNrm);
                float3 sampleNrm = sampleNrmLen > 1e-4 ? (rawSampleNrm / sampleNrmLen) : float3(0.0, 1.0, 0.0);

                // 1) Shared Crust Albedo + Smoothness (Alpha) + Normal + Fracture Mask
                half4 crustSample = SampleTriplanar(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), samplePos, sampleNrm, _CrustTiling, float2(0.0, 0.0));
                half3 crustMask = SampleTriplanar(TEXTURE2D_ARGS(_CrustMaskMap, sampler_CrustMaskMap), samplePos, sampleNrm, _CrustTiling, float2(0.0, 0.0)).rgb;
                float3 pertLocalNrm = SampleTriplanarNormal(samplePos, sampleNrm, _CrustTiling, _BumpScale);

                float3 rawN = lerp(TransformObjectToWorldNormal(pertLocalNrm), pertLocalNrm, _UseWorldSpaceTriplanar);
                float nLen = length(rawN);
                float3 N = nLen > 1e-4 ? (rawN / nLen) : IN.normalWS;
                float vLen = length(IN.viewDirWS);
                float3 V = vLen > 1e-4 ? (IN.viewDirWS / vLen) : float3(0.0, 0.0, 1.0);

                // 2) Exterior baked radial depth + Cycles AO (ignored gracefully in interior WS mode)
                half3 cavity = SAMPLE_TEXTURE2D(_CavityMaskMap, sampler_CavityMaskMap, IN.uv).rgb;
                half radialHeight = lerp(cavity.r, 1.0h, _UseWorldSpaceTriplanar);
                half bakedAO = lerp(cavity.g, 1.0h, _UseWorldSpaceTriplanar);
                half wallMask = lerp(cavity.b, 0.0h, _UseWorldSpaceTriplanar);

                // 3) Animated Cosmic Plasma Core + Flow Streaks (shared Exterior & Interior!)
                float t = _Time.y;
                float2 flowOff = float2(t * _FlowStreakSpeed, -t * _FlowStreakSpeed * 0.65);
                half3 flowTex = SampleTriplanar(TEXTURE2D_ARGS(_FlowMap, sampler_FlowMap), samplePos, sampleNrm, _PlasmaTiling * 1.15, flowOff).rgb;
                float2 warp = (flowTex.rg - 0.5) * 0.14;
                float2 plasmaOff = float2(-t * _PlasmaFlowSpeed * 0.7, t * _PlasmaFlowSpeed * 0.5) + warp;
                half3 plasmaTex = SampleTriplanar(TEXTURE2D_ARGS(_PlasmaMap, sampler_PlasmaMap), samplePos, sampleNrm, _PlasmaTiling, plasmaOff).rgb;

                half3 livingPlasma = (plasmaTex * 0.85h + flowTex * 0.65h) * _PlasmaEmissionTint.rgb;
                half pulse = 1.0h + sin(t * _PulseFrequency + dot(samplePos, float3(2.3, 3.1, 1.9))) * _PulseAmplitude;

                // Deep core rift glow (ONLY inside deep shattered fissures) + crisp glowing crust fractures + seared cliff rims
                half deepCoreRaw = max(pow(max(saturate(1.0h - radialHeight), 0.0001h), 2.5h), pow(max(saturate(1.0h - bakedAO), 0.0001h), 3.0h));
                half deepCoreMask = smoothstep(0.16h, 0.72h, deepCoreRaw);
                half crackMask = pow(max(saturate(crustMask.r), 0.0001h), 1.55h);
                half searedRim = saturate(crustMask.g + wallMask * 0.35h);

                // 4) Solar Lighting + Specular on Obsidian Crust
                float3 toSun = _SunWorldPos.xyz - IN.posWS;
                float toSunLen = length(toSun);
                float3 L = toSunLen > 1e-4 ? (toSun / toSunLen) : normalize(float3(0.70, 0.48, 0.52));
                half ndl = saturate(dot(N, L));
                half wrapDiff = saturate(dot(N, L) * 0.65h + 0.35h);
                float3 halfVec = L + V;
                float halfLen = length(halfVec);
                half3 H = (half3)(halfLen > 1e-4 ? (halfVec / halfLen) : N);
                half ndh = saturate(dot(N, H));
                half smooth = saturate(crustSample.a * _SmoothnessScale);
                half specPow = lerp(12.0h, 96.0h, smooth);
                half3 spec = pow(max(ndh, 0.0001h), max(specPow, 0.0001h)) * smooth * lerp(0.18h, 0.65h, _Metallic) * ndl * half3(1.0h, 0.92h, 0.88h);

                half3 albedo = crustSample.rgb * _BaseColor.rgb;
                // Darken outer crust slightly inside crevices before adding plasma emission
                half aoShade = lerp(0.45h, 1.0h, bakedAO);
                half3 litCrust = albedo * (ndl * 1.15h + wrapDiff * _AmbientSpace * 2.1h + _AmbientSpace) * aoShade + spec;

                // Blend plasma emission across core rifts, surface fractures, and warm seared borders
                half3 coreEmit = livingPlasma * deepCoreMask * _CoreEmissionStrength * pulse;
                half3 crackEmit = livingPlasma * crackMask * _CrackEmissionStrength * (0.85h + 0.30h * pulse);
                half3 rimGlow = livingPlasma * searedRim * 0.32h;

                // Cosmic violet-gold Fresnel rim on silhouette
                half ndv = saturate(dot(N, V));
                half fresnel = pow(max(1.0h - ndv, 0.0001h), max(_AtmospherePower, 0.0001h)) * _AtmosphereIntensity * (0.45h + 0.55h * wrapDiff);
                half3 atmoRim = _AtmosphereColor.rgb * fresnel;

                half3 finalColor = litCrust * (1.0h - deepCoreMask * 0.55h) + coreEmit + crackEmit + rimGlow + atmoRim;
                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }

        // SRP-Batcher-safe passes sharing identical UnityPerMaterial CBUFFER (avoids FallBack URP/Lit mismatch).
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PDShadowVert
            #pragma fragment PDDepthFragEmpty
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct PDShadowAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PDShadowVaryings { float4 positionCS : SV_POSITION; };

            PDShadowVaryings PDShadowVert(PDShadowAttributes input)
            {
                PDShadowVaryings o = (PDShadowVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
                return o;
            }
            half4 PDDepthFragEmpty(PDShadowVaryings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PDDepthVert
            #pragma fragment PDDepthFrag
            #pragma multi_compile_instancing

            struct PDDepthAttributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PDDepthVaryings { float4 positionCS : SV_POSITION; };

            PDDepthVaryings PDDepthVert(PDDepthAttributes input)
            {
                PDDepthVaryings o = (PDDepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }
            half PDDepthFrag(PDDepthVaryings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PDDepthNormalsVert
            #pragma fragment PDDepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct PDDNAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PDDNVaryings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            PDDNVaryings PDDepthNormalsVert(PDDNAttributes input)
            {
                PDDNVaryings o = (PDDNVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            void PDDepthNormalsFrag(PDDNVaryings input, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
            #if defined(_GBUFFER_NORMALS_OCT)
                float3 n = normalize(input.normalWS + float3(0.0, 1e-5, 0.0));
                float2 oct = PackNormalOctQuadEncode(n);
                float2 remapped = saturate(oct * 0.5 + 0.5);
                outNormalWS = half4(PackFloat2To888(remapped), 0.0);
            #else
                outNormalWS = half4(NormalizeNormalPerPixel(input.normalWS + float3(0.0, 1e-5, 0.0)), 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
