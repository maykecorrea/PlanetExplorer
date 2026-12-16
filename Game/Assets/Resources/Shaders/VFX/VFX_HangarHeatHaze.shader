Shader "PlanetDiscover/VFX/HangarHeatHaze"
{
    Properties
    {
        [Normal] _DistortionNormal ("Heat Shimmer Normal Map", 2D) = "bump" {}
        _DistortionStrength ("Screen Refraction Strength", Range(0.0, 0.04)) = 0.011
        _ScrollSpeed ("Upward Convection Speed", Float) = 0.85
        _Tiling ("Wave Tiling (x, y)", Vector) = (2.4, 1.8, 0, 0)
        [HDR] _ShimmerTint ("Warm Thermal Mirage Tint", Color) = (1.35, 0.52, 0.14, 0.12)
        _EdgeFadePower ("Cylinder Edge Fade Power", Range(0.5, 4.0)) = 1.55
        _Alpha ("Global Shimmer Visibility", Range(0.0, 1.0)) = 0.72
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+45"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HangarHeatHazeForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_DistortionNormal);
            SAMPLER(sampler_DistortionNormal);

            CBUFFER_START(UnityPerMaterial)
                float4 _DistortionNormal_ST;
                float  _DistortionStrength;
                float  _ScrollSpeed;
                float4 _Tiling;
                half4  _ShimmerTint;
                float  _EdgeFadePower;
                float  _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
                float4 screenPos  : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float2 uv1 = IN.uv * _Tiling.xy + float2(sin(t * 0.65) * 0.06, -t * _ScrollSpeed);
                float2 uv2 = IN.uv * (_Tiling.xy * 1.65) + float2(-cos(t * 0.82) * 0.05, -t * (_ScrollSpeed * 1.38) + 0.37);

                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_DistortionNormal, sampler_DistortionNormal, uv1));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_DistortionNormal, sampler_DistortionNormal, uv2));
                half2 wave = (n1.xy + n2.xy) * 0.5h;

                // Softly fade top, bottom, and grazing cylinder silhouette so the shimmer veil has zero visible seam
                float vertFade = smoothstep(0.0, 0.22, IN.uv.y) * (1.0 - smoothstep(0.72, 1.0, IN.uv.y));
                half ndv = saturate((half)abs(dot(normalize(IN.normalWS), normalize(IN.viewDirWS))));
                half silFade = pow(max(ndv, 0.0001h), (half)_EdgeFadePower);
                half mask = (half)vertFade * silFade * (half)_Alpha;
                if (mask <= 0.004h) discard;

                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float2 refractedUV = saturate(screenUV + float2(wave.x, wave.y) * (_DistortionStrength * (float)mask));

                half3 warpedScene = SampleSceneColor(refractedUV);
                half sceneLuma = saturate(dot(warpedScene, half3(0.33h, 0.33h, 0.33h)) * 12.0h);

                // Subtle warm convective glow fallback if URP Opaque Texture is unavailable
                half shimmerWave = saturate(length(wave) * 1.6h);
                half3 warmMirage = _ShimmerTint.rgb * (0.28h + 0.72h * shimmerWave);
                half3 finalRgb = lerp(warmMirage, warpedScene + warmMirage * _ShimmerTint.a, sceneLuma);
                half finalAlpha = lerp(mask * _ShimmerTint.a * shimmerWave * 0.55h, mask * 0.85h, sceneLuma);
                return half4(finalRgb, saturate(finalAlpha));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
