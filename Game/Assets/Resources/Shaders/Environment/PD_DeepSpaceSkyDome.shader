Shader "PlanetDiscover/Environment/DeepSpaceSkyDome"
{
    Properties
    {
        _BaseMap ("Space Panorama (RGB)", 2D) = "black" {}
        _Tint ("Nebula Tint", Color) = (0.72, 0.80, 1.0, 1.0)
        _Exposure ("Exposure", Range(0.2, 2.5)) = 1.15
        _StarIntensity ("Procedural Star Boost", Range(0.0, 3.0)) = 1.4
    }

    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
        Cull Front
        ZWrite Off

        Pass
        {
            Name "DeepSpaceSkyDome"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Exposure;
                half _StarIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirOS : TEXCOORD0;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirOS = IN.positionOS.xyz;
                return OUT;
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dirOS);
                float u = atan2(d.z, d.x) * (1.0 / 6.2831853) + 0.5;
                float v = asin(clamp(d.y, -1.0, 1.0)) * (1.0 / 3.1415926) + 0.5;

                half3 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(u, v)).rgb;

                // Profundidade cósmica base + faixa sutil de nebulosa caso a textura seja escura
                half3 deepBase = half3(0.006, 0.010, 0.024);
                half band = exp(-abs(d.y * 2.4 + sin(d.x * 3.0 + d.z * 2.0) * 0.35) * 3.2);
                half3 nebula = lerp(half3(0.02, 0.04, 0.10), half3(0.09, 0.04, 0.16), saturate(d.x * 0.5 + 0.5)) * band * 0.75;

                // Estrelas finas procedurais em alta resolução 360° (nunca somem nem pixelam)
                float3 cell = floor(d * 210.0);
                float h = Hash31(cell);
                half star = smoothstep(0.9945, 0.9998, h) * _StarIntensity;
                half3 starTint = lerp(half3(0.75, 0.88, 1.0), half3(1.0, 0.90, 0.72), frac(h * 71.3));

                half3 col = max(deepBase, texCol * _Tint.rgb * _Exposure) + nebula + starTint * star;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
