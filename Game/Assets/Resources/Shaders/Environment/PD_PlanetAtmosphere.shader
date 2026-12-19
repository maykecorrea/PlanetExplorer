Shader "PlanetDiscover/Environment/PlanetAtmosphere"
{
    Properties
    {
        [HDR] _AtmosphereColor ("Atmosphere Halo Color", Color) = (0.32, 0.72, 1.0, 1.0)
        _FresnelPower ("Halo Falloff Power", Range(1.5, 8.0)) = 4.0
        _Intensity ("Halo Intensity", Range(0.0, 3.0)) = 1.1
        _SunWorldPos ("Sun World Position (XYZ)", Vector) = (0.0, 0.0, 0.0, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PD_PlanetAtmosphere_Halo"
            Blend SrcAlpha One
            Cull Back
            ZWrite Off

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
                float3 posWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _AtmosphereColor;
                half _FresnelPower;
                half _Intensity;
                float4 _SunWorldPos;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.posWS = posWS;
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);
                float3 toSun = _SunWorldPos.xyz - IN.posWS;
                float3 L = dot(toSun, toSun) > 0.001 ? normalize(toSun) : normalize(float3(0.75, 0.42, 0.52));

                half ndv = saturate(dot(N, V));
                // Peaks softly near limb and fades cleanly at the extreme silhouette edge
                half rim = pow(max(1.0h - ndv, 0.0001h), _FresnelPower) * smoothstep(0.0h, 0.24h, ndv);
                half sunSide = saturate(dot(N, L) * 0.72h + 0.36h);
                half alpha = saturate(rim * sunSide * _Intensity * _AtmosphereColor.a);
                return half4(_AtmosphereColor.rgb * _Intensity, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
