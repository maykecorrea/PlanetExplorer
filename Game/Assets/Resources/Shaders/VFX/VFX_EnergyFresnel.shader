Shader "PlanetDiscover/VFX/EnergyFresnel"
{
    Properties
    {
        _NoiseTex ("Energy Caustics / Voronoi", 2D) = "white" {}
        [HDR] _Color ("Main Energy Color", Color) = (0.28, 0.85, 1.0, 1.0)
        [HDR] _RimColor ("Fresnel Rim HDR Color", Color) = (2.2, 2.6, 3.0, 1.0)
        _FresnelPower ("Fresnel Sharpness", Range(0.5, 6.0)) = 2.4
        _EmissionPower ("Emission Power", Range(0.5, 8.0)) = 2.4
        _ScrollSpeed ("Dual Scroll (Layer1XY, Layer2ZW)", Vector) = (0.22, 0.35, -0.18, 0.28)
        _Tiling ("Noise Tiling", Vector) = (2.5, 2.5, 0.0, 0.0)
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 0.85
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
            Name "VFX_EnergyFresnel"
            Blend SrcAlpha One
            Cull Off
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
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float2 uv1 : TEXCOORD2;
                float2 uv2 : TEXCOORD3;
                half4 color : COLOR;
            };

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _Color;
                half4 _RimColor;
                half _FresnelPower;
                half _EmissionPower;
                float4 _ScrollSpeed;
                float4 _Tiling;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float t = _Time.y;
                float2 baseUv = IN.uv * _Tiling.xy;
                OUT.uv1 = baseUv + _ScrollSpeed.xy * t;
                OUT.uv2 = baseUv * 1.45 + _ScrollSpeed.zw * t;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half fresnel = pow(saturate(1.0h - abs(dot(n, v))), _FresnelPower);

                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv2).r;
                half energyPattern = saturate(n1 * 0.65h + n2 * 0.55h);

                half mask = saturate(fresnel * 0.85h + energyPattern * (0.28h + 0.72h * fresnel));
                half3 rgb = lerp(_Color.rgb, _RimColor.rgb, fresnel) * (0.55h + 0.75h * energyPattern) * _EmissionPower * IN.color.rgb;
                half alpha = saturate(mask * _Color.a * _Alpha * IN.color.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
