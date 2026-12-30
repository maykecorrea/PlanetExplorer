Shader "PlanetDiscover/VFX/HangarMoltenLava"
{
    Properties
    {
        _BaseMap ("Basalt Crust & Veins Albedo", 2D) = "black" {}
        [Normal] _BumpMap ("Lava Crust Normal Map", 2D) = "bump" {}
        _HeatFlowMap ("Heat(R) Warp(G) Blisters(B) Micro(A)", 2D) = "white" {}

        [Header(Forge Geometry Calibration)]
        _ForgeCenterXZ ("Forge Center World XZ (x, z)", Vector) = (8.94, -0.88, 0, 0)
        _PoolSurfaceY ("Crucible Pool Surface Y", Float) = 1.02
        _PoolRadius ("Crucible Pool Radius", Float) = 1.16
        _SpoutTopY ("Lava Spout Top Y", Float) = 4.42

        [Header(Lava Thermal Palette HDR)]
        _CrustColor ("Cooled Basalt Crust Color", Color) = (0.075, 0.036, 0.028, 1.0)
        [HDR] _DeepMagmaColor ("Deep Crimson Magma HDR", Color) = (1.35, 0.14, 0.02, 1.0)
        [HDR] _MidLavaColor ("Molten Furnace Orange HDR", Color) = (2.85, 0.82, 0.08, 1.0)
        [HDR] _HotCoreColor ("Incandescent White-Gold HDR", Color) = (4.60, 3.35, 1.45, 1.0)
        _EmissionBoost ("Global HDR Emission Multiplier", Range(0.5, 4.0)) = 1.35

        [Header(Flow Crust and Surface Animation)]
        _StreamFlowSpeed ("Pouring Column Speed", Range(0.2, 4.0)) = 1.55
        _PoolFlowSpeed ("Pool Radial Churn Speed", Range(0.05, 1.5)) = 0.24
        _CrustTiling ("Crust World Tiling", Float) = 0.72
        _StreamTiling ("Column Stream Tiling", Vector) = (2.2, 0.52, 0, 0)
        _BumpScale ("Crust Normal Relief", Range(0.0, 2.5)) = 1.35
        _CrustStrength ("Outer Rim Crust Coverage", Range(0.1, 1.0)) = 0.78
        _BlisterStrength ("Boiling Blisters Intensity", Range(0.0, 1.5)) = 0.85
        _StreamDisplacement ("Pouring Column Wave Amplitude", Range(0.0, 0.05)) = 0.017
        _PoolDisplacement ("Crucible Pool Boil Amplitude", Range(0.0, 0.05)) = 0.014
        _SplashCollarHeight ("Impact Splash Collar Height", Range(0.1, 1.0)) = 0.42
        _Smoothness ("Molten Specular Smoothness", Range(0.1, 0.95)) = 0.68
        _FresnelStrength ("Rim Heat Fresnel", Range(0.0, 2.0)) = 0.75

        [Header(Optional World Space Flow Mode)]
        _UseWorldFlow ("Use World-Space River/Fall Flow (0=Hangar Crucible)", Range(0.0, 1.0)) = 0.0
        _WorldFlowDir ("World Flow Direction (XY = XZ)", Vector) = (0.72, -0.32, 0, 0)
        _WorldFlowScale ("World Flow Tiling (1/m)", Float) = 0.055
        _WorldFlowSpeed ("World Flow Speed", Range(0.05, 3.0)) = 0.35
        _CrustMap ("Crust Albedo Alias (World Flow)", 2D) = "black" {}
        [Normal] _NormalMap ("Crust Normal Alias (World Flow)", 2D) = "bump" {}
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "UniversalMaterialType" = "Lit"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BumpMap_ST;
            float4 _HeatFlowMap_ST;
            float4 _CrustMap_ST;
            float4 _NormalMap_ST;
            float4 _ForgeCenterXZ;
            float  _PoolSurfaceY;
            float  _PoolRadius;
            float  _SpoutTopY;
            half4  _CrustColor;
            half4  _DeepMagmaColor;
            half4  _MidLavaColor;
            half4  _HotCoreColor;
            float  _EmissionBoost;
            float  _StreamFlowSpeed;
            float  _PoolFlowSpeed;
            float  _CrustTiling;
            float4 _StreamTiling;
            float  _BumpScale;
            float  _CrustStrength;
            float  _BlisterStrength;
            float  _StreamDisplacement;
            float  _PoolDisplacement;
            float  _SplashCollarHeight;
            half   _Smoothness;
            float  _FresnelStrength;
            float  _UseWorldFlow;
            float4 _WorldFlowDir;
            float  _WorldFlowScale;
            float  _WorldFlowSpeed;
        CBUFFER_END

        // Shared physical wave displacement so ForwardLit, ShadowCaster, DepthOnly & DepthNormals align perfectly.
        inline float3 DisplaceMoltenVertexWS(float3 posWS, float3 normalWS)
        {
            if (_UseWorldFlow > 0.5)
                return posWS;

            float t = _Time.y;
            float2 relXZ = posWS.xz - _ForgeCenterXZ.xy;
            float distXZ = length(relXZ);
            float ang = atan2(relXZ.y, relXZ.x);

            // Detect horizontal crucible pool vs vertical pouring lava stream
            float poolMask = smoothstep(0.42, 0.76, abs(normalWS.y))
                           * (1.0 - smoothstep(_PoolSurfaceY + 0.08, _PoolSurfaceY + 0.34, posWS.y));
            float streamMask = 1.0 - poolMask;

            // Pouring column viscous ripples rushing downward (anchored cleanly at spout top & pool base)
            float spoutPin = 1.0 - smoothstep(_SpoutTopY - 0.32, _SpoutTopY - 0.02, posWS.y);
            float poolPin = smoothstep(_PoolSurfaceY - 0.05, _PoolSurfaceY + 0.16, posWS.y);
            float streamWave = sin(posWS.y * 5.6 + t * (_StreamFlowSpeed * 4.4) + ang * 2.0) * 0.60
                             + sin(posWS.y * 10.4 + t * (_StreamFlowSpeed * 6.8) - ang * 3.0) * 0.40;
            float3 streamDisp = normalize(float3(normalWS.x, 0.0, normalWS.z) + float3(1e-4, 0.0, 0.0))
                              * (streamWave * _StreamDisplacement * streamMask * spoutPin * poolPin);

            // Crucible pool concentric impact ripples + boiling swells (clamped to 0 at iron rim!)
            float rimPin = 1.0 - smoothstep(_PoolRadius * 0.72, _PoolRadius * 0.96, distXZ);
            float impactWave = sin(distXZ * 16.0 - t * 6.2) * exp(-distXZ * 1.65) * 0.72;
            float boilSwell = sin(relXZ.x * 5.4 + t * 2.3) * cos(relXZ.y * 5.8 - t * 1.9) * 0.42;
            float3 poolDisp = float3(0.0, (impactWave + boilSwell) * _PoolDisplacement * poolMask * rimPin, 0.0);

            return posWS + streamDisp + poolDisp;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);     SAMPLER(sampler_BumpMap);
            TEXTURE2D(_HeatFlowMap); SAMPLER(sampler_HeatFlowMap);
            TEXTURE2D(_CrustMap);
            TEXTURE2D(_NormalMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 tangentWS  : TEXCOORD2;
                float3 bitangentWS: TEXCOORD3;
                float2 uv         : TEXCOORD4;
                float  fogFactor  : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            inline half3 EvaluateBlackbodyHDR(half heat)
            {
                half h = saturate(heat);
                half3 c = lerp(_CrustColor.rgb, _DeepMagmaColor.rgb, smoothstep(0.14h, 0.42h, h));
                c = lerp(c, _MidLavaColor.rgb, smoothstep(0.40h, 0.72h, h));
                c = lerp(c, _HotCoreColor.rgb, smoothstep(0.70h, 0.96h, h));
                return c;
            }

            inline half3 SampleLavaAlbedoAlias(float2 uv)
            {
                half3 b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                half3 c = SAMPLE_TEXTURE2D(_CrustMap, sampler_BaseMap, uv).rgb;
                return max(b, c);
            }

            inline half3 SampleLavaNormalAlias(float2 uv, float scale)
            {
                half3 nb = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), scale);
                half3 nn = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_BumpMap, uv), scale);
                return dot(nb.xy, nb.xy) >= dot(nn.xy, nn.xy) ? nb : nn;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                posWS = DisplaceMoltenVertexWS(posWS, normWS);

                float3 tanWS = normalize(TransformObjectToWorldDir(IN.tangentOS.xyz));
                float sign = IN.tangentOS.w * GetOddNegativeScale();
                float3 bitanWS = normalize(cross(normWS, tanWS) * sign);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normWS;
                OUT.tangentWS = tanWS;
                OUT.bitangentWS = bitanWS;
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float t = _Time.y;
                float3 posWS = IN.positionWS;
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = GetWorldSpaceNormalizeViewDir(posWS);

                float2 relXZ = posWS.xz - _ForgeCenterXZ.xy;
                float distXZ = length(relXZ);
                float normDist = saturate(distXZ / max(0.25, _PoolRadius));
                float2 radialDir = distXZ > 0.0005 ? (relXZ / distXZ) : float2(1.0, 0.0);

                half3 finalAlbTex;
                half3 finalNormTS;
                half finalHeat;
                half finalCrust;
                float streamMask;

                UNITY_BRANCH if (_UseWorldFlow > 0.5)
                {
                    // World-space molten rivers, caldera basins & vertical waterfalls (no Hangar crucible clamp).
                    float wPoolMask = smoothstep(0.35, 0.65, abs(nWS.y));
                    streamMask = 1.0 - wPoolMask;
                    float wScale = max(_WorldFlowScale, 0.005);
                    float2 flowDir = length(_WorldFlowDir.xy) > 0.001 ? normalize(_WorldFlowDir.xy) : float2(0.85, -0.52);

                    // Horizontal river / basin dual-phase advection
                    float phase0 = frac(t * (_WorldFlowSpeed * 0.28));
                    float phase1 = frac(t * (_WorldFlowSpeed * 0.28) + 0.5);
                    float flowBlend = abs(phase0 * 2.0 - 1.0);
                    float2 baseUV = posWS.xz * wScale;
                    float2 wWarpUV = baseUV * 0.62 - flowDir * (t * _WorldFlowSpeed * 0.14);
                    half2 wWarp = (SAMPLE_TEXTURE2D(_HeatFlowMap, sampler_HeatFlowMap, wWarpUV).rg - 0.5h) * 0.16h;
                    float2 rUV0 = baseUV - flowDir * (phase0 * 0.85) + float2(wWarp.x, wWarp.y);
                    float2 rUV1 = baseUV - flowDir * (phase1 * 0.85) + float2(wWarp.y, -wWarp.x) + float2(0.41, 0.27);

                    half3 rAlb = lerp(SampleLavaAlbedoAlias(rUV0), SampleLavaAlbedoAlias(rUV1), (half)flowBlend);
                    half4 rFlow = lerp(
                        SAMPLE_TEXTURE2D(_HeatFlowMap, sampler_HeatFlowMap, rUV0),
                        SAMPLE_TEXTURE2D(_HeatFlowMap, sampler_HeatFlowMap, rUV1),
                        (half)flowBlend);
                    half3 rNorm = normalize(lerp(
                        SampleLavaNormalAlias(rUV0, _BumpScale),
                        SampleLavaNormalAlias(rUV1, _BumpScale),
                        (half)flowBlend));
                    half rBlisterWave = (half)(0.5 + 0.5 * sin(t * 2.8 + rFlow.b * 12.566 + (posWS.x + posWS.z) * 0.12));
                    half rBlisters = pow(saturate(rFlow.b * rBlisterWave), 2.0h) * (half)_BlisterStrength;
                    half rCracks = saturate(rFlow.r * 1.25h + rFlow.a * 0.18h);
                    half rCrust = saturate((1.0h - rCracks * 1.15h) * (half)(_CrustStrength * 0.72));
                    half rHeat = saturate(0.24h + rCracks * 0.88h + rBlisters * 0.45h + (1.0h - rCrust) * 0.18h);

                    // Vertical waterfall dual-planar seamless cascade (-Y flow without cylindrical warp)
                    float horizBlend = (nWS.z * nWS.z) / max(nWS.x * nWS.x + nWS.z * nWS.z, 0.0001);
                    float fallHoriz = lerp(posWS.z, posWS.x, horizBlend);
                    float2 wfUV1 = float2(fallHoriz * wScale * 1.4, posWS.y * wScale * 0.85 + t * (_WorldFlowSpeed * 1.45));
                    float2 wfUV2 = float2(fallHoriz * wScale * 2.1 + 0.37, posWS.y * wScale * 1.3 + t * (_WorldFlowSpeed * 2.1));
                    half4 wfFlow1 = SAMPLE_TEXTURE2D(_HeatFlowMap, sampler_HeatFlowMap, wfUV1);
                    half4 wfFlow2 = SAMPLE_TEXTURE2D(_HeatFlowMap, sampler_HeatFlowMap, wfUV2);
                    float2 wfWarp = float2(wfFlow1.g - 0.5h, wfFlow2.g - 0.5h) * 0.14;
                    half3 wfAlb = SampleLavaAlbedoAlias(wfUV1 + wfWarp);
                    half3 wfNorm = SampleLavaNormalAlias(wfUV1 + wfWarp, _BumpScale * 0.75);
                    half wfVeins = saturate(wfFlow1.r * 0.6h + wfFlow2.r * 0.55h + wfFlow2.b * 0.25h);
                    half wfHeat = saturate(0.55h + wfVeins * 0.48h);
                    half wfCrust = saturate(0.14h * (1.0h - wfVeins));

                    finalAlbTex = lerp(wfAlb, rAlb, (half)wPoolMask);
                    finalNormTS = normalize(lerp(wfNorm, rNorm, (half)wPoolMask));
                    finalHeat = lerp(wfHeat, rHeat, (half)wPoolMask);
                    finalCrust = lerp(wfCrust, rCrust, (half)wPoolMask);
                }
                else
                {
                    // Classify pouring vertical lava column vs horizontal crucible pool
                    float poolMask = smoothstep(0.42, 0.76, abs(nWS.y))
                                   * (1.0 - smoothstep(_PoolSurfaceY + 0.08, _PoolSurfaceY + 0.34, posWS.y));
                    streamMask = 1.0 - poolMask;

                    // =============================================================
                    // A. POURING VERTICAL STREAM (cylindrical seamless flow -Y)
                    // =============================================================
                    float cylAngle = atan2(relXZ.y, relXZ.x) / 6.2831853 + 0.5;
                    // Gravity accelerates liquid slightly as it falls from spout down into crucible
                    float fallProgress = saturate((_SpoutTopY - posWS.y) / max(0.5, _SpoutTopY - _PoolSurfaceY));
                    float2 streamUV1 = float2(cylAngle * _StreamTiling.x, posWS.y * _StreamTiling.y + t * _StreamFlowSpeed);
                    float2 streamUV2 = float2(cylAngle * (_StreamTiling.x * 1.55) + 0.37, posWS.y * (_StreamTiling.y * 1.45) + t * (_StreamFlowSpeed * 1.52));

                    half4 sFlow1 = SAMPLE_TEXTURE2D(_HeatFlowMap, sampler_HeatFlowMap, streamUV1);
                    half4 sFlow2 = SAMPLE_TEXTURE2D(_HeatFlowMap, sampler_HeatFlowMap, streamUV2);
                    float2 sWarp = float2(sFlow1.g - 0.5h, sFlow2.g - 0.5h) * 0.14;

                    half3 sAlb = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, streamUV1 + sWarp).rgb;
                    half4 sHeatSample = SAMPLE_TEXTURE2D(_HeatFlowMap, sampler_HeatFlowMap, streamUV2 - sWarp * 0.8);
                    half3 sNormTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, streamUV1 + sWarp), _BumpScale * 0.75);

                    // Vertical bright white-hot core veins + stretched molten ribbons
                    half streamVeins = saturate(sFlow1.r * 0.55h + sHeatSample.r * 0.65h + sFlow2.b * 0.25h);
                    // Impact splash collar churning fiercely right where the stream slams into the pool
                    float collarZone = 1.0 - smoothstep(0.0, _SplashCollarHeight, abs(posWS.y - (_PoolSurfaceY + 0.04)));
                    float collarChurn = 0.5 + 0.5 * sin(cylAngle * 37.699 + t * 9.5 + sFlow1.g * 6.0);
                    half streamHeat = saturate(0.56h + streamVeins * 0.42h + (half)(fallProgress * 0.08 + collarZone * (0.28 + 0.22 * collarChurn)));

                    // =============================================================
                    // B. HORIZONTAL CRUCIBLE POOL (radial outward advection + basalt crust)
                    // =============================================================
                    // Dual-phase radial flow pushing crust plates outward from impact center without UV stretching
                    float phase0 = frac(t * _PoolFlowSpeed);
                    float phase1 = frac(t * _PoolFlowSpeed + 0.5);
                    float flowBlend = abs(phase0 * 2.0 - 1.0);

                    float2 basePoolUV = relXZ * _CrustTiling;
                    float2 warpSampleUV = relXZ * (_CrustTiling * 0.62) - radialDir * (t * 0.14);
                    half2 poolWarpVec = (SAMPLE_TEXTURE2D(_HeatFlowMap, sampler_HeatFlowMap, warpSampleUV).rg - 0.5h) * 0.16h;

                    float2 poolUV0 = basePoolUV - radialDir * (phase0 * 0.42) + float2(poolWarpVec.x, poolWarpVec.y);
                    float2 poolUV1 = basePoolUV - radialDir * (phase1 * 0.42) + float2(poolWarpVec.y, -poolWarpVec.x) + float2(0.41, 0.27);

                    half3 pAlb0 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, poolUV0).rgb;
                    half3 pAlb1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, poolUV1).rgb;
                    half3 pAlb = lerp(pAlb0, pAlb1, (half)flowBlend);

                    half4 pFlow0 = SAMPLE_TEXTURE2D(_HeatFlowMap, sampler_HeatFlowMap, poolUV0);
                    half4 pFlow1 = SAMPLE_TEXTURE2D(_HeatFlowMap, sampler_HeatFlowMap, poolUV1);
                    half4 pFlow = lerp(pFlow0, pFlow1, (half)flowBlend);

                    half3 pNorm0 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, poolUV0), _BumpScale);
                    half3 pNorm1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, poolUV1), _BumpScale);
                    half3 pNormTS = normalize(lerp(pNorm0, pNorm1, (half)flowBlend));

                    // Boiling magma blisters pulsing & popping across the pool
                    float blisterWave = 0.5 + 0.5 * sin(t * 4.2 + pFlow.b * 12.566 + distXZ * 5.0);
                    half blisters = pow(saturate(pFlow.b * (half)blisterWave), 2.2h) * (half)_BlisterStrength;

                    // Concentric fiery impact rings radiating from the pouring stream center
                    float impactCore = exp(-distXZ * distXZ * 4.2);
                    float rippleRing = pow(saturate(0.5 + 0.5 * sin(distXZ * 18.0 - t * 6.8 + pFlow.g * 3.0)), 3.0)
                                     * exp(-distXZ * 1.45);

                    // Cooling gradient: fiery molten center -> dark cracked basalt crust plates near iron crucible wall
                    half rimCooling = smoothstep(0.18h, 0.96h, (half)normDist) * (half)_CrustStrength;
                    half cracksHeat = saturate(pFlow.r * 1.25h + pFlow.a * 0.18h);
                    half crustMask = saturate((1.0h - cracksHeat * 1.18h) * rimCooling * (1.0h - (half)impactCore * 0.92h));

                    half poolHeat = saturate(
                        cracksHeat * (1.05h - rimCooling * 0.42h)
                        + (half)(impactCore * 0.78 + rippleRing * 0.46)
                        + blisters * 0.55h
                        + (1.0h - crustMask) * 0.22h
                    );

                    // =============================================================
                    // C. BLEND STREAM + POOL, PBR LIGHTING ON CRUST + HDR BLACKBODY EMISSION
                    // =============================================================
                    finalAlbTex = lerp(sAlb, pAlb, (half)poolMask);
                    finalNormTS = normalize(lerp(sNormTS, pNormTS, (half)poolMask));
                    finalHeat = lerp(streamHeat, poolHeat, (half)poolMask);
                    finalCrust = lerp(0.12h * (1.0h - streamVeins), crustMask, (half)poolMask);
                }

                // Reconstruct world-space perturbed normal cleanly (robust even without mesh tangents)
                float3 tWS = length(IN.tangentWS) > 0.01 ? normalize(IN.tangentWS) : normalize(cross(abs(nWS.y) > 0.9 ? float3(1, 0, 0) : float3(0, 1, 0), nWS));
                float3 bWS = normalize(cross(nWS, tWS));
                float3 pertNWS = normalize(tWS * finalNormTS.x + bWS * finalNormTS.y + nWS * finalNormTS.z);

                // Subtle PBR lighting & glossy molten specular highlights on the cooled dark basalt crust
                Light mainLight = GetMainLight();
                half ndl = saturate((half)dot(pertNWS, mainLight.direction));
                half3 halfDir = normalize(half3(mainLight.direction) + half3(vWS));
                half specPower = lerp(24.0h, 96.0h, _Smoothness);
                half spec = pow(max(saturate((half)dot(pertNWS, halfDir)), 0.0001h), specPower) * (0.28h + 0.35h * finalCrust);

                half3 crustDiffuse = (_CrustColor.rgb + finalAlbTex * 0.14h) * (0.35h + ndl * 0.95h * half3(mainLight.color));
                half3 crustSpec = half3(1.0h, 0.78h, 0.52h) * spec;

                // Dynamic furnace breathing flicker on emission
                float flicker = 0.93 + 0.05 * sin(t * 7.3) + 0.02 * sin(t * 17.9 + distXZ * 4.0);

                // Incandescent Fresnel rim glow along pouring column edges
                half ndv = saturate((half)dot(pertNWS, vWS));
                half fresnel = pow(max(1.0h - ndv, 0.0001h), 2.3h) * (half)(_FresnelStrength * (0.35 + 0.65 * streamMask));

                half3 lavaEmission = EvaluateBlackbodyHDR(finalHeat) * (half)(_EmissionBoost * flicker);
                // Keep dark basalt crust plates rich and high-contrast against blazing incandescent veins
                half3 finalRgb = lerp(lavaEmission, crustDiffuse + lavaEmission * 0.16h, finalCrust * 0.86h)
                               + crustSpec
                               + _MidLavaColor.rgb * fresnel * (0.55h + 0.45h * finalHeat);

                finalRgb = MixFog(finalRgb, IN.fogFactor);
                return half4(finalRgb, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttr
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVar
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVar ShadowVert(ShadowAttr IN)
            {
                ShadowVar OUT = (ShadowVar)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                posWS = DisplaceMoltenVertexWS(posWS, normWS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - posWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                OUT.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirectionWS)));
                return OUT;
            }

            half4 ShadowFrag(ShadowVar IN) : SV_Target
            {
                return 0;
            }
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
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct DepthAttr
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVar
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthVar DepthVert(DepthAttr IN)
            {
                DepthVar OUT = (DepthVar)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                posWS = DisplaceMoltenVertexWS(posWS, normWS);
                OUT.positionCS = TransformWorldToHClip(posWS);
                return OUT;
            }

            half DepthFrag(DepthVar IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormVert
            #pragma fragment DepthNormFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct DNAttr
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DNVar
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DNVar DepthNormVert(DNAttr IN)
            {
                DNVar OUT = (DNVar)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                posWS = DisplaceMoltenVertexWS(posWS, normWS);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normWS;
                return OUT;
            }

            void DepthNormFrag(DNVar IN, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
            #if defined(_GBUFFER_NORMALS_OCT)
                float3 n = normalize(IN.normalWS);
                float2 oct = PackNormalOctQuadEncode(n);
                float2 remapped = saturate(oct * 0.5 + 0.5);
                outNormalWS = half4(PackFloat2To888(remapped), 0.0h);
            #else
                outNormalWS = half4(NormalizeNormalPerPixel(IN.normalWS), 0.0h);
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
