Shader "PlanetDiscover/VFX/HangarTacticalLiveScreen"
{
    Properties
    {
        _BaseMap ("Live Screen Canvas", 2D) = "black" {}
        [HDR] _TintColor ("Screen Accent Tint HDR", Color) = (0.35, 0.94, 1.0, 1.0)
        [HDR] _GlassSheenColor ("Glass Reflection Color", Color) = (0.55, 0.92, 1.0, 1.0)
        _EmissionBoost ("HDR Emission Boost", Range(0.5, 4.0)) = 1.65
        _ScanlineDensity ("OLED Scanline Rows", Float) = 180.0
        _ScanlineStrength ("OLED Scanline Contrast", Range(0.0, 0.5)) = 0.14
        _ScanSpeed ("Refresh Sweep Speed", Range(0.05, 1.5)) = 0.28
        _PhaseOffset ("Monitor Phase Seed", Float) = 0.0
        _GlassFresnel ("Glass Fresnel Sheen", Range(0.0, 1.5)) = 0.34
        _VignetteStrength ("Corner Glass Vignette", Range(0.0, 1.0)) = 0.36
        _GlitchIntensity ("Micro Sync Shimmer", Range(0.0, 1.0)) = 0.25
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+5"
        }

        Pass
        {
            Name "HangarTacticalLiveScreenForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _TintColor;
                half4  _GlassSheenColor;
                float  _EmissionBoost;
                float  _ScanlineDensity;
                float  _ScanlineStrength;
                float  _ScanSpeed;
                float  _PhaseOffset;
                float  _GlassFresnel;
                float  _VignetteStrength;
                float  _GlitchIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 posWS       : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
            };

            inline float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.posWS = posInputs.positionWS;
                OUT.normalWS = normalize(normInputs.normalWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float2 uv = IN.uv;

                // Subtle periodic micro-sync shimmer (60ms pulse every ~7.5s, unique per monitor)
                float glitchCycle = frac((t + _PhaseOffset * 2.17) * 0.13);
                float glitchGate = step(0.991, glitchCycle) * _GlitchIntensity;
                float bandNoise = Hash11(floor(uv.y * 28.0) + floor(t * 24.0) + _PhaseOffset * 13.0);
                float xJitter = (bandNoise - 0.5) * 0.012 * glitchGate * step(0.72, bandNoise);
                float2 sampleUv = saturate(uv + float2(xJitter, 0.0));

                // Live crisp display buffer with subtle sub-pixel RGB separation on micro-glitches
                half3 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, sampleUv).rgb;
                if (glitchGate > 0.001)
                {
                    half rShift = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, saturate(sampleUv + float2(0.003, 0.0))).r;
                    half bShift = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, saturate(sampleUv - float2(0.003, 0.0))).b;
                    baseCol.r = lerp(baseCol.r, rShift, 0.55);
                    baseCol.b = lerp(baseCol.b, bShift, 0.55);
                }

                // Crisp OLED horizontal micro-scanlines
                float scanWave = 0.5 + 0.5 * sin(uv.y * _ScanlineDensity * 6.2831853 + t * 2.0);
                float scanMul = 1.0 - _ScanlineStrength * (1.0 - scanWave);

                // Smooth sweeping vertical refresh beam (top -> bottom)
                float sweepY = frac(1.0 - (t * _ScanSpeed + _PhaseOffset * 0.37));
                float dSweep = uv.y - sweepY;
                float sweepTrail = saturate(1.0 - abs(dSweep) / 0.085) * step(0.0, dSweep);
                float sweepLead = exp(-abs(dSweep) * 140.0);
                half3 sweepGlow = _TintColor.rgb * (sweepTrail * 0.11 + sweepLead * 0.28);

                // Hardened tactical glass Fresnel + subtle diagonal reflection sheen
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.posWS));
                float ndotv = saturate(dot(normalize(IN.normalWS), viewDirWS));
                float fresnel = pow(1.0 - ndotv, 3.2) * _GlassFresnel;
                float diagRefl = smoothstep(0.42, 0.50, uv.x * 0.65 + uv.y * 0.35 + (1.0 - ndotv) * 0.22)
                               * (1.0 - smoothstep(0.50, 0.62, uv.x * 0.65 + uv.y * 0.35 + (1.0 - ndotv) * 0.22));
                half3 glassSheen = _GlassSheenColor.rgb * (fresnel * 0.48 + diagRefl * 0.10);

                // Inner bezel glass vignette + thin luminous inner rim
                float2 edge = min(uv, 1.0 - uv);
                float edgeMin = min(edge.x, edge.y);
                float innerRim = saturate(1.0 - edgeMin / 0.012);
                float2 centered = (uv - 0.5) * 2.0;
                float vig = 1.0 - saturate(dot(centered, centered) * 0.32) * _VignetteStrength;

                // Subtle organic electronic breath (~2% hum)
                float hum = 0.985 + 0.015 * sin(t * 11.3 + _PhaseOffset * 5.1);

                // Selective HDR emission boost so bright telemetry pops with URP Bloom while keeping dark glass rich
                float luma = dot(baseCol, half3(0.2126, 0.7152, 0.0722));
                float hdrLift = lerp(0.95, _EmissionBoost, smoothstep(0.08, 0.55, luma));

                half3 finalRgb = baseCol * hdrLift * scanMul * vig * hum
                               + sweepGlow
                               + glassSheen
                               + _TintColor.rgb * innerRim * 0.26;

                return half4(finalRgb, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex DepthOnlyVert
            #pragma fragment DepthOnlyFrag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DepthAttributes { float4 positionOS : POSITION; };
            struct DepthVaryings   { float4 positionHCS : SV_POSITION; };

            DepthVaryings DepthOnlyVert(DepthAttributes IN)
            {
                DepthVaryings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthOnlyFrag(DepthVaryings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }

    FallBack Off
}
