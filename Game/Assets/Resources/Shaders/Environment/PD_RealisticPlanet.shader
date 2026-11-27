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

            // Converts any Object-Space direction into seamless equirectangular UV (0..1)
            // Works on ANY existing 3D mesh shape regardless of legacy low-poly Atlas UVs!
            float2 DirToEquirectUV(float3 dirOS)
            {
                float3 d = normalize(dirOS);
                float u = atan2(d.z, d.x) * (1.0 / 6.28318530718) + 0.5;
                float v = asin(clamp(d.y, -1.0, 1.0)) * (1.0 / 3.14159265359) + 0.5;
                return float2(u, v);
            }

            // Blends 3 planar normal samples in Object Space for crisp micro-relief with zero seams
            float3 SampleTriplanarNormalOS(float3 posOS, float3 normalOS, half scale, half tiling)
            {
                float3 blend = pow(abs(normalOS), 4.0);
                blend /= max(blend.x + blend.y + blend.z, 1e-5);

                float2 uvX = posOS.zy * tiling * 0.5 + 0.5;
                float2 uvY = posOS.xz * tiling * 0.5 + 0.5;
                float2 uvZ = posOS.xy * tiling * 0.5 + 0.5;

                half3 tx = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvX), scale);
                half3 ty = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvY), scale);
                half3 tz = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvZ), scale);

                // Whiteout-style object-space perturbation per axis
                float3 nx = float3(normalOS.x, tx.y + normalOS.y, tx.x + normalOS.z);
                float3 ny = float3(ty.x + normalOS.x, normalOS.y, ty.y + normalOS.z);
                float3 nz = float3(tz.x + normalOS.x, tz.y + normalOS.y, normalOS.z);

                return normalize(nx * blend.x + ny * blend.y + nz * blend.z);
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

                // 1) Sample 2K Albedo (RGB) + Smoothness/Ocean Mask (A)
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, sphUV);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;

                // Reusable per-planet color grading (saturation + contrast)
                half lum = dot(albedo, half3(0.299h, 0.587h, 0.114h));
                albedo = lerp(lum.xxx, albedo, _Saturation);
                albedo = saturate((albedo - 0.5h) * _Contrast + 0.5h);

                half smoothness = saturate(baseSample.a * _SmoothnessScale);

                // 2) Triplanar Object-Space Normal Map -> World Space (works on ANY original mesh shape!)
                float3 nOS = SampleTriplanarNormalOS(IN.posOS, normalize(IN.normalOS), _BumpScale, _TriplanarTiling);
                float3 N = normalize(TransformObjectToWorldNormal(nOS));
                float3 Ngeo = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);

                // 3) Sun-oriented space lighting (Day/Night terminator!)
                float3 toSun = _SunWorldPos.xyz - IN.posWS;
                float sunDistSq = dot(toSun, toSun);
                float3 L = sunDistSq > 0.001 ? normalize(toSun) : normalize(float3(0.75, 0.42, 0.52));

                half ndlGeo = dot(Ngeo, L);
                half ndlDetail = dot(N, L);
                // Smooth terminator wrap so relief pops dramatically near twilight
                half dayMask = smoothstep(-0.14h, 0.24h, ndlGeo);
                half diffuse = saturate(ndlDetail * 0.92h + 0.08h) * dayMask;

                // Subtle twilight warm scattering right along the terminator band
                half twilight = exp(-pow((ndlGeo - 0.02h) * 5.2h, 2.0h)) * 0.28h;
                half3 twilightCol = lerp(_AtmosphereColor.rgb, half3(1.0h, 0.48h, 0.18h), 0.45h);

                // 4) Blinn-Phong / GGX-like specular glint on oceans, ice, crystal & metallic surfaces
                float3 H = normalize(L + V);
                half ndh = saturate(dot(N, H));
                half specPower = lerp(12.0h, 140.0h, smoothness * smoothness);
                half specStrength = lerp(0.06h, 0.85h, smoothness);
                half spec = pow(ndh, specPower) * specStrength * dayMask;
                half3 specCol = lerp(half3(1.0h, 0.97h, 0.92h), albedo, _Metallic);

                // 5) Swirling meteorological cloud layer + subtle cloud shadow on terrain
                float2 cloudUV = float2(frac(sphUV.x + _Time.y * _CloudSpeed), sphUV.y);
                float2 shadowUV = float2(frac(cloudUV.x - 0.004), saturate(cloudUV.y - 0.003));
                half4 cloudSample = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, cloudUV);
                half cloudAlpha = saturate(cloudSample.a * _CloudOpacity);
                half cloudShadow = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, shadowUV).a * _CloudOpacity * 0.48h;

                half3 surfaceLit = albedo * (_AmbientSpace + diffuse * (1.0h - cloudShadow) * 1.28h);
                surfaceLit += spec * specCol * (1.0h - cloudAlpha * 0.85h);
                surfaceLit += twilight * twilightCol * albedo;

                // Clouds are softly lit by the sun and darken smoothly on the night hemisphere
                half3 cloudLit = cloudSample.rgb * _CloudTint.rgb * (_AmbientSpace * 0.65h + saturate(ndlGeo * 0.85h + 0.15h) * dayMask * 1.25h);
                half3 litCol = lerp(surfaceLit, cloudLit, cloudAlpha);

                // 6) Night-side Cities / Bioluminescence / Volcanic Magma / Rift Emission
                half3 emTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, sphUV).rgb;
                half nightFactor = lerp(1.0h, smoothstep(0.18h, -0.22h, ndlGeo), _NightOnlyEmission);
                // Even always-on lava/crystals glow slightly more dramatically on the dark hemisphere
                half emissiveBoost = lerp(1.0h, 1.38h, smoothstep(0.20h, -0.25h, ndlGeo));
                half3 emission = emTex * _EmissionColor.rgb * _EmissionStrength * nightFactor * emissiveBoost * (1.0h - cloudAlpha * 0.55h);

                // 7) Rayleigh Atmospheric Fresnel Rim Scattering (strongest on the sunlit limb!)
                half ndv = saturate(dot(Ngeo, V));
                half fresnel = pow(1.0h - ndv, _AtmospherePower);
                half sunRimWeight = saturate(ndlGeo * 0.72h + 0.38h);
                half3 atmosphere = _AtmosphereColor.rgb * fresnel * _AtmosphereIntensity * sunRimWeight;

                half3 finalRgb = litCol + emission + atmosphere;
                return half4(finalRgb, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
