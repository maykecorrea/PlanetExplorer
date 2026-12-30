Shader "PlanetDiscover/Environment/RealisticSunCorona"
{
    Properties
    {
        _NoiseTex ("Solar Corona Turbulence", 2D) = "white" {}
        [HDR] _InnerColor ("Inner Chromosphere Gold HDR", Color) = (2.85, 1.48, 0.24, 1.0)
        [HDR] _OuterColor ("Outer Solar Corona Fire HDR", Color) = (1.95, 0.42, 0.05, 1.0)
        _Tiling ("Corona Noise Tiling", Float) = 2.2
        _FlowSpeed ("Coronal Streamer Speed", Float) = 0.085
        _EdgeFalloff ("Outer Soft Edge Power", Range(1.5, 7.0)) = 3.6
        _RimPeak ("Limb Glow Concentration", Range(0.5, 4.0)) = 1.65
        _Intensity ("Corona Intensity", Range(0.0, 3.0)) = 1.15
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 0.85
        _InnerRadiusRatio ("Photosphere Ratio (0=Auto)", Range(0.0, 0.98)) = 0.0
        _StreamerStrength ("Radial Helmet Streamer Strength", Range(0.0, 2.5)) = 1.25
        _ProminenceStrength ("Magnetic Prominence Rim Glow", Range(0.0, 2.5)) = 1.05
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PD_RealisticSunCorona"
            Blend SrcAlpha One
            Cull Front
            ZWrite Off
            ZTest LEqual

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
            };

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _InnerColor;
                half4 _OuterColor;
                float _Tiling;
                float _FlowSpeed;
                half _EdgeFalloff;
                half _RimPeak;
                half _Intensity;
                half _Alpha;
                half _InnerRadiusRatio;
                half _StreamerStrength;
                half _ProminenceStrength;
            CBUFFER_END

            float PD_CoronaHash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float PD_CoronaNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = PD_CoronaHash31(i + float3(0.0, 0.0, 0.0));
                float n100 = PD_CoronaHash31(i + float3(1.0, 0.0, 0.0));
                float n010 = PD_CoronaHash31(i + float3(0.0, 1.0, 0.0));
                float n110 = PD_CoronaHash31(i + float3(1.0, 1.0, 0.0));
                float n001 = PD_CoronaHash31(i + float3(0.0, 0.0, 1.0));
                float n101 = PD_CoronaHash31(i + float3(1.0, 0.0, 1.0));
                float n011 = PD_CoronaHash31(i + float3(0.0, 1.0, 1.0));
                float n111 = PD_CoronaHash31(i + float3(1.0, 1.0, 1.0));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            float PD_CoronaFbm3(float3 p)
            {
                float v = PD_CoronaNoise3D(p) * 0.56;
                v += PD_CoronaNoise3D(p * 2.13 + float3(11.3, 5.7, 23.1)) * 0.30;
                v += PD_CoronaNoise3D(p * 4.37 + float3(29.7, 17.9, 7.3)) * 0.14;
                return v;
            }

            half SampleTriplanarR(float3 p, float3 w, float2 drift)
            {
                half cx = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.yz + drift).r;
                half cy = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.xz + drift * float2(-0.8, 0.9)).r;
                half cz = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.xy + drift * float2(0.9, -0.75)).r;
                return cx * (half)w.x + cy * (half)w.y + cz * (half)w.z;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float3 nOS = normalize(IN.normalOS);
                float t = _Time.y;

                // Subtle coronal plasma breathing (zero hard sphere outline)
                float wave = sin(posOS.x * 6.0 + t * 1.35) * cos(posOS.y * 5.5 - t * 1.15) * 0.012;
                posOS += nOS * wave;

                float3 posWS = TransformObjectToWorld(posOS);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.posOS = posOS;
                OUT.normalOS = nOS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Back-face volumetric ray-shell (Cull Front): opaque sun disk naturally occludes center!
                float3 camOS = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 rayVec = IN.posOS - camOS;
                float rayLen = length(rayVec);
                if (rayLen < 1e-4)
                    return half4(0.0h, 0.0h, 0.0h, 0.0h);
                float3 rdOS = rayVec / rayLen;

                const float rOuter = 0.5;
                float innerRatio = _InnerRadiusRatio > 0.01 ? clamp((float)_InnerRadiusRatio, 0.35, 0.98) : 0.72;
                float rInner = rOuter * innerRatio;

                // Closest approach of camera ray to sun center in object space (radial eclipse corona profile!)
                float tClosest = max(0.0, dot(-camOS, rdOS));
                float3 pClosest = camOS + rdOS * tClosest;
                float rClosest = length(pClosest);
                if (rClosest >= rOuter)
                    return half4(0.0h, 0.0h, 0.0h, 0.0h);

                float uCorona = saturate((rClosest - rInner) / max(rOuter - rInner, 0.005));
                float invU = 1.0 - uCorona;
                float outerZero = smoothstep(0.0, 0.24, invU);
                float falloffScale = _InnerRadiusRatio > 0.01 ? 0.68 : 0.44;
                float radialFalloff = pow(max(invU, 0.0001), max((float)_EdgeFalloff * falloffScale, 1.0)) * outerZero;

                // Radial streamer axis radiating straight outward from sun center around the limb
                float3 radDir = rClosest > 1e-4 ? (pClosest / rClosest) : normalize(IN.normalOS);
                float t = _Time.y;
                float speed = _FlowSpeed;

                // Solar differential latitude rotation (equator sweeps faster than poles)
                float sinLat = radDir.y;
                float diffRot = t * speed * (1.25 - 0.35 * sinLat * sinLat);
                float ca = cos(diffRot);
                float sa = sin(diffRot);
                float3 rotDir = float3(
                    radDir.x * ca - radDir.z * sa,
                    radDir.y,
                    radDir.x * sa + radDir.z * ca);

                // Multi-octave procedural 3D radial helmet streamers + polar plume wisps
                float tile = max(_Tiling, 0.25);
                float3 streamCoordA = rotDir * (tile * 2.15) - radDir * (t * speed * 1.8 + uCorona * 1.35);
                float3 streamCoordB = rotDir * (tile * 4.45) - radDir * (t * speed * 2.7 + uCorona * 2.10);
                float fbmA = PD_CoronaFbm3(streamCoordA);
                float fbmB = PD_CoronaFbm3(streamCoordB);

                // Crisp ridged streamer rays stretched radially outward
                float rayRidgeA = 1.0 - abs(fbmA * 2.0 - 1.0);
                float rayRidgeB = 1.0 - abs(fbmB * 2.0 - 1.0);
                float rayRays = pow(max(rayRidgeA * 0.65 + rayRidgeB * 0.35, 0.0001), 1.65);

                // Equatorial helmet streamers stretch farther than fine polar plumes
                float eqBias = lerp(0.55, 1.18, 1.0 - abs(radDir.y) * 0.72);
                float polarPlumes = smoothstep(0.58, 0.96, abs(radDir.y)) * (0.5 + 0.5 * sin(atan2(radDir.z, radDir.x) * 26.0 + t * 0.4));

                // Blend optional _NoiseTex triplanar turbulence cleanly (works seamlessly even on plain white default!)
                float3 triW = pow(abs(rotDir), 4.0);
                triW /= max(triW.x + triW.y + triW.z, 0.0001);
                half texTurb = SampleTriplanarR(rotDir * tile, triW, float2(t * speed, -t * speed * 0.65));

                float streamers = saturate(lerp(0.65, rayRays * eqBias * 1.45 + polarPlumes * 0.32, saturate((float)_StreamerStrength * 0.65)));
                streamers = saturate(streamers * lerp(0.72, 1.18, (float)texTurb));

                // Animated magnetic prominence flare knots hugging the inner chromosphere limb
                float promMask = exp(-uCorona * (4.5 + (float)_RimPeak * 1.8));
                float promArc = pow(max(PD_CoronaFbm3(rotDir * 6.8 + float3(0.0, t * 0.25, -t * 0.18)), 0.0001), 2.2);
                float promGlow = promMask * (0.45 + 1.85 * promArc) * (float)_ProminenceStrength;

                float pulse = 0.90 + 0.10 * sin(t * 1.9 + fbmA * 6.2);
                float heatMix = saturate(pow(max(invU, 0.0001), 1.15) * 1.25 + streamers * 0.28 + promGlow * 0.45);
                half3 coronaRgb = lerp(_OuterColor.rgb, _InnerColor.rgb, (half)heatMix);
                coronaRgb *= (half)((0.58 + 0.92 * streamers + promGlow * 0.62) * pulse) * _Intensity;

                // Strictly linear _Alpha (no quadratic blow-out; preserves transparent RT alpha for StarMap 3D Sun!)
                float shellAlpha = radialFalloff * (0.38 + 0.82 * streamers + promGlow * 0.35);
                half alpha = saturate((half)shellAlpha * _Alpha);
                return half4(coronaRgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
