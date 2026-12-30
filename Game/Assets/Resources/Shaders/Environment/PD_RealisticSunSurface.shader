Shader "PlanetDiscover/Environment/RealisticSunSurface"
{
    Properties
    {
        _PhotosphereMap ("Solar Photosphere Albedo", 2D) = "white" {}
        _TurbulenceMap ("Solar Plasma Turbulence Flow", 2D) = "white" {}
        [HDR] _SunspotColor ("Sunspot Umbra Color", Color) = (0.28, 0.035, 0.008, 1.0)
        [HDR] _PlasmaMidColor ("Molten Plasma Orange HDR", Color) = (1.95, 0.62, 0.06, 1.0)
        [HDR] _FlareHotColor ("Active Flare White-Gold HDR", Color) = (3.15, 2.30, 0.92, 1.0)
        [HDR] _LimbRimColor ("Chromosphere Rim HDR", Color) = (2.60, 0.88, 0.14, 1.0)
        _Tiling ("Triplanar Plasma Tiling", Float) = 1.65
        _FlowSpeed ("Surface Convection Speed", Float) = 0.036
        _WarpStrength ("Domain Warp Fluidity", Range(0.0, 0.35)) = 0.14
        _SwellAmp ("Surface Plasma Swell", Range(0.0, 0.03)) = 0.008
        _LimbDarkening ("Physical Limb Darkening", Range(0.0, 1.0)) = 0.58
        _EmissionIntensity ("Star Brightness HDR", Range(0.4, 2.5)) = 1.08
        _GranulationScale ("Procedural 3D Granulation Scale", Float) = 18.0
        _DifferentialSpin ("Differential Latitude Rotation", Range(0.0, 1.0)) = 0.55
        _SunspotCoverage ("Sunspot Active Region Density", Range(0.0, 1.0)) = 0.48
        _ProminenceGlow ("Magnetic Prominence Rim Glow", Range(0.0, 2.5)) = 1.15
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
            Name "PD_RealisticSunSurface"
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
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 viewDirWS : TEXCOORD3;
            };

            TEXTURE2D(_PhotosphereMap);
            SAMPLER(sampler_PhotosphereMap);
            TEXTURE2D(_TurbulenceMap);
            SAMPLER(sampler_TurbulenceMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _PhotosphereMap_ST;
                float4 _TurbulenceMap_ST;
                half4 _SunspotColor;
                half4 _PlasmaMidColor;
                half4 _FlareHotColor;
                half4 _LimbRimColor;
                float _Tiling;
                float _FlowSpeed;
                float _WarpStrength;
                float _SwellAmp;
                half _LimbDarkening;
                half _EmissionIntensity;
                float _GranulationScale;
                half _DifferentialSpin;
                half _SunspotCoverage;
                half _ProminenceGlow;
            CBUFFER_END

            float PD_SunHash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float PD_SunNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = PD_SunHash31(i + float3(0.0, 0.0, 0.0));
                float n100 = PD_SunHash31(i + float3(1.0, 0.0, 0.0));
                float n010 = PD_SunHash31(i + float3(0.0, 1.0, 0.0));
                float n110 = PD_SunHash31(i + float3(1.0, 1.0, 0.0));
                float n001 = PD_SunHash31(i + float3(0.0, 0.0, 1.0));
                float n101 = PD_SunHash31(i + float3(1.0, 0.0, 1.0));
                float n011 = PD_SunHash31(i + float3(0.0, 1.0, 1.0));
                float n111 = PD_SunHash31(i + float3(1.0, 1.0, 1.0));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            // Multi-octave boiling 3D convection & ridged cellular solar granulation
            float PD_SunGranulationFbm(float3 p)
            {
                float n1 = PD_SunNoise3D(p);
                float n2 = PD_SunNoise3D(p * 2.15 + float3(13.1, 7.3, 19.7));
                float n3 = PD_SunNoise3D(p * 4.42 + float3(27.9, 3.1, 11.3));
                float n4 = PD_SunNoise3D(p * 8.65 + float3(5.4, 21.8, 31.2));
                // Ridged inversion creates bright rising granule domes & dark cooling intergranular lanes
                float cellA = 1.0 - abs(n1 * 2.0 - 1.0);
                float cellB = 1.0 - abs(n2 * 2.0 - 1.0);
                float cellC = 1.0 - abs(n3 * 2.0 - 1.0);
                return saturate(cellA * 0.42 + cellB * 0.30 + cellC * 0.18 + n4 * 0.10);
            }

            // Seamless 360-degree triplanar sampling (zero UV seam, zero polar pinching)
            half3 SampleTriplanarRGB(TEXTURE2D_PARAM(tex, samp), float3 p, float3 w, float2 drift)
            {
                half3 cx = SAMPLE_TEXTURE2D(tex, samp, p.yz + drift).rgb;
                half3 cy = SAMPLE_TEXTURE2D(tex, samp, p.xz + drift * float2(-0.85, 0.92)).rgb;
                half3 cz = SAMPLE_TEXTURE2D(tex, samp, p.xy + drift * float2(0.95, -0.78)).rgb;
                return cx * (half)w.x + cy * (half)w.y + cz * (half)w.z;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float3 nOS = normalize(IN.normalOS);
                float t = _Time.y;

                // Gentle living stellar convection breathing along the surface normal
                float swell = (sin(posOS.x * 7.5 + t * 1.15) * cos(posOS.y * 6.8 - t * 0.95)
                             + sin(posOS.z * 8.2 + t * 1.35) * 0.65) * _SwellAmp;
                posOS += nOS * swell;

                float3 posWS = TransformObjectToWorld(posOS);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.posOS = normalize(IN.positionOS.xyz);
                OUT.normalOS = nOS;
                OUT.normalWS = normalize(TransformObjectToWorldNormal(nOS));
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float3 rawDir = normalize(IN.posOS);

                // Physical differential latitude rotation (Faye/Carrington law: equator shears ahead of poles)
                float sinLat = rawDir.y;
                float diffOmega = 1.0 - (float)_DifferentialSpin * 0.34 * sinLat * sinLat;
                float spinAngle = t * _FlowSpeed * 1.45 * diffOmega;
                float cS = cos(spinAngle);
                float sS = sin(spinAngle);
                float3 diffDir = float3(
                    rawDir.x * cS - rawDir.z * sS,
                    rawDir.y,
                    rawDir.x * sS + rawDir.z * cS);

                float3 triW = pow(abs(diffDir), 4.0);
                triW /= max(triW.x + triW.y + triW.z, 0.0001);

                float3 pBase = diffDir * _Tiling;

                // Dual counter-drifting convection flow fields for silky living plasma motion
                float2 driftA = float2(t * _FlowSpeed * 0.72, t * _FlowSpeed * 0.34);
                float2 driftB = float2(-t * _FlowSpeed * 0.56, t * _FlowSpeed * 0.48);

                half3 flowA = SampleTriplanarRGB(TEXTURE2D_ARGS(_TurbulenceMap, sampler_TurbulenceMap), pBase * 0.92, triW, driftA);
                half3 flowB = SampleTriplanarRGB(TEXTURE2D_ARGS(_TurbulenceMap, sampler_TurbulenceMap), pBase * 1.48, triW, driftB);

                // Domain-warped organic boiling granulation
                float3 warpOffset = float3(
                    ((float)flowA.r - 0.5) * 2.0,
                    ((float)flowB.g - 0.5) * 2.0,
                    ((float)flowA.b - (float)flowB.r)) * _WarpStrength;

                half3 photoA = SampleTriplanarRGB(TEXTURE2D_ARGS(_PhotosphereMap, sampler_PhotosphereMap), pBase + warpOffset, triW, driftA * 0.65);
                half3 photoB = SampleTriplanarRGB(TEXTURE2D_ARGS(_PhotosphereMap, sampler_PhotosphereMap), pBase * 1.62 - warpOffset * 0.75, triW, driftB * 0.75);

                // Multi-octave procedural 3D solar granulation + supergranulation convective cells
                float granScale = max(_GranulationScale, 2.0);
                float3 gWarp = float3(
                    PD_SunNoise3D(diffDir * 4.2 + float3(t * 0.09, 0.0, 0.0)) - 0.5,
                    PD_SunNoise3D(diffDir * 4.2 + float3(11.7, -t * 0.07, 3.1)) - 0.5,
                    PD_SunNoise3D(diffDir * 4.2 + float3(5.3, 17.2, t * 0.08)) - 0.5) * (_WarpStrength * 2.2);
                float procGran = PD_SunGranulationFbm(diffDir * granScale + gWarp + float3(t * 0.05, -t * 0.03, t * 0.04));
                float superGran = PD_SunNoise3D(diffDir * (granScale * 0.34) - gWarp * 0.5);

                // Active regions / sunspots concentrated near mid-low solar butterfly belts
                float beltMask = smoothstep(0.02, 0.16, abs(sinLat)) * (1.0 - smoothstep(0.46, 0.72, abs(sinLat)));
                float spotField = PD_SunNoise3D(diffDir * 6.4 + gWarp * 0.35 + float3(2.3, 9.1, 4.7))
                                * 0.68 + PD_SunNoise3D(diffDir * 13.8 + float3(14.2, 1.8, 7.6)) * 0.32;
                float spotThreshold = lerp(0.18, 0.40, (float)_SunspotCoverage);
                float penumbra = (1.0 - smoothstep(spotThreshold * 0.72, spotThreshold + 0.06, spotField)) * beltMask;
                float umbra = (1.0 - smoothstep(spotThreshold * 0.46, spotThreshold * 0.78, spotField)) * beltMask;
                // Hot magnetic faculae/plage rings encircling sunspot active regions
                float faculaeRing = smoothstep(spotThreshold * 0.75, spotThreshold + 0.04, spotField)
                                  * (1.0 - smoothstep(spotThreshold + 0.06, spotThreshold + 0.22, spotField)) * beltMask;

                // Blend NASA SDO triplanar texture detail with crisp procedural 3D granulation
                half3 rawPhoto = photoA * 0.62h + photoB * 0.38h;
                half texHeat = saturate(dot(rawPhoto, half3(0.45h, 0.42h, 0.13h)));
                half flareVeins = saturate((flowA.r * flowB.g) * 1.9h + (half)(faculaeRing * 0.85));
                float pulse = 0.92 + 0.08 * sin(t * 1.85 + rawDir.y * 5.0 + (float)flowA.r * 4.0);
                half activeTemp = saturate(texHeat * 0.56h + (half)(procGran * 0.38 + superGran * 0.14) + flareVeins * 0.34h);
                // Carve dark umbra/penumbra cooling regions cleanly
                activeTemp = lerp(activeTemp, 0.05h, (half)saturate(umbra * 0.92 + penumbra * 0.42));

                // Physical blackbody stellar color ramp: dark crimson sunspots -> molten orange -> blazing white-gold flares
                half3 starColor = lerp(_SunspotColor.rgb, _PlasmaMidColor.rgb, smoothstep(0.10h, 0.54h, activeTemp));
                starColor = lerp(starColor, _FlareHotColor.rgb, smoothstep(0.50h, 0.92h, activeTemp));
                starColor += _FlareHotColor.rgb * (half)(faculaeRing * 0.42 * procGran);

                // Preserve fine cellular granulation texture detail without washing out to flat cream
                starColor *= lerp(half3(0.56h, 0.34h, 0.18h), half3(1.18h, 1.06h, 0.92h), saturate(rawPhoto * 1.05h + (half)(procGran * 0.42)));

                // Wavelength-dependent physical solar limb darkening (blue darkens faster -> amber/crimson edge!)
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(IN.viewDirWS);
                half ndv = saturate((half)dot(nWS, vWS));
                float ndvSafe = max((float)ndv, 0.0001);
                float ldAmt = (float)_LimbDarkening;
                half3 limbDarkRGB = half3(
                    (half)lerp(1.0 - ldAmt * 0.72, 1.0, pow(ndvSafe, 0.40)),
                    (half)lerp(1.0 - ldAmt * 0.96, 1.0, pow(ndvSafe, 0.56)),
                    (half)lerp(1.0 - min(ldAmt * 1.18, 0.94), 1.0, pow(ndvSafe, 0.74)));

                // Animated magnetic prominence rim glow dancing along the chromosphere edge
                float rimNoise = PD_SunGranulationFbm(diffDir * 10.5 + float3(t * 0.24, -t * 0.18, t * 0.12));
                half chromosphereRim = pow(max(1.0h - ndv, 0.0001h), 3.2h) * (half)(0.75 + 0.85 * rimNoise) * _ProminenceGlow;

                half3 finalRgb = starColor * limbDarkRGB * (half)pulse;
                finalRgb += _LimbRimColor.rgb * chromosphereRim * (0.78h + 0.48h * flareVeins);
                finalRgb *= _EmissionIntensity;

                return half4(finalRgb, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
