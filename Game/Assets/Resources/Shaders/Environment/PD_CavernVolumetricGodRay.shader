Shader "PlanetDiscover/Environment/CavernVolumetricGodRay"
{
    Properties
    {
        [HDR] _Color ("Primary Beam Color (HDR)", Color) = (0.72, 1.00, 0.78, 1.0)
        [HDR] _SecondaryColor ("Core Streak Color (HDR)", Color) = (1.00, 0.96, 0.76, 1.0)
        _Intensity ("Intensity", Range(0.0, 4.0)) = 0.85
        _StreakCount ("Parallel Sub-Beam Count", Range(1.0, 8.0)) = 3.2
        _StreakContrast ("Sub-Beam Crispness", Range(0.0, 1.0)) = 0.58
        _EdgePower ("Volumetric Edge Softness", Range(0.6, 5.0)) = 1.85
        _ScrollSpeed ("Dust Flow Speed", Float) = 0.18
        _DustAmount ("Volumetric Dust Strength", Range(0.0, 1.0)) = 0.62
        _SoftDepth ("Depth Soft Intersection (m)", Range(0.2, 12.0)) = 3.2
        _NearFade ("Near Camera Fade (m)", Range(1.0, 20.0)) = 5.5
        _FarFade ("Far Distance Fade (m)", Range(40.0, 420.0)) = 220.0
        _PhaseOffset ("Animation Seed", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+25"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "CavernGodRayForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4  _Color;
                half4  _SecondaryColor;
                float  _Intensity;
                float  _StreakCount;
                float  _StreakContrast;
                float  _EdgePower;
                float  _ScrollSpeed;
                float  _DustAmount;
                float  _SoftDepth;
                float  _NearFade;
                float  _FarFade;
                float  _PhaseOffset;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float4 screenPos  : TEXCOORD3;
                half4  color      : COLOR;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.345);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm2(float2 p)
            {
                float v = 0.0;
                float a = 0.55;
                v += a * ValueNoise(p);
                p = p * 2.13 + float2(13.7, 7.3);
                a *= 0.5;
                v += a * ValueNoise(p);
                p = p * 2.07 + float2(5.1, 19.2);
                a *= 0.5;
                v += a * ValueNoise(p);
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y + _PhaseOffset;

                // uv.x: 0..1 across beam width; uv.y: 0 = cavern floor, 1 = ceiling fissure
                float uCenter = 1.0 - abs(IN.uv.x * 2.0 - 1.0);
                float widthEnvelope = pow(saturate(uCenter), 1.65);

                // Parallel distinct light shafts (like diagonal sunbeams piercing a cave opening)
                float streakWave = 0.5 + 0.5 * sin(IN.uv.x * _StreakCount * 6.2831853 + _PhaseOffset * 1.7 + sin(t * 0.25) * 0.35);
                float streakDetail = ValueNoise(float2(IN.uv.x * (_StreakCount * 2.6) + _PhaseOffset, IN.uv.y * 0.9 - t * 0.06));
                float streaks = lerp(1.0, saturate(pow(streakWave, 1.45) * 0.72 + streakDetail * 0.45), _StreakContrast);

                // Soft vertical fade: brightest through mid-upper air, feathered gently into floor & ceiling
                float verticalFade = smoothstep(0.0, 0.26, IN.uv.y) * smoothstep(1.0, 0.76, IN.uv.y);

                // Scrolling atmospheric dust wisps moving downward along the light shaft
                float2 dustUv = float2(IN.uv.x * 4.5 + _PhaseOffset * 0.3, IN.uv.y * 2.8 + t * _ScrollSpeed);
                float dustNoise = Fbm2(dustUv);
                float dustMod = lerp(1.0, 0.48 + dustNoise * 0.92, _DustAmount);

                // View-angle Fresnel softness so crossed planes blend invisibly from any angle (top-down or 3rd person)
                float3 viewDir = GetWorldSpaceNormalizeViewDir(IN.posWS);
                float ndotv = abs(dot(normalize(IN.normalWS), viewDir));
                float angleFade = pow(saturate(ndotv), _EdgePower);

                // Subtle living breathing shimmer
                float shimmer = 0.88 + 0.12 * sin(t * 0.75 + IN.uv.x * 3.1);

                // Depth-buffer soft ground & rock intersection (gracefully bypassed if depth buffer unavailable)
                float2 screenUv = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);
                float rawDepth = SampleSceneDepth(screenUv);
                float softGround = 1.0;
                if (rawDepth > 0.0001 && rawDepth < 0.9999)
                {
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float fragEye = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                    softGround = saturate((sceneEye - fragEye) / max(0.1, _SoftDepth));
                }

                float camDist = length(IN.posWS - _WorldSpaceCameraPos);
                float distFade = saturate((camDist - 0.8) / max(0.5, _NearFade)) * (1.0 - saturate(camDist / max(10.0, _FarFade)));

                float beamMask = widthEnvelope * streaks * verticalFade * dustMod * angleFade * softGround * distFade * shimmer;
                float coreWeight = saturate(widthEnvelope * streaks * 1.15);
                half3 finalCol = lerp(_Color.rgb, _SecondaryColor.rgb, coreWeight * 0.65);

                half3 hdrOut = finalCol * (beamMask * _Intensity) * IN.color.rgb * IN.color.a;
                return half4(hdrOut, 0.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
