Shader "PlanetDiscover/Environment/PlanetaryRing"
{
    Properties
    {
        _BaseMap ("Ring Radial Profile (U=Radial, V=Azimuth)", 2D) = "white" {}
        _BaseColor ("Ring Tint & Opacity", Color) = (0.94, 0.86, 0.74, 0.82)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (0=Off, 2=Back)", Float) = 0
        _SunWorldPos ("Sun World Position (XYZ)", Vector) = (0.0, 0.0, 0.0, 1.0)
        _SunDir ("Sun Direction Override (XYZ, W=1 Active)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _PlanetCenter ("Planet Center World (XYZ, W=1 Active)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _PlanetRadius ("Planet Radius World (0=Auto)", Float) = 0.0
        _InnerRadiusRatio ("Ring Inner Ratio (0..1)", Range(0.1, 0.95)) = 0.56
        _ShadowSoftness ("Umbra Penumbra Softness", Range(0.01, 0.35)) = 0.06
        _BacklitScatter ("Henyey-Greenstein Forward Scatter", Range(0.0, 2.5)) = 1.15
        _AnisotropyG ("Mie Phase g", Range(0.0, 0.92)) = 0.68
        _OppositionSurge ("Opposition Surge Boost", Range(0.0, 1.5)) = 0.48
        _GlintStrength ("Ice Crystal Glint Strength", Range(0.0, 1.5)) = 0.55
        _MicroRingletContrast ("Micro-Ringlet Radial Contrast", Range(0.0, 1.0)) = 0.45
        _AmbientSpace ("Deep Space Ambient Fill", Range(0.0, 0.25)) = 0.04
        _FogStrength ("Distance Fog Blend", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+6"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PD_PlanetaryRing_Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull [_Cull]
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _Cull;
                float4 _SunWorldPos;
                float4 _SunDir;
                float4 _PlanetCenter;
                float _PlanetRadius;
                half _InnerRadiusRatio;
                half _ShadowSoftness;
                half _BacklitScatter;
                half _AnisotropyG;
                half _OppositionSurge;
                half _GlintStrength;
                half _MicroRingletContrast;
                half _AmbientSpace;
                half _FogStrength;
            CBUFFER_END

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
                float3 posWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            float PD_RingHash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float HenyeyGreenstein(float cosTheta, float g)
            {
                float g2 = g * g;
                float denom = max(1.0 + g2 - 2.0 * g * cosTheta, 0.001);
                return (1.0 - g2) / (4.0 * 3.14159265 * denom * sqrt(denom));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posOS = IN.positionOS.xyz;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.posWS);
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 objOriginWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 pCenter = _PlanetCenter.w > 0.5 ? _PlanetCenter.xyz : objOriginWS;
                float3 outerWorldVec = TransformObjectToWorld(float3(1.0, 0.0, 0.0)) - objOriginWS;
                float outerR = max(length(outerWorldVec), 0.001);
                float pRadius = _PlanetRadius > 0.001 ? _PlanetRadius : (outerR / 2.4);

                float3 V = GetWorldSpaceNormalizeViewDir(IN.posWS);
                float3 toSun = _SunWorldPos.xyz - IN.posWS;
                float3 fallbackL = dot(toSun, toSun) > 0.001 ? normalize(toSun) : normalize(float3(0.75, 0.42, 0.52));
                bool hasSunDirOverride = (_SunDir.w > 0.5) || (dot(_SunDir.xyz, _SunDir.xyz) > 0.25);
                float3 L = hasSunDirOverride ? normalize(_SunDir.xyz) : fallbackL;

                // Ring plane normal (always aligned to object's +Y axis regardless of mesh winding)
                float3 ringN = normalize(TransformObjectToWorldNormal(float3(0.0, 1.0, 0.0)));

                // Radial UV from mesh UV.x (falls back cleanly from object-space XZ radius if UV is absent)
                float rOS = length(IN.posOS.xz);
                float uRadial = saturate(IN.uv.x);
                if (uRadial < 0.0001 && rOS > 0.05)
                {
                    uRadial = saturate((rOS - (float)_InnerRadiusRatio) / max(1.0 - (float)_InnerRadiusRatio, 0.05));
                }
                float azAngle = atan2(IN.posOS.z, IN.posOS.x);

                // Sample ring radial profile texture (U=radial, V=azimuth)
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(uRadial, IN.uv.y));

                // Procedural micro-ringlet radial variation (crisp even at close orbital flybys!)
                float wave1 = sin(uRadial * 168.0 + 0.35) * 0.5 + 0.5;
                float wave2 = cos(uRadial * 412.0 - 1.12) * 0.5 + 0.5;
                float wave3 = sin(uRadial * 930.0 + sin(azAngle * 5.0) * 0.35) * 0.5 + 0.5;
                float microRinglets = lerp(1.0, 0.62 + 0.56 * (wave1 * 0.45 + wave2 * 0.35 + wave3 * 0.20), (float)_MicroRingletContrast);

                // Subtle azimuthal density wake modulation (shepherd-moon ripples)
                float azRipple = 0.94 + 0.06 * sin(azAngle * 3.0 + uRadial * 18.0) * cos(azAngle * 7.0 - uRadial * 9.0);

                // Soft inner & outer edge feathering (strictly ascending smoothstep edges)
                float edgeFade = smoothstep(0.0, 0.032, uRadial) * smoothstep(0.0, 0.032, 1.0 - uRadial);

                // Analytical ray-sphere planet umbra / penumbra shadow
                float3 oc = IN.posWS - pCenter;
                float proj = dot(oc, L);
                float shadowFactor = 1.0;
                float eclipseRim = 0.0;
                if (proj < 0.0)
                {
                    float dPerp = length(oc - L * proj);
                    float soft = max((float)_ShadowSoftness, 0.01);
                    float rInnerS = pRadius * (1.0 - soft);
                    float rOuterS = pRadius * (1.0 + soft);
                    shadowFactor = smoothstep(rInnerS, rOuterS, dPerp);
                    float penDist = (dPerp - pRadius) / max(pRadius * soft * 0.85, 0.01);
                    eclipseRim = exp(-(penDist * penDist)) * 0.35;
                }

                // Reflected (lit side) vs transmitted (opposite side) ring illumination
                float vSide = dot(ringN, V);
                float lSide = dot(ringN, L);
                float sameSide = smoothstep(-0.18, 0.18, vSide * lSide);
                float opticalDepth = saturate((float)texCol.a * (float)_BaseColor.a * microRinglets * 1.35);

                // Base diffuse reflectance (bright icy bounce on sunlit face, translucent attenuation when viewed from dark side)
                float sunIncidence = 0.36 + 0.64 * saturate(abs(lSide) * 2.2);
                float transmitWeight = lerp(0.85, 0.28, opticalDepth);
                float sideFactor = lerp(transmitWeight, 1.0, sameSide);

                // Henyey-Greenstein forward scattering when backlit by the sun
                float cosFwd = dot(-V, L);
                float hgFwd = min(HenyeyGreenstein(cosFwd, clamp((float)_AnisotropyG, 0.0, 0.92)), 2.25);
                float thinRingBoost = lerp(1.15, 0.42, opticalDepth);
                float forwardScatter = hgFwd * (float)_BacklitScatter * thinRingBoost * lerp(1.0, 0.65, sameSide) * 0.38;

                // Seeliger opposition surge when sun is behind the camera
                float cosBack = saturate(dot(V, L));
                float opp2 = cosBack * cosBack;
                float opp4 = opp2 * opp2;
                float opp8 = opp4 * opp4;
                float opposition = opp8 * (float)_OppositionSurge * sameSide;

                // Subtle tumbling ice crystal glint when flying close to the rings
                float2 crystalGrid = float2(uRadial * 620.0, azAngle * 420.0);
                float2 cellId = floor(crystalGrid);
                float crystalRnd = PD_RingHash21(cellId);
                float glintPhase = sin(_Time.y * (1.8 + crystalRnd * 4.5) + crystalRnd * 42.0) * 0.5 + 0.5;
                float glintMask = step(0.965, crystalRnd) * glintPhase * glintPhase;
                float3 faceN = dot(ringN, V) >= 0.0 ? ringN : -ringN;
                float viewGlint = saturate(pow(max(dot(reflect(-L, faceN), V), 0.0001), 14.0) * 0.65 + 0.35);
                float glint = glintMask * viewGlint * (float)_GlintStrength * (0.45 + 0.55 * sameSide) * smoothstep(0.15, 0.55, opticalDepth);

                half3 ringAlbedo = texCol.rgb * _BaseColor.rgb * (half)(0.85 + 0.25 * microRinglets);
                half3 sunTint = half3(1.0h, 0.97h, 0.91h);
                half3 eclipseTint = half3(1.0h, 0.52h, 0.22h);
                half3 ambientCol = half3(0.24h, 0.34h, 0.56h) * _AmbientSpace;

                half3 directLit = ringAlbedo * sunTint * (half)(sunIncidence * sideFactor * (1.0 + opposition) * shadowFactor);
                half3 backlitCol = lerp(ringAlbedo, sunTint, 0.55h) * (half)(forwardScatter * shadowFactor);
                half3 glintCol = half3(1.0h, 0.99h, 0.96h) * (half)(glint * shadowFactor);
                half3 refractionGlow = ringAlbedo * eclipseTint * (half)eclipseRim;

                half3 finalRgb = ringAlbedo * ambientCol + directLit + backlitCol + glintCol + refractionGlow;
                half finalAlpha = saturate((half)(texCol.a * (float)_BaseColor.a * edgeFade * azRipple * lerp(0.88, 1.06, microRinglets - 0.5)));
                // Backlit Mie scatter makes translucent wispy particles slightly more luminous
                finalAlpha = saturate(finalAlpha + (half)(forwardScatter * texCol.a * edgeFade * 0.16 * shadowFactor));

                if (_FogStrength > 0.001h)
                {
                    half3 fogged = MixFog(finalRgb, IN.fogFactor);
                    finalRgb = lerp(finalRgb, fogged, _FogStrength);
                }

                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
