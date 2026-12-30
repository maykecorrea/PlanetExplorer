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
            float4 _SunWorldPos;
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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

            // texturas e UnityPerMaterial: no HLSLINCLUDE do SubShader (iguais em todos os passes)

            // Converts any Object-Space direction into seamless equirectangular UV (0..1)
            float2 DirToEquirectUV(float3 dirOS)
            {
                float3 d = normalize(dirOS);
                float u = atan2(d.z, d.x) * (1.0 / 6.28318530718) + 0.5;
                float v = asin(clamp(d.y, -1.0, 1.0)) * (1.0 / 3.14159265359) + 0.5;
                return float2(u, v);
            }

            // Wrap-safe screen-space derivatives across the u=0/1 prime meridian so mipmaps NEVER blur at the seam!
            void ComputeSeamlessEquirectGrad(float2 uv, out float2 duvdx, out float2 duvdy)
            {
                duvdx = ddx(uv);
                duvdy = ddy(uv);
                duvdx.x = frac(duvdx.x + 0.5) - 0.5;
                duvdy.x = frac(duvdy.x + 0.5) - 0.5;
            }

            // Lightweight 3D object-space value noise (zero UV seams, zero polar pinching) for 200m orbital close-up sharpness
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

                float n000 = PD_Hash31(i + float3(0, 0, 0));
                float n100 = PD_Hash31(i + float3(1, 0, 0));
                float n010 = PD_Hash31(i + float3(0, 1, 0));
                float n110 = PD_Hash31(i + float3(1, 1, 0));
                float n001 = PD_Hash31(i + float3(0, 0, 1));
                float n101 = PD_Hash31(i + float3(1, 0, 1));
                float n011 = PD_Hash31(i + float3(0, 1, 1));
                float n111 = PD_Hash31(i + float3(1, 1, 1));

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
            float3 SampleAlignedSphericalNormalOS(float3 dirOS, float3 normalOS, float2 sphUV, float2 duvdx, float2 duvdy, half scale, half landWeight, out float microDetailVal)
            {
                half3 tMacro = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, sphUV, duvdx, duvdy), scale);

                // Analytical spherical tangent basis: +sphT = east (+u), +sphB = south (+y_down image row), N = dirOS
                float3 horiz = float3(-dirOS.z, 0.0, dirOS.x);
                float horizLen = length(horiz);
                float3 sphT = horizLen > 1e-4 ? (horiz / horizLen) : float3(1.0, 0.0, 0.0);
                float3 sphB = normalize(cross(dirOS, sphT));

                // Smooth pole guard so tangent frame never pinches at +/-90 deg latitude
                float poleFade = 1.0 - smoothstep(0.88, 0.975, abs(dirOS.y));
                tMacro.xy *= poleFade;

                float3 macroOS = normalize(sphT * tMacro.x + sphB * tMacro.y + normalOS * max(tMacro.z, 0.25h));

                // 3D micro-relief finite difference on the sphere tangent plane (razor-sharp at 150m-300m orbit!)
                float eps = 0.0022;
                float mC = PD_PlanetMicroFbm(dirOS);
                float mT = PD_PlanetMicroFbm(normalize(dirOS + sphT * eps));
                float mB = PD_PlanetMicroFbm(normalize(dirOS + sphB * eps));
                microDetailVal = mC;

                // Fade micro perturbation gently at extreme distance to prevent pixel-shimmering
                float uvStep = max(length(duvdx), length(duvdy));
                float closeRangeWeight = saturate(1.0 - smoothstep(0.0005, 0.0045, uvStep));
                float microAmp = (0.12 + 0.36 * landWeight) * saturate(scale) * closeRangeWeight;

                float dT = (mC - mT) * microAmp * 1.45;
                float dB = (mC - mB) * microAmp * 1.45;
                return normalize(macroOS + sphT * dT + sphB * dB);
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
                float3 nOS = SampleAlignedSphericalNormalOS(dirOS, normalize(IN.normalOS), sphUV, duvdx, duvdy, _BumpScale, landWeight, microDetailVal);
                float3 N = normalize(TransformObjectToWorldNormal(nOS));
                float3 Ngeo = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);

                // Subtle close-range photographic micro-albedo breakup on solid terrain (keeps oceans silky!)
                float uvStep = max(length(duvdx), length(duvdy));
                float closeFade = saturate(1.0 - smoothstep(0.0006, 0.0040, uvStep));
                albedo *= (1.0h + (half)(microDetailVal * 0.11 * closeFade) * landWeight);

                // Per-planet color grading (saturation + contrast)
                half lum = dot(albedo, half3(0.299h, 0.587h, 0.114h));
                albedo = lerp(lum.xxx, albedo, _Saturation);
                albedo = saturate((albedo - 0.5h) * _Contrast + 0.5h);

                // 3) Sun-oriented space lighting (Day/Night terminator!)
                float3 toSun = _SunWorldPos.xyz - IN.posWS;
                float sunDistSq = dot(toSun, toSun);
                float3 L = sunDistSq > 0.001 ? normalize(toSun) : normalize(float3(0.75, 0.42, 0.52));

                half ndlGeo = dot(Ngeo, L);
                half ndlDetail = dot(N, L);
                half dayMask = smoothstep(-0.14h, 0.22h, ndlGeo);
                half diffuse = saturate(ndlDetail * 0.94h + 0.06h) * dayMask;

                // Realistic twilight atmospheric scattering along the terminator band (explicit squaring — zero pow(neg) NaN!)
                half twBand = (ndlGeo - 0.015h) * 5.6h;
                half twilight = exp(-(twBand * twBand)) * 0.32h;
                half3 twilightCol = lerp(_AtmosphereColor.rgb, half3(1.0h, 0.46h, 0.16h), 0.52h);

                // 4) Crisp Orbital Ocean/Ice/Crystal Specular Sun Glint (Fresnel-weighted)
                float3 halfVec = L + V;
                float halfLen = length(halfVec);
                float3 H = halfLen > 1e-4 ? (halfVec / halfLen) : Ngeo;
                half ndh = saturate(dot(N, H));
                half ndv = saturate(dot(Ngeo, V));
                half invNdv = max(1.0h - ndv, 0.0001h);
                half fresnelSpec = lerp(0.25h, 1.0h, invNdv * invNdv * invNdv);
                half specPower = lerp(16.0h, 185.0h, smoothness * smoothness);
                half specStrength = lerp(0.05h, 0.95h, smoothness) * fresnelSpec;
                half spec = pow(max(ndh, 0.0001h), specPower) * specStrength * dayMask;
                half3 specCol = lerp(half3(1.0h, 0.97h, 0.92h), albedo, _Metallic);

                // 5) Swirling 4K meteorological cloud shadow + optional baked-in thin haze
                // The 3D PlanetCloudLayer handles primary differential spin around the tilted axis,
                // so _CloudSpeed acts only as subtle secondary atmospheric shear (matching its 0.08x drift).
                float2 cloudUV = float2(frac(sphUV.x + _Time.y * ((float)_CloudSpeed * 0.08)), sphUV.y);
                float2 shadowUV = float2(frac(cloudUV.x - 0.0035), saturate(cloudUV.y - 0.0025));
                half4 cloudSample = SAMPLE_TEXTURE2D_GRAD(_CloudMap, sampler_CloudMap, cloudUV, duvdx, duvdy);
                half cloudAlpha = saturate(cloudSample.a * _CloudOpacity);
                half cloudShadow = SAMPLE_TEXTURE2D_GRAD(_CloudMap, sampler_CloudMap, shadowUV, duvdx, duvdy).a * saturate(_CloudOpacity * 1.45h + 0.18h) * 0.36h;

                half ambientFill = clamp(_AmbientSpace, 0.01h, 0.35h);
                half3 surfaceLit = albedo * (ambientFill + diffuse * (1.0h - cloudShadow) * 1.30h);
                surfaceLit += spec * specCol * (1.0h - cloudAlpha * 0.85h);
                surfaceLit += twilight * twilightCol * (albedo * 0.85h + 0.15h);

                // Clouds are softly lit by the sun and warm slightly at the twilight terminator
                half3 cloudSunCol = lerp(half3(1.0h, 0.99h, 0.97h), half3(1.0h, 0.72h, 0.48h), twilight * 1.6h);
                half3 cloudLit = cloudSample.rgb * _CloudTint.rgb * (ambientFill * 0.55h + saturate(ndlGeo * 0.88h + 0.12h) * dayMask * 1.24h * cloudSunCol);
                half3 litCol = lerp(surfaceLit, cloudLit, cloudAlpha);

                // 6) Night-side Cities / Bioluminescence / Volcanic Magma / Rift Emission
                half3 emTex = SAMPLE_TEXTURE2D_GRAD(_EmissionMap, sampler_EmissionMap, sphUV, duvdx, duvdy).rgb;
                half nightFactor = lerp(1.0h, 1.0h - smoothstep(-0.20h, 0.16h, ndlGeo), _NightOnlyEmission);
                half emissiveBoost = lerp(1.0h, 1.42h, 1.0h - smoothstep(-0.25h, 0.20h, ndlGeo));
                half3 emission = emTex * _EmissionColor.rgb * _EmissionStrength * nightFactor * emissiveBoost * (1.0h - cloudAlpha * 0.55h);

                // 7) Rayleigh Atmospheric Fresnel Rim Scattering (strongest on the sunlit limb!)
                half fresnel = pow(max(invNdv, 0.0001h), max(_AtmospherePower, 0.0001h));
                half sunRimWeight = saturate(ndlGeo * 0.76h + 0.34h);
                half3 atmosphere = _AtmosphereColor.rgb * fresnel * _AtmosphereIntensity * sunRimWeight;

                half3 finalRgb = litCol + emission + atmosphere;
                return half4(finalRgb, 1.0h);
            }
            ENDHLSL
        }

        // Passes próprios com o MESMO UnityPerMaterial do forward. Antes vinham do FallBack URP/Lit, cujo CBUFFER tem
        // outro layout: shader incompatível com o SRP Batcher e o 1º desenho lia constantes erradas (mesmo bug do chão roxo).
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
    FallBack "Universal Render Pipeline/Lit"
}
