Shader "PlanetDiscover/VFX/MagneticSpacetimeDistortion"
{
    Properties
    {
        [HDR] _MetricTint ("Spacetime Metric Shimmer HDR", Color) = (0.36, 0.92, 1.45, 1.0)
        _DistortionStrength ("Spacetime Refraction Strength", Range(0.0, 0.08)) = 0.015
        _ChromaticSplit ("Chromatic Lensing Dispersion", Range(0.0, 0.45)) = 0.14
        _WaveFreq ("Metric Ripple Frequency", Float) = 7.5
        _WaveSpeed ("Metric Ripple Speed", Float) = 1.35
        _RimPower ("Lensing Band Sharpness", Range(1.0, 6.0)) = 2.35
        _ShimmerAlpha ("Subtle Metric Sheen", Range(0.0, 0.65)) = 0.14
        _GlobalWeight ("Global Distortion Weight (0..1)", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+36"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "MagneticSpacetimeDistortionForward"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float4 screenPos   : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 viewDirWS   : TEXCOORD2;
                float3 posOS       : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _MetricTint;
                float _DistortionStrength;
                float _ChromaticSplit;
                float _WaveFreq;
                float _WaveSpeed;
                float _RimPower;
                float _ShimmerAlpha;
                float _GlobalWeight;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.viewDirWS = normalize(GetWorldSpaceViewDir(posWS));
                OUT.posOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);
                float ndv = saturate(dot(N, V));

                // Envelope em sino macio: máximo de refração apenas na coroa externa e 0 exato na silhueta (zero anel duro!)
                float outerFeather = smoothstep(0.02, 0.44, ndv);
                outerFeather *= outerFeather;
                float rimCurve = pow(max(1.0 - ndv, 0.0001), max(_RimPower, 2.8));
                float lensMask = saturate(rimCurve * outerFeather * 1.95) * _GlobalWeight;

                // Ondulações sutis da métrica do espaço-tempo acompanhando linhas dipolares magnéticas
                float3 dirOS = normalize(IN.posOS + float3(0.0, 0.0001, 0.0));
                float t = _Time.y * _WaveSpeed;
                float rippleA = sin(dirOS.y * _WaveFreq * 3.14159 - t * 2.4 + atan2(dirOS.x, dirOS.z) * 3.0);
                float rippleB = cos(dirOS.x * _WaveFreq * 2.1 + dirOS.z * _WaveFreq * 2.1 + t * 1.7);
                float harmonic = 0.68 + 0.32 * (rippleA * 0.65 + rippleB * 0.35);

                // Direção tangencial da curvatura gravitacional-magnética em view-space
                float3 normalVS = normalize(mul((float3x3)UNITY_MATRIX_V, N) + float3(0.0, 0.0, 0.0001));
                float2 refractDir = normalVS.xy;
                float2 swirl = float2(-refractDir.y, refractDir.x) * (0.28 * rippleA);
                float2 baseOffset = (refractDir + swirl) * (_DistortionStrength * lensMask * harmonic);

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 0.0001);

                // Refração real com micro-dispersão cromática (lenteamento sutil de espaço-tempo)
                float2 uvR = clamp(screenUV + baseOffset * (1.0 + _ChromaticSplit), float2(0.002, 0.002), float2(0.998, 0.998));
                float2 uvG = clamp(screenUV + baseOffset,                           float2(0.002, 0.002), float2(0.998, 0.998));
                float2 uvB = clamp(screenUV + baseOffset * (1.0 - _ChromaticSplit), float2(0.002, 0.002), float2(0.998, 0.998));

                half3 refracted;
                refracted.r = SampleSceneColor(uvR).r;
                refracted.g = SampleSceneColor(uvG).g;
                refracted.b = SampleSceneColor(uvB).b;

                // Sutil brilho iridescente da curvatura métrica para leitura mesmo sobre o vácuo escuro
                float shimmerBand = saturate(lensMask * (0.55 + 0.45 * abs(rippleA)));
                half3 finalRgb = refracted + _MetricTint.rgb * (half)(shimmerBand * _ShimmerAlpha);

                // Alpha suave e contido para fundir a lente sem apagar VFX transparentes
                half outAlpha = saturate((half)(lensMask * 0.52 + shimmerBand * _ShimmerAlpha * 0.60));
                return half4(finalRgb, outAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
