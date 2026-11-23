Shader "PlanetDiscover/VFX/ShockwaveRing"
{
    Properties
    {
        _MainTex ("Shockwave / Burst Texture", 2D) = "white" {}
        _NoiseTex ("Edge Distortion Noise", 2D) = "white" {}
        [HDR] _Color ("Primary HDR Color", Color) = (1.0, 0.92, 0.55, 1.0)
        [HDR] _CoreColor ("Flash Core HDR Color", Color) = (3.5, 3.5, 3.5, 1.0)
        _EmissionPower ("Emission Power", Range(0.5, 10.0)) = 3.2
        _DistortStrength ("Noise Distortion", Range(0.0, 0.15)) = 0.035
        _Dissolve ("Fade Out Progress", Range(0.0, 1.0)) = 0.0
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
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
            Name "VFX_ShockwaveRing"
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
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _CoreColor;
                half _EmissionPower;
                half _DistortStrength;
                half _Dissolve;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 nUv = IN.uv * 2.2 + float2(_Time.y * 0.45, -_Time.y * 0.35);
                half nVal = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv).r;
                float2 dUv = IN.uv + (nVal - 0.5) * _DistortStrength;

                half burst = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, dUv).r;
                half fade = smoothstep(_Dissolve - 0.15h, _Dissolve + 0.15h, burst * (0.6h + 0.4h * nVal));
                half combined = burst * fade;

                half core = smoothstep(0.62h, 0.95h, combined);
                half3 rgb = lerp(_Color.rgb, _CoreColor.rgb, core) * _EmissionPower * IN.color.rgb;
                half alpha = saturate(combined * _Color.a * _Alpha * IN.color.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
