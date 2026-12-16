Shader "PlanetDiscover/Environment/PlanetCloudLayer"
{
    Properties
    {
        _CloudMap ("Cloud Layer (A = coverage)", 2D) = "black" {}
        _CloudTint ("Cloud Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _Opacity ("Cloud Opacity", Range(0.0, 1.0)) = 0.92
        _Speed ("Cloud Scroll Speed", Range(-0.2, 0.2)) = 0.006
        _SunWorldPos ("Sun World Position (XYZ)", Vector) = (0.0, 0.0, 0.0, 1.0)
        _Ambient ("Night Ambient", Range(0.0, 1.0)) = 0.16
        _PlanetCenter ("Planet Center (World)", Vector) = (0.0, 0.0, 0.0, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+4"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PD_PlanetCloudLayer_Forward"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudMap); SAMPLER(sampler_CloudMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _CloudTint;
                half _Opacity;
                half _Speed;
                float4 _SunWorldPos;
                half _Ambient;
                float4 _PlanetCenter;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float3 posOS : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posOS = IN.positionOS.xyz;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // UV equiretangular esférico em espaço de objeto (Y para cima): sem depender das UVs da malha.
                float3 d = normalize(IN.posOS + float3(1e-5, 0.0, 0.0));
                float u = atan2(d.z, d.x) * (1.0 / 6.28318530718) + 0.5;
                float v = asin(clamp(d.y, -1.0, 1.0)) * (1.0 / 3.14159265359) + 0.5;
                float2 uv = float2(frac(u + _Time.y * _Speed), v);
                half4 c = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, uv);

                // Cobertura: alfa da textura com contraste suave (bordas de nuvem macias, céu limpo entre elas)
                half cov = smoothstep(0.34h, 0.86h, c.a);

                float3 N = normalize(TransformObjectToWorldNormal(normalize(IN.posOS + float3(1e-5, 0.0, 0.0))));
                float3 V = GetWorldSpaceNormalizeViewDir(IN.posWS);
                float3 toSun = _SunWorldPos.xyz - IN.posWS;
                float3 L = dot(toSun, toSun) > 0.001 ? normalize(toSun) : normalize(float3(0.75, 0.42, 0.52));

                // Nuvens somem suavemente no limbo (evita casca leitosa na silhueta, onde fica o halo atmosférico)
                half ndv = saturate(dot(N, V));
                half limb = smoothstep(0.02h, 0.32h, ndv);

                half day = smoothstep(-0.18h, 0.22h, dot(N, L));
                half3 lit = _CloudTint.rgb * lerp(half3(0.55h, 0.62h, 0.78h) * _Ambient * 2.2h, half3(1.0h, 0.99h, 0.97h), day);
                // leve sombreado de volume: nuvens densas um pouco mais claras no topo
                lit *= lerp(0.86h, 1.04h, c.a);

                half alpha = saturate(cov * _Opacity * limb);
                return half4(lit, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
