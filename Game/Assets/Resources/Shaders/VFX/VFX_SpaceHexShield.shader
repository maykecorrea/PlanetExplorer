Shader "PlanetDiscover/VFX/SpaceHexShield"
{
    Properties
    {
        _HexTex ("Hex Lattice Texture", 2D) = "white" {}
        [HDR] _Color ("Shield Color HDR", Color) = (0.18, 1.45, 2.40, 1.0)
        [HDR] _ImpactColor ("Impact Flash HDR", Color) = (3.40, 2.40, 1.00, 1.0)
        _FresnelPower ("Fresnel Rim Power", Range(0.8, 6.0)) = 2.3
        _HexTiling ("Hex Tiling", Float) = 6.0
        _ImpactFlash ("Impact Flash (0..1)", Range(0.0, 1.0)) = 0.0
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 0.88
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
            Name "VFX_SpaceHexShield"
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
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float3 posOS : TEXCOORD3;
            };

            TEXTURE2D(_HexTex);
            SAMPLER(sampler_HexTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _HexTex_ST;
                half4 _Color;
                half4 _ImpactColor;
                half _FresnelPower;
                float _HexTiling;
                half _ImpactFlash;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                OUT.posOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half fresnel = pow(max(saturate(1.0h - abs(dot(n, v))), 0.0001h), _FresnelPower);

                float t = _Time.y;
                float2 hexUv = IN.uv * _HexTiling + float2(t * 0.08, -t * 0.05);
                half4 hexSample = SAMPLE_TEXTURE2D(_HexTex, sampler_HexTex, hexUv);
                half hex = max(hexSample.r, hexSample.a);

                // Travelling scanwave pulse across the shield hull (full float for _Time.y)
                float scanSin = sin(IN.posOS.z * 8.0 - t * 5.2) * 0.5 + 0.5;
                half scan = pow(max(saturate((half)scanSin), 0.0001h), 6.0h);

                half mask = saturate(fresnel * 0.92h + hex * (0.24h + 0.78h * fresnel) + scan * 0.30h + _ImpactFlash * (0.55h + hex * 0.45h));
                half3 baseRgb = lerp(_Color.rgb, _ImpactColor.rgb, saturate(_ImpactFlash * 0.85h + scan * 0.25h));
                half3 rgb = baseRgb * (0.70h + 0.65h * hex + _ImpactFlash * 1.45h);
                half alpha = saturate(mask * _Alpha);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
