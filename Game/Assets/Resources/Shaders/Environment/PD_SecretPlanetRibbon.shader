Shader "PlanetDiscover/Environment/SecretPlanetRibbon"
{
    Properties
    {
        _BaseMap ("Ribbon or Orbital Ring Texture (RGBA)", 2D) = "white" {}
        [HDR] _TintColor ("HDR Glow Tint", Color) = (1.15, 0.95, 1.15, 1.0)
        _ScrollSpeedU ("UV Scroll Speed U", Range(-2.0, 2.0)) = 0.14
        _ScrollSpeedV ("UV Scroll Speed V", Range(-2.0, 2.0)) = 0.0
        _Intensity ("Emission Intensity", Range(0.0, 5.0)) = 1.85
        _PulseAmp ("Pulse Amplitude", Range(0.0, 0.5)) = 0.12
        _PulseFreq ("Pulse Frequency", Range(0.1, 6.0)) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PD_SecretPlanetRibbon_Additive"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _TintColor;
                half _ScrollSpeedU;
                half _ScrollSpeedV;
                half _Intensity;
                half _PulseAmp;
                half _PulseFreq;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv + float2(_Time.y * _ScrollSpeedU, _Time.y * _ScrollSpeedV);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                half pulse = 1.0h + sin(_Time.y * _PulseFreq) * _PulseAmp;
                half alpha = saturate(tex.a * _TintColor.a);
                half3 col = tex.rgb * _TintColor.rgb * _Intensity * pulse;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
