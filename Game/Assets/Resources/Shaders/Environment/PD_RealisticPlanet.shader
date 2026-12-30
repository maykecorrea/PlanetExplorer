Shader "PlanetDiscover/Environment/RealisticPlanet"
{
    Properties
    {
        _BaseMap ("Surface Albedo (RGB) + Smoothness Mask (A)", 2D) = "white" {}
        _BaseColor ("Surface Color Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _BumpMap ("Surface Relief Normal Map", 2D) = "bump" {}
        _BumpScale ("Relief Bump Strength", Range(0.0, 3.0)) = 1.45
        _EmissionMap ("Night / Magma / Crystal Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission Tint HDR", Color) = (1.0, 1.0, 1.0, 1.0)
        _EmissionStrength ("Emission Strength", Range(0.0, 4.0)) = 1.35
        _NightOnlyEmission ("Night-Side Only Emission (0=Always, 1=Night)", Range(0.0, 1.0)) = 0.0

        _CloudMap ("Cloud Layer (RGBA)", 2D) = "black" {}
        _CloudTint ("Cloud Tint", Color) = (0.96, 0.98, 1.0, 1.0)
        _CloudOpacity ("Cloud Opacity", Range(0.0, 1.0)) = 0.45
        _CloudSpeed ("Cloud Scroll Speed", Range(-0.2, 0.2)) = 0.014

        _SmoothnessScale ("Specular / Gloss Scale", Range(0.05, 1.5)) = 0.85
        _Metallic ("Surface Metallic", Range(0.0, 1.0)) = 0.06
        _Saturation ("Color Saturation", Range(0.0, 2.0)) = 1.08
        _Contrast ("Surface Contrast", Range(0.5, 2.0)) = 1.08
        _TriplanarTiling ("Detail Normal Tiling", Range(0.5, 6.0)) = 1.65

        [HDR] _AtmosphereColor ("Atmosphere Rim Color", Color) = (0.32, 0.72, 1.0, 1.0)
        _AtmospherePower ("Atmosphere Fresnel Power", Range(1.0, 8.0)) = 3.2
        _AtmosphereIntensity ("Atmosphere Rim Intensity", Range(0.0, 3.0)) = 1.15
        _AmbientSpace ("Deep Space Ambient Fill", Range(0.01, 0.35)) = 0.08
        _NightFillColor ("Nebula / Earthshine Night Fill", Color) = (0.18, 0.30, 0.56, 1.0)
        _AdditionalLightsStrength ("Additional Lights Strength", Range(0.0, 2.0)) = 1.0

        _SunWorldPos ("Sun World Position (XYZ)", Vector) = (0.0, 0.0, 0.0, 1.0)
        _SunDir ("Sun Direction Override (XYZ, W=1 Active)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _PlanetCenter ("Planet Center World (XYZ, W=1 Active)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _PlanetRadius ("Planet Radius World (0=Auto)", Float) = 0.0

        _RingNormal ("Ring Plane Normal (XYZ, W=1 World)", Vector) = (0.0, 1.0, 0.0, 0.0)
        _RingInnerRadius ("Ring Inner Radius (World)", Float) = 0.0
        _RingOuterRadius ("Ring Outer Radius (World)", Float) = 0.0
        _RingShadowStrength ("Ring Shadow Strength", Range(0.0, 1.0)) = 0.0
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
        TEXTURE2D(_EmissionMap);    SAMPLER(sampler_EmissionMap);
        TEXTURE2D(_CloudMap);       SAMPLER(sampler_CloudMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half4 _EmissionColor;
            half _EmissionStrength;
            half _NightOnlyEmission;
            half4 _CloudTint;
            half _CloudOpacity;
            half _CloudSpeed;
            half _SmoothnessScale;
            half _Metallic;
            half _Saturation;
            half _Contrast;
            half _TriplanarTiling;
            half4 _AtmosphereColor;
            half _AtmospherePower;
            half _AtmosphereIntensity;
            half _AmbientSpace;
            half4 _NightFillColor;
            half _AdditionalLightsStrength;
            float4 _SunWorldPos;
            float4 _SunDir;
            float4 _PlanetCenter;
            float _PlanetRadius;
            float4 _RingNormal;
            float _RingInnerRadius;
            float _RingOuterRadius;
            half _RingShadowStrength;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "PD_RealisticPlanet_Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 posWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                float3 viewDirWS : TEXCOORD4;
            };

            // Converts any Object-Space direction into seamless equirectangular UV (0..1)
            float2 DirToEquirectUV(float3 dirOS)
            {
                float3 d = normalize(dirOS);
                float u = atan2(d.z, d.x) * (1.0 / 6.28318530718) + 0.5;
                float v = asin(clamp(d.y, -1.0, 1.0)) * (1.0 / 3.14159265359) + 0.5;
                return float2(u, v);
            }

            // Wrap-safe screen-space derivatives across the u=0/1 prime meridian so mipmaps NEVER blur at the seam
            void ComputeSeamlessEquirectGrad(float2 uv, out float2 duvdx, out float2 duvdy)
            {
                duvdx = ddx(uv);
                duvdy = ddy(uv);
                duvdx.x = frac(duvdx.x + 0.5) - 0.5;
                duvdy.x = frac(duvdy.x + 0.5) - 0.5;
            }

            // Lightweight 3D object-space value noise (zero UV seams, zero polar pinching) for orbital close-up sharpness
            float PD_Hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float PD_Noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = PD_Hash31(i + float3(0.0, 0.0, 0.0));
                float n100 = PD_Hash31(i + float3(1.0, 0.0, 0.0));
                float n010 = PD_Hash31(i + float3(0.0, 1.0, 0.0));
                float n110 = PD_Hash31(i + float3(1.0, 1.0, 0.0));
                float n001 = PD_Hash31(i + float3(0.0, 0.0, 1.0));
                float n101 = PD_Hash31(i + float3(1.0, 0.0, 1.0));
                float n011 = PD_Hash31(i + float3(0.0, 1.0, 1.0));
                float n111 = PD_Hash31(i + float3(1.0, 1.0, 1.0));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);
                return lerp(nxy0, nxy1, f.z);
            }

            float PD_PlanetMicroFbm(float3 dirOS)
            {
                float n1 = PD_Noise3D(dirOS * 110.0);
                float n2 = PD_Noise3D(dirOS * 290.0 + float3(17.3, 9.1, 41.7));
                return (n1 * 0.62 + n2 * 0.38) - 0.5;
            }

            // Samples the 4K equirectangular macro-normal aligned 1:1 to _BaseMap geology + blends 3D orbital micro-relief
            float3 SampleAlignedSphericalNormalOS(
                float3 dirOS, float3 normalOS, float2 sphUV, float2 duvdx, float2 duvdy,
                half scale, half landWeight,
                out float microDetailVal, out float3 sphT, out float3 sphB, out float horizLen, out float poleFade)
            {
                half3 tMacro = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, sphUV, duvdx, duvdy), scale);

                // Analytical spherical tangent basis: +sphT = east (+u), +sphB = south (-v), N = dirOS
                float3 horiz = float3(-dirOS.z, 0.0, dirOS.x);
                horizLen = length(horiz);
                sphT = horizLen > 1e-4 ? (horiz / horizLen) : float3(1.0, 0.0, 0.0);
                sphB = normalize(cross(dirOS, sphT));

                // Smooth pole guard so tangent frame never pinches at +/-90 deg latitude
                poleFade = 1.0 - smoothstep(0.88, 0.975, abs(dirOS.y));
                tMacro.xy *= (half)poleFade;

                float3 macroOS = normalize(sphT * (float)tMacro.x + sphB * (float)tMacro.y + normalOS * max((float)tMacro.z, 0.25));

                // 3D micro-relief finite difference on the sphere tangent plane (sharp at 150m-300m orbit)
                float eps = 0.0022;
                float mC = PD_PlanetMicroFbm(dirOS);
                float mT = PD_PlanetMicroFbm(normalize(dirOS + sphT * eps));
                float mB = PD_PlanetMicroFbm(normalize(dirOS + sphB * eps));
                microDetailVal = mC;

                // Fade micro perturbation gently at extreme distance to prevent pixel shimmering
                float uvStep = max(length(duvdx), length(duvdy));
                float closeRangeWeight = saturate(1.0 - smoothstep(0.0005, 0.0045, uvStep));
                float microAmp = (0.12 + 0.36 * (float)landWeight) * saturate((float)scale) * closeRangeWeight;

                float dT = (mC - mT) * microAmp * 1.45;
                float dB = (mC - mB) * microAmp * 1.45;
                return normalize(macroOS + sphT * dT + sphB * dB);
            }

            // Energy-conserving GGX BRDF (Trowbridge-Reitz D, Schlick-GGX Smith G, Fresnel-Schlick F)
            half3 EvaluateGGXDirect(float3 N, float3 V, float3 L, half3 albedo, half metallic, half roughness, half3 lightRadiance, out half3 outSpecOnly)
            {
                half ndl = saturate((half)dot(N, L));
                half ndv = max((half)dot(N, V), 0.001h);
                if (ndl <= 0.0001h)
                {
                    outSpecOnly = half3(0.0h, 0.0h, 0.0h);
                    return half3(0.0h, 0.0h, 0.0h);
                }

                float3 halfVec = L + V;
                float halfLenSq = dot(halfVec, halfVec);
                float3 H = halfLenSq > 1e-6 ? (halfVec * rsqrt(halfLenSq)) : N;
                half ndh = saturate((half)dot(N, H));
                half hdv = saturate((half)dot(H, V));

                float r = clamp((float)roughness, 0.045, 1.0);
                float a = r * r;
                float a2 = a * a;

                // GGX NDF
                float ndhF = (float)ndh;
                float denom = ndhF * ndhF * (a2 - 1.0) + 1.0;
                float D = a2 / max(3.14159265 * denom * denom, 1e-5);

                // Smith Schlick-GGX geometry term (direct lighting k = (r + 1)^2 / 8)
                float k = (r + 1.0) * (r + 1.0) * 0.125;
                float ndvF = (float)ndv;
                float ndlF = (float)ndl;
                float gV = ndvF / max(ndvF * (1.0 - k) + k, 1e-5);
                float gL = ndlF / max(ndlF * (1.0 - k) + k, 1e-5);
                float G = gV * gL;

                // Fresnel-Schlick (explicit multiplication to avoid pow(neg) NaN)
                half3 F0 = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metallic);
                half om = 1.0h - hdv;
                half om2 = om * om;
                half fresnelPow = om2 * om2 * om;
                half3 F = F0 + (1.0h - F0) * fresnelPow;

                float specDenom = max(4.0 * ndvF * ndlF, 1e-4);
                half specScalar = (half)min((D * G) / specDenom, 16.0);
                half3 specBRDF = F * specScalar;

                // Energy-conserving Lambertian diffuse scaled so radiance matches solar irradiance
                half3 kD = (1.0h - F) * (1.0h - metallic);
                half3 diffBRDF = kD * albedo * (1.0h / 3.14159265h);

                outSpecOnly = specBRDF * lightRadiance * ndl;
                return (diffBRDF + specBRDF) * lightRadiance * ndl;
            }

            // Analytical ray-plane intersection for realistic planetary ring shadow with Cassini/Encke gaps
            half EvaluateRingShadow(float3 posWS, float3 L)
            {
                if (_RingShadowStrength <= 0.001h || _RingOuterRadius <= _RingInnerRadius + 0.001)
                    return 1.0h;

                float3 pCenter = _PlanetCenter.w > 0.5 ? _PlanetCenter.xyz : TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 rawN = _RingNormal.xyz;
                if (dot(rawN, rawN) < 1e-5) rawN = float3(0.0, 1.0, 0.0);
                float3 ringN = _RingNormal.w > 0.5 ? normalize(rawN) : normalize(TransformObjectToWorldNormal(rawN));

                float denom = dot(L, ringN);
                if (abs(denom) < 1e-4)
                    return 1.0h;

                float t = dot(pCenter - posWS, ringN) / denom;
                if (t <= 0.0)
                    return 1.0h;

                float3 hit = posWS + L * t;
                float r = length(hit - pCenter);
                float uRing = (r - _RingInnerRadius) / max(_RingOuterRadius - _RingInnerRadius, 1e-4);
                if (uRing <= 0.0 || uRing >= 1.0)
                    return 1.0h;

                float edgeFade = smoothstep(0.0, 0.04, uRing) * smoothstep(0.0, 0.04, 1.0 - uRing);

                // Match radial optical depth profile (C inner haze, dense B, Cassini gap, A + Encke gap, F strand)
                float density = 0.02;
                if (uRing < 0.22)
                {
                    density = lerp(0.10, 0.36, smoothstep(0.03, 0.22, uRing));
                }
                else if (uRing < 0.56)
                {
                    float fine = 0.86 + 0.14 * sin(uRing * 190.0 + 0.4) * cos(uRing * 67.0);
                    density = (0.72 + 0.24 * sin(saturate((uRing - 0.22) / 0.34) * 3.14159265)) * fine;
                }
                else if (uRing < 0.635)
                {
                    float distEdge = min(uRing - 0.56, 0.635 - uRing);
                    density = lerp(0.32, 0.04, saturate(distEdge / 0.015));
                }
                else if (uRing < 0.895)
                {
                    float ringlets = 0.88 + 0.12 * sin(uRing * 230.0 - 0.8);
                    density = lerp(0.66, 0.42, saturate((uRing - 0.635) / 0.26) * 0.7) * ringlets;
                    if (uRing > 0.805 && uRing < 0.826)
                    {
                        float ed = min(uRing - 0.805, 0.826 - uRing);
                        density *= lerp(0.85, 0.08, saturate(ed / 0.005));
                    }
                }
                else if (uRing >= 0.925 && uRing <= 0.955)
                {
                    density = sin(saturate((uRing - 0.925) / 0.03) * 3.14159265) * 0.42;
                }

                // Soft penumbra when sun angle grazes the ring plane
                float grazingSoft = smoothstep(0.0, 0.12, abs(denom));
                half occ = saturate((half)(density * edgeFade * grazingSoft) * _RingShadowStrength);
                return 1.0h - occ * 0.88h;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.posOS = IN.positionOS.xyz;
                OUT.normalOS = normalize(IN.normalOS);
                OUT.posWS = posWS;
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dirOS = normalize(IN.posOS + float3(1e-5, 0.0, 0.0));
                float2 sphUV = DirToEquirectUV(dirOS);
                float2 duvdx, duvdy;
                ComputeSeamlessEquirectGrad(sphUV, duvdx, duvdy);

                // 1) Sample 4K Seamless Albedo (RGB) + Physical Smoothness/Ocean Mask (A)
                half4 baseSample = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, sphUV, duvdx, duvdy);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half smoothness = saturate(baseSample.a * _SmoothnessScale);
                half landWeight = saturate(1.0h - smoothness * 0.88h);

                // 2) Aligned 4K Equirectangular Macro-Normal + Close-Range 3D Micro-Relief
                float microDetailVal;
                float3 sphT;
                float3 sphB;
                float horizLen;
                float poleFade;
                float3 nOS = SampleAlignedSphericalNormalOS(
                    dirOS, normalize(IN.normalOS), sphUV, duvdx, duvdy,
                    _BumpScale, landWeight,
                    microDetailVal, sphT, sphB, horizLen, poleFade);
                float3 N = normalize(TransformObjectToWorldNormal(nOS));
                float3 Ngeo = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);

                // Subtle close-range micro-albedo breakup on solid terrain (keeps oceans silky)
                float uvStep = max(length(duvdx), length(duvdy));
                float closeFade = saturate(1.0 - smoothstep(0.0006, 0.0040, uvStep));
                albedo *= (1.0h + (half)(microDetailVal * 0.11 * closeFade) * landWeight);

                // Per-planet color grading (saturation + contrast)
                half lum = dot(albedo, half3(0.299h, 0.587h, 0.114h));
                albedo = lerp(lum.xxx, albedo, _Saturation);
                albedo = saturate((albedo - 0.5h) * _Contrast + 0.5h);

                // 3) Sun-oriented space lighting (supports explicit _SunDir override with _SunWorldPos fallback)
                float3 toSun = _SunWorldPos.xyz - IN.posWS;
                float sunDistSq = dot(toSun, toSun);
                float3 fallbackL = sunDistSq > 0.001 ? normalize(toSun) : normalize(float3(0.75, 0.42, 0.52));
                bool hasSunDirOverride = (_SunDir.w > 0.5) || (dot(_SunDir.xyz, _SunDir.xyz) > 0.25);
                float3 L = hasSunDirOverride ? normalize(_SunDir.xyz) : fallbackL;

                half ndlGeo = (half)dot(Ngeo, L);
                half dayMask = smoothstep(-0.08h, 0.15h, ndlGeo);

                // Crisp twilight atmospheric scattering along the terminator band (explicit squaring — zero pow(neg) NaN)
                half twBand = (ndlGeo - 0.015h) * 6.4h;
                half twilight = exp(-(twBand * twBand)) * 0.36h;
                half3 twilightCol = lerp(_AtmosphereColor.rgb, half3(1.0h, 0.42h, 0.14h), 0.58h);

                // Analytical planetary ring shadow across surface & clouds
                half ringShadow = EvaluateRingShadow(IN.posWS, L);

                // 4) Cloud layer sampling + cloud shadow projected along REAL sun direction (_SunDir / L)
                float2 cloudUV = float2(frac(sphUV.x + _Time.y * ((float)_CloudSpeed * 0.08)), sphUV.y);
                float3 sunDirOS = normalize(mul((float3x3)GetWorldToObjectMatrix(), L));
                float sunTanE = dot(sunDirOS, sphT);
                float sunTanS = dot(sunDirOS, sphB); // +sphB is south (-v)
                float elevClamp = max((float)ndlGeo, 0.28);
                float shadowAltScale = (0.0055 / elevClamp) * poleFade;
                float2 shadowDelta = float2(
                    clamp((sunTanE / max(horizLen, 0.28)) * shadowAltScale, -0.025, 0.025),
                    clamp(-sunTanS * shadowAltScale, -0.018, 0.018));
                float2 shadowUV = float2(frac(cloudUV.x + shadowDelta.x), clamp(cloudUV.y + shadowDelta.y, 0.002, 0.998));

                half4 cloudSample = SAMPLE_TEXTURE2D_GRAD(_CloudMap, sampler_CloudMap, cloudUV, duvdx, duvdy);
                half cloudAlpha = saturate(cloudSample.a * _CloudOpacity);
                half cloudShadowTex = SAMPLE_TEXTURE2D_GRAD(_CloudMap, sampler_CloudMap, shadowUV, duvdx, duvdy).a;
                half cloudShadow = cloudShadowTex * saturate(_CloudOpacity * 1.45h + 0.18h) * 0.48h * dayMask;

                // 5) Energy-Conserving GGX Direct Solar Lighting (multiplied by PI-calibrated solar irradiance)
                half roughness = saturate(1.0h - smoothness * 0.92h);
                half3 sunColor = lerp(half3(1.0h, 0.98h, 0.94h), half3(1.0h, 0.64h, 0.36h), twilight * 1.35h);
                half3 sunRadiance = sunColor * (4.15h * dayMask * ringShadow * (1.0h - cloudShadow));
                half3 sunSpecDummy;
                half3 directSolar = EvaluateGGXDirect(N, V, L, albedo, _Metallic, roughness, sunRadiance, sunSpecDummy);
                // Re-attenuate specular glint where dense clouds obscure oceans/ice
                directSolar -= sunSpecDummy * (cloudAlpha * 0.88h);

                // 6) Subtle Cool Nebula / Earthshine Night Fill (directional hemisphere bounce, zero flat mud!)
                half ambientFill = clamp(_AmbientSpace, 0.01h, 0.35h);
                half nightHemi = saturate(0.55h + 0.45h * (half)dot(Ngeo, float3(0.28, 0.65, -0.45)));
                half3 nightTint = lerp(half3(0.30h, 0.38h, 0.56h), _NightFillColor.rgb * 1.45h, 0.65h);
                half3 ambientBounce = albedo * (ambientFill * nightTint * nightHemi * (1.0h - dayMask * 0.35h));
                // Subtle sunlit planet-side bounce fill so craters near terminator keep relief
                ambientBounce += albedo * (_AtmosphereColor.rgb * (ambientFill * 0.25h * saturate(ndlGeo * 0.5h + 0.5h)));

                half3 surfaceLit = ambientBounce + directSolar;
                surfaceLit += twilight * twilightCol * (albedo * 0.85h + 0.15h) * ringShadow;

                // 7) URP _AdditionalLights (Forward+ safe: ships, explosions, laser flashes, nebulae point lights)
            #if defined(_ADDITIONAL_LIGHTS)
                if (_AdditionalLightsStrength > 0.001h)
                {
                    uint addLightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                    InputData inputData = (InputData)0;
                    inputData.positionWS = IN.posWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionHCS.xy);
                #endif
                    LIGHT_LOOP_BEGIN(addLightCount)
                        Light addLight = GetAdditionalLight(lightIndex, IN.posWS);
                        float atten = min(addLight.distanceAttenuation * addLight.shadowAttenuation, 4.0);
                        if (atten > 0.0005)
                        {
                            // Prevent double-lighting from a distant point light aligned exactly with the analytical sun
                            float sunAlign = dot(addLight.direction, L);
                            float sunLightGate = (sunAlign > 0.9985 && sunDistSq > 400.0) ? 0.0 : 1.0;
                            half3 addRad = (half3)(addLight.color * atten * 2.2 * (float)_AdditionalLightsStrength * sunLightGate);
                            half3 addSpecDummy;
                            surfaceLit += EvaluateGGXDirect(N, V, addLight.direction, albedo, _Metallic, roughness, addRad, addSpecDummy);
                        }
                    LIGHT_LOOP_END
                }
            #endif

                // Clouds are softly lit by the sun, shadowed by rings, and warm delicately at twilight
                half3 cloudSunCol = lerp(half3(1.0h, 0.99h, 0.97h), half3(1.0h, 0.70h, 0.44h), twilight * 1.75h);
                half cloudDiff = saturate(ndlGeo * 0.90h + 0.10h) * dayMask * ringShadow;
                half3 cloudLit = cloudSample.rgb * _CloudTint.rgb * (ambientFill * nightTint * 0.55h + cloudDiff * 1.24h * cloudSunCol);
                half3 litCol = lerp(surfaceLit, cloudLit, cloudAlpha);

                // 8) Crisp Night-side Cities / Bioluminescence / Volcanic Magma / Rift Emission
                half3 emTex = SAMPLE_TEXTURE2D_GRAD(_EmissionMap, sampler_EmissionMap, sphUV, duvdx, duvdy).rgb;
                half nightFactor = lerp(1.0h, 1.0h - smoothstep(-0.14h, 0.10h, ndlGeo), _NightOnlyEmission);
                half emissiveBoost = lerp(1.0h, 1.52h, 1.0h - smoothstep(-0.22h, 0.14h, ndlGeo));
                half3 emission = emTex * _EmissionColor.rgb * _EmissionStrength * nightFactor * emissiveBoost * (1.0h - cloudAlpha * 0.55h);
                // Faint scattered cityglow diffusing through thin clouds on the night side
                half3 cityCloudGlow = emTex * _EmissionColor.rgb * (_EmissionStrength * 0.18h * nightFactor * cloudAlpha);

                // 9) Rayleigh Atmospheric Fresnel Rim Scattering (strongest on sunlit limb, reddened on terminator)
                half ndv = saturate((half)dot(Ngeo, V));
                half invNdv = max(1.0h - ndv, 0.0001h);
                half fresnel = pow(invNdv, max(_AtmospherePower, 0.0001h));
                half sunRimWeight = saturate(ndlGeo * 0.78h + 0.28h) * lerp(0.45h, 1.0h, ringShadow);
                half3 rimTint = lerp(_AtmosphereColor.rgb, twilightCol, saturate(twilight * 1.8h));
                half3 atmosphere = rimTint * fresnel * _AtmosphereIntensity * sunRimWeight * 0.75h;

                half3 finalRgb = litCol + emission + cityCloudGlow + atmosphere;
                return half4(finalRgb, 1.0h);
            }
            ENDHLSL
        }

        // Own depth/shadow passes sharing the exact same UnityPerMaterial layout from HLSLINCLUDE (SRP Batcher safe)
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
                float3 n = normalize(input.normalWS);
                float2 oct = PackNormalOctQuadEncode(n);
                float2 remapped = saturate(oct * 0.5 + 0.5);
                outNormalWS = half4(PackFloat2To888(remapped), 0.0);
            #else
                outNormalWS = half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
