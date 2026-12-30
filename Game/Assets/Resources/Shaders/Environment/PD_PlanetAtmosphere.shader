Shader "PlanetDiscover/Environment/PlanetAtmosphere"
{
    Properties
    {
        [HDR] _AtmosphereColor ("Atmosphere Halo Color", Color) = (0.32, 0.72, 1.0, 1.0)
        _BaseColor ("Optional Soft Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _FresnelPower ("Halo Falloff Power", Range(1.5, 8.0)) = 4.0
        _Intensity ("Halo Intensity", Range(0.0, 3.0)) = 1.1
        _SunWorldPos ("Sun World Position (XYZ)", Vector) = (0.0, 0.0, 0.0, 1.0)
        _SunDir ("Sun Direction Override (XYZ, W=1 Active)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _PlanetCenter ("Planet Center World (XYZ, W=1 Active)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _PlanetRadius ("Planet Radius World (0=Auto)", Float) = 0.0
        _AtmosphereRadius ("Atmosphere Radius World (0=Auto)", Float) = 0.0
        _RayleighStrength ("Rayleigh Scattering Strength", Range(0.0, 3.0)) = 1.15
        _MieStrength ("Mie Forward Scatter Strength", Range(0.0, 3.0)) = 0.85
        _MieG ("Mie Anisotropy g", Range(0.0, 0.95)) = 0.76
        _TerminatorReddening ("Terminator Sunset Reddening", Range(0.0, 2.0)) = 1.15
        _ScaleHeight ("Atmosphere Density Falloff", Range(1.5, 10.0)) = 4.2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+8"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _AtmosphereColor;
            half4 _BaseColor;
            half _FresnelPower;
            half _Intensity;
            float4 _SunWorldPos;
            float4 _SunDir;
            float4 _PlanetCenter;
            float _PlanetRadius;
            float _AtmosphereRadius;
            half _RayleighStrength;
            half _MieStrength;
            half _MieG;
            half _TerminatorReddening;
            half _ScaleHeight;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        };

        struct Varyings
        {
            float4 positionHCS : SV_POSITION;
            float3 posOS : TEXCOORD0;
            float3 posWS : TEXCOORD1;
            float3 normalWS : TEXCOORD2;
        };

        Varyings PDAtmoVert(Attributes IN)
        {
            Varyings OUT;
            OUT.posOS = IN.positionOS.xyz;
            OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
            OUT.positionHCS = TransformWorldToHClip(OUT.posWS);
            OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
            return OUT;
        }

        bool IntersectSphereOrigin(float3 ro, float3 rd, float r, out float t0, out float t1)
        {
            float b = dot(ro, rd);
            float c = dot(ro, ro) - r * r;
            float disc = b * b - c;
            if (disc < 0.0)
            {
                t0 = 0.0;
                t1 = 0.0;
                return false;
            }
            float sq = sqrt(disc);
            t0 = -b - sq;
            t1 = -b + sq;
            return t1 > 0.0;
        }

        float PhaseRayleigh(float cosTheta)
        {
            return 0.75 * (1.0 + cosTheta * cosTheta) * (1.0 / (4.0 * 3.14159265));
        }

        float PhaseMieHG(float cosTheta, float g)
        {
            float g2 = g * g;
            float denom = max(1.0 + g2 - 2.0 * g * cosTheta, 0.001);
            return (1.0 - g2) / (4.0 * 3.14159265 * denom * sqrt(denom));
        }

        // Shared ray-sphere Rayleigh + Mie scattering kernel in normalized object space (safe for ellipsoids & any scale)
        half3 IntegrateAtmosphereScattering(Varyings IN, bool innerVeilPass)
        {
            float3 camOS = TransformWorldToObject(_WorldSpaceCameraPos);
            float3 rayOS = IN.posOS - camOS;
            float rayLenOS = length(rayOS);
            if (rayLenOS < 1e-4)
                return half3(0.0h, 0.0h, 0.0h);
            float3 rdOS = rayOS / rayLenOS;

            float3 toFragWS = IN.posWS - _WorldSpaceCameraPos;
            float3 rdWS = dot(toFragWS, toFragWS) > 1e-5 ? normalize(toFragWS) : float3(0.0, 0.0, 1.0);

            float3 toSun = _SunWorldPos.xyz - IN.posWS;
            float3 fallbackL = dot(toSun, toSun) > 0.001 ? normalize(toSun) : normalize(float3(0.75, 0.42, 0.52));
            bool hasSunDirOverride = (_SunDir.w > 0.5) || (dot(_SunDir.xyz, _SunDir.xyz) > 0.25);
            float3 L_ws = hasSunDirOverride ? normalize(_SunDir.xyz) : fallbackL;
            float3 L_os = normalize(mul((float3x3)GetWorldToObjectMatrix(), L_ws));

            // Sphere meshes in this project have local radius 0.5 (diameter 1.0)
            const float rOuterOS = 0.5;
            float innerRatio = (_AtmosphereRadius > 0.001 && _PlanetRadius > 0.001)
                ? clamp(_PlanetRadius / _AtmosphereRadius, 0.72, 0.985)
                : (1.0 / 1.045); // Matches PlanetAtmosphereLayerScale default
            float rInnerOS = rOuterOS * innerRatio;
            float shellThickness = max(rOuterOS - rInnerOS, 0.005);

            float tOuter0, tOuter1;
            if (!IntersectSphereOrigin(camOS, rdOS, rOuterOS, tOuter0, tOuter1))
                return half3(0.0h, 0.0h, 0.0h);

            float tInner0, tInner1;
            bool hitsInner = IntersectSphereOrigin(camOS, rdOS, rInnerOS, tInner0, tInner1) && tInner1 > 0.0;

            float tStart = max(tOuter0, 0.0);
            float tEnd = tOuter1;
            if (innerVeilPass)
            {
                // Inner aerial perspective veil ONLY paints inside the solid planet silhouette (zero outer-shell edge!)
                if (!hitsInner || tInner0 <= tStart)
                    return half3(0.0h, 0.0h, 0.0h);
                tEnd = min(tInner0, tOuter1);
            }
            else
            {
                // Back-face outer halo shell terminates cleanly at inner surface if hit (and Z-buffer occludes opaque planet)
                if (hitsInner && tInner0 > tStart)
                    tEnd = min(tInner0, tOuter1);
            }

            float segLen = tEnd - tStart;
            if (segLen <= 1e-4)
                return half3(0.0h, 0.0h, 0.0h);

            // Normalized closest-approach fade kills any hard outer-shell boundary ring
            float tClosest = max(0.0, dot(-camOS, rdOS));
            float rClosest = length(camOS + rdOS * tClosest);
            float outerRimFade = smoothstep(0.0, 0.24, saturate((rOuterOS - rClosest) / shellThickness));
            if (!innerVeilPass && rClosest >= rOuterOS)
                return half3(0.0h, 0.0h, 0.0h);

            float cosTheta = dot(rdWS, L_ws);
            float rayleighPhase = PhaseRayleigh(cosTheta);
            float miePhase = min(PhaseMieHG(cosTheta, clamp((float)_MieG, 0.0, 0.94)), 2.2);

            float3 baseAtmo = (float3)_AtmosphereColor.rgb * lerp(float3(1.0, 1.0, 1.0), (float3)_BaseColor.rgb, saturate((float)_BaseColor.a) * 0.5);
            // Wavelength-selective extinction coefficients derived around the planet's base atmosphere color
            float3 betaR = lerp(float3(0.32, 0.58, 1.0), float3(1.0, 1.0, 1.0) - clamp(baseAtmo, 0.0, 0.92) * 0.72, 0.45);
            float3 sunsetCol = lerp(float3(1.0, 0.42, 0.14), float3(1.0, 0.62, 0.24), 0.35);

            const int STEPS = 6;
            float dt = segLen / (float)STEPS;
            float scaleH = max((float)_ScaleHeight, 1.5);
            float normFactor = 1.0 / max(shellThickness * 2.1, 0.01);

            float3 rayleighAccum = float3(0.0, 0.0, 0.0);
            float3 mieAccum = float3(0.0, 0.0, 0.0);
            float viewDepth = 0.0;

            for (int i = 0; i < STEPS; i++)
            {
                float t = tStart + ((float)i + 0.5) * dt;
                float3 p = camOS + rdOS * t;
                float rP = length(p);
                float h01 = saturate((rP - rInnerOS) / shellThickness);

                float localR = exp(-h01 * scaleH);
                float localM = exp(-h01 * (scaleH * 1.75));
                float stepWeight = dt * normFactor;
                viewDepth += localR * stepWeight;

                // Solar zenith elevation + analytical optical depth along sun ray for crisp terminator reddening
                float3 pDir = p / max(rP, 1e-4);
                float sunElev = dot(pDir, L_os);
                float dayGate = smoothstep(-0.26, 0.16, sunElev);

                // Longer sun path through atmosphere at twilight attenuates blue wavelengths faster -> amber/crimson limb
                float twZone = (sunElev - 0.02) * 4.6;
                float twAmt = exp(-(twZone * twZone)) * (float)_TerminatorReddening;
                float sunOptical = exp(-max(0.0, 0.25 - sunElev) * 3.8 * (1.0 - h01 * 0.7));
                float3 sunTrans = exp(-betaR * (twAmt * 1.45 * (1.0 - h01 * 0.65)));
                float3 scatteredTint = lerp(baseAtmo, sunsetCol, saturate(twAmt * 0.72));

                float3 viewTrans = exp(-betaR * (viewDepth * 0.48));
                float lit = dayGate * lerp(0.28, 1.0, sunOptical);
                rayleighAccum += scatteredTint * sunTrans * viewTrans * (localR * stepWeight * lit);
                mieAccum += lerp(float3(1.0, 0.94, 0.84), sunsetCol, saturate(twAmt * 0.85)) * viewTrans * (localM * stepWeight * lit);
            }

            // Linear _Intensity scaling (NO quadratic blow-out!)
            float rGain = (float)_RayleighStrength * (0.85 + rayleighPhase * 5.2);
            float mGain = (float)_MieStrength * miePhase * 0.42;
            float3 radiance = (rayleighAccum * rGain + mieAccum * mGain) * (float)_Intensity * (float)_AtmosphereColor.a;

            if (innerVeilPass)
            {
                float3 N = normalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.posWS);
                float ndv = saturate(dot(N, V));
                float fresnel = pow(max(1.0 - ndv, 0.0001), max((float)_FresnelPower * 0.82, 1.2));
                radiance *= fresnel * 0.62;
            }
            else
            {
                // Soften outer-most atmosphere edge to absolute zero before shell geometry ends
                float rimCurve = lerp(0.65, 1.0, outerRimFade);
                radiance *= outerRimFade * rimCurve * 1.15;
            }

            // Keep HDR lively yet prevent NaN/Inf explosions
            radiance = min(radiance, float3(4.5, 4.5, 4.5));
            return (half3)radiance;
        }
        ENDHLSL

        Pass
        {
            Name "PD_PlanetAtmosphere_Halo"
            Blend One One, Zero One
            Cull Front
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex PDAtmoVert
            #pragma fragment fragOuter
            #pragma target 3.0

            half4 fragOuter(Varyings IN) : SV_Target
            {
                half3 rad = IntegrateAtmosphereScattering(IN, false);
                return half4(rad, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "PD_PlanetAtmosphere_InnerLimb"
            Blend One One, Zero One
            Cull Back
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex PDAtmoVert
            #pragma fragment fragInner
            #pragma target 3.0

            half4 fragInner(Varyings IN) : SV_Target
            {
                half3 rad = IntegrateAtmosphereScattering(IN, true);
                return half4(rad, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
