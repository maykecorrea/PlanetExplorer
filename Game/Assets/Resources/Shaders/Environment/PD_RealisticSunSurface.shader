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
            CBUFFER_END

            // Seamless 360-degree triplanar sampling (zero UV seam, zero polar pinching!)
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
                float3 nOS = normalize(IN.normalOS);
                float3 triW = pow(abs(nOS), 4.0);
                triW /= max(triW.x + triW.y + triW.z, 0.0001);

                float t = _Time.y;
                float3 pBase = IN.posOS * _Tiling;

                // Dual counter-drifting convection flow fields for silky living plasma motion
                float2 driftA = float2(t * _FlowSpeed, t * _FlowSpeed * 0.42);
                float2 driftB = float2(-t * _FlowSpeed * 0.68, t * _FlowSpeed * 0.56);

                half3 flowA = SampleTriplanarRGB(TEXTURE2D_ARGS(_TurbulenceMap, sampler_TurbulenceMap), pBase * 0.92, triW, driftA);
                half3 flowB = SampleTriplanarRGB(TEXTURE2D_ARGS(_TurbulenceMap, sampler_TurbulenceMap), pBase * 1.48, triW, driftB);

                // Domain-warped organic boiling granulation
                float3 warpOffset = float3(
                    ((float)flowA.r - 0.5) * 2.0,
                    ((float)flowB.g - 0.5) * 2.0,
                    ((float)flowA.b - (float)flowB.r)) * _WarpStrength;

                half3 photoA = SampleTriplanarRGB(TEXTURE2D_ARGS(_PhotosphereMap, sampler_PhotosphereMap), pBase + warpOffset, triW, driftA * 0.72);
                half3 photoB = SampleTriplanarRGB(TEXTURE2D_ARGS(_PhotosphereMap, sampler_PhotosphereMap), pBase * 1.62 - warpOffset * 0.75, triW, driftB * 0.85);

                // Combine granulation octaves with animated magnetic filament hotspots
                half3 rawPhoto = photoA * 0.68h + photoB * 0.44h;
                half heat = saturate(dot(rawPhoto, half3(0.45h, 0.42h, 0.13h)));
                half flareVeins = saturate((flowA.r * flowB.g) * 1.95h);
                float pulse = 0.92 + 0.08 * sin(t * 1.85 + IN.posOS.y * 5.0 + (float)flowA.r * 4.0);
                half activeTemp = saturate(heat * 0.84h + flareVeins * 0.42h);

                // Physical blackbody stellar color ramp: dark crimson sunspots -> molten orange -> blazing white-gold flares
                half3 starColor = lerp(_SunspotColor.rgb, _PlasmaMidColor.rgb, smoothstep(0.10h, 0.54h, activeTemp));
                starColor = lerp(starColor, _FlareHotColor.rgb, smoothstep(0.50h, 0.94h, activeTemp));

                // Preserve fine cellular granulation texture detail without washing out to flat cream
                starColor *= lerp(half3(0.55h, 0.35h, 0.20h), half3(1.18h, 1.06h, 0.92h), saturate(rawPhoto * 1.35h));

                // Physical Solar Limb Darkening + glowing fiery chromosphere edge
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(IN.viewDirWS);
                half ndv = saturate((half)dot(nWS, vWS));

                half limbDark = lerp(1.0h - _LimbDarkening, 1.0h, pow(max(ndv, 0.0001h), 0.55h));
                half chromosphereRim = pow(max(1.0h - ndv, 0.0001h), 3.6h) * (0.78h + 0.55h * flareVeins);

                half3 finalRgb = starColor * limbDark * (half)pulse;
                finalRgb += _LimbRimColor.rgb * chromosphereRim * 0.88h;
                finalRgb *= _EmissionIntensity;

                return half4(finalRgb, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
