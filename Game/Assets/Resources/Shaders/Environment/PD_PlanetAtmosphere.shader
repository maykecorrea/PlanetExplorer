Shader "PlanetDiscover/Environment/PlanetAtmosphere"
{
    Properties
    {
        [HDR] _AtmosphereColor ("Atmosphere Halo Color", Color) = (0.32, 0.72, 1.0, 1.0)
        _BaseColor ("Optional Soft Tint", Color) = (1.0, 1.0, 1.0, 1.0)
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
                half4 _BaseColor;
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

                half ndv = saturate((half)dot(N, V));
                // Dual-zone limb feathering: silky zero fade at silhouette edge with no hard ring knee.
                half limbOuter = smoothstep(0.0h, 0.30h, ndv);
                half limbSoft = smoothstep(0.0h, 0.52h, ndv);
                half fresnel = pow(max(1.0h - ndv, 0.0001h), max(_FresnelPower, 1.0h));
                half rim = fresnel * limbOuter * lerp(0.55h, 1.0h, limbSoft) * 1.45h;

                half sunDot = (half)dot(N, L);
                half sunSide = lerp(0.18h, 1.0h, smoothstep(-0.45h, 0.65h, sunDot));
                // White default stays neutral; low _BaseColor.a won't erase halo alpha.
                half3 haloTint = _AtmosphereColor.rgb * lerp(half3(1.0h, 1.0h, 1.0h), _BaseColor.rgb, saturate(_BaseColor.a) * 0.5h);
                half alpha = saturate(rim * sunSide * _Intensity * _AtmosphereColor.a);
                return half4(haloTint * _Intensity, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
